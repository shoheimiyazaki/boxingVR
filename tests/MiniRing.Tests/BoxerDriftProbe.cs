using System.Globalization;
using MiniRing.Bots;
using MiniRing.Training;

namespace MiniRing.Tests;

/// <summary>調べ物（体の版 130 の前後でボクサーの 4 つのテストの値がどれだけ動いたか）。種を増やして並べる。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class BoxerDriftProbe
{
    [TestMethod]
    [DataRow("mitt")]
    [DataRow("rush")]
    [DataRow("crouch")]
    [DataRow("train")]
    public void Measure(string what)
    {
        var inv = CultureInfo.InvariantCulture;
        switch (what)
        {
            case "mitt":
            {
                var champion = BotCatalog.Style("champion") with { LungeRange = 0f, LungeCounter = 0f, LungeExit = 0f, PunchDrive = 0f };
                IReadOnlyList<BagRound> plan = [new("1-2", 20f)];
                double g = 0, o = 0; var n = 0;
                for (var s = 31; s <= 42; s++)
                {
                    var gr = MittSession.Run(champion with { DefenseRate = 1f }, null, plan, s).EvadeRate;
                    var op = MittSession.Run(champion with { DefenseRate = 0f }, null, plan, s).EvadeRate;
                    g += gr; o += op; n++;
                    Console.WriteLine(string.Create(inv, $"PROBE mitt seed {s} guarded {gr:F3} open {op:F3}"));
                }
                Console.WriteLine(string.Create(inv, $"PROBE mitt mean guarded {g / n:F3} open {o / n:F3}"));
                break;
            }
            case "rush":
            {
                var all = new List<double[]>();
                for (var s = 3; s <= 10; s++)
                {
                    var w = StaminaRushTests.RushWindows(20f, seed: s);
                    all.Add(w);
                    Console.WriteLine(string.Create(inv, $"PROBE rush seed {s} {string.Join(" ", w.Select(x => x.ToString("F2", inv)))}"));
                }
                Console.WriteLine(string.Create(inv, $"PROBE rush mean {string.Join(" ", Enumerable.Range(0, all[0].Length).Select(i => all.Average(r => r[i]).ToString("F2", inv)))}"));
                break;
            }
            case "train":
            {
                var roots = new List<string>();
                foreach (var book in new[] { "jabber", "swarmer", "champion" })
                {
                    for (var seed = 1; seed <= 6; seed++)
                    {
                        var r = FighterKitTrainTests.NewRoot(roots);
                        FighterKitTests.Kit(r, "new", "kit-run", "--from", "akira", "--textbook", book);
                        var (code, json) = FighterKitTests.Kit(r, "train", "kit-run", "--drill", "bag", "--steps", "6", "--evals", "4", "--heldout", "8", "--seconds", "6", "--seed", seed.ToString(inv));
                        var changes = code == 0 ? json["result"]!["record"]!["changes"]!.AsArray().Count : -1;
                        Console.WriteLine(string.Create(inv, $"PROBE train {book} seed {seed} code {code} changes {changes}"));
                    }
                }

                break;
            }
            default:
            {
                var stats = new BotStats();
                for (var s = 1; s <= 32; s++)
                {
                    var r = BotArena.Run(new BoutSpec(Contender.Named("swarmer"), Contender.Named("slugger"), Seed: s, Seconds: 50.35f)).Red.Stats;
                    stats.Merge(r);
                    Console.WriteLine(string.Create(inv, $"PROBE crouch seed {s} {r.CrouchShare:F3} longest {r.LongestCrouch:F2}"));
                    if (s == 16)
                    {
                        Console.WriteLine(string.Create(inv, $"PROBE crouch 16 seeds {stats.CrouchShare:F3}"));
                    }
                }
                Console.WriteLine(string.Create(inv, $"PROBE crouch 32 seeds {stats.CrouchShare:F3} longest {stats.LongestCrouch:F2}"));
                break;
            }
        }
    }
}
