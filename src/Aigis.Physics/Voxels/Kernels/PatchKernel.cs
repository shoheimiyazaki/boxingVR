using System.Runtime.CompilerServices;

namespace Aigis.Physics.Voxels.Kernels;

#pragma warning disable CA1051 // Kernel structs are plain fields: ILGPU passes them to the GPU by value, field for field.

/// <summary>
/// The contact patch of a sweep (VoxelContact's FieldFront and PatchBins), in kernel form (docs/plans/GPU_VOXEL_PLAN.md §7 段 A-2).
/// <list type="number">
/// <item><see cref="Shape"/> / <see cref="Fill"/>: the field's face toward the blow as a heightfield across it — per bin (probe-cell-sized, on the
/// plane square to the blow, field frame) how far along the blow its nearest cell starts and that cell's material (cells broken this sweep still
/// count). Parallel over bin rows: every thread walks the field cells in index order and writes only the bins of its own rows, so each bin sees
/// its cells in the same order as one thread would (the nearest wins; on a tie the first in index order).</item>
/// <item><see cref="Patch"/>: at one sample, the probe's face on the same bins (per bin the cell that leads furthest along the blow; on a tie the
/// first in slot order) and the bins where the two faces come within the give of the place they meet deepest, in the order the bins were first
/// reached. Bricks and positions are parallel; the bins are filled by one thread in slot order.</item>
/// </list>
/// Every float is the same as the System.Numerics code it replaced (<see cref="KMath"/>): the match checksums do not move.
/// </summary>
public static class PatchKernel
{
    /// <summary>What the field's heightfield covers, and the basis across the blow (field frame).</summary>
    public struct FrontShape
    {
        /// <summary>The blow's direction and the two unit axes across it (<see cref="KMath.Basis"/>).</summary>
        public KVec3 Along, U, W;

        /// <summary>A bin's side [m] (the probe grid's smallest cell edge).</summary>
        public float Bin;

        /// <summary>A field cell's projected half extent on <see cref="U"/>, <see cref="W"/> and <see cref="Along"/> (a cube seen at a slant).</summary>
        public float Ru, Rw, Ra;

        /// <summary>The field cells the swept box can reach: x in [X0, X1), y in [Y0, Y1), z in [Z0, Z1).</summary>
        public int X0, X1, Y0, Y1, Z0, Z1;

        /// <summary>The bins: keys (U0 .. U0 + Nu − 1, W0 .. W0 + Nw − 1), flat index <c>(bu − U0) · Nw + (bw − W0)</c>.</summary>
        public int U0, W0, Nu, Nw;

        /// <summary>How many bins (flat indices 0 .. this − 1).</summary>
        public readonly int BinCount => Nu * Nw;
    }

    /// <summary>The flat arrays the heightfield is made from and into.</summary>
    public struct FrontViews<TI, TF, TB>
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
    {
        /// <summary>The field's materials by cell, the sweep's broken marks and what a broken cell was.</summary>
        public TB FieldMaterial, BrokenWas;
        public TI BrokenStamp;

        /// <summary>The heightfield per bin (at least max(1, <see cref="FrontShape.BinCount"/>)): where the face starts, its material (0 = none).</summary>
        public TF Front;
        public TB Material;

        /// <summary>The summed counts of bins with a cell ((Nu + 1) · (Nw + 1); made only with the shortcuts on).</summary>
        public TI Counts;

        /// <summary>Scratch of a group of more than one thread (at least max(1, <see cref="FrontShape.BinCount"/>) each): per bin the least ordered depth of
        /// its cells, then the least index among the cells that have it. The one thread's fill does not use them.</summary>
        public TI KeyDepth, KeyCell;
    }

