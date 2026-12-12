namespace MiniRing.Bots;

/// <summary>
/// 練習の個性（docs/plans/BOXER_TRAINING_PLAN.md §1.1、<see cref="BotStyle.Training"/>）: 何を鍛えたがるか・一歩の大きさ・頑固さ・慎重さ。
/// 練習（サンドバッグ・ミット）で技の値を動かすときの選び方だけを決める（入力の側。体の強さは変えない: CLAUDE.md §1.8）。試合の判断には響かない。
/// 同じ練習でも人ごとに違う値が動き、違う育ち方になる。
/// </summary>
public sealed record TrainingStyle
{
    /// <summary>
    /// 鍛えたい技の重み（<see cref="Technique"/> の名前 → 重み）。書いていない技は 0。null か空なら、袋で単発に打つ 6 つ
    /// （ジャブ・ストレート・左右のフック・左右のアッパー）に 1 ずつ。
    /// </summary>
    public IReadOnlyDictionary<string, float>? Focus { get; init; }

    /// <summary>
    /// 動かしたい技の値の重み（<see cref="PunchRanges.Tunable"/> の名前と、技ごとでない打つ間合い <c>AttackRange</c>（<see cref="StyleTraining.PunchSide"/>）→ 重み）。書いていない値は 0。null か空なら全部に 1。
    /// 打つ間合いはどの技にも効くので、選ぶ重みは この値 × 鍛える技の重みの和。
    /// 例: 踏み込み（StepIn）と頭の前（HeadShiftZ）を好む人は体重を前へ乗せる方へ、溜め（Lateral・Low）を好む人は大きく振る方へ育つ。
    /// </summary>
    public IReadOnlyDictionary<string, float>? Values { get; init; }

    /// <summary>一歩の大きさ（その値の範囲の幅に対する割合）。大きいほど大胆に変え、外れも多い。</summary>
    public float Step { get; init; } = 0.08f;

    /// <summary>頑固さ: 採られなかった値を、向きを変えて半分の歩でもう何回試すか（0 = すぐ別の値へ）。</summary>
    public int Stubbornness { get; init; } = 1;

    /// <summary>
    /// 慎重さ: 採るのに要る点の伸び（同じ種で測った前後の差の平均）を、その標準誤差の何倍とするか。1 = 種ごとのばらつきの 1 標準誤差を越えたら採る。
    /// 慎重な人（2）はゆっくり確かに育ち、大胆な人（0.5）は偶然の伸びも採って速く・ぶれて育つ。
    /// </summary>
    public float Caution { get; init; } = 1f;

    /// <summary>ミット打ちで、守り（返しの拳をかわす）を鍛える一歩の割合（0..1。残りは拳の値）。守りを好む人ほど大きい。</summary>
    public float DefenseShare { get; init; } = 0.5f;

    /// <summary>
    /// 動かしたい守りの値の重み（<see cref="DefenseTraining.Values"/> の名前と、守りごとでない守りの率 <c>DefenseRate</c>（<see cref="StyleTraining.DefenseSide"/>）→ 重み）。書いていない値は 0。null か空なら全部に 1。
    /// 例: 時間（Duration）・追う速さ（Rate）を好む人は間に合わせる方へ、頭の動き（HeadX・HeadY）を好む人は大きく外す方へ、効き目（VsStraight）は選び方を変える。
    /// </summary>
    public IReadOnlyDictionary<string, float>? DefenseValues { get; init; }

    /// <summary>守りの値の重み。</summary>
    public float DefenseValueWeight(string value)
        => DefenseValues is { Count: > 0 } values ? values.GetValueOrDefault(value) : DefenseTraining.Values.Contains(value) || StyleTraining.DefenseSide.Contains(value) ? 1f : 0f;

    /// <summary>既定の個性（どれも 1 の重み・一歩 8 %・頑固さ 1・慎重さ 1 標準誤差）。</summary>
    public static TrainingStyle Default { get; } = new();

    /// <summary>袋で単発に打つ技（<see cref="Focus"/> の既定）。</summary>
    public static IReadOnlyList<Technique> BagTechniques { get; } =
        [Technique.Jab, Technique.Cross, Technique.LeadHook, Technique.RearHook, Technique.LeadUppercut, Technique.RearUppercut];

    /// <summary>技の重み（既定と、書いていない技の 0 を入れた後）。</summary>
    public float FocusOf(Technique technique)
        => Focus is { Count: > 0 } focus ? focus.GetValueOrDefault(technique.ToString()) : BagTechniques.Contains(technique) ? 1f : 0f;

    /// <summary>値の重み。</summary>
    public float ValueWeight(string value)
        => Values is { Count: > 0 } values ? values.GetValueOrDefault(value) : PunchRanges.Tunable.Any(r => r.Name == value) || StyleTraining.PunchSide.Contains(value) ? 1f : 0f;

    /// <summary>範囲へ収め、知らない技・値の名前を断る。</summary>
    public TrainingStyle Validated()
    {
        if (Focus is not null && Focus.Keys.FirstOrDefault(k => !Enum.TryParse<Technique>(k, out _)) is { } badTechnique)
        {
            throw new ArgumentException($"練習の個性の Focus に知らない技 '{badTechnique}' があります。", nameof(Focus));
        }

        if (Values is not null && Values.Keys.FirstOrDefault(k => PunchRanges.Tunable.All(r => r.Name != k) && !StyleTraining.PunchSide.Contains(k)) is { } badValue)
        {
            throw new ArgumentException($"練習の個性の Values に知らない値 '{badValue}' があります（{string.Join(", ", PunchRanges.Tunable.Select(r => r.Name))}）。", nameof(Values));
        }

        if (DefenseValues is not null && DefenseValues.Keys.FirstOrDefault(k => !DefenseTraining.Values.Contains(k) && !StyleTraining.DefenseSide.Contains(k)) is { } badDefense)
        {
            throw new ArgumentException($"練習の個性の DefenseValues に知らない値 '{badDefense}' があります（{string.Join(", ", DefenseTraining.Values)}）。", nameof(DefenseValues));
        }

        static IReadOnlyDictionary<string, float>? Weights(IReadOnlyDictionary<string, float>? w)
            => w?.ToDictionary(p => p.Key, p => float.IsFinite(p.Value) ? MathF.Max(0f, p.Value) : 0f);

        return this with
        {
            Focus = Weights(Focus),
            Values = Weights(Values),
            DefenseValues = Weights(DefenseValues),
            DefenseShare = float.IsFinite(DefenseShare) ? Math.Clamp(DefenseShare, 0f, 1f) : Default.DefenseShare,
            Step = float.IsFinite(Step) ? Math.Clamp(Step, 0.01f, 0.3f) : Default.Step,
            Stubbornness = Math.Clamp(Stubbornness, 0, 5),
            Caution = float.IsFinite(Caution) ? Math.Clamp(Caution, 0f, 4f) : Default.Caution,
        };
    }
}
