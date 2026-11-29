using System.Runtime.CompilerServices;

namespace Aigis.Physics.Voxels.Kernels;

#pragma warning disable CA1051 // Kernel structs are plain fields: ILGPU passes them to the GPU by value, field for field.

/// <summary>
/// What the contact cells of one sample bear (VoxelContact's Give, Hold, Resistance, Area, Commonest and OutwardNormal), in kernel form
/// (docs/plans/GPU_VOXEL_PLAN.md §7 段 A-3). Each is a short loop over the sample's overlaps (or patch bins) whose floats are summed in order,
/// so each runs on one thread (in a group, thread 0's part). No sets: the bins across the blow are told apart by a stamp per bin of the
/// overlaps' key box (or, past its capacity, by a search of the bins found), and the materials by a count per material.
/// The materials' mechanics come as tables by material index (<see cref="Views{TI,TF,TB,TV}.ProbeStrength"/> …; index 0 = the default mechanics).
/// Every float is the same as the System.Numerics / LINQ code it replaced: the match checksums do not move.
/// </summary>
public static class HoldKernel
{
    /// <summary>What stays the same over one sample's calls.</summary>
    public struct Consts
    {
        /// <summary>How many overlaps (<see cref="Views{TI,TF,TB,TV}.HitSlot"/> …).</summary>
        public int Count;

        /// <summary>The sweep's broken mark (a field cell broken this sweep holds it in BrokenStamp, and what it was in BrokenWas).</summary>
        public int BrokenMark;

        /// <summary>A bin's side across the blow [m] (the probe grid's smallest cell edge).</summary>
        public float Bin;

        /// <summary>The default mechanics' give [m] (for no overlaps).</summary>
        public float DefaultGive;

        /// <summary>How many entries <see cref="Views{TI,TF,TB,TV}.BinStamp"/> and BinAt hold.</summary>
        public int BinCapacity;

        /// <summary>The field grid's shape (for <see cref="OutwardNormal"/>).</summary>
        public KGrid Field;
    }

    /// <summary>The flat arrays the calls read and write.</summary>
    public struct Views<TI, TF, TB, TV>
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
    {
        /// <summary>The overlaps: probe slot, field cell, probe cell centre in the field frame.</summary>
        public TI HitSlot, HitField;
        public TV HitAt;

        /// <summary>The probe slots' cell indices, the two grids' materials, the broken marks and what a broken cell was.</summary>
        public TI CellIndex, BrokenStamp;
        public TB ProbeMaterial, FieldMaterial, BrokenWas;

        /// <summary>The materials' strength [Pa] and give [m] by material index, per side (index 0: the default mechanics).</summary>
        public TF ProbeStrength, ProbeGive, FieldStrength, FieldGive;

        /// <summary>Scratch: a count per material (256, left zeroed), per overlap its bin keys and strength, the distinct bins (keys and strongest overlap), the distinct strengths.</summary>
        public TI MaterialCount, KeyU, KeyW, BinU, BinW;
        public TF HitStrength, BinStrength, Distinct;

        /// <summary>Scratch over the overlaps' key box: the stamp of the bin's first overlap and its place in the bin list (<see cref="Consts.BinCapacity"/> each).</summary>
        public TI BinStamp, BinAt;

        /// <summary>Scratch per field cell: the stamp of a touched cell (for <see cref="OutwardNormal"/>).</summary>
        public TI CellStamp;
    }

    /// <summary>A side's material at overlap <paramref name="i"/>: the probe cell's, or the field cell's (what it was, if this sweep broke it).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte MaterialOf<TI, TF, TB, TV>(in Consts c, ref Views<TI, TF, TB, TV> v, int i, bool probeSide)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
    {
        if (probeSide)
        {
            return v.ProbeMaterial[v.CellIndex[v.HitSlot[i]]];
        }

        var f = v.HitField[i];
        return v.BrokenStamp[f] == c.BrokenMark ? v.BrokenWas[f] : v.FieldMaterial[f];
    }

    /// <summary>
    /// How far the contact gives [m] where the two touch: the probe's mean give there, plus the give of the hardest field material it touches
    /// (what stops a blade is the bone it meets, not the flesh around it).
    /// </summary>
    public static float Give<TI, TF, TB, TV>(in Consts c, ref Views<TI, TF, TB, TV> v)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
    {
        float probeGive = 0f, hardest = -1f, fieldGive = c.DefaultGive;
        for (var i = 0; i < c.Count; i++)
        {
            probeGive += v.ProbeGive[MaterialOf(c, ref v, i, probeSide: true)];
            var fm = MaterialOf(c, ref v, i, probeSide: false);
            if (v.FieldStrength[fm] > hardest)
            {
                hardest = v.FieldStrength[fm];
                fieldGive = v.FieldGive[fm];
            }
        }

        return MathF.Max(1e-5f, (c.Count == 0 ? c.DefaultGive : probeGive / c.Count) + fieldGive);
    }

