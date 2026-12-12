using System.Globalization;
using System.Text.Json.Nodes;
using MiniRing.Bots;
using MiniRing.Statistics;

namespace MiniRing.Training;

/// <summary>練習の報告の言葉（対戦場の表・動画とファイターキットの答えが同じ名前を使う）。</summary>
public static class TrainingLabels
{
    public static string Technique(Technique? technique) => technique switch
    {
        Bots.Technique.Jab => "ジャブ",
        Bots.Technique.Cross => "ストレート",
        Bots.Technique.LeadHook => "リードフック",
        Bots.Technique.RearHook => "リアフック",
        Bots.Technique.LeadUppercut => "リードアッパー",
        Bots.Technique.RearUppercut => "リアアッパー",
        Bots.Technique.BodyJab => "ボディジャブ",
        Bots.Technique.BodyCross => "ボディストレート",
        Bots.Technique.LeadBodyHook => "リードボディフック",
        Bots.Technique.RearBodyHook => "リアボディフック",
        Bots.Technique.Overhand => "オーバーハンド",
        Bots.Technique.Feint => "フェイント",
        _ => "構えの手", // この型で打たない方の手が袋に触れた
    };

    /// <summary>拳の側の値の名前: 「ストレート 踏み込み」、技ごとでない値なら「打つ間合い」。</summary>
    public static string PunchValue(Technique? technique, string value)
        => technique is null ? StyleTraining.Label(value) : $"{Technique(technique)} {PunchMoveValues.Label(value)}";

    /// <summary>守りの側の値の名前: 「スリップ 守りの時間」、守りごとでない値なら「守りの率」。</summary>
    public static string DefenseValue(Defense? defense, string value)
        => defense is { } d ? $"{DefenseTraining.DefenseLabel(d)} {DefenseTraining.Label(value)}" : StyleTraining.Label(value);
}

/// <summary>
/// 練習で変わった 1 つの値（教育の差分の 1 行）。<paramref name="Side"/> は <c>punch</c>（拳の側）か <c>defense</c>（守りの側）、
/// <paramref name="Part"/> は技（<see cref="Bots.Technique"/>）か守り（<see cref="Bots.Defense"/>）の名前、技・守りごとでない値なら null。
/// </summary>
public sealed record TrainingChange(string Side, string? Part, string Value, float Before, float After)
{
    public const string Punch = "punch";
    public const string Defense = "defense";

    /// <summary>この値の、スタイル <paramref name="style"/> での今の値。</summary>
    public float ValueIn(BotStyle style) => Side == Defense
        ? DefenseTrainer.ValueOf(style, Part is null ? null : Enum.Parse<Bots.Defense>(Part), Value)
        : PunchTrainer.ValueOf(style, Part is null ? null : Enum.Parse<Technique>(Part), Value);

    /// <summary>この値を <paramref name="value"/> にしたスタイル（練習と同じ関数: 範囲へ収め、スタイルとして確かめる）。</summary>
    public BotStyle ApplyTo(BotStyle style, float value)
    {
        ArgumentNullException.ThrowIfNull(style);
        if (Part is null)
        {
            return StyleTraining.With(style, Value, value);
        }

        return Side == Defense
            ? DefenseTraining.With(style, Enum.Parse<Bots.Defense>(Part), Value, value)
            : PunchMoveValues.With(style, Enum.Parse<Technique>(Part), Value, value);
    }
}

