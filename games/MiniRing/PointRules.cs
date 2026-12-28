namespace MiniRing;

/// <summary>
/// 有効打突の 1 つの的（面・小手・胴・突き）: 当たった所（<paramref name="Zones"/>、<paramref name="Parts"/> があればその部位だけ）と、
/// 斬る打ちか突きか（<paramref name="Thrust"/>）。画面の言葉は <paramref name="Name"/>。
/// <paramref name="MinFlankDegrees"/> は、体の正面から回り込んだ角の下限 [度]（胴は右胴・左胴 = 脇だけで、胸の正面は取らない。0 なら問わない）。
/// <paramref name="MaxDownDegrees"/> は、振りの向きが水平から下へ傾く角の上限 [度]（胴は横へ払う打ち。頭を外れて脇に落ちた面を胴に数えない。90 なら問わない）。
/// </summary>
public sealed record PointTarget(string Name, IReadOnlyList<HitZone> Zones, bool Thrust = false, IReadOnlyList<BodyPartKind>? Parts = null, float MinFlankDegrees = 0f, float MaxDownDegrees = 90f)
{
    /// <summary>中身で比べる（並びも。決まりを記録から読み直しても同じ値になる）。</summary>
    public bool Equals(PointTarget? other) => other is not null && Name == other.Name && Thrust == other.Thrust && MinFlankDegrees == other.MinFlankDegrees && MaxDownDegrees == other.MaxDownDegrees && Zones.SequenceEqual(other.Zones)
        && (Parts ?? []).SequenceEqual(other.Parts ?? []);

    public override int GetHashCode() => HashCode.Combine(Name, Thrust, Zones.Count, Parts?.Count ?? 0, MinFlankDegrees, MaxDownDegrees);
}

/// <summary>武器が相手に触れた 1 回の、審判が見る量。</summary>
/// <param name="Zone">当たった所。</param>
/// <param name="Part">当たった部位。</param>
/// <param name="Speed">当たった点の速さ [m/s]。</param>
/// <param name="FromTip">切っ先から当たった点までの長さ [m]。</param>
/// <param name="EdgeDegrees">刃の向きと振りの向きの角 [度]（刃筋。0 = まっすぐ刃で、90 = 平打ち）。</param>
/// <param name="AxisDegrees">刀身の向きと振りの向きの角 [度]（0 = まっすぐ突き、90 = 斬り）。</param>
/// <param name="FlankDegrees">当たった点が、胸の正面から左右どちらかへ回り込んだ角 [度]（0 = 正面、90 = 真横、180 = 背中）。</param>
/// <param name="DownDegrees">振りの向きが水平から下へ傾く角 [度]（0 = 水平の払い、90 = 真下、負は振り上げ）。</param>
public readonly record struct StrikeReading(HitZone Zone, BodyPartKind Part, float Speed, float FromTip, float EdgeDegrees, float AxisDegrees, float FlankDegrees, float DownDegrees);

/// <summary>
/// 有効打突で一本を取り合う決まり（剣道の三本勝負、docs/KENDO.md）。審判の判定の線で、体・当たりの物理は変えない。
/// 線は竹刀どうしの試合の当たりを測って引き、木刀でも振った打ちが通ることを確かめた（KendoStrikeProbe、docs/KENDO.md）: 振った打ちは 8〜25 m/s で刃筋 5〜34°、触れただけ・押し当ては 1〜7 m/s で刃筋がばらばら。
/// </summary>
/// <param name="Targets">一本になる的。</param>
public sealed record PointRules(IReadOnlyList<PointTarget> Targets)
{
    /// <summary>勝ちに要る本数（三本勝負の 2 本）。</summary>
    public int Points { get; init; } = 2;

    /// <summary>打突部の長さ [m]: 切っ先からここまでで打てば有効。物打ち（中結から先 0.29 m）に、踏み込みが深いときの余りを足した値。</summary>
    public float StrikeLength { get; init; } = 0.45f;

    /// <summary>斬る打ちの速さの下限 [m/s]。</summary>
    public float MinSpeed { get; init; } = 8f;

    /// <summary>突きの速さの下限 [m/s]（腕を伸ばすだけなので振りより遅い）。</summary>
    public float ThrustMinSpeed { get; init; } = 4f;

    /// <summary>刃筋の許す角 [度]。</summary>
    public float EdgeDegrees { get; init; } = 45f;

    /// <summary>突きとみなす、刀身の向きと動きの向きの角の上限 [度]。</summary>
    public float ThrustDegrees { get; init; } = 30f;

    /// <summary>相打ちの間 [s]: 先の一本からこの間に返った一本は同時とみなし、両方とも取らない。</summary>
    public float AiuchiSeconds { get; init; } = 0.1f;

    /// <summary>開始線へ戻る時間の上限 [s]（着いて構えれば、それより早く始める）。</summary>
    public float ResetSeconds { get; init; } = 10f;

    /// <summary>「やめ」から「始め」までの、いちばん短い間 [s]。</summary>
    public float ReadySeconds { get; init; } = 2.5f;

    /// <summary>相手に一本を与える反則の数。</summary>
    public int FoulLimit { get; init; } = 2;

