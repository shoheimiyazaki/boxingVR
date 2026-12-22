using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels;
using Aigis.Physics.Voxels.Kernels;

namespace MiniRing.Tests;

/// <summary>
/// 2026-11-29（docs/plans/GPU_VOXEL_PLAN.md §7 段 A）: 接触をカーネルの形で 1 度だけ書いたもの（CPU は直接呼び、GPU は同じコードを ILGPU で回す）が、
/// 置き換えた System.Numerics の式とビット単位で同じ値を出すこと、群のスレッドの数に依らず同じ答え（触れたセルの並びも）を出すこと。
/// 試合のチェックサムが動かないことは <see cref="VoxelShortcutTests"/>（参照の道と比べる）と ReplayTests が見る。
/// </summary>
[TestClass]
[TestCategory("slow")]
[TestCategory("L1")]
public sealed class ContactKernelTests
{
    private static readonly VoxelPalette Palette = new(
    [
        new VoxelMaterial("empty", VoxelTissue.Empty, 1f, false, Vector4.Zero, Vector4.Zero),
        new VoxelMaterial("flesh", VoxelTissue.Flesh, 1f, false, Vector4.One, Vector4.One),
    ]);

    private static float Unit(Random rng) => (float)rng.NextDouble() - 0.5f;

    private static void AssertSame(float expected, float actual, string what) =>
        Assert.AreEqual(BitConverter.SingleToInt32Bits(expected), BitConverter.SingleToInt32Bits(actual), $"{what}: {expected:R} vs {actual:R}");

    [TestMethod]
    public void KernelRotationAndLengthAreBitForBitTheLibrary()
    {
        var rng = new Random(11);
        for (var i = 0; i < 200_000; i++)
        {
            var q = Quaternion.Normalize(new Quaternion(Unit(rng), Unit(rng), Unit(rng), Unit(rng)));
            var v = new Vector3(Unit(rng), Unit(rng), Unit(rng)) * (i % 7 == 0 ? 1e-6f : 1.6f);
            var t = new Vector3(Unit(rng), Unit(rng), Unit(rng));
            var expected = Vector3.Transform(v, q) + t;
            var actual = KMath.RotateAdd(KQuat.From(q), KVec3.From(v), KVec3.From(t));
            AssertSame(expected.X, actual.X, $"x {i}");
            AssertSame(expected.Y, actual.Y, $"y {i}");
            AssertSame(expected.Z, actual.Z, $"z {i}");
            AssertSame(v.Length(), KMath.Length(v.X, v.Y, v.Z), $"length {i}");
        }
    }

