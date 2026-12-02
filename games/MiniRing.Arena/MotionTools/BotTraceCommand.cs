using System.Globalization;
using System.Text;
using System.Text.Json;
using MiniRing.Bots;
using MiniRing.Replay;

namespace MiniRing.Arena.MotionTools;

/// <summary>
/// bottrace（docs/BOT_TRACE.md）: 試合を回して、1 人のボット（<see cref="BoxerBot"/>）が「なぜそう選んだか」を 1 歩ごとに記録する。
/// 歩ごとの判断の材料（間合い・目指す間合い・休む度合い・危険度・開き・戦略・相手の読み）と、乱数で選んだ所（候補と重み・引いた乱数・結果）を
/// <c>.bottrace.jsonl</c> に、要約を <c>.bottrace.txt</c> に書く（絵は tools/bottrace.py）。試合は <c>balance --scene bout</c>・<c>motionaudit</c> と同じ作りなので、
/// 同じ種・引数なら同じ試合。記録は読むだけで、ボットの判断も乱数も変わらない（BotTraceTests）。
/// </summary>
internal static class BotTraceCommand
{
    private const float Dt = 1f / 240f;

    public static readonly string[] OptionNames = ["red", "blue", "who", "seed", "seconds", "replay", "from", "to", "out"];

    public static int Run(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        var seed = o.Int("seed", 1);
        var replayPath = o.Get("replay");
        var scene = replayPath is not null ? "replay" : "bout";
        var seconds = o.Float("seconds", replayPath is not null ? float.MaxValue : 12f, min: 0.1f);
        var asBlue = o.Get("who") == "blue";
        var recorder = new Recorder();
        string label;
        if (replayPath is not null)
        {
            using var player = new ReplayPlayer(ReplayFile.Read(replayPath));
            label = $"replay {Path.GetFileName(replayPath)}";
            while (!player.Finished && player.Time < seconds)
            {
                Attach(player.Game, asBlue, recorder);
                recorder.Now = player.Time + Dt;
                player.StepOnce();
            }

            if (player.FirstDivergence is { } step)
            {
                Console.WriteLine($"注意: 記録と今のビルドが {step} 歩目でずれた（別の版で撮った記録）。判断は今のビルドのもの。");
            }

            seconds = player.Time;
        }
        else
        {
            var red = BotCatalog.Style(o.Get("red") ?? "champion");
            var corners = (BotCatalog.Corners(o.Get("blue") ?? "swarmer") with { RedBotStyle = red }).StartingAtCorners();
            label = $"bout {red.Name} vs {o.Get("blue") ?? "swarmer"}";
            using var game = new BoxingGame(seed: seed, corners: corners);
            var steps = (int)MathF.Round(seconds / Dt);
            for (var i = 0; i < steps; i++)
            {
                Attach(game, asBlue, recorder);
                recorder.Now = (i + 1) * Dt;
                game.Step(default, Dt);
            }
        }

        var from = o.Float("from", 0f);
        var to = o.Float("to", float.MaxValue);
        var output = o.Get("out") ?? Path.Combine("media_tmp", "bottrace", $"{scene}_{(asBlue ? "blue" : "red")}");
        output = output.EndsWith(".bottrace", StringComparison.OrdinalIgnoreCase) ? output[..^".bottrace".Length] : output;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        var command = "bottrace " + string.Join(' ', Environment.GetCommandLineArgs().Skip(1).SkipWhile(a => a != "bottrace").Skip(1));
        var title = $"bottrace: {label}（{(asBlue ? "青" : "赤")}のボットを見る）、種 {seed}、physics {Fighter.PhysicsVersion} logic {BoxerBot.LogicVersion}\n{command}";
        var steps2 = recorder.Steps.Where(s => s.Time >= from && s.Time <= to).ToList();
        var choices = recorder.Choices.Where(c => c.Time >= from && c.Time <= to).ToList();
        WriteJsonl(output + ".bottrace.jsonl", steps2, choices);
        var summary = Summarize(steps2, choices, title, from, to);
        File.WriteAllText(output + ".bottrace.txt", summary, Encoding.UTF8);
        Console.WriteLine(summary);
        Console.WriteLine($"書いた: {output}.bottrace.jsonl / .txt");
        Console.WriteLine(NextSteps(o, scene, output, steps2, choices, from, to));
        return 0;
    }

