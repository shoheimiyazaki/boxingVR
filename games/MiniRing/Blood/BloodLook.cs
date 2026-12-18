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

    /// <summary>
    /// 噴き出す勢い（動脈の血圧から出る速さ √(2P/ρ) に掛ける）。<b>描画の初速度</b>だけを決め、出血量・血の減る速さには効かない。
    /// 傷の口で速さが失われる分（口の損失）と、見た目の控えめさをまとめた値。噴流になるかどうかは、この速さに、血圧（血の残りと心臓から）・
    /// 傷の口の太さ・出口の開きが効いて決まる（<see cref="JetOnsetSpeed"/>）。
    /// </summary>
    public float JetSpeedScale { get; init; } = 0.3f;

    /// <summary>
    /// 噴流になる境のウェーバー数（ρ v² R / σ、R = 傷の口の半径）。出る血の速さがこれを超えた分だけが空中へ噴き出し、
    /// 超えない分（粘性・表面張力に負ける）は傷の周りの面を濡らして伝い、滴る。境は 1.6 倍の速さまでなめらかに移る（断続的な ON/OFF にしない）。
    /// 速さ（血圧 = 血の残り × 心臓、出口の開き）と口の太さが決めるので、傷ごと・時刻ごとに噴流になるかが変わる。
    /// </summary>
    public float JetWeber { get; init; } = 60f;

    /// <summary>
    /// 脈の波の深さに掛ける（0 = 脈なし、1 = 心臓の波形のまま）。拍動は噴射のオン・オフでなく、流れのゆるやかな強弱として出る
    /// （心拍が速いほど動脈のしなやかさで波が均される: <see cref="PulseSmoothing"/>）。
    /// </summary>
    public float PulseDepthScale { get; init; } = 0.6f;

    /// <summary>
    /// 噴流の勢いが落ちる時定数 [s]（傷ができた直後が最も強く、血管が縮み・血が固まり始めて口が細り、噴く力が <see cref="JetFadeFloor"/> へ指数的に落ちる）。
    /// 切られた直後の噴流は見せ場、出続ける噴流は目障りなので、時間とともに流れと滴りへ移す。描画の初速度だけに効き、出血量には効かない。
    /// </summary>
    public float JetFadeSeconds { get; init; } = 1.8f;

    /// <summary>噴流の勢いが十分に時間が経ったときに残る割合（0..1。口の損失の見た目の値）。</summary>
    public float JetFadeFloor { get; init; } = 0.45f;

    /// <summary>命中の瞬間の飛沫の量に掛ける（持続する出血とは独立）。</summary>
    public float SplashScale { get; init; } = 0.8f;

    /// <summary>命中の瞬間の飛沫の速さに掛ける（持続する出血とは独立）。</summary>
    public float SplashSpeedScale { get; init; } = 0.8f;

    /// <summary>描く血の初期値（控えめ: 噴流は収縮期のピークだけ。普段は傷の周りの溢れ・体表の流れ・滴り）。</summary>
    public static BloodLook Default { get; } = new();

    /// <summary>派手な設定（動脈が常に強く噴き、脈も深い。見せ場の比較・デバッグ用）。</summary>
    public static BloodLook Dramatic { get; } = new() { JetSpeedScale = 0.45f, JetWeber = 8f, PulseDepthScale = 1f, JetFadeFloor = 1f, SplashScale = 1.3f, SplashSpeedScale = 1.2f };

    /// <summary>動脈壁のしなやかさの時定数 [s]（脈の波が、心拍が速いほど均される: 振れ幅 × 1 / √(1 + (2π f τ)²)）。</summary>
    public float PulseSmoothing { get; init; } = 0.15f;

    /// <summary>口の半径 <paramref name="mouthRadius"/> [m] の傷が噴流になり始める速さ [m/s]（<see cref="JetWeber"/> から。太い口ほど低い速さで噴く）。</summary>
    public float JetOnsetSpeed(float mouthRadius) => MathF.Sqrt(JetWeber * BloodFluid.SurfaceTension / (BloodFluid.Density * Math.Clamp(mouthRadius, 5e-4f, 6e-3f)));

    /// <summary>心拍 <paramref name="beatsPerSecond"/> [Hz] での脈の波の残り（0..1）。</summary>
    public float PulseRetention(float beatsPerSecond)
    {
        var x = MathF.Tau * beatsPerSecond * PulseSmoothing;
        return 1f / MathF.Sqrt(1f + (x * x));
    }

    /// <summary>厚さ <paramref name="film"/> [m] の濡れた血の色（薄い色 → 厚い色）。</summary>
    public Vector3 WetColor(float film) => Vector3.Lerp(ThinColor, ThickColor, Math.Clamp(film / ThickFilm, 0f, 1f));

    /// <summary>乾き具合 <paramref name="dry"/>（0 = 濡れ、1 = 乾いた）を混ぜた色。</summary>
    public Vector3 Aged(Vector3 wet, float dry) => Vector3.Lerp(wet, DryColor, Math.Clamp(dry, 0f, 1f));

    /// <summary>乾き具合 <paramref name="dry"/> の粗さ。</summary>
    public float Roughness(float dry) => WetRoughness + ((DryRoughness - WetRoughness) * Math.Clamp(dry, 0f, 1f));
}
