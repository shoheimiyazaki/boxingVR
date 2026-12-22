using System.Runtime.CompilerServices;

namespace Aigis.Physics.Voxels.Kernels;

#pragma warning disable CA1051 // Kernel structs are plain fields: ILGPU passes them to the GPU by value, field for field.

/// <summary>
/// One sample of a sweep (VoxelContact's Sweep.Overlaps), in kernel form (docs/plans/GPU_VOXEL_PLAN.md §7 段 A-1): which candidate probe cells
/// lie inside a filled (or, this sweep, broken) field cell at the probe's pose (<see cref="Sample.Q"/>, <see cref="Sample.T"/>), in slot order.
/// <list type="number">
/// <item>Bricks (parallel over bricks): a brick whose sphere is outside the field's grid or its filled cells' box, or known clear of every filled
/// field cell for a span of samples around this one (the distance field), is skipped; the clear span is kept per brick from sample to sample.</item>
/// <item>The live bricks' slots are set in a bitset in slot order (one thread: the bricks' slots interleave in the words).</item>
/// <item>Slots (parallel over words, each thread a run of whole words): a live slot whose probe cell is still filled gets its position (cached per
/// sample by <see cref="Sample.Stamp"/>) and its field cell; the hits are counted per thread, the counts summed in order, and each thread writes
/// its hits at its offset, so the list is in slot order however many threads ran (the CPU runs it as one thread: <see cref="CpuGroup"/>).</item>
/// </list>
/// Every float is the same as the System.Numerics code it replaced (<see cref="KMath"/>, <see cref="KGrid.CellAt"/>): the match checksums do not move.
/// </summary>
public static class OverlapKernel
{
    /// <summary>Slack [m] on the clearance (VoxelContact's Sweep.ClearSlack): far above the float rounding of a rotated point, far below a cell.</summary>
    public const float ClearSlack = 1e-4f;

    /// <summary>What stays the same over one sweep.</summary>
    public struct Sweep
    {
        public KGrid Field;

        /// <summary>The field's filled cells' box at the start of the sweep, widened by the slack (field frame).</summary>
        public KVec3 OccupiedLo, OccupiedHi;

        /// <summary>How far [m] a probe cell moves at most from one sample to the next.</summary>
        public float Advance;

        /// <summary>The field grid's smallest cell edge [m] (for the distance field's lower bound).</summary>
        public float FieldMinCell;

        public int CellCount, BrickCount;

        /// <summary>1 if the exact shortcuts are on (the brick clearance), 0 on the reference path (an int: kernel parameters must be blittable).</summary>
        public int Shortcuts;

        /// <summary>The mark of this sweep in <see cref="Views{TI,TF,TB,TV,TU}.BrokenStamp"/>: a field cell broken during the sweep holds it.</summary>
        public int BrokenStamp;
    }

    /// <summary>One sample: the probe's pose in the field frame, its index and the position-cache stamp.</summary>
    public struct Sample
    {
        public KQuat Q;
        public KVec3 T;
        public int K;
        public int Stamp;
    }

    /// <summary>What one sample found: how many hits, and the profile counts (bricks cleared by the distance bound, bricks tested).</summary>
    public struct Result
    {
        public int Count, Cleared, Tested;
    }

    /// <summary>The flat arrays a sample reads and writes.</summary>
    public struct Views<TI, TF, TB, TV, TU>
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
    {
        /// <summary>Bricks: first slot of each brick in <see cref="BrickSlots"/> (count + 1), the slots, the spheres (probe frame), the clear span.</summary>
        public TI BrickStart, BrickSlots, BrickClearAt, BrickClearSpan;
        public TV BrickCenter;
        public TF BrickRadius;

        /// <summary>Per-brick scratch: 1 if the brick is tested this sample.</summary>
        public TI BrickLive;

        /// <summary>Candidates: the probe grid's cell index and centre (probe frame) per slot; the cached position (field frame) and its stamp.</summary>
        public TI CellIndex;
        public TV CellCenter;
        public TV Position;
        public TI PositionStamp;

        /// <summary>Per-slot scratch: the field cell a slot hit (−1 none), between the count and the write.</summary>
        public TI SlotField;

        /// <summary>The live-slot bitset (one bit per slot), scratch.</summary>
        public TU Live;

        /// <summary>The grids: the probe's and the field's materials by cell index, the field's distance field (VoxelDistance), the broken marks.</summary>
        public TB ProbeMaterial, FieldMaterial, FieldDistance;
        public TI BrokenStamp;

        /// <summary>Group scratch: one count per thread (group size), then the total at index <c>Size</c>.</summary>
        public TI GroupCounts;

        /// <summary>The hits: probe slot, field cell, probe cell centre in the field frame.</summary>
        public TI HitSlot, HitField;
        public TV HitAt;
    }

