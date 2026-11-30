using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels;
using Aigis.Physics.Voxels.Kernels;
using ILGPU;
using ILGPU.Runtime;
using ILGPU.Runtime.Cuda;

namespace Aigis.Compute;

#pragma warning disable CA1051 // Kernel structs are plain fields: ILGPU passes them to the GPU by value, field for field.

/// <summary>Where one pair's grid data sit in the device's pools (element offsets), and how long they are.</summary>
public struct PairSlots
{
    /// <summary>The probe's and the field's cell counts; the probe's filled cells and their bricks.</summary>
    public int ProbeCells, FieldCells, Filled, Bricks;

    /// <summary>Byte pool: the probe's and the field's materials, the field's distance field.</summary>
    public int ProbeMaterial, FieldMaterial, FieldDistance;

    /// <summary>Float pool: the grids' health and stain; the palettes' tables (strength, give, toughness, wear: 256 each); the bricks' radii.</summary>
    public int ProbeHealth, ProbeStain, FieldHealth, FieldStain, ProbeTable, FieldTable, BrickRadius;

    /// <summary>Int pool: the probe's filled set by brick.</summary>
    public int BrickStart, BrickCount, Rank, RankIndex;

    /// <summary>Vector pool: the filled cells' centres (brick order, cell order) and the bricks' centres.</summary>
    public int Center, RankCenter, BrickCenter;

    /// <summary>The pair's poses in the list's pose array.</summary>
    public int Pose, PoseLength;
}

/// <summary>
/// A list of pairs on the device (<see cref="PairKernel.ISource{TI,TF,TB,TV,TU,TE}"/>): each pair's constants, its slots in the grid pools, the
/// poses, and the scratch views every pair shares (the grids' views are set per pair from the pools).
/// </summary>
public struct DevicePairs : PairKernel.ISource<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>, GpuView<ulong>, GpuView<int>>
{
    public ArrayView<PairKernel.Pair> Pairs;
    public ArrayView<PairSlots> Slots;
    public int PairCount;
    public ArrayView<byte> Bytes;
    public ArrayView<float> Floats;
    public ArrayView<int> Ints;
    public ArrayView<KVec3> Vectors;
    public ArrayView<float> Poses;
    public PairKernel.Views<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>, GpuView<ulong>, GpuView<int>> Scratch;

    public readonly int Count => PairCount;

    public readonly void Take(int p, out PairKernel.Pair pair, out PairKernel.Views<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>, GpuView<ulong>, GpuView<int>> views)
    {
        pair = Pairs[p];
        views = Scratch;
        if (pair.Far != 0)
        {
            return;
        }

        var s = Slots[p];
        var filled = Math.Max(1, s.Filled);
        var bricks = Math.Max(1, s.Bricks);
        var probeMaterial = new GpuView<byte>(Bytes.SubView(s.ProbeMaterial, s.ProbeCells));
        var fieldMaterial = new GpuView<byte>(Bytes.SubView(s.FieldMaterial, s.FieldCells));
        views.C.BrickStart = new GpuView<int>(Ints.SubView(s.BrickStart, bricks));
        views.C.BrickCount = new GpuView<int>(Ints.SubView(s.BrickCount, bricks));
        views.C.Rank = new GpuView<int>(Ints.SubView(s.Rank, filled));
        views.C.RankIndex = new GpuView<int>(Ints.SubView(s.RankIndex, filled));
        views.C.BrickCenter = new GpuView<KVec3>(Vectors.SubView(s.BrickCenter, bricks));
        views.C.Center = new GpuView<KVec3>(Vectors.SubView(s.Center, filled));
        views.C.RankCenter = new GpuView<KVec3>(Vectors.SubView(s.RankCenter, filled));
        views.C.BrickRadius = new GpuView<float>(Floats.SubView(s.BrickRadius, bricks));
        views.V.L.Center = views.C.Center;
        views.V.O.ProbeMaterial = probeMaterial;
        views.V.O.FieldMaterial = fieldMaterial;
        views.V.O.FieldDistance = new GpuView<byte>(Bytes.SubView(s.FieldDistance, s.FieldCells));
        views.V.P.ProbeMaterial = probeMaterial;
        views.V.H.ProbeMaterial = probeMaterial;
        views.V.H.FieldMaterial = fieldMaterial;
        views.V.H.ProbeStrength = new GpuView<float>(Floats.SubView(s.ProbeTable, 256));
        views.V.H.ProbeGive = new GpuView<float>(Floats.SubView(s.ProbeTable + 256, 256));
        views.V.H.FieldStrength = new GpuView<float>(Floats.SubView(s.FieldTable, 256));
        views.V.H.FieldGive = new GpuView<float>(Floats.SubView(s.FieldTable + 256, 256));
        views.V.R.Pose = new GpuView<float>(Poses.SubView(s.Pose, s.PoseLength));
        views.V.R.ProbeHealth = new GpuView<float>(Floats.SubView(s.ProbeHealth, s.ProbeCells));
        views.V.R.ProbeStain = new GpuView<float>(Floats.SubView(s.ProbeStain, s.ProbeCells));
        views.V.R.FieldHealth = new GpuView<float>(Floats.SubView(s.FieldHealth, s.FieldCells));
        views.V.R.FieldStain = new GpuView<float>(Floats.SubView(s.FieldStain, s.FieldCells));
        views.V.R.ProbeToughness = new GpuView<float>(Floats.SubView(s.ProbeTable + 512, 256));
        views.V.R.FieldToughness = new GpuView<float>(Floats.SubView(s.FieldTable + 512, 256));
        views.V.R.FieldWear = new GpuView<float>(Floats.SubView(s.FieldTable + 768, 256));
    }
}

/// <summary>
/// The contact device on CUDA (docs/plans/GPU_VOXEL_PLAN.md §7 段 B-2): a list of pairs resolved in one submission by the very kernel the CPU runs
/// (<see cref="PairKernel.Run{TS,TI,TF,TB,TV,TU,TE,TG}"/>, one group of <see cref="CudaContact.GroupSize"/> threads, the PTX rewritten to rounded,
/// uncontracted arithmetic: <see cref="ExactPtx"/>). The grids live on the device in four pools (bytes, floats, ints, vectors), each grid's cells
/// uploaded again when its <see cref="VoxelGrid.Version"/> moves, each filled set, distance field and palette table once (they are immutable caches);
/// the pools start over, larger, when they fill up. The marks and the scratch are the device's own. Thread-safe (one list at a time).
/// </summary>
public sealed class CudaPairs : IContactDevice, IDisposable
{
    /// <summary>The cell edits the device holds for one blow at first (a blow past them is resolved again on the CPU).</summary>
    private const int InitialEvents = 1 << 16;