    /// <summary>
    /// 撲刀（VKF）の線: 面・小手・胴・突き。試合は団体のファイル（<c>Orgs/vkf.json</c> の <c>points</c>）を読み、これは団体を持たない所（スタジオの試し切り）が使う。
    /// 同じ値であることを <c>SwingDraftTests</c> が確かめる。
    /// </summary>
    public static PointRules Bokuto { get; } = new(
    [
        new PointTarget("MEN", [HitZone.Head, HitZone.Temple]),
        new PointTarget("KOTE", [HitZone.Guard]),
        new PointTarget("DO", [HitZone.Liver, HitZone.SolarPlexus, HitZone.Body], Parts: [BodyPartKind.Chest, BodyPartKind.Abdomen], MinFlankDegrees: 45f, MaxDownDegrees: 45f),
        new PointTarget("TSUKI", [HitZone.Neck, HitZone.Chin], Thrust: true),
    ]);

    /// <summary>この当たりが取る的。一本にならなければ null。</summary>
    public PointTarget? Judge(in StrikeReading strike)
    {
        if (!(strike.FromTip <= StrikeLength))
        {
            return null;
        }

        var thrust = strike.AxisDegrees <= ThrustDegrees;
        if (thrust ? strike.Speed < ThrustMinSpeed : strike.Speed < MinSpeed || strike.EdgeDegrees > EdgeDegrees)
        {
            return null;
        }

        foreach (var target in Targets)
        {
            if (target.Thrust == thrust && target.Zones.Contains(strike.Zone) && (target.Parts is null || target.Parts.Contains(strike.Part))
                && strike.FlankDegrees >= target.MinFlankDegrees && strike.DownDegrees <= target.MaxDownDegrees)
            {
                return target;
            }
        }

        return null;
    }

    /// <summary>
    /// 「やめ」で時計の止まる時間の合計の上限 [s]: 一本ごと（両者で 2 × 本数 − 1 回まで）・一本になる前の反則・延長の始まり・ダウンの後（1 ラウンドに <see cref="DownsPerRound"/> 回を見込む）のたびに、長くて <see cref="ResetSeconds"/>。
    /// 試合を回す側が「終わらない試合」を打ち切る時刻に足す（<see cref="MatchRules.TotalSeconds"/>）。
    /// </summary>
    public float MaxResetSeconds(int rounds) => (((((2 * Points) - 1) * FoulLimit) + (2 * (FoulLimit - 1)) + Math.Max(0, rounds - 1) + (DownsPerRound * rounds)) * ResetSeconds);

    /// <summary>打ち切りの時刻の見積もりに使う、1 ラウンドのダウンの数。1 回に数えと「やめ」で 10 秒以上かかるので、60 秒の間にこれより多くはまず続かない。試合の決まりではない。</summary>
    private const int DownsPerRound = 3;

    /// <summary>値の検査（壊れた団体のファイル・記録を断る）。</summary>
    public void Validate()
    {
        if (Targets is not { Count: > 0 } || Targets.Any(t => string.IsNullOrWhiteSpace(t.Name) || t.Zones is not { Count: > 0 } || t.MinFlankDegrees is not (>= 0f and < 180f) || t.MaxDownDegrees is not (> 0f and <= 90f)))
        {
            throw new ArgumentException("points.targets は 1 つ以上、それぞれ name と zones を書いてください（minFlankDegrees は 0 以上 180 未満、maxDownDegrees は 0 より大きく 90 以下）。");
        }

        if (Points < 1 || FoulLimit < 1 || !(StrikeLength > 0f) || !(MinSpeed >= 0f) || !(ThrustMinSpeed >= 0f) || EdgeDegrees is not (> 0f and <= 180f)
            || ThrustDegrees is not (>= 0f and <= 90f) || !(AiuchiSeconds >= 0f) || !(ReadySeconds >= 0f) || !(ResetSeconds >= ReadySeconds))
        {
            throw new ArgumentException("points の値が範囲の外です（points・foulLimit は 1 以上、角は度、resetSeconds は readySeconds 以上）。");
        }
    }

    public bool Equals(PointRules? other) => other is not null && Targets.SequenceEqual(other.Targets) && Values == other.Values;

    public override int GetHashCode() => HashCode.Combine(Targets.Count, Values);

    private (int, float, float, float, float, float, float, (float, float, int)) Values =>
        (Points, StrikeLength, MinSpeed, ThrustMinSpeed, EdgeDegrees, ThrustDegrees, AiuchiSeconds, (ResetSeconds, ReadySeconds, FoulLimit));
}

/// <summary>審判の宣告 1 回（一本・反則・相打ち）。</summary>
/// <param name="Fighter">一本を取った側・反則をした側。相打ちは null。</param>
/// <param name="Name">的の名前（<see cref="PointTarget.Name"/>）か、反則の理由（"DROP"・"OUT"）、"HANSOKU"（反則の一本）、"AIUCHI"。</param>
/// <param name="Point">一本か（反則そのもの・相打ちは false）。</param>
/// <param name="Time">試合の時間 [s]。</param>
/// <param name="Round">本戦 1、延長 2..。</param>
public sealed record PointCall(Fighter? Fighter, string Name, bool Point, float Time, int Round);
