using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using MiniRing.Diagnostics;

namespace MiniRing.FighterKit;

/// <summary>
/// <c>debug</c>: 試合を変えない調べ道具（docs/FIGHTER_KIT.md §5.4）。<c>bout</c> と同じ試合（同じ組み立て・同じ刻み）なので、<c>bout</c> の時刻をそのまま見られる。
/// <list type="bullet">
/// <item><c>bottrace</c>: 1 人のボットが毎歩なぜそう選んだか（間合い・危険度・選択と重み・相手の読み）。<c>&lt;out&gt;.bottrace.jsonl</c> と <c>.txt</c>。</item>
/// <item><c>hitlog</c>: 全ての打撃・接触・骨折・倒れの年表（速さ・エネルギー・圧力・削れた材質）。<c>&lt;out&gt;.hits.csv</c> と <c>.txt</c>。</item>
/// <item><c>tools</c>: このビルドで使える道具と、開発用（リポジトリの対戦場だけ）の道具の一覧。</item>
/// </list>
/// 時刻は試合の 1/60 s 刻み（<see cref="KitBout.StepDt"/>）。
/// </summary>
internal static class DebugCommand
{
    /// <summary>開発用（このビルドに無い）の道具と、無い理由。</summary>
    internal static readonly (string Name, string Reason)[] DevOnly =
    [
        ("motioncard", "動きの 3 面の絵（絵は開発用の Python の道具 tools/motioncard.py で描く）"),
        ("motionaudit", "動きの引っかかりの一覧（開発用の対戦場の道具）"),
        ("balance", "立つ・歩く体の力の釣り合い（開発用の対戦場の道具と tools/balancecard.py）"),
        ("statedump", "試合の状態の全部の値（開発用の対戦場の道具と tools/statediff.py）"),
        ("video", "試合の動画（GPU の描画と ffmpeg、開発用の対戦場の video）"),
        ("attacklab / drill", "技ごとのドリル（開発用の対戦場。check の技の数がその代わりの要約）"),
    ];

    public static int Run(KitArgs args, KitReport report)
    {
        var sub = args.Need(0, "debug の種類（bottrace・hitlog・tools）", "a debug tool (bottrace, hitlog, tools)");
        return sub switch
        {
            "tools" => Tools(args, report),
            "bottrace" => BotTrace(args, report),
            "hitlog" => HitLogTool(args, report),
            _ => throw KitException.Usage($"debug の種類 '{sub}' は知りません（bottrace・hitlog・tools）。", $"Unknown debug tool '{sub}' (bottrace, hitlog, tools)."),
        };
    }

    private static int Tools(KitArgs args, KitReport report)
    {
        args.Allow(1);
        report.Result["available"] = new JsonArray("bottrace", "hitlog");
        var dev = new JsonArray();
        report.Line("このビルドで使える: debug bottrace・debug hitlog（bout と同じ試合）");
        report.Line("開発用（リポジトリの対戦場 miniring-arena だけ。リリースには無い）:");
        foreach (var (name, reason) in DevOnly)
        {
            dev.Add(new JsonObject { ["name"] = name, ["reason"] = reason });
            report.Line($"  {name}: {reason}");
        }

        report.Result["devOnly"] = dev;
        return ExitCodes.Ok;
    }