    /// <summary>The hold kernel's bin marks (VoxelContact's HoldBuffers: 2^16; a wider box searches the bins found).</summary>
    private const int BinCapacity = 1 << 16;

    private readonly Context _context;
    private readonly Accelerator _accelerator;
    private readonly Action<AcceleratorStream, KernelConfig, DevicePairs, int, ArrayView<PairKernel.Found>> _kernel;
    private readonly Action<AcceleratorStream, KernelConfig, DevicePairs, int, int, ArrayView<int>> _phases;
    private readonly MemoryBuffer1D<int, Stride1D.Dense> _phaseOut;
    private readonly bool _tracePhases = Environment.GetEnvironmentVariable("MINIRING_GPU_TRACE") is "2";
    private readonly object _gate = new();
    private readonly Pools _pools;
    private readonly Scratch _scratch;
    private readonly MemoryBuffer1D<PairKernel.Found, Stride1D.Dense> _found;
    private MemoryBuffer1D<PairKernel.Pair, Stride1D.Dense> _pairs;
    private MemoryBuffer1D<PairSlots, Stride1D.Dense> _slots;
    private MemoryBuffer1D<float, Stride1D.Dense> _poses;
    private PairKernel.Pair[] _hostPairs = new PairKernel.Pair[64];
    private PairSlots[] _hostSlots = new PairSlots[64];

    private CudaPairs(Context context, Accelerator accelerator)
    {
        (_context, _accelerator) = (context, accelerator);
        _kernel = ExactPtx.LoadGrouped<Action<AcceleratorStream, KernelConfig, DevicePairs, int, ArrayView<PairKernel.Found>>>(
            accelerator, typeof(CudaPairs).GetMethod(nameof(Entry), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!);
        _phases = ExactPtx.LoadGrouped<Action<AcceleratorStream, KernelConfig, DevicePairs, int, int, ArrayView<int>>>(
            accelerator, typeof(CudaPairs).GetMethod(nameof(PhasesEntry), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!);
        _phaseOut = accelerator.Allocate1D<int>(1);
        _pools = new Pools(accelerator);
        _scratch = new Scratch(accelerator);
        _found = accelerator.Allocate1D<PairKernel.Found>(1);
        _pairs = accelerator.Allocate1D<PairKernel.Pair>(64);
        _slots = accelerator.Allocate1D<PairSlots>(64);
        _poses = accelerator.Allocate1D<float>(1 << 14);
    }

    private static void Entry(DevicePairs pairs, int from, ArrayView<PairKernel.Found> result)
    {
        var found = PairKernel.Run<DevicePairs, GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>, GpuView<ulong>, GpuView<int>, GpuGroup>(ref pairs, from, default(GpuGroup));
        if (Group.IdxX == 0)
        {
            result[0] = found;
        }
    }

    private static void PhasesEntry(DevicePairs pairs, int mode, int upTo, ArrayView<int> result)
    {
        var total = PairKernel.Phases<DevicePairs, GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>, GpuView<ulong>, GpuView<int>, GpuGroup>(ref pairs, mode, upTo, default(GpuGroup));
        if (Group.IdxX == 0)
        {
            result[0] = total;
        }
    }

    public string Name => _accelerator.Name;

    /// <summary>The first CUDA device as a contact device, or null (with the reason) when there is none or it cannot start.</summary>
    public static CudaPairs? TryCreate(out string reason)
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

        // A kernel that does not compile or load is a bug, not a missing device: it throws (after freeing the device).
        try
        {
            reason = "";
            return new CudaPairs(context, accelerator);
        }
        catch
        {
            accelerator.Dispose();
            context.Dispose();
            throw;
        }
    }

    public ContactDeviceResult Run(IReadOnlyList<ContactPairInput> pairs, float[] poses, int poseFloats)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        ArgumentNullException.ThrowIfNull(poses);
        lock (_gate)
        {
            return RunLocked(pairs, poses, poseFloats);
        }
    }

    private readonly List<ContactPairInput> _nearInputs = [];
    private readonly List<int> _nearIndex = [];

    /// <summary>The list without its far pairs (they miss before any cell is looked at), run on the device; the found pair's index in the whole list.</summary>
    private ContactDeviceResult RunLocked(IReadOnlyList<ContactPairInput> pairs, float[] poses, int poseFloats)
    {
        _nearInputs.Clear();
        _nearIndex.Clear();
        for (var i = 0; i < pairs.Count; i++)
        {
            if (pairs[i].Pair.Far == 0)
            {
                _nearInputs.Add(pairs[i]);
                _nearIndex.Add(i);
            }
        }

        if (_nearInputs.Count == 0)
        {
            var none = default(PairKernel.Found);
            none.Index = -1;
            return new ContactDeviceResult(none, [], false);
        }

        var result = RunNear(_nearInputs, poses, poseFloats);
        var found = result.Found;
        if (found.Index >= 0)
        {
            found.Index = _nearIndex[found.Index];
        }

        return result with { Found = found };
    }