    /// <summary>The dot, cross, normalize and the basis across a blow (the contact patch's bins) are bit for bit System.Numerics's.</summary>
    [TestMethod]
    public void KernelDotCrossAndBasisAreBitForBitTheLibrary()
    {
        var rng = new Random(14);
        for (var i = 0; i < 200_000; i++)
        {
            var a = new Vector3(Unit(rng), Unit(rng), Unit(rng)) * (i % 5 == 0 ? 1e-4f : 3f);
            var b = new Vector3(Unit(rng), Unit(rng), Unit(rng));
            AssertSame(Vector3.Dot(a, b), KMath.Dot(KVec3.From(a), KVec3.From(b)), $"dot {i}");
            var cross = Vector3.Cross(a, b);
            var kc = KMath.Cross(KVec3.From(a), KVec3.From(b));
            AssertSame(cross.X, kc.X, $"cross x {i}");
            AssertSame(cross.Y, kc.Y, $"cross y {i}");
            AssertSame(cross.Z, kc.Z, $"cross z {i}");
            var along = Vector3.Normalize(a);
            if (i % 9 == 0)
            {
                along = Vector3.Normalize(new Vector3(0.9f + (0.02f * Unit(rng)), 0.1f * Unit(rng), 0.1f * Unit(rng))); // near the switch of the side axis
            }

            var u = Vector3.Normalize(Vector3.Cross(along, MathF.Abs(along.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY));
            var w = Vector3.Cross(along, u);
            KMath.Basis(KVec3.From(along), out var ku, out var kw);
            AssertSame(u.X, ku.X, $"u x {i}");
            AssertSame(u.Y, ku.Y, $"u y {i}");
            AssertSame(u.Z, ku.Z, $"u z {i}");
            AssertSame(w.X, kw.X, $"w x {i}");
            AssertSame(w.Y, kw.Y, $"w y {i}");
            AssertSame(w.Z, kw.Z, $"w z {i}");
        }

        var grid = new VoxelGrid(Palette, new Vector3(0.09f, 0.31f, 0.07f), (18, 51, 13), (_, _) => 1);
        var shape = KGrid.Of(grid);
        for (var z = 0; z < 13; z++)
        {
            for (var y = 0; y < 51; y++)
            {
                for (var x = 0; x < 18; x++)
                {
                    var c = grid.CellCenter(x, y, z);
                    var kc = shape.CellCenter(x, y, z);
                    Assert.AreEqual(grid.Index(x, y, z), shape.Index(x, y, z));
                    AssertSame(c.X, kc.X, "centre x");
                    AssertSame(c.Y, kc.Y, "centre y");
                    AssertSame(c.Z, kc.Z, "centre z");
                }
            }
        }
    }

    /// <summary>
    /// 段 A-5: the contact point in the world (<see cref="Vector3.Transform(Vector3, Matrix4x4)"/> of a grid's frame), the per-component divide,
    /// min and max (the swept box, the effective mass's inertia floor) are bit for bit System.Numerics's on this CPU.
    /// </summary>
    [TestMethod]
    public void KernelTransformDivideMinMaxAreBitForBitTheLibrary()
    {
        var rng = new Random(15);
        var fused = System.Runtime.Intrinsics.X86.Fma.IsSupported || System.Runtime.Intrinsics.Arm.AdvSimd.IsSupported ? 1 : 0;
        for (var i = 0; i < 200_000; i++)
        {
            var q = Quaternion.Normalize(new Quaternion(Unit(rng), Unit(rng), Unit(rng), Unit(rng)));
            var frame = Matrix4x4.CreateTranslation(Unit(rng) * 0.1f, Unit(rng), Unit(rng) * 0.1f) * Matrix4x4.CreateFromQuaternion(q)
                * Matrix4x4.CreateTranslation(Unit(rng) * 6f, Unit(rng) * 2f, Unit(rng) * 6f);
            var v = new Vector3(Unit(rng), Unit(rng), Unit(rng)) * (i % 5 == 0 ? 1e-3f : 0.4f);
            var expected = Vector3.Transform(v, frame);
            var actual = KMath.TransformPoint(KAffine.From(frame), KVec3.From(v), fused, default(CpuGroup));
            AssertSame(expected.X, actual.X, $"transform x {i}");
            AssertSame(expected.Y, actual.Y, $"transform y {i}");
            AssertSame(expected.Z, actual.Z, $"transform z {i}");
            var count = rng.Next(1, 400);
            var divided = v / count;
            var kd = KMath.Divide(KVec3.From(v), count);
            AssertSame(divided.X, kd.X, $"divide x {i}");
            AssertSame(divided.Y, kd.Y, $"divide y {i}");
            AssertSame(divided.Z, kd.Z, $"divide z {i}");
            // Signed zeros on every tenth pair (the swept box's corners can be exactly 0).
            var b = i % 10 == 0 ? new Vector3(-0f, 0f, v.Z) : new Vector3(Unit(rng), Unit(rng), Unit(rng));
            var a = i % 10 == 0 ? new Vector3(0f, -0f, -v.Z) : v;
            var min = Vector3.Min(a, b);
            var max = Vector3.Max(a, b);
            var kmin = KMath.Min(KVec3.From(a), KVec3.From(b));
            var kmax = KMath.Max(KVec3.From(a), KVec3.From(b));
            AssertSame(min.X, kmin.X, $"min x {i}");
            AssertSame(min.Y, kmin.Y, $"min y {i}");
            AssertSame(min.Z, kmin.Z, $"min z {i}");
            AssertSame(max.X, kmax.X, $"max x {i}");
            AssertSame(max.Y, kmax.Y, $"max y {i}");
            AssertSame(max.Z, kmax.Z, $"max z {i}");
        }
    }

    [TestMethod]
    public void KernelCellLookupIsTheGridsOwn()
    {
        var rng = new Random(12);
        var grid = new VoxelGrid(Palette, new Vector3(0.09f, 0.31f, 0.07f), (18, 51, 13), (_, _) => 1);
        var shape = KGrid.Of(grid);
        for (var i = 0; i < 200_000; i++)
        {
            // Mostly inside, some outside; every tenth point on a cell boundary (± a few ulps), where the divide's rounding decides.
            var p = new Vector3(Unit(rng) * 0.1f, Unit(rng) * 0.33f, Unit(rng) * 0.08f);
            if (i % 10 == 0)
            {
                var x = rng.Next(grid.Dimensions.X + 1);
                var edge = (x * grid.CellSize.X) - grid.HalfExtents.X;
                p.X = BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(edge) + rng.Next(-4, 5));
            }

            Assert.AreEqual(grid.CellAt(p), shape.CellAt(KVec3.From(p)), $"point {i}: {p}");
        }
    }