    private static (KitFighter Red, KitFighter Blue, int Seed, float Seconds, float From, float To, string Out) Common(KitArgs args, string tool)
    {
        var root = Kit.Root(args);
        var red = Kit.Find(root, args.Get("red") ?? throw KitException.Usage("--red <id|パス> を書いてください。", "Missing --red <id|path>."));
        var blue = Kit.Find(root, args.Get("blue") ?? throw KitException.Usage("--blue <id|パス> を書いてください。", "Missing --blue <id|path>."));
        var seconds = args.Float("seconds", 12f, 0.1f, 900f);
        var from = args.Float("from", 0f, 0f, 900f);
        var to = args.Float("to", float.MaxValue, 0f, float.MaxValue);
        var output = args.Get("out") ?? Path.Combine(Directory.GetCurrentDirectory(), $"{red.Character.Id}_vs_{blue.Character.Id}_{tool}");
        if (Kit.IsInside(output, AppContext.BaseDirectory))
        {
            throw KitException.Usage($"--out {output} はインストールのフォルダの中です。別の場所にしてください。", $"--out {output} is inside the install folder; choose another place.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        return (red, blue, args.Int("seed", 1), seconds, from, to, Path.GetFullPath(output));
    }

    private static string Who(KitArgs args)
    {
        var who = args.Get("who") ?? "red";
        return who is "red" or "blue" or "both" ? who : throw KitException.Usage($"--who は red・blue（hitlog は both も）にしてください（{who}）。", $"--who must be red or blue (hitlog: also both) ({who}).");
    }

    private static int BotTrace(KitArgs args, KitReport report)
    {
        args.Allow(1, "red", "blue", "who", "seed", "seconds", "from", "to", "out");
        var (red, blue, seed, seconds, from, to, output) = Common(args, "bottrace");
        var who = Who(args);
        if (who == "both")
        {
            throw KitException.Usage("bottrace は 1 人ずつです（--who red か blue）。", "bottrace looks at one side at a time (--who red|blue).");
        }

        var asBlue = who == "blue";
        var recorder = new BotTraceReport.Recorder();
        Run(red, blue, seed, seconds, onStart: null, beforeStep: (game, t) =>
        {
            BotTraceReport.Attach(game, asBlue, recorder);
            recorder.Now = t;
        }, observe: null);
        var steps = recorder.Steps.Where(s => s.Time >= from && s.Time <= to).ToList();
        var choices = recorder.Choices.Where(c => c.Time >= from && c.Time <= to).ToList();
        var title = string.Create(CultureInfo.InvariantCulture,
            $"bottrace: {red.Character.Id} 対 {blue.Character.Id}（{(asBlue ? "青" : "赤")}のボットを見る）、種 {seed}、{seconds:0.#} 秒、body {Fighter.BodyVersion} logic {Bots.BoxerBot.LogicVersion}");
        BotTraceReport.WriteJsonl(output + ".bottrace.jsonl", steps, choices);
        var summary = BotTraceReport.Summarize(steps, choices, title, from, to);
        File.WriteAllText(output + ".bottrace.txt", summary, new UTF8Encoding(false));
        report.Line(summary);
        if (steps.Count == 0)
        {
            report.Warning("no-bot", "記録が空です。この側は拳・蹴りのボットではない（武器・爪のボットは判断を記録しない）か、区間が試合の外です。",
                "Nothing recorded: this side is not a fist/kick bot (weapon and claw bots are not traced) or the time window is outside the bout.");
        }

        report.Result["jsonl"] = output + ".bottrace.jsonl";
        report.Result["summary"] = output + ".bottrace.txt";
        report.Result["steps"] = steps.Count;
        report.Result["choices"] = choices.Count;
        report.Result["choiceCounts"] = Counts(choices.GroupBy(c => c.Kind).Select(g => (g.Key, g.Count())));
        report.Line($"書いた: {output}.bottrace.jsonl / .txt");
        return ExitCodes.Ok;
    }

    private static int HitLogTool(KitArgs args, KitReport report)
    {
        args.Allow(1, "red", "blue", "who", "seed", "seconds", "from", "to", "out", "kinds");
        var (red, blue, seed, seconds, from, to, output) = Common(args, "hitlog");
        var who = args.Get("who") ?? "both";
        if (who is not ("red" or "blue" or "both"))
        {
            throw KitException.Usage($"--who は red・blue・both にしてください（{who}）。", $"--who must be red, blue or both ({who}).");
        }

        var kinds = args.Get("kinds")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? HitLogReport.DefaultKinds;
        var unknown = kinds.Where(k => k is not ("hits" or "cuts" or "touches" or "bones" or "ko")).ToList();
        if (unknown.Count > 0)
        {
            throw KitException.Usage($"--kinds の '{string.Join(",", unknown)}' は知りません（hits,cuts,touches,bones,ko）。", "--kinds accepts hits,cuts,touches,bones,ko.");
        }

        HitLog? log = null;
        Run(red, blue, seed, seconds, onStart: game => log = new HitLog(game), beforeStep: null, observe: (_, t) => log!.Record(t));
        var events = HitLogReport.Filter(log!.Events, from, to, kinds, who);
        var title = string.Create(CultureInfo.InvariantCulture,
            $"hitlog: {red.Character.Id}（red）対 {blue.Character.Id}（blue）、種 {seed}、{seconds:0.#} 秒、body {Fighter.BodyVersion} logic {Bots.BoxerBot.LogicVersion}");
        File.WriteAllText(output + ".hits.csv", HitLogReport.Csv(events), new UTF8Encoding(false));
        var summary = HitLogReport.Summary(events, title, log.Events);
        File.WriteAllText(output + ".hits.txt", summary, new UTF8Encoding(false));
        report.Line(summary);
        report.Result["csv"] = output + ".hits.csv";
        report.Result["summary"] = output + ".hits.txt";
        report.Result["events"] = events.Count;
        report.Result["eventCounts"] = Counts(events.GroupBy(e => $"{e.Kind}:{(e.Attacker.Length > 0 ? e.Attacker : "-")}").Select(g => (g.Key, g.Count())));
        report.Line($"書いた: {output}.hits.csv / .txt（{events.Count} 行）");
        return ExitCodes.Ok;
    }

    private static void Run(KitFighter red, KitFighter blue, int seed, float seconds, Action<BoxingGame>? onStart, Action<BoxingGame, float>? beforeStep, Action<BoxingGame, float>? observe)
    {
        try
        {
            _ = KitBout.Run(red.Character, blue.Character, seed, seconds, observe, beforeStep, onStart);
        }
        catch (Exception e) when (e is not KitException)
        {
            throw new KitException(ExitCodes.CheckFailed, "bout", $"試合の中で例外: {e.GetType().Name}: {e.Message}", $"Exception during the bout: {e.GetType().Name}: {e.Message}");
        }
    }

    private static JsonObject Counts(IEnumerable<(string Key, int Count)> counts)
    {
        var result = new JsonObject();
        foreach (var (key, count) in counts.OrderBy(c => c.Key, StringComparer.Ordinal))
        {
            result[key] = count;
        }

        return result;
    }
}
