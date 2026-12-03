using System.Numerics;

namespace MiniRing.Locomotion;

/// <summary>
/// 下半身の部品を積んだ立つ制御（docs/plans/LOWER_BODY_COMPONENTS_PLAN.md の F6 → F4 → F5 → F3 → F2）。毎物理の歩に、
/// F6 重心（捕捉点の参照へ戻す CMP の指令と縦の力: 床の合力）→ F4 骨盤の向き（床のモーメントを足す）→ F5 立脚の配り（足ごとの力・圧力中心）→
/// F2 足の作用（足首・つま先のトルク）→ F3 脚（股・膝のトルク）の順に、上が欲しい力学量だけを言い、下が関節トルクにする。一枚岩の層（<see cref="LocomotionLayer"/>）との違いは、
/// 足ごとの指令を持つこと（足の作用が足ごとに圧力中心と足の平らを保つ）と、脚の静力学を足の部品の結果から出すこと。
/// 外の力（ホバー・足を引く力）は使わない。立ち姿が落ち着くまで（<see cref="LocomotionTuning.SettleSeconds"/>）は、体重を支えるだけ。
/// </summary>
internal sealed class StandController
{
    private readonly LocomotionTuning _tuning;
    private readonly StanceLeg _stance;
    private readonly SwingLeg _swing;
    private readonly Stepper _stepper;
    private readonly TrunkOrientation _trunk;
    private readonly StanceSplit _split;
    private FootActuator _foot;
    private float _weight;
    private int _calls;
    private bool _armed;
    private float _heightReference;
    private float _dt = 1f / 240f;
    private Vector2 _captureReference;
    private float _defaultShift;
    private StepPhase _lastPhase = StepPhase.Stand;
    private Vector2 _perpendicular;
    private bool _legsCaptured;

    internal StandController(LocomotionTuning tuning, float weight)
    {
        _tuning = tuning;
        _weight = weight;
        _stance = new StanceLeg(tuning);
        _swing = new SwingLeg(tuning);
        _stepper = new Stepper(tuning);
        _trunk = new TrunkOrientation(tuning);
        _split = new StanceSplit(weight, tuning);
        _foot = new FootActuator(weight, tuning);
    }

    /// <summary>落ち着いて参照を取ったか。</summary>
    internal bool Armed => _armed;

    /// <summary>直前の歩の着いた足裏の点の数（診断）。</summary>
    internal int Grounded { get; private set; }

    /// <summary>直前の歩で配った床の合力（診断）。</summary>
    internal Vector3 Achieved { get; private set; }

    /// <summary>直前の歩の指令の床の合力（診断）。</summary>
    internal Vector3 CommandedForce { get; private set; }

    /// <summary>直前の歩の指令の床のモーメント（重心まわり、F4 込み。診断）。</summary>
    internal Vector3 CommandedMoment { get; private set; }

    /// <summary>直前の歩の CMP の指令（診断）。</summary>
    internal Vector2 CommandedCmp { get; private set; }

    /// <summary>捕捉点の参照と実測の差（診断）。</summary>
    internal Vector2 CaptureError { get; private set; }

    /// <summary>足ごとの荷重の割合（診断。F5 の結果）。</summary>
    internal float[] Share { get; private set; } = new float[2];

    /// <summary>足ごとの指令の床の力（診断。F5 の結果）。</summary>
    internal Vector3[] FootForce { get; } = new Vector3[2];

    /// <summary>足の作用が圧力中心を内側へ寄せた（目標が足の外）か、足ごと（診断）。</summary>
    internal bool[] FootSaturated { get; } = new bool[2];

    /// <summary>踏み出し（F7）の相と回数（診断）。</summary>
    internal StepPhase StepPhase => _stepper.Phase;

    internal int Steps => _stepper.Steps;

    /// <summary>高さの参照（床から、診断）。</summary>
    internal float HeightReference => _heightReference;

    /// <summary>今の捕捉点の参照（落ち着く前は 0。診断）。</summary>
    internal Vector2 CaptureReferencePoint => _armed ? _captureReference : Vector2.Zero;

    internal float YawError => _trunk.YawError;

    internal float TiltError => _trunk.TiltError;

    /// <summary>非有限のトルクを捨てた回数（診断）。</summary>
    internal int NonFiniteSkips { get; private set; }

    /// <summary>層が駆動を持たない歩: 参照を捨てる。</summary>
    internal void Release()
    {
        _armed = false;
        _calls = 0;
        _legsCaptured = false;
        _lastPhase = StepPhase.Stand;
        _stepper.Reset();
        _trunk.Release();
        Share = new float[2];
        FootForce[0] = FootForce[1] = Vector3.Zero;
    }