/// <summary>
/// 練習の結果のうち、キャラのファイルへ書く分: 採った一歩のうち使わなかった種でも良かった（<c>Holds</c>）物だけを、採った順に教科書へ重ねたスタイルと、
/// その前後を使わなかった種で比べた値（<see cref="Measures"/>）。
/// </summary>
public sealed record TrainingOutcome(BotStyle Initial, BotStyle Kept, IReadOnlyList<TrainingChange> Changes, IReadOnlyList<TrainingMeasure> Measures,
    int Steps, int Accepted, int Held, IReadOnlyList<int> HeldOut)
{
    /// <summary>使わなかった種で、はっきり悪くなった量がある（差の 95 % 区間の上端が 0 より下）。書かない理由。</summary>
    public bool Regressed => Measures.Any(m => m.Result.CiHigh < 0d);

    /// <summary>採った一歩を順に重ねる（持ちこたえた物だけ）。値の範囲は練習と同じ関数で収める。</summary>
    public static (BotStyle Kept, IReadOnlyList<TrainingChange> Changes) Compose(BotStyle initial, IEnumerable<TrainingChange> held)
    {
        ArgumentNullException.ThrowIfNull(initial);
        ArgumentNullException.ThrowIfNull(held);
        var style = initial;
        var touched = new List<TrainingChange>();
        foreach (var step in held)
        {
            // 一歩は「From → To」の動き。間の持ちこたえなかった一歩を捨てたので今の値が From と違えば、同じ幅だけ動かす（捨てた一歩の分を持ち込まない）。
            var now = step.ValueIn(style);
            style = step.ApplyTo(style, now == step.Before ? step.After : now + (step.After - step.Before));
            if (!touched.Any(t => t.Side == step.Side && t.Part == step.Part && t.Value == step.Value))
            {
                touched.Add(step);
            }
        }

        var changes = touched.Select(t => t with { Before = t.ValueIn(initial), After = t.ValueIn(style) }).Where(c => c.Before != c.After).ToList();
        if (style.NeutralRange != initial.NeutralRange)
        {
            // 打つ間合いを上げると、構えて待つ間合いは確かめ（BotStyle.Validated）で間合いの外へ押し上げられ、下げても戻らない。読み直しで同じ値になるよう差分に入れる。
            changes.Add(new TrainingChange(TrainingChange.Punch, null, nameof(BotStyle.NeutralRange), initial.NeutralRange, style.NeutralRange));
        }

        return (style, changes);
    }
}

/// <summary>使わなかった種での、練習の前（<c>Result.MeanB</c>）と後（<c>Result.MeanA</c>）の 1 つの量。<paramref name="Part"/> は技の名前（その技の点）、全体なら null。</summary>
public sealed record TrainingMeasure(string Name, string? Part, string Unit, PairedResult Result);

/// <summary>
/// サンドバッグの練習（<c>trainlab --drill bag</c>・ファイターキットの <c>train --drill bag</c>。docs/plans/BOXER_TRAINING_PLAN.md）:
/// 一歩ずつ拳の値を動かし（<see cref="PunchTrainer"/>）、同じ種の前後で袋に入るエネルギーが良くなれば採り、採った一歩と変わった技を使わなかった種で比べ直す。
/// 入力の側の値だけを動かす（体の強さは変えない: CLAUDE.md §1.8）。同じ引数なら同じ結果（種付き・並びは種の順）。
/// </summary>
public static class BagTraining
{
    /// <summary>同時に回す練習の数（結果は並びに依らない。RAM の少ない PC では 4 まで）。</summary>
    public static int Parallelism { get; set; } = 4;

    /// <summary>区切りの最短 [s]: 構えから間合いへ寄って 2〜3 本を打てる長さ（袋の 1 本の周期はおよそ 1 s）。</summary>
    public const float MinSegmentSeconds = 3f;

    /// <summary>1 つの技の、使わなかった種での前後の比べ（<see cref="PairedEvaluation.Confirm"/>）。</summary>
    public sealed record Confirmed(Technique? Technique, PairedResult Result);

    /// <summary>採った 1 歩の、使わなかった種での前後の比べ。</summary>
    public sealed record StepCheck(TrainingTrial Trial, PairedResult Result)
    {
        public bool Holds => Result.MeanDiff > 0d && Result.CiLow > 0d;
    }

