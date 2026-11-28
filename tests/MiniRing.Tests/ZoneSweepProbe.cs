namespace MiniRing.Tests;

/// <summary>右ストレートの当たる所（あご・こめかみ）と一撃の意識を、間合いを変えて数える（体の版 108 の合わせ直し）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class ZoneSweepProbe
{
    [TestMethod]
    public void Sweep()
    {
        var style = MiniRing.Bots.DefenseDrill.Defender(MiniRing.Bots.BotCatalog.Champion.Defenses, defend: true, MiniRing.Bots.DefenseDrill.DefaultRange, true);
        var lines = new string[13];
        Parallel.For(0, lines.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            var range = 1.03f + (0.02f * i);
            var first = "none";
            MiniRing.Bots.DefenseDrill.Punch("2", MiniRing.Bots.Defense.Slip, style, seed: 1, seconds: 3f, range: range, cue: 0.06714f, observe: (game, _) =>
            {
                foreach (var h in game.RecentHits)
                {
                    if (first == "none" && h.Attacker == game.Cpu)
                    {
                        first = $"{h.Zone} {h.Speed:0.0} m/s {h.Energy:0} J cons {game.Player.Consciousness:0.00}";
                    }
                }
            });
            lines[i] = $"ZONE|{range:0.00}|{first}";
        });
        foreach (var l in lines)
        {
            Console.WriteLine(l);
        }
    }
}
