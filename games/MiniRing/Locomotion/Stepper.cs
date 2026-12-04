using System.Numerics;

namespace MiniRing.Locomotion;

/// <summary>踏み出しの相（F7）。</summary>
internal enum StepPhase
{
    /// <summary>立っている（足ごとの床の力の制御だけ）。</summary>
    Stand,

    /// <summary>体重を立つ足へ移している（踏み出す足が軽くなるまで）。</summary>
    Transfer,

    /// <summary>踏み出す足を着地点へ運んでいる。</summary>
    Swing,

    /// <summary>着地した足に荷重を戻している。重心の置き場は 2 つの足の真ん中。</summary>
    Land,
}

/// <summary>踏み出しの部品が上へ返す指令（F7 の API）。</summary>
/// <param name="Phase">いまの相。</param>
/// <param name="SwingFoot">踏み出す足（<see cref="StepPhase.Stand"/> のときは -1）。</param>
/// <param name="WeightShift">重心の置き場の上書き（<see cref="LocomotionGoal.WeightShift"/> と同じ意味: 0 = 足 0 の上、1 = 足 1 の上）。null なら上書きしない。</param>
/// <param name="Target">浮いた足の足首の目標（<see cref="StepPhase.Swing"/> のときだけ）。</param>
internal readonly record struct StepCommand(StepPhase Phase, int SwingFoot, float? WeightShift, SwingTarget? Target);

/// <summary>
/// 踏み出しの部品（F7、docs/plans/LOWER_BODY_COMPONENTS_PLAN.md）: 捕捉点が足の押せる範囲（足首の戦略で戻せる範囲）の外へ出たら、足を 1 歩置いて支えを広げる。
/// 上（F6 の捕捉点の制御）は「どこへ戻したいか」だけを言い、この部品が (1) どの足で踏み出すか（捕捉点に近い足）、(2) 体重をもう一方の足へ移す、(3) 着地点（着地の時刻の捕捉点
/// <see cref="Dcm.TouchdownCapture"/>）へ足首を運ぶ（<see cref="SwingTarget"/> を下の脚の部品 <see cref="SwingLeg"/> へ）、(4) 着地したら置き場を 2 つの足の真ん中へ、を決める。
/// 軸（CLAUDE.md §1.1）: 出すのは目標（足首の位置の経路・重心の置き場）だけで、位置や姿勢は書かない。決定的（時計・乱数なし）。
/// 近道（§8）: 相の切り替えは時間と荷重の閾値（物理量: 足の荷重が体重の何割か）。
/// </summary>
internal sealed class Stepper
{
    private readonly LocomotionTuning _tuning;
    private StepPhase _phase = StepPhase.Stand;
    private int _swing = -1;
    private float _phaseTime;
    private Vector3 _ankleStart;
    private Vector3 _ankleLanding;
    private Vector2 _swingStartCenter;
    private Vector3 _standOffset;
    private Vector3 _otherStart;
    private Vector3 _otherTarget;
    private float _joinStart = -1f;

    internal Stepper(LocomotionTuning tuning)
    {
        _tuning = tuning;
    }

    /// <summary>いまの相（診断）。</summary>
    internal StepPhase Phase => _phase;

    /// <summary>踏み出す足（立っているときは -1。診断）。</summary>
    internal int SwingFoot => _swing;

    /// <summary>踏み出した回数（診断）。</summary>
    internal int Steps { get; private set; }

    /// <summary>直前に決めた着地の足首の位置（診断）。</summary>
    internal Vector3 Landing => _ankleLanding;

    /// <summary>踏み出しを取りやめて立ちに戻る（層が駆動を持たない歩）。</summary>
    internal void Reset()
    {
        _phase = StepPhase.Stand;
        _swing = -1;
        _phaseTime = 0f;
        _joinStart = -1f;
    }

