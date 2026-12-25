using System.Collections.Concurrent;
using MiniRing.Arena;
using MiniRing.Characters;

#pragma warning disable CA1861 // 調査用: 条件の並びをその場に書く

namespace MiniRing.Tests;

/// <summary>
/// 調査用（2026-12-25）: 全団体でゆっくりの再生（<see cref="MatchRules.RegrowthSpeed"/>）と休みの応急処置（<see cref="Fighter.FirstAid"/>）が、実際の試合の決着・両者ダウンの時間・
/// 出血・骨折にどう効くか。同じ組・同じ種で、再生の速さと応急処置の有無だけを変える。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class HealingPaceProbe
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    public void VfcBlades() => Compare("vfc", ["jin:konrad", "sean:edgar", "konrad:edgar", "jin:sean"], [("fast, no aid", 0.001259f, false), ("slow, no aid", 0.0001f, false), ("slow, aid", 0.0001f, true)]);

    [TestMethod]
    public void IvfFists() => Compare("ivf", ["marcus:ramon", "yoandry:dmitri", "joao:albert", "vikram:gaston"], [("no healing, no aid", 0f, false), ("slow, no aid", 0.0001f, false), ("slow, aid", 0.0001f, true)]);

    private static void Compare(string org, string[] pairs, (string Label, float Speed, bool Aid)[] cases)
    {
        var organization = Organizations.Get(org);
        var rows = new ConcurrentBag<(int Case, float End, bool Over, float BothDown, float LongestDown, int Bandages, int Splints, int Snapped, float Blood, string Finish)>();
        var jobs = from c in Enumerable.Range(0, cases.Length) from p in pairs from seed in new[] { 1, 2, 3, 4 } select (c, p, seed);
        Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = 14 }, job =>
        {
            var (label, speed, aid) = cases[job.c];
            var names = job.p.Split(':');
            var corners = TvShowRules.Stage(CharacterBout.For(CharacterRoster.Get(names[0]), CharacterRoster.Get(names[1]), job.seed), organization);
            var rules = TvShowRules.Rules(3, org == "vfc" ? MatchRules.Vfc.BreakSeconds : MatchRules.Tv.BreakSeconds, organization) with { RegrowthSpeed = speed, IntroSeconds = 0f, RoundSeconds = MatchRules.Tv.RoundSeconds };
            rules = aid ? rules : rules with { BandageSeconds = 0f, SplintSeconds = 0f };
            using var game = new BoxingGame(seed: job.seed, corners: corners, rules: rules);
            float time = 0f, both = 0f, run = 0f, longest = 0f;
            int bandages = 0, splints = 0, snapped = 0, held = 0;
            while (!game.MatchOver && time < 320f)
            {
                game.Step(default, Dt);
                time += Dt;
                foreach (var e in game.RecentFirstAid)
                {
                    (bandages, splints) = (bandages + (e.Splinted ? 0 : 1), splints + (e.Splinted ? 1 : 0));
                    held += e.Splinted ? 1 : 0;
                }

                var now = game.Player.Splints + game.Cpu.Splints;
                snapped += Math.Max(0, held - now);
                held = now;
                var down = !game.InBreak && game.Player.State != FighterState.Standing && game.Cpu.State != FighterState.Standing;
                run = down ? run + Dt : 0f;
                both += down ? Dt : 0f;
                longest = MathF.Max(longest, run);
            }

            rows.Add((job.c, time, game.MatchOver, both, longest, bandages, splints, snapped, 0.5f * (game.Player.BloodLoss + game.Cpu.BloodLoss),
                game.Player.IsDead || game.Cpu.IsDead ? "death" : game.MatchRound >= 3 && time > 190f ? "distance" : "ko"));
        });
        Console.WriteLine($"{org}: {pairs.Length} pairs x 4 seeds, 3 rounds");
        Console.WriteLine("| case | n | ends mean s | death/ko/distance | both down mean s | longest both down s | bandages | splints | snapped | blood lost |");
        Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|");
        foreach (var g in rows.GroupBy(r => r.Case).OrderBy(g => g.Key))
        {
            int N(string f) => g.Count(r => r.Finish == f);
            Console.WriteLine($"| {cases[g.Key].Label} | {g.Count()} | {g.Average(r => r.End):0} | {N("death")}/{N("ko")}/{N("distance")} | {g.Average(r => r.BothDown):0.0} | {g.Max(r => r.LongestDown):0.0} | {g.Sum(r => r.Bandages)} | {g.Sum(r => r.Splints)} | {g.Sum(r => r.Snapped)} | {g.Average(r => r.Blood):P1} |");
        }
    }
}
