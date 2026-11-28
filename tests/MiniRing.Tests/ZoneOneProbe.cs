namespace MiniRing.Tests;

/// <summary>右ストレート 1 発の、打ち出しから当たるまでの目標・拳・肘・肩・頭（打つ側の体フレーム）。間合いは環境変数 ZRANGE（腕の倍、既定 1.15）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class ZoneOneProbe
{
    [TestMethod]
    public void One()
    {
        var style = MiniRing.Bots.DefenseDrill.Defender(MiniRing.Bots.BotCatalog.Champion.Defenses, defend: true, MiniRing.Bots.DefenseDrill.DefaultRange, true);
        var range = float.Parse(Environment.GetEnvironmentVariable("ZRANGE") ?? "1.15", System.Globalization.CultureInfo.InvariantCulture);
        var step = 0;
        var done = false;
        MiniRing.Bots.DefenseDrill.Punch("2", MiniRing.Bots.Defense.Slip, style, seed: 1, seconds: 3f, range: range, cue: 0.06714f, observe: (game, _) =>
        {
            step++;
            var c = game.Cpu;
            var p = game.Player;
            if (!done && c.GloveVelocity(Hand.Right).Length() > 2f)
            {
                Console.WriteLine($"Q|{step}|tgt {c.LastCommand.Right.TargetLocal}|wt {c.Frame.WorldToLocal(c.HandTargetWorld(Hand.Right))}|head {c.Frame.WorldToLocal(p.HeadPosition)}|fist {c.Frame.WorldToLocal(c.GloveCenter(Hand.Right))}|elbow {c.Frame.WorldToLocal(c.ElbowPosition(Hand.Right))}|sh {c.Frame.WorldToLocal(c.ShoulderPosition(Hand.Right))}|reach {c.ArmReach:0.000}");
            }

            foreach (var h in game.RecentHits)
            {
                if (!done && h.Attacker == c)
                {
                    done = true;
                    Console.WriteLine($"HIT|{step}|{h.Zone} {h.Speed:0.0} local {c.Frame.WorldToLocal(h.Point)}");
                }
            }
        });
    }
}
