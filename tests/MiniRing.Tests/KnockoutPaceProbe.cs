using System.Collections.Concurrent;
using System.Globalization;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// 試合の決着の速さ（2026-11-28、意識の見直し・体の版 109）: ボットどうしの試合（標準の決まり: 5 ラウンド × 50.35 秒、コーナーから）を
/// 意識を全部飛ばす頭の回りの速さ <see cref="FighterTuning.ConcussionSpin"/> を変えて回し、K.O. までの時間・ダウンの数・判定の割合・
/// 頭への 1 発の回りの速さの分布・1 発で意識を落とした（脳しんとうが 1 歩で 0.7 以上増えた）回数を出す。
/// 値は環境変数 KO_SPINS（例 "23.83,40,58"）・KO_SEEDS（例 "1-3"）で変える。試合は並列に回す（各試合は独立で決定的）。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class KnockoutPaceProbe
{
    private const float Dt = 1f / 60f;

    private static readonly (string Red, string Blue)[] Pairs =
        [("champion", "swarmer"), ("counter", "slugger"), ("champion", "counter"), ("swarmer", "slugger")];

    [TestMethod]
    public void Pace()
    {
        // 組: 意識を全部飛ばす回りの速さ [rad/s] / 脳しんとうが抜ける速さ [/s]（例 "58/0.0125,40/0.0834"）。
        var spins = (Environment.GetEnvironmentVariable("KO_SPINS") ?? "58/0.0834,58/0.0417,58/0.0208,58/0.0125,45/0.0417,45/0.0208")
            .Split(',').Select(v => v.Split('/')).Select(v => (Spin: float.Parse(v[0], CultureInfo.InvariantCulture),
                Recovery: v.Length > 1 ? float.Parse(v[1], CultureInfo.InvariantCulture) : FighterTuning.Default.ConcussionRecoveryRate)).ToArray();
        var seedText = Environment.GetEnvironmentVariable("KO_SEEDS") ?? "1-3";
        var range = seedText.Split('-').Select(v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray();
        var seeds = Enumerable.Range(range[0], range[^1] - range[0] + 1).ToArray();
        var jobs = (from spin in spins from pair in Pairs from seed in seeds select (spin, pair, seed)).ToList();
        var results = new ConcurrentBag<Result>();
        Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) },
            job => results.Add(Run(job.spin.Spin, job.spin.Recovery, job.pair.Red, job.pair.Blue, job.seed)));
        foreach (var r in results.OrderBy(r => r.Spin).ThenBy(r => r.Recovery).ThenBy(r => r.Pair).ThenBy(r => r.Seed))
        {
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"BOUT|{r.Spin}/{r.Recovery}|{r.Pair}|{r.Seed}|{r.End}|{r.Seconds:0.0}|R{r.Round}|downs {r.Downs}|head hits {r.Spins.Count}|one-punch {r.OnePunch}"));
        }

        foreach (var group in results.GroupBy(r => (r.Spin, r.Recovery)).OrderBy(g => g.Key.Spin).ThenBy(g => g.Key.Recovery))
        {
            var all = group.ToList();
            var kos = all.Where(r => r.End == "KO").ToList();
            var head = all.SelectMany(r => r.Spins).Order().ToList();
            float P(float p) => head.Count == 0 ? 0f : head[Math.Clamp((int)MathF.Round(p * (head.Count - 1)), 0, head.Count - 1)];
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"SUMMARY|spin {group.Key.Spin} recovery {group.Key.Recovery}|bouts {all.Count}|KO {kos.Count} ({(float)kos.Count / all.Count:P0})|decision {all.Count(r => r.End == "decision")}|rounds mean {all.Average(r => r.Round):0.0}|draw {all.Count(r => r.End == "draw")}|KO time median {(kos.Count == 0 ? float.NaN : kos.Select(r => r.Seconds).Order().ElementAt(kos.Count / 2)):0}s|downs/bout {all.Average(r => r.Downs):0.00}|head hits {head.Count}|spin p50 {P(0.5f):0.0} p90 {P(0.9f):0.0} max {P(1f):0.0}|one-punch {all.Sum(r => r.OnePunch)} of {head.Count}"));
        }
    }

    private sealed record Result(float Spin, float Recovery, string Pair, int Seed, string End, float Seconds, int Round, int Downs, List<float> Spins, int OnePunch);

    private static Result Run(float spin, float recovery, string red, string blue, int seed)
    {
        var redStyle = BotCatalog.Style(red);
        var blueStyle = BotCatalog.Style(blue);
        var corners = new BoxingCorners(blue, s => new BoxerBot(blueStyle, s), s => new BoxerBot(redStyle, s), PlayerName: red);
        var rules = new MatchRules();
        using var game = new BoxingGame(FighterTuning.Default with { ConcussionSpin = spin, ConcussionRecoveryRate = recovery }, seed, corners.StartingAtCorners(), rules);
        var spins = new List<float>();
        var onePunch = 0;
        var downs = 0;
        var wasDown = (Player: false, Cpu: false);
        var limit = rules.TotalSeconds + 60f;
        var fought = 0f;
        var lastRound = 0;
        for (var t = 0f; t < limit && !game.MatchOver; t += Dt)
        {
            var before = (Player: game.Player.Concussion, Cpu: game.Cpu.Concussion);
            game.Step(default, Dt);
            if (!game.Resting)
            {
                lastRound = game.Round;
                fought += Dt;
            }

            foreach (var h in game.RecentHits)
            {
                if (h.Zone is HitZone.Head or HitZone.Chin or HitZone.Temple && h.Victim.LastHeadTwist > 0f)
                {
                    spins.Add(h.Victim.LastHeadTwist);
                    var jump = h.Victim.Concussion - (h.Victim == game.Player ? before.Player : before.Cpu);
                    onePunch += jump >= 0.7f ? 1 : 0;
                }
            }

            var down = (Player: game.Player.IsKnockedDown, Cpu: game.Cpu.IsKnockedDown);
            downs += (down.Player && !wasDown.Player ? 1 : 0) + (down.Cpu && !wasDown.Cpu ? 1 : 0);
            wasDown = down;
        }

        var end = !game.MatchOver ? "unfinished" : game.Decision is null ? "KO" : game.Decision.Contains("DRAW", StringComparison.OrdinalIgnoreCase) ? "draw" : "decision";
        return new Result(spin, recovery, red + ":" + blue, seed, end, fought, lastRound, downs, spins, onePunch);
    }
}
