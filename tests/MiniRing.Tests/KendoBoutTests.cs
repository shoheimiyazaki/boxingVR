using MiniRing.Arena;
using MiniRing.Arena.Ranking;

namespace MiniRing.Tests;

/// <summary>剣道の試合を最後まで回す（ヘッドレス物理）: 一本で決まり、誰も壊れない（docs/KENDO.md）。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class KendoBoutTests
{
    /// <summary>
    /// 決まりどおりの本数で終わり、同じ種なら同じ試合で、腕が落ちない・死なない。最後の組は、竹刀が伸びた肘に 1 本当たって腕が落ち「続けられない」で
    /// 終わっていた試合（竹刀のしなりに溜まるエネルギーまで体を潰していた。2026-12-23）。
    /// </summary>
    [TestMethod]
    [DataRow("dongwook-park", "ryo-kurosawa", 647163738)]
    public void ABoutIsDecidedOnPointsAndNobodyIsMaimed(string redId, string blueId, int seed)
    {
        var org = Organizations.Get("vkf");
        var (red, blue, division) = OrgBouts.Enter(org, RankedPool.Find(redId)!, RankedPool.Find(blueId)!);
        var maimed = "";
        MiniRing.Audio.Broadcast? broadcast = null;
        var step = 0;
        var calls = 0;
        var struckInReset = 0;
        var resetting = false;
        TvScoutResult Fight() => TvScout.Run(RosterLeague.ContenderOf(red, blue.Id, null), RosterLeague.ContenderOf(blue, red.Id, null), red.Wear, blue.Wear, red.Weapon, blue.Weapon,
            3, [seed], 1f, 30, red, blue, referee: true, 16.78f, org.In(division), (_, game) => time =>
            {
                (broadcast ??= new MiniRing.Audio.Broadcast("赤", "青") { PointWords = org.Text.PointWords }).Observe(game, time, step++);
                calls = game.PointCalls.Count;
                struckInReset += resetting && game.InReset ? game.WeaponHits.Count : 0;
                resetting = game.InReset;
                if (maimed.Length == 0 && (game.RecentSevers.Count > 0 || game.BrokenBones.Count > 0 || game.Player.IsDead || game.Cpu.IsDead))
                {
                    maimed = $"{time:0.00} s: {game.Message}";
                }
            }).Single();

        var first = Fight();
        // 中継の記録に、審判の宣告が 1 つずつ載る（実況がこれを読む）。
        Assert.AreEqual(calls, broadcast!.Events.Count(e => e.Type is "point" or "foul"));
        Assert.AreEqual(0, struckInReset, "「やめ」の間の打撃は数えない");
        Assert.AreEqual("", maimed, "竹刀と防具の試合で骨・手足が壊れた");
        Assert.IsFalse(first.Ko, first.Finish);
        Assert.IsTrue(first.Winner == 0 || first.Calls.Count > 0, $"{first.Finish}: 勝ちには一本の宣告が要る");
        Assert.AreEqual(first.Checksum, Fight().Checksum, "同じ種なら同じ試合");
    }
}
