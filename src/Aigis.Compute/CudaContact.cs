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
}

/// <summary>ILGPU's work group as a kernel group.</summary>
public readonly struct GpuGroup : IKGroup
{
    public int Id => Group.IdxX;

    public int Size => Group.DimX;

    public void Barrier() => Group.Barrier();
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
    }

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
        catch
        {
            accelerator.Dispose();
            context.Dispose();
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

    /// <summary>The device copies of one run's arrays: each array copied up, and back (unless read-only) after the run; disposed together.</summary>
    private sealed class Uploads(Accelerator accelerator) : IDisposable
    {
        private readonly List<(MemoryBuffer Buffer, Action? Back)> _buffers = [];

        public GpuView<T> Up<T>(T[] array, bool readOnly = false)
            where T : unmanaged
        {
            var buffer = accelerator.Allocate1D(array);
            _buffers.Add((buffer, readOnly ? null : () => buffer.CopyToCPU(array)));
            return new GpuView<T>(buffer.View);
        }

        public GpuView<KVec3> Up(Vector3[] array, bool readOnly = false)
        {
            var cast = MemoryMarshal.Cast<Vector3, KVec3>(array).ToArray();
            var buffer = accelerator.Allocate1D(cast);
            _buffers.Add((buffer, readOnly ? null : () =>
            {
                buffer.CopyToCPU(cast);
                MemoryMarshal.Cast<KVec3, Vector3>(cast).CopyTo(array);
            }));
            return new GpuView<KVec3>(buffer.View);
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