    /// <summary>練習の全体の結果。</summary>
    public sealed record Run(BotStyle Initial, BotStyle Final, IReadOnlyList<TrainingTrial> Trials,
        IReadOnlyList<(Technique? Technique, string Value, float Before, float After)> Changes, IReadOnlyList<Confirmed> Confirms,
        IReadOnlyList<int> Seeds, IReadOnlyList<int> HeldOut, float Seconds, IReadOnlyList<StepCheck> StepChecks)
    {
        /// <summary>採った一歩のうち、使わなかった種でも良かった（差の 95 % 区間が 0 より上）数。</summary>
        public int Held => StepChecks.Count(c => c.Holds);
    }

    /// <summary>技を続けて打つときの 1 つの区切りの長さ: 全体を技の数で分け、短すぎて 1 本も打てない長さにはしない。</summary>
    public static float SegmentSeconds(float seconds, int count) => MathF.Max(MinSegmentSeconds, seconds / Math.Max(1, count));

    /// <summary>練習の個性が鍛える、袋で単発に打つ技（重み 0 の技は除く）。</summary>
    public static IReadOnlyList<Technique> DrillTechniques(BotStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        var personality = (style.Training ?? TrainingStyle.Default).Validated();
        var list = TrainingStyle.BagTechniques.Where(t => personality.FocusOf(t) > 0f).ToList();
        return list.Count > 0 ? list : TrainingStyle.BagTechniques;
    }

    /// <summary>
    /// 点: 技があれば、その単発の型を <paramref name="seconds"/> 秒打ったときの、打った 1 本あたりの袋のエネルギー [J]（種ごと）。
    /// 技が null（技ごとでない値: 打つ間合い）なら、鍛える技を 1 つずつ続けて打ち、技ごとの打った 1 本あたりの平均。
    /// </summary>
    public static double[] Score(BotStyle style, BodyBuild? body, Technique? technique, float seconds, IReadOnlyList<int> seeds)
    {
        ArgumentNullException.ThrowIfNull(seeds);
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

    /// <summary>
    /// 練習: <paramref name="steps"/> 回の一歩。一歩ごとに、選んだ技を新しい種 <paramref name="evals"/> 個 × <paramref name="seconds"/> 秒で前後に測り、個性の慎重さの分だけ良くなれば採る。
    /// 終わったら、採った一歩と変わった技を使わなかった種 <paramref name="heldOut"/> 個で前後に比べ直す。
    /// </summary>
    public static Run Train(BotStyle style, BodyBuild? body, int steps, int evals, int heldOut, float seconds, int seed, Action<string>? log = null)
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
            log?.Invoke(string.Create(CultureInfo.InvariantCulture,
                $"[bag] {i}/{steps} {proposal.Technique}.{proposal.Value} {proposal.From:0.000} → {proposal.To:0.000}: {trial.Before:0.00} → {trial.After:0.00} J {(trial.Accepted ? "採る" : "戻す")}"));
        }

        var changes = trainer.Changes();
        var held = Enumerable.Range((seed * 1000) + 500, heldOut).ToList();
        var stepChecks = new List<StepCheck>();
        foreach (var (trial, before, after) in accepted)
        {
            var result = PairedEvaluation.Confirm(s => Score(after, body, trial.Proposal.Technique, seconds, s), s => Score(before, body, trial.Proposal.Technique, seconds, s), held);
            stepChecks.Add(new StepCheck(trial, result));
            log?.Invoke($"[bag] 一歩 {trial.Index} {trial.Proposal.Technique}.{trial.Proposal.Value} を使わなかった種で: {result}");
        }

        var confirms = new List<Confirmed>();
        foreach (var technique in changes.Select(c => c.Technique).Distinct())
        {
            var result = PairedEvaluation.Confirm(s => Score(trainer.Current, body, technique, seconds, s), s => Score(trainer.Initial, body, technique, seconds, s), held);
            confirms.Add(new Confirmed(technique, result));
            log?.Invoke($"[bag] 使わなかった種で {technique?.ToString() ?? "全体"}: {result}");
        }

