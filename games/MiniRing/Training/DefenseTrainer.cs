using MiniRing.Bots;

namespace MiniRing.Training;

/// <summary>守りの練習の一歩の候補: 守り <paramref name="Defense"/> の値 <paramref name="Value"/> を <paramref name="From"/> から <paramref name="To"/> へ（守りが null なら守りごとでない値: <see cref="StyleTraining.DefenseSide"/>）。</summary>
public readonly record struct DefenseProposal(Defense? Defense, string Value, float From, float To);

/// <summary>守りの練習の一歩の結果。<paramref name="Before"/>・<paramref name="After"/> は同じ種で測った点（かわせた割合）の平均。</summary>
public sealed record DefenseTrial(int Index, DefenseProposal Proposal, double Before, double After, bool Accepted);

/// <summary>
/// 守り（ミット打ちのトレーナーの返しの拳をかわす）の練習の一歩を選ぶ（docs/plans/BOXER_TRAINING_PLAN.md T2）。<see cref="PunchTrainer"/> と同じ決まり:
/// 個性（<see cref="TrainingStyle.DefenseValues"/>・一歩・頑固さ・慎重さ）の重みで値を選び、範囲の内で一歩、同じ種の差が慎重さの分だけ確かなら採る（<see cref="PunchTrainer.Gate"/>）。
/// 守りの選び: まっすぐの拳に効く（<see cref="DefenseMove.VsStraight"/>）守りほど選ばれやすい（0 の守りも少しは: 効き目を上げて使い始められる）。
/// 変えるのはスタイルの守りの値（<see cref="BotStyle.Defenses"/>）だけ。乱数は種付き。
/// </summary>
public sealed class DefenseTrainer
{
    /// <summary>まっすぐの拳に効かない守りも選ばれる重み（効き目 0 の守りを使い始める一歩の余地）。</summary>
    private const float UnusedWeight = 0.15f;

    private readonly Random _random;
    private readonly TrainingStyle _personality;
    private DefenseProposal? _last;
    private float _lastStep;
    private bool _lastAccepted;
    private int _tries;

    public DefenseTrainer(BotStyle style, int seed)
    {
        ArgumentNullException.ThrowIfNull(style);
        Current = style.Validated();
        Initial = Current;
        _personality = (Current.Training ?? TrainingStyle.Default).Validated();
        _random = new Random(seed);
    }

    public BotStyle Initial { get; }

    /// <summary>
    /// その練習で実際に出た守りの回数（測った物。null なら教科書のまっすぐへの効き目で選ぶ）。使っていない守りの値を動かしても点は変わらない
    /// （試合と同じ決まった計算なので、使わない値は 1 ビットも結果に響かない）ので、出た守りほど選ばれやすくする。
    /// </summary>
    public IReadOnlyDictionary<Defense, int>? Usage { get; set; }

    /// <summary>今のスタイル。拳の練習と交互に進めるときは <see cref="Rebase"/> で拳の側の進みを入れる。</summary>
    public BotStyle Current { get; private set; }

    /// <summary>今のスタイルを差し替える（拳の練習が採った一歩を入れる。守りの値と守りの率はこちらの今の値のまま）。</summary>
    public void Rebase(BotStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        Current = (style with { Defenses = Current.Defenses, DefenseRate = Current.DefenseRate }).Validated();
    }

    /// <summary>スタイルの値（守り <paramref name="defense"/> の値か、守りが null なら守りごとでない値）。</summary>
    public static float ValueOf(BotStyle style, Defense? defense, string name)
        => defense is { } d ? DefenseTraining.Get(style.Defenses.Of(d), name) : StyleTraining.Get(style, name);

    /// <summary>値の範囲。</summary>
    public static ValueRange RangeOf(Defense? defense, string name)
        => defense is null ? StyleTraining.Range(name) : DefenseTraining.Range(name);

