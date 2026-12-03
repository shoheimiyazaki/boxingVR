using System.Numerics;

namespace MiniRing.Locomotion;

/// <summary>
/// 骨盤・胴の向きの部品（F4、docs/plans/LOWER_BODY_COMPONENTS_PLAN.md）: 骨盤の向き（3 軸）を目標へ戻す、重心まわりの床のモーメント [N·m]（ワールド）を出す。
/// 上の部品（F5 立脚の配り）は、このモーメントを足ごとの力と圧力中心に配る。股の関節トルクは足の部品（F3 の静力学）が受け止める
/// （脚が足首の力を受け止める 6 成分は、床の力 3 + モーメント 3 でちょうど使い切られるので、骨盤を直接ひねるトルクは別に持たない: 骨盤の向きは床のモーメントで変える）。
/// 式（3 軸とも同じ形）: M = I ωn² (向きの誤差) − 2ζ ωn L。向きの誤差は、骨盤の上向きを鉛直へ戻す回転（ロール・ピッチ）と、前向きの水平角の差（ヨー）。
/// L は重心まわりの全身の角運動量（骨盤の角速度で取ると 1 歩ごとに符号を返して崩れた: support-pair S1）、I は部位の質量 × 重心からの距離² の和（部位自身の慣性は小さいので除く）。
/// 軸（CLAUDE.md §1.1・§1.3）: 目標はヨーの向き（<see cref="Capture"/> で取る）と鉛直。向きを書き込まず、モーメントを出すだけ。種類による分岐なし。
/// </summary>
internal sealed class TrunkOrientation
{
    private readonly LocomotionTuning _tuning;
    private float _yawReference;
    private bool _captured;

    internal TrunkOrientation(LocomotionTuning tuning)
    {
        _tuning = tuning;
    }

    /// <summary>骨盤のヨーの、落ち着いたときの向きからのずれ [rad]（診断）。</summary>
    internal float YawError { get; private set; }

    /// <summary>骨盤の上向きの鉛直からの傾き [rad]（診断）。</summary>
    internal float TiltError { get; private set; }

    /// <summary>落ち着いたときの骨盤の向き（ヨー）を目標に取る（鉛直は常に目標）。</summary>
    internal void Capture(Fighter fighter)
    {
        _yawReference = Yaw(fighter);
        _captured = true;
    }

    /// <summary>取った目標を捨てる（層が駆動を持たない歩）。</summary>
    internal void Release() => _captured = false;

    /// <summary>骨盤の前向きの水平角（Z が前、+X へ回る向きが正）。</summary>
    internal static float Yaw(Fighter fighter)
    {
        var forward = Vector3.Transform(Vector3.UnitZ, fighter.World.GetState(fighter.Parts.Pelvis).Orientation);
        return MathF.Atan2(forward.X, forward.Z);
    }

    private static float Wrap(float a)
    {
        while (a > MathF.PI)
        {
            a -= 2f * MathF.PI;
        }

        while (a < -MathF.PI)
        {
            a += 2f * MathF.PI;
        }

        return a;
    }

    /// <summary>
    /// 遊脚の加速の反作用（前向きの項）: 遊脚の重さ（腿・すね・足）× 足首の加速 の力は、股で骨盤へ逆向きに掛かる。その重心まわりのモーメント r × (−m a) を、
    /// <see cref="LocomotionTuning.TrunkSwingReaction"/> 倍だけ打ち消す床のモーメント（= r × m a の倍）を返す（傾きの誤差を待たない）。遊脚でなければ 0。
    /// </summary>
    internal Vector3 SwingReactionMoment(Fighter fighter, Vector3 com, int swingFoot, SwingTarget? target)
    {
        if (_tuning.TrunkSwingReaction <= 0f || swingFoot < 0 || target is not { } t)
        {
            return Vector3.Zero;
        }

        var chain = fighter.GetLegChain(swingFoot);
        var world = fighter.World;
        var mass = world.GetMass(chain.Thigh) + world.GetMass(chain.Shin) + world.GetMass(chain.Heel) + world.GetMass(chain.Toe);
        return _tuning.TrunkSwingReaction * Vector3.Cross(chain.Hip - com, mass * t.Acceleration);
    }

    /// <summary>
    /// 重心まわりの床のモーメント（ワールド）を出す。<paramref name="com"/> は重心、<paramref name="angularMomentum"/> は重心まわりの全身の角運動量。
    /// 目標を取っていないとき（落ち着く前）は 0。
    /// </summary>
    internal Vector3 Moment(Fighter fighter, Vector3 com, Vector3 angularMomentum)
    {
        if (!_captured)
        {
            return Vector3.Zero;
        }

        var world = fighter.World;
        // 重心まわりの慣性（質点分。軸ごと）。
        var ixx = 0f;
        var iyy = 0f;
        var izz = 0f;
        foreach (var id in fighter.AllParts)
        {
            if (!fighter.Owns(id))
            {
                continue;
            }

            var r = world.GetState(id).Position - com;
            var m = world.GetMass(id);
            ixx += m * ((r.Y * r.Y) + (r.Z * r.Z));
            iyy += m * ((r.X * r.X) + (r.Z * r.Z));
            izz += m * ((r.X * r.X) + (r.Y * r.Y));
        }

        var moment = Vector3.Zero;
        var damping = 2f * _tuning.TrunkDampingRatio;

        var pelvis = world.GetState(fighter.Parts.Pelvis);
        var up = Vector3.Transform(Vector3.UnitY, pelvis.Orientation);
        // 上向きを鉛直へ回すトルクの向き = 上 × 鉛直（大きさ = 傾きの sin）。
        var tilt = Vector3.Cross(up, Vector3.UnitY);
        TiltError = MathF.Asin(Math.Clamp(tilt.Length(), 0f, 1f));
        // 前後（X まわり）は横（Z まわり）と別の固さ: 前後は重心の捕捉点の制御（足の前後の押せる範囲）と圧力中心の動く幅を分け合う。それぞれ 0 で戻さない。
        var rollHz = _tuning.TrunkTiltHz;
        var pitchHz = _tuning.TrunkPitchHz >= 0f ? _tuning.TrunkPitchHz : rollHz;
        if (pitchHz > 0f)
        {
            var pn = 2f * MathF.PI * pitchHz;
            moment.X += (ixx * pn * pn * tilt.X) - (damping * pn * angularMomentum.X);
        }

        if (rollHz > 0f)
        {
            var wn = 2f * MathF.PI * rollHz;
            moment.Z += (izz * wn * wn * tilt.Z) - (damping * wn * angularMomentum.Z);
        }

        YawError = Wrap(Yaw(fighter) - _yawReference);
        if (_tuning.YawHoldHz > 0f)
        {
            var wn = 2f * MathF.PI * _tuning.YawHoldHz;
            moment.Y += -(iyy * wn * wn * YawError) - (2f * _tuning.YawHoldDampingRatio * wn * angularMomentum.Y);
        }

        return moment;
    }
}