    /// <summary>The overlap kernel run as one thread (the CPU path) and as groups of real threads (the GPU's shape) gives the same hits in the same order.</summary>
    [TestMethod]
    public void OverlapKernelGivesTheSameHitsWhateverTheGroupSize()
    {
        var reference = RunOverlaps(1);
        Assert.IsTrue(reference.Sum(r => r.Hits.Count) > 100, "the probe must touch the field, or the comparison says nothing");
        foreach (var size in new[] { 3, 8 })
        {
            var grouped = RunOverlaps(size);
            for (var k = 0; k < reference.Count; k++)
            {
                Assert.AreEqual(reference[k].Result, grouped[k].Result, $"group {size}, sample {k}: result");
                CollectionAssert.AreEqual(reference[k].Hits, grouped[k].Hits, $"group {size}, sample {k}: hits");
            }
        }
    }

    internal static List<(OverlapKernel.Result Result, List<(int Slot, int Field, int X, int Y, int Z)> Hits)> RunOverlaps(int groupSize, Aigis.Compute.CudaContact? cuda = null)
    {
        var rng = new Random(13);
        var field = new VoxelGrid(Palette, new Vector3(0.10f, 0.30f, 0.08f), (20, 60, 16), (_, _) => (byte)(rng.NextDouble() < 0.6 ? 1 : 0));
        const int cells = 1000;
        const int brickSize = 16;
        var bricks = (cells + brickSize - 1) / brickSize;
        var center = new Vector3[cells];
        var index = new int[cells];
        var probeMaterial = new byte[cells];
        for (var i = 0; i < cells; i++)
        {
            center[i] = new Vector3(Unit(rng) * 0.02f, Unit(rng) * 0.4f, Unit(rng) * 0.01f) + new Vector3(0f, (i / brickSize) * 0.004f, 0f);
            index[i] = i;
            probeMaterial[i] = (byte)(rng.Next(10) == 0 ? 0 : 1);
        }

        var brickStart = new int[bricks + 1];
        var brickSlots = new int[cells];
        var brickCenter = new Vector3[bricks];
        var brickRadius = new float[bricks];
        for (var b = 0; b < bricks; b++)
        {
            brickStart[b] = b * brickSize;
            var (from, to) = (b * brickSize, Math.Min(cells, (b + 1) * brickSize));
            var mid = Vector3.Zero;
            for (var i = from; i < to; i++)
            {
                brickSlots[i] = i;
                mid += center[i] / (to - from);
            }

            brickCenter[b] = mid;
            for (var i = from; i < to; i++)
            {
                brickRadius[b] = MathF.Max(brickRadius[b], Vector3.Distance(center[i], mid) + 1e-4f);
            }
        }

        brickStart[bricks] = cells;
        var brokenStamp = new int[field.CellCount];
        for (var i = 0; i < brokenStamp.Length; i += 7)
        {
            brokenStamp[i] = 5;
        }

        var occupied = field.OccupiedBounds()!.Value;
        var sweep = new OverlapKernel.Sweep
        {
            Field = KGrid.Of(field),
            OccupiedLo = KVec3.From(occupied.Center - occupied.HalfExtents - new Vector3(1e-4f)),
            OccupiedHi = KVec3.From(occupied.Center + occupied.HalfExtents + new Vector3(1e-4f)),
            Advance = 0.004f,
            FieldMinCell = 0.005f,
            CellCount = cells,
            BrickCount = bricks,
            Shortcuts = 1,
            BrokenStamp = 5,
        };
        var clearAt = Enumerable.Repeat(int.MinValue / 2, bricks).ToArray();
        var views = new OverlapKernel.Views<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>, Vector3KView, ArrayKView<ulong>>
        {
            BrickStart = new(brickStart),
            BrickSlots = new(brickSlots),
            BrickClearAt = new(clearAt),
            BrickClearSpan = new(new int[bricks]),
            BrickCenter = new(brickCenter),
            BrickRadius = new(brickRadius),
            BrickLive = new(new int[bricks]),
            CellIndex = new(index),
            CellCenter = new(center),
            Position = new(new Vector3[cells]),
            PositionStamp = new(new int[cells]),
            SlotField = new(new int[cells]),
            Live = new(new ulong[(cells + 63) / 64]),
            ProbeMaterial = new(probeMaterial),
            FieldMaterial = KView.Of(field.Materials),
            FieldDistance = new(VoxelDistance.Of(field)),
            BrokenStamp = new(brokenStamp),
            GroupCounts = new(new int[groupSize + 1]),
            HitSlot = new(new int[cells]),
            HitField = new(new int[cells]),
            HitAt = new(new Vector3[cells]),
        };
        var hitSlot = new int[cells];
        var hitField = new int[cells];
        var hitAt = new Vector3[cells];
        views.HitSlot = new(hitSlot);
        views.HitField = new(hitField);
        views.HitAt = new(hitAt);

        var output = new List<(OverlapKernel.Result, List<(int, int, int, int, int)>)>();
        var q0 = Quaternion.Normalize(new Quaternion(0.1f, 0.3f, -0.2f, 1f));
        for (var k = 0; k <= 40; k++)
        {
            var turn = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(0.2f, 1f, 0.4f)), 0.03f * k);
            var sample = new OverlapKernel.Sample
            {
                Q = KQuat.From(turn * q0),
                T = KVec3.From(new Vector3(-0.12f + (0.006f * k), 0.01f, 0.002f * k)),
                K = k,
                Stamp = k + 1,
            };
            OverlapKernel.Result result;
            if (cuda is not null)
            {
                result = cuda.RunOverlaps(sweep, sample, views);
            }
            else if (groupSize == 1)
            {
                result = OverlapKernel.Run(sweep, sample, ref views, default(CpuGroup));
            }
            else
            {
                var results = new OverlapKernel.Result[groupSize];
                using var barrier = new Barrier(groupSize);
                var threads = Enumerable.Range(0, groupSize)
                    .Select(id => new Thread(() => results[id] = OverlapKernel.Run(sweep, sample, ref views, new ThreadGroup(id, groupSize, barrier))))
                    .ToList();
                threads.ForEach(t => t.Start());
                threads.ForEach(t => t.Join());
                Assert.IsTrue(results.All(r => r.Equals(results[0])), "every thread of the group returns the same result");
                result = results[0];
            }