    /// <summary>その側のボット（地面の追い打ちなどで包まれていても中身の <see cref="BoxerBot"/>）。ボットでなければ null。</summary>
    internal static BoxerBot? BotOf(IFighterControl? control)
    {
        while (control is GroundStriker striker)
        {
            control = striker.Inner;
        }

        return control as BoxerBot;
    }

    /// <summary>その側のボットに記録を付ける（ラウンドの作り直しでボットが変わっても付け直す）。</summary>
    private static void Attach(BoxingGame game, bool asBlue, IBotTraceSink sink)
    {
        if (BotOf(asBlue ? game.CpuControl : game.PlayerControl) is { Trace: null } bot)
        {
            bot.Trace = sink;
        }
    }

    /// <summary>
    /// 記録を試合の時刻（その歩の終わり、balance・motionaudit・hitlog と同じ）で受け取る。ボットの中の時計（読まれた dt の和）は、
    /// ダウンの数え・休み・ラウンドの作り直し（ボットが作り直される）で試合の時刻とずれるので使わない。
    /// </summary>
    private sealed class Recorder : IBotTraceSink
    {
        public float Now { get; set; }

        public List<BotTraceStep> Steps { get; } = [];

        public List<BotTraceChoice> Choices { get; } = [];

        public void Step(in BotTraceStep step) => Steps.Add(step with { Time = Now });

        public void Choice(in BotTraceChoice choice) => Choices.Add(choice with { Time = Now });
    }

    private static float Finite(float v) => float.IsFinite(v) ? v : 0f;

    private static void Num(Utf8JsonWriter json, string name, float v)
    {
        if (float.IsFinite(v))
        {
            json.WriteNumber(name, v);
        }
        else
        {
            json.WriteNull(name);
        }
    }

    private static void WriteJsonl(string path, List<BotTraceStep> steps, List<BotTraceChoice> choices)
    {
        // 時刻の順に、歩とその歩の中の選択を並べる（選択は Read の中で起きるので、その歩の記録の直前に来る）。
        using var stream = File.Create(path);
        var ci = 0;
        foreach (var s in steps)
        {
            while (ci < choices.Count && choices[ci].Time <= s.Time)
            {
                Line(stream, w => WriteChoice(w, choices[ci]));
                ci++;
            }

            Line(stream, w => WriteStep(w, s));
        }

        for (; ci < choices.Count; ci++)
        {
            var c = choices[ci];
            Line(stream, w => WriteChoice(w, c));
        }
    }

    private static void Line(Stream stream, Action<Utf8JsonWriter> write)
    {
        using (var json = new Utf8JsonWriter(stream))
        {
            write(json);
        }

        stream.WriteByte((byte)'\n');
    }

