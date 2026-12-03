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

    internal Stepper(LocomotionTuning tuning)
    {
        _tuning = tuning;
    }

    /// <summary>いまの相（診断）。</summary>
    internal StepPhase Phase => _phase;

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
    }

    /// <summary>
    /// 1 歩進める。<paramref name="state"/> は今の測り、<paramref name="footCenters"/> は足ごとの足裏の中心（XZ）、<paramref name="loadShare"/> は足ごとの荷重の割合（足 0・足 1 の合計 1）。
    /// </summary>
    internal StepCommand Update(Fighter fighter, LocomotionState state, float dt, ReadOnlySpan<Vector2> footCenters, ReadOnlySpan<float> loadShare)
    {
        if (_tuning.StepTriggerDeficit <= 0f)
        {
            return new StepCommand(StepPhase.Stand, -1, null, null);
        }

        _phaseTime += dt;
        switch (_phase)
        {
            case StepPhase.Stand:
                if (Deficit(state) > _tuning.StepTriggerDeficit && state.Pushable.Length > 0)
                {
                    // 捕捉点に近い足で踏み出す。
                    _swing = Vector2.DistanceSquared(footCenters[0], state.Capture) <= Vector2.DistanceSquared(footCenters[1], state.Capture) ? 0 : 1;
                    Enter(StepPhase.Transfer);
                }

                break;
            case StepPhase.Transfer:
                if (loadShare[_swing] < _tuning.StepLiftLoad || _phaseTime > _tuning.StepTransferSeconds)
                {
                    BeginSwing(fighter, state, footCenters);
                    Enter(StepPhase.Swing);
                }

                break;
            case StepPhase.Swing:
                if (_phaseTime >= _tuning.StepSeconds)
                {
                    Steps++;
                    Enter(StepPhase.Land);
                }

                break;
            case StepPhase.Land:
                if (_phaseTime >= _tuning.StepLandSeconds)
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
    }

    /// <summary>捕捉点が、足の押せる範囲（足裏の点の凸包を余裕だけ縮めたもの）の外へ出ている距離 [m]。</summary>
    private static float Deficit(LocomotionState state)
    {
        if (state.Pushable.Length == 0)
        {
            return 0f;
        }

        return Vector2.Distance(SoleGeometry.NearestInside(state.Capture, state.Pushable), state.Capture);
    }

    /// <summary>着地の足首の位置を決める: 立つ足を支点にして、着地の時刻の捕捉点へ足の中心を置く（足首は足の中心からのずれを保つ）。</summary>
    private void BeginSwing(Fighter fighter, LocomotionState state, ReadOnlySpan<Vector2> footCenters)
    {
        var chain = fighter.GetLegChain(_swing);
        _ankleStart = chain.Ankle;
        var stance = 1 - _swing;
        // 残り時間: 運ぶ時間 + 着地して荷重が乗るまでの余裕。立つ足の中心を CMP とみなす（立つ足の上に圧力中心を置く）。
        var touchdown = Dcm.TouchdownCapture(state.Capture, footCenters[stance], state.Omega, _tuning.StepSeconds + (_tuning.StepLandShare * _tuning.StepLandSeconds));
        var current = footCenters[_swing];
        var move = touchdown - current;
        var length = move.Length();
        if (length > _tuning.StepMaxLength)
        {
            move *= _tuning.StepMaxLength / length;
        }

        var landing = current + move;
        _ankleLanding = new Vector3(_ankleStart.X + (landing.X - current.X), _ankleStart.Y, _ankleStart.Z + (landing.Y - current.Y));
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
                return new StepCommand(_phase, _swing, 0.5f, null);
            default:
                return new StepCommand(StepPhase.Stand, -1, null, null);
        }
    }

    /// <summary>
    /// 足首の経路（0 → 1 の正規化した時刻 s）の位置・速度・加速度（解析的な微分）: 水平は最小躍度の曲線 m(s) = 10s³ − 15s⁴ + 6s⁵ で始点から着地へ、持ち上げは半周期の山 sin(πs) で
    /// <see cref="LocomotionTuning.StepLift"/> まで。始まり（s = 0）と終わり（s = 1）で速度・加速度は 0（水平）。
    /// </summary>
    private SwingTarget PathTarget(float s)
    {
        var t = _tuning.StepSeconds;
        var m = s * s * s * (10f + (s * ((6f * s) - 15f)));
        var dm = 30f * s * s * (1f - s) * (1f - s);
        var ddm = 60f * s * (1f - (3f * s) + (2f * s * s));
        var lift = _tuning.StepLift;
        var delta = _ankleLanding - _ankleStart;
        var position = new Vector3(_ankleStart.X + (delta.X * m), _ankleStart.Y + (lift * MathF.Sin(MathF.PI * s)), _ankleStart.Z + (delta.Z * m));
        var velocity = new Vector3(delta.X * dm, lift * MathF.PI * MathF.Cos(MathF.PI * s), delta.Z * dm) / t;
        var acceleration = new Vector3(delta.X * ddm, -lift * MathF.PI * MathF.PI * MathF.Sin(MathF.PI * s), delta.Z * ddm) / (t * t);
        return new SwingTarget(position, velocity, acceleration);
    }
}