    /// <summary>The heightfield's shape for a blow <paramref name="along"/> through the swept box (<paramref name="reachLo"/>, <paramref name="reachHi"/>, field frame).</summary>
    public static FrontShape Shape(in KGrid field, KVec3 reachLo, KVec3 reachHi, KVec3 along, float bin)
    {
        KMath.Basis(along, out var u, out var w);
        float hx = field.Cx * 0.5f, hy = field.Cy * 0.5f, hz = field.Cz * 0.5f;
        var s = new FrontShape
        {
            Along = along,
            U = u,
            W = w,
            Bin = bin,
            Ru = Projected(u, hx, hy, hz),
            Rw = Projected(w, hx, hy, hz),
            Ra = Projected(along, hx, hy, hz),
        };
        (s.X0, s.X1) = AxisRange(field.Dx, reachLo.X - hx, reachHi.X + hx, field.Hx, field.Cx);
        (s.Y0, s.Y1) = AxisRange(field.Dy, reachLo.Y - hy, reachHi.Y + hy, field.Hy, field.Cy);
        (s.Z0, s.Z1) = AxisRange(field.Dz, reachLo.Z - hz, reachHi.Z + hz, field.Hz, field.Cz);
        if (s.X1 <= s.X0 || s.Y1 <= s.Y0 || s.Z1 <= s.Z0)
        {
            return s; // no cell in reach: no bins
        }

        // Every bin the cells of the ranges can cover: the box of their centres, projected on the bin axes, with a bin to spare.
        float minU = float.MaxValue, maxU = float.MinValue, minW = float.MaxValue, maxW = float.MinValue;
        for (var i = 0; i < 8; i++)
        {
            var c = field.CellCenter((i & 4) == 0 ? s.X0 : s.X1 - 1, (i & 2) == 0 ? s.Y0 : s.Y1 - 1, (i & 1) == 0 ? s.Z0 : s.Z1 - 1);
            var cu = KMath.Dot(c, u);
            var cw = KMath.Dot(c, w);
            minU = MathF.Min(minU, cu);
            maxU = MathF.Max(maxU, cu);
            minW = MathF.Min(minW, cw);
            maxW = MathF.Max(maxW, cw);
        }

        s.U0 = (int)MathF.Floor((minU - s.Ru) / bin) - 2;
        var u1 = (int)MathF.Floor((maxU + s.Ru) / bin) + 2;
        s.W0 = (int)MathF.Floor((minW - s.Rw) / bin) - 2;
        var w1 = (int)MathF.Floor((maxW + s.Rw) / bin) + 2;
        (s.Nu, s.Nw) = (u1 - s.U0 + 1, w1 - s.W0 + 1);
        return s;
    }

    /// <summary>
    /// Fills the heightfield over the group <paramref name="g"/> (every thread calls it with the same arguments). Returns 0, or 1 if a field
    /// cell's bin fell outside the shape (the bounds cover every bin a cell of the ranges can reach: a bug, which the caller reports).
    /// </summary>
    public static int Fill<TI, TF, TB, TG>(in FrontShape s, in KGrid field, int brokenMark, int shortcuts, ref FrontViews<TI, TF, TB> v, TG g)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TG : struct, IKGroup
    {
        var (id, size) = (g.Id, g.Size);
        var bins = Math.Max(1, s.BinCount);
        if (size > 1)
        {
            return FillByGroup(s, field, brokenMark, shortcuts, ref v, g);
        }

        for (var i = id; i < bins; i += size)
        {
            v.Material[i] = 0;
        }

        g.Barrier();
        var error = 0;
        var lanes = s.Z1 > s.Z0 && s.Y1 > s.Y0 && s.X1 > s.X0
            ? g.FillFront(s, field, brokenMark, ref v.FieldMaterial.At(0), ref v.BrokenWas.At(0), ref v.BrokenStamp.At(0), ref v.Front.At(0), ref v.Material.At(0))
            : 0;
        if (lanes >= 0)
        {
            error = lanes;
        }

        for (var z = lanes >= 0 ? s.Z1 : s.Z0; z < s.Z1; z++)
        {
            for (var y = s.Y0; y < s.Y1; y++)
            {
                for (var x = s.X0; x < s.X1; x++)
                {
                    var cell = field.Index(x, y, z);
                    // What the cell was if this sweep broke it, else what it is (VoxelContact's FieldMaterial).
                    var material = v.BrokenStamp[cell] == brokenMark ? v.BrokenWas[cell] : v.FieldMaterial[cell];

                    if (material == 0)
                    {
                        continue;
                    }

                    var c = field.CellCenter(x, y, z);
                    var depth = KMath.Dot(c, s.Along) - s.Ra;
                    var cu = KMath.Dot(c, s.U);
                    var cw = KMath.Dot(c, s.W);
                    var bu1 = (int)MathF.Floor((cu + s.Ru) / s.Bin);
                    var bw0 = (int)MathF.Floor((cw - s.Rw) / s.Bin);
                    var bw1 = (int)MathF.Floor((cw + s.Rw) / s.Bin);
                    for (var bu = (int)MathF.Floor((cu - s.Ru) / s.Bin); bu <= bu1; bu++)
                    {
                        var iu = bu - s.U0;
                        if ((uint)iu >= (uint)s.Nu || (uint)(bw0 - s.W0) >= (uint)s.Nw || (uint)(bw1 - s.W0) >= (uint)s.Nw)
                        {
                            // Every thread sees every cell's bins, so every thread returns the same error.
                            error = 1;
                            continue;
                        }

                        if (size > 1 && iu % size != id)
                        {
                            continue; // another thread's row
                        }

                        for (var bw = bw0; bw <= bw1; bw++)
                        {
                            var i = (iu * s.Nw) + bw - s.W0;
                            if (v.Material[i] == 0 || depth < v.Front[i])
                            {
                                v.Front[i] = depth;
                                v.Material[i] = material;
                            }
                        }
                    }
                }
            }
        }

        g.Barrier();
        if (shortcuts != 0)
        {
            SumCounts(s, ref v, g);
        }

        g.Barrier();
        return error;
    }

