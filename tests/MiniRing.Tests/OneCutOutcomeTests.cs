using MiniRing.Arena;

namespace MiniRing.Tests;

/// <summary>
/// 一太刀の課題（<c>onecut</c>、docs/ONE_CUT.md）の結末の読み。首の付け根で断つと、体は頭の側を残して胴・両腕・両脚を落ちた側にするので、
/// 「頭が落ちたか」だけを見ると首をはねた振りを数え落とし、代わりに腕をはねたと数えていた（2026-12-22）。
/// </summary>
[TestClass]
public class OneCutOutcomeTests
{
    [TestMethod]
    public void Outcome_ReadsWhichSideOfTheBodyWasCutOff()
    {
        using var game = new BoxingGame(seed: 1);
        var foe = game.Cpu;
        var p = foe.Parts;
        var trunk = foe.AllParts.Where(id => id != p.Head && id != p.Chest).ToHashSet();
        var legs = foe.AllParts.Where(id => foe.KindOf(id) is not (BodyPartKind.Head or BodyPartKind.Chest or BodyPartKind.UpperArm or BodyPartKind.Forearm)).ToHashSet();
        (bool Head, bool Arm) Read(params int[] gone) => (OneCutLab.Beheaded(foe, gone.Contains), OneCutLab.ArmSevered(foe, gone.Contains));

        Assert.AreEqual((false, false), Read());
        Assert.AreEqual((true, false), Read(p.Head), "首の真ん中で断つ: 頭が落ちる");
        Assert.AreEqual((true, false), Read([.. trunk]), "首の付け根で断つ: 胴の側が落ちた扱い。腕は胴につながったまま");
        Assert.AreEqual((false, false), Read([.. legs]), "腰で断つ: 首も腕もつながったまま");
        Assert.AreEqual((false, true), Read(p.LeftUpperArm, p.LeftForearm), "肩で断つ: 腕だけ");
        Assert.AreEqual((false, true), Read(p.RightForearm), "肘で断つ: 腕だけ");
    }
}