    private ContactDeviceResult RunNear(List<ContactPairInput> pairs, float[] poses, int poseFloats)
    {
        var n = pairs.Count;
        if (_hostPairs.Length < n)
        {
            _hostPairs = new PairKernel.Pair[Math.Max(n, 2 * _hostPairs.Length)];
            _hostSlots = new PairSlots[_hostPairs.Length];
        }

        var traceStart = System.Diagnostics.Stopwatch.GetTimestamp();
        _scratch.Ensure(pairs);
        Place(pairs);
        if (_pairs.Length < n)
        {
            _pairs.Dispose();
            _slots.Dispose();
            _pairs = _accelerator.Allocate1D<PairKernel.Pair>(_hostPairs.Length);
            _slots = _accelerator.Allocate1D<PairSlots>(_hostPairs.Length);
        }

        if (_poses.Length < poseFloats)
        {
            _poses.Dispose();
            _poses = _accelerator.Allocate1D<float>(Math.Max(poseFloats, 2 * _poses.Length));
        }

        var stream = _accelerator.DefaultStream;
        _slots.View.SubView(0, Math.Max(1, n)).CopyFromCPU(stream, new ReadOnlySpan<PairSlots>(_hostSlots, 0, Math.Max(1, n)));
        if (poseFloats > 0)
        {
            _poses.View.SubView(0, poseFloats).CopyFromCPU(stream, new ReadOnlySpan<float>(poses, 0, poseFloats));
        }

        var from = 0;
        while (true)
        {
            Mark(pairs, from);
            _pairs.View.SubView(0, Math.Max(1, n)).CopyFromCPU(stream, new ReadOnlySpan<PairKernel.Pair>(_hostPairs, 0, Math.Max(1, n)));
            var source = new DevicePairs
            {
                Pairs = _pairs.View,
                Slots = _slots.View,
                PairCount = n,
                Bytes = _pools.Bytes.View,
                Floats = _pools.Floats.View,
                Ints = _pools.Ints.View,
                Vectors = _pools.Vectors.View,
                Poses = _poses.View,
                Scratch = _scratch.Views(),
            };
            var kernelStart = System.Diagnostics.Stopwatch.GetTimestamp();
            _trace.Prepare += kernelStart - traceStart;
            _kernel(stream, new KernelConfig(1, CudaContact.GroupSize), source, from, _found.View);
            var found = new PairKernel.Found[1];
            _found.View.CopyToCPU(stream, found);
            stream.Synchronize();
            var f = found[0];
            traceStart = System.Diagnostics.Stopwatch.GetTimestamp();
            _trace.Kernel += traceStart - kernelStart;
            _trace.Launches++;
            if (_tracePhases)
            {
                if (f.Index >= 0 && f.Outcome.Blow.Kind == RunKernel.Struck)
                {
                    var run = f.Outcome.Blow.Run;
                    _trace.CycOverlap += run.CycOverlap;
                    _trace.CycGive += run.CycGive;
                    _trace.CycPatch += run.CycPatch;
                    _trace.CycStep += run.CycStep;
                    _trace.CycFinish += run.CycFinish;
                    _trace.CycCrush += run.CycCrush;
                    _trace.RunSamples += run.RunSamples;
                    _trace.Struck++;
                }

                TracePhases(stream, source, f.Index >= 0 ? f.Index + 1 : n);
                traceStart = System.Diagnostics.Stopwatch.GetTimestamp();
            }

            _trace.Near += f.Near + f.Outcome.Near;
            _trace.Samples += f.ScanSamples + f.Outcome.Blow.ScanSamples;
            _trace.Candidates += f.Candidates + f.Outcome.Candidates;
            if (f.Index >= 0 && f.Outcome.Blow.Kind == RunKernel.Grow)
            {
                // Nothing was written before the heightfield: grow its buffers and go on from that pair (its marks taken again).
                _scratch.EnsureBins(f.Outcome.Blow.NeedBins, f.Outcome.Blow.NeedCounts);
                from = f.Index;
                continue;
            }

            _trace.Calls++;
            _trace.Pairs += n;
            var done = Finish(pairs, f);
            _trace.Finish += System.Diagnostics.Stopwatch.GetTimestamp() - traceStart;
            return done;
        }
    }

    /// <summary>MINIRING_GPU_TRACE=2: times the candidate search and the bricks alone over the pairs this call looked at (results thrown away).</summary>
    private void TracePhases(AcceleratorStream stream, DevicePairs source, int upTo)
    {
        long Time(int mode)
        {
            var start = System.Diagnostics.Stopwatch.GetTimestamp();
            _phases(stream, new KernelConfig(1, CudaContact.GroupSize), source, mode, upTo, _phaseOut.View);
            stream.Synchronize();
            return System.Diagnostics.Stopwatch.GetTimestamp() - start;
        }

        _trace.PhaseEmpty += Time(0);
        _trace.PhaseCandidates += Time(1);
        _trace.PhaseSetup += Time(2);
        _trace.PhaseScan += Time(3);
        _trace.PhaseFront += Time(4);
        _trace.PhaseFirst += Time(5);
        _trace.PhaseNormal += Time(6);
        _trace.PhaseReach += Time(7);
    }

    /// <summary>A touch's aftermath on the device: its edits read back, and the two grids' cells copied back into the CPU's arrays (or, past the buffer of edits, the device's copies of the two grids thrown away).</summary>
    private ContactDeviceResult Finish(List<ContactPairInput> pairs, in PairKernel.Found f)
    {
        if (f.Index < 0 || f.Outcome.Blow.Kind is not (RunKernel.Struck or RunKernel.Rested))
        {
            return new ContactDeviceResult(f, [], false);
        }

        var input = pairs[f.Index];
        var count = f.Outcome.Blow.Kind == RunKernel.Struck ? f.Outcome.Blow.Run.EventCount : 0;
        if (count > _scratch.EventCapacity)
        {
            _pools.Forget(input.Probe!);
            _pools.Forget(input.Field!);
            _scratch.Events.Ensure((long)count * RunKernel.EventSize); // the next blow this long stays on the device
            return new ContactDeviceResult(f, [], true);
        }

        var events = count > 0 ? new int[count * RunKernel.EventSize] : [];
        var stream = _accelerator.DefaultStream;
        if (count > 0)
        {
            _scratch.Events.Buffer.View.SubView(0, events.Length).CopyToCPU(stream, new Span<int>(events));
            _pools.CopyBack(input.Probe!, stream);
            _pools.CopyBack(input.Field!, stream);
        }

        stream.Synchronize();
        return new ContactDeviceResult(f, events, false);
    }

    /// <summary>Every near pair's grid data placed in the pools (uploaded where the device's copy is stale); the pools start over when full.</summary>
    private void Place(List<ContactPairInput> pairs)
    {
        for (var attempt = 0; ; attempt++)
        {
            var placed = true;
            for (var i = 0; i < pairs.Count && placed; i++)
            {
                var input = pairs[i];
                _hostPairs[i] = input.Pair;
                if (input.Pair.Far != 0)
                {
                    _hostSlots[i] = default;
                    continue;
                }

                placed = _pools.TryPlace(input, out _hostSlots[i]);
            }

            if (placed)
            {
                return;
            }

            if (attempt > 0 && !_pools.CanGrow)
            {
                throw new InvalidOperationException("The pairs' grids do not fit the device's pools.");
            }

            _pools.StartOver(grow: attempt > 0);
        }
    }