    /// <summary>
    /// <see cref="Fill"/> for a group of more than one thread, the same heightfield bit for bit: every field cell in the ranges goes to one thread, and
    /// a bin's face is the cell with the least depth (the cell loop's first, in index order, on a tie), found by integer atomic minima, which come out
    /// the same in any order. First the least ordered depth of each bin, then (among the cells that have it) the least cell index; the bin's depth
    /// and material are then made from that cell by the very expressions the one thread's loop uses. (The loop over all cells in every thread, each
    /// writing only its own rows, cost the group what one thread pays: ~1 ms a blow on the device.)
    /// </summary>
    private static int FillByGroup<TI, TF, TB, TG>(in FrontShape s, in KGrid field, int brokenMark, int shortcuts, ref FrontViews<TI, TF, TB> v, TG g)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TG : struct, IKGroup
    {
        var (id, size) = (g.Id, g.Size);
        var bins = Math.Max(1, s.BinCount);
        for (var i = id; i < bins; i += size)
        {
            v.Material[i] = 0;
            v.KeyDepth[i] = int.MaxValue;
            v.KeyCell[i] = int.MaxValue;
        }

        g.Barrier();
        int nx = s.X1 - s.X0, ny = s.Y1 - s.Y0, nz = s.Z1 - s.Z0;
        var cells = Math.Max(0, nx) * Math.Max(0, ny) * Math.Max(0, nz);
        var error = 0;
        for (var pass = 0; pass < 2; pass++)
        {
            for (var n = id; n < cells; n += size)
            {
                var x = s.X0 + (n % nx);
                var y = s.Y0 + ((n / nx) % ny);
                var z = s.Z0 + (n / (nx * ny));
                var cell = field.Index(x, y, z);
                var material = v.BrokenStamp[cell] == brokenMark ? v.BrokenWas[cell] : v.FieldMaterial[cell];
                if (material == 0)
                {
                    continue;
                }

                var c = field.CellCenter(x, y, z);
                var depth = KMath.Dot(c, s.Along) - s.Ra;
                var cu = KMath.Dot(c, s.U);
                var cw = KMath.Dot(c, s.W);
                var bu1 = (int)MathF.Floor((cu + s.Ru) / s.Bin);
                var bw0 = (int)MathF.Floor((cw - s.Rw) / s.Bin);
                var bw1 = (int)MathF.Floor((cw + s.Rw) / s.Bin);
                var key = OrderedKey(depth, g);
                for (var bu = (int)MathF.Floor((cu - s.Ru) / s.Bin); bu <= bu1; bu++)
                {
                    var iu = bu - s.U0;
                    if ((uint)iu >= (uint)s.Nu || (uint)(bw0 - s.W0) >= (uint)s.Nw || (uint)(bw1 - s.W0) >= (uint)s.Nw)
                    {
                        error = 1;
                        continue;
                    }

                    for (var bw = bw0; bw <= bw1; bw++)
                    {
                        var i = (iu * s.Nw) + bw - s.W0;
                        if (pass == 0)
                        {
                            g.AtomicMin(ref v.KeyDepth.At(i), key);
                        }
                        else if (v.KeyDepth[i] == key)
                        {
                            g.AtomicMin(ref v.KeyCell.At(i), cell);
                        }
                    }
                }
            }

            g.Barrier();
        }

        // A cell's bin outside the shape: a bug (the caller reports it); the threads' flags are summed so every thread returns the same.
        g.ExclusiveSum(error, out var errors);

        // Each bin's face: the cell that won it.
        for (var i = id; i < bins; i += size)
        {
            var cell = v.KeyCell[i];
            if (cell == int.MaxValue)
            {
                continue;
            }

            var x = cell % field.Dx;
            var rest = cell / field.Dx;
            var y = rest % field.Dy;
            var z = rest / field.Dy;
            v.Front[i] = KMath.Dot(field.CellCenter(x, y, z), s.Along) - s.Ra;
            v.Material[i] = v.BrokenStamp[cell] == brokenMark ? v.BrokenWas[cell] : v.FieldMaterial[cell];
        }

        g.Barrier();
        if (shortcuts != 0)
        {
            SumCounts(s, ref v, g);
        }

        g.Barrier();
        return errors != 0 ? 1 : 0;
    }

