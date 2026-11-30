namespace Aigis.Physics.Voxels.Kernels;

#pragma warning disable CA1051 // Kernel structs are plain fields: ILGPU passes them to the GPU by value, field for field.

/// <summary>
/// One pair of grids swept over a step, and a list of pairs resolved up to the first that touches (docs/plans/GPU_VOXEL_PLAN.md §7 段 B-1):
/// <see cref="One"/> is a pair's whole contact in kernel form (<see cref="SetupKernel.Candidates"/> → <see cref="SetupKernel.Bricks"/> →
/// <see cref="RunKernel.Blow"/>), <see cref="Run"/> the list (VoxelContact.ResolveFirst). The CPU runs a pair as one thread: <see cref="Prepare"/>, its pose table (only for a pair with candidates), <see cref="RunKernel.Blow"/> — the steps of <see cref="One"/> (keep the two in step);
/// the GPU runs <see cref="Run"/> over a whole list in one submission, each pair's views taken from the device's grid pools (<see cref="ISource{TI,TF,TB,TV,TU,TE}"/>).
/// What only the CPU can make (the probe's poses: the matrix inverse and decomposition, atan2, sin, cos; the bodies' copies; the marks and the
/// buffers' sizes) comes in per pair (<see cref="Pair"/>).
/// </summary>
public static class PairKernel
{
    /// <summary>One pair's constants: whether the CPU found the two far apart all step (nothing to sweep), the candidate search's and the blow's.</summary>
    public struct Pair
    {
        /// <summary>1 when the two never come near each other this step (VoxelContact's Far): the pair misses before any cell is looked at.</summary>
        public int Far;

        public SetupKernel.CandidateConsts Candidates;

        /// <summary>The blow's constants, all but what the candidates decide (<see cref="Prepare"/> sets the cell and brick counts, the swept box and the lazy bricks).</summary>
        public RunKernel.Consts Blow;
    }

    /// <summary>All the views one pair reads and writes: the candidate search's, the bricks' (and their one shared slot), the blow's. The candidates'
    /// outputs (cells, lazy bricks) and the bricks' are the same arrays the blow's views read.</summary>
    public struct Views<TI, TF, TB, TV, TU, TE>
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TE : struct, IKView<int>
    {
        public SetupKernel.CandidateViews<TI, TF, TV, TU> C;
        public SetupKernel.BrickViews<TI, TF, TV> B;
        public TI BrickShared;
        public RunKernel.Views<TI, TF, TB, TV, TU, TE> V;
    }

    /// <summary>What one pair came to: the blow (<see cref="RunKernel.Missed"/> for a far pair or one without candidates), whether it was near, its
    /// candidates and bricks.</summary>
    public struct Outcome
    {
        public RunKernel.BlowResult Blow;
        public int Near, Candidates, Bricks;
    }

    /// <summary>
    /// The pair's candidates and their bricks, and the blow's constants completed from them (<paramref name="blow"/>): the cell and brick counts, the
    /// swept box, the lazy bricks. Returns the outcome so far (a miss when the pair is far or has no candidates: then the blow is not to run).
    /// Every thread calls it with the same arguments.
    /// </summary>
    public static Outcome Prepare<TI, TF, TB, TV, TU, TE, TG>(in Pair pair, ref Views<TI, TF, TB, TV, TU, TE> v, out RunKernel.Consts blow, TG g)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TE : struct, IKView<int>
        where TG : struct, IKGroup
    {
        blow = pair.Blow;
        var o = default(Outcome);
        o.Blow.Kind = RunKernel.Missed;
        o.Blow.First = -1;
        if (pair.Far != 0)
        {
            return o;
        }

        o.Near = 1;
        var found = SetupKernel.Candidates(pair.Candidates, ref v.C, g);
        o.Candidates = found.Count;
        if (found.Count == 0)
        {
            o.Blow.ScanSamples = blow.Samples + 1; // every sample counts as looked at (the CPU's count before the kernel took the candidates)
            return o;
        }

        var bricks = SetupKernel.Bricks(blow.Probe, found.Count, ref v.B, ref v.BrickShared, g);
        o.Bricks = bricks;
        blow.Overlap.CellCount = found.Count;
        blow.Overlap.BrickCount = bricks;
        blow.Patch.CellCount = found.Count;
        blow.Patch.BrickCount = bricks;
        blow.ReachLo = found.ReachLo;
        blow.ReachHi = found.ReachHi;
        blow.LazyCount = found.Lazy;
        return o;
    }

