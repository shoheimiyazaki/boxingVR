using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels.Kernels;

namespace MiniRing.Tests;

/// <summary>
/// 2026-11-29（docs/plans/GPU_VOXEL_PLAN.md §7 段 A-5 の 4）: 掃きの準備のカーネル（<see cref="SetupKernel"/>: 埋まったセルの箱分け・候補のセル・候補の箱・球の振り分け）が、
/// 置き換えた前のコード（ここに写した System.Numerics・Dictionary・List の形）とビット単位で同じ答えを、群のスレッドの数に依らず出すこと。
/// 試合のチェックサムが動かないことは <see cref="VoxelShortcutTests"/>（参照の道と比べる）が見る。
/// </summary>
[TestClass]
[TestCategory("slow")]
[TestCategory("L1")]
public sealed class SetupKernelTests
{
    private static readonly VoxelPalette Palette = new(
    [
        new VoxelMaterial("empty", VoxelTissue.Empty, 1f, false, Vector4.Zero, Vector4.Zero),
        new VoxelMaterial("flesh", VoxelTissue.Flesh, 1f, false, Vector4.One, Vector4.One),
    ]);

    private static int Bits(float f) => BitConverter.SingleToInt32Bits(f);

    private static (int, int, int) Bits(Vector3 v) => (Bits(v.X), Bits(v.Y), Bits(v.Z));

    private static (int, int, int) Bits(KVec3 v) => (Bits(v.X), Bits(v.Y), Bits(v.Z));

    /// <summary>A sword-like probe: a long thin grid, mostly filled, with holes (a worn edge).</summary>
    private static VoxelGrid Probe(int seed)
    {
        var rng = new Random(seed);
        return new VoxelGrid(Palette, new Vector3(0.03f, 0.9f, 0.012f), (10, 150, 4), (_, _) => (byte)(rng.NextDouble() < 0.85 ? 1 : 0));
    }

    [TestMethod]
    public void MayTouchIsTheSphereTestItReplaced()
    {
        var rng = new Random(5);
        float U() => ((float)rng.NextDouble() - 0.5f) * 2f;
        for (var n = 0; n < 200_000; n++)
        {
            var (a0, a1, b0, b1) = (new Vector3(U(), U(), U()), new Vector3(U(), U(), U()), new Vector3(U(), U(), U()), new Vector3(U(), U(), U()));
            var reach = (float)rng.NextDouble();
            var moved = Vector3.Distance(a0, a1) + Vector3.Distance(b0, b1) + 0.02817f;
            var gap = MathF.Min(Vector3.Distance(a0, b0), Vector3.Distance(a1, b1));
            Assert.AreEqual(gap - moved <= reach, SetupKernel.MayTouch(KVec3.From(a0), KVec3.From(a1), KVec3.From(b0), KVec3.From(b1), reach, 0.02817f));
            Assert.AreEqual(Bits(Vector3.Distance(a0, b1)), Bits(SetupKernel.Distance(KVec3.From(a0), KVec3.From(b1))));
        }
    }

