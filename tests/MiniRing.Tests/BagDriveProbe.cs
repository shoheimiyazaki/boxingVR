using System.Globalization;
using MiniRing.Bots;
using MiniRing.Training;

namespace MiniRing.Tests;

/// <summary>調べもの: 体の使い方（溜め・後ろ足の蹴り・引き手・体を先に）ごとに、袋に入ったストレートの力積・エネルギー・拳の速さ・本数。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class BagDriveProbe
{
    [TestMethod]
    public void DriveVariants()
    {
        var champion = BotCatalog.Style("champion");
        (string Name, BotStyle Style)[] variants =
        [
            ("textbook", champion),
            ("arm-only", champion with { Telegraph = 0f, PunchDrive = 0f, Hikite = 0f, BodyLead = 0f }),
            ("telegraph-max", champion with { Telegraph = BotStyle.MaxTelegraph }),
            ("drive-1", champion with { PunchDrive = 1f }),
            ("hikite-1", champion with { Hikite = 1f }),
            ("bodylead-max", champion with { BodyLead = BotStyle.MaxBodyLead }),
            ("all", champion with { Telegraph = BotStyle.MaxTelegraph, PunchDrive = 1f, Hikite = 1f, BodyLead = BotStyle.MaxBodyLead }),
        ];
        int[] seeds = [21, 22, 23, 24];
        foreach (var (window, technique) in new[] { (0.03f, Technique.Cross), (0.1f, Technique.Cross) })
        {
            foreach (var (name, style) in variants)
            {
                var sets = seeds.Select(s => BagSession.Run(style, null, [new BagRound(BagRound.ComboOf(technique), 10f)], s, impactWindow: window)).ToList();
                var punches = sets.SelectMany(r => r.Of(technique)).ToList();
                var thrown = sets.Sum(r => r.Thrown.GetValueOrDefault(technique));
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"w{window} {technique} {name}: thrown {thrown} hit {punches.Count} impulse {punches.Select(p => p.Impulse).DefaultIfEmpty().Average():0.0} N·s energy {punches.Select(p => p.Energy).DefaultIfEmpty().Average():0.00} J speed {punches.Select(p => p.Speed).DefaultIfEmpty().Average():0.00} m/s  per-throw {sets.Average(r => r.EnergyPerThrow(technique)):0.00} J"));
            }
        }
    }
}
