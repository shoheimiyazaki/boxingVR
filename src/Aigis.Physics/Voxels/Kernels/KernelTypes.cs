using System.Numerics;
using System.Runtime.CompilerServices;

namespace Aigis.Physics.Voxels.Kernels;

#pragma warning disable CA1051 // Kernel structs are plain fields: ILGPU passes them to the GPU by value, field for field.

// docs/plans/GPU_VOXEL_PLAN.md §7: the contact written once in the form of a GPU kernel (ILGPU), which the CPU path calls directly (§1.5:
// one model). Kernel code uses only these plain structs, flat views (IKView) and a work group (IKGroup); no List / Dictionary / HashSet /
// record / closure, and no System.Numerics operators (.NET 10 implements them with hardware intrinsics, which ILGPU cannot read). The GPU
// side (src/Aigis.Compute) supplies views over ILGPU ArrayViews and a group over ILGPU's Group; the CPU side the array views and CpuGroup below.

/// <summary>A point or direction (kernel form of <see cref="Vector3"/>).</summary>
public struct KVec3
{
    public float X, Y, Z;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public KVec3(float x, float y, float z) => (X, Y, Z) = (x, y, z);

    public static KVec3 From(Vector3 v) => new(v.X, v.Y, v.Z);

    public readonly Vector3 ToVector3() => new(X, Y, Z);
}

/// <summary>A rotation (kernel form of <see cref="Quaternion"/>).</summary>
public struct KQuat
{
    public float X, Y, Z, W;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public KQuat(float x, float y, float z, float w) => (X, Y, Z, W) = (x, y, z, w);

    public static KQuat From(Quaternion q) => new(q.X, q.Y, q.Z, q.W);
}

/// <summary>A flat array the kernel reads and writes by index (a .NET array on the CPU, an ILGPU ArrayView on the GPU).</summary>
public interface IKView<T>
    where T : unmanaged
{
    public T this[int index] { get; set; }
}

/// <summary>
/// The work group a kernel runs in: <see cref="Size"/> threads that each know their <see cref="Id"/> and wait for each other at
/// <see cref="Barrier"/>. The CPU runs a kernel as one group of one thread (<see cref="CpuGroup"/>), so every loop that the GPU shares
/// out over the group's threads runs whole, in order, and the barriers do nothing.
/// </summary>
public interface IKGroup
{
    public int Id { get; }

    public int Size { get; }

    public void Barrier();
}

/// <summary>One thread, the whole group (the CPU path).</summary>
public readonly struct CpuGroup : IKGroup
{
    public int Id => 0;

    public int Size => 1;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Barrier()
    {
    }
}

/// <summary>A .NET array as a kernel view.</summary>
public readonly struct ArrayKView<T>(T[] array) : IKView<T>
    where T : unmanaged
{
    /// <summary>The array viewed (the GPU path copies it to and from the device).</summary>
    public T[] Array => array;

    public T this[int index]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => array[index];
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set => array[index] = value;
    }
}

/// <summary>The array behind a <see cref="GrowKView{T}"/> (replaced by a longer one when a write runs past its end).</summary>
public sealed class GrowBuffer<T>(int capacity)
    where T : unmanaged
{
    public T[] Items { get; set; } = new T[Math.Max(1, capacity)];
}

/// <summary>A CPU view that grows on a write past its end (an output whose length the kernel cannot bound beforehand: the cell edits of one
/// blow). The GPU path gives a fixed view instead.</summary>
public readonly struct GrowKView<T>(GrowBuffer<T> buffer) : IKView<T>
    where T : unmanaged
{
    public GrowBuffer<T> Buffer => buffer;

    public T this[int index]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => buffer.Items[index];
        set
        {
            if (index >= buffer.Items.Length)
            {
                var grown = new T[Math.Max(index + 1, 2 * buffer.Items.Length)];
                System.Array.Copy(buffer.Items, grown, buffer.Items.Length);
                buffer.Items = grown;
            }

            buffer.Items[index] = value;
        }
    }
}

