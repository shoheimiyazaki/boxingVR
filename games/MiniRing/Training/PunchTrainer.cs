using MiniRing.Bots;

namespace MiniRing.Training;

/// <summary>技の値の名前で読み書きする（<see cref="PunchRanges.Tunable"/> の名前）。</summary>
public static class PunchMoveValues
{
    public static float Get(PunchMove move, string name) => name switch
    {
        nameof(PunchMove.Lateral) => move.Lateral,
        nameof(PunchMove.Low) => move.Low,
        nameof(PunchMove.Overshoot) => move.Overshoot,
        nameof(PunchMove.Duration) => move.Duration,
        nameof(PunchMove.HeadShiftX) => move.HeadShiftX,
        nameof(PunchMove.HeadShiftY) => move.HeadShiftY,
        nameof(PunchMove.HeadShiftZ) => move.HeadShiftZ,
        nameof(PunchMove.StepIn) => move.StepIn,
        nameof(PunchMove.Sweep) => move.Sweep,
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "練習で動かせる技の値ではありません。"),
    };

    public static PunchMove With(PunchMove move, string name, float value) => name switch
    {
        nameof(PunchMove.Lateral) => move with { Lateral = value },
        nameof(PunchMove.Low) => move with { Low = value },
        nameof(PunchMove.Overshoot) => move with { Overshoot = value },
        nameof(PunchMove.Duration) => move with { Duration = value },
        nameof(PunchMove.HeadShiftX) => move with { HeadShiftX = value },
        nameof(PunchMove.HeadShiftY) => move with { HeadShiftY = value },
        nameof(PunchMove.HeadShiftZ) => move with { HeadShiftZ = value },
        nameof(PunchMove.StepIn) => move with { StepIn = value },
        nameof(PunchMove.Sweep) => move with { Sweep = value },
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "練習で動かせる技の値ではありません。"),
    };

    public static ValueRange Range(string name) => PunchRanges.Tunable.FirstOrDefault(r => r.Name == name) is { Name: not null } range
        ? range
        : throw new ArgumentOutOfRangeException(nameof(name), name, "練習で動かせる技の値ではありません。");

    /// <summary>スタイルの技 <paramref name="technique"/> の値 <paramref name="name"/> を <paramref name="value"/> にしたスタイル（範囲へ収める: <see cref="BotStyle.Validated"/>）。</summary>
    public static BotStyle With(BotStyle style, Technique technique, string name, float value)
        => (style with { Punches = style.Punches.With(technique, With(style.Punches.MoveOf(technique), name, value)) }).Validated();

    /// <summary>日本語の名前（HUD・報告）。</summary>
    public static string Label(string name) => name switch
    {
        nameof(PunchMove.Lateral) => "溜めの横",
        nameof(PunchMove.Low) => "溜めの低さ",
        nameof(PunchMove.Overshoot) => "打ち抜き",
        nameof(PunchMove.Duration) => "技の時間",
        nameof(PunchMove.HeadShiftX) => "頭の横",
        nameof(PunchMove.HeadShiftY) => "頭の上下",
        nameof(PunchMove.HeadShiftZ) => "頭の前",
        nameof(PunchMove.StepIn) => "踏み込み",
        nameof(PunchMove.Sweep) => "振り抜き",
        _ => name,
    };
}

/// <summary>練習の一歩の候補: 技 <paramref name="Technique"/> の値 <paramref name="Value"/> を <paramref name="From"/> から <paramref name="To"/> へ（技が null なら技ごとでないスタイルの値: <see cref="StyleTraining.PunchSide"/>）。</summary>
public readonly record struct TrainingProposal(Technique? Technique, string Value, float From, float To);

/// <summary>練習の一歩の結果（育ちの記録の 1 行）。<paramref name="Before"/>・<paramref name="After"/> は同じ種で測った点の平均（前の値・候補の値）。</summary>
public sealed record TrainingTrial(int Index, TrainingProposal Proposal, double Before, double After, bool Accepted);

