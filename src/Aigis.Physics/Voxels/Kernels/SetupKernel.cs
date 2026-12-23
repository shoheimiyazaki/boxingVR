using System.Runtime.CompilerServices;

namespace Aigis.Physics.Voxels.Kernels;

#pragma warning disable CA1051 // Kernel structs are plain fields: ILGPU passes them to the GPU by value, field for field.

/// <summary>
/// The cell-level preparation of a sweep (VoxelContact's Sweep constructor) in kernel form (docs/plans/GPU_VOXEL_PLAN.md §7 段 A-5 の 4):
/// <list type="bullet">
/// <item><see cref="Fill"/>: a grid's filled cells grouped into bricks of <see cref="FilledBrick"/> cells a side (VoxelContact's FilledCells; a
/// per-grid cache, rebuilt when the cells change).</item>
/// <item><see cref="Candidates"/>: the probe cells whose path can meet the field's box this step (the bricks' spheres first, then the cells).</item>
/// <item><see cref="Bricks"/>: the candidates grouped by place into bricks of <see cref="CandidateBrick"/> cells a side, for the scan.</item>
/// <item><see cref="MayTouch"/>: the cheap test on the two grids' spheres before a pair is swept at all (BoxingGame's MayTouch).</item>
/// </list>
/// The probe's poses (in the field's frame) come in from the CPU: they take the matrix inverse and decomposition, atan2, sin and cos, which do not
/// match on the GPU (the same reason <see cref="RunKernel"/> takes the pose table). Every float is the same as the System.Numerics code it
/// replaced (<see cref="KMath"/>): the match checksums do not move.
/// </summary>
public static class SetupKernel
{
    /// <summary>Cells per side of a brick of a grid's filled cells (VoxelContact's BrickSize).</summary>
    public const int FilledBrick = 8;

    /// <summary>Probe cells per side of a brick of candidates (VoxelContact's BrickSide).</summary>
    public const int CandidateBrick = 4;

    /// <summary>Slack [m] on the test that a brick lies inside the field's box: far above float rounding, far below a cell.</summary>
    public const float InsideSlack = 1e-4f;

    /// <summary>Slack [m] added to a candidate brick's radius so float rounding of the rotated centre can never skip a brick that holds a cell inside the field.</summary>
    public const float ChunkSlack = 1e-4f;

    /// <summary>The bricks of the lattice of <paramref name="side"/>-cell bricks over a grid.</summary>
    public static int LatticeSize(in KGrid grid, int side) => ((grid.Dx + side - 1) / side) * ((grid.Dy + side - 1) / side) * ((grid.Dz + side - 1) / side);

    // ---- MayTouch -------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Whether two bodies can come near each other over the step (BoxingGame's MayTouch, bit for bit): the nearer of the two gaps between their
    /// positions (before and now), less how far both moved and <paramref name="slack"/>, is within <paramref name="reach"/> (the two grids' spheres).
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool MayTouch(KVec3 aBefore, KVec3 aNow, KVec3 bBefore, KVec3 bNow, float reach, float slack)
    {
        var moved = Distance(aBefore, aNow) + Distance(bBefore, bNow) + slack;
        var gap = MathF.Min(Distance(aBefore, bBefore), Distance(aNow, bNow));
        return gap - moved <= reach;
    }

    /// <summary><c>Vector3.Distance(a, b)</c>, bit for bit (the length of the difference).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Distance(KVec3 a, KVec3 b) => KMath.Length(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

    // ---- Fill: a grid's filled cells by brick ---------------------------------------------------------------------------------------

    /// <summary>The arrays <see cref="Fill"/> reads and writes (filled cells: as many as <see cref="CountFilled"/> counts; bricks: up to the lattice or the cells, whichever is fewer).</summary>
    public struct FillViews<TI, TB, TF, TV>
        where TI : struct, IKView<int>
        where TB : struct, IKView<byte>
        where TF : struct, IKView<float>
        where TV : struct, IKView<KVec3>
    {
        /// <summary>The grid's materials by cell index.</summary>
        public TB Material;

        /// <summary>Scratch: the brick number of each lattice brick (−1 none; left all −1 on return), each brick's lattice brick, each filled
        /// cell's brick (cell order), each brick's fill and its cells' least and greatest centres.</summary>
        public TI Lattice, BrickKey, BrickOfCell, BrickFill;
        public TV BrickLow, BrickHigh;

        /// <summary>Out: per brick (in the order they first appear in cell order), its first cell, its count and its sphere (grid frame).</summary>
        public TI BrickStart, BrickCount;
        public TV BrickCenter;
        public TF BrickRadius;

        /// <summary>Out: per filled cell, grouped by brick (cells in index order within a brick): its index, its centre, and where it sits in cell order.</summary>
        public TI Index, Rank;
        public TV Center;

        /// <summary>Out: per filled cell in cell order: its index and centre.</summary>
        public TI RankIndex;
        public TV RankCenter;
    }