    /// <summary>The CPU group's path box (the library's SIMD calls) is the scalar one the GPU runs (<see cref="KMath.PathBox"/>), bit for bit, and both are
    /// the four <c>Vector3.Transform</c> + translation and the min / max they replaced.</summary>
    [TestMethod]
    public void PathBoxIsTheLibraryOnBothDevices()
    {
        var rng = new Random(9);
        float U() => ((float)rng.NextDouble() - 0.5f) * 3f;
        Quaternion Q() => Quaternion.Normalize(new Quaternion(U(), U(), U(), U()));
        for (var n = 0; n < 200_000; n++)
        {
            var (q0, q1, q2, q3) = (Q(), Q(), Q(), Q());
            var (t0, t1, t2, t3) = (new Vector3(U(), U(), U()), new Vector3(U(), U(), U()), new Vector3(U(), U(), U()), new Vector3(U(), U(), U()));
            var c = new Vector3(U(), U(), n % 7 == 0 ? -0f : U());
            var path = new KPath4
            {
                Q0 = KQuat.From(q0), Q1 = KQuat.From(q1), Q2 = KQuat.From(q2), Q3 = KQuat.From(q3),
                T0 = KVec3.From(t0), T1 = KVec3.From(t1), T2 = KVec3.From(t2), T3 = KVec3.From(t3),
            };
            default(CpuGroup).PathBox(path, KVec3.From(c), out var first, out var lo, out var hi);
            KMath.PathBox(path, KVec3.From(c), out var sFirst, out var sLo, out var sHi);
            var (p0, p1, p2, p3) = (Vector3.Transform(c, q0) + t0, Vector3.Transform(c, q1) + t1, Vector3.Transform(c, q2) + t2, Vector3.Transform(c, q3) + t3);
            var (oLo, oHi) = (Vector3.Min(Vector3.Min(p0, p1), Vector3.Min(p2, p3)), Vector3.Max(Vector3.Max(p0, p1), Vector3.Max(p2, p3)));
            Assert.AreEqual(Bits(p0), Bits(first));
            Assert.AreEqual(Bits(oLo), Bits(lo));
            Assert.AreEqual(Bits(oHi), Bits(hi));
            Assert.AreEqual(Bits(first), Bits(sFirst));
            Assert.AreEqual(Bits(lo), Bits(sLo));
            Assert.AreEqual(Bits(hi), Bits(sHi));
        }
    }

    /// <summary>The filled set, from the kernel on 1, 3 and 8 threads, is VoxelContact's FilledCells (copied here) array for array, bit for bit.</summary>
    [TestMethod]
    public void FillIsTheFilledSetItReplacedWhateverTheGroupSize()
    {
        foreach (var seed in new[] { 1, 2 })
        {
            var grid = Probe(seed);
            var oracle = FilledOracle(grid);
            foreach (var size in new[] { 1, 3, 8 })
            {
                var k = FillKernel(grid, size);
                Assert.AreEqual(oracle.Bricks.Count, k.Bricks, $"group {size}: bricks");
                CollectionAssert.AreEqual(oracle.Index, k.Index, $"group {size}: index");
                CollectionAssert.AreEqual(oracle.Rank, k.Rank, $"group {size}: rank");
                CollectionAssert.AreEqual(oracle.RankIndex, k.RankIndex, $"group {size}: rank index");
                CollectionAssert.AreEqual(oracle.Center.Select(Bits).ToList(), k.Center.Select(Bits).ToList(), $"group {size}: centre");
                CollectionAssert.AreEqual(oracle.RankCenter.Select(Bits).ToList(), k.RankCenter.Select(Bits).ToList(), $"group {size}: rank centre");
                for (var b = 0; b < k.Bricks; b++)
                {
                    var (centre, radius, start, count) = oracle.Bricks[b];
                    Assert.AreEqual((start, count), (k.Start[b], k.Count[b]), $"group {size}, brick {b}");
                    Assert.AreEqual(Bits(centre), Bits(k.BrickCenter[b]), $"group {size}, brick {b}: centre");
                    Assert.AreEqual(Bits(radius), Bits(k.Radius[b]), $"group {size}, brick {b}: radius");
                }
            }
        }
    }

