using MiniRing.Arena;

/// <summary>狙いのドリルで比べる、狙いの付け方の格子。</summary>
internal static class AimGrid
{
    public static readonly float[] Gains = [0.6f, 1f];
    public static readonly float[] Leads = [0.4f, 0.7f];
    public static readonly float[] Forwards = [0.5f, 1f];
}

/// <summary>狙いのドリル（aimlab）で選んだ狙いの付け方（まだ無ければ既定）。</summary>
internal static class AimDefaults
{
    private static readonly Lazy<MiniRing.Motion.AimTuning> Loaded = new(() => File.Exists("docs/arena/aim_tuning.json") ? AimLab.Load("docs/arena/aim_tuning.json") : new());

    public static MiniRing.Motion.AimTuning Tuning => Loaded.Value;
}

/// <summary>打って離れる剣士の値（awaylab で育てた docs/arena/hit_and_away.json があればそれ、無ければ始めの値）。</summary>
internal static class HitAwayDefaults
{
    private static readonly Lazy<MiniRing.Bots.HitAndAway> Loaded = new(() =>
        File.Exists("docs/arena/hit_and_away.json") ? AwayLab.Load("docs/arena/hit_and_away.json") : new MiniRing.Bots.HitAndAway());

    public static MiniRing.Bots.HitAndAway Value => Loaded.Value;
}

/// <summary>
/// 剣士の守り（guardspar で練習試合から育てて採った docs/arena/sword_defense.json があればそれ、無ければ守りのドリルで選んだ
/// <see cref="MiniRing.Bots.SwordDefense.Adopted"/>）。
/// </summary>
internal static class DefenseDefaults
{
    private static readonly Lazy<MiniRing.Bots.SwordDefense> Loaded = new(() =>
        File.Exists("docs/arena/sword_defense.json") ? GuardSpar.Load("docs/arena/sword_defense.json") : MiniRing.Bots.SwordDefense.Adopted);

    public static MiniRing.Bots.SwordDefense Value => Loaded.Value;
}
