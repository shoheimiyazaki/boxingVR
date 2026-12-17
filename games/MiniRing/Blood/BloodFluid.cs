namespace MiniRing;

/// <summary>
/// 血という液体の物性と、そこから出る量（描画だけ。試合に効かない）。値は教科書の血の値で、見た目のための調整はここに無い（見やすさの倍率は <see cref="BloodLook"/>）。
/// </summary>
internal static class BloodFluid
{
    /// <summary>密度 [kg/m³]。</summary>
    public const float Density = 1060f;

    /// <summary>表面張力 [N/m]（血は水より少し小さい）。</summary>
    public const float SurfaceTension = 0.055f;

    /// <summary>粘度 [Pa·s]（血は水の約 4 倍。体の表面を流れる薄膜の速さを決める）。</summary>
    public const float Viscosity = 3.5e-3f;

    /// <summary>空気の密度 [kg/m³]。</summary>
    public const float AirDensity = 1.2f;

    /// <summary>飛ぶ滴の抗力係数（変形する小さな滴: 球より小さめ）。</summary>
    public const float DragCoefficient = 0.5f;

    /// <summary>重力加速度 [m/s²]。</summary>
    public const float Gravity = 9.81f;

    /// <summary>
    /// レイリー・プラトーの不安定で筋が滴に分かれるまでの時間の、筋の半径に対する倍率（ln(半径 / 初めの揺らぎ) / 最大成長率 ≈ 22。
    /// 時間の単位 √(ρ r³ / σ) を掛ける）。
    /// </summary>
    public const float BreakupFactor = 22f;

    /// <summary>落ちて跳ねるか（飛沫になるか）のウェーバー数（ρ v² d / σ）の境。これ以上の速さで床・体に当たった滴は、小さな滴に砕けて跳ねる。</summary>
    public const float SplashWeber = 80f;

    /// <summary>
    /// 噴流の速度係数（実際の速さ / ベルヌーイの √(2P/ρ)）。血管・傷の口の中の損失で、実物の動脈の噴出はベルヌーイの 4〜5 m/s でなく 1〜2 m/s ほど
    /// （大腿動脈の噴出が届く高さ 0.5〜1 m）。流量は体のモデルの値のままで、速さだけが遅くなるので、筋は太くなる（太さ = 流量 / 速さ）。
    /// </summary>
    public const float JetVelocityCoefficient = 0.45f;

    /// <summary>傷の口の半径 [m]（滴が 1 つずつ離れる大きさ: タテの法則 V = 2π r σ / (ρ g) の r。傷から出る血が筋になるか、ぽたぽた落ちるかの分かれ目）。</summary>
    public const float WoundMouthRadius = 3e-3f;

    /// <summary>傷の口から 1 つずつ離れる滴の体積 [m³]（タテの法則）。</summary>
    public static readonly float DripVolume = 2f * MathF.PI * WoundMouthRadius * SurfaceTension / (Density * Gravity);

    /// <summary>筋が滴に分かれるまでの時間 [s]（半径 <paramref name="radius"/> [m] の筋）。細い筋ほど早く切れる。</summary>
    public static float BreakupTime(float radius) => BreakupFactor * MathF.Sqrt(Density * radius * radius * radius / SurfaceTension);

    /// <summary>体積 <paramref name="volume"/> [m³] の球の半径。</summary>
    public static float SphereRadius(float volume) => MathF.Cbrt(3f * volume / (4f * MathF.PI));

    /// <summary>
    /// 心拍の 1 拍の中の流れの強さ（平均が 1）: 収縮期に強く噴き、小さな重複切痕の山を挟んで弱まるが、完全には止まらない。
    /// <paramref name="phase"/> は拍の数（小数部が拍の中の位置）、<paramref name="depth"/> は脈の深さ（0 = 一定、1 = 拍ごとに大きく変わる）。
    /// </summary>
    public static float Pulse(float phase, float depth)
    {
        var x = phase - MathF.Floor(phase);
        var systole = MathF.Exp(-Square((x - 0.18f) / 0.11f));
        var notch = 0.25f * MathF.Exp(-Square((x - 0.46f) / 0.07f));
        const float mean = (0.11f * 1.7725f) + (0.25f * 0.07f * 1.7725f); // 波形の 1 拍の平均（ガウスの面積の和）
        return (1f - depth) + (depth * (systole + notch) / mean);
    }

    private static float Square(float x) => x * x;
}