            var hits = Enumerable.Range(0, result.Count)
                .Select(j => (hitSlot[j], hitField[j], BitConverter.SingleToInt32Bits(hitAt[j].X), BitConverter.SingleToInt32Bits(hitAt[j].Y), BitConverter.SingleToInt32Bits(hitAt[j].Z)))
                .ToList();
            output.Add((result, hits));
        }

        return output;
    }

    /// <summary>The heightfield and the contact patches, run as one thread (the CPU path) and as groups of real threads, are the same, bin for bin and in order.</summary>
    [TestMethod]
    public void PatchKernelGivesTheSamePatchWhateverTheGroupSize()
    {
        var reference = RunPatches(1);
        Assert.IsTrue(reference.Patches.Count(p => p.Count > 0) > 10, "the probe must reach the field's face, or the comparison says nothing");
        foreach (var size in new[] { 3, 8 })
        {
            var grouped = RunPatches(size);
            CollectionAssert.AreEqual(reference.Front, grouped.Front, $"group {size}: heightfield");
            for (var k = 0; k < reference.Patches.Count; k++)
            {
                CollectionAssert.AreEqual(reference.Patches[k], grouped.Patches[k], $"group {size}, sample {k}: patch");
            }
        }
    }

    /// <summary>
    /// Fills a heightfield of a random field and takes the patch of a probe sweeping toward it at 41 samples, on one thread, a group of
    /// <paramref name="groupSize"/> real threads, or on <paramref name="cuda"/>. Returns the heightfield (front bits and material per bin, and the
    /// summed counts) and every sample's patch (key, front bits, materials per bin).
    /// </summary>
    internal static (List<long> Front, List<List<(int Bu, int Bw, int Front, byte Probe, byte Field)>> Patches) RunPatches(int groupSize, Aigis.Compute.CudaContact? cuda = null)
    {
        var rng = new Random(15);
        var field = new VoxelGrid(Palette, new Vector3(0.10f, 0.30f, 0.08f), (20, 60, 16), (_, _) => (byte)(rng.NextDouble() < 0.6 ? 1 : 0));
        var brokenStamp = new int[field.CellCount];
        var brokenWas = new byte[field.CellCount];
        for (var i = 0; i < field.CellCount; i += 5)
        {
            if (field.MaterialAt(i) == 0)
            {
                (brokenStamp[i], brokenWas[i]) = (9, 1); // broken this sweep: still in the way
            }
        }

        var grid = KGrid.Of(field);
        var along = KVec3.From(Vector3.Normalize(new Vector3(0.9f, 0.2f, 0.35f)));
        var shape = PatchKernel.Shape(grid, new KVec3(-0.12f, -0.2f, -0.05f), new KVec3(0.05f, 0.25f, 0.07f), along, 0.004f);
        var bins = shape.BinCount;
        var front = new float[bins];
        var frontMaterial = new byte[bins];
        var counts = new int[(shape.Nu + 1) * (shape.Nw + 1)];
        var frontViews = new PatchKernel.FrontViews<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>>
        {
            FieldMaterial = KView.Of(field.Materials),
            BrokenWas = new(brokenWas),
            BrokenStamp = new(brokenStamp),
            Front = new(front),
            Material = new(frontMaterial),
            Counts = new(counts),
            KeyDepth = new(new int[Math.Max(1, bins)]),
            KeyCell = new(new int[Math.Max(1, bins)]),
        };
        var error = cuda is not null
            ? cuda.RunFront(shape, grid, 9, 1, frontViews)
            : RunGroup(groupSize, g => PatchKernel.Fill(shape, grid, 9, 1, ref frontViews, g));
        Assert.AreEqual(0, error, "every field cell's bins lie inside the shape");
        var frontBits = Enumerable.Range(0, bins).Select(i => frontMaterial[i] == 0 ? 0L : ((long)BitConverter.SingleToInt32Bits(front[i]) << 8) | frontMaterial[i])
            .Concat(counts.Select(c => (long)c)).ToList();

        const int cells = 1000;
        const int brickSize = 16;
        var bricks = (cells + brickSize - 1) / brickSize;
        var center = new Vector3[cells];
        var index = new int[cells];
        var probeMaterial = new byte[cells];
        for (var i = 0; i < cells; i++)
        {
            center[i] = new Vector3(Unit(rng) * 0.02f, Unit(rng) * 0.4f, Unit(rng) * 0.01f) + new Vector3(0f, (i / brickSize) * 0.004f, 0f);
            index[i] = i;
            probeMaterial[i] = (byte)(rng.Next(10) == 0 ? 0 : 1 + rng.Next(2));
        }

        var brickStart = new int[bricks + 1];
        var brickSlots = new int[cells];
        var brickCenter = new Vector3[bricks];
        var brickRadius = new float[bricks];
        for (var b = 0; b < bricks; b++)
        {
            brickStart[b] = b * brickSize;
            var (from, to) = (b * brickSize, Math.Min(cells, (b + 1) * brickSize));
            var mid = Vector3.Zero;
            for (var i = from; i < to; i++)
            {
                brickSlots[i] = i;
                mid += center[i] / (to - from);
            }

            brickCenter[b] = mid;
            for (var i = from; i < to; i++)
            {
                brickRadius[b] = MathF.Max(brickRadius[b], Vector3.Distance(center[i], mid) + 1e-4f);
            }
        }

        brickStart[bricks] = cells;
        var patchBu = new int[bins];
        var patchBw = new int[bins];
        var patchFront = new float[bins];
        var patchProbe = new byte[bins];
        var patchField = new byte[bins];
        var views = new PatchKernel.PatchViews<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>, Vector3KView, ArrayKView<ulong>>
        {
            BrickStart = new(brickStart),
            BrickSlots = new(brickSlots),
            BrickLive = new(new int[bricks]),
            BrickCenter = new(brickCenter),
            BrickRadius = new(brickRadius),
            Live = new(new ulong[(cells + 63) / 64]),
            CellIndex = new(index),
            PositionStamp = new(new int[cells]),
            CellCenter = new(center),
            Position = new(new Vector3[cells]),
            ProbeMaterial = new(probeMaterial),
            Front = new(front),
            FrontMaterial = new(frontMaterial),
            Counts = new(counts),
            FrontKeyDepth = new(new int[Math.Max(1, bins)]),
            FrontKeyCell = new(new int[Math.Max(1, bins)]),
            Lead = new(new float[bins]),
            LeadMaterial = new(new byte[bins]),
            LeadStamp = new(new int[bins]),
            Order = new(new int[bins]),
            SlotBin = new(new int[cells]),
            SlotLead = new(new float[cells]),
            GroupCounts = new(new int[Math.Max(groupSize, Aigis.Compute.CudaContact.GroupSize) + 1]),
            PatchBu = new(patchBu),
            PatchBw = new(patchBw),
            PatchFront = new(patchFront),
            PatchProbe = new(patchProbe),
            PatchField = new(patchField),
        };
        var constants = new PatchKernel.PatchConst { Front = shape, Reach = 0.0025f, CellCount = cells, BrickCount = bricks, Shortcuts = 1 };
        var patches = new List<List<(int, int, int, byte, byte)>>();
        var q0 = Quaternion.Normalize(new Quaternion(0.1f, 0.3f, -0.2f, 1f));
        for (var k = 0; k <= 40; k++)
        {
            var turn = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(0.2f, 1f, 0.4f)), 0.03f * k);
            var sample = new PatchKernel.PatchSample
            {
                Q = KQuat.From(turn * q0),
                T = KVec3.From(new Vector3(-0.12f + (0.006f * k), 0.01f, 0.002f * k)),
                Stamp = (k / 2) + 1, // every other sample reuses the positions of the one before (the cache the overlap kernel shares)
                Give = 0.001f * (k % 4),
                LeadMark = k + 1,
            };
            var count = cuda is not null ? cuda.RunPatch(constants, sample, views) : RunGroup(groupSize, g => PatchKernel.Patch(constants, sample, ref views, g));
            patches.Add([.. Enumerable.Range(0, count).Select(j => (patchBu[j], patchBw[j], BitConverter.SingleToInt32Bits(patchFront[j]), patchProbe[j], patchField[j]))]);
        }

        return (frontBits, patches);
    }

    /// <summary>
    /// 段 A-3: what the contact cells bear (give, hold, resistance, area, commonest material, outward face) in kernel form against the code it
    /// replaced (HashSet, sort, LINQ), bit for bit, over random contacts — with few and with many bins across the blow (the stamp and its fallback).
    /// </summary>
    [TestMethod]
    public void HoldKernelIsTheCodeItReplaced()
    {
        foreach (var (seed, capacity) in new[] { (21, 1 << 16), (22, 1 << 16), (23, 4) })
        {
            var (kernel, oracle) = RunHold(seed, capacity);
            for (var i = 0; i < oracle.Length; i++)
            {
                AssertSame(oracle[i], kernel[i], $"seed {seed}, capacity {capacity}, result {i}");
            }
        }
    }

    private static readonly VoxelPalette MechanicsPalette = new(
    [
        new VoxelMaterial("empty", VoxelTissue.Empty, 1f, false, Vector4.Zero, Vector4.Zero),
        new VoxelMaterial("skin", VoxelTissue.Flesh, 1f, false, Vector4.One, Vector4.One, Mechanics: new VoxelMechanics(1100f, 2e6f, 0.004f)),
        new VoxelMaterial("muscle", VoxelTissue.Flesh, 1f, false, Vector4.One, Vector4.One, Mechanics: new VoxelMechanics(1060f, 0.6e6f, 0.006f)),
        new VoxelMaterial("bone", VoxelTissue.Bone, 1f, false, Vector4.One, Vector4.One, Mechanics: new VoxelMechanics(1900f, 120e6f, 0.0005f)),
        new VoxelMaterial("plain", VoxelTissue.Flesh, 1f, false, Vector4.One, Vector4.One),
    ]);

    /// <summary>The kernel's 12 results (<see cref="Aigis.Compute.CudaContact.WriteHold{TI,TF,TB,TV,TR}"/>) on the CPU or <paramref name="cuda"/>, and the old code's.</summary>
    internal static (float[] Kernel, float[] Oracle) RunHold(int seed, int capacity, Aigis.Compute.CudaContact? cuda = null)
    {
        var rng = new Random(seed);
        var field = new VoxelGrid(MechanicsPalette, new Vector3(0.10f, 0.30f, 0.08f), (20, 60, 16), (_, _) => (byte)(rng.NextDouble() < 0.6 ? 1 + rng.Next(4) : 0));
        const int n = 300;
        const int cells = 400;
        var probeMaterial = new byte[cells];
        var cellIndex = new int[cells];
        for (var i = 0; i < cells; i++)
        {
            (probeMaterial[i], cellIndex[i]) = ((byte)rng.Next(5), i);
        }

        var brokenStamp = new int[field.CellCount];
        var brokenWas = new byte[field.CellCount];
        var hitSlot = new int[n];
        var hitField = new int[n];
        var hitAt = new Vector3[n];
        var spread = seed == 22 ? 0.002f : 0.03f; // 22: a small patch (many hits per bin)
        for (var i = 0; i < n; i++)
        {
            hitSlot[i] = rng.Next(cells);
            hitField[i] = rng.Next(field.CellCount);
            if (field.MaterialAt(hitField[i]) == 0)
            {
                (brokenStamp[hitField[i]], brokenWas[hitField[i]]) = (7, (byte)(1 + rng.Next(4)));
            }

            hitAt[i] = new Vector3(Unit(rng), Unit(rng), Unit(rng)) * spread;
        }

        var patchProbe = Enumerable.Range(0, 80).Select(_ => (byte)(1 + rng.Next(4))).ToArray();
        var patchField = Enumerable.Range(0, 80).Select(_ => (byte)(1 + rng.Next(4))).ToArray();
        var along = Vector3.Normalize(new Vector3(Unit(rng), Unit(rng), Unit(rng)));
        const float bin = 0.004f;

        float[] Table(Func<VoxelMechanics, float> pick) =>
            [.. Enumerable.Range(0, 256).Select(m => pick(m == 0 || m >= MechanicsPalette.Count ? VoxelMechanics.Default : MechanicsPalette[(byte)m].MechanicsOrDefault))];

        var c = new HoldKernel.Consts { Count = n, BrokenMark = 7, Bin = bin, DefaultGive = VoxelMechanics.Default.Give, BinCapacity = capacity, Field = KGrid.Of(field) };
        var v = new HoldKernel.Views<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>, Vector3KView>
        {
            HitSlot = new(hitSlot),
            HitField = new(hitField),
            HitAt = new(hitAt),
            CellIndex = new(cellIndex),
            BrokenStamp = new(brokenStamp),
            ProbeMaterial = new(probeMaterial),
            FieldMaterial = KView.Of(field.Materials),
            BrokenWas = new(brokenWas),
            ProbeStrength = new(Table(k => k.Strength)),
            ProbeGive = new(Table(k => k.Give)),
            FieldStrength = new(Table(k => k.Strength)),
            FieldGive = new(Table(k => k.Give)),
            MaterialCount = new(new int[256]),
            KeyU = new(new int[n]),
            KeyW = new(new int[n]),
            BinU = new(new int[n]),
            BinW = new(new int[n]),
            HitStrength = new(new float[n]),
            BinStrength = new(new float[n]),
            Distinct = new(new float[n]),
            BinStamp = new(new int[capacity]),
            BinAt = new(new int[capacity]),
            CellStamp = new(new int[field.CellCount]),
        };
        float[] kernel;
        if (cuda is not null)
        {
            kernel = cuda.RunHold(c, v, KVec3.From(along), patchProbe, patchField, patchProbe.Length, 1);
        }
        else
        {
            kernel = new float[12];
            var (pp, pf) = (new ArrayKView<byte>(patchProbe), new ArrayKView<byte>(patchField));
            Aigis.Compute.CudaContact.WriteHold(c, ref v, KVec3.From(along), ref pp, ref pf, patchProbe.Length, 1, new ArrayKView<float>(kernel));
        }

        // The code the kernel replaced (VoxelContact's …Reference).
        VoxelMechanics K(byte m) => m == 0 ? VoxelMechanics.Default : MechanicsPalette[m].MechanicsOrDefault;
        byte Probe(int i) => probeMaterial[cellIndex[hitSlot[i]]];
        byte Field(int i) => brokenStamp[hitField[i]] == 7 ? brokenWas[hitField[i]] : field.MaterialAt(hitField[i]);
        var u = Vector3.Normalize(Vector3.Cross(along, MathF.Abs(along.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY));
        var w = Vector3.Cross(along, u);
        float Area(float[]? strengths, float atLeast) =>
            Enumerable.Range(0, n).Where(i => strengths is null || strengths[i] >= atLeast)
                .Select(i => ((int)MathF.Floor(Vector3.Dot(hitAt[i], u) / bin), (int)MathF.Floor(Vector3.Dot(hitAt[i], w) / bin))).Distinct().Count() * bin * bin;
        float Resistance(Func<int, byte> side)
        {
            var strengths = Enumerable.Range(0, n).Select(i => K(side(i)).Strength).ToArray();
            return strengths.Distinct().Aggregate(0f, (hold, s) => MathF.Max(hold, s * Area(strengths, s)));
        }

        float Hold(byte[] materials)
        {
            var s = materials.Select(m => MechanicsPalette[m].MechanicsOrDefault.Strength).Order().ToArray();
            var hold = 0f;
            for (var i = 0; i < s.Length; i++)
            {
                hold = MathF.Max(hold, s[i] * (s.Length - i) * bin * bin);
            }

            return hold;
        }

        static byte Commonest(IEnumerable<byte> materials)
        {
            var counts = new int[256];
            foreach (var m in materials)
            {
                counts[m]++;
            }

            var best = 0;
            for (var m = 1; m < 256; m++)
            {
                if (counts[m] > 0 && (best == 0 || counts[m] > counts[best]))
                {
                    best = m;
                }
            }

            return (byte)best;
        }

        float probeGive = 0f, hardest = -1f, fieldGive = VoxelMechanics.Default.Give;
        for (var i = 0; i < n; i++)
        {
            probeGive += K(Probe(i)).Give;
            if (K(Field(i)).Strength > hardest)
            {
                (hardest, fieldGive) = (K(Field(i)).Strength, K(Field(i)).Give);
            }
        }

        var sum = Vector3.Zero;
        foreach (var f in hitField.Distinct())
        {
            var (x, y, z) = field.Coordinates(f);
            foreach (var (dx, dy, dz) in new[] { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1) })
            {
                var (ax, ay, az) = (x + dx, y + dy, z + dz);
                if (ax < 0 || ay < 0 || az < 0 || ax >= 20 || ay >= 60 || az >= 16 || field.At(ax, ay, az) == 0)
                {
                    sum += new Vector3(dx, dy, dz);
                }
            }
        }

        var normal = sum.LengthSquared() > 1e-8f ? Vector3.Normalize(sum) : Vector3.UnitY;
        var oracle = new[]
        {
            MathF.Max(1e-5f, (probeGive / n) + fieldGive),
            Resistance(Probe),
            Resistance(Field),
            Area(null, 0f),
            Hold(patchProbe),
            Hold(patchField),
            Commonest(Enumerable.Range(0, n).Select(Probe)),
            Commonest(Enumerable.Range(0, n).Select(Field)),
            Commonest(patchField),
            normal.X,
            normal.Y,
            normal.Z,
        };
        return (kernel, oracle);
    }

    /// <summary>Runs a kernel on one thread (<see cref="CpuGroup"/>) or as a group of real threads, and returns what every thread returned (they must agree).</summary>
    private static int RunGroup(int size, Func<IKGroupRunner, int> run) => size == 1 ? run(new IKGroupRunner(default)) : RunThreads(size, run);

    private static int RunThreads(int size, Func<IKGroupRunner, int> run)
    {
        var results = new int[size];
        using var barrier = new Barrier(size);
        var threads = Enumerable.Range(0, size).Select(id => new Thread(() => results[id] = run(new IKGroupRunner(new ThreadGroup(id, size, barrier))))).ToList();
        threads.ForEach(t => t.Start());
        threads.ForEach(t => t.Join());
        Assert.IsTrue(results.All(r => r == results[0]), "every thread of the group returns the same result");
        return results[0];
    }

    /// <summary>One thread or a thread of a real group, as one struct type (so a lambda can take either).</summary>
    private readonly struct IKGroupRunner(ThreadGroup? group) : IKGroup
    {
        public int Id => group?.Id ?? 0;

        public int Size => group?.Size ?? 1;

        public void Barrier() => group?.Barrier();

        public int ExclusiveSum(int value, out int total)
        {
            if (group is { } g)
            {
                return g.ExclusiveSum(value, out total);
            }

            total = value;
            return 0;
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

    private readonly struct ThreadGroup(int id, int size, Barrier barrier) : IKGroup
    {
        public int Id => id;

        public int Size => size;

        public void Barrier() => barrier.SignalAndWait();

        public int ExclusiveSum(int value, out int total)
        {
            var b = barrier;
            return GroupScan.ExclusiveSum(b, id, size, value, out total, () => b.SignalAndWait());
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

/// <summary>The overlap kernel on a CUDA device against the CPU (<see cref="ContactKernelTests"/>). Its own class: ILGPU's compile takes seconds.</summary>
[TestClass]
[TestCategory("L1")]
[TestCategory("slow")]
[TestCategory("gpu")]
public sealed class ContactKernelGpuTests
{
    /// <summary>The same samples on a CUDA device (the very kernel code, compiled by ILGPU): the same hits, bit for bit. Inconclusive without a CUDA device.</summary>
    [TestMethod]
    public void OverlapKernelOnTheGpuGivesTheCpusHits()
    {
        using var cuda = Aigis.Compute.CudaContact.TryCreate(out var reason);
        if (cuda is null)
        {
            Assert.Inconclusive(reason);
        }

        var reference = ContactKernelTests.RunOverlaps(1);
        var gpu = ContactKernelTests.RunOverlaps(Aigis.Compute.CudaContact.GroupSize, cuda);
        for (var k = 0; k < reference.Count; k++)
        {
            Assert.AreEqual(reference[k].Result, gpu[k].Result, $"{cuda.DeviceName}, sample {k}: result");
            CollectionAssert.AreEqual(reference[k].Hits, gpu[k].Hits, $"{cuda.DeviceName}, sample {k}: hits");
        }

        // 段 A-2: the heightfield and the contact patches, bit for bit.
        var patchReference = ContactKernelTests.RunPatches(1);
        var patchGpu = ContactKernelTests.RunPatches(Aigis.Compute.CudaContact.GroupSize, cuda);
        CollectionAssert.AreEqual(patchReference.Front, patchGpu.Front, $"{cuda.DeviceName}: heightfield");
        for (var k = 0; k < patchReference.Patches.Count; k++)
        {
            CollectionAssert.AreEqual(patchReference.Patches[k], patchGpu.Patches[k], $"{cuda.DeviceName}, sample {k}: patch");
        }

        // 段 A-3: give, hold, resistance, area, commonest material and outward face, bit for bit (the stamp and its fallback).
        foreach (var (seed, capacity) in new[] { (21, 1 << 16), (22, 1 << 16), (23, 4) })
        {
            var cpu = ContactKernelTests.RunHold(seed, capacity).Kernel;
            var device = ContactKernelTests.RunHold(seed, capacity, cuda).Kernel;
            for (var i = 0; i < cpu.Length; i++)
            {
                Assert.AreEqual(BitConverter.SingleToInt32Bits(cpu[i]), BitConverter.SingleToInt32Bits(device[i]), $"{cuda.DeviceName}, seed {seed}, result {i}: {cpu[i]:R} vs {device[i]:R}");
            }
        }

        // 段 A-4: real blows from a bout, the rest of each after its first touching sample (cuts, stops, crushes), bit for bit: the result, the
        // grids' cells and every edit in order.
        foreach (var (blow, i) in RunKernelTests.CaptureBlows(8, fists: false).Concat(RunKernelTests.CaptureBlows(8, fists: true)).Select((b, i) => (b, i)))
        {
            var cpuViews = RunKernelTests.Clone(blow.Views);
            var expected = RunKernel.Blow(blow.Consts, ref cpuViews, default(CpuGroup));
            var gpuViews = RunKernelTests.Clone(blow.Views);
            var actual = cuda.RunBlow(blow.Consts, gpuViews);
            RunKernelTests.AssertSame(expected, actual, cpuViews, gpuViews, $"{cuda.DeviceName}, blow {i}");
        }
    }
}
