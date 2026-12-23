using System.Numerics;

namespace MiniRing;

/// <summary>
/// 脳の働きと、釣り合いを保つ仕組み・見えのつながり（実験、2026-12-23。<see cref="FighterTuning.BrainSway"/> などが 0 なら切で、今までと同じ計算）。
/// <list type="bullet">
/// <item>脳の働きの不足（<see cref="BrainDeficit"/> = 1 − 意識）が、体を支える力ではなく<b>自分の体の感じ方</b>を狂わせる: 感じる鉛直が
/// ゆっくりさまよい（<see cref="BodySense"/> の重心のずれ = 重心の高さ × tan 誤差）、重心の速さを遅れて感じる。</item>
/// <item>釣り合いの制御（傾きの目標・支えの上へ体を運ぶ・足の踏み出し）は、この<b>感じた</b>重心で働く。支えが出せる力（<c>BalanceOf</c>・<c>LimitToSupport</c>）は本当の重心のまま。
/// だから、正しいつもりで間違った向きへ体を運び、本当の捕捉点が足の外へ出て、踏み直す・間に合わなければ倒れる。よろける動きは書いていない。</item>
/// <item>重心のずれは高さに比例するので、腰を落とすほど小さい。ずれが足の裏に収まる高さ（<see cref="SteadyReach"/>）までしか腰を上げていられない。</item>
/// </list>
/// 決定的: 揺れは、働きが落ち始めた歩の頭の位置から決まる数列（種なしの乱数は使わない）。
/// </summary>
public sealed partial class Fighter
{
    private int _swaySalt;
    private int _swayIndex;
    private Vector2 _swayDrive;
    private Vector2 _sway; // 分散およそ 1 の、ゆっくりさまよう 2 軸の揺れ（ワールドの水平）
    private Vector2 _sensedComVelocity;

    /// <summary>脳の働きの不足（0 = はっきりしている、1 = 意識が無い）。</summary>
    public float BrainDeficit => 1f - Consciousness;

    /// <summary>感じる鉛直の、本当の鉛直からの傾き [rad]（水平のワールド XZ の向き。切・はっきりしているときは 0）。</summary>
    internal Vector2 VerticalError { get; private set; }

    private bool UsesBrainBalance => _tuning.BrainSway > 0f || _tuning.BrainBalanceLag > 0f;

    /// <summary>
    /// 本人の見える度合い（ボットの読みの遅れ・ぶれへ渡す。<see cref="VisionPerception"/>）: 目と脳の酸素で決まる <see cref="Vision"/> から、
    /// 脳しんとうの分（<see cref="FighterTuning.BrainSightLoss"/>）を引く。相手から見える目の傷（<see cref="Vision"/>）には混ぜない。
    /// </summary>
    public VisionState Sight
    {
        get
        {
            var eyes = Vision;
            if (_tuning.BrainSightLoss <= 0f || Concussion <= 0f)
            {
                return eyes;
            }

            var awake = Math.Clamp(1f - (_tuning.BrainSightLoss * Concussion), 0f, 1f);
            return new VisionState(eyes.Left * awake, eyes.Right * awake);
        }
    }

    /// <summary>
    /// 感じる鉛直の誤差のもとで立っていられる腰の高さ（立つ高さに対する割合）: 重心のずれ 2σ = 2 × 高さ × tan(揺れの大きさ) が、足の裏の長さの半分に収まる高さ。
    /// 収まる間は 1（まっすぐ立つ）。
    /// </summary>
    internal float SteadyReach
    {
        get
        {
            var sigma = _tuning.BrainSway * BrainDeficit;
            if (sigma <= 0f)
            {
                return 1f;
            }

            var half = HalfExtents.Foot.Z + FootGeometry.ToeHalf(HalfExtents.Foot).Z;
            return Math.Clamp(half * _tuning.BrainStanceShare / (2f * _standHeight * MathF.Tan(MathF.Min(sigma, 1f))), 0f, 1f);
        }
    }

