using System.Collections.Concurrent;
using System.Globalization;
using MiniRing.Bots;
using MiniRing.Highlights;

namespace MiniRing.Tests;

/// <summary>
/// 脳の働きと釣り合いの実験（<c>Fighter.BrainBalance.cs</c>）を、拳の試合（3 組 × 種 × 60 秒）で比べる調査用:
/// 倒れた数（意識が切れた・意識はあるのに崩れた）・効いたまま立っていた時間・面白さ。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class BrainBoutProbe
{
    private sealed record Row(string Name, int Out, int Unsteady, int Clear, float DazedSeconds, float DazedLean, ExcitementSummary Fun, int Winner);

    [TestMethod]
    public void Bouts()
    {
        var flow = FighterTuning.Default with { BrainRighting = 0f, BrainBrace = 0f, BrainSteadySag = 1f, BrainSway = 0.6f, BrainStanceShare = 3f };
        var strive = flow with { BrainRighting = 9f, BrainBrace = 0.9f, BrainSteadySag = 0.3f, BrainSway = 0.87f };
        var setups = new (string Name, FighterTuning Tuning)[]
        {
            ("つなぎなし", flow with { BrainSway = 0f, BrainBalanceLag = 0f, BrainStanceShare = 1f, BrainRecoveryLoss = 0f, BrainSightLoss = 0f, FaintSag = 0.25f }),
            ("流れるだけ 35°", flow),
            ("踏ん張る 腰3", strive),
            ("踏ん張る 腰4.5", strive with { BrainStanceShare = 4.5f }),
        };
        var pairs = ExcitementPairs;
        var work = setups.SelectMany(s => pairs.SelectMany(p => Enumerable.Range(301, 16).Select(seed => (s, p, seed)))).ToList();
        var rows = new ConcurrentBag<Row>();
        Parallel.ForEach(work, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount * 5 / 8) }, w => rows.Add(Run(w.s.Name, w.s.Tuning, w.p.Red, w.p.Blue, w.seed)));
        Console.WriteLine("| 設定 | 意識が切れて倒れた | 意識はあるのに倒れた（0.3〜0.9） | 打たれず倒れた（0.9〜） | 効いて立っていた 秒 | その間の傾き ° | 総合 | 派手さ | ドラマ | 緩急 | 赤の勝ち:引分:負け |");
        foreach (var (name, _) in setups)
        {
            var r = rows.Where(x => x.Name == name).ToList();
            var dazed = r.Where(x => x.DazedSeconds > 0f).ToList();
            var score = r.Select(x => (double)x.Fun.Score).ToList();
            var error = Math.Sqrt(score.Sum(x => Math.Pow(x - score.Average(), 2)) / (score.Count - 1) / score.Count);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"| {name} | {r.Average(x => x.Out):0.00} | {r.Average(x => x.Unsteady):0.00} | {r.Average(x => x.Clear):0.00} | {r.Average(x => x.DazedSeconds):0.0} | {(dazed.Count > 0 ? dazed.Average(x => x.DazedLean) : 0f):0.0} | {score.Average():0.0} ± {error:0.0} | {r.Average(x => x.Fun.Spectacle):0.0} | {r.Average(x => x.Fun.Drama):0.0} | {r.Average(x => x.Fun.Pacing):0.0} | {r.Count(x => x.Winner > 0)}:{r.Count(x => x.Winner == 0)}:{r.Count(x => x.Winner < 0)} |"));
        }
    }

    private static readonly (string Red, string Blue)[] ExcitementPairs = [("champion", "swarmer"), ("slugger", "outboxer"), ("counter", "jabber")];

    private static Row Run(string name, FighterTuning tuning, string red, string blue, int seed)
    {
        var fell = new int[3];
        var before = new[] { FighterState.Standing, FighterState.Standing };
        var dazed = 0f;
        var lean = 0f;
        var n = 0;
        var h = ExcitementRun.Bout(Contender.Named(red), Contender.Named(blue), seed, 60f, fighter: tuning, afterStep: (game, _) =>
        {
            for (var i = 0; i < 2; i++)
            {
                var f = i == 0 ? game.Player : game.Cpu;
                if (before[i] == FighterState.Standing && f.State != FighterState.Standing)
                {
                    fell[f.Consciousness < tuning.KnockoutConsciousness ? 0 : f.Consciousness < 0.9f ? 1 : 2]++;
                }

                before[i] = f.State;
                if (f.State == FighterState.Standing && f.Consciousness is > 0.3f and < 0.75f)
                {
                    dazed += ExcitementRun.StepDt;
                    lean += MathF.Acos(Math.Clamp(System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitY, f.TorsoOrientation).Y, -1f, 1f)) * 180f / MathF.PI;
                    n++;
                }
            }
        });
        return new Row(name, fell[0], fell[1], fell[2], dazed, n > 0 ? lean / n : 0f, h.Summarize(), h.Winner);
    }
}