    /// <summary>A depth as an int that orders like it: a smaller depth is a smaller key, equal depths (+0 and −0 too, as the loop's <c>depth &lt; front</c> sees them) equal keys.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int OrderedKey<TG>(float depth, TG g)
        where TG : struct, IKGroup
    {
        var bits = g.FloatBits(depth == 0f ? 0f : depth);
        return bits ^ ((bits >> 31) & 0x7FFFFFFF);
    }

    /// <summary>The flat index of bin (<paramref name="bu"/>, <paramref name="bw"/>) if it has a field cell, else −1.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int IndexOf<TB>(in FrontShape s, ref TB material, int bu, int bw)
        where TB : struct, IKView<byte>
    {
        var iu = bu - s.U0;
        var iw = bw - s.W0;
        if ((uint)iu < (uint)s.Nu && (uint)iw < (uint)s.Nw)
        {
            var i = (iu * s.Nw) + iw;
            return material[i] != 0 ? i : -1;
        }

        return -1;
    }

    /// <summary>Whether any bin in the box of keys (inclusive) has a field cell (the summed counts).</summary>
    public static bool AnyIn<TI>(in FrontShape s, ref TI counts, int bu0, int bu1, int bw0, int bw1)
        where TI : struct, IKView<int>
    {
        int iu0 = Math.Max(bu0 - s.U0, 0), iu1 = Math.Min(bu1 - s.U0, s.Nu - 1);
        int iw0 = Math.Max(bw0 - s.W0, 0), iw1 = Math.Min(bw1 - s.W0, s.Nw - 1);
        if (iu0 > iu1 || iw0 > iw1)
        {
            return false;
        }

        var stride = s.Nw + 1;
        return counts[((iu1 + 1) * stride) + iw1 + 1] - counts[(iu0 * stride) + iw1 + 1] - counts[((iu1 + 1) * stride) + iw0] + counts[(iu0 * stride) + iw0] > 0;
    }

    /// <summary>
    /// The summed-area table of the bins that have a cell, over the group (every thread calls it; barriers inside): first each row's running count
    /// (a row to a thread), then down each column (a column to a thread). Integer sums, so any order gives the one thread's table.
    /// </summary>
    private static void SumCounts<TI, TF, TB, TG>(in FrontShape s, ref FrontViews<TI, TF, TB> v, TG g)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TG : struct, IKGroup
    {
        var stride = s.Nw + 1;
        for (var i = g.Id; i < stride; i += g.Size)
        {
            v.Counts[i] = 0;
        }

        for (var iu = g.Id; iu < s.Nu; iu += g.Size)
        {
            var row = (iu + 1) * stride;
            v.Counts[row] = 0;
            var run = 0;
            for (var iw = 0; iw < s.Nw; iw++)
            {
                run += v.Material[(iu * s.Nw) + iw] != 0 ? 1 : 0;
                v.Counts[row + iw + 1] = run;
            }
        }

        g.Barrier();
        for (var iw = g.Id; iw < s.Nw; iw += g.Size)
        {
            for (var iu = 0; iu < s.Nu; iu++)
            {
                var at = ((iu + 1) * stride) + iw + 1;
                v.Counts[at] += v.Counts[at - stride];
            }
        }
    }

    /// <summary>What stays the same over the patches of one blow.</summary>
    public struct PatchConst
    {
        public FrontShape Front;

        /// <summary>Half the probe grid's largest cell edge [m]: how far a probe cell's face leads its centre.</summary>
        public float Reach;

        public int CellCount, BrickCount;