    /// <summary>The device's marks and capacities in the pairs from <paramref name="from"/> on (each takes as many marks as the CPU's would).</summary>
    private void Mark(List<ContactPairInput> pairs, int from)
    {
        for (var i = from; i < pairs.Count; i++)
        {
            ref var pair = ref _hostPairs[i];
            pair = pairs[i].Pair;
            if (pair.Far != 0)
            {
                continue;
            }

            ref var c = ref pair.Blow;
            var samples = c.Samples + 1;
            var broken = _scratch.Take(Scratch.Mark.Broken, 1);
            c.Overlap.BrokenStamp = broken;
            c.Hold.BrokenMark = broken;
            c.Hold.BinCapacity = BinCapacity;
            c.StampBase = _scratch.Take(Scratch.Mark.Stamp, samples);
            c.LeadMarkBase = _scratch.Take(Scratch.Mark.Lead, samples);
            c.BinMarkBase = _scratch.Take(Scratch.Mark.Bin, 5 * samples);
            c.CutMarkBase = _scratch.Take(Scratch.Mark.Cut, samples + 1);
            c.NormalMark = _scratch.Take(Scratch.Mark.Normal, 1);
            c.FrontCapacity = _scratch.Bins;
            c.CountCapacity = _scratch.Counts;
            c.EventCapacity = _scratch.EventCapacity;
        }
    }

    /// <summary>Where the device's time went (MINIRING_GPU_TRACE=1 prints it when the device is disposed): ticks preparing (sizes, pools, uploads), in the
    /// kernel (launch to the result read back), finishing (edits and grids read back); calls, launches, pairs, near pairs, scanned samples, candidates.</summary>
    private struct Trace
    {
        public long Prepare, Kernel, Finish, Calls, Launches, Pairs, Near, Samples, Candidates, PhaseEmpty, PhaseCandidates, PhaseSetup, PhaseScan, PhaseFront, PhaseFirst, PhaseNormal, PhaseReach, CycOverlap, CycGive, CycPatch, CycStep, CycFinish, CycCrush, RunSamples, Struck;
    }

    private Trace _trace;

    public void Dispose()
    {
        lock (_gate)
        {
            DisposeLocked();
        }
    }

    private void DisposeLocked()
    {
        if (VoxelContact.Device == this)
        {
            VoxelContact.Device = null;
        }

        if (Environment.GetEnvironmentVariable("MINIRING_GPU_TRACE") is "1" or "2")
        {
            var ms = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            var t = _trace;
            Console.Error.WriteLine(FormattableString.Invariant($"gpu-contact: calls {t.Calls} launches {t.Launches} pairs {t.Pairs} near {t.Near} samples {t.Samples} candidates {t.Candidates}; prepare {t.Prepare * ms:0} ms, kernel {t.Kernel * ms:0} ms, finish {t.Finish * ms:0} ms; phases (extra launches): empty {t.PhaseEmpty * ms:0} ms, candidates {t.PhaseCandidates * ms:0} ms, candidates+bricks {t.PhaseSetup * ms:0} ms, +scan {t.PhaseScan * ms:0} ms, +heightfield {t.PhaseFront * ms:0} ms, +first sample's give and patch {t.PhaseFirst * ms:0} ms; normal {t.PhaseNormal * ms:0} ms, reach {t.PhaseReach * ms:0} ms"));
            var kHz = ((CudaDevice)_accelerator.Device).ClockRate;
            double Ms(long cycles) => cycles / (double)kHz;
            Console.Error.WriteLine(FormattableString.Invariant($"gpu-contact blow ({t.Struck} struck, {t.RunSamples} samples run; thread 0, ms at {kHz / 1000} MHz): overlaps {Ms(t.CycOverlap):0}, give {Ms(t.CycGive):0}, patch {Ms(t.CycPatch):0}, step (hold, cut) {Ms(t.CycStep):0}, finish (impulse, push-out) {Ms(t.CycFinish):0}, crush {Ms(t.CycCrush):0}"));
        }

        _pools.Dispose();
        _scratch.Dispose();
        _found.Dispose();
        _phaseOut.Dispose();
        _pairs.Dispose();
        _slots.Dispose();
        _poses.Dispose();
        _accelerator.Dispose();
        _context.Dispose();
    }

    /// <summary>A device array that grows (zeroed) when asked for more.</summary>
    private sealed class Grown<T>(Accelerator accelerator, long length) : IDisposable
        where T : unmanaged
    {
        public MemoryBuffer1D<T, Stride1D.Dense> Buffer { get; private set; } = Zeroed(accelerator, Math.Max(1, length));

        public long Length => Buffer.Length;

        public GpuView<T> View => new(Buffer.View);

        /// <summary>Grows to hold <paramref name="length"/> (zeroed); returns whether it grew.</summary>
        public bool Ensure(long length)
        {
            if (length <= Buffer.Length)
            {
                return false;
            }

            Buffer.Dispose();
            Buffer = Zeroed(accelerator, Math.Max(length, 2 * Buffer.Length));
            return true;
        }

        public void Clear() => Buffer.MemSetToZero();

        private static MemoryBuffer1D<T, Stride1D.Dense> Zeroed(Accelerator a, long length)
        {
            var buffer = a.Allocate1D<T>(length);
            buffer.MemSetToZero();
            return buffer;
        }

        public void Dispose() => Buffer.Dispose();
    }

    /// <summary>
    /// The grids' data on the device: four pools filled from the front. A grid's cells (material, health, stain) have fixed places for the pools'
    /// life and are uploaded again when the grid's version moves; a filled set, a distance field and a palette's tables are uploaded once per object
    /// (the CPU makes a new one when the grid's shape changes). When a pool fills up, every place is forgotten and the pools start over.
    /// </summary>
    private sealed class Pools(Accelerator accelerator) : IDisposable
    {
        private const long MaxElements = int.MaxValue / 2;

        private int _generation = 1;
        private long _bytesUsed, _floatsUsed, _intsUsed, _vectorsUsed;
        private readonly ConditionalWeakTable<VoxelGrid, GridPlace> _grids = new();
        private readonly ConditionalWeakTable<object, StrongBox<(int Generation, int Offset)>> _objects = new();

