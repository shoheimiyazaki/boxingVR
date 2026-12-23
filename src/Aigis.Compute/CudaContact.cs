using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Aigis.Physics.Voxels.Kernels;
using ILGPU;
using ILGPU.Runtime;
using ILGPU.Runtime.Cuda;

namespace Aigis.Compute;

/// <summary>An ILGPU array view as a kernel view (the GPU side of <see cref="IKView{T}"/>).</summary>
public readonly struct GpuView<T>(ArrayView<T> view) : IKView<T>
    where T : unmanaged
{
    public T this[int index]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => view[index];
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set => view[index] = value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ref T At(int index) => ref view[index];
}

/// <summary>ILGPU's work group as a kernel group.</summary>
public readonly struct GpuGroup : IKGroup
{
    public int Id => Group.IdxX;

    public int Size => Group.DimX;

    public void Barrier() => Group.Barrier();

    public float FusedMultiplyAdd(float a, float b, float c)
    {
        CudaAsm.Emit("fma.rn.f32 %0, %1, %2, %3;", out float r, a, b, c);
        return r;
    }

    public void PathBox(in KPath4 path, in KVec3 c, out KVec3 first, out KVec3 lo, out KVec3 hi) => KMath.PathBox(path, c, out first, out lo, out hi);

    public int OfferSlots(ulong bits, in KQuat q, in KVec3 t, in PatchKernel.FrontShape front, float reach, int mark, int order, ref KVec3 centers, ref int cells, ref byte material, ref byte frontMaterial, ref int leadStamp, ref float lead, ref byte leadMaterial, ref int orderOf) => -1;

    public int HitSlots(in KQuat q, in KVec3 t, in KGrid field, int brokenMark, ref int slots, int count, ref KVec3 centers, ref int cells, ref byte probeMaterial, ref byte fieldMaterial, ref int brokenStamp, ref int slotField, ref ulong live) => -1;

    public bool CellPaths(in KPath4 path, in KVec3 half, float bow, ref KVec3 centers, int count, ref int rank, ref int met, ref KVec3 lo, ref KVec3 hi) => false;

    public bool CellReach(in KPath4 path, float bow, ref KVec3 centers, int count, ref KVec3 lo, ref KVec3 hi) => false;

    public int FillFront(in PatchKernel.FrontShape s, in KGrid field, int brokenMark, ref byte material, ref byte brokenWas, ref int brokenStamp, ref float front, ref byte frontMaterial) => -1;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AtomicMin(ref int target, int value) => Atomic.Min(ref target, value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int FloatBits(float value) => unchecked((int)Interop.FloatAsInt(value));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float BitsFloat(int bits) => Interop.IntAsFloat(unchecked((uint)bits));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AtomicOr(ref ulong target, ulong value) => Atomic.Or(ref target, value);

    public long Clock()
    {
        CudaAsm.Emit("mov.u64 %0, %%clock64;", out long t);
        return t;
    }

    /// <summary>Warp shuffles within each warp, then the warps' sums through shared memory (a group of up to 32 warps).</summary>
    public int ExclusiveSum(int value, out int total)
    {
        var sums = SharedMemory.Allocate<int>(32);
        var lane = Warp.LaneIdx;
        var warp = Warp.WarpIdx;
        var warps = (Group.DimX + Warp.WarpSize - 1) / Warp.WarpSize;
        var x = value;
        for (var d = 1; d < Warp.WarpSize; d <<= 1)
        {
            var y = Warp.ShuffleUp(x, d);
            if (lane >= d)
            {
                x += y;
            }
        }

        if (lane == Warp.WarpSize - 1 || Group.IdxX == Group.DimX - 1)
        {
            sums[warp] = x;
        }

        Group.Barrier();
        if (warp == 0)
        {
            var s = lane < warps ? sums[lane] : 0;
            for (var d = 1; d < Warp.WarpSize; d <<= 1)
            {
                var y = Warp.ShuffleUp(s, d);
                if (lane >= d)
                {
                    s += y;
                }
            }

            if (lane < warps)
            {
                sums[lane] = s;
            }
        }

        Group.Barrier();
        var before = (warp > 0 ? sums[warp - 1] : 0) + x - value;
        total = sums[warps - 1];
        Group.Barrier(); // nobody overwrites the sums before every thread has read them
        return before;
    }
}

/// <summary>
/// The contact kernels on a CUDA device (docs/plans/GPU_VOXEL_PLAN.md §7 段 B). The kernels are the very code the CPU path calls
/// (Aigis.Physics/Voxels/Kernels), compiled by ILGPU with MathMode.Default and the PTX rewritten to rounded, uncontracted multiplies and adds
/// (<see cref="ExactPtx"/>), so the floats are the CPU's bit for bit.
/// </summary>
public sealed class CudaContact : IDisposable
{
    /// <summary>Threads in the one group a sample runs in.</summary>
    public const int GroupSize = 256;

    private readonly Context _context;
    private readonly Accelerator _accelerator;

    private readonly Action<AcceleratorStream, KernelConfig, OverlapKernel.Sweep, OverlapKernel.Sample,
        OverlapKernel.Views<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>, GpuView<ulong>>, ArrayView<OverlapKernel.Result>> _overlaps;

    private readonly Action<AcceleratorStream, KernelConfig, PatchKernel.FrontShape, KGrid, int, int,
        PatchKernel.FrontViews<GpuView<int>, GpuView<float>, GpuView<byte>>, ArrayView<int>> _front;

    private readonly Action<AcceleratorStream, KernelConfig, PatchKernel.PatchConst, PatchKernel.PatchSample,
        PatchKernel.PatchViews<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>, GpuView<ulong>>, ArrayView<int>> _patch;

    private readonly Action<AcceleratorStream, KernelConfig, HoldKernel.Consts, HoldKernel.Views<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>>, KVec3, GpuView<byte>, GpuView<byte>, int, int, ArrayView<float>> _hold;

    private CudaContact(Context context, Accelerator accelerator)
    {
        (_context, _accelerator) = (context, accelerator);
        _overlaps = ExactPtx.LoadGrouped<Action<AcceleratorStream, KernelConfig, OverlapKernel.Sweep, OverlapKernel.Sample,
            OverlapKernel.Views<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>, GpuView<ulong>>, ArrayView<OverlapKernel.Result>>>(
            accelerator, Entry(nameof(OverlapEntry)));
        _front = ExactPtx.LoadGrouped<Action<AcceleratorStream, KernelConfig, PatchKernel.FrontShape, KGrid, int, int,
            PatchKernel.FrontViews<GpuView<int>, GpuView<float>, GpuView<byte>>, ArrayView<int>>>(accelerator, Entry(nameof(FrontEntry)));
        _patch = ExactPtx.LoadGrouped<Action<AcceleratorStream, KernelConfig, PatchKernel.PatchConst, PatchKernel.PatchSample,
            PatchKernel.PatchViews<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>, GpuView<ulong>>, ArrayView<int>>>(accelerator, Entry(nameof(PatchEntry)));
        _hold = ExactPtx.LoadGrouped<Action<AcceleratorStream, KernelConfig, HoldKernel.Consts, HoldKernel.Views<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>>, KVec3, GpuView<byte>, GpuView<byte>, int, int, ArrayView<float>>>(
            accelerator, Entry(nameof(HoldEntry)));
        _run = ExactPtx.LoadGrouped<Action<AcceleratorStream, KernelConfig, RunKernel.Consts, RunKernel.Views<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>, GpuView<ulong>, GpuView<int>>, ArrayView<RunKernel.BlowResult>>>(
            accelerator, Entry(nameof(RunEntry)));
    }

    private readonly Action<AcceleratorStream, KernelConfig, RunKernel.Consts, RunKernel.Views<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>, GpuView<ulong>, GpuView<int>>, ArrayView<RunKernel.BlowResult>> _run;

    private static void RunEntry(RunKernel.Consts c, RunKernel.Views<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>, GpuView<ulong>, GpuView<int>> views, ArrayView<RunKernel.BlowResult> result)
    {
        var r = RunKernel.Blow(c, ref views, default(GpuGroup));
        if (Group.IdxX == 0)
        {
            result[0] = r;
        }
    }

    /// <summary>
    /// One whole contact (<see cref="RunKernel.Blow"/>: the scan, the contact, the heightfield and the blow) on the device, a group of <see cref="GroupSize"/>, over the arrays the CPU
    /// path's <paramref name="views"/> view (each distinct array copied up once, so views that share an array share it on the device too, and copied
    /// back after). The events go into a fixed view as long as the CPU's grown buffer (<see cref="RunKernel.Consts.EventCapacity"/>). A test path.
    /// </summary>
    public RunKernel.BlowResult RunBlow(in RunKernel.Consts consts, RunKernel.Views<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>, Vector3KView, ArrayKView<ulong>, GrowKView<int>> views)
    {
        var events = views.R.Events.Buffer;
        if (events.Items.Length < MinEvents * RunKernel.EventSize)
        {
            var items = events.Items;
            Array.Resize(ref items, MinEvents * RunKernel.EventSize);
            events.Items = items;
        }

        using var up = new Uploads(_accelerator);
        var gpu = (RunKernel.Views<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>, GpuView<ulong>, GpuView<int>>)ToDevice(up, views, typeof(RunKernel.Views<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>, GpuView<ulong>, GpuView<int>>));
        var c = consts;
        c.EventCapacity = views.R.Events.Buffer.Items.Length / RunKernel.EventSize;
        using var result = _accelerator.Allocate1D<RunKernel.BlowResult>(1);
        _run(_accelerator.DefaultStream, new KernelConfig(1, GroupSize), c, gpu, result.View);
        _accelerator.Synchronize();
        up.Back();
        var r = result.GetAsArray1D()[0];
        return r.Run.EventCount <= c.EventCapacity ? r : throw new InvalidOperationException($"The blow made {r.Run.EventCount} cell edits; the device buffer holds {c.EventCapacity}.");
    }

    /// <summary>The edits a blow's fixed device buffer holds at least (a blow past it reports running out: <see cref="RunKernel.Consts.EventCapacity"/>).</summary>
    private const int MinEvents = 1 << 14;

    /// <summary>The device form of a CPU views struct: each view's array uploaded (once per array), nested view structs field for field.</summary>
    private static object ToDevice(Uploads up, object cpu, Type gpuType)
    {
        var gpu = Activator.CreateInstance(gpuType)!;
        foreach (var field in gpuType.GetFields())
        {
            var value = cpu.GetType().GetField(field.Name)!.GetValue(cpu)!;
            object converted = value switch
            {
                ArrayKView<int> a => up.Up(field.Name == "GroupCounts" ? Grown(a.Array, GroupSize + 1) : a.Array),
                ArrayKView<float> a => up.Up(a.Array),
                ArrayKView<byte> a => up.Up(a.Array),
                ArrayKView<ulong> a => up.Up(a.Array),
                Vector3KView a => up.Up(a.Array),
                GrowKView<int> a => up.Up(a.Buffer.Items),
                _ => ToDevice(up, value, field.FieldType),
            };
            field.SetValue(gpu, converted);
        }

        return gpu;
    }

    /// <summary>The group scratch must hold a slot per thread (and one more): the CPU's holds one thread's.</summary>
    private static readonly ConditionalWeakTable<int[], int[]> GrownCounts = new();

    private static int[] Grown(int[] array, int length) =>
        array.Length >= length ? array : GrownCounts.GetValue(array, _ => new int[length]);

    private static System.Reflection.MethodInfo Entry(string name) =>
        typeof(CudaContact).GetMethod(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;

    /// <summary>The device's name.</summary>
    public string DeviceName => _accelerator.Name;

    /// <summary>The first CUDA device, or null (with the reason) when there is none or it cannot start. A kernel that does not compile
    /// is a bug, not a missing device: it throws.</summary>
    public static CudaContact? TryCreate(out string reason)
    {
        Context? context = null;
        Accelerator accelerator;
        try
        {
            context = Context.Create(c => c.Cuda().Math(MathMode.Default));
            var device = context.Devices.FirstOrDefault(d => d.AcceleratorType == AcceleratorType.Cuda);
            if (device is null)
            {
                context.Dispose();
                reason = "no CUDA device";
                return null;
            }

            accelerator = device.CreateAccelerator(context);
        }
#pragma warning disable CA1031 // any failure to start the GPU (no driver, a broken one) falls back to the CPU path, with the reason
        catch (Exception e)
#pragma warning restore CA1031
        {
            context?.Dispose();
            reason = $"CUDA unavailable: {e.GetType().Name}: {e.Message}";
            return null;
        }

        try
        {
            reason = "";
            return new CudaContact(context, accelerator);
        }
        catch (Exception e)
        {
            // A kernel that failed to load can leave the accelerator unable to dispose cleanly: report the failure, not the cleanup's.
            try
            {
                accelerator.Dispose();
                context.Dispose();
            }
#pragma warning disable CA1031 // whatever the cleanup throws, the load failure is what is reported
            catch (Exception cleanup)
#pragma warning restore CA1031
            {
                throw new InvalidOperationException($"The contact kernels did not load ({e.GetType().Name}: {e.Message}); cleaning up failed too: {cleanup.Message}", e);
            }

            throw;
        }
    }

    private static void OverlapEntry(OverlapKernel.Sweep sweep, OverlapKernel.Sample sample,
        OverlapKernel.Views<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>, GpuView<ulong>> views, ArrayView<OverlapKernel.Result> result)
    {
        var found = OverlapKernel.Run(sweep, sample, ref views, default(GpuGroup));
        if (Group.IdxX == 0)
        {
            result[0] = found;
        }
    }

    private static void FrontEntry(PatchKernel.FrontShape shape, KGrid field, int brokenMark, int shortcuts,
        PatchKernel.FrontViews<GpuView<int>, GpuView<float>, GpuView<byte>> views, ArrayView<int> result)
    {
        var error = PatchKernel.Fill(shape, field, brokenMark, shortcuts, ref views, default(GpuGroup));
        if (Group.IdxX == 0)
        {
            result[0] = error;
        }
    }

    private static void PatchEntry(PatchKernel.PatchConst constants, PatchKernel.PatchSample sample,
        PatchKernel.PatchViews<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>, GpuView<ulong>> views, ArrayView<int> result)
    {
        var count = PatchKernel.Patch(constants, sample, ref views, default(GpuGroup));
        if (Group.IdxX == 0)
        {
            result[0] = count;
        }
    }

    private static void HoldEntry(HoldKernel.Consts c, HoldKernel.Views<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>> v, KVec3 along, GpuView<byte> patchProbe, GpuView<byte> patchField,
        int patchCount, int mark, ArrayView<float> result)
    {
        if (Group.IdxX != 0)
        {
            return; // one thread: the sums run in order
        }

        WriteHold(c, ref v, along, ref patchProbe, ref patchField, patchCount, mark, new GpuView<float>(result));
    }

    /// <summary>Every <see cref="HoldKernel"/> call in a fixed order, into <paramref name="result"/> (12 floats; materials as floats). The CPU side of the test calls the same.</summary>
    public static void WriteHold<TI, TF, TB, TV, TR>(in HoldKernel.Consts c, ref HoldKernel.Views<TI, TF, TB, TV> v, KVec3 along, ref TB patchProbe, ref TB patchField,
        int patchCount, int mark, TR result)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TR : struct, IKView<float>
    {
        result[0] = HoldKernel.Give(c, ref v);
        result[1] = HoldKernel.Resistance(c, ref v, along, probeSide: true, mark);
        result[2] = HoldKernel.Resistance(c, ref v, along, probeSide: false, mark + 1);
        result[3] = HoldKernel.Area(c, ref v, along, mark + 2);
        result[4] = HoldKernel.Hold(c, ref v, ref patchProbe, patchCount, probeSide: true);
        result[5] = HoldKernel.Hold(c, ref v, ref patchField, patchCount, probeSide: false);
        result[6] = HoldKernel.CommonestHit(c, ref v, probeSide: true);
        result[7] = HoldKernel.CommonestHit(c, ref v, probeSide: false);
        result[8] = HoldKernel.CommonestOf(ref v, ref patchField, patchCount);
        var normal = HoldKernel.OutwardNormal(c, ref v, mark);
        result[9] = normal.X;
        result[10] = normal.Y;
        result[11] = normal.Z;
    }

    /// <summary>
    /// Every <see cref="HoldKernel"/> call (<see cref="WriteHold{TI,TF,TB,TV,TR}"/>) on the device, one thread, over the same arrays the CPU would use
    /// (copied there and back). A test path. Returns the 12 results.
    /// </summary>
    public float[] RunHold(in HoldKernel.Consts c, HoldKernel.Views<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>, Vector3KView> v, KVec3 along,
        byte[] patchProbe, byte[] patchField, int patchCount, int mark)
    {
        if (v.MaterialCount.Array.Length < 256 || v.BinStamp.Array.Length < c.BinCapacity || v.BinAt.Array.Length < c.BinCapacity
            || v.KeyU.Array.Length < c.Count || v.KeyW.Array.Length < c.Count || v.BinU.Array.Length < c.Count || v.BinW.Array.Length < c.Count
            || v.HitStrength.Array.Length < c.Count || v.BinStrength.Array.Length < c.Count || v.Distinct.Array.Length < c.Count
            || v.CellStamp.Array.Length < c.Field.Dx * c.Field.Dy * c.Field.Dz || patchProbe.Length < patchCount || patchField.Length < patchCount)
        {
            throw new ArgumentException("The scratch arrays must hold the overlaps, the bins' capacity, the field's cells and 256 materials.", nameof(v));
        }

        using var up = new Uploads(_accelerator);
        var gpu = new HoldKernel.Views<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>>
        {
            HitSlot = up.Up(v.HitSlot.Array, readOnly: true),
            HitField = up.Up(v.HitField.Array, readOnly: true),
            HitAt = up.Up(v.HitAt.Array, readOnly: true),
            CellIndex = up.Up(v.CellIndex.Array, readOnly: true),
            BrokenStamp = up.Up(v.BrokenStamp.Array, readOnly: true),
            ProbeMaterial = up.Up(v.ProbeMaterial.Array, readOnly: true),
            FieldMaterial = up.Up(v.FieldMaterial.Array, readOnly: true),
            BrokenWas = up.Up(v.BrokenWas.Array, readOnly: true),
            ProbeStrength = up.Up(v.ProbeStrength.Array, readOnly: true),
            ProbeGive = up.Up(v.ProbeGive.Array, readOnly: true),
            FieldStrength = up.Up(v.FieldStrength.Array, readOnly: true),
            FieldGive = up.Up(v.FieldGive.Array, readOnly: true),
            MaterialCount = up.Up(v.MaterialCount.Array),
            KeyU = up.Up(v.KeyU.Array),
            KeyW = up.Up(v.KeyW.Array),
            BinU = up.Up(v.BinU.Array),
            BinW = up.Up(v.BinW.Array),
            HitStrength = up.Up(v.HitStrength.Array),
            BinStrength = up.Up(v.BinStrength.Array),
            Distinct = up.Up(v.Distinct.Array),
            BinStamp = up.Up(v.BinStamp.Array),
            BinAt = up.Up(v.BinAt.Array),
            CellStamp = up.Up(v.CellStamp.Array),
        };
        var probe = up.Up(patchProbe, readOnly: true);
        var field = up.Up(patchField, readOnly: true);
        using var result = _accelerator.Allocate1D<float>(12);
        _hold(_accelerator.DefaultStream, new KernelConfig(1, 32), c, gpu, along, probe, field, patchCount, mark, result.View);
        _accelerator.Synchronize();
        up.Back();
        return result.GetAsArray1D();
    }

    /// <summary>The device copies of one run's arrays: each array copied up (once: a second view of the same array gets the same device copy),
    /// and back (unless read-only) after the run; disposed together.</summary>
    private sealed class Uploads(Accelerator accelerator) : IDisposable
    {
        private readonly List<(MemoryBuffer Buffer, Action? Back)> _buffers = [];
        private readonly Dictionary<object, object> _views = new(ReferenceEqualityComparer.Instance);

        public GpuView<T> Up<T>(T[] array, bool readOnly = false)
            where T : unmanaged
        {
            if (_views.TryGetValue(array, out var known))
            {
                return (GpuView<T>)known;
            }

            var buffer = accelerator.Allocate1D(array);
            _buffers.Add((buffer, readOnly ? null : () => buffer.CopyToCPU(array)));
            var view = new GpuView<T>(buffer.View);
            _views[array] = view;
            return view;
        }

        public GpuView<KVec3> Up(Vector3[] array, bool readOnly = false)
        {
            if (_views.TryGetValue(array, out var known))
            {
                return (GpuView<KVec3>)known;
            }

            var cast = MemoryMarshal.Cast<Vector3, KVec3>(array).ToArray();
            var buffer = accelerator.Allocate1D(cast);
            _buffers.Add((buffer, readOnly ? null : () =>
            {
                buffer.CopyToCPU(cast);
                MemoryMarshal.Cast<KVec3, Vector3>(cast).CopyTo(array);
            }));
            var view = new GpuView<KVec3>(buffer.View);
            _views[array] = view;
            return view;
        }

        public void Back()
        {
            foreach (var (_, back) in _buffers)
            {
                back?.Invoke();
            }
        }

        public void Dispose()
        {
            foreach (var (buffer, _) in _buffers)
            {
                buffer.Dispose();
            }
        }
    }

    /// <summary>
    /// Fills the field's heightfield (<see cref="PatchKernel.Fill"/>) on the device over the same arrays the CPU path would use (copied there
    /// and back, as <see cref="RunOverlaps"/>). <paramref name="views"/>' arrays must hold the shape's bins and summed counts. A test path.
    /// </summary>
    public int RunFront(in PatchKernel.FrontShape shape, in KGrid field, int brokenMark, int shortcuts,
        PatchKernel.FrontViews<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>> views)
    {
        var bins = Math.Max(1, shape.BinCount);
        var cells = field.Dx * field.Dy * field.Dz;
        if (views.Front.Array.Length < bins || views.Material.Array.Length < bins || views.Counts.Array.Length < (shape.Nu + 1) * (shape.Nw + 1)
            || views.FieldMaterial.Array.Length < cells || views.BrokenWas.Array.Length < cells || views.BrokenStamp.Array.Length < cells)
        {
            throw new ArgumentException("The heightfield arrays must hold the shape's bins and counts, the field arrays its cells.", nameof(views));
        }

        using var up = new Uploads(_accelerator);
        var gpu = new PatchKernel.FrontViews<GpuView<int>, GpuView<float>, GpuView<byte>>
        {
            FieldMaterial = up.Up(views.FieldMaterial.Array, readOnly: true),
            BrokenWas = up.Up(views.BrokenWas.Array, readOnly: true),
            BrokenStamp = up.Up(views.BrokenStamp.Array, readOnly: true),
            Front = up.Up(views.Front.Array),
            Material = up.Up(views.Material.Array),
            Counts = up.Up(views.Counts.Array),
            KeyDepth = up.Up(new int[bins]),
            KeyCell = up.Up(new int[bins]),
        };
        using var result = _accelerator.Allocate1D<int>(1);
        _front(_accelerator.DefaultStream, new KernelConfig(1, GroupSize), shape, field, brokenMark, shortcuts, gpu, result.View);
        _accelerator.Synchronize();
        up.Back();
        return result.GetAsArray1D()[0];
    }

    /// <summary>
    /// One contact patch (<see cref="PatchKernel.Patch"/>) on the device over the same arrays the CPU path would use (copied there and back).
    /// <paramref name="views"/>' bin arrays must hold the front's bins, the slot arrays the cells, GroupCounts <see cref="GroupSize"/> + 1. A test path.
    /// </summary>
    public int RunPatch(in PatchKernel.PatchConst constants, in PatchKernel.PatchSample sample,
        PatchKernel.PatchViews<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>, Vector3KView, ArrayKView<ulong>> views)
    {
        var bins = constants.Front.BinCount;
        if (views.GroupCounts.Array.Length < GroupSize + 1 || views.BrickLive.Array.Length < constants.BrickCount || views.Live.Array.Length < (constants.CellCount + 63) >> 6
            || views.SlotBin.Array.Length < constants.CellCount || views.SlotLead.Array.Length < constants.CellCount
            || views.Lead.Array.Length < bins || views.LeadMaterial.Array.Length < bins || views.LeadStamp.Array.Length < bins || views.Order.Array.Length < bins
            || views.PatchBu.Array.Length < bins || views.PatchBw.Array.Length < bins || views.PatchFront.Array.Length < bins
            || views.PatchProbe.Array.Length < bins || views.PatchField.Array.Length < bins)
        {
            throw new ArgumentException($"The scratch and patch arrays must hold the sweep's cells, bricks and bins, and GroupCounts {GroupSize + 1} entries.", nameof(views));
        }

        using var up = new Uploads(_accelerator);
        var gpu = new PatchKernel.PatchViews<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>, GpuView<ulong>>
        {
            BrickStart = up.Up(views.BrickStart.Array, readOnly: true),
            BrickSlots = up.Up(views.BrickSlots.Array, readOnly: true),
            BrickLive = up.Up(views.BrickLive.Array),
            BrickCenter = up.Up(views.BrickCenter.Array, readOnly: true),
            BrickRadius = up.Up(views.BrickRadius.Array, readOnly: true),
            Live = up.Up(views.Live.Array),
            CellIndex = up.Up(views.CellIndex.Array, readOnly: true),
            PositionStamp = up.Up(views.PositionStamp.Array),
            CellCenter = up.Up(views.CellCenter.Array, readOnly: true),
            Position = up.Up(views.Position.Array),
            ProbeMaterial = up.Up(views.ProbeMaterial.Array, readOnly: true),
            Front = up.Up(views.Front.Array, readOnly: true),
            FrontMaterial = up.Up(views.FrontMaterial.Array, readOnly: true),
            Counts = up.Up(views.Counts.Array, readOnly: true),
            FrontKeyDepth = up.Up(views.FrontKeyDepth.Array),
            FrontKeyCell = up.Up(views.FrontKeyCell.Array),
            Lead = up.Up(views.Lead.Array),
            LeadMaterial = up.Up(views.LeadMaterial.Array),
            LeadStamp = up.Up(views.LeadStamp.Array),
            Order = up.Up(views.Order.Array),
            SlotBin = up.Up(views.SlotBin.Array),
            SlotLead = up.Up(views.SlotLead.Array),
            GroupCounts = up.Up(views.GroupCounts.Array),
            PatchBu = up.Up(views.PatchBu.Array),
            PatchBw = up.Up(views.PatchBw.Array),
            PatchFront = up.Up(views.PatchFront.Array),
            PatchProbe = up.Up(views.PatchProbe.Array),
            PatchField = up.Up(views.PatchField.Array),
        };
        using var result = _accelerator.Allocate1D<int>(1);
        _patch(_accelerator.DefaultStream, new KernelConfig(1, GroupSize), constants, sample, gpu, result.View);
        _accelerator.Synchronize();
        up.Back();
        return result.GetAsArray1D()[0];
    }

    /// <summary>
    /// Runs one sample of <see cref="OverlapKernel"/> on the device over the same arrays the CPU path would use: every array is copied
    /// there, the kernel run as one group of <see cref="GroupSize"/> threads, and every array copied back (so the CPU arrays end as the
    /// CPU path would leave them). <paramref name="views"/>'s <c>GroupCounts</c> must hold <see cref="GroupSize"/> + 1 entries.
    /// A test and measuring path (one round trip per sample); the match path runs the whole step in one dispatch (§7).
    /// </summary>
    public OverlapKernel.Result RunOverlaps(in OverlapKernel.Sweep sweep, in OverlapKernel.Sample sample,
        OverlapKernel.Views<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>, Vector3KView, ArrayKView<ulong>> views)
    {
        if (views.GroupCounts.Array.Length < GroupSize + 1 || views.HitSlot.Array.Length < sweep.CellCount || views.HitField.Array.Length < sweep.CellCount
            || views.HitAt.Array.Length < sweep.CellCount || views.SlotField.Array.Length < sweep.CellCount || views.BrickLive.Array.Length < sweep.BrickCount
            || views.Live.Array.Length < (sweep.CellCount + 63) >> 6)
        {
            // The device does not check bounds: a short array would be written past its end silently.
            throw new ArgumentException($"The scratch and hit arrays must hold the sweep's cells and bricks, and GroupCounts {GroupSize + 1} entries.", nameof(views));
        }

        var buffers = new List<(MemoryBuffer Buffer, Action? Back)>();
        GpuView<T> Up<T>(T[] array, bool readOnly = false)
            where T : unmanaged
        {
            var buffer = _accelerator.Allocate1D(array);
            buffers.Add((buffer, readOnly ? null : () => buffer.CopyToCPU(array)));
            return new GpuView<T>(buffer.View);
        }

        GpuView<KVec3> UpVec(Vector3[] array)
        {
            var cast = MemoryMarshal.Cast<Vector3, KVec3>(array).ToArray();
            var buffer = _accelerator.Allocate1D(cast);
            buffers.Add((buffer, () =>
            {
                buffer.CopyToCPU(cast);
                MemoryMarshal.Cast<KVec3, Vector3>(cast).CopyTo(array);
            }));
            return new GpuView<KVec3>(buffer.View);
        }

        try
        {
            var gpu = new OverlapKernel.Views<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>, GpuView<ulong>>
            {
                BrickStart = Up(views.BrickStart.Array, readOnly: true),
                BrickSlots = Up(views.BrickSlots.Array, readOnly: true),
                BrickClearAt = Up(views.BrickClearAt.Array),
                BrickClearSpan = Up(views.BrickClearSpan.Array),
                BrickCenter = UpVec(views.BrickCenter.Array),
                BrickRadius = Up(views.BrickRadius.Array, readOnly: true),
                BrickLive = Up(views.BrickLive.Array),
                CellIndex = Up(views.CellIndex.Array, readOnly: true),
                CellCenter = UpVec(views.CellCenter.Array),
                Position = UpVec(views.Position.Array),
                PositionStamp = Up(views.PositionStamp.Array),
                SlotField = Up(views.SlotField.Array),
                Live = Up(views.Live.Array),
                ProbeMaterial = Up(views.ProbeMaterial.Array, readOnly: true),
                FieldMaterial = Up(views.FieldMaterial.Array, readOnly: true),
                FieldDistance = Up(views.FieldDistance.Array, readOnly: true),
                BrokenStamp = Up(views.BrokenStamp.Array, readOnly: true),
                GroupCounts = Up(views.GroupCounts.Array),
                HitSlot = Up(views.HitSlot.Array),
                HitField = Up(views.HitField.Array),
                HitAt = UpVec(views.HitAt.Array),
            };
            using var result = _accelerator.Allocate1D<OverlapKernel.Result>(1);
            _overlaps(_accelerator.DefaultStream, new KernelConfig(1, GroupSize), sweep, sample, gpu, result.View);
            _accelerator.Synchronize();
            foreach (var (_, back) in buffers)
            {
                back?.Invoke();
            }

            return result.GetAsArray1D()[0];
        }
        finally
        {
            foreach (var (buffer, _) in buffers)
            {
                buffer.Dispose();
            }
        }
    }

    public void Dispose()
    {
        _accelerator.Dispose();
        _context.Dispose();
    }
}
