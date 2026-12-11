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
    internal sealed record Confirmed(Technique Technique, PairedResult Result);

    /// <summary>練習の全体の結果。</summary>
    internal sealed record Run(BotStyle Initial, BotStyle Final, IReadOnlyList<TrainingTrial> Trials,
        IReadOnlyList<(Technique Technique, string Value, float Before, float After)> Changes, IReadOnlyList<Confirmed> Confirms,
        IReadOnlyList<int> Seeds, IReadOnlyList<int> HeldOut, float Seconds);

    /// <summary>1 つの技の点: 単発の型を <paramref name="seconds"/> 秒打ったときの、打った 1 本あたりの袋のエネルギー [J]（種ごと）。</summary>
    internal static double[] Score(BotStyle style, BodyBuild? body, Technique technique, float seconds, IReadOnlyList<int> seeds)
    {
        var values = new double[seeds.Count];
        Parallel.For(0, seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = Parallelism }, i =>
            values[i] = BagSession.Run(style, body, [new BagRound(BagRound.ComboOf(technique), seconds)], seeds[i]).EnergyPerThrow(technique));
        return values;
    }

    /// <summary>同時に回す練習の数（この PC は RAM が少ない: 4 つまで）。</summary>
    internal static int Parallelism { get; set; } = 4;

    /// <summary>
    /// 練習: <paramref name="steps"/> 回の一歩（<see cref="PunchTrainer"/>）。一歩ごとに、選んだ技を同じ種 <paramref name="evals"/> 個 × <paramref name="seconds"/> 秒で前後に測り、個性の慎重さの分だけ良くなれば採る。
    /// 終わったら、変わった技を使わなかった種 <paramref name="heldOut"/> 個で前後に比べ直す（採否の主張はこちら。<see cref="ConfirmLog"/> に残す）。
    /// </summary>
    internal static Run Train(BotStyle style, BodyBuild? body, int steps, int evals, int heldOut, float seconds, int seed, TextWriter log, bool record = true)
    {
        var trainer = new PunchTrainer(style, seed);
        var seeds = Enumerable.Range((seed * 1000) + 1, evals).ToList();
        var cache = new Dictionary<Technique, double[]>();
        var trials = new List<TrainingTrial>();
        for (var i = 1; i <= steps; i++)
        {
            var proposal = trainer.Propose();
            var before = cache.TryGetValue(proposal.Technique, out var known) ? known : cache[proposal.Technique] = Score(trainer.Current, body, proposal.Technique, seconds, seeds);
            var after = Score(trainer.Candidate(proposal), body, proposal.Technique, seconds, seeds);
            var trial = trainer.Decide(i, proposal, before, after);
            if (trial.Accepted)
            {
                cache[proposal.Technique] = after;
            }

            trials.Add(trial);
            log.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"[trainlab] {i}/{steps} {proposal.Technique}.{proposal.Value} {proposal.From:0.000} → {proposal.To:0.000}: {trial.Before:0.00} → {trial.After:0.00} J {(trial.Accepted ? "採る" : "戻す")}"));
        }

        var changes = trainer.Changes();
        var held = Enumerable.Range((seed * 1000) + 500, heldOut).ToList();
        var confirms = new List<Confirmed>();
        foreach (var technique in changes.Select(c => c.Technique).Distinct())
        {
            var result = PairedEvaluation.Confirm(s => Score(trainer.Current, body, technique, seconds, s), s => Score(trainer.Initial, body, technique, seconds, s), held);
            confirms.Add(new Confirmed(technique, result));
            log.WriteLine($"[trainlab] 使わなかった種で {technique}: {result}");
            if (record)
            {
                ConfirmLog.Append("trainlab", $"袋の練習で {technique} の打った 1 本あたりの袋のエネルギーは上がったか（{style.Name}）", "練習の後", "練習の前", held, result,
                    new Dictionary<string, string> { ["changes"] = string.Join("; ", changes.Where(c => c.Technique == technique).Select(c => string.Create(CultureInfo.InvariantCulture, $"{c.Value} {c.Before:0.###}→{c.After:0.###}"))) });
            }
        }

        return new Run(trainer.Initial, trainer.Current, trials, changes, confirms, seeds, held, seconds);
    }

    /// <summary>育ちの表の行（HUD・報告）: 「ストレート 踏み込み 0.35 → 0.43」。</summary>
    internal static IReadOnlyList<string> GrowthLines(Run run) =>
        [.. run.Changes.Select(c => string.Create(CultureInfo.InvariantCulture, $"{TrainingVideo.TechniqueLabel(c.Technique)} {PunchMoveValues.Label(c.Value)} {c.Before:0.00} → {c.After:0.00}"))];

    /// <summary>教育の差分（キャラのファイルの <c>education.style</c> に重ねられる形: <c>{"Punches": {"Cross": {"StepIn": 0.43}}}</c>）。</summary>
    internal static System.Text.Json.Nodes.JsonObject EducationDelta(Run run)
    {
        var punches = new System.Text.Json.Nodes.JsonObject();
        foreach (var group in run.Changes.GroupBy(c => c.Technique))
        {
            var move = new System.Text.Json.Nodes.JsonObject();
            foreach (var c in group)
            {
                move[c.Value] = Math.Round(c.After, 4);
            }

            punches[group.Key.ToString()] = move;
        }

        return new System.Text.Json.Nodes.JsonObject { ["Punches"] = punches };
    }

    internal static string Markdown(Run run, string who)
    {
        var p = (run.Initial.Training ?? TrainingStyle.Default).Validated();
        var lines = new List<string>
        {
            $"# 袋の練習: {who}",
            "",
            string.Create(CultureInfo.InvariantCulture, $"- 版: physics {PhysicsVersions.Body} material {PhysicsVersions.Material} logic {BoxerBot.LogicVersion}"),
            string.Create(CultureInfo.InvariantCulture, $"- 点: 単発の型を {run.Seconds:0} 秒打って、打った 1 本あたりの袋のエネルギー J²/(2M) [J]（空振りは 0）。一歩の採否は種 {run.Seeds[0]}..{run.Seeds[^1]}（{run.Seeds.Count} 個）の平均、比べ直しは使わなかった種 {(run.HeldOut.Count > 0 ? run.HeldOut[0] : 0)}..{(run.HeldOut.Count > 0 ? run.HeldOut[^1] : 0)}（{run.HeldOut.Count} 個）"),
            string.Create(CultureInfo.InvariantCulture, $"- 個性: 一歩 {p.Step:0.00}・頑固さ {p.Stubbornness}・慎重さ {p.Caution:0.00}・好む技 {(p.Focus is { Count: > 0 } f ? string.Join(" ", f.Select(x => $"{x.Key}:{x.Value:0.#}")) : "（全部 1）")}・好む値 {(p.Values is { Count: > 0 } v ? string.Join(" ", v.Select(x => $"{x.Key}:{x.Value:0.#}")) : "（全部 1）")}"),
            "",
            "## 一歩ごと",
            "",
            "| # | 技 | 値 | 前 → 候補 | 点 前 [J] | 点 候補 [J] | 採否 |",
            "|---|---|---|---|---|---|---|",
        };
        lines.AddRange(run.Trials.Select(t => string.Create(CultureInfo.InvariantCulture,
            $"| {t.Index} | {t.Proposal.Technique} | {t.Proposal.Value} | {t.Proposal.From:0.000} → {t.Proposal.To:0.000} | {t.Before:0.00} | {t.After:0.00} | {(t.Accepted ? "採る" : "戻す")} |")));
        lines.AddRange(["", "## 変わった値", "", "| 技 | 値 | 前 | 後 |", "|---|---|---|---|"]);
        lines.AddRange(run.Changes.Select(c => string.Create(CultureInfo.InvariantCulture, $"| {c.Technique} | {c.Value} | {c.Before:0.000} | {c.After:0.000} |")));
        lines.AddRange(["", "## 使わなかった種での比べ直し（後 − 前）", "", "| 技 | 前 [J] | 後 [J] | 差 | 95% 区間 | 符号検定 p | 判定 |", "|---|---|---|---|---|---|---|"]);
        lines.AddRange(run.Confirms.Select(c => string.Create(CultureInfo.InvariantCulture,
            $"| {c.Technique} | {c.Result.MeanB:0.00} | {c.Result.MeanA:0.00} | {c.Result.MeanDiff:+0.00;-0.00;0.00} | {c.Result.CiLow:0.00}〜{c.Result.CiHigh:0.00} | {c.Result.SignP:0.000} | {c.Result.Verdict} |")));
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
                ["index"] = t.Index, ["technique"] = t.Proposal.Technique.ToString(), ["value"] = t.Proposal.Value,
                ["from"] = t.Proposal.From, ["to"] = t.Proposal.To, ["before"] = t.Before, ["after"] = t.After, ["accepted"] = t.Accepted,
            })]),
            ["changes"] = new System.Text.Json.Nodes.JsonArray([.. run.Changes.Select(c => (System.Text.Json.Nodes.JsonNode)new System.Text.Json.Nodes.JsonObject
            {
                ["technique"] = c.Technique.ToString(), ["value"] = c.Value, ["before"] = c.Before, ["after"] = c.After,
            })]),
            ["confirm"] = new System.Text.Json.Nodes.JsonArray([.. run.Confirms.Select(c => (System.Text.Json.Nodes.JsonNode)new System.Text.Json.Nodes.JsonObject
            {
                ["technique"] = c.Technique.ToString(), ["before"] = c.Result.MeanB, ["after"] = c.Result.MeanA, ["diff"] = c.Result.MeanDiff,
                ["ciLow"] = c.Result.CiLow, ["ciHigh"] = c.Result.CiHigh, ["signP"] = c.Result.SignP, ["verdict"] = c.Result.Verdict,
            })]),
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