    /// <summary>One pair's whole contact: <see cref="Prepare"/>, then <see cref="RunKernel.Blow"/> when there are candidates. Every thread calls it with the same arguments.</summary>
    public static Outcome One<TI, TF, TB, TV, TU, TE, TG>(in Pair pair, ref Views<TI, TF, TB, TV, TU, TE> v, TG g)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TE : struct, IKView<int>
        where TG : struct, IKGroup
    {
        var o = Prepare(pair, ref v, out var blow, g);
        if (o.Candidates > 0)
        {
            o.Blow = RunKernel.Blow(blow, ref v.V, g);
        }

        return o;
    }

    /// <summary>Where a list's pairs and their views come from (the GPU: per-pair constants and offsets into the device's grid pools).
    /// Every thread asks for the same pair.</summary>
    public interface ISource<TI, TF, TB, TV, TU, TE>
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TE : struct, IKView<int>
    {
        public int Count { get; }

        public void Take(int p, out Pair pair, out Views<TI, TF, TB, TV, TU, TE> views);
    }

    /// <summary>
    /// Diagnostic only (MINIRING_GPU_TRACE=2): the first <paramref name="upTo"/> pairs' candidate search (mode 1) or candidate search and bricks
    /// (mode 2), nothing else, to time what the contact's set-up costs on the device apart from the blow. It writes scratch only; the answer is
    /// returned so the work is not optimised away.
    /// </summary>
    public static int Phases<TS, TI, TF, TB, TV, TU, TE, TG>(ref TS source, int mode, int upTo, TG g)
        where TS : struct, ISource<TI, TF, TB, TV, TU, TE>
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TE : struct, IKView<int>
        where TG : struct, IKGroup
    {
        var total = 0;
        var count = Math.Min(source.Count, upTo);
        for (var p = 0; p < count; p++)
        {
            source.Take(p, out var pair, out var views);
            if (pair.Far != 0 || mode == 0)
            {
                continue;
            }

            if (mode >= 3)
            {
                var o = Prepare(pair, ref views, out var blow, g);
                if (o.Candidates > 0)
                {
                    blow.Diag = mode <= 5 ? mode - 2 : mode; // 3: to the scan's end, 4: to the heightfield's, 5: through the first sample's give and patch, 6: through the face's normal, 7: through the reach box
                    total += RunKernel.Blow(blow, ref views.V, g).First;
                }

                continue;
            }

            var found = SetupKernel.Candidates(pair.Candidates, ref views.C, g);
            total += found.Count;
            if (mode >= 2 && found.Count > 0)
            {
                total += SetupKernel.Bricks(pair.Blow.Probe, found.Count, ref views.B, ref views.BrickShared, g);
            }
        }

        return total;
    }

    /// <summary>What <see cref="Run"/> found: the first pair that did not miss (−1: none) and its outcome, and the misses' counts before it (the step
    /// profile's: near pairs, candidates, scanned samples, chunks skipped and tested).</summary>
    public struct Found
    {
        public int Index;
        public Outcome Outcome;
        public int Near, Candidates, ScanSamples, ScanCleared, ScanTested;
    }

    /// <summary>
    /// The pairs from <paramref name="from"/> on, in order, up to the first that does not miss (VoxelContact.ResolveFirst): a touch, or a blow the
    /// buffers cannot hold (<see cref="RunKernel.Grow"/>: nothing written; the caller grows them and runs again from that pair), or a bad bin. A pair
    /// that misses writes nothing but scratch and marks, so the touches come in the order of resolving the pairs one by one. Every thread calls it.
    /// </summary>
    public static Found Run<TS, TI, TF, TB, TV, TU, TE, TG>(ref TS source, int from, TG g)
        where TS : struct, ISource<TI, TF, TB, TV, TU, TE>
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TE : struct, IKView<int>
        where TG : struct, IKGroup
    {
        var found = default(Found);
        found.Index = -1;
        var count = source.Count;
        for (var p = from; p < count; p++)
        {
            source.Take(p, out var pair, out var views);
            var o = One(pair, ref views, g);
            if (o.Blow.Kind != RunKernel.Missed)
            {
                found.Index = p;
                found.Outcome = o;
                return found;
            }

            found.Near += o.Near;
            found.Candidates += o.Candidates;
            found.ScanSamples += o.Blow.ScanSamples;
            found.ScanCleared += o.Blow.ScanCleared;
            found.ScanTested += o.Blow.ScanTested;
        }

        return found;
    }
}
