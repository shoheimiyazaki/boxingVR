#pragma warning disable IDE0011, CA1305, IDE0005, IDE0058, CA1852, IDE0007, CA1859
using MiniRing;
using MiniRing.Bots;
namespace MiniRing.Tests;
[TestClass]
public class TmpRegenIdentity
{
    [TestMethod]
    public void Dump()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var rulesName in new[] { "tv", "vfc" })
        {
            var rules = (rulesName == "tv" ? MatchRules.Tv : MatchRules.Vfc) with { Rounds = 3, RoundSeconds = 12f, BreakSeconds = 6f };
            var corners = new BoxingCorners("cpu", s => BotCatalog.Create("champion", s), s => BotCatalog.Create("swarmer", s));
            using var game = new BoxingGame(seed: 5, corners: corners, rules: rules);
            var breaks = 0; var was = false;
            for (var i = 0; i < 60 * 45; i++)
            {
                game.Step(default, 1f / 60f);
                if (game.InBreak && !was) breaks++;
                was = game.InBreak;
                if (i % 60 == 0) sb.AppendLine($"{rulesName} {i} {game.StateChecksum():x16} {game.InBreak}");
            }
            sb.AppendLine($"{rulesName} breaks={breaks}");
        }
        File.WriteAllText(Environment.GetEnvironmentVariable("REGEN_OUT") ?? "regen_out.txt", sb.ToString());
    }
}