    private void Apply(Fighter f, int parent, int child, Vector3 torque, float dt)
    {
        if (!float.IsFinite(torque.X + torque.Y + torque.Z))
        {
            NonFiniteSkips++;
            return;
        }

        f.ApplyJointTorque(parent, child, torque, dt);
    }

    /// <summary>踏み出し（F7）を 1 歩進める。着地して落ち着いたら、捕捉点の参照を新しい足の位置の上へ取り直す（取り直さないと、足を出した分だけ後ろの世界の点へ引き戻されて、また踏み出す）。</summary>
    private StepCommand StepUpdate(Fighter f, LocomotionState state, float dt)
    {
        var loadSum = MathF.Max(1e-6f, state.FootLoad[0] + state.FootLoad[1]);
        var step = _stepper.Update(f, state, dt, [FootCenter(state, 0), FootCenter(state, 1)], [state.FootLoad[0] / loadSum, state.FootLoad[1] / loadSum]);
        if (_lastPhase == StepPhase.Land && step.Phase == StepPhase.Stand)
        {
            _captureReference = Vector2.Lerp(FootCenter(state, 0), FootCenter(state, 1), _defaultShift) + _perpendicular;
        }

        _lastPhase = step.Phase;
        return step;
    }

    private void CaptureLegs(Fighter f)
    {
        for (var foot = 0; foot < 2; foot++)
        {
            _stance.Capture(f, foot);
            _swing.Capture(f, foot);
        }

        _legsCaptured = true;
    }

    internal void Run(Fighter f, float dt, in LocomotionGoal goal)
    {
        if (!_legsCaptured)
        {
            CaptureLegs(f);
        }

        _dt = dt;
        var state = LocomotionState.Measure(f, BoxingGame.RingSurfaceHeight, LocomotionParameters.Default);
        Grounded = state.GroundedCount;
        var gravity = MathF.Abs(f.World.Gravity.Y);
        var weight = state.Mass * gravity;
        if (MathF.Abs(weight - _weight) > 1e-3f * _weight)
        {
            _weight = weight;
            _split.SetWeight(weight);
            _foot = new FootActuator(weight, _tuning);
        }

        var command = new FootCommand[2];
        var armed = false;
        var step = new StepCommand(StepPhase.Stand, -1, null, null);
        if (state.GroundedCount >= 3)
        {
            armed = ++_calls >= (int)MathF.Round(_tuning.SettleSeconds / dt);
            if (armed && !_armed)
            {
                Arm(f, state);
            }

            if (armed)
            {
                step = StepUpdate(f, state, dt);
            }

            var effective = step.WeightShift is { } shift ? new LocomotionGoal(shift) : goal;
            var wrench = CenterOfMass(state, armed, effective, gravity);
            var extra = armed ? _trunk.Moment(f, state.Com, state.AngularMomentum) : Vector3.Zero;
            CommandedMoment = wrench.Torque + extra;
            var split = _split.Distribute(state, wrench.Force, wrench.Torque + extra);
            command = split.Feet;
            Achieved = split.Achieved;
            Share = split.Share;
        }
        else
        {
            // 着いている足が足りない（宙・倒れかけ）: 床の力は配れない。足は平らに、脚は姿勢を保つだけ。
            Achieved = Vector3.Zero;
            // 踏み出しの途中で接地が足りなくなっても（立つ足が縁へ転がる）、相は進める（止めると経路が古くなる。取りやめて遊脚を立脚にすると崩れた）。
            if (_armed)
            {
                step = StepUpdate(f, state, dt);
            }

            command[0] = new FootCommand(Vector3.Zero, Vector2.Zero);
            command[1] = new FootCommand(Vector3.Zero, Vector2.Zero);
            Share = new float[2];
        }

        for (var foot = 0; foot < 2; foot++)
        {
            var swinging = step.Phase == StepPhase.Swing && step.SwingFoot == foot && step.Target is not null;
            if (swinging)
            {
                // 浮いた足: 床の力は 0（足の作用は足を平らに保つだけ）、股・膝は足首を経路へ運ぶ。
                command[foot] = new FootCommand(Vector3.Zero, command[foot].CopTarget);
            }

            FootForce[foot] = command[foot].Force;
            var actuation = _foot.Compute(f, foot, command[foot], state.FloorY, dt);
            FootSaturated[foot] = actuation.Saturated;
            var legs = swinging ? _swing.Compute(f, foot, step.Target!.Value, dt) : _stance.Compute(f, foot, actuation, dt, _weight);
            var chain = f.GetLegChain(foot);
            Apply(f, chain.Pelvis, chain.Thigh, legs.Hip, dt);
            Apply(f, chain.Thigh, chain.Shin, legs.Knee, dt);
            Apply(f, chain.Shin, chain.Heel, actuation.AnkleTorque, dt);
            Apply(f, chain.Heel, chain.Toe, actuation.ToeTorque, dt);
        }
    }

