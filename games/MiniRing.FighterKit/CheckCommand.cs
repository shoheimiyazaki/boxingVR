using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Weapons;


namespace MiniRing.FighterKit;

/// <summary>
/// <c>check &lt;id|パス&gt;</c>: パッケージを確かめる（docs/FIGHTER_KIT.md §5.2）。段ごとに ok・fail・warn・skip と数字を出し、1 つでも fail なら終わりの番号 1。
/// <list type="number">
/// <item>schema: 目録をスキーマ（schemas/fighter.schema.json）で確かめる（欄の場所つきの誤り）。</item>
/// <item>load: ゲームの読み込み（値の範囲・教科書・教育の鍵・入力元・身長と体重の一致）。最終の判定。</item>
/// <item>stand: 抵抗しない入力元で <c>--stand-seconds</c> 秒、倒れずに立っていられるか。</item>
/// <item>bout: 組み込みの相手（<c>--vs</c>、無ければ名簿で最初の別の人）と <c>--seconds</c> 秒、例外なく回るか。技ごとの出した数・当てた数。</item>
/// <item>techniques: 技を 1 つも出さない・1 つも当たらないなら warn（相手と種による。不合格にはしない）。</item>
/// <item>self-weapon: 握った武器で自分の体を削ったら fail、削らずに触れただけなら warn。</item>
/// <item>determinism: 同じ種で 2 回回して、毎秒のチェックサムが全部同じか。</item>
/// <item>cards: 絵（motioncard・体の図）はこのビルドでは作らない（skip。描くには GPU と開発用の道具が要る）。</item>
/// </list>
/// ユーザーのフォルダのパッケージなら、報告を <c>card/check.json</c>・<c>card/check.md</c> に書く（card/ はハッシュの外）。
/// </summary>
internal static class CheckCommand
{
    internal static readonly AsyncLocal<Action<string>?> Progress = new();
    public static int Run(KitArgs args, KitReport report)
    {
        args.Allow(1, "vs", "seconds", "seed", "stand-seconds", "quick", "report");
        var target = args.Need(0, "確かめる id かパス", "the fighter id or path to check");
        var quick = args.Has("quick");
        var seconds = args.Float("seconds", quick ? 4f : 8f, 1f, 600f);
        var standSeconds = args.Float("stand-seconds", quick ? 2f : 4f, 0.5f, 60f);
        var seed = args.Int("seed", 1);
        var root = Kit.Root(args);
        if (args.Get("report") is { } reportFolder)
        {
            _ = Kit.OutputPath(Path.Combine(reportFolder, "check.json"), "--report"); // 先に断る（インストールのフォルダの中なら試合を回す前に 2）
        }

        var steps = new JsonArray();
        report.Result["target"] = target;
        report.Result["steps"] = steps;
        report.Line($"check {target}");

        // 1. スキーマ（ディスクの目録か、組み込みの目録の文字）
        var (manifestText, manifestFile) = ManifestOf(root, target);
        var schemaErrors = manifestText is null ? [] : SchemaValidator.Fighter.Validate(manifestText);
        foreach (var e in schemaErrors)
        {
            report.Error("schema", e.Message, e.MessageEn, manifestFile, e.Path);
        }

        Step(report, steps, "schema", manifestText is null ? "skip" : schemaErrors.Count == 0 ? "ok" : "fail",
            manifestText is null ? "目録の文字が無い（skip）" : $"誤り {schemaErrors.Count}", new JsonObject { ["errors"] = schemaErrors.Count });

        // Validate moves independently so invalid content has its own check result.
        var moveDirectory = manifestFile is null ? null : Path.Combine(Path.GetDirectoryName(manifestFile)!, "moves");
        try
        {
            var files = moveDirectory is not null && Directory.Exists(moveDirectory)
                ? Directory.GetFiles(moveDirectory, "*.move.json").Order(StringComparer.Ordinal).ToArray() : [];
            var set = FighterPackage.ReadMoveSet(files.Select(file => ("moves/" + Path.GetFileName(file), File.ReadAllBytes(file))));
            // 綴りを間違えた組み込みの名前は「新しい技」になるので、何を新しい技として読んだかを必ず書く。
            string[] added = [.. set.NewPunches.Keys.Concat(set.Combos.Keys).Order(StringComparer.Ordinal)];
            Step(report, steps, "moves", "ok", $"技 {files.Length}{(added.Length > 0 ? $"（新しい拳・連打: {string.Join("・", added)}）" : "")}",
                new JsonObject { ["count"] = files.Length, ["new"] = new JsonArray([.. added.Select(n => (JsonNode?)n)]) });
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            report.Error("moves", e.Message, e.Message);
            Step(report, steps, "moves", "fail", e.Message, null);
            return Finish(report, steps, null, args);
        }
        // 2. 読み込み（最終の判定）
        KitFighter fighter;
        try
        {
            fighter = Kit.Find(root, target);
        }
        catch (KitException e) when (e.ExitCode == ExitCodes.CheckFailed)
        {
            report.Error(e.Code, e.Message, e.MessageEn, e.File, e.Field);
            Step(report, steps, "load", "fail", e.Message, null);
            return Finish(report, steps, null, args);
        }

        var c = fighter.Character;
        report.Result["fighter"] = fighter.Describe();
        Step(report, steps, "load", "ok", $"{c.Id}（{c.Name}）教科書 {c.StyleName}・入力元 {FighterPackage.ControllerName(c.Controller)}・ハッシュ {c.PackageHash}", fighter.Describe());
        if (c.Weapon is { } held && WeaponDesign.Find(held) is { } made)
        {
            var own = FormSwordsman.Forms(held, c.OneHanded).Select(f => f.Name).ToHashSet(StringComparer.Ordinal);
            string[] forms = [.. c.Moves.Flows.Keys.Where(n => !own.Contains(n)).Order(StringComparer.Ordinal)];
            Step(report, steps, "weapon", "ok", string.Create(CultureInfo.InvariantCulture,
                $"{made.Name}: 全長 {made.Length:0.00} m・{made.Mass:0.00} kg・振り方 {CharacterFile.WeaponName(made.Handling)}（形の距離 {made.HandlingDistance:0.00}）{(forms.Length > 0 ? $"・新しい型: {string.Join("・", forms)}" : "")}"),
                new JsonObject
                {
                    ["name"] = made.Name, ["length"] = MathF.Round(made.Length, 3), ["mass"] = MathF.Round(made.Mass, 3), ["handling"] = CharacterFile.WeaponName(made.Handling),
                    ["handlingDistance"] = MathF.Round(made.HandlingDistance, 3), ["newForms"] = new JsonArray([.. forms.Select(n => (JsonNode?)n)]),
                });
        }

        if (schemaErrors.Count > 0)
        {
            // 読み込みは通ったがスキーマに合わない: スキーマの側が狭いか、綴りの大文字・小文字（読み込みは区別しない）。どちらも直す価値がある。
            return Finish(report, steps, fighter, args);
        }

        var opponent = Opponent(args.Get("vs"), c);
        report.Result["opponent"] = opponent.Id;

        foreach (var kind in new[] { "drill-attack", "drill-guard" })
        {
            Guard(report, steps, kind, () =>
            {
                const float drillSeconds = 4f;
                var data = DrillScene.Measure(c, kind, seed, drillSeconds);
                Step(report, steps, kind, "ok", $"種 {seed}・{drillSeconds} 秒", data);
                steps[^1]!["scene"] = new JsonObject
                {
                    ["type"] = kind, ["fighter"] = File.Exists(target) ? Path.GetFullPath(target) : fighter.Directory is null ? target : Path.GetFullPath(fighter.Directory),
                    ["seed"] = seed, ["seconds"] = drillSeconds,
                };
            });
        }

        // 3. 立つ
        Guard(report, steps, "stand", () =>
        {
            var stand = KitBout.Stand(c, opponent, seed, standSeconds);
            var fell = stand.Red.DownSeconds > 0f || stand.Red.Dead;
            var detail = string.Create(CultureInfo.InvariantCulture, $"{standSeconds:0.#} 秒、倒れていた時間 {stand.Red.DownSeconds:0.00} 秒");
            if (fell)
            {
                report.Error("stand", $"抵抗しない相手の前で倒れた（{detail}）。体格（脚・身長の比）・はめる物・武器の重さを見直してください。",
                    "The fighter fell while standing unopposed; revisit build ratios, wear or weapon.", fighter.Directory, "body");
            }

            Step(report, steps, "stand", fell ? "fail" : "ok", detail, new JsonObject { ["seconds"] = standSeconds, ["downSeconds"] = CornerTally.Round(stand.Red.DownSeconds) });
        });

        // 4〜7. 試合（2 回: 決定性）
        BoutSummary? first = null;
        Guard(report, steps, "bout", () =>
        {
            first = KitBout.Run(c, opponent, seed, seconds);
            report.Result["bout"] = first.ToJson();
            Step(report, steps, "bout", "ok", string.Create(CultureInfo.InvariantCulture,
                $"{c.Id} 対 {opponent.Id}（{seconds:0.#} 秒・種 {seed}）: 勝ち {first.WinnerId}、当てた {first.Red.Hits} / {first.Blue.Hits}、与えた量 {first.Red.Damage:0.#} / {first.Blue.Damage:0.#}、ダウン {first.Red.Knockdowns} / {first.Blue.Knockdowns}"),
                null);
        });

        if (first is { } bout)
        {
            Techniques(report, steps, c, bout);
            SelfWeapon(report, steps, fighter, bout);
            Guard(report, steps, "determinism", () =>
            {
                var again = KitBout.Run(c, opponent, seed, seconds);
                var same = again.Checksum == bout.Checksum && again.Trail == bout.Trail;
                if (!same)
                {
                    report.Error("determinism", "同じ種で 2 回回した試合が違いました。ゲームの不具合の可能性が高いので、報告してください（パッケージの側では直せません）。",
                        "Two runs with the same seed differed; this is a game bug, please report it.");
                }

                Step(report, steps, "determinism", same ? "ok" : "fail", $"チェックサム {bout.Checksum:x16}・毎秒の道筋 {bout.Trail.Length / 4} 点", new JsonObject { ["same"] = same });
            });
        }

        Step(report, steps, "cards", "skip", "絵（motioncard・体の図）はこのビルドでは作りません（描くには GPU と開発用の道具が要る）。",
            new JsonObject { ["available"] = false, ["reason"] = "rendering is dev-only in this build (needs a GPU and the dev Arena tools)" });
        return Finish(report, steps, fighter, args);
    }