        public MemoryBuffer1D<byte, Stride1D.Dense> Bytes { get; private set; } = accelerator.Allocate1D<byte>(8 << 20);

        public MemoryBuffer1D<float, Stride1D.Dense> Floats { get; private set; } = accelerator.Allocate1D<float>(4 << 20);

        public MemoryBuffer1D<int, Stride1D.Dense> Ints { get; private set; } = accelerator.Allocate1D<int>(4 << 20);

        public MemoryBuffer1D<KVec3, Stride1D.Dense> Vectors { get; private set; } = accelerator.Allocate1D<KVec3>(2 << 20);

        public bool CanGrow => Bytes.Length < MaxElements;

        /// <summary>Forgets every place (and, if <paramref name="grow"/>, doubles the pools): everything is uploaded again as it is next used.</summary>
        public void StartOver(bool grow)
        {
            _generation++;
            (_bytesUsed, _floatsUsed, _intsUsed, _vectorsUsed) = (0, 0, 0, 0);
            if (grow)
            {
                Bytes = Regrow(Bytes);
                Floats = Regrow(Floats);
                Ints = Regrow(Ints);
                Vectors = Regrow(Vectors);
            }

            MemoryBuffer1D<T, Stride1D.Dense> Regrow<T>(MemoryBuffer1D<T, Stride1D.Dense> old)
                where T : unmanaged
            {
                var length = 2 * old.Length;
                old.Dispose();
                return accelerator.Allocate1D<T>(length);
            }
        }

        /// <summary>The device's copy of <paramref name="grid"/> is stale (uploaded again when next used).</summary>
        public void Forget(VoxelGrid grid)
        {
            if (_grids.TryGetValue(grid, out var place))
            {
                place.Version = int.MinValue;
            }
        }

        /// <summary>Copies the grid's cells (material, health, stain) from the device back into the CPU's arrays.</summary>
        public void CopyBack(VoxelGrid grid, AcceleratorStream stream)
        {
            var place = _grids.TryGetValue(grid, out var p) && p.Generation == _generation ? p : throw new InvalidOperationException("The grid is not on the device.");
            var (cells, health, stain) = grid.KernelArrays();
            Bytes.View.SubView(place.Material, cells.Length).CopyToCPU(stream, new Span<byte>(cells));
            Floats.View.SubView(place.Health, health.Length).CopyToCPU(stream, new Span<float>(health));
            Floats.View.SubView(place.Stain, stain.Length).CopyToCPU(stream, new Span<float>(stain));
        }

        /// <summary>The pair's slots, its data uploaded where stale; false when a pool is full (nothing half placed matters: the caller starts over).</summary>
        public bool TryPlace(ContactPairInput input, out PairSlots slots)
        {
            slots = default;
            var stream = accelerator.DefaultStream;
            if (!TryGrid(input.Probe!, stream, out var probe) || !TryGrid(input.Field!, stream, out var field))
            {
                return false;
            }

            var filled = input.ProbeFilled!;
            var distance = input.FieldDistance!;
            if (!TryObject(input.ProbeTable!, 1024, PoolKind.Floats, o => UploadTable(input.ProbeTable!, o), out var probeTable)
                || !TryObject(input.FieldTable!, 1024, PoolKind.Floats, o => UploadTable(input.FieldTable!, o), out var fieldTable)
                || !TryObject(distance, distance.Length, PoolKind.Bytes, o => Bytes.View.SubView(o, distance.Length).CopyFromCPU(stream, new ReadOnlySpan<byte>(distance)), out var distanceAt)
                || !TryFilled(filled, stream, out slots))
            {
                return false;
            }

            var cells = input.Probe!.KernelArrays().Cells.Length;
            var fieldCells = input.Field!.KernelArrays().Cells.Length;
            slots.ProbeCells = cells;
            slots.FieldCells = fieldCells;
            (slots.ProbeMaterial, slots.ProbeHealth, slots.ProbeStain) = (probe.Material, probe.Health, probe.Stain);
            (slots.FieldMaterial, slots.FieldHealth, slots.FieldStain) = (field.Material, field.Health, field.Stain);
            slots.FieldDistance = distanceAt;
            (slots.ProbeTable, slots.FieldTable) = (probeTable, fieldTable);
            slots.Pose = input.PoseOffset;
            slots.PoseLength = (input.Pair.Blow.Samples + 1) * RunKernel.PoseSize;
            return true;

            void UploadTable(VoxelContact.MechanicsTable table, int at)
            {
                Floats.View.SubView(at, 256).CopyFromCPU(stream, new ReadOnlySpan<float>(table.Strength));
                Floats.View.SubView(at + 256, 256).CopyFromCPU(stream, new ReadOnlySpan<float>(table.Give));
                Floats.View.SubView(at + 512, 256).CopyFromCPU(stream, new ReadOnlySpan<float>(table.Toughness));
                Floats.View.SubView(at + 768, 256).CopyFromCPU(stream, new ReadOnlySpan<float>(table.Wear));
            }
        }

        private bool TryGrid(VoxelGrid grid, AcceleratorStream stream, out GridPlace place)
        {
            var (cells, health, stain) = grid.KernelArrays();
            place = _grids.GetValue(grid, static _ => new GridPlace());
            if (place.Generation != _generation)
            {
                if (!Reserve(ref _bytesUsed, Bytes.Length, cells.Length, out var material) || !Reserve(ref _floatsUsed, Floats.Length, 2L * cells.Length, out var floats))
                {
                    return false;
                }

                (place.Generation, place.Material, place.Health, place.Stain, place.Version) = (_generation, material, floats, floats + cells.Length, int.MinValue);
            }

            if (place.Version != grid.Version)
            {
                Bytes.View.SubView(place.Material, cells.Length).CopyFromCPU(stream, new ReadOnlySpan<byte>(cells));
                Floats.View.SubView(place.Health, health.Length).CopyFromCPU(stream, new ReadOnlySpan<float>(health));
                Floats.View.SubView(place.Stain, stain.Length).CopyFromCPU(stream, new ReadOnlySpan<float>(stain));
                place.Version = grid.Version;
            }

            return true;
        }

