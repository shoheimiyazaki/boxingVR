using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using MiniRing.Bots;
using MiniRing.Training;
using Run = MiniRing.Training.BagTraining.Run;

namespace MiniRing.Arena;

/// <summary>
/// 練習（サンドバッグ）の道具 <c>trainlab</c>（docs/plans/BOXER_TRAINING_PLAN.md）。
/// </summary>
internal static class TrainLab
{
    /// <summary>技ごとの表の行（1 セットの結果から）。</summary>
    internal static string Table(BagSetResult set)
    {
        var lines = new List<string>
        {
            "| 技 | 打った | 袋に入った | 当たった割合 | 1 発の平均 [J] | 打った 1 本あたり [J] | 最高 [J] | 1 発の力積 [N·s] | 近づく速さ [m/s] |",
            "|---|---|---|---|---|---|---|---|---|",
        };
        foreach (var technique in set.Thrown.Keys.Union(set.Punches.Where(p => p.Technique is not null).Select(p => p.Technique!.Value)).Order())
        {
            var hits = set.Of(technique).ToList();
            lines.Add(string.Create(CultureInfo.InvariantCulture,
                $"| {technique} | {set.Thrown.GetValueOrDefault(technique)} | {hits.Count} | {set.HitRate(technique):0.00} | {set.EnergyPerHit(technique):0.00} | {set.EnergyPerThrow(technique):0.00} | {hits.Select(p => p.Energy).DefaultIfEmpty(0f).Max():0.00} | {hits.Select(p => p.Impulse).DefaultIfEmpty(0f).Average():0.00} | {hits.Select(p => p.Speed).DefaultIfEmpty(0f).Average():0.00} |"));
        }

        return string.Join('\n', lines);
    }

    /// <summary>同時に回す練習の数（本体の <see cref="BagTraining.Parallelism"/>）。</summary>
    internal static int Parallelism { get => BagTraining.Parallelism; set => BagTraining.Parallelism = value; }

    /// <summary>練習の個性が鍛える、袋で単発に打つ技（本体の <see cref="BagTraining.DrillTechniques"/>）。</summary>
    internal static IReadOnlyList<Technique> DrillTechniques(BotStyle style) => BagTraining.DrillTechniques(style);

    /// <summary>技を続けて打つときの 1 つの区切りの長さ（本体の <see cref="BagTraining.SegmentSeconds"/>）。</summary>
    internal static float SegmentSeconds(float seconds, int count) => BagTraining.SegmentSeconds(seconds, count);

    /// <summary>点（本体の <see cref="BagTraining.Score"/>）。</summary>
    internal static double[] Score(BotStyle style, BodyBuild? body, Technique? technique, float seconds, IReadOnlyList<int> seeds)
        => BagTraining.Score(style, body, technique, seconds, seeds);

    /// <summary>報告の名前: 「ストレート 踏み込み」、技ごとでない値なら「打つ間合い」。</summary>
    internal static string ValueLabel(Technique? technique, string value) => TrainingLabels.PunchValue(technique, value);

    /// <summary>表の技の欄（技ごとでない値は「全体」）。</summary>
    internal static string TechniqueName(Technique? technique) => technique?.ToString() ?? "全体";

    /// <summary>
    /// 練習（本体の <see cref="BagTraining.Train"/>。ファイターキットの <c>train --drill bag</c> と同じ）。<paramref name="record"/> なら、変わった技の比べ直しを <see cref="ConfirmLog"/> に残す。
    /// </summary>
    internal static Run Train(BotStyle style, BodyBuild? body, int steps, int evals, int heldOut, float seconds, int seed, TextWriter log, bool record = true)
    {
        var run = BagTraining.Train(style, body, steps, evals, heldOut, seconds, seed, log.WriteLine);
        if (record)
        {
            foreach (var confirm in run.Confirms)
            {
                ConfirmLog.Append("trainlab", $"袋の練習で {TechniqueName(confirm.Technique)} の打った 1 本あたりの袋のエネルギーは上がったか（{style.Name}）", "練習の後", "練習の前", run.HeldOut, confirm.Result,
                    new Dictionary<string, string> { ["changes"] = string.Join("; ", run.Changes.Where(c => c.Technique == confirm.Technique).Select(c => string.Create(CultureInfo.InvariantCulture, $"{c.Value} {c.Before:0.###}→{c.After:0.###}"))) });
            }
        }

        return run;
    }
    /// <summary>育ちの表の行（HUD・報告）: 「ストレート 踏み込み 0.35 → 0.43」。</summary>
    internal static IReadOnlyList<string> GrowthLines(Run run) =>
        [.. run.Changes.Select(c => string.Create(CultureInfo.InvariantCulture, $"{ValueLabel(c.Technique, c.Value)} {c.Before:0.00} → {c.After:0.00}"))];

    /// <summary>教育の差分（キャラのファイルの <c>education.style</c> に重ねられる形: <c>{"Punches": {"Cross": {"StepIn": 0.43}}}</c>）。</summary>
    internal static System.Text.Json.Nodes.JsonObject EducationDelta(Run run) => TrainingEducation.Delta(BagTraining.ChangesOf(run));

