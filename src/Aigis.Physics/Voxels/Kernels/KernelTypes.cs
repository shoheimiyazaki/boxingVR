using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using Aigis.Foundation.Voxels;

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

    /// <summary>The element itself, for an atomic update (<see cref="IKGroup.AtomicMin"/>).</summary>
    public ref T At(int index);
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

    /// <summary><c>a · b + c</c> rounded once (the device's fused multiply-add: FMA3 on the CPU, <c>fma.rn.f32</c> on CUDA). ILGPU does not translate
    /// <see cref="MathF.FusedMultiplyAdd"/>, so the group, which knows its device, supplies it.</summary>
    public float FusedMultiplyAdd(float a, float b, float c);

    /// <summary>
    /// The path box of point <paramref name="c"/> over four poses (<see cref="KMath.PathBox"/>, bit for bit): the point at the first pose, and the
    /// least and greatest corner of the four. The candidate search does it four rotations a cell over thousands of cells; the CPU's group does it in
    /// the library's SIMD (<c>Vector3.Transform</c>, <c>Vector3.Min</c>, <c>Max</c>), the GPU's in the scalar sequence. ContactKernelTests and
    /// SetupKernelTests hold the two to the same bits.
    /// </summary>
    public void PathBox(in KPath4 path, in KVec3 c, out KVec3 first, out KVec3 lo, out KVec3 hi);

    /// <summary>
    /// The patch kernel's slot loop for the live slots of one word of the bitset (<see cref="SlotLanes.Offer"/>): their bins and leads, offered to the bins in slot
    /// order. Returns the new count of bins reached, or −1 if the group has no such lanes: the kernel then runs its scalar code, which gives the same bits
    /// (ContactKernelTests hold the CPU's group to the thread groups'). <paramref name="centers"/> and <paramref name="cells"/> refer to the word's first slot, the
    /// others to their array's first element.
    /// </summary>
    public int OfferSlots(ulong bits, in KQuat q, in KVec3 t, in PatchKernel.FrontShape front, float reach, int mark, int order, ref KVec3 centers, ref int cells, ref byte material, ref byte frontMaterial, ref int leadStamp, ref float lead, ref byte leadMaterial, ref int orderOf);

    /// <summary>
    /// The overlap kernel's test of one brick's slots (<paramref name="count"/> of them from <paramref name="slots"/> on; <see cref="SlotLanes.Hits"/>): a slot whose cell is in a
    /// filled field cell sets its bit in <paramref name="live"/> and leaves that cell in <paramref name="slotField"/>. The other references are to their array's first element.
    /// Returns how many hit, or −1 if the group has no such lanes, as <see cref="OfferSlots"/>.
    /// </summary>
    public int HitSlots(in KQuat q, in KVec3 t, in KGrid field, int brokenMark, ref int slots, int count, ref KVec3 centers, ref int cells, ref byte probeMaterial, ref byte fieldMaterial, ref int brokenStamp, ref int slotField, ref ulong live);

    /// <summary>The candidate search's arithmetic for a run of <paramref name="count"/> cells (<see cref="SlotLanes.Paths"/>). False if the group has no such lanes, as <see cref="OfferSlots"/>.</summary>
    public bool CellPaths(in KPath4 path, in KVec3 half, float bow, ref KVec3 centers, int count, ref int rank, ref int met, ref KVec3 lo, ref KVec3 hi);

    /// <summary>The swept box's arithmetic for a run of cells (<see cref="SlotLanes.Reach"/>). False if the group has no such lanes, as <see cref="OfferSlots"/>.</summary>
    public bool CellReach(in KPath4 path, float bow, ref KVec3 centers, int count, ref KVec3 lo, ref KVec3 hi);

    /// <summary>The heightfield's cell loop for a group of one thread (<see cref="SlotLanes.Front"/>): 1 if a bin fell outside the shape, else 0; −1 if the group has no such
    /// lanes (the kernel then runs its scalar loop).</summary>
    public int FillFront(in PatchKernel.FrontShape s, in KGrid field, int brokenMark, ref byte material, ref byte brokenWas, ref int brokenStamp, ref float front, ref byte frontMaterial);

    /// <summary>
    /// The sum of <paramref name="value"/> over the threads before this one (thread order), and over the whole group (<paramref name="total"/>). Every
    /// thread calls it (a barrier inside). Integer sums: the same in any order, so a group of any size gives the one thread's answer. Where the threads
    /// write their parts of an ordered list one after another (the compactions), this is where each starts. The GPU sums in its shared memory with
    /// warp shuffles (a thread 0 walking the group's counts in device memory waited on hundreds of dependent reads per call).
    /// </summary>
    public int ExclusiveSum(int value, out int total);

    /// <summary><c>target = min(target, value)</c> as one atomic step: the group's threads may update the same element at once and the result is the
    /// least of all the values, whatever the order (the GPU's <c>atomicMin</c>; on the CPU's one thread, the plain update).</summary>
    public void AtomicMin(ref int target, int value);

    /// <summary>The bits of a float (<see cref="BitConverter.SingleToInt32Bits"/>; the kernels' ordered keys are made of them).</summary>
    public int FloatBits(float value);

    /// <summary>The float with the bits <paramref name="bits"/> (<see cref="BitConverter.Int32BitsToSingle"/>).</summary>
    public float BitsFloat(int bits);

    /// <summary><c>target |= value</c> as one atomic step (the threads' bits all end up set, whatever the order).</summary>
    public void AtomicOr(ref ulong target, ulong value);

    /// <summary>Diagnostic only: the device's cycle counter (0 on the CPU). The trace (MINIRING_GPU_TRACE=2) sums thread 0's differences.</summary>
    public long Clock();
}

