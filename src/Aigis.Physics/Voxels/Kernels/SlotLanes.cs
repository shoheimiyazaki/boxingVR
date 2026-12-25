using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace Aigis.Physics.Voxels.Kernels;

/// <summary>
/// The per-slot arithmetic of the overlap and patch kernels, eight slots at a time (the CPU's group: <see cref="CpuGroup.OfferSlots"/>,
/// <see cref="CpuGroup.HitSlots"/>). Every lane does the very operations of the scalar code in the same order (<see cref="KMath.RotateAdd"/>,
/// <see cref="KMath.Dot"/>, <see cref="KGrid.CellAt"/>: multiplies and adds rounded one by one, no fused multiply-add), so the bits are the same.
/// </summary>
internal static class SlotLanes
{
    /// <summary>Whether this CPU has the eight-lane instructions (else the kernels run their scalar code).</summary>
    public static bool Supported
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => Avx2.IsSupported;
    }

    /// <summary>A pose, one component a vector.</summary>
    private readonly struct Pose
    {
        private readonly Vector256<float> _qx, _qy, _qz, _qw, _a, _b, _c, _tx, _ty, _tz;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Pose(in KQuat q, in KVec3 t)
        {
            (_qx, _qy, _qz, _qw) = (Vector256.Create(q.X), Vector256.Create(q.Y), Vector256.Create(q.Z), Vector256.Create(q.W));
            (_a, _b, _c) = (Vector256.Create(-q.X), Vector256.Create(-q.Y), Vector256.Create(-q.Z));
            (_tx, _ty, _tz) = (Vector256.Create(t.X), Vector256.Create(t.Y), Vector256.Create(t.Z));
        }

        /// <summary><see cref="KMath.RotateAdd"/>, line for line.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Apply(ref Vector256<float> x, ref Vector256<float> y, ref Vector256<float> z)
        {
            var t0 = _a + (_qw * x);
            var t1 = _b - (_c * x);
            var t2 = _c + (_b * x);
            var t3 = _qw - (_a * x);
            t0 += _c * y;
            t1 += _qw * y;
            t2 -= _a * y;
            t3 -= _b * y;
            t0 -= _b * z;
            t1 += _a * z;
            t2 += _qw * z;
            t3 -= _c * z;
            var o0 = t0 * _qw;
            var o1 = t1 * _qw;
            var o2 = t2 * _qw;
            o0 += t3 * _qx;
            o1 -= t2 * _qx;
            o2 += t1 * _qx;
            o0 += t2 * _qy;
            o1 += t3 * _qy;
            o2 -= t0 * _qy;
            o0 -= t1 * _qz;
            o1 += t0 * _qz;
            o2 += t3 * _qz;
            x = o0 + _tx;
            y = o1 + _ty;
            z = o2 + _tz;
        }
    }

    /// <summary>
    /// The slots of <paramref name="bits"/> in order, each offered to the bin its cell falls in at the pose (PatchKernel's slot loop and its <c>Offer</c>): a bin keeps the cell that
    /// leads furthest, the first on a tie. A cell that would not be kept changes nothing, so its material is not read. Returns the new count of bins reached.
    /// </summary>
    public static int Offer(
        ulong bits, in KQuat q, in KVec3 t, in PatchKernel.FrontShape f, float reach, int mark, int order, ref KVec3 centers, ref int cells, ref byte material,
        ref byte frontMaterial, ref int leadStamp, ref float leads, ref byte leadMaterial, ref int orderOf)
    {
        var pose = new Pose(q, t);
        Vector256<float> ux = Vector256.Create(f.U.X), uy = Vector256.Create(f.U.Y), uz = Vector256.Create(f.U.Z);
        Vector256<float> wx = Vector256.Create(f.W.X), wy = Vector256.Create(f.W.Y), wz = Vector256.Create(f.W.Z);
        Vector256<float> ax = Vector256.Create(f.Along.X), ay = Vector256.Create(f.Along.Y), az = Vector256.Create(f.Along.Z);
        var bin = Vector256.Create(f.Bin);
        var ahead = Vector256.Create(reach);
        Vector256<int> u0 = Vector256.Create(f.U0), w0 = Vector256.Create(f.W0), nu = Vector256.Create(f.Nu), nw = Vector256.Create(f.Nw);
        Span<int> slots = stackalloc int[8];
        Span<int> bin8 = stackalloc int[8];
        Span<float> lead8 = stackalloc float[8];
        while (bits != 0UL)
        {
            var n = Take(ref bits, slots);
            Load(ref centers, slots, out var x, out var y, out var z);
            pose.Apply(ref x, ref y, ref z);
            var iu = Avx.ConvertToVector256Int32WithTruncation(Avx.Floor(((x * ux) + (y * uy) + (z * uz)) / bin)) - u0;
            var iw = Avx.ConvertToVector256Int32WithTruncation(Avx.Floor(((x * wx) + (y * wy) + (z * wz)) / bin)) - w0;
            var lead = (x * ax) + (y * ay) + (z * az) + ahead;
            var outside = Vector256.LessThan(iu, Vector256<int>.Zero) | Vector256.LessThan(iw, Vector256<int>.Zero)
                | Vector256.GreaterThanOrEqual(iu, nu) | Vector256.GreaterThanOrEqual(iw, nw);
            (((iu * nw) + iw) | outside).CopyTo(bin8);
            lead.CopyTo(lead8);
            for (var j = 0; j < n; j++)
            {
                var at = bin8[j];
                if (at < 0 || Unsafe.Add(ref frontMaterial, at) == 0)
                {
                    continue; // off the field's face
                }

                var reached = Unsafe.Add(ref leadStamp, at) == mark;
                if (reached && !(lead8[j] > Unsafe.Add(ref leads, at)))
                {
                    continue;
                }

                var m = Unsafe.Add(ref material, Unsafe.Add(ref cells, slots[j]));
                if (m == 0)
                {
                    continue; // broken this sweep
                }

                if (!reached)
                {
                    Unsafe.Add(ref leadStamp, at) = mark;
                    Unsafe.Add(ref orderOf, order++) = at;
                }

                Unsafe.Add(ref leads, at) = lead8[j];
                Unsafe.Add(ref leadMaterial, at) = m;
            }
        }

        return order;
    }

    /// <summary>
    /// The slots of one brick whose cell centre is in a filled field cell at the pose (OverlapKernel's slot test; a field cell broken this sweep still counts): their bits set
    /// in <paramref name="live"/>, the field cell in <paramref name="slotField"/>. Returns how many.
    /// </summary>
    public static int Hits(
        in KQuat q, in KVec3 t, in KGrid field, int brokenMark, ref int slotRun, int count, ref KVec3 centers, ref int cells, ref byte probeMaterial, ref byte fieldMaterial,
        ref int brokenStamp, ref int slotField, ref ulong live)
    {
        var pose = new Pose(q, t);
        Vector256<float> hx = Vector256.Create(field.Hx), hy = Vector256.Create(field.Hy), hz = Vector256.Create(field.Hz);
        Vector256<float> cx = Vector256.Create(field.Cx), cy = Vector256.Create(field.Cy), cz = Vector256.Create(field.Cz);
        Vector256<float> ex = Vector256.Create((float)field.Dx), ey = Vector256.Create((float)field.Dy), ez = Vector256.Create((float)field.Dz);
        Vector256<int> dx = Vector256.Create(field.Dx), dy = Vector256.Create(field.Dy);
        var zero = Vector256<float>.Zero;
        Span<int> slots = stackalloc int[8];
        Span<int> cell8 = stackalloc int[8];
        var hits = 0;
        for (var i = 0; i < count; i += 8)
        {
            var n = Math.Min(8, count - i);
            for (var j = 0; j < 8; j++)
            {
                slots[j] = Unsafe.Add(ref slotRun, i + Math.Min(j, n - 1));
            }

            Load(ref centers, slots, out var x, out var y, out var z);
            pose.Apply(ref x, ref y, ref z);
            var fx = (x + hx) / cx;
            var fy = (y + hy) / cy;
            var fz = (z + hz) / cz;

            // Inside: 0 ≤ f < dimension (the scalar code truncates first: for f ≥ 0 and a whole dimension it is the same test; false for NaN).
            var inside = Vector256.GreaterThanOrEqual(fx, zero) & Vector256.GreaterThanOrEqual(fy, zero) & Vector256.GreaterThanOrEqual(fz, zero)
                & Vector256.LessThan(fx, ex) & Vector256.LessThan(fy, ey) & Vector256.LessThan(fz, ez);
            var lanes = inside.ExtractMostSignificantBits() & (0xFFu >> (8 - n));
            if (lanes == 0)
            {
                continue;
            }

            var cell = Avx.ConvertToVector256Int32WithTruncation(fx)
                + (dx * (Avx.ConvertToVector256Int32WithTruncation(fy) + (dy * Avx.ConvertToVector256Int32WithTruncation(fz))));
            cell.CopyTo(cell8);
            for (; lanes != 0; lanes &= lanes - 1)
            {
                var j = BitOperations.TrailingZeroCount(lanes);
                var (slot, f) = (slots[j], cell8[j]);
                if ((Unsafe.Add(ref fieldMaterial, f) != 0 || Unsafe.Add(ref brokenStamp, f) == brokenMark) && Unsafe.Add(ref probeMaterial, Unsafe.Add(ref cells, slot)) != 0)
                {
                    Unsafe.Add(ref slotField, slot) = f;
                    Unsafe.Add(ref live, slot >> 6) |= 1UL << (slot & 63);
                    hits++;
                }
            }
        }

        return hits;
    }

    /// <summary>
    /// How far (at least) the nearest of <paramref name="count"/> cells in a row (<paramref name="centers"/>) is from every filled field cell at the pose, or −1 as soon as one's
    /// centre lies in a filled field cell (VoxelContact's NeverTouches: the same cell for the same point as <see cref="Hits"/>). The bound is the greater of the distance to the
    /// filled cells' box and what the distance field gives.
    /// </summary>
    public static float LeastGap(
        in KQuat q, in KVec3 t, in KGrid field, in KVec3 filledLo, in KVec3 filledHi, float minCell, ref KVec3 centers, int count, ref byte material, ref byte distance)
    {
        var pose = new Pose(q, t);
        Vector256<float> hx = Vector256.Create(field.Hx), hy = Vector256.Create(field.Hy), hz = Vector256.Create(field.Hz);
        Vector256<float> cx = Vector256.Create(field.Cx), cy = Vector256.Create(field.Cy), cz = Vector256.Create(field.Cz);
        Vector256<float> ex = Vector256.Create((float)field.Dx), ey = Vector256.Create((float)field.Dy), ez = Vector256.Create((float)field.Dz);
        Vector256<float> lx = Vector256.Create(filledLo.X), ly = Vector256.Create(filledLo.Y), lz = Vector256.Create(filledLo.Z);
        Vector256<float> gx = Vector256.Create(filledHi.X), gy = Vector256.Create(filledHi.Y), gz = Vector256.Create(filledHi.Z);
        Vector256<int> dx = Vector256.Create(field.Dx), dy = Vector256.Create(field.Dy);
        var zero = Vector256<float>.Zero;
        Span<int> slots = stackalloc int[8];
        Span<int> cell8 = stackalloc int[8];
        Span<float> gap8 = stackalloc float[8];
        var least = float.MaxValue;
        for (var i = 0; i < count; i += 8)
        {
            var n = Math.Min(8, count - i);
            for (var j = 0; j < 8; j++)
            {
                slots[j] = i + Math.Min(j, n - 1);
            }

            Load(ref centers, slots, out var x, out var y, out var z);
            pose.Apply(ref x, ref y, ref z);
            var ox = Vector256.Max(Vector256.Max(lx - x, x - gx), zero);
            var oy = Vector256.Max(Vector256.Max(ly - y, y - gy), zero);
            var oz = Vector256.Max(Vector256.Max(lz - z, z - gz), zero);
            Vector256.Sqrt((ox * ox) + (oy * oy) + (oz * oz)).CopyTo(gap8);
            var fx = (x + hx) / cx;
            var fy = (y + hy) / cy;
            var fz = (z + hz) / cz;
            var inside = Vector256.GreaterThanOrEqual(fx, zero) & Vector256.GreaterThanOrEqual(fy, zero) & Vector256.GreaterThanOrEqual(fz, zero)
                & Vector256.LessThan(fx, ex) & Vector256.LessThan(fy, ey) & Vector256.LessThan(fz, ez);
            var cell = Avx.ConvertToVector256Int32WithTruncation(fx)
                + (dx * (Avx.ConvertToVector256Int32WithTruncation(fy) + (dy * Avx.ConvertToVector256Int32WithTruncation(fz))));
            cell.CopyTo(cell8);
            for (var lanes = inside.ExtractMostSignificantBits(); lanes != 0; lanes &= lanes - 1)
            {
                var j = BitOperations.TrailingZeroCount(lanes);
                if (Unsafe.Add(ref material, cell8[j]) != 0)
                {
                    return -1f;
                }

                gap8[j] = MathF.Max(gap8[j], (Unsafe.Add(ref distance, cell8[j]) - 1) * minCell);
            }

            foreach (var gap in gap8)
            {
                least = MathF.Min(least, gap);
            }
        }

        return least;
    }

    /// <summary>
    /// The path boxes (<see cref="KMath.PathBox"/>) of <paramref name="count"/> cells in a row (<paramref name="centers"/>), each widened by <paramref name="bow"/>: the ones
    /// that meet the box of <paramref name="half"/> set <paramref name="met"/>[rank] = 1 and are summed into the reach box (<paramref name="lo"/>, <paramref name="hi"/>).
    /// </summary>
    public static void Paths(in KPath4 path, in KVec3 half, float bow, ref KVec3 centers, int count, ref int rank, ref int met, ref KVec3 lo, ref KVec3 hi)
    {
        Pose p0 = new(path.Q0, path.T0), p1 = new(path.Q1, path.T1), p2 = new(path.Q2, path.T2), p3 = new(path.Q3, path.T3);
        Vector256<float> hx = Vector256.Create(half.X), hy = Vector256.Create(half.Y), hz = Vector256.Create(half.Z), widen = Vector256.Create(bow);
        Vector256<float> none = Vector256.Create(float.MaxValue), lowest = Vector256.Create(float.MinValue);
        Vector256<float> lx = none, ly = none, lz = none, gx = lowest, gy = lowest, gz = lowest;
        Span<int> slots = stackalloc int[8];
        var any = false;
        for (var i = 0; i < count; i += 8)
        {
            var n = Math.Min(8, count - i);
            for (var j = 0; j < 8; j++)
            {
                slots[j] = i + Math.Min(j, n - 1);
            }

            Load(ref centers, slots, out var x, out var y, out var z);
            Box(p0, p1, p2, p3, x, y, z, out var ax, out var ay, out var az, out var bx, out var by, out var bz);
            (ax, ay, az) = (ax - widen, ay - widen, az - widen);
            (bx, by, bz) = (bx + widen, by + widen, bz + widen);
            var meets = Vector256.LessThanOrEqual(ax, hx) & Vector256.GreaterThanOrEqual(bx, -hx)
                & Vector256.LessThanOrEqual(ay, hy) & Vector256.GreaterThanOrEqual(by, -hy)
                & Vector256.LessThanOrEqual(az, hz) & Vector256.GreaterThanOrEqual(bz, -hz);
            var bits = meets.ExtractMostSignificantBits() & (0xFFu >> (8 - n));
            if (bits == 0)
            {
                continue;
            }

            any = true;
            for (; bits != 0; bits &= bits - 1)
            {
                Unsafe.Add(ref met, Unsafe.Add(ref rank, i + BitOperations.TrailingZeroCount(bits))) = 1;
            }

            // (The lanes left over repeat the last cell: the least and the greatest are the same.)
            lx = Vector256.Min(lx, Vector256.ConditionalSelect(meets, ax, none));
            ly = Vector256.Min(ly, Vector256.ConditionalSelect(meets, ay, none));
            lz = Vector256.Min(lz, Vector256.ConditionalSelect(meets, az, none));
            gx = Vector256.Max(gx, Vector256.ConditionalSelect(meets, bx, lowest));
            gy = Vector256.Max(gy, Vector256.ConditionalSelect(meets, by, lowest));
            gz = Vector256.Max(gz, Vector256.ConditionalSelect(meets, bz, lowest));
        }

        if (any)
        {
            lo = KMath.Min(lo, new KVec3(Least(lx), Least(ly), Least(lz)));
            hi = KMath.Max(hi, new KVec3(Greatest(gx), Greatest(gy), Greatest(gz)));
        }
    }

    /// <summary>The path boxes of <paramref name="count"/> cells in a row, widened by <paramref name="bow"/>, all summed into the reach box (<see cref="Paths"/> without the test).</summary>
    public static void Reach(in KPath4 path, float bow, ref KVec3 centers, int count, ref KVec3 lo, ref KVec3 hi)
    {
        Pose p0 = new(path.Q0, path.T0), p1 = new(path.Q1, path.T1), p2 = new(path.Q2, path.T2), p3 = new(path.Q3, path.T3);
        var widen = Vector256.Create(bow);
        Vector256<float> lx = Vector256.Create(float.MaxValue), gx = Vector256.Create(float.MinValue);
        var (ly, lz, gy, gz) = (lx, lx, gx, gx);
        Span<int> slots = stackalloc int[8];
        for (var i = 0; i < count; i += 8)
        {
            for (var j = 0; j < 8; j++)
            {
                slots[j] = Math.Min(i + j, count - 1);
            }

            Load(ref centers, slots, out var x, out var y, out var z);
            Box(p0, p1, p2, p3, x, y, z, out var ax, out var ay, out var az, out var bx, out var by, out var bz);
            lx = Vector256.Min(lx, ax - widen);
            ly = Vector256.Min(ly, ay - widen);
            lz = Vector256.Min(lz, az - widen);
            gx = Vector256.Max(gx, bx + widen);
            gy = Vector256.Max(gy, by + widen);
            gz = Vector256.Max(gz, bz + widen);
        }

        lo = KMath.Min(lo, new KVec3(Least(lx), Least(ly), Least(lz)));
        hi = KMath.Max(hi, new KVec3(Greatest(gx), Greatest(gy), Greatest(gz)));
    }

    /// <summary>
    /// <see cref="PatchKernel.Fill"/>'s heightfield (one thread), a row of eight cells at a time: the cells' depths and bins come from the lanes, the bins are written cell by
    /// cell in index order as the scalar loop does. Returns 1 if a bin fell outside the shape. The references are to each array's first element; the bins' materials start at 0.
    /// </summary>
    public static int Front(in PatchKernel.FrontShape s, in KGrid field, int brokenMark, ref byte material, ref byte brokenWas, ref int brokenStamp, ref float front, ref byte frontMaterial)
    {
        Vector256<float> ax = Vector256.Create(s.Along.X), ux = Vector256.Create(s.U.X), wx = Vector256.Create(s.W.X);
        Vector256<float> ra = Vector256.Create(s.Ra), ru = Vector256.Create(s.Ru), rw = Vector256.Create(s.Rw), bin = Vector256.Create(s.Bin);
        Vector256<float> half = Vector256.Create(-field.Hx), cell = Vector256.Create(field.Cx), middle = Vector256.Create(0.5f);
        var step = Vector256.Create(0, 1, 2, 3, 4, 5, 6, 7);
        Span<float> depths = stackalloc float[8];
        Span<int> u0 = stackalloc int[8], u1 = stackalloc int[8], w0 = stackalloc int[8], w1 = stackalloc int[8];
        Span<byte> was = stackalloc byte[8];
        var error = 0;
        for (var z = s.Z0; z < s.Z1; z++)
        {
            var cz = KGrid.CenterOnAxis(z, field.Hz, field.Cz);
            for (var y = s.Y0; y < s.Y1; y++)
            {
                var cy = KGrid.CenterOnAxis(y, field.Hy, field.Cy);
                Vector256<float> ay = Vector256.Create(cy * s.Along.Y), az = Vector256.Create(cz * s.Along.Z);
                Vector256<float> uy = Vector256.Create(cy * s.U.Y), uz = Vector256.Create(cz * s.U.Z);
                Vector256<float> wy = Vector256.Create(cy * s.W.Y), wz = Vector256.Create(cz * s.W.Z);
                for (var x = s.X0; x < s.X1; x += 8)
                {
                    var n = Math.Min(8, s.X1 - x);
                    var at = field.Index(x, y, z);
                    var filled = 0;
                    for (var j = 0; j < n; j++)
                    {
                        // What the cell was if this sweep broke it, else what it is.
                        var m = Unsafe.Add(ref brokenStamp, at + j) == brokenMark ? Unsafe.Add(ref brokenWas, at + j) : Unsafe.Add(ref material, at + j);
                        was[j] = m;
                        filled |= m;
                    }

                    if (filled == 0)
                    {
                        continue;
                    }

                    var cx = half + ((Vector256.ConvertToSingle(Vector256.Create(x) + step) + middle) * cell);
                    var cu = (cx * ux) + uy + uz;
                    var cw = (cx * wx) + wy + wz;
                    ((cx * ax) + ay + az - ra).CopyTo(depths);
                    Avx.ConvertToVector256Int32WithTruncation(Avx.Floor((cu - ru) / bin)).CopyTo(u0);
                    Avx.ConvertToVector256Int32WithTruncation(Avx.Floor((cu + ru) / bin)).CopyTo(u1);
                    Avx.ConvertToVector256Int32WithTruncation(Avx.Floor((cw - rw) / bin)).CopyTo(w0);
                    Avx.ConvertToVector256Int32WithTruncation(Avx.Floor((cw + rw) / bin)).CopyTo(w1);
                    for (var j = 0; j < n; j++)
                    {
                        if (was[j] == 0)
                        {
                            continue;
                        }

                        var (depth, from, to) = (depths[j], w0[j] - s.W0, w1[j] - s.W0);
                        for (var bu = u0[j]; bu <= u1[j]; bu++)
                        {
                            var iu = bu - s.U0;
                            if ((uint)iu >= (uint)s.Nu || (uint)from >= (uint)s.Nw || (uint)to >= (uint)s.Nw)
                            {
                                error = 1;
                                continue;
                            }

                            for (var iw = from; iw <= to; iw++)
                            {
                                var i = (iu * s.Nw) + iw;
                                if (Unsafe.Add(ref frontMaterial, i) == 0 || depth < Unsafe.Add(ref front, i))
                                {
                                    Unsafe.Add(ref front, i) = depth;
                                    Unsafe.Add(ref frontMaterial, i) = was[j];
                                }
                            }
                        }
                    }
                }
            }
        }

        return error;
    }

    /// <summary>The least and greatest corner of eight points' four positions: <c>Min(Min(p0, p1), Min(p2, p3))</c>, the same for Max.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Box(
        in Pose p0, in Pose p1, in Pose p2, in Pose p3, Vector256<float> x, Vector256<float> y, Vector256<float> z,
        out Vector256<float> lx, out Vector256<float> ly, out Vector256<float> lz, out Vector256<float> gx, out Vector256<float> gy, out Vector256<float> gz)
    {
        var (x0, y0, z0) = (x, y, z);
        var (x1, y1, z1) = (x, y, z);
        var (x2, y2, z2) = (x, y, z);
        var (x3, y3, z3) = (x, y, z);
        p0.Apply(ref x0, ref y0, ref z0);
        p1.Apply(ref x1, ref y1, ref z1);
        p2.Apply(ref x2, ref y2, ref z2);
        p3.Apply(ref x3, ref y3, ref z3);
        lx = Vector256.Min(Vector256.Min(x0, x1), Vector256.Min(x2, x3));
        ly = Vector256.Min(Vector256.Min(y0, y1), Vector256.Min(y2, y3));
        lz = Vector256.Min(Vector256.Min(z0, z1), Vector256.Min(z2, z3));
        gx = Vector256.Max(Vector256.Max(x0, x1), Vector256.Max(x2, x3));
        gy = Vector256.Max(Vector256.Max(y0, y1), Vector256.Max(y2, y3));
        gz = Vector256.Max(Vector256.Max(z0, z1), Vector256.Max(z2, z3));
    }

    private static float Least(Vector256<float> v)
    {
        var least = v.GetElement(0);
        for (var j = 1; j < 8; j++)
        {
            least = MathF.Min(least, v.GetElement(j));
        }

        return least;
    }

    private static float Greatest(Vector256<float> v)
    {
        var greatest = v.GetElement(0);
        for (var j = 1; j < 8; j++)
        {
            greatest = MathF.Max(greatest, v.GetElement(j));
        }

        return greatest;
    }

    /// <summary>Takes up to eight set bits off <paramref name="bits"/>, lowest first; the lanes left over repeat the last one.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Take(ref ulong bits, Span<int> slots)
    {
        var n = 0;
        var last = 0;
        for (; n < 8 && bits != 0UL; n++)
        {
            last = BitOperations.TrailingZeroCount(bits);
            slots[n] = last;
            bits &= bits - 1UL;
        }

        for (var j = n; j < 8; j++)
        {
            slots[j] = last;
        }

        return n;
    }

    /// <summary>Eight cell centres, one component a vector.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Load(ref KVec3 centers, ReadOnlySpan<int> slots, out Vector256<float> x, out Vector256<float> y, out Vector256<float> z)
    {
        ref var s = ref MemoryMarshal.GetReference(slots);
        var r0 = Pair(ref centers, s, Unsafe.Add(ref s, 4));
        var r1 = Pair(ref centers, Unsafe.Add(ref s, 1), Unsafe.Add(ref s, 5));
        var r2 = Pair(ref centers, Unsafe.Add(ref s, 2), Unsafe.Add(ref s, 6));
        var r3 = Pair(ref centers, Unsafe.Add(ref s, 3), Unsafe.Add(ref s, 7));
        var low01 = Avx.UnpackLow(r0, r1);   // x0 x1 y0 y1
        var low23 = Avx.UnpackLow(r2, r3);   // x2 x3 y2 y3
        x = Avx.Shuffle(low01, low23, 0x44); // x0 x1 x2 x3
        y = Avx.Shuffle(low01, low23, 0xEE); // y0 y1 y2 y3
        z = Avx.Shuffle(Avx.UnpackHigh(r0, r1), Avx.UnpackHigh(r2, r3), 0x44);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector256<float> Pair(ref KVec3 centers, int low, int high) => Vector256.Create(
        Unsafe.As<KVec3, Vector3>(ref Unsafe.Add(ref centers, low)).AsVector128Unsafe(),
        Unsafe.As<KVec3, Vector3>(ref Unsafe.Add(ref centers, high)).AsVector128Unsafe());
}
