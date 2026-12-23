using System.Numerics;

namespace MiniRing.Venues;

/// <summary>
/// 迫る物の危なさ（docs/plans/STAGES_PLAN.md §1.2「迫る物」、段 S1c）: 振れている鉄球・下りてくる板・来る電車・落ちてくる物の、これから <see cref="Horizon"/> 秒の通り道を先読みし、
/// 立ち位置ごとの危なさ（0..1）を連続の値で出す。足場の危なさ（<see cref="Terrain.Cost"/>）と同じ形の値で、ボットは 2 つを独立の危なさとして
/// 1 − (1 − 足場)(1 − 迫る物) に合わせて、同じ足運びの曲げ（<c>Bots.TerrainRead</c>）に通す。「鉄球が来たら逃げる」と場合分けしない。
/// <para>
/// 先読みそのものは、迫る物の側（<see cref="Gimmicks.IHazardSource"/>）が見えている物だけから作り、これから通る箱として受け皿（<see cref="HazardSink"/>）へ出す。
/// 危なさへの換算はここの 1 か所（入力の側の読み。体の物理には響かない）。
/// </para>
/// </summary>
public sealed class HazardField
{
    /// <summary>先読みする長さ [s]: 振り子の半周期（L = 5 m で 2.2 s）より短く、一歩の踏み出し（0.3 s）の数倍。来る球からよける一歩を間に合わせる長さ。</summary>
    public const float Horizon = 1.2f;

    /// <summary>先読みの刻み [s]（球が 4 m/s で 0.2 m 進む: 球の半径ほど）。</summary>
    public const float ForecastStep = 0.05f;

    /// <summary>
    /// 体が通り道から離れていたい距離の尺度 [m]: 体の柱（胴の半分の幅 0.2 m ＋ 打たれて流れる一歩の半分 ≈ 0.15 m）。球の表面からこの距離で危なさが e⁻¹ に落ちる。
    /// </summary>
    public const float Clearance = 0.35f;

    /// <summary>
    /// 当たったときに体が傷む見込みの尺度 [J]: 球の運動エネルギーがこれで 1 − e⁻¹。床に落ちた衝撃で、立てなくなり始める大きさ（数百 J、docs/arena/falllab.md）。
    /// </summary>
    public const float EnergyScale = 300f;

    /// <summary>先の危なさを割り引く時間 [s]: この時間先に通る所は、今通る所の e⁻¹ 倍（遠い先は、そのときまでに動ける）。</summary>
    public const float Discount = 0.8f;

    /// <summary>体の柱の高さ [m]: 立っている面から、すね（0.1 m）から頭の上（1.8 m）まで。</summary>
    private const float ColumnLow = 0.1f;

    private const float ColumnHigh = 1.8f;

    /// <summary>先読みの刻みの数。</summary>
    internal const int ForecastSteps = (int)((Horizon / ForecastStep) + 0.5f);

    private readonly HazardSink.Sample[] _samples;

    /// <summary>受け皿に集めた、これから通る箱から作る。</summary>
    public HazardField(HazardSink sink) => _samples = [.. (sink ?? throw new ArgumentNullException(nameof(sink))).Samples];

    /// <summary>先読みした点の数（試験用）。</summary>
    public int Count => _samples.Length;

    /// <summary>運動エネルギー <paramref name="energy"/> [J] の物に当たったときに傷む見込み（0..1）。</summary>
    internal static float Harm(float energy) => 1f - MathF.Exp(-energy / EnergyScale);

    /// <summary>今から <paramref name="t"/> 秒後の危なさの割り引き。</summary>
    internal static float Soon(float t) => MathF.Exp(-t / Discount);

