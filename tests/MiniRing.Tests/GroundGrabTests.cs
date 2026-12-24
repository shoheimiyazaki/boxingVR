using MiniRing.Grab;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// 倒れた相手を掴んで引きずる・持ち上げる（docs/GRAB.md、STAGES_PLAN §6.4a の完了の条件①）。掴む側の指令は同じ実行部（<see cref="GroundGrab"/>）で、
/// 相手の体重の比だけを変える。引けるか・持ち上がるかは、相手の質量・床の摩擦と、腕の筋（体の質量を借りる割合）・握り・脚の支え
/// （手にぶら下がる重さを脚が感じる: <see cref="Fighter.HandLoad"/>）だけで決まる。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class GroundGrabTests
{
    /// <summary>持ち上がったと見る、相手の重心の上がり [m]（上体が腰の高さほどへ起きる）。軽い・重いで同じ式。</summary>
    private const float LiftedRise = 0.4f;

    // 頭の側から胸を掴める倒れ方になる種（種 2 は横から近づいて腕が前へ伸び、どの体重でも持ち上がらない: docs/GRAB.md）。
    private static readonly int[] Seeds = [1, 3];

    // 標準の相手は、2 人の顔を替えた 12 回の平均と割合で見る（2026-12-25、体の版 172 仮）。倒れ方と引く足の拍子は頭の重さの 0.1 kg の違いで変わり、1 つの顔では種を替えても
    // 持ち上がりが同じ値になる（独立な標本にならない）。前は体が変わるたびに、1 m 引きずれる種を選び直していた。顔 16 通り × 種 2 つで測ると、体の版 171 と 172 は
    // 持ち上がりの平均 0.370・0.380 m、1 m 以上引きずれた回 17・18 / 32 で、差は無い。
    private const int Faces = 12;
    private const float StandardLiftedRise = 0.35f;

    [TestMethod]
    public void StandardOpponent_IsDraggedAMetre_AndLifted()
    {
        var runs = Enumerable.Range(0, Faces).AsParallel().AsOrdered().WithDegreeOfParallelism(4)
            .Select(i => GroundGrabDrill.Run(1f, seed: 12, dragSeconds: 12f, grabberFace: FaceSpec.For($"red{i}"), downFace: FaceSpec.For($"blue{i * 5 % 16}"))).ToList();
        Console.WriteLine(string.Join(" / ", runs.Select(r => $"lift {r.LiftRise:F2} drag {r.Dragged:F2}{(r.GrabberStood ? "" : " 倒れた")}")));
        Assert.IsTrue(runs.All(r => r.Held), "掴めなかった回がある");
        Assert.IsGreaterThanOrEqualTo(StandardLiftedRise, runs.Average(r => r.LiftRise), "重心の上がりの平均 [m]");
        Assert.IsGreaterThanOrEqualTo(Faces / 4, runs.Count(r => r.GrabberStood && r.Dragged >= 1f), "立ったまま 1 m 以上引きずれた回");
    }

    [TestMethod]
    public void LightOpponent_IsLifted_HeavyOpponentIsNot()
    {
        foreach (var seed in Seeds)
        {
            var light = GroundGrabDrill.Run(0.6f, seed, dragSeconds: 0f);
            var heavy = GroundGrabDrill.Run(1.5f, seed, dragSeconds: 0f);
            Assert.IsTrue(light.Held && heavy.Held, $"seed {seed}: 掴めなかった");
            Assert.IsGreaterThanOrEqualTo(LiftedRise, light.LiftRise, $"seed {seed}: 軽い相手（体重の比 0.6）の重心の上がり {light.LiftRise:F3} m");
            Assert.IsLessThan(LiftedRise, heavy.LiftRise, $"seed {seed}: 重い相手（体重の比 1.5）の重心の上がり {heavy.LiftRise:F3} m");
        }
    }
}