/// <summary>Making kernel views.</summary>
public static class KView
{
    /// <summary>The array behind a read-only memory (the grid's materials), viewed whole.</summary>
    public static ArrayKView<T> Of<T>(ReadOnlyMemory<T> memory)
        where T : unmanaged =>
        System.Runtime.InteropServices.MemoryMarshal.TryGetArray(memory, out var segment) && segment.Offset == 0 && segment.Count == segment.Array!.Length
            ? new ArrayKView<T>(segment.Array!)
            : throw new ArgumentException("The memory is not a whole array.", nameof(memory));
}

/// <summary>A <see cref="Vector3"/> array as a kernel view of <see cref="KVec3"/>.</summary>
public readonly struct Vector3KView(Vector3[] array) : IKView<KVec3>
{
    /// <summary>The array viewed (the GPU path copies it to and from the device).</summary>
    public Vector3[] Array => array;

    public KVec3 this[int index]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            ref readonly var v = ref array[index];
            return new KVec3(v.X, v.Y, v.Z);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set => array[index] = new Vector3(value.X, value.Y, value.Z);
    }
}

/// <summary>
/// The arithmetic the kernels share with every other caller that must give the same floats. Each function is written as the exact
/// sequence of IEEE single-precision multiplies and adds that the <see cref="System.Numerics"/> call it replaces performs on .NET 10
/// (no fused multiply-add; the GPU path compiles the same sequence with rounded, uncontracted PTX: tools/gpu-probe ExactPtx). The tests
/// compare each against its System.Numerics original bit for bit (ContactKernelTests).
/// </summary>
public static class KMath
{
    /// <summary><c>Vector3.Transform(v, q) + t</c>, bit for bit: DirectXMath's XMVector3Rotate order (conjugate × (v, 1), then × q,
    /// each product summed as "right × left.w, then the swizzled right × left's components with their signs").</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static KVec3 RotateAdd(KQuat q, KVec3 v, KVec3 t)
    {
        var r = Rotate(q, v);
        return new KVec3(r.X + t.X, r.Y + t.Y, r.Z + t.Z);
    }

    /// <summary><c>Vector3.Transform(v, q)</c>, bit for bit (<see cref="RotateAdd"/> without the add).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static KVec3 Rotate(KQuat q, KVec3 v)
    {
        float a = -q.X, b = -q.Y, c = -q.Z, d = q.W;
        float t0 = a + (d * v.X), t1 = b - (c * v.X), t2 = c + (b * v.X), t3 = d - (a * v.X);
        t0 += c * v.Y;
        t1 += d * v.Y;
        t2 -= a * v.Y;
        t3 -= b * v.Y;
        t0 -= b * v.Z;
        t1 += a * v.Z;
        t2 += d * v.Z;
        t3 -= c * v.Z;
        float o0 = t0 * q.W, o1 = t1 * q.W, o2 = t2 * q.W;
        o0 += t3 * q.X;
        o1 -= t2 * q.X;
        o2 += t1 * q.X;
        o0 += t2 * q.Y;
        o1 += t3 * q.Y;
        o2 -= t0 * q.Y;
        o0 -= t1 * q.Z;
        o1 += t0 * q.Z;
        o2 += t3 * q.Z;
        return new KVec3(o0, o1, o2);
    }

    /// <summary><c>Quaternion.Conjugate(q)</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static KQuat Conjugate(KQuat q) => new(-q.X, -q.Y, -q.Z, q.W);

    /// <summary><c>a − b</c>, per component.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static KVec3 Sub(KVec3 a, KVec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

    /// <summary><c>a + b</c>, per component.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static KVec3 Add(KVec3 a, KVec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

    /// <summary><c>v · s</c>, per component.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static KVec3 Scale(KVec3 v, float s) => new(v.X * s, v.Y * s, v.Z * s);