    public DefenseProposal Propose()
    {
        if (_last is { } last && (_lastAccepted || _tries < _personality.Stubbornness))
        {
            var direction = MathF.Sign(last.To - last.From);
            var step = _lastAccepted ? _lastStep : -0.5f * _lastStep;
            if (!_lastAccepted)
            {
                _tries++;
            }

            var from = ValueOf(Current, last.Defense, last.Value);
            var to = RangeOf(last.Defense, last.Value).Clamp(from + (direction * step), from);
            if (MathF.Abs(to - from) > 1e-6f)
            {
                _lastStep = MathF.Abs(step);
                return Remember(new DefenseProposal(last.Defense, last.Value, from, to));
            }
        }

        _tries = 0;
        return Fresh();
    }

    public BotStyle Candidate(DefenseProposal proposal) => proposal.Defense is { } defense
        ? DefenseTraining.With(Current, defense, proposal.Value, proposal.To)
        : StyleTraining.With(Current, proposal.Value, proposal.To);

    public DefenseTrial Decide(int index, DefenseProposal proposal, IReadOnlyList<double> before, IReadOnlyList<double> after)
    {
        var accepted = PunchTrainer.Gate(before, after, _personality.Caution);
        if (accepted)
        {
            Current = Candidate(proposal);
            _tries = 0;
        }

        _lastAccepted = accepted;
        return new DefenseTrial(index, proposal, before.Average(), after.Average(), accepted);
    }

    /// <summary>練習の前から変わった守りの値。</summary>
    public IReadOnlyList<(Defense? Defense, string Value, float Before, float After)> Changes()
    {
        var list = new List<(Defense?, string, float, float)>();
        foreach (var name in StyleTraining.DefenseSide)
        {
            var before = StyleTraining.Get(Initial, name);
            var after = StyleTraining.Get(Current, name);
            if (before != after)
            {
                list.Add((null, name, before, after));
            }
        }

        foreach (var defense in DefenseBook.Techniques)
        {
            foreach (var name in DefenseTraining.Values)
            {
                var before = DefenseTraining.Get(Initial.Defenses.Of(defense), name);
                var after = DefenseTraining.Get(Current.Defenses.Of(defense), name);
                if (before != after)
                {
                    list.Add((defense, name, before, after));
                }
            }
        }

        return list;
    }

    private DefenseProposal Fresh()
    {
        var pairs = new List<(Defense? Defense, string Value, float Weight)>();
        var useSum = 0f;
        foreach (var defense in DefenseBook.Techniques)
        {
            var use = Usage is { Count: > 0 } usage
                ? UnusedWeight + (usage.GetValueOrDefault(defense) / (float)Math.Max(1, usage.Values.Sum()))
                : UnusedWeight + Current.Defenses.Of(defense).VsStraight;
            useSum += use;
            foreach (var name in DefenseTraining.Values)
            {
                var weight = use * _personality.DefenseValueWeight(name);
                if (weight > 0f)
                {
                    pairs.Add((defense, name, weight));
                }
            }
        }

        // 守りごとでない値（守りの率）はどの守りにも効くので、その重み × 守りの重みの和（守り 1 つの値と同じ尺度）。
        // 守りを 1 度も出さない人でも選べる（出さないこと自体を変える一歩）。
        foreach (var name in StyleTraining.DefenseSide)
        {
            var weight = useSum * _personality.DefenseValueWeight(name);
            if (weight > 0f)
            {
                pairs.Add((null, name, weight));
            }
        }

        if (pairs.Count == 0)
        {
            throw new InvalidOperationException("練習の個性に、鍛える守りの値が 1 つもありません（DefenseValues の重みがすべて 0）。");
        }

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

            var range = RangeOf(chosen.Defense, chosen.Value);
            var from = ValueOf(Current, chosen.Defense, chosen.Value);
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
                return Remember(new DefenseProposal(chosen.Defense, chosen.Value, from, to));
            }
        }

        throw new InvalidOperationException("守りの練習で動かせる値がありません。");
    }

    private DefenseProposal Remember(DefenseProposal proposal)
    {
        _last = proposal;
        _lastAccepted = false;
        return proposal;
    }
}