    /// <summary>
    /// 1 歩進める。<paramref name="state"/> は今の測り、<paramref name="footCenters"/> は足ごとの足裏の中心（XZ）、<paramref name="loadShare"/> は足ごとの荷重の割合（足 0・足 1 の合計 1）。
    /// </summary>
    internal StepCommand Update(Fighter fighter, LocomotionState state, float dt, ReadOnlySpan<Vector2> footCenters, ReadOnlySpan<float> loadShare, Vector2 commandVelocity = default, Vector2? reference = null, Vector2 wantedVelocity = default)
    {
        if (_tuning.StepTriggerDeficit <= 0f)
        {
            return new StepCommand(StepPhase.Stand, -1, null, null);
        }

        _phaseTime += dt;
        switch (_phase)
        {
            case StepPhase.Stand:
                if (Deficit(fighter, state, reference, commandVelocity, wantedVelocity) > _tuning.StepTriggerDeficit)
                {
                    // 踏み出す足: 既定は捕捉点に近い足。StepLightFoot なら、いま荷重の軽い足（押しで荷重が動いた足。重い足を持ち上げると骨盤が傾く）。
                    _swing = _tuning.StepLightFoot
                        ? (loadShare[0] <= loadShare[1] ? 0 : 1)
                        : (Vector2.DistanceSquared(footCenters[0], state.Capture) <= Vector2.DistanceSquared(footCenters[1], state.Capture) ? 0 : 1);
                    Enter(StepPhase.Transfer);
                }

                break;
            case StepPhase.Transfer:
                if (loadShare[_swing] < _tuning.StepLiftLoad || _phaseTime > _tuning.StepTransferSeconds)
                {
                    BeginSwing(fighter, state, footCenters, commandVelocity);
                    Enter(StepPhase.Swing);
                }

                break;
            case StepPhase.Swing:
                if (_phaseTime >= _tuning.StepSeconds)
                {
                    Steps++;
                    BeginJoin(fighter);
                    Enter(StepPhase.Land);
                }
                else if (_tuning.StepReplanRate > 0f)
                {
                    Replan(state, footCenters, commandVelocity, dt);
                }

                break;
            case StepPhase.Land:
                if (_tuning.StepJoin)
                {
                    // 着地した足に荷重が乗ってから（または待ち時間が過ぎたら）、取り残された足を低く滑らせて揃える（荷重が乗らないうちに遊脚にすると、片足立ちで崩れた）。
                    if (_joinStart < 0f && (loadShare[_swing] >= _tuning.StepJoinLoad || _phaseTime >= _tuning.StepJoinWait))
                    {
                        _joinStart = _phaseTime;
                        BeginJoin(fighter);
                    }

                    if (_joinStart >= 0f && _phaseTime - _joinStart >= _tuning.StepJoinSeconds)
                    {
                        _swing = -1;
                        Enter(StepPhase.Stand);
                    }
                }
                else if (_phaseTime >= _tuning.StepLandSeconds)
                {
                    _swing = -1;
                    Enter(StepPhase.Stand);
                }

                break;
        }

        return Command(footCenters);
    }

    private void Enter(StepPhase phase)
    {
        _phase = phase;
        _phaseTime = 0f;
        _joinStart = -1f;
    }

    /// <summary>捕捉点が、足の押せる範囲の外へ出ている距離 [m]。</summary>
    private float Deficit(Fighter fighter, LocomotionState state, Vector2? reference, Vector2 commandVelocity, Vector2 wantedVelocity)
    {
        if (_tuning.StepTriggerPredicted && reference is { } wanted && state.Support.Length >= 3)
        {
            // 捕捉できるか: 今の制御が出す CMP（足の範囲へ射影したもの）のまま踏み出しの時間 T が過ぎたとき、捕捉点 ξ(T) = p + (ξ − p) e^{ωT} が足の押せる範囲の外へ出るか（出る距離）。
            // 出るなら、足首の戦略では間に合わない（今の制御のまま待つと捕捉できない）ので、足を置いて範囲を広げる。範囲の外へ指令した CMP は足が出せないので射影する。
            var half = fighter.HalfExtents.Foot;
            var region = SoleGeometry.Inset(state.Support, _tuning.FootCopMarginRatio * MathF.Min(half.X, half.Z));
            var command = Dcm.CmpCommand(state.Capture, commandVelocity, wanted, state.Omega, _tuning.CaptureRate);
            var projected = SoleGeometry.NearestInside(command, region);
            var horizon = _tuning.StepSeconds + (_tuning.StepLandShare * _tuning.StepLandSeconds);
            var predicted = Dcm.TouchdownCapture(state.Capture, projected, state.Omega, horizon);
            if (_tuning.StepPredictRelative)
            {
                // 参照の道からのずれで測る: 参照の捕捉点は指令の速さで T 先へ進む（ξ_ref(T) = ξ_ref + v T）ので、予測 ξ(T) からその進みを引く（ξ(T) − ξ_ref(T) を、今の参照の位置に足したもの）。
                // 止まっていれば 0 で絶対の予測と同じ。歩いていれば、重心が支えを先へ出ていくのは参照どおりなので、引き金にならない。
                // 参照の速さは、いま追っている指令の速さでなく入力元が求める速さ（StepPredictWantedVelocity。指令の速さは加速の上限で追う途中は小さく、始めの数歩で歩きが引き金になる）。
                predicted -= (_tuning.StepPredictWantedVelocity ? wantedVelocity : commandVelocity) * horizon;
            }

            var distance = Vector2.Distance(SoleGeometry.NearestInside(predicted, region), predicted);
            // 予測の閾値 StepTriggerPredictedDeficit を、今までの閾値 StepTriggerDeficit に直した比で返す（呼び側は StepTriggerDeficit と比べる）。
            var predictedDeficit = _tuning.StepTriggerPredictedDeficit > 0f ? distance * (_tuning.StepTriggerDeficit / _tuning.StepTriggerPredictedDeficit) : distance;
            // 今までの引き金に足す形（StepPredictAddsToOld）: 参照が範囲を出て歩く足は今まで通り引き、参照からの予測のずれがあるときだけ足す。
            return _tuning.StepPredictAddsToOld ? MathF.Max(predictedDeficit, OldDeficit(fighter, state, reference)) : predictedDeficit;
        }

        return OldDeficit(fighter, state, reference);
    }