    /// <summary><c>Vector3.Length()</c>, bit for bit: the square root of <c>(x² + y²) + z²</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Length(float x, float y, float z) => MathF.Sqrt((x * x) + (y * y) + (z * z));

    /// <summary><c>Vector3.Dot(a, b)</c>, bit for bit: <c>(ax bx + ay by) + az bz</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Dot(KVec3 a, KVec3 b) => (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);

    /// <summary><c>Vector3.Cross(a, b)</c>, bit for bit (each component a product minus a product, no fused multiply-add).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static KVec3 Cross(KVec3 a, KVec3 b) => new((a.Y * b.Z) - (a.Z * b.Y), (a.Z * b.X) - (a.X * b.Z), (a.X * b.Y) - (a.Y * b.X));

    /// <summary><c>Vector3.Normalize(v)</c>, bit for bit: each component over <see cref="Length"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static KVec3 Normalize(KVec3 v)
    {
        var length = Length(v.X, v.Y, v.Z);
        return new KVec3(v.X / length, v.Y / length, v.Z / length);
    }

    /// <summary>Two unit axes square to the unit <paramref name="along"/> and to each other (VoxelContact's Basis, bit for bit):
    /// <c>u = Normalize(Cross(along, |along.x| &lt; 0.9 ? X : Y))</c>, <c>w = Cross(along, u)</c>.</summary>
    public static void Basis(KVec3 along, out KVec3 u, out KVec3 w)
    {
        var side = MathF.Abs(along.X) < 0.9f ? new KVec3(1f, 0f, 0f) : new KVec3(0f, 1f, 0f);
        u = Normalize(Cross(along, side));
        w = Cross(along, u);
    }
}

/// <summary>The shape of a voxel grid (kernel form of the parts of <c>VoxelGrid</c> a lookup needs).</summary>
public struct KGrid
{
    public int Dx, Dy, Dz;
    public float Hx, Hy, Hz;
    public float Cx, Cy, Cz;

    public static KGrid Of(Aigis.Foundation.Voxels.VoxelGrid grid) => new()
    {
        Dx = grid.Dimensions.X,
        Dy = grid.Dimensions.Y,
        Dz = grid.Dimensions.Z,
        Hx = grid.HalfExtents.X,
        Hy = grid.HalfExtents.Y,
        Hz = grid.HalfExtents.Z,
        Cx = grid.CellSize.X,
        Cy = grid.CellSize.Y,
        Cz = grid.CellSize.Z,
    };

    /// <summary><c>VoxelGrid.Index(x, y, z)</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly int Index(int x, int y, int z) => x + (Dx * (y + (Dy * z)));

    /// <summary><c>VoxelGrid.CellCenter(x, y, z)</c>, bit for bit: <c>−half + (i + ½) · cell</c> per axis.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly KVec3 CellCenter(int x, int y, int z) => new(CenterOnAxis(x, Hx, Cx), CenterOnAxis(y, Hy, Cy), CenterOnAxis(z, Hz, Cz));

    /// <summary>One axis of <see cref="CellCenter"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float CenterOnAxis(int i, float half, float cell) => -half + ((i + 0.5f) * cell);

    /// <summary><c>VoxelGrid.CellAt</c>, bit for bit: the cell index holding the grid-local point, or −1 outside. The divide is the
    /// correctly rounded IEEE divide (CUDA: ILGPU's <c>div.rn.f32</c> with MathMode.Default).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly int CellAt(KVec3 p)
    {
        var fx = (p.X + Hx) / Cx;
        var fy = (p.Y + Hy) / Cy;
        var fz = (p.Z + Hz) / Cz;
        if (!(fx >= 0f && fy >= 0f && fz >= 0f))
        {
            return -1;
        }

        int x = (int)fx, y = (int)fy, z = (int)fz;
        if (x >= Dx || y >= Dy || z >= Dz)
        {
            return -1;
        }

        return x + (Dx * (y + (Dy * z)));
    }
}