    /// <summary>
    /// The force [N] it takes to push through one side of a patch of <paramref name="count"/> bins with materials <paramref name="materials"/>:
    /// the weaker bins give way and leave the load on the stronger, so the most over every strength s of <c>s · (bins at least as strong) · bin²</c>
    /// (the sorted form's <c>s_i · (n − i) · bin · bin</c> at the first of each run of equal strengths, which is its largest).
    /// </summary>
    public static float Hold<TI, TF, TB, TV>(in Consts c, ref Views<TI, TF, TB, TV> v, ref TB materials, int count, bool probeSide)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
    {
        for (var i = 0; i < count; i++)
        {
            v.MaterialCount[materials[i]] = v.MaterialCount[materials[i]] + 1;
        }

        var hold = 0f;
        for (var m = 0; m < 256; m++)
        {
            if (v.MaterialCount[m] == 0)
            {
                continue;
            }

            var s = probeSide ? v.ProbeStrength[m] : v.FieldStrength[m];
            var atLeast = 0;
            for (var o = 0; o < 256; o++)
            {
                if (v.MaterialCount[o] != 0 && (probeSide ? v.ProbeStrength[o] : v.FieldStrength[o]) >= s)
                {
                    atLeast += v.MaterialCount[o];
                }
            }

            hold = MathF.Max(hold, s * atLeast * c.Bin * c.Bin);
        }

        for (var i = 0; i < count; i++)
        {
            v.MaterialCount[materials[i]] = 0;
        }

        return hold;
    }

    /// <summary>
    /// The force [N] it takes to push through one side's cells among the overlaps: going from its weakest material to its strongest, the weaker
    /// cells give way and leave the load on the stronger ones, so the side holds until the force passes <c>strength × area</c> for every strength
    /// (the area of the cells that strong or stronger, across the blow <paramref name="along"/>, in probe-cell-sized bins). Uses the stamp
    /// <paramref name="mark"/> in BinStamp.
    /// </summary>
    public static float Resistance<TI, TF, TB, TV>(in Consts c, ref Views<TI, TF, TB, TV> v, KVec3 along, bool probeSide, int mark)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
    {
        var kinds = 0;
        for (var i = 0; i < c.Count; i++)
        {
            var m = MaterialOf(c, ref v, i, probeSide);
            var s = probeSide ? v.ProbeStrength[m] : v.FieldStrength[m];
            v.HitStrength[i] = s;
            var seen = false;
            for (var k = 0; k < kinds && !seen; k++)
            {
                seen = v.Distinct[k] == s;
            }

            if (!seen)
            {
                v.Distinct[kinds] = s;
                kinds++;
            }
        }

        var bins = Bins(c, ref v, along, mark, strengths: true);
        var hold = 0f;
        for (var k = 0; k < kinds; k++)
        {
            var s = v.Distinct[k];
            var n = 0;
            for (var b = 0; b < bins; b++)
            {
                n += v.BinStrength[b] >= s ? 1 : 0;
            }

            hold = MathF.Max(hold, s * (n * c.Bin * c.Bin));
        }

        return hold;
    }

    /// <summary>The area [m²] the overlapping probe cells cover across the blow <paramref name="along"/> (probe-cell-sized bins). Uses the stamp <paramref name="mark"/>.</summary>
    public static float Area<TI, TF, TB, TV>(in Consts c, ref Views<TI, TF, TB, TV> v, KVec3 along, int mark)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
    {
        if (c.Count == 0)
        {
            return 0f;
        }

        return Bins(c, ref v, along, mark, strengths: false) * c.Bin * c.Bin;
    }

    /// <summary>
    /// The distinct bins the overlaps fall in across the blow (<c>⌊(at · u) / bin⌋, ⌊(at · w) / bin⌋</c>), into BinU / BinW in the order first
    /// reached; with <paramref name="strengths"/>, each bin's strongest overlap (HitStrength) into BinStrength. Returns how many.
    /// </summary>
    private static int Bins<TI, TF, TB, TV>(in Consts c, ref Views<TI, TF, TB, TV> v, KVec3 along, int mark, bool strengths)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
    {
        KMath.Basis(along, out var u, out var w);
        int minU = int.MaxValue, maxU = int.MinValue, minW = int.MaxValue, maxW = int.MinValue;
        for (var i = 0; i < c.Count; i++)
        {
            var at = v.HitAt[i];
            var ku = (int)MathF.Floor(KMath.Dot(at, u) / c.Bin);
            var kw = (int)MathF.Floor(KMath.Dot(at, w) / c.Bin);
            v.KeyU[i] = ku;
            v.KeyW[i] = kw;
            minU = Math.Min(minU, ku);
            maxU = Math.Max(maxU, ku);
            minW = Math.Min(minW, kw);
            maxW = Math.Max(maxW, kw);
        }

        var spanW = (long)maxW - minW + 1;
        var spanU = (long)maxU - minU + 1;
        var stamped = c.Count > 0 && spanU <= c.BinCapacity && spanW <= c.BinCapacity && spanU * spanW <= c.BinCapacity; // each span first: no overflow
        var bins = 0;
        for (var i = 0; i < c.Count; i++)
        {
            var (ku, kw) = (v.KeyU[i], v.KeyW[i]);
            var at = -1;
            if (stamped)
            {
                var slot = (int)(((long)(ku - minU) * spanW) + (kw - minW));
                if (v.BinStamp[slot] == mark)
                {
                    at = v.BinAt[slot];
                }
                else
                {
                    v.BinStamp[slot] = mark;
                    v.BinAt[slot] = bins;
                }
            }
            else
            {
                for (var b = 0; b < bins && at < 0; b++)
                {
                    at = v.BinU[b] == ku && v.BinW[b] == kw ? b : -1;
                }
            }

            if (at < 0)
            {
                v.BinU[bins] = ku;
                v.BinW[bins] = kw;
                if (strengths)
                {
                    v.BinStrength[bins] = v.HitStrength[i];
                }

                bins++;
            }
            else if (strengths)
            {
                v.BinStrength[at] = MathF.Max(v.BinStrength[at], v.HitStrength[i]);
            }
        }

        return bins;
    }