    /// <summary>Runs one sample over the group <paramref name="g"/>. Every thread of the group calls it with the same arguments.</summary>
    public static Result Run<TI, TF, TB, TV, TU, TG>(in Sweep s, in Sample sample, ref Views<TI, TF, TB, TV, TU> v, TG g)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TG : struct, IKGroup
    {
        var result = default(Result);
        if (s.CellCount == 0)
        {
            return result;
        }

        var (id, size) = (g.Id, g.Size);
        var field = s.Field;
        int cleared = 0, tested = 0;

        // 1. Bricks.
        for (var b = id; b < s.BrickCount; b += size)
        {
            v.BrickLive[b] = 0;
            if (Math.Abs(sample.K - v.BrickClearAt[b]) <= v.BrickClearSpan[b])
            {
                cleared++;
                continue;
            }

            var middle = KMath.RotateAdd(sample.Q, v.BrickCenter[b], sample.T);
            var reach = v.BrickRadius[b];
            if (MathF.Abs(middle.X) - reach > field.Hx || MathF.Abs(middle.Y) - reach > field.Hy || MathF.Abs(middle.Z) - reach > field.Hz
                || OutsideOccupied(s, middle, reach))
            {
                continue;
            }

            if (s.Shortcuts != 0 && Clear(s, ref v, middle, reach, sample.K, b))
            {
                cleared++;
                continue;
            }

            tested++;
            v.BrickLive[b] = 1;
        }

        var words = (s.CellCount + 63) >> 6;
        for (var w = id; w < words; w += size)
        {
            v.Live[w] = 0UL;
        }

        g.Barrier();

        // 2. The live bricks' slots into the bitset. One thread sets the live bricks' bits straight away; a group marks every slot live or not
        // brick by brick (a slot belongs to one brick: no two threads write it), then builds each word from its 64 marks (no two threads write a
        // word). The same bits either way.
        bool anyLive;
        var lanes = false; // one thread with lanes: the bits are the slots that hit already, their field cells in SlotField
        if (size == 1)
        {
            var any = 0;
            for (var b = 0; b < s.BrickCount; b++)
            {
                if (v.BrickLive[b] == 0)
                {
                    continue;
                }

                var (start, end) = (v.BrickStart[b], v.BrickStart[b + 1]);
                if (end > start)
                {
                    var hits = g.HitSlots(
                        sample.Q, sample.T, field, s.BrokenStamp, ref v.BrickSlots.At(start), end - start, ref v.CellCenter.At(0), ref v.CellIndex.At(0),
                        ref v.ProbeMaterial.At(0), ref v.FieldMaterial.At(0), ref v.BrokenStamp.At(0), ref v.SlotField.At(0), ref v.Live.At(0));
                    if (hits >= 0)
                    {
                        lanes = true;
                        any |= hits;
                        continue;
                    }
                }

                any = 1;
                for (var j = start; j < end; j++)
                {
                    var slot = v.BrickSlots[j];
                    v.Live[slot >> 6] = v.Live[slot >> 6] | (1UL << (slot & 63));
                }
            }

            anyLive = any != 0;
        }
        else
        {
            var any = 0;
            for (var b = id; b < s.BrickCount; b += size)
            {
                var live = v.BrickLive[b];
                any |= live;
                for (var j = v.BrickStart[b]; j < v.BrickStart[b + 1]; j++)
                {
                    v.SlotField[v.BrickSlots[j]] = live; // the slot's mark (step 3 writes its field cell over it)
                }
            }

            g.Barrier();
            for (var w = id; w < words; w += size)
            {
                var bits = 0UL;
                var end = Math.Min(s.CellCount, (w + 1) << 6);
                for (var slot = w << 6; slot < end; slot++)
                {
                    if (v.SlotField[slot] != 0)
                    {
                        bits |= 1UL << (slot & 63);
                    }
                }

                v.Live[w] = bits;
            }

            g.ExclusiveSum(any, out var anyTotal); // (its barriers also order the words' writes before step 3 reads them)
            anyLive = anyTotal != 0;
        }

        if (!anyLive)
        {
            return Totals(ref v, g, cleared, tested, 0);
        }

        // 3. Slots: each thread a run of whole words, in order.
        var chunk = (words + size - 1) / size;
        var from = Math.Min(words, id * chunk);
        var to = Math.Min(words, from + chunk);
        var n = 0;
        for (var w = from; w < to; w++)
        {
            var first = w << 6;
            if (lanes)
            {
                // The hits in slot order; a hit's position is made here, for the few that hit (the same bits as below).
                for (var bits = v.Live[w]; bits != 0UL; bits &= bits - 1UL)
                {
                    var i = first + TrailingZeros(bits);
                    var p = KMath.RotateAdd(sample.Q, v.CellCenter[i], sample.T);
                    v.HitSlot[n] = i;
                    v.HitField[n] = v.SlotField[i];
                    v.HitAt[n] = new KVec3(p.X + 0f, p.Y + 0f, p.Z + 0f);
                    n++;
                }

                continue;
            }

            for (var bits = v.Live[w]; bits != 0UL; bits &= bits - 1UL)
            {
                var i = first + TrailingZeros(bits);
                var hit = -1;
                if (v.ProbeMaterial[v.CellIndex[i]] != 0)
                {
                    KVec3 p;
                    if (v.PositionStamp[i] != sample.Stamp)
                    {
                        p = KMath.RotateAdd(sample.Q, v.CellCenter[i], sample.T);
                        v.Position[i] = p;
                        v.PositionStamp[i] = sample.Stamp;
                    }
                    else
                    {
                        p = v.Position[i];
                    }

                    // + 0 as the code it replaced did (turns a −0 into +0 in the hit's position).
                    p = new KVec3(p.X + 0f, p.Y + 0f, p.Z + 0f);
                    var f = field.CellAt(p);
                    if (f >= 0 && (v.FieldMaterial[f] != 0 || v.BrokenStamp[f] == s.BrokenStamp))
                    {
                        hit = f;
                        n++;
                    }

                    if (size == 1 && hit >= 0)
                    {
                        // One thread: write straight away (the order is the slot order already).
                        v.HitSlot[n - 1] = i;
                        v.HitField[n - 1] = f;
                        v.HitAt[n - 1] = p;
                    }
                }

                if (size > 1)
                {
                    v.SlotField[i] = hit;
                }
            }
        }

        if (size > 1)
        {
            // Each thread writes its hits from where the threads before it end (their counts summed in thread order).
            var at = g.ExclusiveSum(n, out var total);
            for (var w = from; w < to; w++)
            {
                for (var bits = v.Live[w]; bits != 0UL; bits &= bits - 1UL)
                {
                    var i = (w << 6) + TrailingZeros(bits);
                    var f = v.SlotField[i];
                    if (f >= 0)
                    {
                        var p = v.Position[i];
                        v.HitSlot[at] = i;
                        v.HitField[at] = f;
                        v.HitAt[at] = new KVec3(p.X + 0f, p.Y + 0f, p.Z + 0f);
                        at++;
                    }
                }
            }

            g.Barrier();
            n = total;
        }

        return Totals(ref v, g, cleared, tested, n);
    }