        return new Run(trainer.Initial, trainer.Current, trials, changes, confirms, seeds, held, seconds, stepChecks);
    }

    /// <summary>練習の変わった値（教育の差分の形）。</summary>
    public static IReadOnlyList<TrainingChange> ChangesOf(Run run)
    {
        ArgumentNullException.ThrowIfNull(run);
        return [.. run.Changes.Select(c => new TrainingChange(TrainingChange.Punch, c.Technique?.ToString(), c.Value, c.Before, c.After))];
    }

    /// <summary>
    /// キャラのファイルへ書く分（<see cref="TrainingOutcome"/>）: 使わなかった種でも良かった一歩だけを重ね、変わった技ごとに袋の 1 本あたりのエネルギーを使わなかった種で前後に比べる
    /// （全部の一歩が持ちこたえたなら練習の比べ直し <see cref="Run.Confirms"/> をそのまま使う）。
    /// </summary>
    public static TrainingOutcome Outcome(Run run, BodyBuild? body)
    {
        ArgumentNullException.ThrowIfNull(run);
        var held = run.StepChecks.Where(c => c.Holds)
            .Select(c => new TrainingChange(TrainingChange.Punch, c.Trial.Proposal.Technique?.ToString(), c.Trial.Proposal.Value, c.Trial.Proposal.From, c.Trial.Proposal.To));
        var (kept, changes) = TrainingOutcome.Compose(run.Initial, held);
        var sameAsRun = kept.ToJson() == run.Final.ToJson();
        var measures = new List<TrainingMeasure>();
        foreach (var part in changes.Select(c => c.Part).Distinct())
        {
            Technique? technique = part is null ? null : Enum.Parse<Technique>(part);
            var result = sameAsRun && run.Confirms.FirstOrDefault(c => c.Technique == technique) is { } confirmed
                ? confirmed.Result
                : PairedEvaluation.Confirm(s => Score(kept, body, technique, run.Seconds, s), s => Score(run.Initial, body, technique, run.Seconds, s), run.HeldOut);
            measures.Add(new TrainingMeasure("bagEnergyPerThrow", part, "J", result));
        }

        return new TrainingOutcome(run.Initial, kept, changes, measures, run.Trials.Count, run.StepChecks.Count, run.Held, run.HeldOut);
    }
}

/// <summary>
/// ミット打ちの練習（<c>trainlab --drill mitts</c>・<c>train --drill mitts</c>、docs/plans/BOXER_TRAINING_PLAN.md T2）: 拳の値はミットに入るエネルギーへ、守りの値はトレーナーの返しをかわす割合へ、
/// 個性（<see cref="TrainingStyle.DefenseShare"/>）の割合で交互に一歩ずつ。採る門・使わなかった種での比べ直しは袋と同じ。
/// </summary>
public static class MittTraining
{
    /// <summary>守りの一歩を測る区切り: ワンツーを打たせながら返しを出す（周期 2.4 s なら 8 本）。</summary>
    public const string DefenseCombo = "1-2";

    /// <summary>1 歩（拳か守り）と、採ったなら使わなかった種での比べ。</summary>
    public sealed record MittStep(int Index, string Kind, string What, float From, float To, double Before, double After, bool Accepted, PairedResult? HeldOut, TrainingChange Change)
    {
        public bool Holds => HeldOut is { } r && r.MeanDiff > 0d && r.CiLow > 0d;
    }

    public sealed record Run(BotStyle Initial, BotStyle Final, IReadOnlyList<MittStep> Steps, PairedResult Evade, PairedResult Energy,
        IReadOnlyList<string> Growth, float Seconds, int Evals, int HeldOutCount, IReadOnlyList<TrainingChange> Changes, IReadOnlyList<int> HeldOut);