        private bool TryFilled(VoxelContact.KernelFilled filled, AcceleratorStream stream, out PairSlots slots)
        {
            slots = default;
            var (count, bricks) = (Math.Max(1, filled.Count), Math.Max(1, filled.Bricks));
            var box = _filledSets.GetValue(filled, static _ => new FilledPlace());
            var known = box.Generation == _generation;
            // Ints: brick start, brick count, rank, rank index; floats: radius; vectors: centre, rank centre, brick centre.
            long ints = (2L * bricks) + (2L * count), vectors = (2L * count) + bricks;
            int intAt, floatAt, vectorAt;
            if (known)
            {
                (intAt, floatAt, vectorAt) = (box.Ints, box.Floats, box.Vectors);
            }
            else
            {
                if (!Reserve(ref _intsUsed, Ints.Length, ints, out intAt) || !Reserve(ref _floatsUsed, Floats.Length, bricks, out floatAt)
                    || !Reserve(ref _vectorsUsed, Vectors.Length, vectors, out vectorAt))
                {
                    return false;
                }

                (box.Generation, box.Ints, box.Floats, box.Vectors) = (_generation, intAt, floatAt, vectorAt);
                Up(Ints, intAt, filled.BrickStart, filled.Bricks);
                Up(Ints, intAt + bricks, filled.BrickCount, filled.Bricks);
                Up(Ints, intAt + (2 * bricks), filled.Rank, filled.Count);
                Up(Ints, intAt + (2 * bricks) + count, filled.RankIndex, filled.Count);
                Up(Floats, floatAt, filled.BrickRadius, filled.Bricks);
                UpVectors(vectorAt, filled.Center, filled.Count);
                UpVectors(vectorAt + count, filled.RankCenter, filled.Count);
                UpVectors(vectorAt + (2 * count), filled.BrickCenter, filled.Bricks);
            }

            (slots.Filled, slots.Bricks) = (filled.Count, filled.Bricks);
            (slots.BrickStart, slots.BrickCount, slots.Rank, slots.RankIndex) = (intAt, intAt + bricks, intAt + (2 * bricks), intAt + (2 * bricks) + count);
            slots.BrickRadius = floatAt;
            (slots.Center, slots.RankCenter, slots.BrickCenter) = (vectorAt, vectorAt + count, vectorAt + (2 * count));
            return true;

            void Up<T>(MemoryBuffer1D<T, Stride1D.Dense> pool, int at, T[] array, int length)
                where T : unmanaged
            {
                if (length > 0)
                {
                    pool.View.SubView(at, length).CopyFromCPU(stream, new ReadOnlySpan<T>(array, 0, length));
                }
            }

            void UpVectors(int at, Vector3[] array, int length)
            {
                if (length > 0)
                {
                    Vectors.View.SubView(at, length).CopyFromCPU(stream, MemoryMarshal.Cast<Vector3, KVec3>(new ReadOnlySpan<Vector3>(array, 0, length)));
                }
            }
        }

        private readonly ConditionalWeakTable<VoxelContact.KernelFilled, FilledPlace> _filledSets = new();

        private sealed class FilledPlace
        {
            public int Generation, Ints, Floats, Vectors;
        }

        private enum PoolKind
        {
            Bytes,
            Floats,
        }

        private bool TryObject(object key, long length, PoolKind kind, Action<int> upload, out int offset)
        {
            var box = _objects.GetValue(key, static _ => new StrongBox<(int, int)>((0, 0)));
            if (box.Value.Generation == _generation)
            {
                offset = box.Value.Offset;
                return true;
            }

            var reserved = kind == PoolKind.Bytes ? Reserve(ref _bytesUsed, Bytes.Length, length, out offset) : Reserve(ref _floatsUsed, Floats.Length, length, out offset);
            if (!reserved)
            {
                return false;
            }

            upload(offset);
            box.Value = (_generation, offset);
            return true;
        }

        private static bool Reserve(ref long used, long capacity, long length, out int offset)
        {
            length = Math.Max(1, length);
            if (used + length > capacity)
            {
                offset = 0;
                return false;
            }

            offset = (int)used;
            used += length;
            return true;
        }

        public void Dispose()
        {
            Bytes.Dispose();
            Floats.Dispose();
            Ints.Dispose();
            Vectors.Dispose();
        }

        private sealed class GridPlace
        {
            public int Generation, Material, Health, Stain, Version = int.MinValue;
        }
    }

    /// <summary>
    /// The scratch every pair of a list shares on the device (one set: a list runs one pair after another), sized for the largest pair, and the
    /// device's own marks (each pair takes as many as the CPU's would; a stamp array is cleared when its marks would run past int.MaxValue).
    /// </summary>
    private sealed class Scratch : IDisposable
    {
        public enum Mark
        {
            Broken,
            Stamp,
            Lead,
            Bin,
            Cut,
            Normal,
        }

        private readonly int[] _marks = new int[6];
        private readonly List<IDisposable> _all = [];

        // Sizes: c = candidate cells (the largest probe's filled cells), fb = the probe's filled bricks, ids = the lattice of candidate bricks,
        // m = candidate bricks, pc / fc = probe / field cells, bins and counts = the heightfield's.
        private readonly Grown<int> _brickState, _met, _cellIndex, _lazyStart, _lazyCount, _shared, _countById, _idOfSlot, _used, _fill, _start, _slots, _clearAt,
            _brickShared, _clearSpan, _brickLive, _positionStamp, _slotField, _brokenStamp, _groupCounts, _hitSlot, _hitField, _counts, _leadStamp, _order,
            _slotBin, _patchBu, _patchBw, _materialCount, _keyU, _keyW, _binU, _binW, _binStamp, _binAt, _cellStamp, _probeCutStamp, _fieldCutStamp,
            _faceStamp, _depthStamp, _depthIndex, _binOrder, _faceCells, _entryCell, _entryOuter, _entryOrder, _frontKeyDepth, _frontKeyCell;

        private readonly Grown<float> _radius, _front, _lead, _slotLead, _patchFront, _hitStrength, _binStrength, _distinct, _entryDepth, _pushPoints, _state;
        private readonly Grown<byte> _frontMaterial, _leadMaterial, _patchProbe, _patchField, _brokenWas;
        private readonly Grown<KVec3> _threadLo, _threadHi, _cellCenter, _center, _position, _hitAt;
        private readonly Grown<ulong> _found, _live;