    /// <summary>The group's result (the profile counts summed over the threads).</summary>
    private static Result Totals<TI, TF, TB, TV, TU, TG>(ref Views<TI, TF, TB, TV, TU> v, TG g, int cleared, int tested, int count)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TG : struct, IKGroup
    {
        if (g.Size == 1)
        {
            return new Result { Count = count, Cleared = cleared, Tested = tested };
        }

        g.ExclusiveSum(cleared, out var sumCleared);
        g.ExclusiveSum(tested, out var sumTested);
        return new Result { Count = count, Cleared = sumCleared, Tested = sumTested };
    }

    /// <summary>Whether the sphere (field frame) lies wholly outside the field's occupied box.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool OutsideOccupied(in Sweep s, KVec3 c, float r) =>
        c.X - r > s.OccupiedHi.X || c.X + r < s.OccupiedLo.X
        || c.Y - r > s.OccupiedHi.Y || c.Y + r < s.OccupiedLo.Y
        || c.Z - r > s.OccupiedHi.Z || c.Z + r < s.OccupiedLo.Z;

    /// <summary>
    /// Whether brick <paramref name="b"/>'s sphere stays clear of every filled field cell this sample and, if so, for how many samples
    /// either way (VoxelContact's Sweep.Clear: the gap to the filled cells over the most a cell moves per sample).
    /// </summary>
    private static bool Clear<TI, TF, TB, TV, TU>(in Sweep s, ref Views<TI, TF, TB, TV, TU> v, KVec3 c, float radius, int k, int b)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
    {
        var ox = MathF.Max(MathF.Max(s.OccupiedLo.X - c.X, c.X - s.OccupiedHi.X), 0f);
        var oy = MathF.Max(MathF.Max(s.OccupiedLo.Y - c.Y, c.Y - s.OccupiedHi.Y), 0f);
        var oz = MathF.Max(MathF.Max(s.OccupiedLo.Z - c.Z, c.Z - s.OccupiedHi.Z), 0f);
        var outside = KMath.Length(ox, oy, oz);
        var cell = s.Field.CellAt(c);
        var d = cell < 0 ? 0 : v.FieldDistance[cell];
        var inside = d >= 2 ? (d - 1) * s.FieldMinCell : 0f;
        var gap = MathF.Max(outside, inside) - radius - ClearSlack;
        if (!(gap > 0f))
        {
            return false;
        }

        v.BrickClearAt[b] = k;
        v.BrickClearSpan[b] = s.Advance > 0f ? (int)MathF.Min(gap / s.Advance, 1 << 20) : 1 << 20;
        return true;
    }

    /// <summary>The index of the lowest set bit (bits ≠ 0).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int TrailingZeros(ulong bits) => System.Numerics.BitOperations.TrailingZeroCount(bits);
}
