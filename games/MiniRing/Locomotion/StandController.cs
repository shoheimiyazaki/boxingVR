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
    private readonly IFootDrive _drive;
    private readonly Stepper _stepper;
    private readonly TrunkOrientation _trunk;
    private readonly StanceSplit _split;
    private float _weight;
    private int _calls;
    private bool _armed;
    private float _heightReference;
    private Vector2 _commandVelocity;
    private Vector2 _referenceOffset;
    private float _dt = 1f / 240f;
    private Vector2 _captureReference;
    private Vector2 _settledOffset; // 立った所の捕捉点（落ち着いた位置）の、足裏の中心からのずれ（参照に入れる割合の元）
    private float _shareApplied;    // 今の参照に入っているずれの割合（SettledOffsetWalkSpeed が有効なとき、指令の速さで変わる）
    private float _defaultShift;
    private StepPhase _lastPhase = StepPhase.Stand;
    private Vector2 _perpendicular;
    private bool _legsCaptured;
    private int _legCount = 2;

    internal StandController(LocomotionTuning tuning, float weight)
    {
        _tuning = tuning;
        _weight = weight;
        _drive = FootDrives.Create(tuning, weight);
        _stepper = new Stepper(tuning);
        _trunk = new TrunkOrientation(tuning);
        _split = new StanceSplit(weight, tuning);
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

    /// <summary>踏み出し（F7）は二足の部品（踏み出す足ともう一方の足の 2 本）で、足の数が 2 のときだけ動かす。多足は立つだけ（拍で踏み出す入力は別: docs/plans/GAIT_SPIKE.md §11.3 の 4）。</summary>
    private bool Steps2 => _legCount == 2;

    /// <summary>足ごとの指令の床の力（診断。F5 の結果）。</summary>
    internal Vector3[] FootForce { get; private set; } = new Vector3[2];

    /// <summary>足の作用が圧力中心を内側へ寄せた（目標が足の外）か、足ごと（診断）。</summary>
    internal bool[] FootSaturated { get; private set; } = new bool[2];

    /// <summary>関節ごとの、上限に対する要るトルクの最大の比（診断。関節の道のとき）。</summary>
    internal float[]? JointLimitUse => (_drive as JointFootDrive)?.LimitUse;

    /// <summary>踏み出し（F7）の相と回数（診断）。</summary>
    internal StepPhase StepPhase => _stepper.Phase;

    internal int Steps => _stepper.Steps;

    /// <summary>踏み出す足（診断）。</summary>
    internal int SwingFoot => _stepper.SwingFoot;

    /// <summary>直前に決めた着地の足首の位置（診断）。</summary>
    internal System.Numerics.Vector3 StepLanding => _stepper.Landing;

    /// <summary>高さの参照（床から、診断）。</summary>
    internal float HeightReference => _heightReference;

    /// <summary>今の捕捉点の参照（落ち着く前は 0。診断）。</summary>
    internal Vector2 CaptureReferencePoint => _armed ? _captureReference : Vector2.Zero;

    /// <summary>今の捕捉点の目標（基準点 + 指令の分、診断）。</summary>
    internal Vector2 ReferenceNow { get; private set; }

    /// <summary>足が出した床の力の作用点（足ごとの圧力中心を縦の力で重みづけ）から、配りに使った着いた足裏の凸包の縁までの距離 [m]（診断。内側が正、外が負。凸包が無ければ NaN）。圧力中心の余裕。</summary>
    internal float CmpMargin { get; private set; } = float.NaN;

    /// <summary>指令の CMP（配りの前の、捕捉点の戻しが求めた点）から、配りに使った着いた足裏の凸包の縁までの距離 [m]（診断。内側が正、外が負 = 足が出せる範囲の外へ指令している距離。凸包が無ければ NaN）。</summary>
    internal float CmdMargin { get; private set; } = float.NaN;

    /// <summary>配る合力（捕捉点の戻しの床の力 + 胴の傾きの戻し F4 のモーメント）の作用点から、着いた足裏の凸包の縁までの距離 [m]（診断。外が負。<see cref="CmdMargin"/> は F4 を含まない CMP）。</summary>
    internal float EffMargin { get; private set; } = float.NaN;

    /// <summary>F4 のモーメントが作用点をずらす大きさ [m]（診断。|M_F4 の水平成分| / 縦の力）。</summary>
    internal float TrunkTerm { get; private set; }

    /// <summary>指令の CMP と重心の水平の差 p − c の 3 つの項の大きさ [m]（診断）: 重心の位置の誤差の項 (k/ω)(c − ξ_ref)・重心の速さの項 (1 + k/ω)(ξ − c)・参照の速さの項 ξ̇_ref/ω。</summary>
    internal (float Position, float Velocity, float Reference) CmpTerms { get; private set; }

    /// <summary>圧力中心に最も近い凸包の縁の、外向きの単位法線（世界の水平。診断。<see cref="CmpMargin"/> と同じ刻みで更新。凸包が無ければ 0）。縁に張り付くとき、どの向きの縁か（前・後ろ・横）を見る。</summary>
    internal Vector2 CmpEdgeNormal { get; private set; }

    /// <summary>基準点の 3 つの項（診断）: 置き場（立つ姿勢の基準 / 踏み出し中の足裏の中心の間）・指令の積分（offset）・速さの項（v/ω）。</summary>
    internal (Vector2 Shift, Vector2 Offset, Vector2 Velocity) ReferenceParts { get; private set; }

    /// <summary>目標の速さに追いつく途中の指令速度（診断）。</summary>
    internal Vector2 CommandVelocityNow => _commandVelocity;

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
        _commandVelocity = Vector2.Zero;
        _referenceOffset = Vector2.Zero;
        _trunk.Release();
        Share = new float[_legCount];
        Array.Clear(FootForce);
    }

    /// <summary>足ごとの配列を体の脚の数に合わせる（二足 2、四足 4、六足 6…。初回と脚の数が変わったときだけ作り直す）。</summary>
    private void EnsureLegs(Fighter f)
    {
        if (f.LegCount == _legCount)
        {
            return;
        }

        _legCount = f.LegCount;
        Share = new float[_legCount];
        FootForce = new Vector3[_legCount];
        FootSaturated = new bool[_legCount];
    }

    /// <summary>入力元が今求めている重心の速さ（目標。実際の指令の速さ <see cref="CommandVelocityNow"/> は加速の上限で追い、踏み出しのあいだ 0 へ戻る）。</summary>
    private Vector2 _wantedVelocity;

    /// <summary>踏み出し（F7）を 1 歩進める。着地して落ち着いたら、捕捉点の参照を新しい足の位置の上へ取り直す（取り直さないと、足を出した分だけ後ろの世界の点へ引き戻されて、また踏み出す）。</summary>
    private StepCommand StepUpdate(Fighter f, LocomotionState state, float dt)
    {
        var loadSum = MathF.Max(1e-6f, state.FootLoad[0] + state.FootLoad[1]);
        var step = _stepper.Update(f, state, dt, [FootCenter(state, 0), FootCenter(state, 1)], [state.FootLoad[0] / loadSum, state.FootLoad[1] / loadSum], _commandVelocity, _captureReference + _referenceOffset + (_commandVelocity / state.Omega), _wantedVelocity);
        if (_lastPhase == StepPhase.Land && step.Phase == StepPhase.Stand)
        {
            var before = _captureReference + _referenceOffset;
            _captureReference = Vector2.Lerp(FootCenter(state, 0), FootCenter(state, 1), _defaultShift) + _perpendicular;
            // 動く指令があるあいだは参照の道を続ける（足の位置へ引き戻さない）。止まっていれば、足の位置へ戻す。
            _referenceOffset = _commandVelocity.LengthSquared() > 1e-4f ? before - _captureReference : Vector2.Zero;
        }

        _lastPhase = step.Phase;
        return step;
    }

    private void CaptureLegs(Fighter f)
    {
        _drive.CapturePosture(f);
        _legsCaptured = true;
    }

    internal void Run(Fighter f, float dt, in LocomotionGoal goal)
    {
        EnsureLegs(f);
        if (!_legsCaptured)
        {
            CaptureLegs(f);
        }

        _dt = dt;
        _wantedVelocity = goal.Velocity ?? Vector2.Zero;
        CmpMargin = float.NaN;
        CmpEdgeNormal = Vector2.Zero;
        CmdMargin = float.NaN;
        EffMargin = float.NaN;
        TrunkTerm = 0f;
        var state = LocomotionState.Measure(f, BoxingGame.RingSurfaceHeight, LocomotionParameters.Default);
        Grounded = state.GroundedCount;
        var gravity = MathF.Abs(f.World.Gravity.Y);
        var weight = state.Mass * gravity;
        if (MathF.Abs(weight - _weight) > 1e-3f * _weight)
        {
            _weight = weight;
            _split.SetWeight(weight);
            _drive.SetWeight(weight);
        }

        var command = new FootCommand[_legCount];
        var armed = false;
        var step = new StepCommand(StepPhase.Stand, -1, null, null);
        if (state.GroundedCount >= 3)
        {
            armed = ++_calls >= (int)MathF.Round(_tuning.SettleSeconds / dt);
            if (armed && !_armed)
            {
                Arm(f, state);
            }

            if (armed && Steps2)
            {
                step = StepUpdate(f, state, dt);
            }

            // 踏み出しの間は目標を踏み出しの体重の置き場だけにする（歩く速さの指令は届かず、指令の速さは踏み出しのあいだ WalkAcceleration で 0 へ戻る）。
            // 元の指令を保つ（goal with { WeightShift = shift }）と、歩きは 4 方向とも倒れた（B5a の着地の置きずれはこの減衰を前提に調整されている。LOWER_BODY_COMPONENTS_PLAN §5.6）。
            var effective = step.WeightShift is { } shift ? new LocomotionGoal(shift, null, _tuning.StepKeepsVelocity ? goal.Velocity : null) : goal;
            // 床の力を配る点から、浮かせる足（踏み出す足、着地のあと揃える足）の点を外す。浮かせる足は床の力を出さない（下の Drive）ので、配りの中に残すと、まだ床に触れている間の足へ力が配られて消える。
            var floating = _tuning.SplitExcludesSwingFoot && step.Target is not null && step.SwingFoot >= 0;
            var splitState = floating ? state.WithoutFoot(step.SwingFoot) : state;
            var wrench = CenterOfMass(state, armed, effective, gravity, splitState.Support);
            var extra = armed ? _trunk.Moment(f, state.Com, state.AngularMomentum) : Vector3.Zero;
            CommandedMoment = wrench.Torque + extra;
            var splitStart = Aigis.Foundation.Voxels.StepProfile.Begin();
            var split = _split.Distribute(splitState, wrench.Force, wrench.Torque + extra, f);
            Aigis.Foundation.Voxels.StepProfile.End(Aigis.Foundation.Voxels.StepProfile.Slot.StanceSplit, splitStart);
            command = split.Feet;
            var copSum = Vector2.Zero;
            var loadTotal = 0f;
            foreach (var feetCommand in split.Feet)
            {
                copSum += feetCommand.CopTarget * feetCommand.Force.Y;
                loadTotal += feetCommand.Force.Y;
            }

            CmdMargin = SupportMargin(CommandedCmp, splitState.Support, out _);
            // 配る合力（床の力 + 胴のモーメント F4）が床のどの点に掛かる力と等しいか（作用点 = 重心から (M × F) を縦の力で割った所）。足が出すべき圧力中心。
            if (wrench.Force.Y > 1e-3f)
            {
                var m = wrench.Torque + extra;
                var ry = state.FloorY - state.Com.Y;
                var effectiveCmp = state.ComXZ + new Vector2((m.Z + (ry * wrench.Force.X)) / wrench.Force.Y, ((ry * wrench.Force.Z) - m.X) / wrench.Force.Y);
                EffMargin = SupportMargin(effectiveCmp, splitState.Support, out _);
                TrunkTerm = new Vector2(extra.Z, -extra.X).Length() / wrench.Force.Y;
                AssistForce = armed && _tuning.AssistSoleMargin > 0f ? VirtualSoleAssist(f, state, splitState.Support, effectiveCmp, wrench.Force.Y) : Vector2.Zero;
            }
            if (loadTotal > 1e-3f)
            {
                CmpMargin = SupportMargin(copSum / loadTotal, splitState.Support, out var edgeNormal);
                CmpEdgeNormal = edgeNormal;
            }
            Achieved = split.Achieved;
            Share = split.Share;
        }
        else
        {
            // 着いている足が足りない（宙・倒れかけ）: 床の力は配れない。足は平らに、脚は姿勢を保つだけ。
            Achieved = Vector3.Zero;
            // 踏み出しの途中で接地が足りなくなっても（立つ足が縁へ転がる）、相は進める（止めると経路が古くなる。取りやめて遊脚を立脚にすると崩れた）。
            if (_armed && Steps2)
            {
                step = StepUpdate(f, state, dt);
            }

            for (var foot = 0; foot < _legCount; foot++)
            {
                command[foot] = new FootCommand(Vector3.Zero, Vector2.Zero);
            }

            Share = new float[_legCount];
        }

        for (var foot = 0; foot < _legCount; foot++)
        {
            var swinging = step.Target is not null && step.SwingFoot == foot; // 踏み出す足（Swing）と、着地のあと取り残された足を揃える足（Land）
            if (swinging)
            {
                // 浮いた足: 床の力は 0（足の作用は足を平らに保つだけ）、股・膝は足首を経路へ運ぶ。
                command[foot] = new FootCommand(Vector3.Zero, command[foot].CopTarget);
            }

            FootForce[foot] = command[foot].Force;
            var driven = _drive.Drive(f, foot, command[foot], swinging ? step.Target : null, state.FloorY, dt);
            FootSaturated[foot] = driven.Saturated;
            NonFiniteSkips += driven.NonFiniteSkips;
        }
    }

    /// <summary>
    /// F6 重心: 捕捉点を参照へ戻す CMP の指令（<see cref="Dcm.CmpCommand"/>）と、高さの PD の縦の力から、床の合力（重心まわりのモーメント込み）を出す。
    /// 落ち着くまでは CMP = 重心の真下で、体重だけを支える。
    /// </summary>
    private Wrench CenterOfMass(LocomotionState state, bool armed, in LocomotionGoal goal, float gravity, Vector2[] support)
    {
        var z = state.Com.Y - state.FloorY;
        if (armed && _tuning.HeightReferenceSeconds > 0f)
        {
            // 高さの参照を、ゆっくり今の高さへ追わせる（洗い出し）: 伸び切りに近い膝は骨が体重を支え、高さの誤差が残り続けて、指令の縦の力が体重から外れる
            //（指令 0.74W で床 1.0W）。ゆっくりの変化（数秒）では指令が体重へ戻り、押し・体重移動の速い変化にだけ高さの PD が効く。
            _heightReference += (z - _heightReference) * MathF.Min(1f, _dt / _tuning.HeightReferenceSeconds);
        }

        // 足の運び（B5）: 指令の速さへ加速度の上限で寄せ、捕捉点の参照を動かす（参照 = 足裏の置き場 + 動いた分 + 速さ / ω、その変化 = 速さ）。止まる指令は速さを 0 へ戻す同じ経路。
        if (armed)
        {
            var wanted = goal.Velocity ?? Vector2.Zero;
            var delta = wanted - _commandVelocity;
            var limit = _tuning.WalkAcceleration * _dt;
            _commandVelocity += delta.Length() > limit ? delta * (limit / delta.Length()) : delta;
            _referenceOffset += _commandVelocity * _dt;
            if (_tuning.SettledOffsetWalkSpeed > 0f && Steps2)
            {
                // 落ち着いた位置へ寄せる割合を、指令の速さの大きさの連続な関数にする: 止まっていれば SettledOffsetShare、速さが SettledOffsetWalkSpeed 以上なら 0（足裏の中心）。
                // 足の分解（_perpendicular）に足すので、足を出して参照を取り直しても割合が保たれる。
                var share = _tuning.SettledOffsetShare * Math.Clamp(1f - (_commandVelocity.Length() / _tuning.SettledOffsetWalkSpeed), 0f, 1f);
                var change = (share - _shareApplied) * _settledOffset;
                _captureReference += change;
                _perpendicular += change;
                _shareApplied = share;
            }
        }

        var referenceShift = armed ? ReferenceCapture(state, goal) : Vector2.Zero;
        var reference = armed ? referenceShift + _referenceOffset + (_commandVelocity / state.Omega) : state.ComXZ;
        ReferenceParts = armed ? (referenceShift, _referenceOffset, _commandVelocity / state.Omega) : default;

        ReferenceNow = reference;
        CaptureError = armed ? state.Capture - reference : Vector2.Zero;
        var cmp = armed && _tuning.CaptureRate > 0f
            ? Dcm.CmpCommand(state.Capture, _commandVelocity, reference, state.Omega, _tuning.CaptureRate)
            : state.ComXZ;
        CmpTerms = armed && _tuning.CaptureRate > 0f
            ? ((_tuning.CaptureRate / state.Omega * (state.ComXZ - reference)).Length(), ((1f + (_tuning.CaptureRate / state.Omega)) * (state.Capture - state.ComXZ)).Length(), (_commandVelocity / state.Omega).Length())
            : default;
        CommandedCmp = cmp;
        if (armed && _tuning.CmpProjection && support.Length >= 3)
        {
            // 足が圧力中心を置ける範囲（配りに使う着いた足裏の凸包）へ射影してから水平の力を求める（範囲の外へ指令した力は足の配りで届かず、力とモーメントが食い違う）。
            cmp = SoleGeometry.NearestInside(cmp, support);
        }

        var horizontal = Dcm.HorizontalForce(state.Mass, state.ComXZ, cmp, state.Omega);
        var wn =2f * MathF.PI * _tuning.HeightHz;
        var fz = armed
            ? state.Mass * (gravity + (wn * wn * (_heightReference - z)) - (2f * _tuning.HeightDampingRatio * wn * state.ComVelocity.Y))
            : state.Mass * (gravity - (_tuning.SettleHeightDamping * 2f * _tuning.HeightDampingRatio * wn * state.ComVelocity.Y));
        if (_tuning.HeightForceLimit > 0f)
        {
            fz = MathF.Min(fz, _tuning.HeightForceLimit * state.Mass * gravity);
        }

        var force = new Vector3(horizontal.X, MathF.Max(0f, fz), horizontal.Y);
        CommandedForce = force;
        // 床の点 CMP に掛かる力 F の、重心まわりのモーメント。
        var moment = Vector3.Cross(new Vector3(cmp.X, state.FloorY, cmp.Y) - state.Com, force);
        return new Wrench(force, moment);
    }

    /// <summary>仮想の足裏の広げで掛けた水平の力 [N]（診断。<see cref="LocomotionTuning.AssistSoleMargin"/>）。</summary>
    internal Vector2 AssistForce { get; private set; }

    /// <summary>
    /// 仮想の足裏の広げ（<see cref="LocomotionTuning.AssistSoleMargin"/>）: 指令の作用点 <paramref name="cmp"/> が足裏の凸包 <paramref name="support"/> の外へ出た距離（広げ量が上限）× 縦の力 ÷ 重心の高さの
    /// 水平の力を、足裏の側へ掛ける。掛けた力 [N] を返す。
    /// </summary>
    private Vector2 VirtualSoleAssist(Fighter f, LocomotionState state, Vector2[] support, Vector2 cmp, float verticalForce)
    {
        if (support.Length == 0 || !float.IsFinite(cmp.X + cmp.Y))
        {
            return Vector2.Zero;
        }

        var inside = SoleGeometry.NearestInside(cmp, support);
        var outward = cmp - inside;
        var length = outward.Length();
        if (length < 1e-5f)
        {
            return Vector2.Zero;
        }

        var height = MathF.Max(0.2f, state.Com.Y - state.FloorY);
        var force = -outward / length * (MathF.Min(length, _tuning.AssistSoleMargin) * verticalForce / height);
        var wanted = _wantedVelocity;
        var speed = wanted.Length();
        if (_tuning.AssistWalkSpeed > 0f && speed > 1e-4f)
        {
            // 歩く意図に逆らう成分（進むのを止める向き）を、指令の速さに応じて除く。
            var direction = wanted / speed;
            var along = Vector2.Dot(force, direction);
            if (along < 0f)
            {
                force -= direction * (along * MathF.Min(1f, speed / _tuning.AssistWalkSpeed));
            }
        }

        f.ApplyBalanceAssist(force, _dt);
        return force;
    }

    /// <summary>点から凸多角形の縁までの距離（内側が正、外が負）と、最も近い縁の外向きの単位法線（多角形の重心から離れる側）。多角形が 3 点未満なら NaN。</summary>
    private static float SupportMargin(Vector2 p, Vector2[] hull, out Vector2 edgeNormal)
    {
        edgeNormal = Vector2.Zero;
        if (hull.Length < 3)
        {
            return float.NaN;
        }

        var centroid = Vector2.Zero;
        foreach (var v in hull)
        {
            centroid += v;
        }

        centroid /= hull.Length;
        var nearest = float.MaxValue;
        for (var i = 0; i < hull.Length; i++)
        {
            var a = hull[i];
            var b = hull[(i + 1) % hull.Length];
            var ab = b - a;
            var t = ab.LengthSquared() > 1e-12f ? Math.Clamp(Vector2.Dot(p - a, ab) / ab.LengthSquared(), 0f, 1f) : 0f;
            var distance = (p - (a + (ab * t))).Length();
            if (distance < nearest)
            {
                nearest = distance;
                var perpendicular = new Vector2(ab.Y, -ab.X);
                if (perpendicular.LengthSquared() > 1e-12f)
                {
                    perpendicular = Vector2.Normalize(perpendicular);
                    edgeNormal = Vector2.Dot(perpendicular, (a + b) * 0.5f - centroid) >= 0f ? perpendicular : -perpendicular;
                }
            }
        }

        var inside = Vector2.Distance(SoleGeometry.NearestInside(p, hull), p) < 1e-6f;
        return inside ? nearest : -nearest;
    }

    private void Arm(Fighter f, LocomotionState state)
    {
        _armed = true;
        // 脚の姿勢の基準は落ち着いたときの姿勢で取り直す（立ち直した最初の歩は膝が曲がった途中の姿勢のことがある）。
        CaptureLegs(f);
        _trunk.Capture(f);
        _heightReference = state.Com.Y - state.FloorY;
        _commandVelocity = Vector2.Zero;
        _referenceOffset = Vector2.Zero;
        if (!Steps2)
        {
            // 多足: 落ち着いた捕捉点（= 立った所の重心）を参照にして、その場に保つ。二足のように足裏の中心の方へ寄せる（SettledOffsetShare）と、
            // 重心の位置と足裏の配置が対称でない体（六足）は、寄せる向きへ水平の力が出続けて足が滑る。体重移動・踏み出しは無い。
            _captureReference = state.Capture;
            _defaultShift = 0f;
            _perpendicular = Vector2.Zero;
            return;
        }

        var center0 = FootCenter(state, 0);
        var center1 = FootCenter(state, 1);
        // 捕捉点の参照: 落ち着いた捕捉点と、足裏の中心（2 つの足の真ん中）の間。落ち着いた位置は足裏の中心から後ろへ 10 cm ほどずれていて、
        // そこを基準にすると後ろへ押せる余裕が減る（支えの対 S2 の測り）。1 で落ち着いた位置のまま、0 で足裏の中心の上。
        var soleCentre = 0.5f * (center0 + center1);
        _settledOffset = state.Capture - soleCentre;
        _shareApplied = _tuning.SettledOffsetShare;
        _captureReference = soleCentre + (_tuning.SettledOffsetShare * _settledOffset);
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
        if (goal.WeightShift is not { } w || !Steps2)
        {
            return _captureReference;
        }

        // 足は踏み出しで動くので、置き場は今の足裏の中心の間（立ち姿を取った中心ではなく）。
        return Vector2.Lerp(FootCenter(state, 0), FootCenter(state, 1), Math.Clamp(w, 0f, 1f)) + _perpendicular;
    }
}