    /// <summary>
    /// F6 重心: 捕捉点を参照へ戻す CMP の指令（<see cref="Dcm.CmpCommand"/>）と、高さの PD の縦の力から、床の合力（重心まわりのモーメント込み）を出す。
    /// 落ち着くまでは CMP = 重心の真下で、体重だけを支える。
    /// </summary>
    private Wrench CenterOfMass(LocomotionState state, bool armed, in LocomotionGoal goal, float gravity)
    {
        var z = state.Com.Y - state.FloorY;
        if (armed && _tuning.HeightReferenceSeconds > 0f)
        {
            // 高さの参照を、ゆっくり今の高さへ追わせる（洗い出し）: 伸び切りに近い膝は骨が体重を支え、高さの誤差が残り続けて、指令の縦の力が体重から外れる
            //（指令 0.74W で床 1.0W）。ゆっくりの変化（数秒）では指令が体重へ戻り、押し・体重移動の速い変化にだけ高さの PD が効く。
            _heightReference += (z - _heightReference) * MathF.Min(1f, _dt / _tuning.HeightReferenceSeconds);
        }

        var reference = armed ? ReferenceCapture(state, goal) : state.ComXZ;

        CaptureError = armed ? state.Capture - reference : Vector2.Zero;
        var cmp = armed && _tuning.CaptureRate > 0f
            ? Dcm.CmpCommand(state.Capture, Vector2.Zero, reference, state.Omega, _tuning.CaptureRate)
            : state.ComXZ;
        var horizontal = Dcm.HorizontalForce(state.Mass, state.ComXZ, cmp, state.Omega);
        var wn = 2f * MathF.PI * _tuning.HeightHz;
        var fz = armed
            ? state.Mass * (gravity + (wn * wn * (_heightReference - z)) - (2f * _tuning.HeightDampingRatio * wn * state.ComVelocity.Y))
            : state.Mass * gravity;
        if (_tuning.HeightForceLimit > 0f)
        {
            fz = MathF.Min(fz, _tuning.HeightForceLimit * state.Mass * gravity);
        }

        var force = new Vector3(horizontal.X, MathF.Max(0f, fz), horizontal.Y);
        CommandedForce = force;
        CommandedCmp = cmp;
        // 床の点 CMP に掛かる力 F の、重心まわりのモーメント。
        var moment = Vector3.Cross(new Vector3(cmp.X, state.FloorY, cmp.Y) - state.Com, force);
        return new Wrench(force, moment);
    }

    private void Arm(Fighter f, LocomotionState state)
    {
        _armed = true;
        // 脚の姿勢の基準は落ち着いたときの姿勢で取り直す（立ち直した最初の歩は膝が曲がった途中の姿勢のことがある）。
        CaptureLegs(f);
        _trunk.Capture(f);
        _heightReference = state.Com.Y - state.FloorY;
        var center0 = FootCenter(state, 0);
        var center1 = FootCenter(state, 1);
        // 捕捉点の参照: 落ち着いた捕捉点と、足裏の中心（2 つの足の真ん中）の間。落ち着いた位置は足裏の中心から後ろへ 10 cm ほどずれていて、
        // そこを基準にすると後ろへ押せる余裕が減る（支えの対 S2 の測り）。1 で落ち着いた位置のまま、0 で足裏の中心の上。
        var soleCentre = 0.5f * (center0 + center1);
        _captureReference = soleCentre + (_tuning.SettledOffsetShare * (state.Capture - soleCentre));
        var axis = center1 - center0;
        var length2 = axis.LengthSquared();
        _defaultShift = length2 > 1e-4f ? Vector2.Dot(_captureReference - center0, axis) / length2 : 0f;
        _perpendicular = _captureReference - Vector2.Lerp(center0, center1, _defaultShift);
    }

    private static Vector2 FootCenter(LocomotionState state, int foot)
    {
        var sum = Vector2.Zero;
        var n = 0;
        for (var i = 0; i < state.Points.Count; i++)
        {
            if (state.Points[i].Foot == foot)
            {
                sum += new Vector2(state.Points[i].Position.X, state.Points[i].Position.Z);
                n++;
            }
        }

        return n == 0 ? Vector2.Zero : sum / n;
    }

    private Vector2 ReferenceCapture(LocomotionState state, in LocomotionGoal goal)
    {
        if (goal.WeightShift is not { } w)
        {
            return _captureReference;
        }

        // 足は踏み出しで動くので、置き場は今の足裏の中心の間（立ち姿を取った中心ではなく）。
        return Vector2.Lerp(FootCenter(state, 0), FootCenter(state, 1), Math.Clamp(w, 0f, 1f)) + _perpendicular;
    }
}