    private static void WriteStep(Utf8JsonWriter json, BotTraceStep s)
    {
        json.WriteStartObject();
        json.WriteString("type", "step");
        json.WriteNumber("i", s.Index);
        json.WriteNumber("t", s.Time);
        Num(json, "dist", s.Distance);
        Num(json, "reach", s.Reach);
        Num(json, "distR", s.Reach > 1e-6f ? s.Distance / s.Reach : float.NaN);
        Num(json, "desired", s.Desired);
        Num(json, "rest", s.RestNeed);
        Num(json, "danger", s.Danger);
        Num(json, "opening", s.Opening);
        if (s.Plan is { } p)
        {
            json.WriteStartObject("plan");
            Num(json, "distance", p.Distance);
            Num(json, "tempo", p.Tempo);
            Num(json, "merit", p.Merit);
            Num(json, "threat", p.Threat);
            Num(json, "urgency", p.Urgency);
            json.WriteEndObject();
        }
        else
        {
            json.WriteNull("plan");
        }

        json.WriteBoolean("defending", s.Defending);
        json.WriteBoolean("attacking", s.Attacking);
        json.WriteBoolean("wantAttack", s.WantAttack);
        json.WriteString("defense", s.Defense.ToString());
        if (s.Combo is { } combo)
        {
            json.WriteString("combo", combo);
            json.WriteNumber("comboStep", s.ComboStep);
        }

        if (s.Kick is { } kick)
        {
            json.WriteString("kick", kick.ToString());
        }

        if (s.Elbow is { } elbow)
        {
            json.WriteString("elbow", elbow.ToString());
        }

        Num(json, "cooldown", s.Cooldown);
        Num(json, "stamina", s.Stamina);
        Num(json, "faint", s.Faintness);
        json.WriteStartObject("forecast");
        Num(json, "likelihood", s.Forecast.Likelihood);
        Num(json, "bodyEvidence", s.Forecast.BodyEvidence);
        json.WriteString("hand", s.Forecast.Hand.ToString());
        json.WriteString("kind", s.Forecast.Kind.ToString());
        json.WriteEndObject();
        json.WriteEndObject();
    }

    private static void WriteChoice(Utf8JsonWriter json, BotTraceChoice c)
    {
        json.WriteStartObject();
        json.WriteString("type", "choice");
        json.WriteString("kind", c.Kind);
        json.WriteNumber("t", c.Time);
        json.WriteString("context", c.Context);
        Num(json, "p", c.Probability);
        Num(json, "draw", c.Draw);
        json.WriteStartArray("candidates");
        foreach (var name in c.Candidates)
        {
            json.WriteStringValue(name);
        }

        json.WriteEndArray();
        json.WriteStartArray("weights");
        foreach (var w in c.Weights)
        {
            json.WriteNumberValue(Finite(w));
        }

        json.WriteEndArray();
        json.WriteString("chosen", c.Chosen);
        Num(json, "likelihood", c.ChosenLikelihood);
        json.WriteEndObject();
    }

    private static string Summarize(List<BotTraceStep> steps, List<BotTraceChoice> choices, string title, float from, float to)
    {
        var c = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine(title);
        sb.AppendLine(string.Create(c, $"区間 {from:0.00}〜{(to == float.MaxValue ? "終わり" : to.ToString("0.00", c))} s、歩 {steps.Count}、選択 {choices.Count}"));
        if (steps.Count == 0)
        {
            sb.AppendLine("（この区間に歩が無い。ボットの側が違うか、時刻の区間が試合の外）");
            return sb.ToString();
        }

        var dist = steps.Select(s => s.Reach > 1e-6f ? s.Distance / s.Reach : float.NaN).ToList();
        var gap = steps.Select((s, i) => dist[i] - s.Desired).Where(float.IsFinite).ToList();
        sb.AppendLine();
        sb.AppendLine("間合い（腕の長さ倍）:");
        sb.AppendLine(string.Create(c, $"  実際の距離  平均 {Mean(dist):0.00}  p95 {P95(dist):0.00}"));
        sb.AppendLine(string.Create(c, $"  目指した距離  平均 {Mean(steps.Select(s => s.Desired).ToList()):0.00}"));
        sb.AppendLine(string.Create(c, $"  実際 − 目指した  平均 {(Mean(gap) >= 0f ? "+" : "")}{Mean(gap):0.00}  |差| p95 {P95(gap.Select(MathF.Abs).ToList()):0.00}（正 = 目指すより遠い）"));
        sb.AppendLine();
        sb.AppendLine("時間の使い方:");
        sb.AppendLine(string.Create(c, $"  守り {Share(steps, s => s.Defending):P0}  攻め {Share(steps, s => s.Attacking):P0}  近づいている {Share(steps, s => s.WantAttack):P0}  蹴り {Share(steps, s => s.Kick is not null):P0}  肘 {Share(steps, s => s.Elbow is not null):P0}"));
        sb.AppendLine(string.Create(c, $"  休む度合い 平均 {Mean(steps.Select(s => s.RestNeed).ToList()):0.00}  危険度 平均 {Mean(steps.Select(s => s.Danger).ToList()):0.00}  開き 平均 {Mean(steps.Select(s => s.Opening).ToList()):0.00}  スタミナ 平均 {Mean(steps.Select(s => s.Stamina).ToList()):0.00}"));
        sb.AppendLine(string.Create(c, $"  相手の読み 確からしさ 平均 {Mean(steps.Select(s => s.Forecast.Likelihood).ToList()):0.00}  最大 {steps.Max(s => s.Forecast.Likelihood):0.00}"));
        sb.AppendLine();
        sb.AppendLine("選択の数（種類 → 結果ごとの回数）:");
        foreach (var group in choices.GroupBy(x => x.Kind).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var outcomes = group.GroupBy(x => x.Chosen).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}");
            sb.AppendLine(string.Create(c, $"  {group.Key,-22} {group.Count(),4}  {string.Join(", ", outcomes)}"));
        }

