using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Materials;
using MiniRing.Training;

namespace MiniRing.FighterKit;

/// <summary>
/// <c>train &lt;id&gt; --drill bag|mitts [--steps] [--evals] [--heldout] [--seconds] [--seed] [--dry-run]</c>: サンドバッグ・ミットの練習で、自分のパッケージの教育を育てる
/// （docs/FIGHTER_KIT.md §5.5）。練習そのものは対戦場の <c>trainlab</c> と同じ（<see cref="BagTraining"/>・<see cref="MittTraining"/>。既定の一歩の数・種の数・秒も同じ）。
/// <list type="bullet">
/// <item>一歩ごとに新しい種で前後を測って採り、採った一歩を使わなかった種で比べ直す。書くのは、使わなかった種でも良かった一歩だけ（採った順に重ねる）。</item>
/// <item>書く所は目録の <c>education.style</c>（相手を決めない教育）だけ。体・材料・威力の倍率には触れない（CLAUDE.md §1.8: 教育は入力の側だけ）。値の範囲は練習と同じ関数で収める。</item>
/// <item>目録の <c>record</c> に 1 件足す（<c>kind: "train"</c>・練習の引数・種・変わった値の前後・使わなかった種での前後の量・版）。日時は書かない（同じ引数・同じ版なら同じファイル）。</item>
/// <item>書く前の目録を <c>card/train-backup.json</c> に写す（<c>card/</c> はハッシュに入らない）。一時のフォルダで読み込みと「読み直したスタイル = 練習の後」を確かめてから置き換える。</item>
/// <item>使わなかった種ではっきり悪くなった量があれば書かない（終わりの番号 1）。<c>--dry-run</c> は練習して差分を出すだけで書かない。</item>
/// <item>組み込みのファイター（読むだけ）と、武器を握るファイター（袋とミットは拳の練習）は断る（終わりの番号 2）。</item>
/// </list>
/// </summary>
internal static class TrainCommand
{
    public static readonly string[] Drills = ["bag", "mitts"];

    /// <summary>練習の既定（対戦場の trainlab と同じ: docs/plans/BOXER_TRAINING_PLAN.md）。</summary>
    private sealed record Defaults(int Steps, int Evals, int HeldOut, float Seconds);

    private static Defaults DefaultsOf(string drill) => drill == "mitts" ? new(24, 12, 24, 12f) : new(12, 8, 16, 15f);