/// <summary>Four poses of a probe (rotation, translation): a path sampled at its start, middle, end and past the end.</summary>
public struct KPath4
{
    public KQuat Q0, Q1, Q2, Q3;
    public KVec3 T0, T1, T2, T3;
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

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float FusedMultiplyAdd(float a, float b, float c) => MathF.FusedMultiplyAdd(a, b, c);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int ExclusiveSum(int value, out int total)
    {
        total = value;
        return 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AtomicMin(ref int target, int value)
    {
        if (value < target)
        {
            target = value;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int FloatBits(float value) => BitConverter.SingleToInt32Bits(value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float BitsFloat(int bits) => BitConverter.Int32BitsToSingle(bits);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AtomicOr(ref ulong target, ulong value) => target |= value;

    /// <summary>計測を取る間だけ、時計の刻み（<see cref="Stopwatch.GetTimestamp"/>）を返す（掃きの段ごとの時間。結果には使わない）。切っていれば 0。</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public long Clock() => StepProfile.Enabled ? Stopwatch.GetTimestamp() : 0;

    public int OfferSlots(ulong bits, in KQuat q, in KVec3 t, in PatchKernel.FrontShape front, float reach, int mark, int order, ref KVec3 centers, ref int cells, ref byte material, ref byte frontMaterial, ref int leadStamp, ref float lead, ref byte leadMaterial, ref int orderOf) =>
        SlotLanes.Supported
            ? SlotLanes.Offer(bits, q, t, front, reach, mark, order, ref centers, ref cells, ref material, ref frontMaterial, ref leadStamp, ref lead, ref leadMaterial, ref orderOf)
            : -1;

    public int HitSlots(in KQuat q, in KVec3 t, in KGrid field, int brokenMark, ref int slots, int count, ref KVec3 centers, ref int cells, ref byte probeMaterial, ref byte fieldMaterial, ref int brokenStamp, ref int slotField, ref ulong live) =>
        SlotLanes.Supported
            ? SlotLanes.Hits(q, t, field, brokenMark, ref slots, count, ref centers, ref cells, ref probeMaterial, ref fieldMaterial, ref brokenStamp, ref slotField, ref live)
            : -1;

    public bool CellPaths(in KPath4 path, in KVec3 half, float bow, ref KVec3 centers, int count, ref int rank, ref int met, ref KVec3 lo, ref KVec3 hi)
    {
        if (!SlotLanes.Supported)
        {
            return false;
        }

        SlotLanes.Paths(path, half, bow, ref centers, count, ref rank, ref met, ref lo, ref hi);
        return true;
    }

    public bool CellReach(in KPath4 path, float bow, ref KVec3 centers, int count, ref KVec3 lo, ref KVec3 hi)
    {
        if (!SlotLanes.Supported)
        {
            return false;
        }

        SlotLanes.Reach(path, bow, ref centers, count, ref lo, ref hi);
        return true;
    }

    public int FillFront(in PatchKernel.FrontShape s, in KGrid field, int brokenMark, ref byte material, ref byte brokenWas, ref int brokenStamp, ref float front, ref byte frontMaterial) =>
        SlotLanes.Supported ? SlotLanes.Front(s, field, brokenMark, ref material, ref brokenWas, ref brokenStamp, ref front, ref frontMaterial) : -1;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void PathBox(in KPath4 path, in KVec3 c, out KVec3 first, out KVec3 lo, out KVec3 hi)
    {
        // The kernel structs have the library types' layouts (3 and 4 floats), so they are read and written in place, without packing.
        ref var p = ref Unsafe.AsRef(in path);
        var v = Unsafe.As<KVec3, Vector3>(ref Unsafe.AsRef(in c));
        var p0 = Vector3.Transform(v, Unsafe.As<KQuat, Quaternion>(ref p.Q0)) + Unsafe.As<KVec3, Vector3>(ref p.T0);
        var p1 = Vector3.Transform(v, Unsafe.As<KQuat, Quaternion>(ref p.Q1)) + Unsafe.As<KVec3, Vector3>(ref p.T1);
        var p2 = Vector3.Transform(v, Unsafe.As<KQuat, Quaternion>(ref p.Q2)) + Unsafe.As<KVec3, Vector3>(ref p.T2);
        var p3 = Vector3.Transform(v, Unsafe.As<KQuat, Quaternion>(ref p.Q3)) + Unsafe.As<KVec3, Vector3>(ref p.T3);
        Unsafe.SkipInit(out first);
        Unsafe.SkipInit(out lo);
        Unsafe.SkipInit(out hi);
        Unsafe.As<KVec3, Vector3>(ref first) = p0;
        Unsafe.As<KVec3, Vector3>(ref lo) = Vector3.Min(Vector3.Min(p0, p1), Vector3.Min(p2, p3));
        Unsafe.As<KVec3, Vector3>(ref hi) = Vector3.Max(Vector3.Max(p0, p1), Vector3.Max(p2, p3));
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

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ref T At(int index) => ref array[index];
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

    public ref T At(int index) => ref buffer.Items[index];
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

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ref KVec3 At(int index) => ref Unsafe.As<Vector3, KVec3>(ref array[index]);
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

    /// <summary><c>−v</c>, per component.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static KVec3 Negate(KVec3 v) => new(-v.X, -v.Y, -v.Z);

    /// <summary><c>v / s</c> (<c>Vector3 / float</c>), bit for bit: each component divided (not multiplied by the reciprocal).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static KVec3 Divide(KVec3 v, float s) => new(v.X / s, v.Y / s, v.Z / s);

    /// <summary><c>a / b</c>, per component.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static KVec3 Divide(KVec3 a, KVec3 b) => new(a.X / b.X, a.Y / b.Y, a.Z / b.Z);

    /// <summary><c>Vector3.Min(a, b)</c>, bit for bit (<see cref="MathF.Min"/> per component: the same −0 and NaN rules on .NET 10).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static KVec3 Min(KVec3 a, KVec3 b) => new(MathF.Min(a.X, b.X), MathF.Min(a.Y, b.Y), MathF.Min(a.Z, b.Z));

    /// <summary><c>Vector3.Max(a, b)</c>, bit for bit (<see cref="MathF.Max"/> per component).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static KVec3 Max(KVec3 a, KVec3 b) => new(MathF.Max(a.X, b.X), MathF.Max(a.Y, b.Y), MathF.Max(a.Z, b.Z));

    /// <summary>The point <paramref name="c"/> at the first of four poses, and the least and greatest corner of its four positions
    /// (<c>Min(Min(p0, p1), Min(p2, p3))</c>, the same for Max): the scalar form of <see cref="IKGroup.PathBox"/>.</summary>
    public static void PathBox(in KPath4 path, in KVec3 c, out KVec3 first, out KVec3 lo, out KVec3 hi)
    {
        var p0 = RotateAdd(path.Q0, c, path.T0);
        var p1 = RotateAdd(path.Q1, c, path.T1);
        var p2 = RotateAdd(path.Q2, c, path.T2);
        var p3 = RotateAdd(path.Q3, c, path.T3);
        first = p0;
        lo = Min(Min(p0, p1), Min(p2, p3));
        hi = Max(Max(p0, p1), Max(p2, p3));
    }

    /// <summary>
    /// <c>Vector3.Transform(v, m)</c> for a matrix <paramref name="m"/> whose last column is (0, 0, 0, 1), bit for bit. .NET 10 sums the rows with
    /// <c>Vector128.MultiplyAddEstimate</c>: <c>fma(z, row3, fma(y, row2, x · row1)) + row4</c> where the CPU has fused multiply-add
    /// (<paramref name="fused"/> = 1: x64 with FMA3, Arm64), plain multiplies and adds where it has not (0). The fused multiply-add is the group's
    /// (<see cref="IKGroup.FusedMultiplyAdd"/>: the GPU computes the CPU's floats when handed the CPU's <paramref name="fused"/>).
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static KVec3 TransformPoint<TG>(in KAffine m, KVec3 v, int fused, TG g)
        where TG : struct, IKGroup => new(
        TransformAxis(v, m.Row1.X, m.Row2.X, m.Row3.X, m.Row4.X, fused, g),
        TransformAxis(v, m.Row1.Y, m.Row2.Y, m.Row3.Y, m.Row4.Y, fused, g),
        TransformAxis(v, m.Row1.Z, m.Row2.Z, m.Row3.Z, m.Row4.Z, fused, g));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float TransformAxis<TG>(KVec3 v, float m1, float m2, float m3, float m4, int fused, TG g)
        where TG : struct, IKGroup => fused != 0
        ? g.FusedMultiplyAdd(v.Z, m3, g.FusedMultiplyAdd(v.Y, m2, v.X * m1)) + m4
        : (((v.X * m1) + (v.Y * m2)) + (v.Z * m3)) + m4;
}

/// <summary>An affine transform as the first three columns of a <see cref="Matrix4x4"/>'s rows (row 4 is the translation).</summary>
public struct KAffine
{
    public KVec3 Row1, Row2, Row3, Row4;

    public static KAffine From(in Matrix4x4 m) => new()
    {
        Row1 = new KVec3(m.M11, m.M12, m.M13),
        Row2 = new KVec3(m.M21, m.M22, m.M23),
        Row3 = new KVec3(m.M31, m.M32, m.M33),
        Row4 = new KVec3(m.M41, m.M42, m.M43),
    };
}

/// <summary>
/// A rigid body as a contact kernel sees it: its state before the contact's impulses and shifts (a copy; the kernel never writes the physics), its
/// mass and the diagonal of its local inertia (both 0 for a kinematic body), and the mass joined behind it through joints (VoxelContact's massBehind).
/// </summary>
public struct KBody
{
    public KVec3 Position, Linear, Angular, Inertia;
    public KQuat Orientation;
    public float Mass, Behind;

    /// <summary>1 if the body cannot be moved (a kinematic body), 0 if it can.</summary>
    public int Kinematic;

    /// <summary>The velocity of the body's material at the world point <paramref name="point"/> (VoxelContact's VelocityAt, bit for bit).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly KVec3 VelocityAt(KVec3 point) => KMath.Add(Linear, KMath.Cross(Angular, KMath.Sub(point, Position)));

    /// <summary>
    /// How easily a push along the unit <paramref name="direction"/> at the world point <paramref name="point"/> moves the body (1 / its effective
    /// mass there: its mass and its turning; 0 for a kinematic body). VoxelContact's InverseMass, bit for bit.
    /// </summary>
    public readonly float InverseMass(KVec3 point, KVec3 direction)
    {
        if (Kinematic != 0)
        {
            return 0f;
        }

        var r = KMath.Sub(point, Position);
        var torque = KMath.Cross(r, direction);
        var local = KMath.Rotate(KMath.Conjugate(Orientation), torque);
        var floor = new KVec3(1e-12f, 1e-12f, 1e-12f);
        var spin = KMath.Rotate(Orientation, KMath.Divide(local, KMath.Max(Inertia, floor)));
        return (1f / Mass) + KMath.Dot(KMath.Cross(spin, r), direction);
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
