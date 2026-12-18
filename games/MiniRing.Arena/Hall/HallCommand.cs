using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using MiniRing.Characters;

namespace MiniRing.Arena.Hall;

/// <summary>
/// 殿堂のランキング（docs/plans/LADDER_PLAN.md の L1）: <c>hall init|add|fill|challenge|table</c>。
/// <list type="bullet">
/// <item><c>init --dir D --name katana [--seconds 45]</c>: 空の殿堂を作る。</item>
/// <item><c>add --dir D --fighter F --id X [--note ...]</c>: 創設者を関門なしで入れる（世代 0）。</item>
/// <item><c>fill --dir D [--bouts 4] [--parallel 2]</c>: 入った人の全部の組で、足りない試合を回す（種 1, 1, 2, 2, ...、両コーナーを交互に）。</item>
/// <item><c>challenge --dir D --fighter F --id X [--top 3] [--seeds 40] [--parent P] [--note ...]</c>: 関門（<see cref="HallGate"/>）。通れば凍結して入れる。</item>
/// <item><c>table --dir D [--out md]</c>: レーティングと組ごとの勝ち点の表（<c>D/table.md</c> にも書く）。</item>
/// </list>
/// 殿堂の全員は同じ体・武器・はめる物・教科書（教育だけが違う。§1.8・計画 §2）。試合は種と教育で決定的で、並列で回しても記録は決まった順に並ぶ。
/// </summary>
internal static class HallCommand
{
    /// <summary>関門の種の始まり（総当たりの種 1.. と重ならない。関門の通し番号ごとに 1000 ずつずらし、同じ種を 2 度の関門に使わない）。</summary>
    public const int GateSeedBase = 700000;

    /// <summary>関門の通し番号 <paramref name="gate"/>（1 から）の種。1 つの関門の種は 1000 まで。</summary>
    internal static IReadOnlyList<int> GateSeeds(int gate, int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(gate, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, 1000);
        return [.. Enumerable.Range(0, count).Select(s => GateSeedBase + (gate * 1000) + s)];
    }

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static int Run(string[] argv)
    {
        if (argv.Length == 0)
        {
            throw new ArgumentException("hall の後に init・add・fill・challenge・table・train のどれかを。");
        }

        var o = Options.Parse(argv[1..], "dir", "name", "seconds", "fighter", "id", "note", "bouts", "parallel", "top", "seeds", "parent", "out", "alpha", "gens", "lambda", "sigma", "seed", "first-points", "first-grace", "variants", "brain", "focus", "ippon", "base", "scripts", "seed-base");
        var dir = o.Get("dir") ?? throw new ArgumentException("--dir に殿堂のフォルダを。");
        return argv[0] switch
        {
            "init" => Init(dir, o),
            "add" => Add(HallStore.Open(dir), o),
            "fill" => Fill(HallStore.Open(dir), o),
            "challenge" => Challenge(HallStore.Open(dir), o),
            "table" => Table(HallStore.Open(dir), o),
            "train" => HallTrain.Run(HallStore.Open(dir), o),
            "firstcheck" => FirstCheck(HallStore.Open(dir), o),
            "sense" => HallSense.Run(HallStore.Open(dir), o),
            "pool" => HallPool.Run(HallStore.Open(dir), o),
            var other => throw new ArgumentException($"hall {other} はありません（init・add・fill・challenge・table・train・firstcheck・sense・pool）。"),
        };
    }