    /// <summary>ミットの点: 技があればその単発の型の、技が null（打つ間合い）なら鍛える技を続けて打った技ごとの、打った 1 本あたりのミットのエネルギーの平均。</summary>
    public static double[] EnergyScore(BotStyle style, BodyBuild? body, Technique? technique, float seconds, IReadOnlyList<int> seeds)
    {
        ArgumentNullException.ThrowIfNull(seeds);
        IReadOnlyList<Technique> techniques = technique is { } t ? [t] : BagTraining.DrillTechniques(style);
        var schedule = techniques.Select(x => new BagRound(BagRound.ComboOf(x), BagTraining.SegmentSeconds(seconds, techniques.Count))).ToList();
        var values = new double[seeds.Count];
        Parallel.For(0, seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = BagTraining.Parallelism }, i =>
        {
            var set = MittSession.Run(style, body, schedule, seeds[i]);
            values[i] = techniques.Average(x => set.EnergyPerThrow(x));
        });
        return values;
    }

    public static double[] EvadeScore(BotStyle style, BodyBuild? body, float seconds, IReadOnlyList<int> seeds)
    {
        ArgumentNullException.ThrowIfNull(seeds);
        var values = new double[seeds.Count];
        Parallel.For(0, seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = BagTraining.Parallelism }, i =>
            values[i] = MittSession.Run(style, body, [new BagRound(DefenseCombo, seconds)], seeds[i]).EvadeRate);
        return values;
    }

    /// <summary>ふつうのセット（7 区切り）の、打った全部あたりのミットのエネルギー [J]。</summary>
    public static double[] SetEnergy(BotStyle style, BodyBuild? body, float seconds, IReadOnlyList<int> seeds)
    {
        ArgumentNullException.ThrowIfNull(seeds);
        var values = new double[seeds.Count];
        Parallel.For(0, seeds.Count, new ParallelOptions { MaxDegreeOfParallelism = BagTraining.Parallelism }, i =>
            values[i] = MittSession.Run(style, body, BagRound.Standard(seconds / 2f), seeds[i]).EnergyPerThrow());
        return values;
    }

    public static Run Train(BotStyle style, BodyBuild? body, int steps, int evals, int heldOut, float seconds, int seed, Action<string>? log = null)
    {
        var punches = new PunchTrainer(style, seed);
        var defenses = new DefenseTrainer(style, seed + 1);
        var personality = punches.Personality;
        var chooser = new Random(unchecked((seed * 7919) + 3));
        var defenseSeconds = seconds * 1.6f;
        // 練習の前に、返しに対して実際に出る守りを数える（使わない守りの値は動かしても点が変わらない）。
        var usage = new Dictionary<Defense, int>();
        foreach (var s in Enumerable.Range((seed * 1000) + 900, 4))
        {
            foreach (var (d, n) in MittSession.Run(style, body, [new BagRound(DefenseCombo, defenseSeconds)], s).Defenses)
            {
                usage[d] = usage.GetValueOrDefault(d) + n;
            }
        }

        defenses.Usage = usage;
        log?.Invoke($"[mitts] 返しに出た守り: {string.Join(" ", usage.OrderByDescending(p => p.Value).ThenBy(p => p.Key).Select(p => $"{p.Key}:{p.Value}"))}");
        var held = Enumerable.Range((seed * 1000) + 700, heldOut).ToList();
        var list = new List<MittStep>();
        for (var i = 1; i <= steps; i++)
        {
            var stepSeeds = Enumerable.Range((seed * 100_000) + 50_000 + (i * evals), evals).ToList();
            if (chooser.NextSingle() < personality.DefenseShare)
            {
                var p = defenses.Propose();
                var before = defenses.Current;
                var candidate = defenses.Candidate(p);
                var a = EvadeScore(before, body, defenseSeconds, stepSeeds);
                var b = EvadeScore(candidate, body, defenseSeconds, stepSeeds);
                var trial = defenses.Decide(i, p, a, b);
                PairedResult? check = null;
                if (trial.Accepted)
                {
                    punches.Rebase(defenses.Current);
                    check = PairedEvaluation.Confirm(s => EvadeScore(candidate, body, defenseSeconds, s), s => EvadeScore(before, body, defenseSeconds, s), held);
                }

                list.Add(new MittStep(i, "守り", TrainingLabels.DefenseValue(p.Defense, p.Value), p.From, p.To, trial.Before, trial.After, trial.Accepted, check,
                    new TrainingChange(TrainingChange.Defense, p.Defense?.ToString(), p.Value, p.From, p.To)));
            }
            else
            {
                var p = punches.Propose();
                var before = punches.Current;
                var candidate = punches.Candidate(p);
                var a = EnergyScore(before, body, p.Technique, seconds, stepSeeds);
                var b = EnergyScore(candidate, body, p.Technique, seconds, stepSeeds);
                var trial = punches.Decide(i, p, a, b);
                PairedResult? check = null;
                if (trial.Accepted)
                {
                    defenses.Rebase(punches.Current);
                    check = PairedEvaluation.Confirm(s => EnergyScore(candidate, body, p.Technique, seconds, s), s => EnergyScore(before, body, p.Technique, seconds, s), held);
                }

                list.Add(new MittStep(i, "拳", TrainingLabels.PunchValue(p.Technique, p.Value), p.From, p.To, trial.Before, trial.After, trial.Accepted, check,
                    new TrainingChange(TrainingChange.Punch, p.Technique?.ToString(), p.Value, p.From, p.To)));
            }

            var s = list[^1];
            log?.Invoke(string.Create(CultureInfo.InvariantCulture,
                $"[mitts] {i}/{steps} {s.Kind} {s.What} {s.From:0.000} → {s.To:0.000}: {s.Before:0.000} → {s.After:0.000} {(s.Accepted ? "採る" : "戻す")}{(s.HeldOut is { } r ? $"（使わなかった種: {r.MeanDiff:+0.000;-0.000} [{r.CiLow:0.000}〜{r.CiHigh:0.000}]）" : "")}"));
        }

        var final = (punches.Current with { Defenses = defenses.Current.Defenses, DefenseRate = defenses.Current.DefenseRate }).Validated();
        var evade = PairedEvaluation.Confirm(s => EvadeScore(final, body, defenseSeconds, s), s => EvadeScore(punches.Initial, body, defenseSeconds, s), held);
        var energy = PairedEvaluation.Confirm(s => SetEnergy(final, body, seconds, s), s => SetEnergy(punches.Initial, body, seconds, s), held);
        log?.Invoke($"[mitts] 使わなかった種で、かわした割合: {evade}");
        log?.Invoke($"[mitts] 使わなかった種で、ミットのエネルギー（1 セット）: {energy}");
        var punchChanges = punches.Changes();
        var defenseChanges = defenses.Changes();
        var growth = new List<string>();
        growth.AddRange(punchChanges.Select(c => string.Create(CultureInfo.InvariantCulture, $"{TrainingLabels.PunchValue(c.Technique, c.Value)} {c.Before:0.00} → {c.After:0.00}")));
        growth.AddRange(defenseChanges.Select(c => string.Create(CultureInfo.InvariantCulture, $"{TrainingLabels.DefenseValue(c.Defense, c.Value)} {c.Before:0.00} → {c.After:0.00}")));
        var changes = new List<TrainingChange>();
        changes.AddRange(punchChanges.Select(c => new TrainingChange(TrainingChange.Punch, c.Technique?.ToString(), c.Value, c.Before, c.After)));
        changes.AddRange(defenseChanges.Select(c => new TrainingChange(TrainingChange.Defense, c.Defense?.ToString(), c.Value, c.Before, c.After)));
        return new Run(punches.Initial, final, list, evade, energy, growth, seconds, evals, heldOut, changes, held);
    }

    /// <summary>
    /// キャラのファイルへ書く分: 使わなかった種でも良かった一歩だけを重ね、返しをかわした割合と 1 セットのミットのエネルギーを使わなかった種で前後に比べる
    /// （全部の一歩が持ちこたえたなら練習の比べ直し <see cref="Run.Evade"/>・<see cref="Run.Energy"/> をそのまま使う）。
    /// </summary>
    public static TrainingOutcome Outcome(Run run, BodyBuild? body)
    {
        ArgumentNullException.ThrowIfNull(run);
        var (kept, changes) = TrainingOutcome.Compose(run.Initial, run.Steps.Where(s => s.Holds).Select(s => s.Change));
        var measures = new List<TrainingMeasure>();
        if (changes.Count > 0)
        {
            var sameAsRun = kept.ToJson() == run.Final.ToJson();
            var defenseSeconds = run.Seconds * 1.6f;
            var evade = sameAsRun ? run.Evade
                : PairedEvaluation.Confirm(s => EvadeScore(kept, body, defenseSeconds, s), s => EvadeScore(run.Initial, body, defenseSeconds, s), run.HeldOut);
            var energy = sameAsRun ? run.Energy
                : PairedEvaluation.Confirm(s => SetEnergy(kept, body, run.Seconds, s), s => SetEnergy(run.Initial, body, run.Seconds, s), run.HeldOut);
            measures.Add(new TrainingMeasure("mittEvadeRate", null, "ratio", evade));
            measures.Add(new TrainingMeasure("mittEnergyPerThrow", null, "J", energy));
        }

        return new TrainingOutcome(run.Initial, kept, changes, measures, run.Steps.Count, run.Steps.Count(s => s.Accepted), run.Steps.Count(s => s.Holds), run.HeldOut);
    }
}