        sb.AppendLine();
        sb.AppendLine("起きにくかった選択（結果の起きやすさが低い順、上位 8）:");
        foreach (var x in choices.Where(x => float.IsFinite(x.ChosenLikelihood)).OrderBy(x => x.ChosenLikelihood).ThenBy(x => x.Time).Take(8))
        {
            var detail = x.IsWeighted
                ? string.Join(' ', x.Candidates.Zip(x.Weights, (n, w) => $"{n}:{w.ToString("0.###", c)}"))
                : $"p={x.Probability.ToString("0.###", c)} 引いた {x.Draw.ToString("0.###", c)}";
            sb.AppendLine(string.Create(c, $"  {x.Time:0.000} s  {x.Kind}{(x.Context.Length > 0 ? $"[{x.Context}]" : "")} → {x.Chosen}  起きやすさ {x.ChosenLikelihood:0.000}  ({detail})"));
        }

        return sb.ToString();
    }

    private static float Mean(List<float> v) => v.Count == 0 ? 0f : v.Where(float.IsFinite).DefaultIfEmpty(0f).Average();

    private static float P95(List<float> v)
    {
        var sorted = v.Where(float.IsFinite).Order().ToList();
        return sorted.Count == 0 ? 0f : sorted[Math.Min(sorted.Count - 1, (int)(0.95f * sorted.Count))];
    }

    private static float Share(List<BotTraceStep> steps, Func<BotTraceStep, bool> f) => steps.Count == 0 ? 0f : steps.Count(f) / (float)steps.Count;

    /// <summary>次に見るもの: 同じ区間を動きで見る（motioncard・motionaudit）・体の釣り合い（balance）・絵。</summary>
    private static string NextSteps(Options o, string scene, string output, List<BotTraceStep> steps, List<BotTraceChoice> choices, float from, float to)
    {
        var lines = new List<string> { "次に見る（docs/BOT_TRACE.md）:", $"  1 枚の絵（間合い・危険度・選択・相手の読み）: py -3 tools/bottrace.py {output}.bottrace.jsonl" };
        if (steps.Count > 0)
        {
            var lo = MathF.Max(from, steps[0].Time);
            var hi = to == float.MaxValue ? steps[^1].Time : to;
            var name = Path.GetFileName(output);
            foreach (var tool in new[] { "motioncard", "balance" })
            {
                if (DiagnosisLinks.SameMatch(o, scene, tool, lo, hi, (tool == "balance" ? "media_tmp/balance/" : "media_tmp/motion/") + name) is { } same)
                {
                    lines.Add($"  同じ試合を {(tool == "balance" ? "体の釣り合いで" : "動きの絵で")}: {same}");
                }
            }
        }

        lines.Add("  見た目で確かめる（動画）: verify-visual スキル");
        return string.Join(Environment.NewLine, lines);
    }
}