        /// <summary>1 if the exact shortcuts are on (skip bricks off the field's face), 0 on the reference path.</summary>
        public int Shortcuts;
    }

    /// <summary>One sample: the probe's pose in the field frame, the position-cache stamp, the give and this patch's mark in the probe front.</summary>
    public struct PatchSample
    {
        public KQuat Q;
        public KVec3 T;
        public int Stamp;
        public float Give;
        public int LeadMark;
    }

    /// <summary>The flat arrays a patch reads and writes.</summary>
    public struct PatchViews<TI, TF, TB, TV, TU>
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
    {
        /// <summary>Bricks (as <see cref="OverlapKernel.Views{TI,TF,TB,TV,TU}"/>) and the per-brick scratch.</summary>
        public TI BrickStart, BrickSlots, BrickLive;
        public TV BrickCenter;
        public TF BrickRadius;

        /// <summary>The live-slot bitset, scratch.</summary>
        public TU Live;

        /// <summary>Candidates and the shared position cache (the same arrays the overlap kernel uses), the probe's materials.</summary>
        public TI CellIndex, PositionStamp;
        public TV CellCenter, Position;
        public TB ProbeMaterial;

        /// <summary>The field's heightfield (<see cref="Fill"/>).</summary>
        public TF Front;
        public TB FrontMaterial;
        public TI Counts;

        /// <summary>The heightfield's scratch for a group of more than one thread (<see cref="FrontViews{TI,TF,TB}.KeyDepth"/>; at least the bin count each).</summary>
        public TI FrontKeyDepth, FrontKeyCell;

        /// <summary>The probe's face per bin (at least the bin count): how far it leads, its material, the mark of the patch that set it, and the bins in the order first reached.</summary>
        public TF Lead;
        public TB LeadMaterial;
        public TI LeadStamp, Order;

        /// <summary>Per-slot scratch in a group: the bin a slot falls in (−1 none) and how far it leads.</summary>
        public TI SlotBin;
        public TF SlotLead;

        /// <summary>Group scratch (group size + 1).</summary>
        public TI GroupCounts;

        /// <summary>The patch: per bin its key, where the field's face starts, the probe's and the field's materials.</summary>
        public TI PatchBu, PatchBw;
        public TF PatchFront;
        public TB PatchProbe, PatchField;
    }

    /// <summary>The contact patch at one sample (see the type's summary): returns how many bins it has. Every thread of the group calls it with the same arguments.</summary>
    public static int Patch<TI, TF, TB, TV, TU, TG>(in PatchConst c, in PatchSample sample, ref PatchViews<TI, TF, TB, TV, TU> v, TG g)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TG : struct, IKGroup
    {
        var (id, size) = (g.Id, g.Size);
        if (size > 1)
        {
            return PatchByGroup(c, sample, ref v, g);
        }

        var f = c.Front;
        var bin = f.Bin;

        // 1. Bricks: a brick whose sphere reaches no bin of the field's face holds no cell that lands on one.
        for (var b = id; b < c.BrickCount; b += size)
        {
            var middle = KMath.RotateAdd(sample.Q, v.BrickCenter[b], sample.T);
            var span = v.BrickRadius[b];
            var mu = KMath.Dot(middle, f.U);
            var mw = KMath.Dot(middle, f.W);
            v.BrickLive[b] = c.Shortcuts == 0
                || AnyIn(f, ref v.Counts, (int)MathF.Floor((mu - span) / bin), (int)MathF.Floor((mu + span) / bin), (int)MathF.Floor((mw - span) / bin), (int)MathF.Floor((mw + span) / bin))
                ? 1 : 0;
        }

        var words = (c.CellCount + 63) >> 6;
        for (var w = id; w < words; w += size)
        {
            v.Live[w] = 0UL;
        }

        g.Barrier();
        if (id == 0)
        {
            for (var b = 0; b < c.BrickCount; b++)
            {
                if (v.BrickLive[b] == 0)
                {
                    continue;
                }

                for (var j = v.BrickStart[b]; j < v.BrickStart[b + 1]; j++)
                {
                    var slot = v.BrickSlots[j];
                    v.Live[slot >> 6] = v.Live[slot >> 6] | (1UL << (slot & 63));
                }
            }
        }

        g.Barrier();

        // 2. Slots (each thread a run of whole words): the filled ones' positions and bins. One thread offers them to the bins straight away;
        // a group leaves them per slot for thread 0 to offer in slot order.
        var order = 0;
        var chunk = (words + size - 1) / size;
        var from = Math.Min(words, id * chunk);
        var to = Math.Min(words, from + chunk);
        for (var w = from; w < to; w++)
        {
            var first = w << 6;
            if (size == 1 && v.Live[w] != 0UL
                && g.SlotBins(v.Live[w], sample.Q, sample.T, f, c.Reach, ref v.CellCenter.At(first), ref v.SlotBin.At(first), ref v.SlotLead.At(first)))
            {
                // The bins and leads came eight slots at a time (the same bits as below); the slots are offered in the same order.
                for (var bits = v.Live[w]; bits != 0UL; bits &= bits - 1UL)
                {
                    var i = first + TrailingZeros(bits);
                    var at = v.SlotBin[i];
                    if (at < 0 || v.FrontMaterial[at] == 0)
                    {
                        continue;
                    }

                    var material = v.ProbeMaterial[v.CellIndex[i]];
                    if (material != 0)
                    {
                        order = Offer(ref v, sample.LeadMark, order, at, v.SlotLead[i], material);
                    }
                }

                continue;
            }

            for (var bits = v.Live[w]; bits != 0UL; bits &= bits - 1UL)
            {
                var i = first + TrailingZeros(bits);
                var material = v.ProbeMaterial[v.CellIndex[i]];
                var at = -1;
                var lead = 0f;
                if (material != 0)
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

                    at = IndexOf(f, ref v.FrontMaterial, (int)MathF.Floor(KMath.Dot(p, f.U) / bin), (int)MathF.Floor(KMath.Dot(p, f.W) / bin));
                    lead = KMath.Dot(p, f.Along) + c.Reach;
                }

                if (size == 1)
                {
                    if (at >= 0)
                    {
                        order = Offer(ref v, sample.LeadMark, order, at, lead, material);
                    }
                }
                else
                {
                    v.SlotBin[i] = at;
                    v.SlotLead[i] = lead;
                }
            }
        }

