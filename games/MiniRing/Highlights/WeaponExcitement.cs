namespace MiniRing.Highlights;

/// <summary>
/// 武器戦の面白さの採点の値（2026-12-12。docs/EXCITEMENT.md §7）。ユーザーの指定:
/// 短すぎず・ダラダラ長すぎず、見どころがあり、メリハリがある。ぎりぎりの回避・間合いの出入り・間合いの中のリスクの高い守り・
/// 守りからの返し・守りをかいくぐる攻め・連続の振り を高く、守らずに突っ込んで先に致命傷を受ける試合を低く。
/// 0..100 の小さな点 5 つ（技・守り・間合い・緩急・ドラマ）の配合に、試合の長さと無謀さを掛ける。値の根拠はコメントと docs/EXCITEMENT.md §7。
/// </summary>
public sealed record WeaponExcitementTuning
{
    public static WeaponExcitementTuning Default { get; } = new();

    // ── 配合（合計 1）──
    public float TechniqueWeight { get; init; } = 0.30f;
    public float DefenseWeight { get; init; } = 0.20f;
    public float RhythmWeight { get; init; } = 0.20f;
    public float PacingWeight { get; init; } = 0.15f;
    public float DramaWeight { get; init; } = 0.15f;

    // ── 飽和（x / (x + 基準) × 100。基準 = 点が 50 になる量）──
    /// <summary>技の点（受け・よけ・返し・連続… の重み × 強さ）/ 分。</summary>
    public float TechniqueRef { get; init; } = 14f;

    /// <summary>守りの点（受け・よけ・逃げ・返し・間合いの中の守り）/ 分。</summary>
    public float DefenseRef { get; init; } = 9f;

    /// <summary>緩急の点（<see cref="Arousal.Score"/>）。</summary>
    public float PacingRef { get; init; } = 20f;

    /// <summary>ドラマの点（<see cref="Drama.Score"/>）。</summary>
    public float DramaRef { get; init; } = 100f;

    /// <summary>技の種類（出来事の種類の数）がこれだけ出れば多彩さの係数が 1。</summary>
    public int VarietyKinds { get; init; } = 6;

    // ── 間合いのメリハリ ──
    /// <summary>間合いの中にいる時間の割合: この範囲で 1（外れると台形で下がる）。</summary>
    public float InShareLow { get; init; } = 0.30f;
    public float InShareHigh { get; init; } = 0.65f;

    /// <summary>出入りの往復（入って出る）/ 分: 下限で 1 に立ち上がり、上限まで 1、その倍で 0。</summary>
    public float CyclesLow { get; init; } = 2f;
    public float CyclesHigh { get; init; } = 8f;

    /// <summary>にらみ合い（間合いの外に居続けた秒）がこれを超えるとメリハリの点を下げ始め、+10 秒で 0 倍。</summary>
    public float StandoffSeconds { get; init; } = 6f;

    /// <summary>くっつきっぱなし（間合いの中に居続けた秒）がこれを超えると下げ始め、+20 秒で 0 倍。</summary>
    public float GlueSeconds { get; init; } = 12f;

    /// <summary>「毎分」の分母の下限 [s]。</summary>
    public float RateFloorSeconds { get; init; } = 30f;

    // ── 試合の長さ ──
    /// <summary>これより短い決着は長さの係数 0（一撃で終わる）。</summary>
    public float ShortSeconds { get; init; } = 6f;

    /// <summary>これ以上で係数 1。</summary>
    public float FullSeconds { get; init; } = 24f;

    /// <summary>これを超えると長さの係数が下がる（ダラダラ）。+60 秒で半分。</summary>
    public float LongSeconds { get; init; } = 75f;

    // ── 無謀さ ──
    /// <summary>無謀な打ち合い（守りなしの被弾 + 相打ち）の割合 1 で総合点に掛かる減り（0.5 = 半分）。</summary>
    public float RecklessPenalty { get; init; } = 0.5f;
}