    /// <summary>
    /// The candidates and their bricks, from the kernel on 1, 3 and 8 threads, are VoxelContact's Candidates and BuildBricks (copied here): the same
    /// cells in the same order, the same reach box, the same bricks taken whole, the same candidate bricks, over poses that sweep the probe through,
    /// past and into the field's box.
    /// </summary>
    [TestMethod]
    public void CandidatesAndBricksAreTheCodeTheyReplacedWhateverTheGroupSize()
    {
        var grid = Probe(3);
        var filled = FillKernel(grid, 1);
        var oracleFilled = FilledOracle(grid);
        var rng = new Random(11);
        float U() => (float)rng.NextDouble() - 0.5f;
        var (some, whole) = (0, 0);
        for (var n = 0; n < 60; n++)
        {
            var poses = new (Quaternion Q, Vector3 T)[4];
            var axis = Vector3.Normalize(new Vector3(U(), U(), U()));
            var start = new Vector3(U(), U(), U()) * 1.2f;
            var step = new Vector3(U(), U(), U()) * 0.3f;
            for (var i = 0; i < 4; i++)
            {
                poses[i] = (Quaternion.CreateFromAxisAngle(axis, (U() + i) * 0.4f), start + (step * i));
            }

            var half = n % 2 == 0 ? new Vector3(0.12f, 0.2f, 0.1f) : new Vector3(0.3f, 0.6f, 0.3f);
            var bow = 0.01f + (0.02f * (float)rng.NextDouble());
            var oracle = CandidatesOracle(oracleFilled, half, bow, poses);
            var oracleBricks = BricksOracle(grid, oracle.Index, oracle.Center);
            some += oracle.Index.Count > 0 ? 1 : 0;
            whole += oracle.Lazy.Count > 0 ? 1 : 0;
            foreach (var size in new[] { 1, 3, 8 })
            {
                var k = CandidatesKernel(grid, filled, half, bow, poses, size);
                CollectionAssert.AreEqual(oracle.Index, k.Index, $"pose {n}, group {size}: cells");
                CollectionAssert.AreEqual(oracle.Center.Select(Bits).ToList(), k.Center.Select(Bits).ToList(), $"pose {n}, group {size}: centres");
                CollectionAssert.AreEqual(oracle.Lazy, k.Lazy, $"pose {n}, group {size}: bricks taken whole");
                Assert.AreEqual(Bits(oracle.Lo), Bits(k.Lo), $"pose {n}, group {size}: reach low");
                Assert.AreEqual(Bits(oracle.Hi), Bits(k.Hi), $"pose {n}, group {size}: reach high");
                CollectionAssert.AreEqual(oracleBricks.Start, k.BrickStart, $"pose {n}, group {size}: brick starts");
                CollectionAssert.AreEqual(oracleBricks.Slots, k.BrickSlots, $"pose {n}, group {size}: brick slots");
                CollectionAssert.AreEqual(oracleBricks.Center.Select(Bits).ToList(), k.BrickCenter.Select(Bits).ToList(), $"pose {n}, group {size}: brick centres");
                CollectionAssert.AreEqual(oracleBricks.Radius.Select(Bits).ToList(), k.BrickRadius.Select(Bits).ToList(), $"pose {n}, group {size}: brick radii");
            }
        }

        Assert.IsTrue(some > 10 && whole > 3, $"the poses must find cells ({some}) and take bricks whole ({whole}), or the comparison says nothing");
    }

    // ---- The kernel, on one thread or a group of real threads -------------------------------------------------------------------------------

    private sealed record FillResult(int Bricks, int[] Index, Vector3[] Center, int[] Rank, int[] RankIndex, Vector3[] RankCenter, int[] Start, int[] Count,
        Vector3[] BrickCenter, float[] Radius);

    private static FillResult FillKernel(VoxelGrid grid, int size)
    {
        var shape = KGrid.Of(grid);
        var material = KView.Of(grid.Materials);
        var count = SetupKernel.CountFilled(shape, material);
        var lattice = SetupKernel.LatticeSize(shape, SetupKernel.FilledBrick);
        var latticeArray = Enumerable.Repeat(-1, lattice).ToArray();
        var r = new FillResult(0, new int[count], new Vector3[count], new int[count], new int[count], new Vector3[count], new int[lattice], new int[lattice],
            new Vector3[lattice], new float[lattice]);
        var v = new SetupKernel.FillViews<ArrayKView<int>, ArrayKView<byte>, ArrayKView<float>, Vector3KView>
        {
            Material = material,
            Lattice = new(latticeArray),
            BrickKey = new(new int[lattice]),
            BrickOfCell = new(new int[count]),
            BrickFill = new(new int[lattice]),
            BrickLow = new(new Vector3[lattice]),
            BrickHigh = new(new Vector3[lattice]),
            BrickStart = new(r.Start),
            BrickCount = new(r.Count),
            BrickCenter = new(r.BrickCenter),
            BrickRadius = new(r.Radius),
            Index = new(r.Index),
            Rank = new(r.Rank),
            Center = new(r.Center),
            RankIndex = new(r.RankIndex),
            RankCenter = new(r.RankCenter),
        };
        var shared = new ArrayKView<int>(new int[1]);
        var bricks = RunGroup(size, g => SetupKernel.Fill(shape, ref v, ref shared, g));
        Assert.IsTrue(latticeArray.All(x => x == -1), "the lattice is left empty for the next grid");
        return r with { Bricks = bricks };
    }