        public Scratch(Accelerator accelerator)
        {
            Grown<int> I(long n) => Add(new Grown<int>(accelerator, n));
            Grown<float> F(long n) => Add(new Grown<float>(accelerator, n));
            Grown<byte> B(long n) => Add(new Grown<byte>(accelerator, n));
            Grown<KVec3> V(long n) => Add(new Grown<KVec3>(accelerator, n));
            Grown<ulong> U(long n) => Add(new Grown<ulong>(accelerator, n));
            const int Cells = 1024, Bricks = 64, Field = 4096, Bins = 256;
            (_brickState, _met, _cellIndex, _lazyStart, _lazyCount, _shared) = (I(Bricks), I(Cells), I(Cells), I(Bricks), I(Bricks), I(2));
            (_countById, _idOfSlot, _used, _fill, _start, _slots, _clearAt) = (I(Bricks), I(Cells), I(Bricks), I(Bricks), I(Bricks + 1), I(Cells), I(Bricks + 1));
            (_brickShared, _clearSpan, _brickLive, _positionStamp, _slotField, _brokenStamp) = (I(1), I(Bricks + 1), I(Bricks), I(Cells), I(Cells), I(Field));
            (_groupCounts, _hitSlot, _hitField, _counts, _leadStamp, _order) = (I(CudaContact.GroupSize + 1), I(Cells), I(Cells), I(1024), I(Bins), I(Bins));
            (_slotBin, _patchBu, _patchBw, _materialCount, _keyU, _keyW, _binU, _binW) = (I(Cells), I(Bins), I(Bins), I(256), I(Cells), I(Cells), I(Cells), I(Cells));
            (_binStamp, _binAt, _cellStamp, _probeCutStamp, _fieldCutStamp) = (I(BinCapacity), I(BinCapacity), I(Field), I(Cells), I(Field));
            (_faceStamp, _depthStamp, _depthIndex, _binOrder, _faceCells) = (I(Field), I(Field), I(Field), I(Bins), I(Field));
            (_entryCell, _entryOuter, _entryOrder) = (I(Field), I(Field), I(Field));
            (_frontKeyDepth, _frontKeyCell) = (I(Bins), I(Bins));
            Events = I((long)InitialEvents * RunKernel.EventSize);
            (_radius, _front, _lead, _slotLead, _patchFront) = (F(Bricks + 1), F(Bins), F(Bins), F(Cells), F(Bins));
            (_hitStrength, _binStrength, _distinct, _entryDepth, _pushPoints, _state) = (F(Cells), F(Cells), F(Cells), F(Field), F(3 * Cells), F(RunKernel.StateSize));
            (_frontMaterial, _leadMaterial, _patchProbe, _patchField, _brokenWas) = (B(Bins), B(Bins), B(Bins), B(Bins), B(Field));
            (_threadLo, _threadHi, _cellCenter, _center, _position, _hitAt) = (V(CudaContact.GroupSize), V(CudaContact.GroupSize), V(Cells), V(Bricks + 1), V(Cells), V(Cells));
            (_found, _live) = (U(Cells / 64), U(Cells / 64));
        }

        private T Add<T>(T buffer)
            where T : IDisposable
        {
            _all.Add(buffer);
            return buffer;
        }

        public Grown<int> Events { get; }

        public int EventCapacity => (int)(Events.Length / RunKernel.EventSize);

        /// <summary>The heightfield's bins (front, probe front, patch, held order) and summed counts the buffers hold.</summary>
        public int Bins => (int)Math.Min(Math.Min(Math.Min(_front.Length, _leadStamp.Length), _binOrder.Length), Math.Min(_frontKeyDepth.Length, _frontKeyCell.Length));

        public int Counts => (int)_counts.Length;

        /// <summary>The first of <paramref name="count"/> marks of <paramref name="kind"/> that no stamp holds yet.</summary>
        public int Take(Mark kind, int count)
        {
            ref var mark = ref _marks[(int)kind];
            if (mark > int.MaxValue - count - 1)
            {
                foreach (var stamp in StampsOf(kind))
                {
                    stamp.Clear();
                }

                mark = 0;
            }

            var first = mark + 1;
            mark += count;
            return first;
        }

        private IEnumerable<Grown<int>> StampsOf(Mark kind) => kind switch
        {
            Mark.Broken => [_brokenStamp],
            Mark.Stamp => [_positionStamp],
            Mark.Lead => [_leadStamp],
            Mark.Bin => [_binStamp],
            Mark.Cut => [_probeCutStamp, _fieldCutStamp, _faceStamp, _depthStamp],
            _ => [_cellStamp],
        };

        /// <summary>Sizes the scratch for every near pair of the list.</summary>
        public void Ensure(IReadOnlyList<ContactPairInput> pairs)
        {
            int c = 1, fb = 1, ids = 1, m = 1, pc = 1, fc = 1;
            foreach (var input in pairs)
            {
                if (input.Pair.Far != 0)
                {
                    continue;
                }

                var filled = input.ProbeFilled!;
                var probe = input.Pair.Blow.Probe;
                var lattice = SetupKernel.LatticeSize(probe, SetupKernel.CandidateBrick);
                c = Math.Max(c, filled.Count);
                fb = Math.Max(fb, filled.Bricks);
                ids = Math.Max(ids, lattice);
                m = Math.Max(m, Math.Min(lattice, filled.Count));
                pc = Math.Max(pc, input.Probe!.KernelArrays().Cells.Length);
                fc = Math.Max(fc, input.Field!.KernelArrays().Cells.Length);
            }

            var words = (c + 63) >> 6;
            foreach (var (buffer, length) in new (Grown<int>, long)[]
            {
                (_brickState, fb), (_met, c), (_cellIndex, c), (_lazyStart, fb), (_lazyCount, fb), (_countById, ids), (_idOfSlot, c), (_used, m), (_fill, m),
                (_start, m + 1), (_slots, c), (_clearAt, m + 1), (_clearSpan, m + 1), (_brickLive, m), (_positionStamp, c), (_slotField, c), (_brokenStamp, fc),
                (_hitSlot, c), (_hitField, c), (_slotBin, c), (_keyU, c), (_keyW, c), (_binU, c), (_binW, c), (_cellStamp, fc), (_probeCutStamp, pc),
                (_fieldCutStamp, fc), (_faceStamp, fc), (_depthStamp, fc), (_depthIndex, fc), (_faceCells, fc), (_entryCell, fc), (_entryOuter, fc), (_entryOrder, fc),
            })
            {
                buffer.Ensure(length);
            }

            _radius.Ensure(m + 1);
            _slotLead.Ensure(c);
            _hitStrength.Ensure(c);
            _binStrength.Ensure(c);
            _distinct.Ensure(c);
            _entryDepth.Ensure(fc);
            _pushPoints.Ensure(3L * c);
            _brokenWas.Ensure(fc);
            _cellCenter.Ensure(c);
            _center.Ensure(m + 1);
            _position.Ensure(c);
            _hitAt.Ensure(c);
            _found.Ensure(words);
            _live.Ensure(words);
        }