/// <summary>
/// 練習の一歩を選ぶ（docs/plans/BOXER_TRAINING_PLAN.md §1.2）。点を測る関数は外から渡す（袋・ミット）。ここが決めるのは「どの技のどの値を、どちらへ、どれだけ動かすか」と「採るか」だけで、
/// 技の種類で分けない 1 つの式（個性 <see cref="TrainingStyle"/> の重みで選び、範囲の内で一歩、同じ種の点が慎重さの分だけ良くなれば採る）。
/// 変えるのはスタイルの拳の技の値（<see cref="BotStyle.Punches"/>）だけで、体（筋力・質量・材料）には触れない（CLAUDE.md §1.8）。乱数は種付き（§1.6）。
/// </summary>
public sealed class PunchTrainer
{
    private readonly Random _random;
    private readonly TrainingStyle _personality;
    private TrainingProposal? _last;
    private float _lastStep;
    private bool _lastAccepted;
    private int _tries;

    public PunchTrainer(BotStyle style, int seed)
    {
        ArgumentNullException.ThrowIfNull(style);
        Current = style.Validated();
        Initial = Current;
        _personality = (Current.Training ?? TrainingStyle.Default).Validated();
        _random = new Random(seed);
    }

    /// <summary>練習の前のスタイル。</summary>
    public BotStyle Initial { get; }

    /// <summary>今のスタイル（採った一歩を全部入れたもの）。</summary>
    public BotStyle Current { get; private set; }

    public TrainingStyle Personality => _personality;

    /// <summary>今のスタイルを差し替える（守りの練習が採った一歩を入れる。拳の技の値と打つ間合いはこちらの今の値のまま）。</summary>
    public void Rebase(BotStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        Current = (style with { Punches = Current.Punches, AttackRange = Current.AttackRange }).Validated();
    }

    /// <summary>スタイルの値（技 <paramref name="technique"/> の値か、技が null なら技ごとでない値）。</summary>
    public static float ValueOf(BotStyle style, Technique? technique, string name)
        => technique is { } t ? PunchMoveValues.Get(style.Punches.MoveOf(t), name) : StyleTraining.Get(style, name);

    /// <summary>値の範囲（技の値か、技ごとでない値）。</summary>
    public static ValueRange RangeOf(Technique? technique, string name)
        => technique is null ? StyleTraining.Range(name) : PunchMoveValues.Range(name);

    /// <summary>次の一歩の候補。前の一歩が採られたら同じ値を同じ向きへもう一歩、断られたら頑固さの回数まで向きを変えて半分の歩、それ以外は個性の重みで選び直す。</summary>
    public TrainingProposal Propose()
    {
        if (_last is { } last && (_lastAccepted || _tries < _personality.Stubbornness))
        {
            var direction = MathF.Sign(last.To - last.From);
            var step = _lastAccepted ? _lastStep : -0.5f * _lastStep;
            if (!_lastAccepted)
            {
                _tries++;
            }

            var from = ValueOf(Current, last.Technique, last.Value);
            var to = RangeOf(last.Technique, last.Value).Clamp(from + (direction * step), from);
            if (MathF.Abs(to - from) > 1e-6f)
            {
                _lastStep = MathF.Abs(step);
                return Remember(new TrainingProposal(last.Technique, last.Value, from, to));
            }
        }

        _tries = 0;
        return Fresh();
    }

    /// <summary>候補を入れたスタイル。</summary>
    public BotStyle Candidate(TrainingProposal proposal) => proposal.Technique is { } technique
        ? PunchMoveValues.With(Current, technique, proposal.Value, proposal.To)
        : StyleTraining.With(Current, proposal.Value, proposal.To);

    /// <summary>
    /// 採るか: 同じ種で測った点（種ごと、同じ並び）の差 d_i = 候補 − 前 の平均が正で、その標準誤差の慎重さ倍を越えるとき
    /// （種ごとのばらつきより小さい伸びは偶然かもしれないので採らない。慎重な人ほど確かな伸びだけを採る）。
    /// </summary>
    public bool Accepts(IReadOnlyList<double> before, IReadOnlyList<double> after) => Gate(before, after, _personality.Caution);

    /// <summary>採る門の式（拳・守りの練習で共通）: 同じ種の差の平均が正で、その標準誤差の <paramref name="caution"/> 倍を越える。</summary>
    public static bool Gate(IReadOnlyList<double> before, IReadOnlyList<double> after, float caution)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        if (before.Count != after.Count || before.Count < 2)
        {
            throw new ArgumentException("前と候補は同じ種の並びで 2 つ以上測ってください。", nameof(after));
        }

        var n = before.Count;
        var diffs = new double[n];
        for (var i = 0; i < n; i++)
        {
            diffs[i] = after[i] - before[i];
        }

