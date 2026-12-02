using System.Numerics;

namespace MiniRing.Locomotion;

/// <summary>
/// 線形倒立振子と捕捉点（DCM）の式（docs/plans/LOCOMOTION_LAYER_PLAN.md §3.2・§3.3・§3.6）。物理を変えない純粋な関数だけ。
/// 重心 c（水平）・床反力の作用線が重心を通るとき床と交わる点 p（CMP）・ω = √(g / z_0) で、
/// ċ = ω(ξ − c)（重心は捕捉点へ寄る: 安定）、ξ̇ = ω(ξ − p)（捕捉点は p から離れる: 不安定）、捕捉点 ξ = c + ċ/ω。
/// 重心を動かすことは p を置くこと: p を ξ の後ろに置けば ξ は前へ逃げ（加速）、前に置けば引き戻される（減速）。
/// 参考: Englsberger らの DCM（T-RO 2015）・Pratt らの捕捉点（Humanoids 2006）。
/// </summary>
public static class Dcm
{
    /// <summary>ω = √(g / z_0) [1/s]。<paramref name="nominalHeight"/> は重心の名目の高さ（足裏から）[m]。</summary>
    public static float Omega(float nominalHeight, float gravity)
    {
        if (!(nominalHeight > 0f) || !float.IsFinite(nominalHeight))
        {
            throw new ArgumentOutOfRangeException(nameof(nominalHeight), nominalHeight, "名目の高さは正の有限の値。");
        }

        if (!(gravity > 0f) || !float.IsFinite(gravity))
        {
            throw new ArgumentOutOfRangeException(nameof(gravity), gravity, "重力の大きさは正の有限の値。");
        }

        return MathF.Sqrt(gravity / nominalHeight);
    }

    /// <summary>捕捉点 ξ = c + ċ / ω（水平）。いまの速さのまま倒れていく体を、ここに足を置けば止められる点。</summary>
    public static Vector2 Capture(Vector2 com, Vector2 comVelocity, float omega) => com + (comVelocity / omega);

    /// <summary>
    /// 捕捉点 <paramref name="xi"/> を参照 <paramref name="xiRef"/>（とその変化 <paramref name="xiDotRef"/>）へ、速さ <paramref name="k"/> [1/s] で寄せる CMP:
    /// p_cmd = ξ − ξ̇_ref / ω + (k / ω)(ξ − ξ_ref)。これを p に置くと ξ̇ = ω(ξ − p) = ξ̇_ref − k(ξ − ξ_ref)（誤差が速さ k で消える）。
    /// 立つ: ξ_ref = 重心の置き場所、ξ̇_ref = 0。体重移動: ξ_ref を最小躍度の経路で動かす。歩く: 1 歩ごとの捕捉点の経路（§3.6）。
    /// </summary>
    public static Vector2 CmpCommand(Vector2 xi, Vector2 xiDotRef, Vector2 xiRef, float omega, float k)
        => xi - (xiDotRef / omega) + ((k / omega) * (xi - xiRef));

    /// <summary>重心の水平の加速度 [m/s²] = ω²(c − p)（床反力の水平成分 F_xy = m ω² (c − p) を質量で割ったもの）。</summary>
    public static Vector2 HorizontalAcceleration(Vector2 com, Vector2 cmp, float omega) => omega * omega * (com - cmp);

    /// <summary>水平の床反力 F_xy = m ω² (c − p) [N]（線形倒立振子）。</summary>
    public static Vector2 HorizontalForce(float mass, Vector2 com, Vector2 cmp, float omega) => mass * HorizontalAcceleration(com, cmp, omega);

    /// <summary>
    /// 残り時間 <paramref name="timeLeft"/> [s] の後の捕捉点: p を一定に保てば ξ(t) = p + (ξ − p) e^{ω t}（線形倒立振子の厳密な解）。
    /// 着地の時刻の捕捉点（足の置き場所の基になる、§3.6）。
    /// </summary>
    public static Vector2 TouchdownCapture(Vector2 xi, Vector2 cmp, float omega, float timeLeft) => cmp + ((xi - cmp) * MathF.Exp(omega * timeLeft));

    /// <summary>
    /// 進む向きの足の置きずれ b = ℓ / (e^{ωT} − 1) [m]（歩幅 ℓ・1 歩の拍 T）。足を r_foot = ξ_td − b に置くと、同じ向きへ一定の歩幅 ℓ で進む定常の歩き
    /// （各歩の始めの捕捉点 = 足 + b、1 歩の後の捕捉点 = 次の足 + b）になる。
    /// </summary>
    public static float ForwardOffset(float stride, float omega, float period) => stride / (MathF.Exp(omega * period) - 1f);

    /// <summary>
    /// 左右の足の置きずれ b_lat = (次の足 − 今の足) / (e^{ωT} + 1) [m]（次の足と今の足の横の位置の差 <paramref name="nextMinusCurrent"/>。足が交互に幅 w で並ぶなら ±w）。
    /// 符号は毎歩変わる。これが無いと、その場の足踏みで足が交差するか横へ発散する。
    /// </summary>
    public static float LateralOffset(float nextMinusCurrent, float omega, float period) => nextMinusCurrent / (MathF.Exp(omega * period) + 1f);

    /// <summary>
    /// 拍の既定 T = k_T · π √(L / g) [s]（L = 脚の長さ。長さ L の脚の振り子の半周期に比例。大きい体はゆっくり刻む、CLAUDE.md §1.7）。
    /// k_T は人の歩数に合わせる係数（注釈で値と根拠を決める。ここでは引数）。
    /// </summary>
    public static float DefaultPeriod(float legLength, float gravity, float periodScale) => periodScale * MathF.PI * MathF.Sqrt(legLength / gravity);
}