    /// <summary>目録の文字と、そのファイル（組み込みならファイル無し）。読めない・見つからないなら (null, null)（読み込みの段が誤りを言う）。</summary>
    private static (string? Text, string? File) ManifestOf(string root, string target)
    {
        var path = Directory.Exists(target) ? Path.Combine(target, FighterPackage.ManifestName)
            : File.Exists(target) ? target
            : FighterPackage.IsValidId(target) && File.Exists(FighterPackage.ManifestPath(root, target)) ? FighterPackage.ManifestPath(root, target)
            : null;
        if (path is not null && File.Exists(path))
        {
            return (FighterPackage.DecodeText(File.ReadAllBytes(path)), Path.GetFullPath(path));
        }

        try
        {
            return FighterPackage.IsValidId(target) ? (CharacterRoster.BuiltInManifest(target), null) : (null, null);
        }
        catch (ArgumentException)
        {
            return (null, null);
        }
    }

    /// <summary>相手: <c>--vs</c> の組み込みの id、無ければ名簿の並びで最初の別の人（キャラの名前をコードに書かない: CLAUDE.md §1.8）。</summary>
    private static FighterCharacter Opponent(string? vs, FighterCharacter self)
        => vs is null ? CharacterRoster.All.First(o => o.Id != self.Id)
        : CharacterRoster.Find(vs) ?? throw KitException.Usage($"相手 '{vs}' は組み込みの名簿にいません（vgv-fighter list）。", $"Opponent '{vs}' is not a built-in fighter.");

