using MiniRing.Arena;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>一本勝負（剣の練習用の決まり）: 先に有効打を取って相打ちの間を守れば一本、返されたら相打ち。</summary>
[TestClass]
public sealed class IpponRuleTests
{
    private const float Dt = 1f / 60f;

    [TestMethod]
    public void FirstValidStrike_WinsAfterTheAiuchiWindow()
    {
        var judge = new IpponJudge(0.2f);
        Assert.AreEqual(IpponCall.None, judge.Step(red: true, blue: false, Dt), "取ってすぐには決めない（返しを待つ）");
        for (var t = Dt; t < 0.2f - (Dt * 0.5f); t += Dt)
        {
            Assert.AreEqual(IpponCall.None, judge.Step(false, false, Dt));
        }

        Assert.AreEqual(IpponCall.RedIppon, judge.Step(false, false, Dt));
        Assert.AreEqual(IpponCall.RedIppon, judge.Step(false, true, Dt), "決まった後の当たりは変えない");
    }

    [TestMethod]
    public void ReturnStrikeInsideTheWindow_IsAiuchi()
    {
        var judge = new IpponJudge(0.2f);
        judge.Step(red: false, blue: true, Dt);
        judge.Step(false, false, Dt);
        Assert.AreEqual(IpponCall.Aiuchi, judge.Step(red: true, blue: false, Dt));
    }

    [TestMethod]
    public void ReturnStrikeAfterTheWindow_DoesNotUndoTheIppon()
    {
        var judge = new IpponJudge(0.1f);
        judge.Step(red: false, blue: true, Dt);
        for (var i = 0; i < 10; i++)
        {
            judge.Step(false, false, Dt);
        }

        Assert.AreEqual(IpponCall.BlueIppon, judge.Step(red: true, blue: false, Dt));
    }

    [TestMethod]
    public void BothInTheSameStep_IsAiuchi()
    {
        Assert.AreEqual(IpponCall.Aiuchi, new IpponJudge(0.2f).Step(true, true, Dt));
    }

    /// <summary>
    /// 刀どうしの試合を一本勝負で回すと、試合は決着で止まり、勝ちの向き（+1 赤・−1 青・0 引き分け）が一本・相打ち・一本なしと一致する。
    /// 有効打の線を上げるほど一本は遅く（同じ試合で、低い線の最初の有効打より前には決まらない）。
    /// </summary>
    [TestMethod]
    [TestCategory("slow")]
    public void KatanaBout_EndsAtTheCallAndAgreesWithTheWinner()
    {
        var jin = CharacterRoster.Get("jin");
        var low = RosterLeague.RunBout(jin, jin, 3, 20f, referee: true, firstBlow: new RosterLeague.FirstBlow(0f, 0f, Ippon: 1f), stopAtFirstBlow: true);
        var high = RosterLeague.RunBout(jin, jin, 3, 20f, referee: true, firstBlow: new RosterLeague.FirstBlow(0f, 0f, Ippon: 6f), stopAtFirstBlow: true);
        foreach (var outcome in new[] { low, high })
        {
            Assert.IsNotNull(outcome.IpponResult);
            Assert.IsNotNull(outcome.Early);
            var sign = Math.Sign(outcome.Early.Value.Diff);
            Assert.AreEqual(outcome.IpponResult == "IPPON", sign != 0, $"{outcome.IpponResult} と勝ちの向き {sign}");
        }

        Assert.AreNotEqual("NO IPPON", low.IpponResult, "線 1 なら 20 秒のうちに当たる");
        Assert.IsTrue(high.Early!.Value.Time >= low.Early!.Value.Time, $"線 6 の決着 {high.Early.Value.Time:0.00} s は線 1 の {low.Early.Value.Time:0.00} s より前にならない");
    }
}
