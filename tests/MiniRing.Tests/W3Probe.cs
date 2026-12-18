using MiniRing.Arena;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>調査用（2026-12-13）: 受けの後の返しの 3 つの連続量が試合の中で何回効くか（W3）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class W3Probe
{
    public TestContext TestContext { get; set; } = null!;

    private static string Overlay(string name)
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "docs", "arena", "overlays", name + ".json")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return Path.Combine(dir ?? throw new FileNotFoundException(name), "docs", "arena", "overlays", name + ".json");
    }

    [TestMethod]
    public void CountOverlaps()
    {
        foreach (var overlay in new[] { "w3_p0", "w3_p2" })
        {
            var path = Overlay(overlay);
            var red = WeaponExcitementLab.WithOverlay(CharacterRoster.Get("jin"), path);
            var blue = WeaponExcitementLab.WithOverlay(CharacterRoster.Get("konrad"), path);
            using var game = new BoxingGame(seed: 901, corners: CharacterBout.For(red, blue, 901));
            int blocks = 0, counters = 0, overlaps = 0, contacts = 0;
            var maxSlide = 0f;
            for (var t = 0; t < 40 * 60 && !game.Player.IsDead && !game.Cpu.IsDead; t++)
            {
                game.Step(default, 1f / 60f);
            }

            foreach (var control in new[] { game.PlayerControl, game.CpuControl })
            {
                var c = control;
                while (c is GroundStriker g)
                {
                    c = g.Inner;
                }

                if (c is DisarmedFallback d)
                {
                    c = d.Armed;
                }

                if (c is SwordsmanBot bot)
                {
                    blocks += bot.Blocks;
                    counters += bot.Counters;
                    overlaps += bot.Overlaps;
                    maxSlide = MathF.Max(maxSlide, bot.MaxSlide);
                    contacts++;
                }
            }

            TestContext.WriteLine($"{overlay}: 剣士 {contacts} 人、受け {blocks}、返し {counters}、受けを解く前の返し {overlaps}、滑りの割合の最大 {maxSlide:0.000}");
        }
    }
}
