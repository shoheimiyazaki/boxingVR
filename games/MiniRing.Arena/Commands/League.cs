using System.Diagnostics;
using System.Globalization;
using MiniRing.Arena;
using MiniRing.Bots;

/// <summary>総当たりと、ボット・選手どうしの比べ。</summary>
internal partial class Program
{
    // 拳の打ち合いの物差し（docs/BOXING.md「拳を引く筋肉」）: --out に 1 試合 1 行の JSON。--compare 前.jsonl,後.jsonl で表と比べ直し。
    private static int FistMatchCommand(Options o)
    {
        if (o.Get("compare") is { } compare)
        {
            var files = compare.Split(',');
            var labels = o.List("labels", [.. files.Select(f => Path.GetFileNameWithoutExtension(f) ?? "?")]);
            var sets = files.Select(FistMatch.Load).ToList();
            var pairNames = sets[0].Select(b => b.Pair).Distinct().ToList();
            var text = new System.Text.StringBuilder();
            text.AppendLine(FistMatch.Header(pairNames));
            foreach (var group in o.List("seeds", ["4-7", "8-15"]))
            {
                var range = group.Split('-').Select(v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray();
                for (var k = 0; k < sets.Count; k++)
                {
                    var chosen = sets[k].Where(b => b.Seed >= range[0] && b.Seed <= range[^1]).ToList();
                    text.AppendLine(FistMatch.Row(labels[k], group.Replace("-", "〜", StringComparison.Ordinal), chosen));
                }
            }

            text.AppendLine();
            text.AppendLine("```");
            for (var k = 0; k < sets.Count; k++)
            {
                text.Append(FistMatch.ByTechnique(labels[k], sets[k]));
            }

            text.AppendLine("```");
            if (sets.Count == 2 && o.Get("confirm") is { } confirmRange)
            {
                var range = confirmRange.Split('-').Select(v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray();
                bool In(FistMatch.Bout b) => b.Seed >= range[0] && b.Seed <= range[^1];
                var before = sets[0].Where(In).ToList();
                var after = sets[1].Where(In).ToList();
                var seeds = after.Select(b => b.Seed).Distinct().Order().ToList();
                text.AppendLine();
                foreach (var (metric, result) in FistMatch.Confirm(before, after))
                {
                    text.AppendLine(CultureInfo.InvariantCulture, $"- 比べ直し（{labels[1]} − {labels[0]}、種 {confirmRange} × 組、試合ごとの対）{metric}: {result}");
                    ConfirmLog.Append("fistmatch", metric, labels[1], labels[0], seeds, result);
                }
            }

            Console.WriteLine(text);
            if (o.Get("log") is { } log)
            {
                File.WriteAllText(log, text.ToString());
            }

            return 0;
        }

        var pairs = o.List("pairs", ["champion:swarmer", "counter:slugger"]).Select(p => p.Split(':')).Select(p => (Load(p[0]), Load(p[1]))).ToList();
        var seedList = o.Seeds([4, 5, 6, 7]).ToList();
        var watch = Stopwatch.StartNew();
        var bouts = FistMatch.Collect(pairs, seedList, o.Float("seconds", 60f, min: 1f), Referee(o), o.Int("parallel", 2, min: 1), o.Get("out"));
        Console.WriteLine(FistMatch.Header([.. bouts.Select(b => b.Pair).Distinct()]));
        Console.WriteLine(FistMatch.Row($"physics {MiniRing.Fighter.PhysicsVersion}", string.Join(',', seedList), bouts));
        Console.Error.WriteLine($"{bouts.Count} bouts in {watch.Elapsed.TotalSeconds:0.0}s");
        return 0;
    }

    private static int League(Options o)
    {
        ApplySimplify(o);
        var contenders = o.List("bots", [.. BotCatalog.Names]).Select(Load).ToList();
        var bouts = o.Int("bouts", 6, min: 1);
        var seconds = o.Float("seconds", 60f, min: 1f);
        if (contenders.Count < 2)
        {
            throw new ArgumentException("--bots には 2 人以上が必要です。");
        }

        var watch = Stopwatch.StartNew();
        var referee = Referee(o);
        var results = BotArena.RunAll([.. BotArena.RoundRobin(contenders, bouts, seconds, o.Int("seed", 1)).Select(s => s with { Referee = referee })]);
        var rows = Standing.From(results);
        var text = $"### 総当たり（各組 {bouts} 試合 × {seconds:0} 秒、種 {o.Int("seed", 1)}）\n\n" +
            Report.Standings(rows) + "\n" + Report.Matrix(results) + "\n" + Report.Breakdown(rows);
        Console.WriteLine(text);
        Console.Error.WriteLine($"{results.Count} bouts in {watch.Elapsed.TotalSeconds:0.0}s");
        o.WriteOut(text);

        return 0;
    }

    // 技ごとの間合いとダメージの曲線（名簿の総当たり）。--out は Markdown、--json は集計（HTML のレポート用）、--csv は 1 打ずつの生の記録。
    private static int MaiWait(string[] argv) => MiniRing.Arena.MaaiWaitLab.Run(Options.Parse(argv[1..], "chars", "bouts", "seconds", "seed", "out", "verbose"));

    private static int MaaiLabCommand(Options o)
    {
        var all = MiniRing.Characters.CharacterRoster.All;
        // --chars は名簿の id か、キャラのファイル / パッケージのフォルダ（教育の案を試合で測るとき。CharacterArg.Resolve）。
        var roster = o.Get("chars") is null ? all : [.. o.List("chars", []).Select(CharacterArg.Resolve)];
        if (roster.Count < 2)
        {
            throw new ArgumentException("--chars には 2 人以上が必要です。");
        }

        var bouts = o.Int("bouts", 2, min: 1);
        var seconds = o.Float("seconds", 60f, min: 1f);
        var seed = o.Int("seed", 1);
        var referee = Referee(o);
        var watch = Stopwatch.StartNew();
        var cells = new List<MaaiLab.RangeCell>();
        // --focus a,b: その選手が入る組だけ（名簿に足した選手の表を、ほかの選手の組を打ち直さずに測る）。
        var focus = o.Get("focus") is null ? null : o.List("focus", []).ToHashSet(StringComparer.Ordinal);
        var throws = MaaiLab.Collect(roster, bouts, seconds, seed, referee, o.Int("parallel", 2, min: 1), Console.Error, cells, focus);
        var others = focus is null ? 0 : roster.Count(c => !focus.Contains(c.Id));
        var pairs = (roster.Count * (roster.Count - 1) / 2) - (others * (others - 1) / 2);
        var boutCount = pairs * bouts;
        var summary = MaaiLab.Summarize(roster, throws);
        var (rangeBins, rangeSummary) = MaaiLab.Ranges(roster, cells, throws);
        var text = MaaiLab.Markdown(summary, bouts, seconds, seed, referee, boutCount, throws.Count) + MaaiLab.RangesMarkdown(rangeSummary);
        // --ranges <接頭辞>: 得意・不得意の距離（<接頭辞>_bins.csv が帯ごと、<接頭辞>_summary.csv が選手ごと）。
        if (o.Get("ranges") is { } ranges)
        {
            File.WriteAllText(ranges + "_bins.csv", MaaiLab.RangesCsv(rangeBins));
            File.WriteAllText(ranges + "_summary.csv", MaaiLab.RangeSummaryCsv(rangeSummary));
        }

        Console.Error.WriteLine($"maailab done in {watch.Elapsed.TotalSeconds:0.0}s, {throws.Count} throws");
        if (o.Get("out") is { } path)
        {
            File.WriteAllText(path, text);
        }
        else
        {
            Console.WriteLine(text);
        }

        if (o.Get("json") is { } json)
        {
            File.WriteAllText(json, MaaiLab.Json(summary, new { bouts, seconds, seed, referee, boutCount, throws = throws.Count, physics = MiniRing.Fighter.PhysicsVersion, logic = MiniRing.Bots.BoxerBot.LogicVersion, binWidth = 0.1 }));
        }

        if (o.Get("csv") is { } csv)
        {
            File.WriteAllText(csv, MaaiLab.Csv(throws));
        }

        return 0;
    }

    private static int RosterLeagueCommand(Options o)
    {
        ApplySimplify(o);
        var all = MiniRing.Characters.CharacterRoster.All;
        var roster = o.Get("chars") is null ? all : [.. o.List("chars", []).Select(MiniRing.Characters.CharacterRoster.Get)];
        // --wear id=glove|none|tonfa|...: そのキャラのはめる物だけを替えて比べる（比べもの。体・教科書・武器はそのまま）。
        var wearOf = o.List("wear", []).Select(p => p.Split('=')).ToDictionary(p => p.Length == 2 ? p[0] : throw new ArgumentException("--wear は 名前=はめる物 をカンマで区切ってください。"), p => MiniRing.Weapons.HandWears.Parse(p[1]));
        // --overlay file.json: 教育の差分を重ねて比べる（weaponexcitement と同じ書き方。名簿は書き換えない）。--who id: その選手の組だけを回す。
        roster = [.. roster.Select(c => WeaponExcitementLab.WithOverlay(wearOf.TryGetValue(c.Id, out var w) ? c with { Wear = w } : c, o.Get("overlay")))];
        if (o.Get("who") is { } who && roster.All(c => c.Id != who))
        {
            throw new ArgumentException($"--who の {who} が --chars にいません。");
        }

        if (roster.Count < 2)
        {
            throw new ArgumentException("--chars には 2 人以上が必要です。");
        }

        var watch = Stopwatch.StartNew();
        // --gameplan on|off|ab: 戦略の層（教育の GamePlan）を教育のまま・全員外す・A/B の層の側（a）だけに残す（ab は --ab on と同じ組み方になる）。
        var gamePlan = (o.Get("gameplan") ?? "on") switch
        {
            "on" => RosterLeague.GamePlanUse.On,
            "off" => RosterLeague.GamePlanUse.Off,
            "ab" => RosterLeague.GamePlanUse.Layered,
            var other => throw new ArgumentException($"--gameplan は on・off・ab のどれかです（{other}）。"),
        };
        var text = RosterLeague.Run(roster, o.Int("bouts", 2, min: 1), o.Float("seconds", 40f, min: 1f), o.Int("seed", 1), Referee(o), o.Int("parallel", 2, min: 1), Console.Error, SetOf(o), o.Get("ab") == "on" || gamePlan == RosterLeague.GamePlanUse.Layered, o.Get("layered"), o.Get("plain"), o.Get("matrix"), gamePlan, who: o.Get("who"), techsPath: o.Get("techs"));
        Console.WriteLine(text);
        Console.Error.WriteLine($"rosterleague done in {watch.Elapsed.TotalSeconds:0.0}s");
        o.WriteOut(text);

        return 0;
    }

    private static int StaminaLabCommand(Options o)
    {
        var variants = o.List("variants", ["off", "on", "hard"]);
        var bots = o.List("bots", [.. BotCatalog.Names.Where(n => n != BotCatalog.Legacy)]).Select(Check).ToList();
        var bouts = o.Int("bouts", 4, min: 1);
        // --tv on: テレビ中継の決まり（30 秒 × 5 ラウンド、間に 10 秒の休み）。スタミナの配分・休みでの戻りが効くのはこちら。
        var rules = o.Get("tv") == "on" ? MiniRing.MatchRules.Tv : null;
        var seconds = rules?.TotalSeconds ?? o.Float("seconds", 60f, min: 1f);
        var seed = o.Int("seed", 1);
        var watch = Stopwatch.StartNew();
        var results = StaminaLab.Run(variants, bots, bouts, seconds, seed, rules);
        var text = StaminaLab.Report(results, variants, bots, bouts, seconds, seed);
        Console.WriteLine(text);
        Console.Error.WriteLine($"{results.Count} bouts in {watch.Elapsed.TotalSeconds:0.0}s");
        o.WriteOut(text);

        return 0;
    }

    // 拳の種類の名前（Straight / Hook / Uppercut / Body）。数字や知らない名前は引数の誤りとして知らせる。
    private static PunchKind Kind(string name) => Enum.TryParse<PunchKind>(name, ignoreCase: true, out var kind) && Enum.IsDefined(kind) && !int.TryParse(name, out _)
        ? kind
        : throw new ArgumentException($"拳の種類 '{name}' はありません（{string.Join(", ", Enum.GetNames<PunchKind>())}）。");

    private static int RangeLabCommand(Options o)
    {
        if (o.Get("weapons") == "on")
        {
            // 拳（間合いの層なし・あり）と武器の相手（versus と同じ棍棒・バット・日本刀・ロングソード）。
            var weapons = VersusLab.Contenders("docs/arena/sword_library.json", "docs/arena/club_swings.json", "docs/arena/bat_swings.json",
                MiniRing.Bots.SwordDefense.Adopted, File.Exists("docs/arena/hit_and_away.json") ? AwayLab.Load("docs/arena/hit_and_away.json") : new MiniRing.Bots.HitAndAway(), AimDefaults.Tuning)
                .Where(c => c.Name != "拳").ToList();
            var report = RangeLab.RunWeapons(weapons, o.Int("bouts", 4, min: 1), o.Float("seconds", 45f, min: 1f), o.Int("seed", 1));
            Console.WriteLine(report);
            o.WriteOut(report);

            return 0;
        }

        var variants = o.List("variants", ["off", "guard", "head", "guess", "exit", "all"]);
        foreach (var v in variants)
        {
            _ = RangeLab.Variant(v); // 打ち間違いを先に知らせる
        }

        var bots = o.List("bots", [.. BotCatalog.Names.Where(n => n != BotCatalog.Legacy)]).Select(Check).ToList();
        var watch = Stopwatch.StartNew();
        var text = RangeLab.Run(variants, bots, o.Int("bouts", 2, min: 1), o.Float("seconds", 60f, min: 1f), o.Int("seed", 1));
        Console.WriteLine(text);
        Console.Error.WriteLine($"done in {watch.Elapsed.TotalSeconds:0.0}s");
        o.WriteOut(text);

        return 0;
    }

    private static int LearnLabCommand(Options o)
    {
        var first = Kind(o.Get("first") ?? "Straight");
        var second = Kind(o.Get("second") ?? "Hook");
        var seeds = o.Int("seeds", 6, min: 1);
        var seconds = o.Float("seconds", 201.4f, min: 2f);
        var seed = o.Int("seed", 1);
        var prior = o.Float("prior", 4f, min: 0.5f);
        var scale = o.Float("scale", 10f, min: 0.5f);
        var combos = o.Get("combos") == "on";
        // 受け手: スタイルの名前（自分からは攻めない形にして使う）か "drill"（防御ドリルの受け手。反応だけで守る）。
        var defenderName = o.Get("defender") ?? "counter";
        var defender = defenderName == "drill"
            ? DefenseDrill.Defender(DefenseBook.Default, defend: true)
            : BotCatalog.Style(Check(defenderName)) with { Attacks = false, ClinchRate = 0f, ThrowRate = 0f };
        var watch = Stopwatch.StartNew();
        var results = LearnLab.Run(defender, first, second, seeds, seconds, seed, prior, scale, combos);
        var text = $"受け手: {defenderName}\n\n" + LearnLab.Report(results, first, second, seeds, seconds, seed, prior, scale, combos);
        Console.WriteLine(text);
        Console.Error.WriteLine($"{results.Count} bouts in {watch.Elapsed.TotalSeconds:0.0}s");
        o.WriteOut(text);

        return 0;
    }

    private static int NoiseLabCommand(Options o)
    {
        // 評価の雑音を測る（docs/arena/evo_noise.md）: 種による揺れ・小さな変更での揺れ・差を言うのに要る標本の数・1 標本の長さ。
        var only = o.List("only", ["drill", "match"]).ToHashSet();
        var unknown = only.FirstOrDefault(x => x is not ("drill" or "match"));
        if (unknown is not null)
        {
            throw new ArgumentException($"--only は drill, match のどちらか（{unknown}）。");
        }

        float[] Floats(string name, float[] fallback) => o.List(name, fallback.Select(f => f.ToString(CultureInfo.InvariantCulture)).ToList()).Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        var matchSeconds = Floats("match-seconds", [30f, 45f, 60f]);
        var drillSeconds = Floats("drill-seconds", [16.78f, 33.57f, 67.14f]);
        var lab = new NoiseLab(o.Int("match-n", 12, min: 4), o.Int("drill-n", 48, min: 4), o.Int("seed", 1), o.Get("parallel") is null ? null : o.Int("parallel", 1, min: 1),
            line => Console.Error.WriteLine($"{DateTime.Now:HH:mm:ss} {line}"));
        var report = lab.Run(only, matchSeconds, drillSeconds, o.Float("match-ref", 45f, min: 1f), o.Float("drill-ref", 33.57f, min: 1f));
        Console.WriteLine(report);
        o.WriteOut(report);

        return 0;
    }

    // ボットどうしの試合を、デスクトップのリプレイで開ける記録（.mrrep）にする（リプレイの機能を今のビルドで試す・見せる）。
    private static int RecordBoutCommand(Options o)
    {
        var red = MiniRing.Bots.BotCatalog.Style(o.Get("red") ?? "champion");
        var corners = MiniRing.Bots.BotCatalog.Corners(o.Get("blue") ?? "swarmer") with { RedBotStyle = red, Venue = VenueOption.Get(o) };
        var seconds = o.Float("seconds", 60f, 1f);
        var tv = o.Get("tv") is "1" or "true" or "on";
        using var game = new MiniRing.BoxingGame(corners: corners.StartingAtCorners(), seed: o.Int("seed", 1), rules: tv ? MiniRing.MatchRules.Tv : null);
        var path = o.Get("out") ?? Path.Combine("replays", $"bout_{red.Name}_{DateTime.Now:yyyyMMdd_HHmmss}.mrrep");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using (var file = File.Create(path))
        using (var recorder = new MiniRing.Replay.ReplayRecorder(file, game, "arena"))
        {
            var steps = (int)MathF.Round(seconds * 240f);
            for (var i = 0; i < steps; i++) { recorder.Step(game, default, 1f / 240f); }
        }

        Console.WriteLine($"{path}: {seconds:0.#} s, {game.RedLabel} {game.PlayerWins} - {game.CpuWins} {game.BlueLabel}");
        return 0;
    }

    private static int VisionLabCommand(Options o)
    {
        var only = o.List("only", ["start", "aim"]);
        var logPath = o.Get("log");
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + "\n");
            }
        }

        new VisionLab(o.Int("bouts", 4, min: 1), o.Float("seconds", 30f, min: 1f), o.Int("seed", 1), Log)
            .Run(only.Contains("start"), only.Contains("aim"));
        return 0;
    }
}