    private static void Techniques(KitReport report, JsonArray steps, FighterCharacter c, BoutSummary bout)
    {
        var table = new JsonObject();
        foreach (var (name, count) in bout.Red.Techniques)
        {
            table[name] = new JsonObject { ["thrown"] = count.Thrown, ["landed"] = count.Landed, ["damage"] = CornerTally.Round(count.Damage) };
            report.Line(string.Create(CultureInfo.InvariantCulture, $"      {name,-16} 出した {count.Thrown,3}  当てた {count.Landed,3}  量 {count.Damage,6:0.0}"));
        }

        var thrown = bout.Red.Techniques.Values.Sum(t => t.Thrown);
        var status = "ok";
        if (bout.Red.Techniques.Count == 0)
        {
            // 武器のボットは技ごとに数えない。当たりの数だけで見る
            status = bout.Red.Hits > 0 ? "ok" : "warn";
        }
        else if (thrown == 0)
        {
            status = "warn";
            report.Warning("techniques", "試合で技を 1 つも出しませんでした（間合いに入れない・教育の値が攻めを止めている）。", "No technique was thrown in the bout.");
        }

        if (bout.Red.Hits == 0)
        {
            status = "warn";
            report.Warning("hits", "試合で 1 つも当たりませんでした（届かない・相手の守り。--vs・--seed を変えて確かめる）。", "No hit landed in the bout (try another --vs or --seed).");
        }

        Step(report, steps, "techniques", status, $"技 {bout.Red.Techniques.Count} 種・出した {thrown}・当てた {bout.Red.Hits}（技ごとの数は拳・蹴りのボットだけ）",
            new JsonObject { ["techniques"] = table, ["hits"] = bout.Red.Hits });
    }