        /// <summary>Grows the heightfield's buffers to <paramref name="bins"/> bins and <paramref name="counts"/> summed counts.</summary>
        public void EnsureBins(int bins, int counts)
        {
            foreach (var b in new[] { _leadStamp, _order, _patchBu, _patchBw, _binOrder, _frontKeyDepth, _frontKeyCell })
            {
                b.Ensure(bins);
            }

            foreach (var b in new[] { _front, _lead, _patchFront })
            {
                b.Ensure(bins);
            }

            foreach (var b in new[] { _frontMaterial, _leadMaterial, _patchProbe, _patchField })
            {
                b.Ensure(bins);
            }

            _counts.Ensure(counts);
        }

        /// <summary>The scratch views every pair shares (the grids' views are the pair's: <see cref="DevicePairs.Take"/>).</summary>
        public PairKernel.Views<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>, GpuView<ulong>, GpuView<int>> Views()
        {
            var v = default(PairKernel.Views<GpuView<int>, GpuView<float>, GpuView<byte>, GpuView<KVec3>, GpuView<ulong>, GpuView<int>>);
            v.C.BrickState = _brickState.View;
            v.C.Met = _met.View;
            v.C.Found = _found.View;
            v.C.ThreadLo = _threadLo.View;
            v.C.ThreadHi = _threadHi.View;
            v.C.CellIndex = _cellIndex.View;
            v.C.CellCenter = _cellCenter.View;
            v.C.LazyStart = _lazyStart.View;
            v.C.LazyCount = _lazyCount.View;
            v.C.Shared = _shared.View;
            v.B.CellIndex = _cellIndex.View;
            v.B.CellCenter = _cellCenter.View;
            v.B.CountById = _countById.View;
            v.B.IdOfSlot = _idOfSlot.View;
            v.B.Used = _used.View;
            v.B.Fill = _fill.View;
            v.B.Start = _start.View;
            v.B.Slots = _slots.View;
            v.B.ClearAt = _clearAt.View;
            v.B.Center = _center.View;
            v.B.Radius = _radius.View;
            v.BrickShared = _brickShared.View;
            ref var o = ref v.V.O;
            o.BrickStart = _start.View;
            o.BrickSlots = _slots.View;
            o.BrickClearAt = _clearAt.View;
            o.BrickClearSpan = _clearSpan.View;
            o.BrickCenter = _center.View;
            o.BrickRadius = _radius.View;
            o.BrickLive = _brickLive.View;
            o.CellIndex = _cellIndex.View;
            o.CellCenter = _cellCenter.View;
            o.Position = _position.View;
            o.PositionStamp = _positionStamp.View;
            o.SlotField = _slotField.View;
            o.Live = _live.View;
            o.BrokenStamp = _brokenStamp.View;
            o.GroupCounts = _groupCounts.View;
            o.HitSlot = _hitSlot.View;
            o.HitField = _hitField.View;
            o.HitAt = _hitAt.View;
            ref var p = ref v.V.P;
            p.BrickStart = _start.View;
            p.BrickSlots = _slots.View;
            p.BrickLive = _brickLive.View;
            p.BrickCenter = _center.View;
            p.BrickRadius = _radius.View;
            p.Live = _live.View;
            p.CellIndex = _cellIndex.View;
            p.PositionStamp = _positionStamp.View;
            p.CellCenter = _cellCenter.View;
            p.Position = _position.View;
            p.Front = _front.View;
            p.FrontMaterial = _frontMaterial.View;
            p.Counts = _counts.View;
            p.FrontKeyDepth = _frontKeyDepth.View;
            p.FrontKeyCell = _frontKeyCell.View;
            p.Lead = _lead.View;
            p.LeadMaterial = _leadMaterial.View;
            p.LeadStamp = _leadStamp.View;
            p.Order = _order.View;
            p.SlotBin = _slotBin.View;
            p.SlotLead = _slotLead.View;
            p.GroupCounts = _groupCounts.View;
            p.PatchBu = _patchBu.View;
            p.PatchBw = _patchBw.View;
            p.PatchFront = _patchFront.View;
            p.PatchProbe = _patchProbe.View;
            p.PatchField = _patchField.View;
            ref var h = ref v.V.H;
            h.HitSlot = _hitSlot.View;
            h.HitField = _hitField.View;
            h.HitAt = _hitAt.View;
            h.CellIndex = _cellIndex.View;
            h.BrokenStamp = _brokenStamp.View;
            h.BrokenWas = _brokenWas.View;
            h.MaterialCount = _materialCount.View;
            h.KeyU = _keyU.View;
            h.KeyW = _keyW.View;
            h.BinU = _binU.View;
            h.BinW = _binW.View;
            h.HitStrength = _hitStrength.View;
            h.BinStrength = _binStrength.View;
            h.Distinct = _distinct.View;
            h.BinStamp = _binStamp.View;
            h.BinAt = _binAt.View;
            h.CellStamp = _cellStamp.View;
            ref var r = ref v.V.R;
            r.ProbeCutStamp = _probeCutStamp.View;
            r.FieldCutStamp = _fieldCutStamp.View;
            r.FaceStamp = _faceStamp.View;
            r.DepthStamp = _depthStamp.View;
            r.DepthIndex = _depthIndex.View;
            r.BinOrder = _binOrder.View;
            r.FaceCells = _faceCells.View;
            r.EntryCell = _entryCell.View;
            r.EntryOuter = _entryOuter.View;
            r.EntryOrder = _entryOrder.View;
            r.EntryDepth = _entryDepth.View;
            r.PushPoints = _pushPoints.View;
            r.State = _state.View;
            r.Events = Events.View;
            v.V.L.Start = _lazyStart.View;
            v.V.L.Count = _lazyCount.View;
            return v;
        }

        public void Dispose()
        {
            foreach (var buffer in _all)
            {
                buffer.Dispose();
            }
        }
    }
}