/// <summary>1 つの武器戦の面白さ（docs/EXCITEMENT.md §7）。</summary>
public sealed record WeaponExcitement(
    float Score, float Technique, float Defense, float Rhythm, float Pacing, float Drama, float Length, float Reckless,
    float Seconds, bool Decided, int Hits, int UndefendedHits, int Trades, float InShare, float CyclesPerMinute, float LongestOut, float LongestIn,
    float TechniquePerMinute, float DefensePerMinute, float BoredShare, IReadOnlyDictionary<HighlightKind, int> Counts)
{
    /// <summary>武器戦の点に数える技の種類（ダウン・骨折などの結果は派手さとして緩急・ドラマの側で拾う）。</summary>
    public static readonly HighlightKind[] TechniqueKinds =
        [HighlightKind.Parry, HighlightKind.Evade, HighlightKind.Withdraw, HighlightKind.Riposte, HighlightKind.Approach, HighlightKind.Combo, HighlightKind.Breakthrough, HighlightKind.CloseDefense];

    private static readonly HighlightKind[] DefenseKinds =
        [HighlightKind.Parry, HighlightKind.Evade, HighlightKind.Withdraw, HighlightKind.Riposte, HighlightKind.CloseDefense];

    /// <summary>緩急の曲線に混ぜる、拳でない結果の出来事（物理から出る・武器でも同じ）。</summary>
    private static readonly HighlightKind[] OutcomeKinds =
        [HighlightKind.Knockdown, HighlightKind.Rise, HighlightKind.KO, HighlightKind.OnePunch, HighlightKind.BoneBreak, HighlightKind.LimbLoss, HighlightKind.VoxelLoss, HighlightKind.Shatter, HighlightKind.HeadSnap];

    /// <param name="match">拳と同じ観測（見込み・ダウン・骨折・切断・結果）。</param>
    /// <param name="weapons">武器戦の観測。</param>
    /// <param name="seconds">観測した秒（決着まで、または上限）。</param>
    /// <param name="decided">上限より前に決着した（死・ラウンドの終わり）。</param>
    /// <param name="tuning">見どころの重み（省略で既定）。</param>
    /// <param name="scoring">採点の値（省略で既定）。</param>
    public static WeaponExcitement From(MatchHighlights match, WeaponHighlights weapons, float seconds, bool decided, ExcitementTuning? tuning = null, WeaponExcitementTuning? scoring = null)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(weapons);
        var t = tuning ?? ExcitementTuning.Default;
        var w = scoring ?? WeaponExcitementTuning.Default;
        var events = match.Events.Where(e => OutcomeKinds.Contains(e.Kind)).Concat(weapons.Events).OrderBy(e => e.Time).ToList();
        var minutes = MathF.Max(seconds, w.RateFloorSeconds) / 60f; // 短い試合の少ない出来事が「毎分」で膨らまないよう、分母に下限
        float Points(IEnumerable<HighlightKind> kinds) => events.Where(e => kinds.Contains(e.Kind)).Sum(e => t.Weights.GetValueOrDefault(e.Kind) * MathF.Min(e.Intensity, t.IntensityCap)) / minutes;
        var techniquePoints = Points(TechniqueKinds);
        var defensePoints = Points(DefenseKinds);
        var kindsSeen = TechniqueKinds.Count(k => events.Any(e => e.Kind == k));
        var variety = 0.5f + (0.5f * MathF.Min(1f, kindsSeen / (float)w.VarietyKinds));
        var technique = Sat(techniquePoints, w.TechniqueRef) * variety;
        var defense = Sat(defensePoints, w.DefenseRef);

        var origin = match.Beliefs.Count > 0 ? match.Beliefs[0].Time : 0f;
        var belief = match.Belief();
        var arousal = Arousal.From(events, belief, origin, seconds, t);
        var drama = Highlights.Drama.From(belief, seconds, t);
        var pacing = Sat(arousal.Score, w.PacingRef);
        var dramaPoints = Sat(drama.Score, w.DramaRef);

        var r = weapons.Rhythm;
        var total = MathF.Max(1e-3f, r.InSeconds + r.OutSeconds);
        var inShare = r.InSeconds / total;
        var cycles = r.Transitions / 2f / (MathF.Max(r.Seconds, 1f) / 60f);
        var rhythm = 100f * Trapezoid(inShare, w.InShareLow, w.InShareHigh, w.InShareLow, 1f - w.InShareHigh)
            * Trapezoid(cycles, w.CyclesLow, w.CyclesHigh, w.CyclesLow, w.CyclesHigh)
            * (1f - Math.Clamp((r.LongestOut - w.StandoffSeconds) / 10f, 0f, 1f))
            * (1f - Math.Clamp((r.LongestIn - w.GlueSeconds) / 20f, 0f, 1f));

        var length = Smooth((seconds - w.ShortSeconds) / (w.FullSeconds - w.ShortSeconds))
            * (1f - (0.5f * Math.Clamp((seconds - w.LongSeconds) / 60f, 0f, 1f)));
        var k = weapons.Reckless;
        var reckless = k.Hits > 0 ? Math.Clamp((0.6f * k.UndefendedHits / k.Hits) + (0.4f * MathF.Min(1f, 2f * k.Trades / k.Hits)), 0f, 1f) : 0f; // 守りなしの被弾 60 % + 相打ち 40 %（相打ちは両側の連なりで 1 回なので 2 倍して割合にする）
        var blend = (w.TechniqueWeight * technique) + (w.DefenseWeight * defense) + (w.RhythmWeight * rhythm) + (w.PacingWeight * pacing) + (w.DramaWeight * dramaPoints);
        var score = blend * length * (1f - (w.RecklessPenalty * reckless));
        var counts = Enum.GetValues<HighlightKind>().ToDictionary(x => x, x => events.Count(e => e.Kind == x));
        return new WeaponExcitement(score, technique, defense, rhythm, pacing, dramaPoints, length, reckless, seconds, decided, k.Hits, k.UndefendedHits, k.Trades,
            inShare, cycles, r.LongestOut, r.LongestIn, techniquePoints, defensePoints, arousal.BoredShare, counts);
    }

    private static float Sat(float x, float reference) => 100f * MathF.Max(0f, x) / (MathF.Max(0f, x) + reference);

    private static float Smooth(float x)
    {
        var c = Math.Clamp(x, 0f, 1f);
        return c * c * (3f - (2f * c));
    }

    /// <summary>台形: [lo, hi] で 1、lo から rise 手前で 0 へ、hi から fall 先で 0 へ（なめらか）。</summary>
    private static float Trapezoid(float x, float lo, float hi, float rise, float fall)
    {
        if (x < lo)
        {
            return Smooth(1f - ((lo - x) / MathF.Max(1e-6f, rise)));
        }

        return x > hi ? Smooth(1f - ((x - hi) / MathF.Max(1e-6f, fall))) : 1f;
    }

    public string Line() =>
        FormattableString.Invariant($"面白さ {Score:0.0}  技 {Technique:0} 守り {Defense:0} 間合い {Rhythm:0} 緩急 {Pacing:0} ドラマ {Drama:0}  長さ {Length:0.00}（{Seconds:0.0} 秒{(Decided ? "・決着" : "・上限")}）無謀 {Reckless:0.00}（守りなし {UndefendedHits}/{Hits}・相打ち {Trades}）  ") +
        FormattableString.Invariant($"間合いの中 {InShare * 100f:0}%・往復 {CyclesPerMinute:0.0}/分・にらみ最長 {LongestOut:0.0} 秒・くっつき最長 {LongestIn:0.0} 秒・退屈 {BoredShare * 100f:0}%  ") +
        string.Join(" ", TechniqueKinds.Append(HighlightKind.Trade).Where(x => Counts.GetValueOrDefault(x) > 0).Select(x => $"{x}={Counts[x]}"));
}
