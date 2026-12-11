using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using MiniRing.Bots;
using MiniRing.Training;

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

    /// <summary>1 つの技の、使わなかった種での前後の比べ（<see cref="PairedEvaluation.Confirm"/>）。</summary>
    internal sealed record Confirmed(Technique? Technique, PairedResult Result);

    /// <summary>練習の全体の結果。</summary>
    internal sealed record Run(BotStyle Initial, BotStyle Final, IReadOnlyList<TrainingTrial> Trials,
        IReadOnlyList<(Technique? Technique, string Value, float Before, float After)> Changes, IReadOnlyList<Confirmed> Confirms,
        IReadOnlyList<int> Seeds, IReadOnlyList<int> HeldOut, float Seconds, IReadOnlyList<StepCheck> StepChecks)
    {
        /// <summary>採った一歩のうち、使わなかった種でも良かった（差の 95 % 区間が 0 より上）数。</summary>
        public int Held => StepChecks.Count(c => c.Holds);
    }

    /// <summary>採った 1 歩の、使わなかった種での前後の比べ。</summary>
    internal sealed record StepCheck(TrainingTrial Trial, PairedResult Result)
    {
        public bool Holds => Result.MeanDiff > 0d && Result.CiLow > 0d;
    }

    /// <summary>
    /// 点: 技があれば、その単発の型を <paramref name="seconds"/> 秒打ったときの、打った 1 本あたりの袋のエネルギー [J]（種ごと）。
    /// 技が null（技ごとでない値: 打つ間合い）なら、鍛える技（<see cref="DrillTechniques"/>）を 1 つずつ続けて打ち、技ごとの打った 1 本あたりの平均（どの技にも効く値なので、全部の技で測る）。
    /// </summary>
    internal static double[] Score(BotStyle style, BodyBuild? body, Technique? technique, float seconds, IReadOnlyList<int> seeds)
    {
        IReadOnlyList<Technique> techniques = technique is { } t ? [t] : DrillTechniques(style);
        var schedule = techniques.Select(x => new BagRound(BagRound.ComboOf(x), SegmentSeconds(seconds, techniques.Count))).ToList();
        var values = new double[seeds.Count];
        Parallel.For(0, seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = Parallelism }, i =>
        {
            var set = BagSession.Run(style, body, schedule, seeds[i]);
            values[i] = techniques.Average(x => set.EnergyPerThrow(x));
        });
        return values;
    }

    /// <summary>練習の個性が鍛える、袋で単発に打つ技（重み 0 の技は除く）。</summary>
    internal static IReadOnlyList<Technique> DrillTechniques(BotStyle style)
    {
        var personality = (style.Training ?? TrainingStyle.Default).Validated();
        var list = TrainingStyle.BagTechniques.Where(t => personality.FocusOf(t) > 0f).ToList();
        return list.Count > 0 ? list : TrainingStyle.BagTechniques;
    }

    /// <summary>技を続けて打つときの 1 つの区切りの長さ: 全体を技の数で分け、短すぎて 1 本も打てない長さにはしない。</summary>
    internal static float SegmentSeconds(float seconds, int count) => MathF.Max(MinSegmentSeconds, seconds / Math.Max(1, count));

    /// <summary>区切りの最短 [s]: 構えから間合いへ寄って 2〜3 本を打てる長さ（袋の 1 本の周期はおよそ 1 s）。</summary>
    internal const float MinSegmentSeconds = 3f;

    /// <summary>報告の名前: 「ストレート 踏み込み」、技ごとでない値なら「打つ間合い」。</summary>
    internal static string ValueLabel(Technique? technique, string value)
        => technique is null ? StyleTraining.Label(value) : $"{TrainingVideo.TechniqueLabel(technique)} {PunchMoveValues.Label(value)}";

    /// <summary>表の技の欄（技ごとでない値は「全体」）。</summary>
    internal static string TechniqueName(Technique? technique) => technique?.ToString() ?? "全体";

    /// <summary>同時に回す練習の数（この PC は RAM が少ない: 4 つまで）。</summary>
    internal static int Parallelism { get; set; } = 4;

    /// <summary>
    /// 練習: <paramref name="steps"/> 回の一歩（<see cref="PunchTrainer"/>）。一歩ごとに、選んだ技を同じ種 <paramref name="evals"/> 個 × <paramref name="seconds"/> 秒で前後に測り、個性の慎重さの分だけ良くなれば採る。
    /// 終わったら、変わった技を使わなかった種 <paramref name="heldOut"/> 個で前後に比べ直す（採否の主張はこちら。<see cref="ConfirmLog"/> に残す）。
    /// </summary>
    internal static Run Train(BotStyle style, BodyBuild? body, int steps, int evals, int heldOut, float seconds, int seed, TextWriter log, bool record = true)
    {
        var trainer = new PunchTrainer(style, seed);
        var trials = new List<TrainingTrial>();
        var accepted = new List<(TrainingTrial Trial, BotStyle Before, BotStyle After)>();
        var seeds = new List<int>();
        for (var i = 1; i <= steps; i++)
        {
            // 一歩ごとに新しい種で前後を測る（同じ種を使い続けると、その種で偶然良かった一歩を積み重ねる: 勝者の呪い）。
            var stepSeeds = Enumerable.Range((seed * 100_000) + (i * evals), evals).ToList();
            seeds.AddRange(stepSeeds);
            var proposal = trainer.Propose();
            var current = trainer.Current;
            var candidate = trainer.Candidate(proposal);
            var before = Score(current, body, proposal.Technique, seconds, stepSeeds);
            var after = Score(candidate, body, proposal.Technique, seconds, stepSeeds);
            var trial = trainer.Decide(i, proposal, before, after);
            if (trial.Accepted)
            {
                accepted.Add((trial, current, candidate));
            }

            trials.Add(trial);
            log.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"[trainlab] {i}/{steps} {proposal.Technique}.{proposal.Value} {proposal.From:0.000} → {proposal.To:0.000}: {trial.Before:0.00} → {trial.After:0.00} J {(trial.Accepted ? "採る" : "戻す")}"));
        }

        var changes = trainer.Changes();
        var held = Enumerable.Range((seed * 1000) + 500, heldOut).ToList();
        // 採った一歩のそれぞれを、使わなかった種でもう一度比べる（その一歩だけの前後）。
        var stepChecks = new List<StepCheck>();
        foreach (var (trial, before, after) in accepted)
        {
            var result = PairedEvaluation.Confirm(s => Score(after, body, trial.Proposal.Technique, seconds, s), s => Score(before, body, trial.Proposal.Technique, seconds, s), held);
            stepChecks.Add(new StepCheck(trial, result));
            log.WriteLine($"[trainlab] 一歩 {trial.Index} {trial.Proposal.Technique}.{trial.Proposal.Value} を使わなかった種で: {result}");
        }

        var confirms = new List<Confirmed>();
        foreach (var technique in changes.Select(c => c.Technique).Distinct())
        {
            var result = PairedEvaluation.Confirm(s => Score(trainer.Current, body, technique, seconds, s), s => Score(trainer.Initial, body, technique, seconds, s), held);
            confirms.Add(new Confirmed(technique, result));
            log.WriteLine($"[trainlab] 使わなかった種で {TechniqueName(technique)}: {result}");
            if (record)
            {
                ConfirmLog.Append("trainlab", $"袋の練習で {TechniqueName(technique)} の打った 1 本あたりの袋のエネルギーは上がったか（{style.Name}）", "練習の後", "練習の前", held, result,
                    new Dictionary<string, string> { ["changes"] = string.Join("; ", changes.Where(c => c.Technique == technique).Select(c => string.Create(CultureInfo.InvariantCulture, $"{c.Value} {c.Before:0.###}→{c.After:0.###}"))) });
            }
        }

        return new Run(trainer.Initial, trainer.Current, trials, changes, confirms, seeds, held, seconds, stepChecks);
    }

    /// <summary>育ちの表の行（HUD・報告）: 「ストレート 踏み込み 0.35 → 0.43」。</summary>
    internal static IReadOnlyList<string> GrowthLines(Run run) =>
        [.. run.Changes.Select(c => string.Create(CultureInfo.InvariantCulture, $"{ValueLabel(c.Technique, c.Value)} {c.Before:0.00} → {c.After:0.00}"))];

    /// <summary>教育の差分（キャラのファイルの <c>education.style</c> に重ねられる形: <c>{"Punches": {"Cross": {"StepIn": 0.43}}}</c>）。</summary>
    internal static System.Text.Json.Nodes.JsonObject EducationDelta(Run run)
    {
        var punches = new System.Text.Json.Nodes.JsonObject();
        var delta = new System.Text.Json.Nodes.JsonObject();
        foreach (var c in run.Changes.Where(c => c.Technique is null))
        {
            delta[c.Value] = Math.Round(c.After, 4); // 技ごとでない値はスタイルの一番上（"AttackRange": 0.95）
        }

        foreach (var group in run.Changes.Where(c => c.Technique is not null).GroupBy(c => c.Technique!.Value))
        {
            var move = new System.Text.Json.Nodes.JsonObject();
            foreach (var c in group)
            {
                move[c.Value] = Math.Round(c.After, 4);
            }

            punches[group.Key.ToString()] = move;
        }

        delta["Punches"] = punches;
        return delta;
    }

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
