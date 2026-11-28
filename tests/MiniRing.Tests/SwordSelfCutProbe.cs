using System.Numerics;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>遠い間合いの袈裟の斬り抜きで、自分の体のどの部位が何セル減るか（SwordTests.AHeldSword の自傷の内訳）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class SwordSelfCutProbe
{
    [TestMethod]
    public void FarSwing()
    {
        var basic = SwordTechnique.Basics.First(t => t.Name == "kesa");
        var through = basic with { Swing = basic.Swing with { StrikeFist = basic.Swing.StrikeFist + new Vector3(0.1f, -0.2f, 0.35f), StrikeTime = 0.168f } };
        Dictionary<string, int>? start = null;
        Dictionary<string, int> last = [];
        SwordDrill.Run(through with { Range = basic.Range + 0.1127f }, (game, t, _) =>
        {
            game.Player.Stamina = 1f;
            game.Cpu.Stamina = 1f;
            last = game.Player.Voxels!.Parts.GroupBy(p => p.Kind.ToString()).ToDictionary(g => g.Key, g => g.Sum(p => p.Body.Grid.FilledCount));
            start ??= last;
            foreach (var c in game.RecentCuts)
            {
                if (game.Player.Voxels!.Parts.Any(p => p.Body == c.B) && c.RemovedB.Count > 0)
                {
                    Console.WriteLine($"SELFCUT|t {t:0.000}|removed {c.RemovedB.Count}|part {game.Player.Voxels!.Parts.First(p => p.Body == c.B).Kind}");
                }
            }
        });
        foreach (var (k, v) in start!)
        {
            if (last.GetValueOrDefault(k) != v)
            {
                Console.WriteLine($"LOST|{k}|{v - last.GetValueOrDefault(k)}");
            }
        }
    }
}