    private sealed record CandidateResult(List<int> Index, List<Vector3> Center, List<(int, int)> Lazy, Vector3 Lo, Vector3 Hi,
        int[] BrickStart, int[] BrickSlots, Vector3[] BrickCenter, float[] BrickRadius);

    private static CandidateResult CandidatesKernel(VoxelGrid grid, FillResult all, Vector3 half, float bow, (Quaternion Q, Vector3 T)[] poses, int size)
    {
        var count = all.Index.Length;
        var (cellIndex, cellCenter) = (new int[count], new Vector3[count]);
        var (lazyStart, lazyCount) = (new int[all.Bricks], new int[all.Bricks]);
        var c = new SetupKernel.CandidateConsts
        {
            Half = KVec3.From(half),
            Bow = bow,
            Path = new KPath4
            {
                Q0 = KQuat.From(poses[0].Q),
                Q1 = KQuat.From(poses[1].Q),
                Q2 = KQuat.From(poses[2].Q),
                Q3 = KQuat.From(poses[3].Q),
                T0 = KVec3.From(poses[0].T),
                T1 = KVec3.From(poses[1].T),
                T2 = KVec3.From(poses[2].T),
                T3 = KVec3.From(poses[3].T),
            },
            Bricks = all.Bricks,
            Cells = count,
        };
        var v = new SetupKernel.CandidateViews<ArrayKView<int>, ArrayKView<float>, Vector3KView, ArrayKView<ulong>>
        {
            BrickStart = new(all.Start),
            BrickCount = new(all.Count),
            Rank = new(all.Rank),
            RankIndex = new(all.RankIndex),
            BrickCenter = new(all.BrickCenter),
            Center = new(all.Center),
            RankCenter = new(all.RankCenter),
            BrickRadius = new(all.Radius),
            BrickState = new(new int[all.Bricks]),
            Met = new(new int[count]),
            Found = new(new ulong[(count + 63) / 64]),
            ThreadLo = new(new Vector3[size]),
            ThreadHi = new(new Vector3[size]),
            CellIndex = new(cellIndex),
            CellCenter = new(cellCenter),
            LazyStart = new(lazyStart),
            LazyCount = new(lazyCount),
            Shared = new(new int[2]),
        };
        var results = new SetupKernel.CandidateResult[size];
        RunGroup(size, g =>
        {
            results[g.Id] = SetupKernel.Candidates(c, ref v, g);
            return 0;
        });
        var result = results[0];
        Assert.IsTrue(results.All(r => r.Count == result.Count && r.Lazy == result.Lazy && Bits(r.ReachLo) == Bits(result.ReachLo) && Bits(r.ReachHi) == Bits(result.ReachHi)),
            "every thread of the group returns the same result");

        var shape = KGrid.Of(grid);
        var ids = SetupKernel.LatticeSize(shape, SetupKernel.CandidateBrick);
        var most = Math.Min(ids, result.Count);
        var (start, slots, center, radius) = (new int[most + 1], new int[result.Count], new Vector3[most + 1], new float[most + 1]);
        var bv = new SetupKernel.BrickViews<ArrayKView<int>, ArrayKView<float>, Vector3KView>
        {
            CellIndex = new(cellIndex),
            CellCenter = new(cellCenter),
            CountById = new(new int[ids]),
            IdOfSlot = new(new int[result.Count]),
            Used = new(new int[most]),
            Fill = new(new int[most]),
            Start = new(start),
            Slots = new(slots),
            ClearAt = new(new int[most + 1]),
            Center = new(center),
            Radius = new(radius),
        };
        var shared = new ArrayKView<int>(new int[1]);
        var bricks = RunGroup(size, g => SetupKernel.Bricks(shape, result.Count, ref bv, ref shared, g));
        Assert.IsTrue(bv.CountById.Array.All(x => x == 0), "the lattice counts are left zero for the next sweep");
        return new CandidateResult(cellIndex.Take(result.Count).ToList(), cellCenter.Take(result.Count).ToList(),
            Enumerable.Range(0, result.Lazy).Select(i => (lazyStart[i], lazyCount[i])).ToList(), result.ReachLo.ToVector3(), result.ReachHi.ToVector3(),
            start.Take(bricks + 1).ToArray(), slots, center.Take(bricks).ToArray(), radius.Take(bricks).ToArray());
    }

