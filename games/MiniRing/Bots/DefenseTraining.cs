namespace MiniRing.Bots;

/// <summary>
/// 練習（ミット打ちの返し）で動かす守りの値（<see cref="DefenseMove"/> の名前と範囲 <see cref="DefenseRanges"/>）: 時間・頭の追う速さ・頭の動き・まっすぐの拳への効き目（選び方）。
/// 入力の側の値だけ（体の強さは変えない: CLAUDE.md §1.8）。docs/plans/BOXER_TRAINING_PLAN.md T2。
/// </summary>
public static class DefenseTraining
{
    /// <summary>動かせる値の名前。</summary>
    public static IReadOnlyList<string> Values { get; } =
        [nameof(DefenseMove.Duration), nameof(DefenseMove.Rate), nameof(DefenseMove.HeadX), nameof(DefenseMove.HeadY), nameof(DefenseMove.HeadZ), nameof(DefenseMove.VsStraight)];

    public static ValueRange Range(string name) => name switch
    {
        nameof(DefenseMove.Duration) => DefenseRanges.Duration,
        nameof(DefenseMove.Rate) => DefenseRanges.Rate,
        nameof(DefenseMove.HeadX) => DefenseRanges.HeadX,
        nameof(DefenseMove.HeadY) => DefenseRanges.HeadY,
        nameof(DefenseMove.HeadZ) => DefenseRanges.HeadZ,
        nameof(DefenseMove.VsStraight) => DefenseRanges.Effect,
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "練習で動かす守りの値ではありません。"),
    };

    public static float Get(DefenseMove move, string name)
    {
        ArgumentNullException.ThrowIfNull(move);
        return name switch
        {
            nameof(DefenseMove.Duration) => move.Duration,
            nameof(DefenseMove.Rate) => move.Rate,
            nameof(DefenseMove.HeadX) => move.HeadX,
            nameof(DefenseMove.HeadY) => move.HeadY,
            nameof(DefenseMove.HeadZ) => move.HeadZ,
            nameof(DefenseMove.VsStraight) => move.VsStraight,
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "練習で動かす守りの値ではありません。"),
        };
    }

    /// <summary>守り <paramref name="defense"/> の値 <paramref name="name"/> を <paramref name="value"/>（範囲へ収める）にしたスタイル。</summary>
    public static BotStyle With(BotStyle style, Defense defense, string name, float value)
    {
        ArgumentNullException.ThrowIfNull(style);
        var move = style.Defenses.Of(defense);
        var v = Range(name).Clamp(value, Get(move, name));
        var changed = name switch
        {
            nameof(DefenseMove.Duration) => move with { Duration = v },
            nameof(DefenseMove.Rate) => move with { Rate = v },
            nameof(DefenseMove.HeadX) => move with { HeadX = v },
            nameof(DefenseMove.HeadY) => move with { HeadY = v },
            nameof(DefenseMove.HeadZ) => move with { HeadZ = v },
            nameof(DefenseMove.VsStraight) => move with { VsStraight = v },
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "練習で動かす守りの値ではありません。"),
        };
        return (style with { Defenses = style.Defenses.With(defense, changed) }).Validated();
    }

    public static string Label(string name) => name switch
    {
        nameof(DefenseMove.Duration) => "守りの時間",
        nameof(DefenseMove.Rate) => "頭の追う速さ",
        nameof(DefenseMove.HeadX) => "頭の横",
        nameof(DefenseMove.HeadY) => "頭の上下",
        nameof(DefenseMove.HeadZ) => "頭の前後",
        nameof(DefenseMove.VsStraight) => "まっすぐへの選び",
        _ => name,
    };

    public static string DefenseLabel(Defense defense) => defense switch
    {
        Defense.Block => "ブロック",
        Defense.Duck => "ダッキング",
        Defense.Weave => "ウィービング",
        Defense.Slip => "スリップ",
        Defense.Sway => "スウェー",
        Defense.StepBack => "バックステップ",
        Defense.SideStep => "サイドステップ",
        Defense.SlipIn => "インサイドスリップ",
        Defense.Roll => "ローリング",
        Defense.Parry => "パリー",
        _ => defense.ToString(),
    };
}