        g.Barrier();
        if (id == 0)
        {
            if (size > 1)
            {
                for (var w = 0; w < words; w++)
                {
                    for (var bits = v.Live[w]; bits != 0UL; bits &= bits - 1UL)
                    {
                        var i = (w << 6) + TrailingZeros(bits);
                        if (v.SlotBin[i] >= 0)
                        {
                            order = Offer(ref v, sample.LeadMark, order, v.SlotBin[i], v.SlotLead[i], v.ProbeMaterial[v.CellIndex[i]]);
                        }
                    }
                }
            }

            // 3. The bins within the give of where the faces meet deepest, in the order first reached.
            var deepest = float.MaxValue;
            for (var j = 0; j < order; j++)
            {
                var o = v.Order[j];
                deepest = MathF.Min(deepest, v.Front[o] - v.Lead[o]);
            }

            var n = 0;
            for (var j = 0; j < order; j++)
            {
                var o = v.Order[j];
                var ff = v.Front[o];
                if (ff - v.Lead[o] <= deepest + sample.Give)
                {
                    v.PatchBu[n] = f.U0 + (o / f.Nw);
                    v.PatchBw[n] = f.W0 + (o % f.Nw);
                    v.PatchFront[n] = ff;
                    v.PatchProbe[n] = v.LeadMaterial[o];
                    v.PatchField[n] = v.FrontMaterial[o];
                    n++;
                }
            }

            v.GroupCounts[size] = n;
        }