        var mean = diffs.Average();
        var variance = diffs.Sum(d => (d - mean) * (d - mean)) / (n - 1);
        var standardError = Math.Sqrt(variance / n);
        return mean > 0d && mean > caution * standardError;
    }

    /// <summary>測った結果（種ごとの点、同じ並び）で決める（採ったら今のスタイルを進める）。</summary>
    public TrainingTrial Decide(int index, TrainingProposal proposal, IReadOnlyList<double> before, IReadOnlyList<double> after)
    {
        var accepted = Accepts(before, after);
        if (accepted)
        {
            Current = Candidate(proposal);
            _tries = 0;
        }

        _lastAccepted = accepted;
        return new TrainingTrial(index, proposal, before.Average(), after.Average(), accepted);
    }

    /// <summary>練習の前から変わった値（技・値の名前・前・後。技が null なら技ごとでない値）。</summary>
    public IReadOnlyList<(Technique? Technique, string Value, float Before, float After)> Changes()
    {
        var list = new List<(Technique?, string, float, float)>();
        foreach (var name in StyleTraining.PunchSide)
        {
            var before = StyleTraining.Get(Initial, name);
            var after = StyleTraining.Get(Current, name);
            if (before != after)
            {
                list.Add((null, name, before, after));
            }
        }

        foreach (var technique in Enum.GetValues<Technique>())
        {
            foreach (var range in PunchRanges.Tunable)
            {
                var before = PunchMoveValues.Get(Initial.Punches.MoveOf(technique), range.Name);
                var after = PunchMoveValues.Get(Current.Punches.MoveOf(technique), range.Name);
                if (before != after)
                {
                    list.Add((technique, range.Name, before, after));
                }
            }
        }

        return list;
    }

    private TrainingProposal Fresh()
    {
        var pairs = new List<(Technique? Technique, string Value, float Weight)>();
        var focusSum = 0f;
        foreach (var technique in Enum.GetValues<Technique>())
        {
            var focus = _personality.FocusOf(technique);
            if (focus <= 0f || technique == Technique.Feint)
            {
                continue;
            }

            focusSum += focus;
            foreach (var range in PunchRanges.Tunable)
            {
                var weight = focus * _personality.ValueWeight(range.Name);
                if (weight > 0f)
                {
                    pairs.Add((technique, range.Name, weight));
                }
            }
        }

        // 技ごとでない値（打つ間合い）は鍛える技の全部に効くので、その重み × 技の重みの和（技 1 つの値と同じ尺度）。
        foreach (var name in StyleTraining.PunchSide)
        {
            var weight = focusSum * _personality.ValueWeight(name);
            if (weight > 0f)
            {
                pairs.Add((null, name, weight));
            }
        }

        if (pairs.Count == 0)
        {
            throw new InvalidOperationException("練習の個性に、鍛える技と値が 1 つもありません（Focus・Values の重みがすべて 0）。");
        }

        // 重みに比例して選ぶ（種付きの乱数）。端に張り付いていて動けない向きは逆へ。
        for (var attempt = 0; attempt < 32; attempt++)
        {
            var pick = _random.NextSingle() * pairs.Sum(p => p.Weight);
            var chosen = pairs[^1];
            foreach (var p in pairs)
            {
                pick -= p.Weight;
                if (pick <= 0f)
                {
                    chosen = p;
                    break;
                }
            }

            var range = RangeOf(chosen.Technique, chosen.Value);
            var from = ValueOf(Current, chosen.Technique, chosen.Value);
            var step = _personality.Step * (range.Max - range.Min);
            var direction = _random.NextSingle() < 0.5f ? -1f : 1f;
            var to = range.Clamp(from + (direction * step), from);
            if (MathF.Abs(to - from) < 1e-6f)
            {
                to = range.Clamp(from - (direction * step), from);
            }

            if (MathF.Abs(to - from) > 1e-6f)
            {
                _lastStep = step;
                return Remember(new TrainingProposal(chosen.Technique, chosen.Value, from, to));
            }
        }

        throw new InvalidOperationException("練習で動かせる値がありません（範囲の幅が 0）。");
    }

    private TrainingProposal Remember(TrainingProposal proposal)
    {
        _last = proposal;
        _lastAccepted = false;
        return proposal;
    }
}
