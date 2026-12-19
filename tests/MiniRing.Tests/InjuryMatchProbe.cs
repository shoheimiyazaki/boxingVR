using MiniRing.Audio;

namespace MiniRing.Tests;

/// <summary>調べもの: 実際の試合で、打撃の主音に乗る傷（意識・骨・臓器）の量の分布。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class InjuryMatchProbe
{
    [TestMethod]
    [DataRow(613, 90)]
    [DataRow(7, 90)]
    public void PrintInjuriesOfAMatch(int seed, int seconds)
    {
        using var game = new BoxingGame(seed: seed);
        int hits = 0, withInjury = 0;
        for (var step = 0; step < seconds * 240; step++)
        {
            game.Step(default, 1f / 240f);
            foreach (var cue in ImpactAudio.Gather(game.RecentHits, game.RecentContacts, game.RecentShatters).Where(c => c.Hit is not null))
            {
                hits++;
                var tone = cue.Hit!.Value;
                if (!tone.Injury.IsNone)
                {
                    withInjury++;
                    Console.WriteLine($"t={step / 240f:F2} I={tone.Intensity:F2} {tone.Target} concussion={tone.Injury.Concussion:F3} bone={tone.Injury.BoneCells} organ={tone.Injury.OrganCells} severity={InjurySound.Severity(tone.Injury):F2}");
                }
            }
        }

        Console.WriteLine($"seed {seed}: hits {hits}, with injury {withInjury}, red consciousness {game.Player.Consciousness:F2}, blue {game.Cpu.Consciousness:F2}");
    }
}