/// <summary>練習の結果を教育（キャラのファイルの <c>education.style</c>）の差分にする（教科書のスタイルの JSON と同じ形: <c>{"Punches": {"Cross": {"StepIn": 0.43}}}</c>）。</summary>
public static class TrainingEducation
{
    /// <summary>
    /// 変わった値の差分: 技ごとの値は <c>Punches.&lt;技&gt;.&lt;値&gt;</c>、守りごとの値は <c>Defenses.&lt;守り&gt;.&lt;値&gt;</c>、どちらでもない値はスタイルの一番上。
    /// 値は練習の後の値（丸めない）。
    /// </summary>
    public static JsonObject Delta(IEnumerable<TrainingChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        var delta = new JsonObject();
        foreach (var c in changes)
        {
            var value = c.After; // 丸めない（読み直したスタイルが練習の後と同じ値になる: float の最短の往復表記）
            if (c.Part is null)
            {
                delta[c.Value] = value;
                continue;
            }

            var group = c.Side == TrainingChange.Defense ? "Defenses" : "Punches";
            var book = delta[group] as JsonObject ?? new JsonObject();
            delta[group] = book;
            var move = book[c.Part] as JsonObject ?? new JsonObject();
            book[c.Part] = move;
            move[c.Value] = value;
        }

        return delta;
    }

    /// <summary><paramref name="layer"/> を <paramref name="into"/> に深く重ねる（オブジェクトは中まで、値は上書き）。<paramref name="into"/> は書き換えず新しい物を返す。</summary>
    public static JsonObject Merge(JsonObject into, JsonObject layer)
    {
        ArgumentNullException.ThrowIfNull(into);
        ArgumentNullException.ThrowIfNull(layer);
        var result = (JsonObject)into.DeepClone();
        foreach (var (key, value) in layer)
        {
            result[key] = result[key] is JsonObject inner && value is JsonObject innerLayer ? Merge(inner, innerLayer) : value?.DeepClone();
        }

        return result;
    }
}
