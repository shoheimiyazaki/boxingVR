using System.Globalization;

namespace MiniRing.Tests;

/// <summary>調べ物: CPU の振りの音の数（VoxelDamageTests.TheCpusPunches_AreHeardAsSwings_OncePerPunch と同じ場面）を、相手が立っていた時間・最速の振りの間隔と並べる。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class SwingCountProbe
{
    [TestMethod]
    public void Measure()
    {
        for (var seed = 1; seed <= 6; seed++)
        {
            using var game = new BoxingGame(FighterTuning.Default with { OxygenStorePerKg = 304_225f }, seed: seed);
            var count = 0;
            var standing = 0f;
            var minGap = float.MaxValue;
            var last = -1f;
            for (var i = 0; i < 2014; i++)
            {
                game.Step(default, 1f / 60f);
                standing += game.Player.State == FighterState.Standing ? 1f / 60f : 0f;
                foreach (var _ in game.RecentSwings)
                {
                    var t = i / 60f;
                    minGap = last >= 0f ? MathF.Min(minGap, t - last) : minGap;
                    last = t;
                    count++;
                }
            }

            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"PROBE seed {seed} swings {count} standing {standing:F1} s per-second {count / 33.57f:F2} min-gap {minGap:F3} s"));
        }
    }
}
