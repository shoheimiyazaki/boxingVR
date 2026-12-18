using System.Globalization;
using System.Text;
using MiniRing.Characters;

namespace MiniRing.Arena;

/// <summary>
/// キャラの教育の 2 案（A・B: 名簿の id か、キャラのファイル / パッケージのフォルダ）を、同じ相手・同じ種の試合で対にして比べる（<c>educonfirm</c>、CLAUDE.md §1.8:
/// 最適化は使っていない種・使っていない相手で比べ直してから採る）。種ごとの点は、相手の全員との試合の平均（A・B とも赤のコーナー）:
/// 主の点は重みつきの点（<see cref="RosterLeague.Tally.WeightedScore"/>: 与えた − 0.5 × 受けた、K.O.・骨折・切断の重みつき）、副の点は勝ち点（勝ち 1・引き分け 0.5・負け 0）と
/// 受けた点（<see cref="RosterLeague.Tally.TakenPoints"/>。守りを比べるとき）。
/// 主の点を <see cref="PairedEvaluation.Confirm"/> で比べ、結果を <see cref="ConfirmLog"/> へ足す（<c>--log no</c> で足さない: 候補を選ぶ段）。
/// 試合は種と教育で決定的（同じ引数なら同じ点）。
/// </summary>
internal static class EduConfirm
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>1 つの案の、種ごとの点（主・副）。</summary>
    private sealed record Scores(double[] Weighted, double[] Win, double[] Taken);

    public static int Run(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        var a = Character(o.Get("a") ?? throw new ArgumentException("--a に案 A（名簿の id かキャラのファイル）を渡してください。"));
        var b = Character(o.Get("b") ?? throw new ArgumentException("--b に案 B を渡してください。"));
        var log = o.Get("log") ?? "yes";
        if (log is not ("yes" or "no"))
        {
            throw new ArgumentException($"--log は yes か no です（{log}）。");
        }

        // 案のファイルは名簿の id と重ならない id（<id>-<案>）で読む（CharacterRoster.LoadFile は組み込みの id を拒む）。体・教科書は同じで教育だけが違う案にすること。
        if (a.Build != b.Build || a.Weapon != b.Weapon || a.Wear != b.Wear || a.StyleName != b.StyleName)
        {
            throw new ArgumentException($"A と B は体・武器・教科書が同じ（教育だけが違う）案にしてください（{a.Id} と {b.Id}）。");
        }

        // 相手は名簿の id で備え（教育の vs・戦略の層の Foe）を引くので、片方だけが名簿の id だと備えが片方にだけ届く。両方を名簿か両方をファイルにする。
        if (CharacterRoster.Find(a.Id) is null != (CharacterRoster.Find(b.Id) is null))
        {
            throw new ArgumentException($"A と B の片方だけが名簿の id です（{a.Id} と {b.Id}）。相手の備えが片方にだけ届くので、両方を案のファイルにしてください。");
        }

        var opponents = o.List("opponents", []).Select(CharacterRoster.Get).ToList();
        if (opponents.Count == 0)
        {
            throw new ArgumentException("--opponents に相手の名簿の id をカンマで区切って渡してください。");
        }

        var seeds = o.List("seeds", ["101", "102", "103", "104"]).Select(s => int.Parse(s, Inv)).ToList();
        var seconds = o.Float("seconds", 40f, min: 1f);
        var parallel = o.Int("parallel", 2, min: 1);
        var labelA = o.Get("label-a") ?? "A";
        var labelB = o.Get("label-b") ?? "B";
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var sa = Score(a, opponents, seeds, seconds, parallel);
        var sb = Score(b, opponents, seeds, seconds, parallel);
        var weighted = PairedEvaluation.Compute(sa.Weighted, sb.Weighted);
        var win = PairedEvaluation.Compute(sa.Win, sb.Win);
        var taken = PairedEvaluation.Compute(sa.Taken, sb.Taken);
        var text = new StringBuilder();
        text.AppendLine(Inv, $"educonfirm {a.Id}: A = {labelA}, B = {labelB}; opponents {string.Join(',', opponents.Select(c => c.Id))}; seeds {string.Join(',', seeds)}; {seconds:0} s");
        text.AppendLine(Inv, $"weighted score (per bout, mean over opponents): A {weighted.MeanA:0.00} B {weighted.MeanB:0.00} -> {weighted}");
        text.AppendLine(Inv, $"win points: A {win.MeanA:0.000} B {win.MeanB:0.000} -> {win}");
        text.AppendLine(Inv, $"taken points (per bout, lower is better): A {taken.MeanA:0.00} B {taken.MeanB:0.00} -> {taken}");
        text.AppendLine(Inv, $"done in {watch.Elapsed.TotalSeconds:0.0}s");
        Console.WriteLine(text.ToString());
        if (o.Get("out") is { } path)
        {
            File.WriteAllText(path, text.ToString());
        }

        if (log == "yes")
        {
            ConfirmLog.Append("educonfirm", o.Get("question") ?? $"{a.Id}: education {labelA} vs {labelB}", labelA, labelB, seeds, weighted,
                new Dictionary<string, string>
                {
                    ["opponents"] = string.Join(',', opponents.Select(c => c.Id)),
                    ["seconds"] = seconds.ToString("0", Inv),
                    ["score"] = "weighted score per bout (dealt - 0.5 x taken, KO/break/sever weighted), A and B in the red corner",
                    ["win"] = win.ToString(),
                    ["taken"] = taken.ToString(),
                });
        }

        return 0;
    }

    private static FighterCharacter Character(string value)
        => value.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || Directory.Exists(value) ? CharacterRoster.LoadFile(value) : CharacterRoster.Get(value);

    /// <summary>種ごとに、相手の全員との試合（赤 = <paramref name="who"/>）の点の平均。</summary>
    private static Scores Score(FighterCharacter who, List<FighterCharacter> opponents, List<int> seeds, float seconds, int parallel)
    {
        var jobs = seeds.SelectMany((seed, s) => opponents.Select(opp => (Seed: seed, Index: s, Opp: opp))).ToList();
        var outcomes = new RosterLeague.BoutOutcome[jobs.Count];
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = parallel }, i =>
        {
            outcomes[i] = RosterLeague.RunBout(who, jobs[i].Opp, jobs[i].Seed, seconds, referee: true);
            Console.Error.WriteLine(string.Create(Inv, $"  {who.Id} vs {jobs[i].Opp.Id} seed {jobs[i].Seed}: winner {outcomes[i].Winner}, weighted {outcomes[i].RedTally.WeightedScore:0.0}"));
        });
        var weighted = new double[seeds.Count];
        var win = new double[seeds.Count];
        var taken = new double[seeds.Count];
        for (var i = 0; i < jobs.Count; i++)
        {
            weighted[jobs[i].Index] += outcomes[i].RedTally.WeightedScore / opponents.Count;
            win[jobs[i].Index] += (outcomes[i].Winner > 0 ? 1d : outcomes[i].Winner == 0 ? 0.5d : 0d) / opponents.Count;
            taken[jobs[i].Index] += outcomes[i].RedTally.TakenPoints / opponents.Count;
        }

        return new Scores(weighted, win, taken);
    }
}