        g.Barrier();
        var count = v.GroupCounts[size];
        g.Barrier();
        return count;
    }

    /// <summary>
    /// <see cref="Patch"/> for a group of more than one thread, the same patch bit for bit. What the one thread does in slot order is turned into
    /// minima and compactions that come out the same in any order: a bin's first slot (the least slot that falls in it) and its leading cell (the
    /// greatest lead, the least slot among equals: the one thread's "later only if it leads further") by integer atomic minima over ordered keys;
    /// the bins in the order their first slots come, and the patch in that order, by chunked prefix sums; the deepest meeting by an atomic minimum
    /// of the ordered keys. (The one thread's walk of every slot, bin and brick in thread 0 cost the group ~1 ms a blow on the device.)
    /// </summary>
    private static int PatchByGroup<TI, TF, TB, TV, TU, TG>(in PatchConst c, in PatchSample sample, ref PatchViews<TI, TF, TB, TV, TU> v, TG g)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TG : struct, IKGroup
    {
        var (id, size) = (g.Id, g.Size);
        var f = c.Front;
        var bin = f.Bin;

        // 1. Bricks live (as the one thread), the live words and the per-bin keys cleared.
        for (var b = id; b < c.BrickCount; b += size)
        {
            var middle = KMath.RotateAdd(sample.Q, v.BrickCenter[b], sample.T);
            var span = v.BrickRadius[b];
            var mu = KMath.Dot(middle, f.U);
            var mw = KMath.Dot(middle, f.W);
            v.BrickLive[b] = c.Shortcuts == 0
                || AnyIn(f, ref v.Counts, (int)MathF.Floor((mu - span) / bin), (int)MathF.Floor((mu + span) / bin), (int)MathF.Floor((mw - span) / bin), (int)MathF.Floor((mw + span) / bin))
                ? 1 : 0;
        }

        var words = (c.CellCount + 63) >> 6;
        for (var w = id; w < words; w += size)
        {
            v.Live[w] = 0UL;
        }

        var bins = Math.Max(1, f.BinCount);
        for (var i = id; i < bins; i += size)
        {
            v.FrontKeyDepth[i] = int.MaxValue; // a bin's first slot, then its leading slot
            v.FrontKeyCell[i] = int.MaxValue;  // a bin's greatest lead, as an inverted ordered key
        }

        g.Barrier();

        // The live bricks' slots set their bits (each brick's threads OR them in; the bits are the same in any order).
        for (var b = id; b < c.BrickCount; b += size)
        {
            if (v.BrickLive[b] == 0)
            {
                continue;
            }

            for (var j = v.BrickStart[b]; j < v.BrickStart[b + 1]; j++)
            {
                var slot = v.BrickSlots[j];
                g.AtomicOr(ref v.Live.At(slot >> 6), 1UL << (slot & 63));
            }
        }

        g.Barrier();

        // 2. Slots (each thread a run of whole words): positions, bins and leads, offered to their bins.
        var chunk = (words + size - 1) / size;
        var from = Math.Min(words, id * chunk);
        var to = Math.Min(words, from + chunk);
        for (var w = from; w < to; w++)
        {
            for (var bits = v.Live[w]; bits != 0UL; bits &= bits - 1UL)
            {
                var i = (w << 6) + TrailingZeros(bits);
                var material = v.ProbeMaterial[v.CellIndex[i]];
                var at = -1;
                var lead = 0f;
                if (material != 0)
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

                    at = IndexOf(f, ref v.FrontMaterial, (int)MathF.Floor(KMath.Dot(p, f.U) / bin), (int)MathF.Floor(KMath.Dot(p, f.W) / bin));
                    lead = KMath.Dot(p, f.Along) + c.Reach;
                }

                v.SlotBin[i] = at;
                v.SlotLead[i] = lead;
                if (at >= 0)
                {
                    g.AtomicMin(ref v.FrontKeyDepth.At(at), i);
                    g.AtomicMin(ref v.FrontKeyCell.At(at), ~OrderedKey(lead, g));
                }
            }
        }

        g.Barrier();

        // 3. The bins in the order their first slots come: a slot that is its bin's first writes the bin, from where the slots before it end.
        var firsts = 0;
        for (var w = from; w < to; w++)
        {
            for (var bits = v.Live[w]; bits != 0UL; bits &= bits - 1UL)
            {
                var i = (w << 6) + TrailingZeros(bits);
                var at = v.SlotBin[i];
                firsts += at >= 0 && v.FrontKeyDepth[at] == i ? 1 : 0;
            }
        }

        var place = g.ExclusiveSum(firsts, out var order);
        for (var w = from; w < to; w++)
        {
            for (var bits = v.Live[w]; bits != 0UL; bits &= bits - 1UL)
            {
                var i = (w << 6) + TrailingZeros(bits);
                var at = v.SlotBin[i];
                if (at >= 0 && v.FrontKeyDepth[at] == i)
                {
                    v.Order[place++] = at;
                }
            }
        }

        g.Barrier();

        // 4. Each bin's leading slot: the least slot among those whose lead is the bin's greatest.
        for (var j = id; j < order; j += size)
        {
            v.FrontKeyDepth[v.Order[j]] = int.MaxValue;
        }

        g.Barrier();
        for (var w = from; w < to; w++)
        {
            for (var bits = v.Live[w]; bits != 0UL; bits &= bits - 1UL)
            {
                var i = (w << 6) + TrailingZeros(bits);
                var at = v.SlotBin[i];
                if (at >= 0 && ~OrderedKey(v.SlotLead[i], g) == v.FrontKeyCell[at])
                {
                    g.AtomicMin(ref v.FrontKeyDepth.At(at), i);
                }
            }
        }

        g.Barrier();
        for (var j = id; j < order; j += size)
        {
            var at = v.Order[j];
            var slot = v.FrontKeyDepth[at];
            v.LeadStamp[at] = sample.LeadMark;
            v.Lead[at] = v.SlotLead[slot];
            v.LeadMaterial[at] = v.ProbeMaterial[v.CellIndex[slot]];
        }

        if (id == 0)
        {
            v.FrontKeyCell[0] = int.MaxValue; // the deepest meeting's key (the leads' keys are not needed any more)
        }

        g.Barrier();

        // 5. The deepest meeting of the faces: the least of front − lead over the bins (an atomic minimum of the ordered keys).
        for (var j = id; j < order; j += size)
        {
            var o = v.Order[j];
            g.AtomicMin(ref v.FrontKeyCell.At(0), OrderedKey(v.Front[o] - v.Lead[o], g));
        }

        g.Barrier();
        var deepestKey = v.FrontKeyCell[0];
        var deepest = order > 0 ? g.BitsFloat(deepestKey ^ ((deepestKey >> 31) & 0x7FFFFFFF)) : float.MaxValue;

        // 6. The bins within the give of it, in the order first reached: each thread a run of the order, from where the runs before it end.
        var orderChunk = (order + size - 1) / size;
        var orderFrom = Math.Min(order, id * orderChunk);
        var orderTo = Math.Min(order, orderFrom + orderChunk);
        var mine = 0;
        for (var j = orderFrom; j < orderTo; j++)
        {
            var o = v.Order[j];
            mine += v.Front[o] - v.Lead[o] <= deepest + sample.Give ? 1 : 0;
        }

        var at0 = g.ExclusiveSum(mine, out var n);
        for (var j = orderFrom; j < orderTo; j++)
        {
            var o = v.Order[j];
            var ff = v.Front[o];
            if (ff - v.Lead[o] <= deepest + sample.Give)
            {
                v.PatchBu[at0] = f.U0 + (o / f.Nw);
                v.PatchBw[at0] = f.W0 + (o % f.Nw);
                v.PatchFront[at0] = ff;
                v.PatchProbe[at0] = v.LeadMaterial[o];
                v.PatchField[at0] = v.FrontMaterial[o];
                at0++;
            }
        }

        g.Barrier();
        return n;
    }

    /// <summary>Keeps the probe cell in bin <paramref name="at"/> if the bin has none yet this patch or the cell leads further; returns the new order count.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Offer<TI, TF, TB, TV, TU>(ref PatchViews<TI, TF, TB, TV, TU> v, int mark, int order, int at, float lead, byte material)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
    {
        if (v.LeadStamp[at] != mark)
        {
            v.LeadStamp[at] = mark;
            v.Order[order] = at;
            order++;
        }
        else if (!(lead > v.Lead[at]))
        {
            return order;
        }

        v.Lead[at] = lead;
        v.LeadMaterial[at] = material;
        return order;
    }

    /// <summary>The index of the lowest set bit (bits ≠ 0).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int TrailingZeros(ulong bits) => System.Numerics.BitOperations.TrailingZeroCount(bits);

    /// <summary>A cube's projected half extent on a unit axis: <c>(|ax| hx + |ay| hy) + |az| hz</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Projected(KVec3 axis, float hx, float hy, float hz) =>
        (MathF.Abs(axis.X) * hx) + (MathF.Abs(axis.Y) * hy) + (MathF.Abs(axis.Z) * hz);

    /// <summary>The cells along one axis whose centres lie in [<paramref name="lo"/>, <paramref name="hi"/>]: [start, end) (the centres rise with the index).</summary>
    private static (int Start, int End) AxisRange(int count, float lo, float hi, float half, float cell)
    {
        var start = 0;
        while (start < count && KGrid.CenterOnAxis(start, half, cell) < lo)
        {
            start++;
        }

        var end = start;
        while (end < count && KGrid.CenterOnAxis(end, half, cell) <= hi)
        {
            end++;
        }

        return (start, end);
    }
}