    // ---- The code the kernel replaced (VoxelContact's FilledCells, Candidates and BuildBricks, as they were) -------------------------------

    private sealed record OracleFilled(int[] Index, Vector3[] Center, List<(Vector3 Center, float Radius, int Start, int Count)> Bricks, int[] Rank, int[] RankIndex,
        Vector3[] RankCenter);

    private static OracleFilled FilledOracle(VoxelGrid grid)
    {
        const int brickSize = 8;
        var count = 0;
        for (var i = 0; i < grid.CellCount; i++)
        {
            count += grid.MaterialAt(i) != 0 ? 1 : 0;
        }

        var brickOfCell = new int[count];
        var brickIds = new Dictionary<(int, int, int), int>();
        var brickCounts = new List<int>();
        var n = 0;
        for (var i = 0; i < grid.CellCount; i++)
        {
            if (grid.MaterialAt(i) == 0)
            {
                continue;
            }

            var (x, y, z) = grid.Coordinates(i);
            var key = (x / brickSize, y / brickSize, z / brickSize);
            if (!brickIds.TryGetValue(key, out var id))
            {
                brickIds[key] = id = brickCounts.Count;
                brickCounts.Add(0);
            }

            brickCounts[id]++;
            brickOfCell[n++] = id;
        }

        var starts = new int[brickCounts.Count];
        for (var k = 1; k < starts.Length; k++)
        {
            starts[k] = starts[k - 1] + brickCounts[k - 1];
        }

        var fill = new int[brickCounts.Count];
        var lows = Enumerable.Repeat(new Vector3(float.MaxValue), brickCounts.Count).ToArray();
        var highs = Enumerable.Repeat(new Vector3(float.MinValue), brickCounts.Count).ToArray();
        var (index, center, rank, rankIndex, rankCenter) = (new int[count], new Vector3[count], new int[count], new int[count], new Vector3[count]);
        n = 0;
        for (var i = 0; i < grid.CellCount; i++)
        {
            if (grid.MaterialAt(i) == 0)
            {
                continue;
            }

            var (x, y, z) = grid.Coordinates(i);
            var c = grid.CellCenter(x, y, z);
            var id = brickOfCell[n];
            var at = starts[id] + fill[id]++;
            (index[at], center[at], rank[at], rankIndex[n], rankCenter[n]) = (i, c, n, i, c);
            lows[id] = Vector3.Min(lows[id], c);
            highs[id] = Vector3.Max(highs[id], c);
            n++;
        }

        var bricks = Enumerable.Range(0, brickCounts.Count)
            .Select(k => ((lows[k] + highs[k]) * 0.5f, 0.5f * Vector3.Distance(lows[k], highs[k]), starts[k], brickCounts[k]))
            .ToList();
        return new OracleFilled(index, center, bricks, rank, rankIndex, rankCenter);
    }

