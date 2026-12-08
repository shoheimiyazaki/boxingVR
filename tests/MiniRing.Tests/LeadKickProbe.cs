using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// 調査用（2026-12-08、ラボの見本の前の足の蹴り）: 前の足の蹴りだけを選ぶスタイル（<see cref="BotStyle.LeadKickWeights"/>）と、後ろの足だけのスタイルを、
/// 同じ相手・同じ種で戦わせ、当たった蹴りを脚（前・後ろ）と当たった部位で数える。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class LeadKickProbe
{
    [TestMethod]
    public void CountKicksByLeg()
    {
        var muay = BotCatalog.Style("muaythai");
        var rearOnly = muay with { Name = "rear", KickRate = 0.9f };
        var leadOnly = muay with { Name = "lead", KickRate = 0.9f, KickWeights = new Dictionary<KickTechnique, float>(), LeadKickWeights = muay.KickWeights };
        foreach (var style in new[] { rearOnly, leadOnly })
        {
            int lead = 0, rear = 0;
            float energy = 0f;
            var zones = new Dictionary<HitZone, int>();
            foreach (var seed in new[] { 1, 2, 3 })
            {
                var v = style.Validated();
                var opponent = BotCatalog.Style("boxer").Validated();
                var corners = new BoxingCorners(opponent.Name, s => BotCatalog.Bot(opponent, s), s => BotCatalog.Bot(v, s), PlayerName: v.Name, CpuStyleJson: opponent.ToJson()).StartingAtCorners(); // 動画と同じ始め方
                using var game = new BoxingGame(null, seed, corners);
                for (var i = 0; i < 60 * 40; i++)
                {
                    game.Step(default, 1f / 60f);
                    foreach (var hit in game.RecentHits.Where(h => h.Kick && h.Attacker == game.Player))
                    {
                        if (hit.Hand == v.Lead)
                        {
                            lead++;
                        }
                        else
                        {
                            rear++;
                        }

                        energy += hit.Energy;
                        if (seed == 1 && style.Name == "lead") { Console.WriteLine($"  t {i / 60f:0.00} {hit.Zone} {hit.Energy:0} J"); }
                        zones[hit.Zone] = zones.GetValueOrDefault(hit.Zone) + 1;
                    }
                }
            }

            Console.WriteLine($"{style.Name}: 前の足の当たり {lead}・後ろの足の当たり {rear}・エネルギー {energy:0} J・部位 {string.Join(" ", zones.OrderByDescending(p => p.Value).Select(p => $"{p.Key}:{p.Value}"))}");
        }
    }
}