    /// <summary>The commonest material among one side of the overlaps (0 if none; the lowest on a tie). Leaves MaterialCount zeroed.</summary>
    public static byte CommonestHit<TI, TF, TB, TV>(in Consts c, ref Views<TI, TF, TB, TV> v, bool probeSide)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
    {
        for (var i = 0; i < c.Count; i++)
        {
            var m = MaterialOf(c, ref v, i, probeSide);
            v.MaterialCount[m] = v.MaterialCount[m] + 1;
        }

        return Commonest(ref v);
    }

    /// <summary>The commonest of <paramref name="count"/> materials (0 if none; the lowest on a tie). Leaves MaterialCount zeroed.</summary>
    public static byte CommonestOf<TI, TF, TB, TV>(ref Views<TI, TF, TB, TV> v, ref TB materials, int count)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
    {
        for (var i = 0; i < count; i++)
        {
            v.MaterialCount[materials[i]] = v.MaterialCount[materials[i]] + 1;
        }

        return Commonest(ref v);
    }

    private static byte Commonest<TI, TF, TB, TV>(ref Views<TI, TF, TB, TV> v)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
    {
        var best = 0;
        for (var m = 1; m < 256; m++)
        {
            if (v.MaterialCount[m] > 0 && (best == 0 || v.MaterialCount[m] > v.MaterialCount[best]))
            {
                best = m;
            }
        }

        for (var m = 0; m < 256; m++)
        {
            v.MaterialCount[m] = 0;
        }

        return (byte)best;
    }

    /// <summary>
    /// The outward face of the field where the probe touches it (field grid frame, unit): from every touched cell (each once), the directions
    /// to its open neighbours (empty now, or off the grid), summed. Falls back to "away from the grid's centre" (the overlaps' positions summed
    /// in order), then to +y. Uses the stamp <paramref name="mark"/> in CellStamp.
    /// </summary>
    public static KVec3 OutwardNormal<TI, TF, TB, TV>(in Consts c, ref Views<TI, TF, TB, TV> v, int mark)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
    {
        var g = c.Field;
        float sx = 0f, sy = 0f, sz = 0f;
        for (var i = 0; i < c.Count; i++)
        {
            var f = v.HitField[i];
            if (v.CellStamp[f] == mark)
            {
                continue;
            }

            v.CellStamp[f] = mark;
            var x = f % g.Dx;
            var y = f / g.Dx % g.Dy;
            var z = f / (g.Dx * g.Dy);
            sx += Open(c, ref v, x + 1, y, z) - Open(c, ref v, x - 1, y, z);
            sy += Open(c, ref v, x, y + 1, z) - Open(c, ref v, x, y - 1, z);
            sz += Open(c, ref v, x, y, z + 1) - Open(c, ref v, x, y, z - 1);
        }

        var sum = new KVec3(sx, sy, sz);
        if (KMath.Dot(sum, sum) > 1e-8f)
        {
            return KMath.Normalize(sum);
        }

        var away = new KVec3(0f, 0f, 0f);
        for (var i = 0; i < c.Count; i++)
        {
            var at = v.HitAt[i];
            away = new KVec3(away.X + at.X, away.Y + at.Y, away.Z + at.Z);
        }

        return KMath.Dot(away, away) > 1e-12f ? KMath.Normalize(away) : new KVec3(0f, 1f, 0f);
    }

    /// <summary>1 if the field cell (x, y, z) is empty now or off the grid, else 0 (as a float: the sums are of whole numbers, exact in any order).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Open<TI, TF, TB, TV>(in Consts c, ref Views<TI, TF, TB, TV> v, int x, int y, int z)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
    {
        var g = c.Field;
        return x < 0 || y < 0 || z < 0 || x >= g.Dx || y >= g.Dy || z >= g.Dz || v.FieldMaterial[g.Index(x, y, z)] == 0 ? 1f : 0f;
    }
}