    /// <summary>How many cells of <paramref name="grid"/> are filled (one thread's count: the CPU sizes the arrays of <see cref="Fill"/> from it).</summary>
    public static int CountFilled<TB>(in KGrid grid, TB material)
        where TB : struct, IKView<byte>
    {
        var cells = grid.Dx * grid.Dy * grid.Dz;
        var count = 0;
        for (var i = 0; i < cells; i++)
        {
            if (material[i] != 0)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// The grid's filled cells grouped by brick (VoxelContact's FilledCells, the same arrays bit for bit): cells walked in index order, bricks
    /// numbered in the order they first appear, cells within a brick in index order. Returns the bricks. Numbering the bricks is in order, so it is
    /// thread 0's; the bricks' spheres are the group's. Every thread calls it with the same arguments.
    /// </summary>
    public static int Fill<TI, TB, TF, TV, TG>(in KGrid grid, ref FillViews<TI, TB, TF, TV> v, ref TI shared, TG g)
        where TI : struct, IKView<int>
        where TB : struct, IKView<byte>
        where TF : struct, IKView<float>
        where TV : struct, IKView<KVec3>
        where TG : struct, IKGroup
    {
        var (bx, by) = ((grid.Dx + FilledBrick - 1) / FilledBrick, (grid.Dy + FilledBrick - 1) / FilledBrick);
        var cells = grid.Dx * grid.Dy * grid.Dz;
        if (g.Id == 0)
        {
            // Count each brick's cells, numbering the bricks as they first appear.
            var bricks = 0;
            var n = 0;
            for (var i = 0; i < cells; i++)
            {
                if (v.Material[i] == 0)
                {
                    continue;
                }

                var (x, y, z) = Coordinates(grid, i);
                var key = (x / FilledBrick) + (bx * ((y / FilledBrick) + (by * (z / FilledBrick))));
                var id = v.Lattice[key];
                if (id < 0)
                {
                    id = bricks++;
                    v.Lattice[key] = id;
                    v.BrickKey[id] = key;
                    v.BrickCount[id] = 0;
                }

                v.BrickCount[id] = v.BrickCount[id] + 1;
                v.BrickOfCell[n++] = id;
            }

            var start = 0;
            for (var k = 0; k < bricks; k++)
            {
                v.BrickStart[k] = start;
                start += v.BrickCount[k];
                v.BrickFill[k] = 0;
                v.BrickLow[k] = new KVec3(float.MaxValue, float.MaxValue, float.MaxValue);
                v.BrickHigh[k] = new KVec3(float.MinValue, float.MinValue, float.MinValue);
            }

            n = 0;
            for (var i = 0; i < cells; i++)
            {
                if (v.Material[i] == 0)
                {
                    continue;
                }

                var (x, y, z) = Coordinates(grid, i);
                var c = grid.CellCenter(x, y, z);
                var id = v.BrickOfCell[n];
                var fill = v.BrickFill[id];
                v.BrickFill[id] = fill + 1;
                var at = v.BrickStart[id] + fill;
                v.Index[at] = i;
                v.Center[at] = c;
                v.Rank[at] = n;
                v.RankIndex[n] = i;
                v.RankCenter[n] = c;
                v.BrickLow[id] = KMath.Min(v.BrickLow[id], c);
                v.BrickHigh[id] = KMath.Max(v.BrickHigh[id], c);
                n++;
            }

            shared[0] = bricks;
        }

        g.Barrier();
        var count = shared[0];
        for (var k = g.Id; k < count; k += g.Size)
        {
            var (lo, hi) = (v.BrickLow[k], v.BrickHigh[k]);
            v.BrickCenter[k] = KMath.Scale(KMath.Add(lo, hi), 0.5f);
            v.BrickRadius[k] = 0.5f * Distance(lo, hi);
            v.Lattice[v.BrickKey[k]] = -1; // back to empty for the next grid
        }

        g.Barrier();
        return count;
    }

    /// <summary><c>VoxelGrid.Coordinates(index)</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static (int X, int Y, int Z) Coordinates(in KGrid grid, int index)
    {
        var x = index % grid.Dx;
        var rest = index / grid.Dx;
        return (x, rest % grid.Dy, rest / grid.Dy);
    }

    // ---- Candidates --------------------------------------------------------------------------------------------------------------------

    /// <summary>What <see cref="Candidates"/> needs: the field's box widened by a cell of each grid, how far a path bows out between the four
    /// poses, the probe's poses (field frame) at the start, the middle, the end and a half step past the look-ahead, the filled set's size.</summary>
    public struct CandidateConsts
    {
        public KVec3 Half;
        public float Bow;
        public KPath4 Path;
        public int Bricks, Cells;
    }

    /// <summary>The arrays <see cref="Candidates"/> reads and writes.</summary>
    public struct CandidateViews<TI, TF, TV, TU>
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
    {
        /// <summary>The probe's filled set (<see cref="Fill"/>).</summary>
        public TI BrickStart, BrickCount, Rank, RankIndex;
        public TV BrickCenter, Center, RankCenter;
        public TF BrickRadius;

        /// <summary>Scratch: each brick's verdict (<see cref="Missed"/>, <see cref="Whole"/>, or <see cref="Tested"/>), the met flags by rank (cell order),
        /// (as long as the filled set; <see cref="Found"/> is no longer used, kept for the views' shape), each thread's part of the reach box.</summary>
        public TI BrickState, Met;
        public TU Found;
        public TV ThreadLo, ThreadHi;

        /// <summary>Out: the candidates in cell order (index, centre), and the bricks taken whole (first cell and count in <see cref="Center"/>).</summary>
        public TI CellIndex;
        public TV CellCenter;
        public TI LazyStart, LazyCount;

        /// <summary>Scratch (2 ints): thread 0 hands the count and the bricks taken whole to the group (the reach box goes in <see cref="ThreadLo"/>[0], <see cref="ThreadHi"/>[0]).</summary>
        public TI Shared;
    }

    /// <summary>A brick's verdict in <see cref="CandidateViews{TI,TF,TV,TU}.BrickState"/>: its sphere's path misses the box, it is taken whole, or its
    /// cells were tested (plus how many met).</summary>
    public const int Missed = -2, Whole = -1, Tested = 0;

    /// <summary>What <see cref="Candidates"/> found: how many cells, how many bricks were taken whole, the box (field frame) the tested cells sweep through.</summary>
    public struct CandidateResult
    {
        public int Count, Lazy;
        public KVec3 ReachLo, ReachHi;
    }

    /// <summary>
    /// The probe cells that can come near the field's box at all during the sweep (VoxelContact's Candidates, bit for bit): each cell's path,
    /// sampled at the four poses, boxed and widened by how far a turning path bows out between them, must meet the field's box. A brick whose
    /// sphere's path misses is skipped whole; one whose sphere starts inside the box is taken whole (its cells' part of the reach box is summed only
    /// if a contact needs it: <see cref="RunKernel"/>'s lazy bricks). The bricks and their cells are the group's; the cells are handed on in cell
    /// order (which cells are tried first decides what breaks first), by thread 0. Every thread calls it with the same arguments.
    /// </summary>
    public static CandidateResult Candidates<TI, TF, TV, TU, TG>(in CandidateConsts c, ref CandidateViews<TI, TF, TV, TU> v, TG g)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TG : struct, IKGroup
    {
        var half = c.Half;
        var bow = c.Bow;
        var lo = new KVec3(float.MaxValue, float.MaxValue, float.MaxValue);
        var hi = new KVec3(float.MinValue, float.MinValue, float.MinValue);
        var widenBow = new KVec3(bow, bow, bow);

        // The met flags by rank (cell order), cleared; each filled cell belongs to one brick, so the bricks' threads set them without racing.
        for (var r = g.Id; r < c.Cells; r += g.Size)
        {
            v.Met[r] = 0;
        }

        g.Barrier();
        for (var b = g.Id; b < c.Bricks; b += g.Size)
        {
            var centre = v.BrickCenter[b];
            var radius = v.BrickRadius[b];
            // The brick's box: the least and greatest of its four positions (the old running min and max from ±float.MaxValue gives the same
            // verdicts: min and max only pick, and ±float.MaxValue only differs from an infinite corner, which fails the test either way).
            g.PathBox(c.Path, centre, out var b0, out var blo, out var bhi);
            if (!Meets(half, blo, bhi, bow + radius))
            {
                v.BrickState[b] = Missed;
                continue;
            }

            var slack = (bow - radius) - InsideSlack;
            var (start, end) = (v.BrickStart[b], v.BrickStart[b] + v.BrickCount[b]);
            if (MathF.Abs(b0.X) <= half.X + slack && MathF.Abs(b0.Y) <= half.Y + slack && MathF.Abs(b0.Z) <= half.Z + slack)
            {
                v.BrickState[b] = Whole;
                for (var i = start; i < end; i++)
                {
                    v.Met[v.Rank[i]] = 1;
                }

                continue;
            }

            // Its cells tested one by one (or eight at a time, the same bits, where the group can).
            if (end > start && g.CellPaths(c.Path, half, bow, ref v.Center.At(start), end - start, ref v.Rank.At(start), ref v.Met.At(0), ref lo, ref hi))
            {
                v.BrickState[b] = Tested;
                continue;
            }

            for (var i = start; i < end; i++)
            {
                var cell = v.Center[i];
                g.PathBox(c.Path, cell, out _, out var plo, out var phi);
                if (Meets(half, plo, phi, bow))
                {
                    v.Met[v.Rank[i]] = 1;
                    lo = KMath.Min(lo, KMath.Sub(plo, widenBow));
                    hi = KMath.Max(hi, KMath.Add(phi, widenBow));
                }
            }

            v.BrickState[b] = Tested;
        }

        // The reach box: min and max are a total order on the floats (signed zeros included), so the threads' parts combine in any order (here
        // pairwise, halving the threads each round).
        v.ThreadLo[g.Id] = lo;
        v.ThreadHi[g.Id] = hi;
        g.Barrier();
        for (var stride = 1; stride < g.Size; stride <<= 1)
        {
            if ((g.Id & ((stride << 1) - 1)) == 0 && g.Id + stride < g.Size)
            {
                v.ThreadLo[g.Id] = KMath.Min(v.ThreadLo[g.Id], v.ThreadLo[g.Id + stride]);
                v.ThreadHi[g.Id] = KMath.Max(v.ThreadHi[g.Id], v.ThreadHi[g.Id + stride]);
            }

            g.Barrier();
        }

        // The cells met, in cell order: each thread takes a stretch of ranks and writes its cells from where the stretches before it end.
        var chunk = (c.Cells + g.Size - 1) / g.Size;
        var from = Math.Min(c.Cells, g.Id * chunk);
        var to = Math.Min(c.Cells, from + chunk);
        var mine = 0;
        for (var r = from; r < to; r++)
        {
            mine += v.Met[r];
        }

        var at = g.ExclusiveSum(mine, out var found);
        for (var r = from; r < to; r++)
        {
            if (v.Met[r] != 0)
            {
                v.CellIndex[at] = v.RankIndex[r];
                v.CellCenter[at] = v.RankCenter[r];
                at++;
            }
        }

        // The bricks taken whole, in brick order (the same way).
        var brickChunk = (c.Bricks + g.Size - 1) / g.Size;
        var brickFrom = Math.Min(c.Bricks, g.Id * brickChunk);
        var brickTo = Math.Min(c.Bricks, brickFrom + brickChunk);
        var whole = 0;
        for (var b = brickFrom; b < brickTo; b++)
        {
            whole += v.BrickState[b] == Whole ? 1 : 0;
        }

        var lazyAt = g.ExclusiveSum(whole, out var lazy);
        for (var b = brickFrom; b < brickTo; b++)
        {
            if (v.BrickState[b] == Whole)
            {
                v.LazyStart[lazyAt] = v.BrickStart[b];
                v.LazyCount[lazyAt] = v.BrickCount[b];
                lazyAt++;
            }
        }

        g.Barrier();
        var result = default(CandidateResult);
        result.Count = found;
        result.Lazy = lazy;
        result.ReachLo = v.ThreadLo[0];
        result.ReachHi = v.ThreadHi[0];
        g.Barrier(); // nobody writes the reach box's slots again before every thread has read them
        return result;
    }

    /// <summary>Whether the box from <paramref name="lo"/> to <paramref name="hi"/>, widened by <paramref name="widen"/>, meets the box of <paramref name="half"/> at the origin.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool Meets(KVec3 half, KVec3 lo, KVec3 hi, float widen) =>
        lo.X - widen <= half.X && hi.X + widen >= -half.X && lo.Y - widen <= half.Y && hi.Y + widen >= -half.Y && lo.Z - widen <= half.Z && hi.Z + widen >= -half.Z;

    // ---- Bricks of candidates ------------------------------------------------------------------------------------------------------------

    /// <summary>The arrays <see cref="Bricks"/> reads and writes.</summary>
    public struct BrickViews<TI, TF, TV>
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TV : struct, IKView<KVec3>
    {
        /// <summary>The candidates (probe grid's cell index and centre per slot).</summary>
        public TI CellIndex;
        public TV CellCenter;

        /// <summary>Scratch: per lattice brick its count, then its number (all 0 on entry and on return); per slot its lattice brick; per brick its
        /// lattice brick (in the order they first appear) and its fill.</summary>
        public TI CountById, IdOfSlot, Used, Fill;

        /// <summary>Out: per brick its first slot in <see cref="Slots"/> (bricks + 1), the slots, its sphere (probe frame), its clear sample (none yet).</summary>
        public TI Start, Slots, ClearAt;
        public TV Center;
        public TF Radius;
    }

    /// <summary>
    /// The candidates grouped by place into bricks of <see cref="CandidateBrick"/> probe cells a side (VoxelContact's BuildBricks, bit for bit):
    /// bricks numbered in the order they first appear in slot order, slots within a brick in slot order, each brick's sphere around its cells'
    /// centres. Returns the bricks. The numbering is thread 0's; the spheres are the group's. Every thread calls it with the same arguments.
    /// </summary>
    public static int Bricks<TI, TF, TV, TG>(in KGrid probe, int count, ref BrickViews<TI, TF, TV> v, ref TI shared, TG g)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TV : struct, IKView<KVec3>
        where TG : struct, IKGroup
    {
        var (bx, by) = ((probe.Dx + CandidateBrick - 1) / CandidateBrick, (probe.Dy + CandidateBrick - 1) / CandidateBrick);

        // Each slot's lattice brick: independent of the others, so the group does them (the divisions are what thread 0's walk below would wait on).
        for (var s = g.Id; s < count; s += g.Size)
        {
            var (x, y, z) = Coordinates(probe, v.CellIndex[s]);
            v.IdOfSlot[s] = (x / CandidateBrick) + (bx * ((y / CandidateBrick) + (by * (z / CandidateBrick))));
        }

        g.Barrier();
        if (g.Id == 0)
        {
            // Count the cells of each brick, and number the bricks in the order they first appear.
            var used = 0;
            for (var s = 0; s < count; s++)
            {
                var id = v.IdOfSlot[s];
                var had = v.CountById[id];
                v.CountById[id] = had + 1;
                if (had == 0)
                {
                    v.Used[used++] = id;
                }
            }

            // Starts in that order; CountById becomes the brick's number (the counts are read back first).
            var start = 0;
            for (var b = 0; b < used; b++)
            {
                var id = v.Used[b];
                v.Start[b] = start;
                start += v.CountById[id];
                v.CountById[id] = b;
                v.Fill[b] = 0;
            }

            v.Start[used] = start;
            for (var s = 0; s < count; s++)
            {
                var b = v.CountById[v.IdOfSlot[s]];
                var fill = v.Fill[b];
                v.Fill[b] = fill + 1;
                v.Slots[v.Start[b] + fill] = s;
            }

            shared[0] = used;
        }

        g.Barrier();
        var bricks = shared[0];
        for (var b = g.Id; b < bricks; b += g.Size)
        {
            var lo = new KVec3(float.MaxValue, float.MaxValue, float.MaxValue);
            var hi = new KVec3(float.MinValue, float.MinValue, float.MinValue);
            var (from, to) = (v.Start[b], v.Start[b + 1]);
            for (var j = from; j < to; j++)
            {
                var p = v.CellCenter[v.Slots[j]];
                lo = KMath.Min(lo, p);
                hi = KMath.Max(hi, p);
            }

            var mid = KMath.Scale(KMath.Add(lo, hi), 0.5f);
            var far = 0f;
            for (var j = from; j < to; j++)
            {
                far = MathF.Max(far, Distance(v.CellCenter[v.Slots[j]], mid));
            }

            v.Center[b] = mid;
            v.Radius[b] = far + ChunkSlack;
            v.ClearAt[b] = int.MinValue / 2;
            v.CountById[v.Used[b]] = 0; // back to zero for the next sweep
        }

        g.Barrier();
        return bricks;
    }
}
