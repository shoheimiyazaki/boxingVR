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
    }

    private readonly struct ThreadGroup(int id, int size, Barrier barrier) : IKGroup
    {
        public int Id => id;

        public int Size => size;

        public void Barrier() => barrier.SignalAndWait();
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
    }
}