    internal static string Markdown(Run run, string who)
    {
        var p = (run.Initial.Training ?? TrainingStyle.Default).Validated();
        var lines = new List<string>
        {
            $"# 袋の練習: {who}",
            "",
            string.Create(CultureInfo.InvariantCulture, $"- 版: physics {PhysicsVersions.Body} material {PhysicsVersions.Material} logic {BoxerBot.LogicVersion}"),
            string.Create(CultureInfo.InvariantCulture, $"- 点: 単発の型を {run.Seconds:0} 秒打って、打った 1 本あたりの袋のエネルギー J²/(2M) [J]（空振りは 0）。一歩の採否は一歩ごとに新しい種 {run.Seeds.Count / Math.Max(1, run.Trials.Count)} 個の前後の差（全部で {run.Seeds.Count} 個）、比べ直しは使わなかった種 {(run.HeldOut.Count > 0 ? run.HeldOut[0] : 0)}..{(run.HeldOut.Count > 0 ? run.HeldOut[^1] : 0)}（{run.HeldOut.Count} 個）"),
            string.Create(CultureInfo.InvariantCulture, $"- 個性: 一歩 {p.Step:0.00}・頑固さ {p.Stubbornness}・慎重さ {p.Caution:0.00}・好む技 {(p.Focus is { Count: > 0 } f ? string.Join(" ", f.Select(x => $"{x.Key}:{x.Value:0.#}")) : "（全部 1）")}・好む値 {(p.Values is { Count: > 0 } v ? string.Join(" ", v.Select(x => $"{x.Key}:{x.Value:0.#}")) : "（全部 1）")}"),
            "",
            "## 一歩ごと",
            "",
            "| # | 技 | 値 | 前 → 候補 | 点 前 [J] | 点 候補 [J] | 採否 |",
            "|---|---|---|---|---|---|---|",
        };
        lines.AddRange(run.Trials.Select(t => string.Create(CultureInfo.InvariantCulture,
            $"| {t.Index} | {TechniqueName(t.Proposal.Technique)} | {t.Proposal.Value} | {t.Proposal.From:0.000} → {t.Proposal.To:0.000} | {t.Before:0.00} | {t.After:0.00} | {(t.Accepted ? "採る" : "戻す")} |")));
        lines.AddRange(["", string.Create(CultureInfo.InvariantCulture, $"## 採った一歩を使わなかった種で（{run.Held} / {run.StepChecks.Count} が持ちこたえた: 差の 95% 区間が 0 より上）"), "",
            "| # | 技 | 値 | 前 → 後 | 差 [J] | 95% 区間 | 持ちこたえた |", "|---|---|---|---|---|---|---|"]);
        lines.AddRange(run.StepChecks.Select(c => string.Create(CultureInfo.InvariantCulture,
            $"| {c.Trial.Index} | {TechniqueName(c.Trial.Proposal.Technique)} | {c.Trial.Proposal.Value} | {c.Trial.Proposal.From:0.000} → {c.Trial.Proposal.To:0.000} | {c.Result.MeanDiff:+0.00;-0.00;0.00} | {c.Result.CiLow:0.00}〜{c.Result.CiHigh:0.00} | {(c.Holds ? "はい" : "いいえ")} |")));
        lines.AddRange(["", "## 変わった値", "", "| 技 | 値 | 前 | 後 |", "|---|---|---|---|"]);
        lines.AddRange(run.Changes.Select(c => string.Create(CultureInfo.InvariantCulture, $"| {TechniqueName(c.Technique)} | {c.Value} | {c.Before:0.000} | {c.After:0.000} |")));
        lines.AddRange(["", "## 使わなかった種での比べ直し（後 − 前）", "", "| 技 | 前 [J] | 後 [J] | 差 | 95% 区間 | 符号検定 p | 判定 |", "|---|---|---|---|---|---|---|"]);
        lines.AddRange(run.Confirms.Select(c => string.Create(CultureInfo.InvariantCulture,
            $"| {TechniqueName(c.Technique)} | {c.Result.MeanB:0.00} | {c.Result.MeanA:0.00} | {c.Result.MeanDiff:+0.00;-0.00;0.00} | {c.Result.CiLow:0.00}〜{c.Result.CiHigh:0.00} | {c.Result.SignP:0.000} | {c.Result.Verdict} |")));
        lines.AddRange(["", "## 教育の差分（education.style に重ねる形）", "", "```json", EducationDelta(run).ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }), "```", ""]);
        return string.Join('\n', lines);
    }