    private static (List<int> Index, List<Vector3> Center, List<(int, int)> Lazy, Vector3 Lo, Vector3 Hi) CandidatesOracle(OracleFilled all, Vector3 half, float bow,
        (Quaternion Q, Vector3 T)[] poses)
    {
        const float insideSlack = 1e-4f;
        var (q0, t0, q1, t1, q2, t2, q3, t3) = (poses[0].Q, poses[0].T, poses[1].Q, poses[1].T, poses[2].Q, poses[2].T, poses[3].Q, poses[3].T);
        var found = new ulong[(all.Index.Length + 63) / 64];
        var reachLo = new Vector3(float.MaxValue);
        var reachHi = new Vector3(float.MinValue);
        var lazy = new List<(int, int)>();
        bool Meets(Vector3 lo, Vector3 hi, float widen) =>
            lo.X - widen <= half.X && hi.X + widen >= -half.X && lo.Y - widen <= half.Y && hi.Y + widen >= -half.Y && lo.Z - widen <= half.Z && hi.Z + widen >= -half.Z;
        foreach (var brick in all.Bricks)
        {
            var b0 = Vector3.Transform(brick.Center, q0) + t0;
            var b1 = Vector3.Transform(brick.Center, q1) + t1;
            var b2 = Vector3.Transform(brick.Center, q2) + t2;
            var b3 = Vector3.Transform(brick.Center, q3) + t3;
            var blo = Vector3.Min(Vector3.Min(Vector3.Min(Vector3.Min(new Vector3(float.MaxValue), b0), b1), b2), b3);
            var bhi = Vector3.Max(Vector3.Max(Vector3.Max(Vector3.Max(new Vector3(float.MinValue), b0), b1), b2), b3);
            if (!Meets(blo, bhi, bow + brick.Radius))
            {
                continue;
            }

            var inside = half + new Vector3(bow - brick.Radius - insideSlack);
            if (MathF.Abs(b0.X) <= inside.X && MathF.Abs(b0.Y) <= inside.Y && MathF.Abs(b0.Z) <= inside.Z)
            {
                for (var i = brick.Start; i < brick.Start + brick.Count; i++)
                {
                    found[all.Rank[i] >> 6] |= 1UL << (all.Rank[i] & 63);
                }

                lazy.Add((brick.Start, brick.Count));
                continue;
            }

            for (var i = brick.Start; i < brick.Start + brick.Count; i++)
            {
                var c = all.Center[i];
                var p0 = Vector3.Transform(c, q0) + t0;
                var p1 = Vector3.Transform(c, q1) + t1;
                var p2 = Vector3.Transform(c, q2) + t2;
                var p3 = Vector3.Transform(c, q3) + t3;
                var lo = Vector3.Min(Vector3.Min(p0, p1), Vector3.Min(p2, p3));
                var hi = Vector3.Max(Vector3.Max(p0, p1), Vector3.Max(p2, p3));
                if (Meets(lo, hi, bow))
                {
                    found[all.Rank[i] >> 6] |= 1UL << (all.Rank[i] & 63);
                    reachLo = Vector3.Min(reachLo, lo - new Vector3(bow));
                    reachHi = Vector3.Max(reachHi, hi + new Vector3(bow));
                }
            }
        }

        var (index, center) = (new List<int>(), new List<Vector3>());
        for (var w = 0; w < found.Length; w++)
        {
            for (var bits = found[w]; bits != 0; bits &= bits - 1)
            {
                var r = (w * 64) + BitOperations.TrailingZeroCount(bits);
                index.Add(all.RankIndex[r]);
                center.Add(all.RankCenter[r]);
            }
        }

        return (index, center, lazy, reachLo, reachHi);
    }

