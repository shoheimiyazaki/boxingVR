using System.Numerics;

namespace MiniRing;

/// <summary>
/// 血の見た目の調整値（描画だけ。試合に効かない）。色・光沢・乾く速さ・見やすさの倍率はここに集め、<see cref="BloodSpill.Look"/> から差し替えられる。
/// 色は「薄い膜は明るい赤、厚い膜は暗い赤、血だまりの芯は黒に近い赤、乾くと赤褐色で光沢が弱い」（指定の初期値）。
/// </summary>
public sealed record BloodLook
{
    /// <summary>薄い血の膜の色（#C72C3B）。</summary>
    public Vector3 ThinColor { get; init; } = new(0.780f, 0.172f, 0.231f);

    /// <summary>厚い血の膜の色（#38090F）。</summary>
    public Vector3 ThickColor { get; init; } = new(0.220f, 0.035f, 0.059f);

    /// <summary>乾いた血の色（#622E24）。</summary>
    public Vector3 DryColor { get; init; } = new(0.384f, 0.180f, 0.141f);

    /// <summary>血だまりの芯の色（黒に近い赤）。</summary>
    public Vector3 CoreColor { get; init; } = new(0.090f, 0.008f, 0.016f);

    /// <summary>金属度（血は誘電体: 0）。</summary>
    public float Metallic { get; init; }

    /// <summary>濡れた血の粗さ（光沢が強い）。</summary>
    public float WetRoughness { get; init; } = 0.2f;

    /// <summary>乾いた血の粗さ（光沢が弱い）。</summary>
    public float DryRoughness { get; init; } = 0.8f;

    /// <summary>薄い色から厚い色まで変わる膜の厚さ [m]（これ以上は全部厚い色）。流れの太さ・血だまりの深さを色に出す。</summary>
    public float ThickFilm { get; init; } = 9e-3f;

    /// <summary>血が乾いて赤褐色・つや消しになるまでの時間 [s]（血だまり・体の血で、濡れから乾きへ連続に変わる。表示の都合で実物の数分より短い）。</summary>
    public float DryingSeconds { get; init; } = 90f;

    /// <summary>
    /// 筋・滴の半径に掛ける見やすさの倍率（体積から出した半径は実物の mm で、人形の大きさ（<see cref="DisplaySpace.WorldScale"/>）の画面では 1〜2 画素になる）。
    /// 近道: 見た目だけを太らせる（DEBT「血の見やすさの倍率」）。
    /// </summary>
    public float RadiusGain { get; init; } = 3.2f;

    /// <summary>滴の半径に掛ける見やすさの倍率（糸より控えめ: 滴は体積の立方根で大きくなるので、同じ倍率だと糸から切れた滴が大きすぎる）。</summary>
    public float DropGain { get; init; } = 2.2f;

    /// <summary>描く筋・滴の半径の下限 [m]（これより細い筋は画面で消える）。</summary>
    public float MinRadius { get; init; } = 2.5e-3f;

    /// <summary>飛んでいる滴の、速さに応じた伸び（1 + 速さ × これ。上限は <see cref="MaxStretch"/>）。速く動く滴は進む向きに伸びる（見た目のぶれ）。</summary>
    public float StretchPerSpeed { get; init; } = 0.16f;

    /// <summary>滴の伸びの上限（長さ / 幅）。</summary>
    public float MaxStretch { get; init; } = 3.2f;

    /// <summary>描く血の初期値（指定の値）。</summary>
    public static BloodLook Default { get; } = new();

    /// <summary>厚さ <paramref name="film"/> [m] の濡れた血の色（薄い色 → 厚い色）。</summary>
    public Vector3 WetColor(float film) => Vector3.Lerp(ThinColor, ThickColor, Math.Clamp(film / ThickFilm, 0f, 1f));

    /// <summary>乾き具合 <paramref name="dry"/>（0 = 濡れ、1 = 乾いた）を混ぜた色。</summary>
    public Vector3 Aged(Vector3 wet, float dry) => Vector3.Lerp(wet, DryColor, Math.Clamp(dry, 0f, 1f));

    /// <summary>乾き具合 <paramref name="dry"/> の粗さ。</summary>
    public float Roughness(float dry) => WetRoughness + ((DryRoughness - WetRoughness) * Math.Clamp(dry, 0f, 1f));
}