    internal static string Json(Run run, string who)
    {
        var node = new System.Text.Json.Nodes.JsonObject
        {
            ["who"] = who,
            ["style"] = run.Initial.Name,
            ["versions"] = $"physics {PhysicsVersions.Body} material {PhysicsVersions.Material} logic {BoxerBot.LogicVersion}",
            ["seconds"] = run.Seconds,
            ["seeds"] = new System.Text.Json.Nodes.JsonArray([.. run.Seeds.Select(s => (System.Text.Json.Nodes.JsonNode)s)]),
            ["heldOut"] = new System.Text.Json.Nodes.JsonArray([.. run.HeldOut.Select(s => (System.Text.Json.Nodes.JsonNode)s)]),
            ["trials"] = new System.Text.Json.Nodes.JsonArray([.. run.Trials.Select(t => (System.Text.Json.Nodes.JsonNode)new System.Text.Json.Nodes.JsonObject
            {
                ["index"] = t.Index, ["technique"] = TechniqueName(t.Proposal.Technique), ["value"] = t.Proposal.Value,
                ["from"] = t.Proposal.From, ["to"] = t.Proposal.To, ["before"] = t.Before, ["after"] = t.After, ["accepted"] = t.Accepted,
            })]),
            ["changes"] = new System.Text.Json.Nodes.JsonArray([.. run.Changes.Select(c => (System.Text.Json.Nodes.JsonNode)new System.Text.Json.Nodes.JsonObject
            {
                ["technique"] = TechniqueName(c.Technique), ["value"] = c.Value, ["before"] = c.Before, ["after"] = c.After,
            })]),
            ["confirm"] = new System.Text.Json.Nodes.JsonArray([.. run.Confirms.Select(c => (System.Text.Json.Nodes.JsonNode)new System.Text.Json.Nodes.JsonObject
            {
                ["technique"] = TechniqueName(c.Technique), ["before"] = c.Result.MeanB, ["after"] = c.Result.MeanA, ["diff"] = c.Result.MeanDiff,
                ["ciLow"] = c.Result.CiLow, ["ciHigh"] = c.Result.CiHigh, ["signP"] = c.Result.SignP, ["verdict"] = c.Result.Verdict,
            })]),
            ["stepChecks"] = new System.Text.Json.Nodes.JsonArray([.. run.StepChecks.Select(c => (System.Text.Json.Nodes.JsonNode)new System.Text.Json.Nodes.JsonObject
            {
                ["index"] = c.Trial.Index, ["technique"] = TechniqueName(c.Trial.Proposal.Technique), ["value"] = c.Trial.Proposal.Value,
                ["diff"] = c.Result.MeanDiff, ["ciLow"] = c.Result.CiLow, ["ciHigh"] = c.Result.CiHigh, ["holds"] = c.Holds,
            })]),
            ["held"] = run.Held,
            ["education"] = EducationDelta(run),
        };
        return node.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }

    /// <summary>種ごとのばらつき: 単発の型を <paramref name="seconds"/> 秒ずつ、種 1..n で打ち、技ごとに打った 1 本あたりのエネルギーを並べる。</summary>
    internal static int Noise(BotStyle style, BodyBuild? body, float seconds, int seeds, TextWriter log)
    {
        foreach (var technique in TrainingStyle.BagTechniques)
        {
            var values = new double[seeds];
            var hitRates = new double[seeds];
            Parallel.For(0, seeds, new ParallelOptions { MaxDegreeOfParallelism = Parallelism }, i =>
            {
                var set = BagSession.Run(style, body, [new BagRound(BagRound.ComboOf(technique), seconds)], 100 + i);
                values[i] = set.EnergyPerThrow(technique);
                hitRates[i] = set.HitRate(technique);
            });
            var mean = values.Average();
            log.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{technique}: 平均 {mean:0.00} J、袋に入る割合 {hitRates.Average():P0}、標準偏差 {PairedEvaluation.StdDev(values):0.00}（{string.Join(" ", values.Select(v => v.ToString("0.0", CultureInfo.InvariantCulture)))}）"));
        }

        return 0;
    }

    internal static int Probe(BotStyle style, BodyBuild? body, float seconds, int seed, TextWriter log)
    {
        var watch = Stopwatch.StartNew();
        var gaps = new Dictionary<int, (double Sum, int N, double Min)>();
        var set = BagSession.Run(style, body, BagRound.Standard(seconds), seed, afterStep: (game, control, _, _) =>
        {
            // 胸（体の前の面のおよそ）と袋の表面の水平な隙間 [m]: 体で袋を押していないか。
            var bag = game.Bag!.State.Position;
            var chest = game.Cpu.ChestPosition;
            var gap = new Vector2(chest.X - bag.X, chest.Z - bag.Z).Length() - game.Bag.Spec.Radius;
            var (sum, n, min) = gaps.GetValueOrDefault(control.RoundIndex, (0d, 0, double.MaxValue));
            gaps[control.RoundIndex] = (sum + gap, n + 1, Math.Min(min, gap));
        });
        log.WriteLine(Table(set));
        foreach (var (round, (sum, n, min)) in gaps.OrderBy(g => g.Key))
        {
            log.WriteLine(string.Create(CultureInfo.InvariantCulture, $"区間 {round + 1}: 胸と袋の表面の隙間 平均 {sum / n:0.00} m・最小 {min:0.00} m"));
        }

        log.WriteLine(string.Create(CultureInfo.InvariantCulture, $"（{set.Seconds:0} 秒の練習を {watch.Elapsed.TotalSeconds:0.0} 秒で回した）"));
        return 0;
    }
}