    private float OldDeficit(Fighter fighter, LocomotionState state, Vector2? reference)
    {
        var deficit = DeficitOf(fighter, state, state.Capture);
        return _tuning.StepTriggerOnReference && reference is { } point ? MathF.Max(deficit, DeficitOf(fighter, state, point)) : deficit;
    }

    private float DeficitOf(Fighter fighter, LocomotionState state, Vector2 point)
    {
        // 押せる範囲は、足の作用が実際に圧力中心を置ける範囲（足裏の点の凸包を FootCopMarginRatio で縮めたもの）。測りの Pushable（余裕 0.5 固定）で測ると、
        // 余裕の小さい足の駆動（対の道は 0）で、足首の戦略で戻せるのに踏み出してしまう（打たれていないのに倒れる: S2 の B7）。
        if (!_tuning.StepTriggerUsesActuatorMargin)
        {
            return state.Pushable.Length == 0 ? 0f : Vector2.Distance(SoleGeometry.NearestInside(point, state.Pushable), point);
        }

        if (state.Support.Length == 0)
        {
            return 0f;
        }

        var half = fighter.HalfExtents.Foot;
        var region = SoleGeometry.Inset(state.Support, _tuning.FootCopMarginRatio * MathF.Min(half.X, half.Z));
        return Vector2.Distance(SoleGeometry.NearestInside(point, region), point);
    }

    /// <summary>着地の足首の位置を決める: 立つ足を支点にして、着地の時刻の捕捉点へ足の中心を置く（足首は足の中心からのずれを保つ）。</summary>
    private void BeginSwing(Fighter fighter, LocomotionState state, ReadOnlySpan<Vector2> footCenters, Vector2 commandVelocity)
    {
        var chain = fighter.GetLegChain(_swing);
        _ankleStart = chain.Ankle;
        _swingStartCenter = footCenters[_swing];
        var stance = 1 - _swing;
        // 着地のあと取り残される足（立っていた足）を揃える先: 今の足の幅（ふたつの足首の水平の差）を保つ。
        var other = fighter.GetLegChain(stance).Ankle;
        _standOffset = new Vector3(other.X - _ankleStart.X, 0f, other.Z - _ankleStart.Z);
        // 残り時間: 運ぶ時間 + 着地して荷重が乗るまでの余裕。立つ足の中心を CMP とみなす（立つ足の上に圧力中心を置く）。
        _ankleLanding = LandingFor(state, footCenters, commandVelocity, _tuning.StepSeconds);
    }

    /// <summary>残り時間 <paramref name="swingLeft"/> で着地する足首の位置（足の中心の移動は <see cref="LocomotionTuning.StepMaxLength"/> まで、始点は踏み出しの始めの足の中心）。</summary>
    private Vector3 LandingFor(LocomotionState state, ReadOnlySpan<Vector2> footCenters, Vector2 commandVelocity, float swingLeft)
    {
        var stance = 1 - _swing;
        var period = swingLeft + (_tuning.StepLandShare * _tuning.StepLandSeconds);
        var touchdown = Dcm.TouchdownCapture(state.Capture, footCenters[stance], state.Omega, period);
        var speed = commandVelocity.Length();
        if (speed > 1e-3f)
        {
            // 指令の速さで進むあいだは、定常の歩の置きずれ b（Dcm.ForwardOffset: 歩幅 = 速さ × 拍）だけ、着地の時刻の捕捉点の手前に置く（捕捉点そのものへ置くと、足が前へ出すぎる）。
            touchdown -= commandVelocity / speed * Dcm.ForwardOffset(speed * period, state.Omega, period);
        }

        var move = touchdown - _swingStartCenter;
        var length = move.Length();
        if (length > _tuning.StepMaxLength)
        {
            move *= _tuning.StepMaxLength / length;
        }

        return new Vector3(_ankleStart.X + move.X, _ankleStart.Y, _ankleStart.Z + move.Y);
    }