    /// <summary>
    /// 練習を最初の一撃で終える決まり（<see cref="RosterLeague.FirstBlow"/>）が、全長の試合と同じ答えを出すかを測る: 殿堂の全員の総当たりを全長で回し、
    /// 同じ試合の中で決まりが来た時の点の差と、終わりの点の差を比べる（符号の一致・相関・選手ごとの平均の順位）。種は練習・関門と重ならない 900000 から。
    /// </summary>
    private static int FirstCheck(HallStore store, Options o)
    {
        var rule = new RosterLeague.FirstBlow(o.Float("first-points", 20f, min: 0.1f), o.Float("first-grace", 2f, min: 0f));
        var seedCount = o.Int("seeds", 4, min: 1);
        var parallel = o.Int("parallel", 2, min: 1);
        var members = store.LoadMembers();
        var jobs = (from a in Enumerable.Range(0, members.Count)
                    from b in Enumerable.Range(0, members.Count)
                    where a != b
                    from s in Enumerable.Range(0, seedCount)
                    select (Red: a, Blue: b, Seed: 900000 + s)).ToList();
        var outcomes = new RosterLeague.BoutOutcome[jobs.Count];
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = parallel }, i =>
            outcomes[i] = RosterLeague.RunBout(members[jobs[i].Red], members[jobs[i].Blue], jobs[i].Seed, store.Hall.Seconds, referee: true, firstBlow: rule));
        var full = outcomes.Select(x => x.RedTally.WeightedScore - x.BlueTally.WeightedScore).ToArray();
        var early = outcomes.Select((x, i) => x.Early?.Diff ?? full[i]).ToArray();
        var stop = outcomes.Select(x => x.Early?.Time ?? store.Hall.Seconds).ToArray();
        var signs = Enumerable.Range(0, full.Length).Count(i => Math.Sign(full[i]) == Math.Sign(early[i])) / (double)full.Length;
        double Mean(IEnumerable<double> v) => v.Average();
        var mf = Mean(full);
        var me = Mean(early);
        var cov = Enumerable.Range(0, full.Length).Sum(i => (full[i] - mf) * (early[i] - me));
        var corr = cov / Math.Sqrt(full.Sum(v => (v - mf) * (v - mf)) * early.Sum(v => (v - me) * (v - me)));
        var sb = new StringBuilder();
        sb.AppendLine(string.Create(Inv, $"### 最初の一撃で終える決まりの比べ（殿堂 {store.Hall.Name}、与えた点 {rule.Points:0} の {rule.Grace:0.#} 秒後、{jobs.Count} 試合 × {store.Hall.Seconds:0} 秒、{watch.Elapsed.TotalSeconds:0} s）"));
        sb.AppendLine();
        sb.AppendLine(string.Create(Inv, $"決まりが来た試合 {outcomes.Count(x => x.Early is not null)} / {jobs.Count}、止まる時刻 中央 {Median(stop):0.0} s・平均 {stop.Average():0.0} s（全長 {store.Hall.Seconds:0} s の {stop.Average() / store.Hall.Seconds:P0}）。"));
        sb.AppendLine(string.Create(Inv, $"1 試合の点の差（赤 − 青）: 符号の一致 {signs:P0}、相関 {corr:0.00}。"));
        sb.AppendLine();
        sb.AppendLine("| 選手 | 全長の点の差の平均 | 最初の一撃の点の差の平均 |");
        sb.AppendLine("|---|---|---|");
        foreach (var (m, k) in members.Select((m, k) => (m, k)))
        {
            double Own(double[] d) => Enumerable.Range(0, jobs.Count).Where(i => jobs[i].Red == k || jobs[i].Blue == k).Average(i => jobs[i].Red == k ? d[i] : -d[i]);
            sb.AppendLine(string.Create(Inv, $"| {m.Id} | {Own(full):+0.0;-0.0} | {Own(early):+0.0;-0.0} |"));
        }

        Console.WriteLine(sb.ToString());
        if (o.Get("out") is { } path)
        {
            File.WriteAllText(path, sb.ToString());
        }

        return 0;

        static double Median(float[] v)
        {
            var sorted = v.Order().ToArray();
            return sorted[sorted.Length / 2];
        }
    }

    private static int Init(string dir, Options o)
    {
        var name = o.Get("name") ?? throw new ArgumentException("--name に殿堂の名前を（例: katana）。");
        HallStore.Create(dir, name, o.Float("seconds", 45f, min: 1f), o.Float("first-points", 0f, min: 0f), o.Float("first-grace", 2f, min: 0f),
            o.Get("ippon") is null ? 0f : o.Float("ippon", MatchRules.Ippon(1f).IpponDamage, min: 0.01f)); // --ippon [線]: 一本勝負の殿堂
        Console.WriteLine($"殿堂 {name} を {dir} に作った。");
        return 0;
    }

    private static int Add(HallStore store, Options o)
    {
        var (path, fighter) = Candidate(o);
        var id = o.Get("id") ?? throw new ArgumentException("--id に殿堂での id を。");
        RequireSameBody(store, fighter);
        store.ValidateNewId(id);
        var record = new JsonObject
        {
            ["kind"] = "hall",
            ["date"] = DateTime.UtcNow.ToString("yyyy-MM-dd", Inv),
            ["hall"] = store.Hall.Name,
            ["generation"] = 0,
            ["gate"] = "founder (no gate)",
            ["from"] = path,
            ["note"] = o.Get("note") ?? "",
        };
        store.Admit(path, id, 0, null, o.Get("note") ?? "founder", record);
        Console.WriteLine($"{id} を創設者として入れた（{path}）。");
        return 0;
    }

    private static int Fill(HallStore store, Options o)
    {
        var bouts = o.Int("bouts", 4, min: 1);
        var members = store.LoadMembers();
        var have = store.CurrentBouts().Where(b => b.Kind == "fill").Select(b => (b.Red, b.Blue, b.Seed)).ToHashSet();
        var jobs = new List<(FighterCharacter Red, FighterCharacter Blue, int Seed)>();
        for (var i = 0; i < members.Count; i++)
        {
            for (var j = i + 1; j < members.Count; j++)
            {
                for (var k = 0; k < bouts; k++)
                {
                    // 種 1,1,2,2,...: 同じ種で両コーナーを入れ替える（コーナーの差を種ごとに打ち消す）。全部の組が同じ種を使う（共通の乱数）。
                    var (red, blue) = k % 2 == 0 ? (members[i], members[j]) : (members[j], members[i]);
                    var seed = 1 + (k / 2);
                    if (!have.Contains((red.Id, blue.Id, seed)))
                    {
                        jobs.Add((red, blue, seed));
                    }
                }
            }
        }

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var results = RunAll("fill", jobs, store.Hall.Seconds, store.Hall.FirstBlow, o.Int("parallel", 2, min: 1));
        store.Append(results);
        Console.WriteLine($"fill: {results.Count} 試合を足した（{watch.Elapsed.TotalSeconds:0}s）。");
        return Table(store, o);
    }

    private static int Challenge(HallStore store, Options o)
    {
        var (path, challenger) = Candidate(o);
        var id = o.Get("id") ?? throw new ArgumentException("--id に入る時の id を。");
        RequireSameBody(store, challenger);
        store.ValidateNewId(id);
        challenger = CharacterRoster.LoadFile(path) with { Id = id };
        var top = o.Int("top", 3, min: 1);
        var seedCount = o.Int("seeds", 40, min: 2);
        var alpha = o.Float("alpha", 0.05f, min: 1e-6f);
        var ratings = RatingsOf(store);
        var members = store.LoadMembers();
        if (members.Count == 0)
        {
            throw new InvalidOperationException("殿堂が空です。先に hall add で創設者を。");
        }

        var opponents = members.OrderByDescending(m => ratings[m.Id]).ThenBy(m => m.Id, StringComparer.Ordinal).Take(top).ToList();
        var generation = store.Hall.Members.Max(m => m.Generation) + 1;
        var gate = store.TakeGate();
        var seeds = GateSeeds(gate, seedCount);
        var jobs = opponents.SelectMany(opp => seeds.SelectMany(s => new[] { (challenger, opp, s), (opp, challenger, s) })).ToList();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var results = RunAll("gate", jobs, store.Hall.Seconds, store.Hall.FirstBlow, o.Int("parallel", 2, min: 1));
        store.Append(results);
        var samples = opponents.Select(opp => GateSample(id, opp.Id, seeds, results)).ToList();
        var verdict = HallGate.Judge(samples, alpha);
        var text = new StringBuilder();
        text.AppendLine(Inv, $"### 関門 {gate}: {id}（{path}）→ 殿堂 {store.Hall.Name}、世代 {generation}");
        text.AppendLine();
        text.AppendLine(Inv, $"上位 {opponents.Count} 人 × 種 {seeds[0]}..{seeds[^1]}（{seeds.Count} 種 × 両コーナー）、{store.Hall.Seconds:0} 秒、各 α = {verdict.Alpha:0.0000}（Bonferroni）。点 = 重みつきの点（与えた − 0.5 × 受けた）の種ごとの平均。{watch.Elapsed.TotalSeconds:0}s");
        text.AppendLine();
        text.AppendLine("| 相手 | Elo | 挑戦者の点 | 相手の点 | 差 [区間] | 勝ち点 | 判定 |");
        text.AppendLine("|---|---|---|---|---|---|---|");
        foreach (var r in verdict.Rows)
        {
            var p = r.Result;
            text.AppendLine(Inv, $"| {r.Opponent} | {ratings[r.Opponent]:0} | {p.MeanA:0.0} | {p.MeanB:0.0} | {p.MeanDiff:+0.0;-0.0} [{p.CiLow:+0.0;-0.0}, {p.CiHigh:+0.0;-0.0}] | {r.WinPoints:0.00} | {(p.CiLow > 0d ? "上回る" : "届かず")} |");
        }

        text.AppendLine();
        text.AppendLine(verdict.Passed ? $"**通った**: {id} を世代 {generation} として殿堂に入れた。" : "**通らなかった**: 殿堂は変えない。");
        foreach (var r in verdict.Rows)
        {
            ConfirmLog.Append("hall", $"{store.Hall.Name}: {id} beats {r.Opponent}?", id, r.Opponent, seeds, r.Result,
                new Dictionary<string, string> { ["generation"] = generation.ToString(Inv), ["winPoints"] = r.WinPoints.ToString("0.000", Inv), ["alpha"] = verdict.Alpha.ToString("0.0000", Inv) });
        }

        if (verdict.Passed)
        {
            var record = new JsonObject
            {
                ["kind"] = "hall",
                ["date"] = DateTime.UtcNow.ToString("yyyy-MM-dd", Inv),
                ["hall"] = store.Hall.Name,
                ["generation"] = generation,
                ["gateIndex"] = gate,
                ["parent"] = o.Get("parent"),
                ["from"] = path,
                ["gate"] = string.Join("; ", verdict.Rows.Select(r => string.Create(Inv, $"{r.Opponent} {r.Result.MeanDiff:+0.0;-0.0} [{r.Result.CiLow:+0.0;-0.0}, {r.Result.CiHigh:+0.0;-0.0}] win {r.WinPoints:0.00}"))),
                ["seeds"] = $"{seeds[0]}..{seeds[^1]}",
                ["versions"] = $"body {Fighter.BodyVersion}, material {Materials.MaterialTable.Version}, logic {Bots.BoxerBot.LogicVersion}",
                ["note"] = o.Get("note") ?? "",
            };
            store.Admit(path, id, generation, o.Get("parent"), o.Get("note") ?? "", record);
        }

        Console.WriteLine(text.ToString());
        if (o.Get("out") is { } outPath)
        {
            File.WriteAllText(outPath, text.ToString());
        }

        return verdict.Passed ? 0 : 1;
    }

    private static int Table(HallStore store, Options o)
    {
        var text = TableText(store);
        File.WriteAllText(Path.Combine(store.Directory, "table.md"), text);
        Console.WriteLine(text);
        if (o.Get("out") is { } path)
        {
            File.WriteAllText(path, text);
        }

        return 0;
    }

    /// <summary>レーティングの表と組ごとの勝ち点。</summary>
    internal static string TableText(HallStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        var ratings = RatingsOf(store);
        var bouts = store.CurrentBouts();
        var members = store.Hall.Members.OrderByDescending(m => ratings[m.Id]).ThenBy(m => m.Id, StringComparer.Ordinal).ToList();
        var ids = members.Select(m => m.Id).ToHashSet(StringComparer.Ordinal);
        var inHall = bouts.Where(b => ids.Contains(b.Red) && ids.Contains(b.Blue)).ToList();
        var text = new StringBuilder();
        text.AppendLine(Inv, $"### 殿堂 {store.Hall.Name}（{members.Count} 人、試合 {inHall.Count}、{store.Hall.Seconds:0} 秒、体 {Fighter.BodyVersion}・材料 {Materials.MaterialTable.Version}・判断 {Bots.BoxerBot.LogicVersion}）");
        text.AppendLine();
        text.AppendLine("Elo は全試合の勝ち点から一度に当てはめた Bradley–Terry（基準 1500、表示用。王座の交代は関門で決める）。");
        text.AppendLine();
        text.AppendLine("| # | id | 世代 | 親 | Elo | 試合 | 勝ち点 | メモ |");
        text.AppendLine("|---|---|---|---|---|---|---|---|");
        var rank = 1;
        foreach (var m in members)
        {
            var mine = inHall.Where(b => b.Red == m.Id || b.Blue == m.Id).ToList();
            var points = mine.Sum(b => ScoreOf(b, m.Id));
            text.AppendLine(Inv, $"| {rank++} | {m.Id} | {m.Generation} | {m.Parent ?? "-"} | {ratings[m.Id]:0} | {mine.Count} | {(mine.Count > 0 ? points / mine.Count : 0d):0.00} | {m.Note} |");
        }

        text.AppendLine();
        text.AppendLine("#### 組ごとの勝ち点（行の人が列の人に取った勝ち点 / 試合）");
        text.AppendLine();
        text.AppendLine("| | " + string.Join(" | ", members.Select(m => m.Id)) + " |");
        text.AppendLine("|---|" + string.Concat(members.Select(_ => "---|")));
        foreach (var a in members)
        {
            var cells = members.Select(b =>
            {
                if (a.Id == b.Id)
                {
                    return "-";
                }

                var games = inHall.Where(x => (x.Red == a.Id && x.Blue == b.Id) || (x.Red == b.Id && x.Blue == a.Id)).ToList();
                return games.Count == 0 ? "" : string.Create(Inv, $"{games.Sum(g => ScoreOf(g, a.Id)):0.#}/{games.Count}");
            });
            text.AppendLine($"| {a.Id} | " + string.Join(" | ", cells) + " |");
        }

        return text.ToString();
    }

    internal static IReadOnlyDictionary<string, double> RatingsOf(HallStore store)
        => HallRating.Fit([.. store.Hall.Members.Select(m => m.Id)],
            store.CurrentBouts().Select(b => new HallRating.Result(b.Red, b.Blue, ScoreOf(b, b.Red))));

    /// <summary><paramref name="who"/> がその試合で取った勝ち点（勝ち 1・引き分け 0.5・負け 0）。</summary>
    internal static double ScoreOf(HallStore.Bout b, string who)
    {
        var redPoints = b.Winner > 0 ? 1d : b.Winner == 0 ? 0.5d : 0d;
        return b.Red == who ? redPoints : 1d - redPoints;
    }

    /// <summary>関門の 1 人の相手との標本: 種ごとに、両コーナーの 2 試合の挑戦者・相手の重みつきの点の平均と、挑戦者の勝ち点の平均。</summary>
    internal static (string Opponent, double[] Mine, double[] Theirs, double[] WinPoints) GateSample(string challenger, string opponent, IReadOnlyList<int> seeds, IReadOnlyList<HallStore.Bout> results)
    {
        var mine = new double[seeds.Count];
        var theirs = new double[seeds.Count];
        var win = new double[seeds.Count];
        for (var s = 0; s < seeds.Count; s++)
        {
            var games = results.Where(b => b.Seed == seeds[s] && ((b.Red == challenger && b.Blue == opponent) || (b.Red == opponent && b.Blue == challenger))).ToList();
            if (games.Count != 2)
            {
                throw new InvalidOperationException($"関門の種 {seeds[s]} の {challenger} 対 {opponent} の試合が {games.Count} 本です（2 本のはず）。");
            }

            mine[s] = games.Average(g => g.Red == challenger ? g.RedScore : g.BlueScore);
            theirs[s] = games.Average(g => g.Red == challenger ? g.BlueScore : g.RedScore);
            win[s] = games.Average(g => ScoreOf(g, challenger));
        }

        return (opponent, mine, theirs, win);
    }

    /// <summary>試合を並列に回し、渡した順に並べて返す（並列の数に依らず同じ記録）。</summary>
    private static List<HallStore.Bout> RunAll(string kind, IReadOnlyList<(FighterCharacter Red, FighterCharacter Blue, int Seed)> jobs, float seconds, RosterLeague.FirstBlow? firstBlow, int parallel)
    {
        var results = new HallStore.Bout[jobs.Count];
        var done = 0;
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = parallel }, i =>
        {
            var (red, blue, seed) = jobs[i];
            var outcome = RosterLeague.RunBout(red, blue, seed, seconds, referee: true, firstBlow: firstBlow, stopAtFirstBlow: true);
            // 最初の一撃で止めた試合の勝ちは、止めた時の重みつきの点の上の側（+1 赤・−1 青・同点は引き分け 0）。決まりが来ないまま終わった試合も
            // 同じ重みつきの点で決める（全長の試合の勝ち = ダメージの物差しを使うと、点で負けた側を勝ちと記録した: 関門 4、jin-f2-t2 対 jin-f1-t2）。
            var winner = outcome.Early is { } early ? Math.Sign(early.Diff)
                : firstBlow is not null ? Math.Sign(outcome.RedTally.WeightedScore - outcome.BlueTally.WeightedScore) : outcome.Winner;
            // 一本勝負の点は一本を取った側が 1（相打ち・一本なしは両者 0）。
            var (redPoints, bluePoints) = outcome.IpponResult is not null ? (winner > 0 ? 1d : 0d, winner < 0 ? 1d : 0d)
                : (outcome.RedTally.WeightedScore, outcome.BlueTally.WeightedScore);
            results[i] = new HallStore.Bout(kind, red.Id, blue.Id, seed, seconds, winner, redPoints, bluePoints,
                Fighter.BodyVersion, Materials.MaterialTable.Version, Bots.BoxerBot.LogicVersion);
            var n = Interlocked.Increment(ref done);
            Console.Error.WriteLine(string.Create(Inv, $"  [{n}/{jobs.Count}] {red.Id} vs {blue.Id} seed {seed}: winner {winner}"));
        });
        return [.. results];
    }

    private static (string Path, FighterCharacter Fighter) Candidate(Options o)
    {
        var path = o.Get("fighter") ?? throw new ArgumentException("--fighter にキャラのファイル（fighter.json かそのフォルダ）を。");
        return (path, CharacterRoster.LoadFile(path));
    }

    /// <summary>殿堂の全員は同じ体・武器・はめる物・教科書（教育だけが違う: 計画 §2）。違えば断る。</summary>
    private static void RequireSameBody(HallStore store, FighterCharacter fighter)
    {
        if (store.Hall.Members.Count == 0)
        {
            return;
        }

        var first = CharacterRoster.LoadFile(store.MemberPath(store.Hall.Members[0].Id));
        if (first.Build != fighter.Build || first.Weapon != fighter.Weapon || first.Wear != fighter.Wear || first.StyleName != fighter.StyleName)
        {
            throw new ArgumentException($"{fighter.Id} は殿堂の体・武器・はめる物・教科書と違います（殿堂は {first.Id} と同じ体で、教育だけが違う人を入れる）。");
        }
    }
}