    private static (int[] Start, int[] Slots, Vector3[] Center, float[] Radius) BricksOracle(VoxelGrid grid, List<int> cellIndex, List<Vector3> cellCenter)
    {
        const int side = 4;
        var (nx, ny, _) = grid.Dimensions;
        var (bx, by) = ((nx + side - 1) / side, (ny + side - 1) / side);
        var order = new List<int>();
        var members = new Dictionary<int, List<int>>();
        for (var s = 0; s < cellIndex.Count; s++)
        {
            var (x, y, z) = grid.Coordinates(cellIndex[s]);
            var id = (x / side) + (bx * ((y / side) + (by * (z / side))));
            if (!members.TryGetValue(id, out var list))
            {
                members[id] = list = [];
                order.Add(id);
            }

            list.Add(s);
        }

        var start = new List<int>();
        var slots = new List<int>();
        var centers = new List<Vector3>();
        var radii = new List<float>();
        foreach (var id in order)
        {
            start.Add(slots.Count);
            slots.AddRange(members[id]);
            var lo = new Vector3(float.MaxValue);
            var hi = new Vector3(float.MinValue);
            foreach (var s in members[id])
            {
                lo = Vector3.Min(lo, cellCenter[s]);
                hi = Vector3.Max(hi, cellCenter[s]);
            }

            var mid = (lo + hi) * 0.5f;
            var far = members[id].Aggregate(0f, (f, s) => MathF.Max(f, Vector3.Distance(cellCenter[s], mid)));
            centers.Add(mid);
            radii.Add(far + 1e-4f);
        }

        start.Add(slots.Count);
        return (start.ToArray(), slots.ToArray(), centers.ToArray(), radii.ToArray());
    }

    // ---- Groups -----------------------------------------------------------------------------------------------------------------------------

    private delegate int GroupRun(Runner g);

    /// <summary>Runs a kernel on one thread or as a group of real threads, and returns what every thread returned (they must agree).</summary>
    private static int RunGroup(int size, GroupRun run)
    {
        if (size == 1)
        {
            return run(new Runner(0, 1, null));
        }

        var results = new int[size];
        using var barrier = new Barrier(size);
        var threads = Enumerable.Range(0, size).Select(id => new Thread(() => results[id] = run(new Runner(id, size, barrier)))).ToList();
        threads.ForEach(t => t.Start());
        threads.ForEach(t => t.Join());
        Assert.IsTrue(results.All(r => r == results[0]), "every thread of the group returns the same result");
        return results[0];
    }

    private readonly struct Runner(int id, int size, Barrier? barrier) : IKGroup
    {
        public int Id => id;

        public int Size => size;

        public void Barrier() => barrier?.SignalAndWait();

        public int ExclusiveSum(int value, out int total)
        {
            var b = barrier;
            return GroupScan.ExclusiveSum(b, id, size, value, out total, () => b!.SignalAndWait());
        }

        public float FusedMultiplyAdd(float a, float b, float c) => MathF.FusedMultiplyAdd(a, b, c);

        public void AtomicMin(ref int target, int value) => GroupScan.AtomicMin(ref target, value);

        public int FloatBits(float value) => BitConverter.SingleToInt32Bits(value);

        public float BitsFloat(int bits) => BitConverter.Int32BitsToSingle(bits);

        public void AtomicOr(ref ulong target, ulong value) => Interlocked.Or(ref target, value);

        public long Clock() => 0;

        public void PathBox(in KPath4 path, in KVec3 c, out KVec3 first, out KVec3 lo, out KVec3 hi) => KMath.PathBox(path, c, out first, out lo, out hi);

        public int OfferSlots(ulong bits, in KQuat q, in KVec3 t, in PatchKernel.FrontShape front, float reach, int mark, int order, ref KVec3 centers, ref int cells, ref byte material, ref byte frontMaterial, ref int leadStamp, ref float lead, ref byte leadMaterial, ref int orderOf) => -1;

        public int HitSlots(in KQuat q, in KVec3 t, in KGrid field, int brokenMark, ref int slots, int count, ref KVec3 centers, ref int cells, ref byte probeMaterial, ref byte fieldMaterial, ref int brokenStamp, ref int slotField, ref ulong live) => -1;

        public bool CellPaths(in KPath4 path, in KVec3 half, float bow, ref KVec3 centers, int count, ref int rank, ref int met, ref KVec3 lo, ref KVec3 hi) => false;

        public bool CellReach(in KPath4 path, float bow, ref KVec3 centers, int count, ref KVec3 lo, ref KVec3 hi) => false;

        public int FillFront(in PatchKernel.FrontShape s, in KGrid field, int brokenMark, ref byte material, ref byte brokenWas, ref int brokenStamp, ref float front, ref byte frontMaterial) => -1;
    }
}
