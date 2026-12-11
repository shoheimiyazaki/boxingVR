namespace MiniRing.Bots;

/// <summary>
/// 練習で動かす、技ごとでないスタイルの値（docs/plans/BOXER_TRAINING_PLAN.md「間合いと守りの率」）:
/// 打つ間合い（<see cref="BotStyle.AttackRange"/>: どこまで寄って打つか）は拳の側（袋・ミットのエネルギーへ）、
/// 守りの率（<see cref="BotStyle.DefenseRate"/>: 来た拳を守る割合）は守りの側（返しをかわした割合へ）。
/// どちらも判断・入力の側の値で、体の強さは変えない（CLAUDE.md §1.8）。範囲は <see cref="BotStyle.Validated"/> と同じ。
/// </summary>
public static class StyleTraining
{
    /// <summary>拳の練習で動かせる、技ごとでない値。</summary>
    public static IReadOnlyList<string> PunchSide { get; } = [nameof(BotStyle.AttackRange)];

    /// <summary>守りの練習で動かせる、守りごとでない値。</summary>
    public static IReadOnlyList<string> DefenseSide { get; } = [nameof(BotStyle.DefenseRate)];

    /// <summary>
    /// 範囲: 打つ間合いは胸と胸の 0.7〜1.3 腕（届く間合いの長さ。<see cref="BotStyle.Validated"/> の幅）、
    /// 守りの率は 0〜<see cref="BotStyle.MaxDefenseRate"/>（全部を守る人はいない: 読み違い・間に合わない分）。
    /// </summary>
    public static ValueRange Range(string name) => name switch
    {
        nameof(BotStyle.AttackRange) => new(name, 0.666f, 1.249f),
        nameof(BotStyle.DefenseRate) => new(name, 0f, BotStyle.MaxDefenseRate),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "練習で動かすスタイルの値ではありません。"),
    };

    public static bool Contains(string name) => PunchSide.Contains(name) || DefenseSide.Contains(name);

    public static float Get(BotStyle style, string name)
    {
        ArgumentNullException.ThrowIfNull(style);
        return name switch
        {
            nameof(BotStyle.AttackRange) => style.AttackRange,
            nameof(BotStyle.DefenseRate) => style.DefenseRate,
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "練習で動かすスタイルの値ではありません。"),
        };
    }

    /// <summary>値 <paramref name="name"/> を <paramref name="value"/>（範囲へ収める）にしたスタイル。</summary>
    public static BotStyle With(BotStyle style, string name, float value)
    {
        ArgumentNullException.ThrowIfNull(style);
        var v = Range(name).Clamp(value, Get(style, name));
        return name switch
        {
            nameof(BotStyle.AttackRange) => (style with { AttackRange = v }).Validated(),
            nameof(BotStyle.DefenseRate) => (style with { DefenseRate = v }).Validated(),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "練習で動かすスタイルの値ではありません。"),
        };
    }

    public static string Label(string name) => name switch
    {
        nameof(BotStyle.AttackRange) => "打つ間合い",
        nameof(BotStyle.DefenseRate) => "守りの率",
        _ => name,
    };
}
