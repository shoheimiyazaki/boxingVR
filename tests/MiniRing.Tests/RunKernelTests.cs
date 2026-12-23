using System.Numerics;
using System.Runtime.InteropServices;
using Aigis.Physics.Voxels;
using Aigis.Physics.Voxels.Kernels;
using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Tests;

using CpuViews = RunKernel.Views<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>, Vector3KView, ArrayKView<ulong>, GrowKView<int>>;

/// <summary>
/// 2026-11-29（docs/plans/GPU_VOXEL_PLAN.md §7 段 A-4）: 掃きの後半（最初に触れた標本から後: エネルギーの引き算・切り込み・止まりの押し・離し・押し出し・面の下の潰れ）を
/// 1 つのカーネル（<see cref="RunKernel"/>）にしたものが、群のスレッドの数に依らず同じ答え（結果・格子の配列・セルの編集の列）を出すこと。入力は本物の試合の打撃を
/// 写し取ったもの（<see cref="VoxelContact.KernelCapture"/>）。前のコードとビット単位で同じことは <see cref="VoxelShortcutTests"/>（参照の道の試合と比べる）が見る。
/// </summary>
[TestClass]
[TestCategory("L1")]
[TestCategory("slow")]
public sealed class RunKernelTests
{
    /// <summary>Real blows (blade cuts, gloved blows that crush beneath a held face, stops pushed apart) give the same result and the same cells
    /// on a group of 3 and of 8 real threads as on one.</summary>
    [TestMethod]
    public void RunKernelGivesTheSameBlowWhateverTheGroupSize()
    {
        var blows = CaptureBlows(8, fists: false).Concat(CaptureBlows(8, fists: true)).ToList();
        foreach (var (blow, i) in blows.Select((b, i) => (b, i)))
        {
            var one = Clone(blow.Views);
            var expected = RunKernel.Blow(blow.Consts, ref one, default(CpuGroup));
            foreach (var size in new[] { 3, 8 })
            {
                var group = Clone(blow.Views);
                var counts = new ArrayKView<int>(new int[size + 1]);
                (group.O.GroupCounts, group.P.GroupCounts) = (counts, counts);
                var actual = RunThreads(size, blow.Consts, group);
                AssertSame(expected, actual, one, group, $"blow {i}, group {size}");
            }
        }
    }