    public static int Run(KitArgs args, KitReport report)
    {
        args.Allow(1, "drill", "steps", "evals", "heldout", "seconds", "seed", "dry-run");
        var id = args.Need(0, "練習させる自分のパッケージの id", "the id of your own package to train");
        var drill = args.Get("drill") ?? throw KitException.Usage($"--drill {string.Join("|", Drills)} を書いてください。", $"Missing --drill {string.Join("|", Drills)}.");
        if (!Drills.Contains(drill))
        {
            throw KitException.Usage($"--drill '{drill}' は知りません（{string.Join("|", Drills)}）。", $"Unknown --drill '{drill}' ({string.Join("|", Drills)}).");
        }

        var d = DefaultsOf(drill);
        var steps = args.Int("steps", d.Steps, 1, 200);
        var evals = args.Int("evals", d.Evals, 2, 64);
        var heldOut = args.Int("heldout", d.HeldOut, 2, 64);
        var seconds = args.Float("seconds", d.Seconds, 2f, 60f);
        var seed = args.Int("seed", 1, 1, 20_000); // 種は seed × 100000 から数える（int に収まる範囲。0 だと一歩の種と使わなかった種が重なりうる）
        var dryRun = args.Has("dry-run");
        var root = Kit.Root(args);
        if (CharacterRoster.Find(id) is not null)
        {
            throw KitException.Usage($"'{id}' は組み込みのファイターです（読むだけ）。vgv-fighter new <自分の id> --from {id} で写してから練習させてください。",
                $"'{id}' is built in (read-only); copy it with 'vgv-fighter new <your-id> --from {id}' first.");
        }

        if (!Kit.UserIds(root).Contains(id))
        {
            throw KitException.Usage($"自分のパッケージ '{id}' が {root} にありません。", $"Your package '{id}' is not in {root}.");
        }

        var fighter = Kit.Find(root, FighterPackage.DirectoryOf(root, id)); // id を今のフォルダのパスと取り違えない
        var character = fighter.Character;
        if (character.Weapon is { } weapon)
        {
            throw KitException.Usage($"'{id}' は武器（{CharacterFile.WeaponName(weapon)}）を握ります。袋とミットは拳の練習なので、武器のファイターは練習できません（教育の weaponBot を手で直してください）。",
                $"'{id}' holds a weapon ({CharacterFile.WeaponName(weapon)}); bag and mitts train fists only. Edit education.weaponBot by hand.");
        }

        var directory = fighter.Directory!;
        var manifestPath = FighterPackage.ManifestPath(root, id);
        _ = ParseManifest(File.ReadAllBytes(manifestPath), manifestPath); // 長い練習の前に、目録が書き戻せる形かを確かめる

        var style = character.Style;
        var body = character.Build;
        void Progress(string line)
        {
            McpExecution.Report(line);
            Console.Error.WriteLine(line);
        }
        var outcome = drill == "mitts"
            ? MittTraining.Outcome(MittTraining.Train(style, body, steps, evals, heldOut, seconds, seed, Progress), body)
            : BagTraining.Outcome(BagTraining.Train(style, body, steps, evals, heldOut, seconds, seed, Progress), body);

        var entry = RecordEntry(drill, seed, steps, evals, heldOut, seconds, outcome);
        var delta = TrainingEducation.Delta(outcome.Changes);
        report.Result["fighter"] = fighter.Describe();
        report.Result["drill"] = drill;
        report.Result["educationDelta"] = delta.DeepClone();
        report.Result["record"] = entry.DeepClone();
        report.Result["dryRun"] = dryRun;
        report.Line(string.Create(CultureInfo.InvariantCulture,
            $"練習 {drill}: 一歩 {outcome.Steps}・採った {outcome.Accepted}・使わなかった種でも良かった {outcome.Held}（使わなかった種 {heldOut} 個）"));
        foreach (var c in outcome.Changes)
        {
            report.Line(string.Create(CultureInfo.InvariantCulture, $"  {Key(c)}: {c.Before:0.####} → {c.After:0.####}"));
        }

        foreach (var m in outcome.Measures)
        {
            report.Line(string.Create(CultureInfo.InvariantCulture,
                $"  {m.Name}{(m.Part is null ? "" : $"[{m.Part}]")}: {m.Result.MeanB:0.###} → {m.Result.MeanA:0.###} {m.Unit}（差 {m.Result.MeanDiff:+0.###;-0.###}、95% 区間 {m.Result.CiLow:0.###}〜{m.Result.CiHigh:0.###}）"));
        }

        if (outcome.Changes.Count == 0)
        {
            report.Warning("train-nothing-held", "使わなかった種でも良かった一歩がありませんでした。教育は変わりません（記録だけ足します）。--steps を増やすか別の --seed で。",
                "No step held up on the held-out seeds; education is unchanged (only the record entry is added). Try more --steps or another --seed.");
        }

        if (outcome.Regressed)
        {
            throw new KitException(ExitCodes.CheckFailed, "train-regressed",
                "持ちこたえた一歩を重ねたら、使わなかった種ではっきり悪くなった量がありました。書きません（--seed か --steps を変えて）。",
                "The held steps combined are clearly worse on the held-out seeds; nothing was written (try another --seed or --steps).", manifestPath, "education.style");
        }

        if (dryRun)
        {
            report.Line("--dry-run: 何も書いていません。");
            return ExitCodes.Ok;
        }

        McpExecution.Check();
        var hash = Save(root, id, outcome, entry);
        report.Result["manifest"] = manifestPath;
        report.Result["backup"] = Path.Combine(directory, "card", "train-backup.json");
        report.Result["hash"] = hash;
        report.Line($"書いた: {manifestPath}（education.style と record。前の目録は card/train-backup.json、ハッシュ {hash}）");
        report.Line($"次: vgv-fighter check {id}、vgv-fighter bout --red {id} --blue <相手>");
        return ExitCodes.Ok;
    }

    /// <summary>差分の鍵: <c>Punches.Cross.StepIn</c>・<c>Defenses.Slip.Duration</c>・<c>AttackRange</c>。</summary>
    internal static string Key(TrainingChange c)
        => c.Part is null ? c.Value : $"{(c.Side == TrainingChange.Defense ? "Defenses" : "Punches")}.{c.Part}.{c.Value}";

    private static JsonObject ParseManifest(byte[] bytes, string path)
    {
        try
        {
            // 読み込みと同じく注釈・末尾のカンマを許す（書き戻すと注釈は消える。元は card/train-backup.json に残る）
            return JsonNode.Parse(FighterPackage.DecodeText(bytes), documentOptions: new System.Text.Json.JsonDocumentOptions
            {
                CommentHandling = System.Text.Json.JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
            }) as JsonObject ?? throw new KitException(ExitCodes.CheckFailed, "schema", "目録がオブジェクトではありません。", "The manifest is not a JSON object.", path);
        }
        catch (System.Text.Json.JsonException e)
        {
            throw new KitException(ExitCodes.CheckFailed, "schema", $"目録の JSON が読めません: {e.Message}", $"The manifest is not valid JSON: {e.Message}", path);
        }
    }

