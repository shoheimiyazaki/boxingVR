using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>
/// 拳を握ってはめる物（グローブ・カタール…）の手首（体の版 179）: 刀の柄を握る手と同じに握り込んで固まり、人の可動域で止まる。
/// 178 までは、カタールの重さに手首の筋が負けて、刃が折れ曲がったまま相手へ届いていた（<see cref="WornWristProbe"/>）。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class WornWristTests
{
    [TestMethod]
    [DataRow("vikram", "marcus")] // カタール 対 グローブ
    [DataRow("dmitri", "yoandry")] // グローブどうし
    public void TheWristStaysNearlyStraightUntilThePunchLands(string red, string blue)
    {
        using var game = new BoxingGame(FighterTuning.Default, 1, CharacterBout.For(CharacterRoster.Get(red), CharacterRoster.Get(blue), 1));
        Fighter[] fighters = [game.Player, game.Cpu];
        Assert.IsTrue(fighters.All(f => f.HasWristStops(Hand.Left) && f.HasWristStops(Hand.Right)), "拳を握った手首に可動域の止めが付く");
        var last = new float[2, 2];
        var bends = new List<float>();
        int steps = 0, folded = 0;
        for (var i = 0; i < 240 * 40; i++)
        {
            game.Step(default, 1f / 240f);
            if (fighters[0] != game.Player || fighters[1] != game.Cpu)
            {
                // 次のラウンドは体ごと作り直される: 前の体の角を新しい体の打ちに使わない。
                fighters = [game.Player, game.Cpu];
                last = new float[2, 2] { { float.NaN, float.NaN }, { float.NaN, float.NaN } };
            }

            foreach (var hit in game.RecentHits.Where(h => !h.Kick && !h.Elbow && h.Speed > 3f && fighters.Contains(h.Attacker)))
            {
                var bend = last[Array.IndexOf(fighters, hit.Attacker), (int)hit.Hand]; // 当たる直前の歩の角
                if (float.IsFinite(bend))
                {
                    bends.Add(bend);
                }
            }

            for (var side = 0; side < 2; side++)
            {
                last[side, 0] = WornWristProbe.Bend(game, fighters[side], (Hand)0);
                last[side, 1] = WornWristProbe.Bend(game, fighters[side], (Hand)1);
                steps += 2;
                folded += (last[side, 0] > 90f ? 1 : 0) + (last[side, 1] > 90f ? 1 : 0); // 人の手首の可動域（掌屈 80°・背屈 70° ほど）の外
            }
        }

        Assert.IsLessThan(0.01f * steps, (float)folded, "手首が 90° より折れている時間はほとんど無い（当たりで一瞬弾かれるだけ）");
        Assert.IsGreaterThan(10, bends.Count, "比べられるだけの拳が当たる");
        bends.Sort();
        var typical = bends[bends.Count / 2];
        var bad = bends[(int)(0.9f * (bends.Count - 1))];
        // 前腕から 20° 以上曲がった拳は、当たる力が手首をさらに折る向きに回る。178 では中央値 13〜29°・1 割は 33〜92° 以上。
        Assert.IsTrue(typical < 10f && bad < 20f, $"当たる直前の手首の曲がり: 中央値 {typical:0}°・9 割目 {bad:0}°（{bends.Count} 本）");
    }

    /// <summary>手首の筋がほとんど無くても、靭帯と骨の止めだけで人の可動域の近くに留まる（90° を越えて折れたまま引っかからない）。</summary>
    [TestMethod]
    public void AWeakWristStillStopsAtTheHumanRange()
    {
        using var game = new BoxingGame(FighterTuning.Default with { GripWristMaxTorque = 0.5f }, 1, CharacterBout.For(CharacterRoster.Get("vikram"), CharacterRoster.Get("marcus"), 1));
        var bends = new List<float>();
        for (var i = 0; i < 240 * 20; i++)
        {
            game.Step(default, 1f / 240f);
            foreach (var fighter in new[] { game.Player, game.Cpu })
            {
                bends.AddRange(new[] { WornWristProbe.Bend(game, fighter, Hand.Left), WornWristProbe.Bend(game, fighter, Hand.Right) }.Where(float.IsFinite));
            }
        }

        bends.Sort();
        var high = bends[(int)(0.95f * (bends.Count - 1))];
        Console.WriteLine($"median {bends[bends.Count / 2]:0} p95 {high:0} max {bends[^1]:0}");
        Assert.IsLessThan(100f, high, "掌屈の可動域 80° の近くで止まる");
    }
}