    /// <summary>運んでいるあいだ、残り時間での予測へ着地点を寄せる（<see cref="LocomotionTuning.StepReplanRate"/>）。</summary>
    private void Replan(LocomotionState state, ReadOnlySpan<Vector2> footCenters, Vector2 commandVelocity, float dt)
    {
        var left = MathF.Max(_tuning.StepSeconds - _phaseTime, 0f);
        var wanted = LandingFor(state, footCenters, commandVelocity, left);
        var delta = wanted - _ankleLanding;
        delta.Y = 0f;
        var limit = _tuning.StepReplanRate * dt;
        var length = delta.Length();
        if (length > limit)
        {
            delta *= limit / length;
        }

        _ankleLanding += delta;
    }

    /// <summary>
    /// 着地のあと、取り残された足（立っていた足）を、着地した足の横へ運ぶ（2 歩目）。運ばないと、骨盤が先へ行ったあと取り残された足が、姿勢の PD で後ろへ引きずられて持ち上がり、崩れた。
    /// 目標は、着地した足首の位置 + 踏み出す前の足の幅（<see cref="_standOffset"/>）、高さは踏み出す前の足首の高さ。
    /// </summary>
    private void BeginJoin(Fighter fighter)
    {
        var landed = fighter.GetLegChain(_swing).Ankle;
        _otherStart = fighter.GetLegChain(1 - _swing).Ankle;
        _otherTarget = new Vector3(landed.X + _standOffset.X, _ankleStart.Y, landed.Z + _standOffset.Z);
    }

    private StepCommand Command(ReadOnlySpan<Vector2> footCenters)
    {
        switch (_phase)
        {
            case StepPhase.Transfer:
                return new StepCommand(_phase, _swing, _swing == 0 ? 1f : 0f, null);
            case StepPhase.Swing:
                var s = Math.Clamp(_phaseTime / _tuning.StepSeconds, 0f, 1f);
                return new StepCommand(_phase, _swing, _swing == 0 ? 1f : 0f, PathTarget(s));
            case StepPhase.Land:
                // 重心の置き場は着地した足の上、取り残された足を 2 歩目で揃える（遊脚）。
                var landedShift = _tuning.StepLandOnLanded ? (_swing == 0 ? 0f : 1f) : 0.5f;
                var joining = _tuning.StepJoin && _joinStart >= 0f;
                var joined = joining ? Math.Clamp((_phaseTime - _joinStart) / _tuning.StepJoinSeconds, 0f, 1f) : 0f;
                return new StepCommand(_phase, 1 - _swing, landedShift, joining ? JoinTarget(joined) : null);
            default:
                return new StepCommand(StepPhase.Stand, -1, null, null);
        }
    }

    /// <summary>
    /// 足首の経路（0 → 1 の正規化した時刻 s）の位置・速度・加速度（解析的な微分）: 水平は最小躍度の曲線 m(s) = 10s³ − 15s⁴ + 6s⁵ で始点から着地へ、持ち上げは半周期の山 sin(πs) で
    /// <see cref="LocomotionTuning.StepLift"/> まで。始まり（s = 0）と終わり（s = 1）で速度・加速度は 0（水平）。
    /// </summary>
    private SwingTarget PathTarget(float s) => PathTarget(s, _ankleStart, _ankleLanding, _tuning.StepSeconds);

    private SwingTarget JoinTarget(float s) => PathTarget(s, _otherStart, _otherTarget, _tuning.StepJoinSeconds, _tuning.StepJoinLift);

    private SwingTarget PathTarget(float s, Vector3 start, Vector3 end, float t, float? liftOverride = null)
    {
        var m = s * s * s * (10f + (s * ((6f * s) - 15f)));
        var dm = 30f * s * s * (1f - s) * (1f - s);
        var ddm = 60f * s * (1f - (3f * s) + (2f * s * s));
        var lift = liftOverride ?? _tuning.StepLift;
        var delta = end - start;
        var position = new Vector3(start.X + (delta.X * m), start.Y + (lift * MathF.Sin(MathF.PI * s)) + (delta.Y * m), start.Z + (delta.Z * m));
        var velocity = new Vector3(delta.X * dm, (lift * MathF.PI * MathF.Cos(MathF.PI * s)) + (delta.Y * dm), delta.Z * dm) / t;
        var acceleration = new Vector3(delta.X * ddm, (-lift * MathF.PI * MathF.PI * MathF.Sin(MathF.PI * s)) + (delta.Y * ddm), delta.Z * ddm) / (t * t);
        return new SwingTarget(position, velocity, acceleration);
    }
}