    /// <summary>A blow on <paramref name="size"/> real threads sharing <paramref name="views"/>' arrays; thread 0's result.</summary>
    private static RunKernel.BlowResult RunThreads(int size, RunKernel.Consts consts, CpuViews views)
    {
        var results = new RunKernel.BlowResult[size];
        using var barrier = new Barrier(size);
        using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(1)); // a thread that throws must not leave the others waiting forever
        var threads = Enumerable.Range(0, size).Select(id => new Thread(() =>
        {
            var mine = views;
            results[id] = RunKernel.Blow(consts, ref mine, new ThreadGroup(id, size, barrier, stop.Token));
        })).ToList();
        threads.ForEach(t => t.Start());
        threads.ForEach(t => t.Join());
        return results[0];
    }

    private readonly struct ThreadGroup(int id, int size, Barrier barrier, CancellationToken stop) : IKGroup
    {
        public int Id => id;

        public int Size => size;

        public void Barrier() => barrier.SignalAndWait(stop);

        public int ExclusiveSum(int value, out int total)
        {
            var (b, s) = (barrier, stop);
            return GroupScan.ExclusiveSum(b, id, size, value, out total, () => b.SignalAndWait(s));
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

    /// <summary>One captured blow: its constants, a copy of every array it reads and writes as they were before it ran, and whether it cut.</summary>
    internal sealed record Blow(RunKernel.Consts Consts, CpuViews Views);

    /// <summary>
    /// The first <paramref name="count"/> blows of a bout (seed 1; katanas, or gloved boxers with <paramref name="fists"/>) that edit cells (each run once
    /// on a copy to see: blades cut, gloves crush beneath a held face), with up to three that only push the bodies apart and two plain ones.
    /// Asserts that enough of them edit cells (cuts / crushes), or the comparison says little.
    /// </summary>
    internal static List<Blow> CaptureBlows(int count, bool fists)
    {
        var blows = new List<Blow>();
        int plain = 0, shifts = 0, edits = 0;
        var corners = fists ? BoxingCorners.Default : BoxingCorners.Default with
        {
            Player = SwordBot.Basic, Cpu = SwordBot.Basic,
            PlayerWeapon = WeaponKind.Katana, CpuWeapon = WeaponKind.Katana,
            PlayerTwoHanded = true, CpuTwoHanded = true,
        };
        var before = VoxelContact.KernelCapture;
        VoxelContact.KernelCapture = (in RunKernel.Consts c, in CpuViews v) =>
        {
            if (blows.Count >= count)
            {
                return;
            }

            var trial = Clone(v);
            var r = RunKernel.Blow(c, ref trial, default(CpuGroup));
            if (r.Kind is RunKernel.Missed or RunKernel.Grow)
            {
                return; // no touch, or the buffers grow and the sweep runs again
            }

            var edit = fists ? r.Run.Crushing != 0 : r.Run.EventCount > 0;
            if (edit || (r.MoveProbe != 0 || r.MoveField != 0 ? shifts++ < 3 : plain++ < 2))
            {
                edits += edit ? 1 : 0;
                blows.Add(new Blow(c, Clone(v)));
            }
        };
        try
        {
            // 試合が早く終わって数が足りなければ次の種の試合から足す（主張は本物の打ちでカーネルが同じ答えを出すことで、種 1 の試合の打ちの数ではない。
            // 2026-12-20、足の追従の枝: 種 1 の試合が 7 つ目で終わった）。
            for (var seed = 1; seed <= 4 && blows.Count < count; seed++)
            {
                using var game = new BoxingGame(seed: seed, corners: corners);
                for (var i = 0; i < 60 * 60 && blows.Count < count && !game.MatchOver; i++)
                {
                    game.Step(default, 1f / 60f);
                }
            }
        }
        finally
        {
            VoxelContact.KernelCapture = before;
        }

        Assert.AreEqual(count, blows.Count, "the bout must give enough blows");
        Assert.IsTrue(edits >= 3, fists ? "the gloves must crush" : "the blades must cut");
        return blows;
    }

    /// <summary>A copy of the views over copies of their arrays (an array two views share stays shared between the copies).</summary>
    internal static CpuViews Clone(in CpuViews views) => (CpuViews)Clone(views, new Dictionary<object, object>(ReferenceEqualityComparer.Instance));

    private static object Clone(object value, Dictionary<object, object> copies)
    {
        switch (value)
        {
            case ArrayKView<int> a:
                return new ArrayKView<int>(Copy(a.Array, copies));
            case ArrayKView<float> a:
                return new ArrayKView<float>(Copy(a.Array, copies));
            case ArrayKView<byte> a:
                return new ArrayKView<byte>(Copy(a.Array, copies));
            case ArrayKView<ulong> a:
                return new ArrayKView<ulong>(Copy(a.Array, copies));
            case Vector3KView a:
                return new Vector3KView(Copy(a.Array, copies));
            case GrowKView<int> a:
                return new GrowKView<int>(new GrowBuffer<int>(1) { Items = Copy(a.Buffer.Items, copies) });
            default:
                var copy = value; // a boxed copy of the struct; its fields are replaced in the box
                foreach (var field in value.GetType().GetFields())
                {
                    field.SetValue(copy, Clone(field.GetValue(value)!, copies));
                }

                return copy;
        }
    }

    private static T[] Copy<T>(T[] array, Dictionary<object, object> copies)
    {
        if (!copies.TryGetValue(array, out var copy))
        {
            copy = array.Clone();
            copies[array] = copy;
        }

        return (T[])copy;
    }

    /// <summary>Every array the views see, in field order (the events as a prefix of <paramref name="events"/> edits).</summary>
    private static IEnumerable<(string Name, int[] Bits)> Arrays(object value, string name, int events)
    {
        switch (value)
        {
            case ArrayKView<int> a:
                yield return (name, a.Array);
                break;
            case ArrayKView<float> a:
                yield return (name, MemoryMarshal.Cast<float, int>(a.Array).ToArray());
                break;
            case ArrayKView<byte> a:
                yield return (name, a.Array.Select(b => (int)b).ToArray());
                break;
            case ArrayKView<ulong> a:
                yield return (name, MemoryMarshal.Cast<ulong, int>(a.Array).ToArray());
                break;
            case Vector3KView a:
                yield return (name, MemoryMarshal.Cast<Vector3, int>(a.Array).ToArray());
                break;
            case GrowKView<int> a:
                yield return (name, a.Buffer.Items.Take(events * RunKernel.EventSize).ToArray());
                break;
            default:
                foreach (var field in value.GetType().GetFields())
                {
                    foreach (var inner in Arrays(field.GetValue(value)!, $"{name}.{field.Name}", events))
                    {
                        yield return inner;
                    }
                }

                break;
        }
    }

    /// <summary>What a blow leaves behind: the grids' cells, the cells marked broken this sweep, the edits.</summary>
    private static readonly HashSet<string> Outputs =
    [
        "v.O.ProbeMaterial", "v.O.FieldMaterial", "v.O.BrokenStamp", "v.H.BrokenWas",
        "v.R.ProbeHealth", "v.R.ProbeStain", "v.R.FieldHealth", "v.R.FieldStain", "v.R.Events",
    ];

    /// <summary>The result without its cycle counts (the device's clock: a measurement of the run, not of the blow; the CPU's are 0).</summary>
    private static RunKernel.BlowResult WithoutTiming(RunKernel.BlowResult r)
    {
        var run = r.Run;
        (run.CycOverlap, run.CycGive, run.CycPatch, run.CycStep, run.CycFinish, run.CycCrush) = (0, 0, 0, 0, 0, 0);
        r.Run = run;
        return r;
    }

    /// <summary>The same result and, bit for bit, the same cells and edits after the blow (<see cref="Outputs"/>).</summary>
    internal static void AssertSame(RunKernel.BlowResult expected, RunKernel.BlowResult actual, in CpuViews expectedViews, in CpuViews actualViews, string what)
    {
        expected = WithoutTiming(expected);
        actual = WithoutTiming(actual);
        var e = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref expected, 1)).ToArray();
        var a = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref actual, 1)).ToArray();
        CollectionAssert.AreEqual(e, a, $"{what}: result (kind {expected.Kind} / {actual.Kind}, stopped {expected.Run.StoppedAt} / {actual.Run.StoppedAt}, edits {expected.Run.EventCount} / {actual.Run.EventCount})");
        var left = Arrays(expectedViews, "v", expected.Run.EventCount).ToList();
        var right = Arrays(actualViews, "v", actual.Run.EventCount).ToList();
        for (var i = 0; i < left.Count; i++)
        {
            if (!Outputs.Contains(left[i].Name))
            {
                continue; // scratch: a group fills it in its own way
            }

            CollectionAssert.AreEqual(left[i].Bits, right[i].Bits, $"{what}: {left[i].Name}");
        }
    }
}