    /// <summary>記録の 1 件（日時なし: 同じ引数・同じ版なら同じ中身）。</summary>
    internal static JsonObject RecordEntry(string drill, int seed, int steps, int evals, int heldOut, float seconds, TrainingOutcome outcome)
    {
        static double R(double v) => Math.Round(v, 6);
        return new JsonObject
        {
            ["kind"] = "train",
            ["drill"] = drill,
            ["seed"] = seed,
            ["steps"] = steps,
            ["evals"] = evals,
            ["seconds"] = seconds,
            ["stepSeedBase"] = (seed * 100_000) + (drill == "mitts" ? 50_000 : 0), // 一歩 i の種は stepSeedBase + i × evals から evals 個
            ["heldOutSeeds"] = new JsonArray([.. outcome.HeldOut.Select(s => (JsonNode)s)]),
            ["accepted"] = outcome.Accepted,
            ["held"] = outcome.Held,
            ["changes"] = new JsonArray([.. outcome.Changes.Select(c => (JsonNode)new JsonObject
            {
                ["key"] = Key(c),
                ["from"] = c.Before,
                ["to"] = c.After,
            })]),
            ["measures"] = new JsonArray([.. outcome.Measures.Select(m => (JsonNode)new JsonObject
            {
                ["name"] = m.Name,
                ["part"] = m.Part,
                ["unit"] = m.Unit,
                ["before"] = R(m.Result.MeanB),
                ["after"] = R(m.Result.MeanA),
                ["diff"] = R(m.Result.MeanDiff),
                ["ciLow"] = R(m.Result.CiLow),
                ["ciHigh"] = R(m.Result.CiHigh),
                ["n"] = m.Result.N,
            })]),
            ["kit"] = Kit.KitVersion,
            ["body"] = Fighter.BodyVersion,
            ["material"] = MaterialTable.Version,
            ["logic"] = BoxerBot.LogicVersion,
        };
    }

    /// <summary>目録に差分と記録を重ねた新しい物（元は変えない）。</summary>
    internal static JsonObject Updated(JsonObject manifest, JsonObject delta, JsonObject entry)
    {
        var result = (JsonObject)manifest.DeepClone();
        var education = result["education"] as JsonObject ?? new JsonObject();
        var styleLayer = education["style"] as JsonObject ?? new JsonObject();
        education["style"] = TrainingEducation.Merge(styleLayer, delta);
        result["education"] = education.DeepClone();
        var record = result["record"] as JsonArray ?? new JsonArray();
        record.Add(entry.DeepClone());
        result["record"] = record.DeepClone();
        return result;
    }

    /// <summary>
    /// 練習の結果を自分のパッケージ <paramref name="id"/> に書く: 目録の <c>education.style</c> に差分を重ね、<c>record</c> に <paramref name="entry"/> を足し、
    /// 元の目録を <c>card/train-backup.json</c> に写す。読み直したスタイルが <see cref="TrainingOutcome.Kept"/> と同じでなければ書かない。新しいハッシュを返す。
    /// </summary>
    internal static string? Save(string root, string id, TrainingOutcome outcome, JsonObject entry)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        ArgumentNullException.ThrowIfNull(entry);
        var manifestPath = FighterPackage.ManifestPath(root, id);
        var originalBytes = File.ReadAllBytes(manifestPath);
        var updated = Updated(ParseManifest(originalBytes, manifestPath), TrainingEducation.Delta(outcome.Changes), entry);
        return Write(root, id, FighterPackage.DirectoryOf(root, id), originalBytes, updated, outcome.Kept);
    }

    /// <summary>一時のフォルダへパッケージを写し、目録を書き、読み込みと読み直したスタイルを確かめてから置き換える。新しいハッシュを返す。</summary>
    private static string? Write(string root, string id, string directory, byte[] originalBytes, JsonObject updated, BotStyle expected)
    {
        var staging = Path.Combine(root, $".train-{id}");
        if (Directory.Exists(staging))
        {
            Directory.Delete(staging, recursive: true);
        }

        var stagedPackage = Path.Combine(staging, id);
        try
        {
            Copy(directory, stagedPackage);
            var stagedManifest = Path.Combine(stagedPackage, FighterPackage.ManifestName);
            Directory.CreateDirectory(Path.Combine(stagedPackage, "card"));
            File.WriteAllBytes(Path.Combine(stagedPackage, "card", "train-backup.json"), originalBytes);
            File.WriteAllText(stagedManifest, KitReport.ToJson(updated) + "\n", new UTF8Encoding(false));
            FighterCharacter loaded;
            try
            {
                loaded = CharacterRoster.LoadFile(stagedPackage, [.. Kit.UserIds(root).Where(u => u != id)]);
            }
            catch (Exception e) when (e is InvalidDataException or ArgumentException or IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                throw new KitException(ExitCodes.CheckFailed, "load", $"練習の後の目録が読めません（書いていません）: {e.Message}", "The trained manifest does not load; nothing was written.", stagedManifest, Kit.LoadErrorField(e.Message));
            }

            if (loaded.Style.ToJson() != expected.ToJson())
            {
                throw new KitException(ExitCodes.CheckFailed, "train-roundtrip", "読み直したスタイルが練習の後のスタイルと違います（書いていません）。",
                    "The re-loaded style differs from the trained style; nothing was written.", stagedManifest, "education.style");
            }

            McpExecution.Check();
            Kit.Place(stagedPackage, root, id, force: true);
            return loaded.PackageHash;
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }
        }
    }

    private static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from))
        {
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        }

        foreach (var sub in Directory.GetDirectories(from))
        {
            Copy(sub, Path.Combine(to, Path.GetFileName(sub)));
        }
    }
}
