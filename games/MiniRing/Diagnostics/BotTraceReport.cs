using System.Globalization;
using System.Text;
using System.Text.Json;
using MiniRing.Bots;

namespace MiniRing.Diagnostics;

/// <summary>
/// ボットの判断の記録（docs/BOT_TRACE.md）を集めて書く部分。対戦場の <c>bottrace</c> とファイターキットの <c>debug bottrace</c> が同じ 1 か所を使う。
/// 記録は読むだけで、ボットの判断も乱数も変わらない（BotTraceTests）。
/// </summary>
internal static class BotTraceReport
{
    /// <summary>その側のボット（地面の追い打ち・柔術・武器を落とした後の拳で包まれていても中身の <see cref="BoxerBot"/>）。ボットでなければ null。</summary>
    internal static BoxerBot? BotOf(IFighterControl? control)
    {
        while (true)
        {
            switch (control)
            {
                case GroundStriker striker:
                    control = striker.Inner;
                    continue;
                case JujutsuBot jujutsu:
                    control = jujutsu.Inner;
                    continue;
                default:
                    return control as BoxerBot;
            }
        }
    }

    /// <summary>その側のボットに記録を付ける（ラウンドの作り直しでボットが変わっても付け直す）。</summary>
    internal static void Attach(BoxingGame game, bool asBlue, IBotTraceSink sink)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (BotOf(asBlue ? game.CpuControl : game.PlayerControl) is { Trace: null } bot)
        {
            bot.Trace = sink;
        }
    }

    /// <summary>
    /// 記録を試合の時刻（その歩の終わり、balance・motionaudit・hitlog と同じ）で受け取る。ボットの中の時計（読まれた dt の和）は、
    /// ダウンの数え・休み・ラウンドの作り直し（ボットが作り直される）で試合の時刻とずれるので使わない。
    /// </summary>
    internal sealed class Recorder : IBotTraceSink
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

    /// <summary>歩と選択を時刻の順に 1 行 1 つの JSON で書く（<c>.bottrace.jsonl</c>）。</summary>
    internal static void WriteJsonl(string path, IReadOnlyList<BotTraceStep> steps, IReadOnlyList<BotTraceChoice> choices)
    {
        // 時刻の順に、歩とその歩の中の選択を並べる（選択は Read の中で起きるので、その歩の記録の直前に来る）。
        using var stream = File.Create(path);
        var ci = 0;
        foreach (var s in steps)
        {
            while (ci < choices.Count && choices[ci].Time <= s.Time)
            {
                var c = choices[ci];
                Line(stream, w => WriteChoice(w, c));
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

    /// <summary>要約（間合い・時間の使い方・選択の数・起きにくかった選択）。</summary>
    internal static string Summarize(IReadOnlyList<BotTraceStep> steps, IReadOnlyList<BotTraceChoice> choices, string title, float from, float to)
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

    private static float Share(IReadOnlyList<BotTraceStep> steps, Func<BotTraceStep, bool> f) => steps.Count == 0 ? 0f : steps.Count(f) / (float)steps.Count;
}