    private static void SelfWeapon(KitReport report, JsonArray steps, KitFighter fighter, BoutSummary bout)
    {
        if (fighter.Character.Weapon is null)
        {
            Step(report, steps, "self-weapon", "skip", "握る武器なし", null);
            return;
        }

        var red = bout.Red;
        var status = red.SelfCells > 0 ? "fail" : red.SelfHits > 0 ? "warn" : "ok";
        var detail = $"自分の武器が自分に当たった {red.SelfHits} 回・削れた自分のセル {red.SelfCells}";
        if (status == "fail")
        {
            report.Error("self-weapon", $"握った武器で自分の体を削りました（{detail}）。教育の weaponBot（型の差分・間合い）を見直してください。",
                "The fighter cut its own body with its weapon; revisit education.weaponBot.", fighter.Directory, "education.weaponBot");
        }
        else if (status == "warn")
        {
            report.Warning("self-weapon", $"握った武器が自分の体に触れました（削れてはいない。{detail}）。", "The weapon touched its own holder without cutting.");
        }

        Step(report, steps, "self-weapon", status, detail, new JsonObject { ["hits"] = red.SelfHits, ["cells"] = red.SelfCells });
    }

    /// <summary>段を回し、試合の中の例外は fail にする（パッケージが試合を壊す）。</summary>
    private static void Guard(KitReport report, JsonArray steps, string name, Action run)
    {
        try
        {
            run();
        }
        catch (Exception e) when (e is not (KitException or OperationCanceledException))
        {
            report.Error(name, $"試合の中で例外: {e.GetType().Name}: {e.Message}", $"Exception during the {name} step: {e.GetType().Name}: {e.Message}");
            Step(report, steps, name, "fail", $"{e.GetType().Name}: {e.Message}", null);
        }
    }

