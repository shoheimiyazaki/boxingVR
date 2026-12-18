namespace MiniRing.Diagnostics;

/// <summary>
/// 体重から階級を引く表（IVF の階級: 実物のボクシングの階級。団体のファイル <c>Orgs/ivf.json</c> の <c>divisions</c> と同じ値。<c>IvfDivisionsTests</c> が一致を確かめる）。
/// 階級は体重の値で引くだけで、強さの倍率は持たない（CLAUDE.md §1.7）。スタジオの体の表示（階級の目盛り）が使う。
/// </summary>
public static class WeightClasses
{
    /// <summary>階級（軽い順）。<c>LimitKg</c> はその体重ちょうどまで。最後の 1 つだけ null = 上限なし。</summary>
    public static IReadOnlyList<(string Name, float? LimitKg)> All { get; } =
    [
        ("ライト級", 61.2f),
        ("ミドル級", 72.6f),
        ("ライトヘビー級", 79.4f),
        ("クルーザー級", 90.7f),
        ("ヘビー級", null),
    ];

    /// <summary>この体重（kg）の階級の番号（<see cref="All"/> の添字）。</summary>
    public static int IndexOf(float massKg)
    {
        for (var i = 0; i < All.Count; i++)
        {
            if (All[i].LimitKg is not { } limit || massKg <= limit) { return i; }
        }
        return All.Count - 1;
    }

    /// <summary>次に重い階級まであと何 kg か（その階級の上限 − 今の体重）。最も重い階級なら null。</summary>
    public static float? KgToNextClass(float massKg) => All[IndexOf(massKg)].LimitKg is { } limit ? limit - massKg : null;
}
