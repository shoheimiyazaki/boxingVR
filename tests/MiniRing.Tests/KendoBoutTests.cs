using System.Text.Json.Nodes;
using MiniRing.Arena;
using MiniRing.Arena.Ranking;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>剣道の試合を最後まで回す（ヘッドレス物理）: 決着と審判の宣告が合い、同じ種なら同じ試合（docs/KENDO.md）。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class KendoBoutTests
{
    /// <summary>今の決まり（防具なし・木刀）: 一本でも K.O. でも、決着には宣告か K.O. があり、同じ種なら同じ試合。木刀は骨を折りうるので、けがの有無は問わない。</summary>
    [TestMethod]
    [DataRow("dongwook-park", "ryo-kurosawa", 647163738)]
    public void ABoutWithWoodenSwordsEndsByTheCallsOrByAKnockout(string redId, string blueId, int seed) =>
        Fight(Organizations.Get("vkf"), RankedPool.Find(redId)!, RankedPool.Find(blueId)!, seed);

    /// <summary>
    /// 竹刀と防具なら、腕が落ちない・死なない（2026-12-25 までの VKF の装備。今は使う団体が無いが、しなり（<see cref="MiniRing.Weapons.WeaponDesign"/>）と防具の材質は残っている）。
    /// この組は、竹刀が伸びた肘に 1 本当たって腕が落ち「続けられない」で終わっていた試合（竹刀のしなりに溜まるエネルギーまで体を潰していた。2026-12-23）。
    /// 選手の武器の教育は、そのときの物をここに持つ（ランキングの選手のファイルは、型の重みを取り直すと変わる）。
    /// </summary>
    [TestMethod]
    public void WithBambooSwordsAndArmorNobodyIsMaimed()
    {
        static FighterCharacter Then(string id, string weaponBot)
        {
            var fighter = RankedPool.Find(id)!;
            return fighter with { Education = fighter.Education with { WeaponBot = JsonNode.Parse(weaponBot)!.AsObject() } };
        }

        var vkf = Organizations.Get("vkf");
        var padded = vkf with
        {
            Match = vkf.Match with { Armor = MiniRing.Voxels.ArmorKind.Kendo },
            Entry = vkf.Entry with { Issue = MiniRing.Weapons.WeaponLibrary.Get("shinai").Kind, WeaponBot = null },
        };
        var (result, maimed) = Fight(padded,
            Then("dongwook-park", """{ "Rest": 0.945, "Defense": { "Counter": false, "BlockShare": 0.9 }, "TechniqueWeights": { "flow-kesa": 4 } }"""),
            Then("ryo-kurosawa", """{ "Rest": 0.831, "HitAndAway": { "Circle": 1 }, "TechniqueWeights": { "flow-kirikaeshi": 4 } }"""), 647163738);
        Assert.AreEqual("", maimed, "竹刀と防具の試合で骨・手足が壊れた");
        Assert.IsFalse(result.Ko, result.Finish);
    }

    private static (TvScoutResult Result, string Maimed) Fight(Organization org, FighterCharacter redEntrant, FighterCharacter blueEntrant, int seed)
    {
        var (red, blue, division) = OrgBouts.Enter(org, redEntrant, blueEntrant);
        var over = false;
        var maimed = "";
        MiniRing.Audio.Broadcast? broadcast = null;
        var step = 0;
        var calls = 0;
        var struckInReset = 0;
        var resetting = false;
        TvScoutResult Bout() => TvScout.Run(RosterLeague.ContenderOf(red, blue.Id, null), RosterLeague.ContenderOf(blue, red.Id, null), red.Wear, blue.Wear, red.Weapon, blue.Weapon,
            3, [seed], 1f, 30, red, blue, referee: true, 16.78f, org.In(division), (_, game) => time =>
            {
                (broadcast ??= new MiniRing.Audio.Broadcast("赤", "青") { PointWords = org.Text.PointWords }).Observe(game, time, step++);
                over = game.MatchOver;
                calls = game.PointCalls.Count;
                struckInReset += resetting && game.InReset ? game.WeaponHits.Count : 0;
                resetting = game.InReset;
                if (maimed.Length == 0 && (game.RecentSevers.Count > 0 || game.BrokenBones.Count > 0 || game.Player.IsDead || game.Cpu.IsDead))
                {
                    maimed = $"{time:0.00} s: {game.Message}";
                }
            }).Single();

        var first = Bout();
        // 中継の記録に、審判の宣告が 1 つずつ載る（実況がこれを読む）。
        Assert.AreEqual(calls, broadcast!.Events.Count(e => e.Type is "point" or "foul"));
        Assert.AreEqual(0, struckInReset, "「やめ」の間の打撃は数えない");
        Assert.IsTrue(over, $"{first.Finish}: 決着しないまま打ち切られた");
        if (first is { Ko: false, Winner: not 0 })
        {
            var side = first.Winner > 0 ? " 赤 " : " 青 ";
            Assert.IsTrue(first.Calls.Any(c => c.Contains(side, StringComparison.Ordinal) && !c.EndsWith("（一本でない）", StringComparison.Ordinal)), $"{first.Finish}: 本数の勝ちには、勝者の一本の宣告が要る");
        }
        Assert.AreEqual(first.Checksum, Bout().Checksum, "同じ種なら同じ試合");
        return (first, maimed);
    }
}