    private static void Step(KitReport report, JsonArray steps, string name, string status, string detail, JsonObject? data)
    {
        var step = new JsonObject { ["name"] = name, ["status"] = status, ["detail"] = detail };
        if (data is not null)
        {
            step["data"] = data;
        }

        steps.Add(step);
        Progress.Value?.Invoke($"{name}: {status}");
        report.Line($"  {status.ToUpperInvariant(),-4} {name}: {detail}");
    }

    private static int Finish(KitReport report, JsonArray steps, KitFighter? fighter, KitArgs args)
    {
        // 試合由来の段は、S4 の spar と同じ条件で再現できる。
        if (FighterPackage.IsValidId((string?)report.Result["target"] ?? "") && report.Result["bout"] is not null && report.Result["opponent"] is { } opponent && args.Float("seconds", args.Has("quick") ? 4f : 8f, 1f, 600f) <= 300f)
        {
            foreach (var step in steps.OfType<JsonObject>().Where(s => (string?)s["name"] is "bout" or "techniques" or "self-weapon" or "determinism"))
            {
                step["scene"] = new JsonObject
                {
                    ["type"] = "spar", ["red"] = (string?)report.Result["target"], ["blue"] = (string?)opponent,
                    ["seed"] = args.Int("seed", 1), ["seconds"] = args.Float("seconds", args.Has("quick") ? 4f : 8f, 1f, 600f),
                };
            }
        }

        var failed = steps.Any(s => (string?)s!["status"] == "fail") || report.ErrorCount > 0;
        report.Result["passed"] = !failed;
        McpExecution.Check();
        var folder = args.Get("report") is { } explicitFolder ? Path.GetFullPath(explicitFolder)
            : fighter is { Source: "user", Directory: { } dir } ? Path.Combine(dir, FighterPackage.CardFolder)
            : null;
        if (folder is not null && !Kit.IsInside(folder, AppContext.BaseDirectory)) // 組み込みは Source が builtin なので書かない。--report は先に確かめた
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "check.json"), KitReport.ToJson(report.Result) + "\n", new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(folder, "check.md"), Markdown(report.Result, steps), new UTF8Encoding(false));
            report.Result["report"] = new JsonObject { ["json"] = Path.Combine(folder, "check.json"), ["markdown"] = Path.Combine(folder, "check.md") };
            report.Line($"報告: {Path.Combine(folder, "check.md")}");
        }

        report.Line(failed ? "不合格" : "合格");
        return failed ? ExitCodes.CheckFailed : ExitCodes.Ok;
    }

    private static string Markdown(JsonObject result, JsonArray steps)
    {
        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"# check {result["target"]}");
        sb.AppendLine();
        sb.AppendLine(CultureInfo.InvariantCulture, $"- 結果: {((bool?)result["passed"] == true ? "合格" : "不合格")}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"- 版: {Kit.Versions().ToJsonString()}");
        if (result["opponent"] is { } opponent)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"- 相手: {opponent}");
        }

        sb.AppendLine();
        sb.AppendLine("| 段 | 結果 | 中身 |");
        sb.AppendLine("|---|---|---|");
        foreach (var s in steps)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"| {s!["name"]} | {s["status"]} | {((string?)s["detail"] ?? "").Replace("|", "／", StringComparison.Ordinal)} |");
        }

        if (result["steps"] is JsonArray all && all.FirstOrDefault(s => (string?)s!["name"] == "techniques")?["data"]?["techniques"] is JsonObject table && table.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("| 技 | 出した | 当てた | 量 |");
            sb.AppendLine("|---|---|---|---|");
            foreach (var (name, t) in table)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"| {name} | {t!["thrown"]} | {t["landed"]} | {t["damage"]} |");
            }
        }

        return sb.ToString();
    }
}