    /// <summary>
    /// 立ち位置 <paramref name="p"/>（水平の位置）、立っている面の高さ <paramref name="standY"/> の危なさ（0..1）: 先読みの各点で、体の柱
    /// （面の上 <see cref="ColumnLow"/>〜<see cref="ColumnHigh"/>）の近さ × その点の重み、のいちばん大きい値。近さの測り方は点ごと（<see cref="HazardSink.Near"/>・<see cref="HazardSink.Under"/>）。
    /// </summary>
    public float Cost(Vector3 p, float standY)
    {
        var (low, high) = (standY + ColumnLow, standY + ColumnHigh);
        var worst = 0f;
        foreach (var s in _samples)
        {
            if (s.Weight <= worst)
            {
                continue; // 重みより大きくはならない（結果は変わらない: 安い振り分け）
            }

            if (s.FromCenter)
            {
                for (var k = 0; k <= ColumnSteps; k++)
                {
                    var point = new Vector3(p.X, low + ((ColumnHigh - ColumnLow) * k / ColumnSteps), p.Z);
                    var u = Vector3.Transform(point - s.Center, s.Inverse) / (s.Half + new Vector3(Clearance));
                    worst = MathF.Max(worst, MathF.Exp(-u.LengthSquared()) * s.Weight);
                }

                continue;
            }

            // 体の柱から箱の表面までの距離 d（水平は箱の広がりの外側から、上下は柱の高さの範囲との隙間）、丸みの分だけ近い。
            var local = Vector3.Transform(new Vector3(p.X - s.Center.X, 0f, p.Z - s.Center.Z), s.Inverse);
            var dx = MathF.Max(0f, MathF.Abs(local.X) - s.Half.X);
            var dz = MathF.Max(0f, MathF.Abs(local.Z) - s.Half.Z);
            var dy = MathF.Max(0f, MathF.Max((s.Center.Y - s.Half.Y) - high, low - (s.Center.Y + s.Half.Y)));
            var d2 = (dx * dx) + (dy * dy) + (dz * dz);
            if (s.Radius > 0f)
            {
                var d = MathF.Max(0f, MathF.Sqrt(d2) - s.Radius);
                d2 = d * d;
            }

            worst = MathF.Max(worst, MathF.Exp(-d2 / (Clearance * Clearance)) * s.Weight);
        }

        return worst;
    }

    /// <summary>体の柱を見る点の数 − 1（すねから頭まで 0.43 m おき: 板の厚さ ＋ <see cref="Clearance"/> の幅より細かい）。</summary>
    private const int ColumnSteps = 4;
}

/// <summary>先読みの受け皿: 迫る物（<see cref="Gimmicks.IHazardSource"/>）が、これから通る箱と重み（当たったときに傷む見込み × 時間の割り引き）を出す。</summary>
public sealed class HazardSink(Vector3 gravity)
{
    internal readonly record struct Sample(Vector3 Center, Vector3 Half, Quaternion Inverse, float Radius, float Weight, bool FromCenter);

    internal List<Sample> Samples { get; } = [];

    /// <summary>重力 [m/s²]。</summary>
    public Vector3 Gravity { get; } = gravity;

    /// <summary>箱（中心・半分の大きさ・向きの逆、丸み <paramref name="radius"/>。球は大きさ 0 の箱に丸み）の表面からの距離 d で測る: e^(−(d/<see cref="HazardField.Clearance"/>)²)。</summary>
    public void Near(Vector3 center, Vector3 half, Quaternion inverse, float radius, float weight) => Samples.Add(new Sample(center, half, inverse, radius, weight, false));

    /// <summary>
    /// 上から来る大きな箱の下: 箱の中心までの、辺ごとに（半分の大きさ ＋ <see cref="HazardField.Clearance"/>）で測った隔たり u で測る: e^(−u²)。箱の表面からの距離で測ると、大きな板の下の
    /// どこでも同じ危なさになって逃げる向きが出ない（中ほどほど出るのに時間が要る = 危ない）。1 つの測り方へ寄せるのは設計 §4.4 の G4。
    /// </summary>
    public void Under(Vector3 center, Vector3 half, Quaternion inverse, float weight) => Samples.Add(new Sample(center, half, inverse, 0f, weight, true));
}
