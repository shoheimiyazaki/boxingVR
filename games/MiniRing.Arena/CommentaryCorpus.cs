using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MiniRing.Commentary;

namespace MiniRing.Arena;

/// <summary>
/// オフラインの実況の学習のデータ（docs/plans/OFFLINE_COMMENTARY_PLAN.md §3.2）: LLM の中継（tools/tvshow/prospective/run.js）の呼び出しの記録を、
/// その時刻・その席の <see cref="CommentaryState"/>（実行時の実況が見るのと同じ物）と組にして 1 行ずつ書く。
/// <code>miniring-arena commentarycorpus --dir &lt;札の out&gt; [--vision state|full] [--out corpus.jsonl]</code>
/// 1 行 = 1 回の呼び出し: <c>{"bout","n","t","seat","kind","reply","cost","state"}</c>。声に出た台詞（切れた所まで）は
/// <c>&lt;out&gt;.voiced.jsonl</c> に試合ごとの <c>lines.json</c> から 1 行ずつ。
/// </summary>
internal static partial class CommentaryCorpus
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    [GeneratedRegex(@"いま ([\d.]+) 秒（残り")]
    private static partial Regex NowInPrompt();

    public static int Run(Options o)
    {
        var dir = o.Get("dir") ?? throw new ArgumentException("--dir <札の out（bN.events.json と prospective*/bN/calls.jsonl がある所）> を渡してください。");
        var vision = o.Get("vision") ?? "state";
        var sub = vision switch
        {
            "state" => "prospective-state",
            "full" => "prospective",
            _ => throw new ArgumentException($"--vision は state か full: {vision}"),
        };
        // 先生が Claude 以外（--driver codex）の記録は prospective-state-<モデル> にある（run.js の teacherSuffix）。
        var teacher = o.Get("teacher");
        if (teacher is not null)
        {
            sub += "-" + teacher;
        }

        var output = o.Get("out") ?? Path.Combine(dir, $"corpus-{vision}{(teacher is null ? "" : "-" + teacher)}.jsonl");
        var voicedPath = Path.ChangeExtension(output, null) + ".voiced.jsonl";
        var root = Path.Combine(dir, sub);
        if (!Directory.Exists(root))
        {
            throw new DirectoryNotFoundException($"呼び出しの記録がありません: {root}");
        }

        using var corpus = new StreamWriter(output, append: false);
        using var voiced = new StreamWriter(voicedPath, append: false);
        var (bouts, calls, skipped) = (0, 0, 0);
        foreach (var work in Directory.GetDirectories(root).Order(StringComparer.Ordinal))
        {
            var bout = Path.GetFileName(work);
            var callsPath = Path.Combine(work, "calls.jsonl");
            var events = Path.Combine(dir, $"{bout}.events.json");
            var telemetry = Path.Combine(dir, $"{bout}.telemetry.json");
            if (!File.Exists(callsPath) || !File.Exists(events) || !File.Exists(telemetry))
            {
                Console.Error.WriteLine($"{bout}: 呼び出し・出来事・生の記録のどれかが無いので飛ばします");
                skipped++;
                continue;
            }

            var source = CommentarySource.Read(events, telemetry);
            string? teacherOfBout = null; // 先生の名前（呼び出しの記録の driver/model）。声に出た台詞にも同じ名前を付ける
            var asked = new Dictionary<string, float> { [CommentaryState.Announcer] = -1f, [CommentaryState.Commentator] = -1f };
            foreach (var line in File.ReadLines(callsPath).Where(l => !string.IsNullOrWhiteSpace(l)))
            {
                var call = JsonNode.Parse(line)!.AsObject();
                var seat = (string?)call["seat"] ?? throw new InvalidDataException($"{callsPath}: seat がありません");
                var t = call["t"] is { } tn ? (float)tn : TimeInPrompt((string?)call["prompt"], callsPath);
                var state = CommentaryState.At(source, t, asked[seat], seat);
                asked[seat] = t;
                var row = new JsonObject
                {
                    ["bout"] = bout,
                    ["n"] = call["n"]?.DeepClone(),
                    ["t"] = t,
                    ["seat"] = seat,
                    ["kind"] = call["kind"]?.DeepClone(),
                    ["reply"] = call["reply"]?.DeepClone(),
                    ["cost"] = call["cost"]?.DeepClone(),
                    ["teacher"] = teacherOfBout = $"{(string?)call["driver"]}/{(string?)call["model"]}",
                    ["state"] = JsonSerializer.SerializeToNode(state, JsonOptions),
                };
                corpus.WriteLine(row.ToJsonString(JsonOptions));
                calls++;
            }

            var linesPath = Path.Combine(work, "lines.json");
            if (File.Exists(linesPath))
            {
                foreach (var spoken in JsonNode.Parse(File.ReadAllText(linesPath))!.AsArray())
                {
                    var row = spoken!.DeepClone().AsObject();
                    row["bout"] = bout;
                    row["teacher"] = teacherOfBout;
                    voiced.WriteLine(row.ToJsonString(JsonOptions));
                }
            }

            bouts++;
        }

        Console.WriteLine($"{bouts} 試合・{calls} 回の呼び出し → {output}（声に出た台詞 → {voicedPath}）{(skipped > 0 ? $"。飛ばした試合 {skipped}" : "")}");
        return bouts > 0 ? 0 : 1;
    }

    // 前の記録（呼び出しに t が無い）は、問いの「いま X 秒（残り …）」から読む（0.1 秒に丸めてある。新しい記録は t を持つ）。
    private static float TimeInPrompt(string? prompt, string path)
        => prompt is not null && NowInPrompt().Match(prompt) is { Success: true } m
            ? float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)
            : throw new InvalidDataException($"{path}: 呼び出しの時刻（t か問いの「いま X 秒」）がありません");
}