    /// <summary>
    /// 支えの外へ出た捕捉点を取り戻せる距離（<see cref="FighterTuning.SupportRecovery"/>: 一歩・腰の使い方で取り戻す）に、脳の働きの不足で残る割合。
    /// とっさの立て直し（姿勢の反射）が鈍るほど、同じだけ体が流れても支えの近道が弱く、よろけが転倒になる。切・はっきりしているときは 1。
    /// </summary>
    internal float RecoveryShare => _tuning.BrainRecoveryLoss > 0f ? MathF.Max(0f, 1f - (_tuning.BrainRecoveryLoss * BrainDeficit)) : 1f;

    /// <summary>揺れと、遅れて感じる重心の速さを 1 歩進める（<see cref="TickCondition"/> から）。</summary>
    private void UpdateBrainBalance(float dt)
    {
        if (!UsesBrainBalance)
        {
            return;
        }

        var deficit = BrainDeficit;
        var velocity = CenterOfMassVelocity;
        var actual = new Vector2(velocity.X, velocity.Z);
        if (deficit <= 0f || IsDead)
        {
            _swaySalt = 0;
            _swayDrive = _sway = VerticalError = Vector2.Zero;
            _sensedComVelocity = actual;
            return;
        }

        if (_swaySalt == 0)
        {
            _swaySalt = (BitConverter.SingleToInt32Bits(HeadPosition.X) ^ (BitConverter.SingleToInt32Bits(HeadPosition.Z) * 31)) | 1;
            _swayIndex = 0;
        }

        // 平均へ戻る乱歩（オルンシュタイン・ウーレンベック）を、同じ時定数でもう一度ならす（分散が半分になるので √2 を掛ける）: 感じ方がゆっくりずれ、跳ねない。
        var tau = MathF.Max(0.01f, _tuning.BrainSwaySeconds);
        var kick = MathF.Sqrt(2f * dt / tau) * MathF.Sqrt(12f); // 一様乱数（分散 1/12）を分散 1 に
        var noise = new Vector2(Hash01(_swayIndex, _swaySalt) - 0.5f, Hash01(_swayIndex, _swaySalt ^ 0x5bd1e995) - 0.5f);
        _swayIndex++;
        _swayDrive += (-_swayDrive * (dt / tau)) + (noise * kick);
        _sway += (_swayDrive - _sway) * (dt / tau);
        VerticalError = _sway * (MathF.Sqrt(2f) * _tuning.BrainSway * deficit);

        var lag = _tuning.BrainBalanceLag * deficit;
        _sensedComVelocity = Vector2.Lerp(_sensedComVelocity, actual, dt / (lag + dt));
    }

    /// <summary>感じている重心の位置のずれ [m]（水平）: 床からの高さ <paramref name="height"/> × tan 鉛直の誤差。</summary>
    private Vector3 SensedShift(float height)
    {
        var limit = _tuning.MaxLeanRadians;
        return new Vector3(MathF.Tan(Math.Clamp(VerticalError.X, -limit, limit)), 0f, MathF.Tan(Math.Clamp(VerticalError.Y, -limit, limit))) * MathF.Max(0f, height);
    }

    /// <summary>釣り合いの制御が使う、感じている重心とその速さ。切なら本当の値そのもの。</summary>
    private (Vector3 Position, Vector3 Velocity) SensedCenter(float groundY)
    {
        var com = CenterOfMass;
        var velocity = CenterOfMassVelocity;
        return UsesBrainBalance && BrainDeficit > 0f
            ? (com + SensedShift(com.Y - groundY), new Vector3(_sensedComVelocity.X, velocity.Y, _sensedComVelocity.Y))
            : (com, velocity);
    }

    /// <summary>感じる鉛直に合わせて体の軸を立てたときの、本当の傾き（向きの座標系の前傾・横の傾き [rad]、<see cref="BalanceLean"/> と同じ向き）: 誤差の逆。</summary>
    private (float Pitch, float Roll) MisjudgedLean()
    {
        var local = Vector3.Transform(new Vector3(-VerticalError.X, 0f, -VerticalError.Y), Quaternion.CreateFromAxisAngle(Vector3.UnitY, -_facingYaw));
        return (local.Z, -local.X);
    }
}
