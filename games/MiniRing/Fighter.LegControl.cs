using MiniRing.Body;
using System.Numerics;
using Aigis.Physics;

namespace MiniRing;

/// <summary>脚・足運び・ホバー・体の支えの駆動（L3b。Fighter.cs から移しただけで挙動は変えない）。</summary>
public sealed partial class Fighter
{
    private void DriveBody(in FighterCommand command, float scale, bool grounded, float height, float dt)
    {
        UpdateShinFloorContact();
        RunLocomotionLayer(command, dt);
        ControlHook?.Invoke(this, dt);
        UpdateSeat(command, dt);
        // 移動の指令を足の選び方（体重を見る・宙の足の計画し直し）に使うのは、意識が KO の線より上の体だけ（気を失って崩れていく体は足を選ばない）。
        _travelCommanded = command.ClampedMove.LengthSquared() > 0f && Consciousness >= _tuning.KnockoutConsciousness;
        foreach (var side in new[] { Hand.Left, Hand.Right })
        {
            var leg = _legParts[(int)side];
            var input = command.LegFor(side);
            // 足首から先が無い（折れた・切れた）脚では蹴れない（引く足首が体につながっていない）。
            // 倒れていても、意識がはっきりしていれば入力元の足の目標を受け付ける（捨て身技で足を相手の腰に当てる）。
            leg.Command = (State == FighterState.Standing || Awareness >= _tuning.GroundGripAwareness) && !_legSevered[leg.AigisLeft ? 0 : 1] && LegCondition(leg.AigisLeft) > 0f
                && input is { } c && FiniteLegTarget(c.TargetLocal) && (c.KneeTargetLocal is not { } k || FiniteLegTarget(k))
                && (c.KneeLocal is not { } kl || FiniteLegTarget(kl)) && (c.KneeTwist is not { } tw || float.IsFinite(tw)) && (c.KneeBend is not { } kb || float.IsFinite(kb)) ? input : null;
        }
        ControlScale = Math.Clamp(scale, 0f, 1f);
        SetServoScale(scale);
        if (UsesJointDrive)
        {
            SetJointLegStrength(scale, dt);
        }

        // 脚の肉が削られるほど体を持ち上げる力・歩く力が落ち、胴の肉が削られるほど体の軸を保つ力が落ちる。
        var legs = _rearLegs.Length == 0 ? MathF.Min(LegStrength(true), LegStrength(false)) : MultiLegStrength();
        // 頭を下げる量のうち、腰から前へ折る分（HipHingeShare）を除いた残りを膝と股を曲げて腰を落とす。
        var drop = MathF.Min(0f, command.HeadOffset.Y);
        // 立っている間は足の運び（足を置いてから体が付いていく）。倒れて起き上がる間は以前の歩行の形のまま。
        var footwork = _tuning.Footwork.Enabled && State == FighterState.Standing && grounded && (!LegSevered || _rearFootwork is not null);
        // 脚のバネ（ステップ）が空いている分だけ腰が伸び上がる（足の運びの間だけ。貯めきった構えでは 0）。
        var headCrouch = ((command.HeadOffset.Y - drop) + (drop * (1f - _tuning.HipHingeShare))) / _standHeight;
        _crouch = Math.Clamp(headCrouch + (footwork ? StepSinkShare : 0f), -_tuning.MaxCrouch, 0.05f);
        // 頭の指令で腰を落とす分（脚のバネが空いて伸び上がる分を除く）。ヒップヒンジはこの分で届かない頭の下げを受け持つ。
        _headCrouch = Math.Clamp(headCrouch, -_tuning.MaxCrouch, 0.05f);
        if (footwork && !_footworkActive)
        {
            ResetFootwork();
            _jointStanceTarget = null;
        }

        _footworkActive = footwork;
        var groundY = PelvisPosition.Y - height;
        if (grounded)
        {
            FloorY = groundY;
        }

        BeginSupportWrench();
        // 補助は力の種類ごとの上書き（既定は全部 JointSupportAssist と同じ。docs/plans/PHYSICS_FOUNDATION_PLAN.md §10.11）: ホバーの高さの PD / 体を足へ運ぶ力（移動）。
        var supportScale = scale * (UsesJointDrive ? AssistOf(_tuning.JointAssistCarry) : 1f);
        var hoverSupportScale = scale * (UsesJointDrive ? AssistOf(_tuning.JointAssistHover) : 1f);
        if (grounded && UsesGroundSupport)
        {
            ApplyHover(command, height, hoverSupportScale * legs, footwork, footwork ? LegsAllowHeight(groundY) : float.PositiveInfinity, dt);
        }

        var drivenHands = Parts.Abdomen is not null ? AdvanceHandWave(command, dt) : command;
        ApplyFacingAndUpright(command, scale * CoreStrength, dt, grounded, groundY);
        if (footwork)
        {
            var handDrivenStep = Parts.Abdomen is not null && command.ClampedStep.LengthSquared() < 1e-8f;
            var forwardShare = ForwardPunchShare;
            var footCommand = handDrivenStep && forwardShare > 0f
                ? command with { Step = Frame.Forward * (_wavePush * forwardShare) }
                : command;
            if (!UsesGroundSupport)
            {
                DriveThroughFeet(footCommand, height, groundY, dt);
            }
            else
            {
                // 腰から打つ体: 手の目標から出す踏み込み（_wavePush）を足の運びの踏み出しへは渡さない。体が前へ動くと手の目標も動き、遅れて追う基準との差が
                // 押しを保って、足が踏み出し続けた（静かに立つ VR の構えで骨盤が 20 秒に 1.3 m 流れた: SlideTests）。足は腰（HipShiftDistance）を後から追う。
                StepFeet(UsesHipDrive ? command : footCommand, height, dt);
                var yawPush = handDrivenStep ? _waveYawPush * (1f - forwardShare) : 0f;
                if (UsesHipDrive)
                {
                    // 腰から打つ体: 手の目標から出す踏み込み・回旋（_wavePush）では脚のバネを放たない（腰の行き先を運ぶ: ApplyBodyOverFeet）。
                    // ステップの指令（技の踏み込み GroundDrive・入力元のステップ）は脚に貯めたエネルギーで腰を運ぶ: 水平の力積は骨盤だけへかかり
                    // （ApplySharedImpulse）、床の摩擦の上限で切られる（足が床を蹴る脚の動きは解かない近道）。
                    StepWithLegSpring(command, groundY, scale * legs, dt);
                }
                else if (!UsesJointDrive)
                {
                    StepWithLegSpring(footCommand, groundY, scale * legs, dt, yawPush);
                }

                ApplyBodyOverFeet(command, supportScale * legs, dt);
                ApplyLegs(groundY, dt, HoverLegPelvisTarget(groundY));
                ApplyLegGravityTorque(dt);
            }
        }
        else
        {
            if (UsesGroundSupport && (!UsesJointDrive || grounded))
            {
                ApplyMovement(command, supportScale * legs, dt);
            }

            if (_cpg is { } cpg && _tuning.Locomotion is null)
            {
                GatherInsectLegs(cpg, grounded ? groundY : PelvisPosition.Y - _standHeight);
            }
            else
            {
                ApplyGait(dt);
            }

            if ((_cpg is null || _tuning.Locomotion is not null) && UsesGroundSupport && _tuning.SupportFromGround && _tuning.SupportModel != SupportModel.Cop && State != FighterState.Standing && grounded && !LegSevered
                && (!UsesJointDrive || !_limbs.IsEmpty))
            {
                ApplyRiseLegs(groundY, dt); // 起き上がる間は、足を重心の下へ寄せる（Fighter.Support.cs）
            }

            foreach (var leg in _legParts)
            {
                SetTwistTarget(leg.ToeServo, 0f); // 歩行の形は足裏が平ら（つま先も戻す）
            }
        }

        // 立たせる力（ホバー・起こすねじり・移動）を、床に着いている所で出せる分へ直す（Fighter.Support.cs）。
        if (UsesGroundSupport)
        {
            LimitToSupport(groundY, grounded, dt);
        }

        // 意識が薄れると腕を上げていられない（ガードが重さで下がる）。
        // 疲れると拳を運ぶ力が落ちる（パンチが遅く軽くなり、ガードが下がる）。体を支える脚は意識（張り）で決まり、疲れでは崩れない。
        DriveArms(Build.FourLegged ? command : drivenHands, ControlScale * FaintArm, weightShift: grounded && State == FighterState.Standing, dt);
    }

    /// <summary>今の両足の位置で、足の運びを置き直す（立ち直ったとき・生成直後）。</summary>
    private void ResetFootwork()
    {
        _runVelocity = Vector2.Zero;
        _restSeconds = 0f;
        _kickRestSeconds[0] = 0f;
        _kickRestSeconds[1] = 0f;
        (Vector2 Ball, float Yaw) OnGround(Leg leg)
            => (BallOnGround(leg), BodyFrame.YawOf(Vector3.Transform(Vector3.UnitZ, _world.GetState(leg.Heel).Orientation), _facingYaw));

        var lead = OnGround(_legParts[Footwork.Lead]);
        var rear = OnGround(_legParts[Footwork.Rear]);
        _footwork.Reset(lead.Ball, lead.Yaw, rear.Ball, rear.Yaw);
        if (_cpg is not null)
        {
            ResetCpgGait(BallOnGround);
        }

        if (_rearFootwork is { } hind)
        {
            var a = OnGround(_rearLegs[0]);
            var b = OnGround(_rearLegs[1]);
            hind.Reset(a.Ball, a.Yaw, b.Ball, b.Yaw);
        }
        foreach (var leg in AllLegs())
        {
            leg.HasTarget = false;
            leg.ReachRatio = 0f;
        }

        _laggedMove = Vector3.Zero;
        _hoverIntegral = 0f;
        _glide = null;
        Array.Clear(_swungInGlide);
        _glideCoastTime = 0f;
    }

    /// <summary>
    /// 足の運びを 1 ステップ進める: 倒立振子の捕捉点・移動の意図・胴のひねり・体重のかけ方から、足の置き場所を決めて踏む。
    /// </summary>
    private void StepFeet(in FighterCommand command, float height, float dt)
    {
        var pelvis = _world.GetState(Parts.Pelvis);
        var omega = MathF.Sqrt(-_world.Gravity.Y / MathF.Max(0.141f, height));
        var intent = (command.ClampedMove * (WalkSpeed * LegsVigor)) + PushedVelocity;
        var twistLimit = PunchTwistLimit;
        var twist = _twist / MathF.Max(1e-3f, twistLimit);
        // 体重: 頭を前へ出せば前足、反らせば後ろ足へ。右の拳（後ろの手）を打つときは前足へ乗せる。
        var weight = Math.Clamp((command.HeadOffset.Z / (0.4f * ArmReach)) + (0.6f * MathF.Max(0f, twist)), -1f, 1f);
        var lead = _legParts[Footwork.Lead];
        // 脚が水平に届く距離: 股の高さ（足首の高さから）と伸ばしきった脚の長さから。
        var legLength = LegIk.MaxLength(lead.ThighToKnee, lead.ShinLength);
        var hip = LegPivot(lead, pelvis);
        var drop = hip.Y - (pelvis.Position.Y - height) - (lead.AnkleOnHeel.Y - lead.BallOnHeel.Y);
        var reach = MathF.Sqrt(MathF.Max(0f, (legLength * legLength) - (drop * drop)));
        // 歩く・ステップの指令が出ている間とその後 HoldSettleSeconds の間は、両足の置き方を実際の足へすぐ合わせる（足を運んで体が動く間は、置いた所を覚えて
        // 留める場面ではない）。蹴っている脚も、蹴っている間と下ろした後 HoldSettleSeconds の間は同じ。蹴っている間の軸足は床に留めている足なので、置いた所を
        // 足首の力で留める（2026-11-25、docs/plans/FORM_DECAY_STUDY.md: 軸足まで実際の足へ合わせていたので留める力が 0 になり、前の足で蹴ると軸足が 50〜86 cm 滑った）。
        var moving = command.ClampedMove.LengthSquared() > 0f || command.ClampedStep.LengthSquared() > 0f || _pushed.LengthSquared() > PushedStill * PushedStill;
        _restSeconds = moving ? 0f : _restSeconds + dt;
        for (var foot = 0; foot < 2; foot++)
        {
            _kickRestSeconds[foot] = _legParts[foot].Command is not null ? 0f : _kickRestSeconds[foot] + dt;
        }

        var walking = _restSeconds < _tuning.Footwork.HoldSettleSeconds;
        var leadFree = walking || _kickRestSeconds[Footwork.Lead] < _tuning.Footwork.HoldSettleSeconds;
        var rearFree = walking || _kickRestSeconds[Footwork.Rear] < _tuning.Footwork.HoldSettleSeconds;
        // 腰から打つ体: わざと前へ運んだ腰（体重移動 HipShift）は、足の置き直しの基準から外す（運んだ腰を足が追って踏み出し、また腰が前へ…と流れないように）。
        // 倒れかけ（捕捉点が足の外）の判断は重心のまま（下の Com）。
        var planned = pelvis.Position - HipShift;
        var input = new FootworkInput(_facingYaw, new Vector2(planned.X, planned.Z), new Vector2(pelvis.LinearVelocity.X, pelvis.LinearVelocity.Z),
            omega, new Vector2(intent.X, intent.Z), twist, weight, legLength,
            lead.ReachRatio > 0.995f, _legParts[Footwork.Rear].ReachRatio > 0.995f, BallOnGround(lead), BallOnGround(_legParts[Footwork.Rear]), MathF.Max(0.3f * legLength, reach),
            LeadFree: leadFree, RearFree: rearFree,
            LegHeld: _legParts[0].Command is { IsKneeControl: true } || _legParts[1].Command is { IsKneeControl: true }, Travel: _travelCommanded,
            Coast: GlideCoast(pelvis.LinearVelocity), Braking: GlideCaught, Thrust: Thrust(command), Stance: command.Stance);
        if (_tuning.SupportFromGround)
        {
            // 支えが床から出る体では、倒れていくのは上体の傾きを含む全身の重心: 捕捉点を重心から出す（Fighter.Support.cs）。
            var (com, comVelocity) = SensedCenter(pelvis.Position.Y - height); // 踏み出しも、感じている重心で決める
            input = input with { Com = new Vector2(com.X, com.Z), ComVelocity = new Vector2(comVelocity.X, comVelocity.Z), ComAcceleration = IntendedAcceleration(intent, comVelocity) };
        }

        if (IsSeated)
        {
            input = SeatedFootwork(input);
        }

        if (_tuning.LoadGait && UsesJointDrive && _rearFootwork is null && MeasureFootLoads() is { } loads)
        {
            input = input with { LeadLoadShare = loads.Lead, RearLoadShare = loads.Rear, UnloadedShare = _tuning.LoadGaitUnloadedShare };
        }

        var canShiftLoad = LegShortfall <= 1e-3f && lead.Command is null && _legParts[Footwork.Rear].Command is null;
        if (_cpg is not null)
        {
            UpdateCpgGait(input, dt);
        }
        else
        {
            _footwork.Update(input, dt, twistLimit, canShiftLoad);
        }
    }

    /// <summary>
    /// 移動の指令が体に求める水平の加速度: 行きたい速さと今の重心の速さの差を、体が指令に付いていく遅れ（<see cref="FootworkTuning.BodyLag"/>）で割り、
    /// 体を運ぶ加速度の上限（<see cref="FighterTuning.MaxMoveAccel"/>）で切る。動き出す前に床反力の作用点を加速する向きと逆へ移す（荷重を抜く）ための見込みで、
    /// 体が実際に出す加速度（足が先に動いてから体が付いていくので、出だしは 0）ではない。
    /// </summary>
    private Vector2 IntendedAcceleration(Vector3 intent, Vector3 comVelocity)
    {
        var accel = new Vector2(intent.X - comVelocity.X, intent.Z - comVelocity.Z) / MathF.Max(1e-3f, _tuning.Footwork.BodyLag);
        var limit = _tuning.MaxMoveAccel;
        return accel.Length() > limit ? accel * (limit / accel.Length()) : accel;
    }

    /// <summary>足の母指球の実際の位置（水平面）。</summary>
    private Vector2 BallOnGround(Leg leg)
    {
        var pointed = leg.Coxa.HasValue && !_detached.Contains(leg.Toe);
        var s = _world.GetState(pointed ? leg.Toe : leg.Heel);
        var contact = pointed ? TarsusTip(leg.Toe, FootGeometry.ToeHalf(HalfExtents.Foot, true)) : leg.BallOnHeel;
        var ball = s.Position + Vector3.Transform(contact, s.Orientation);
        return new Vector2(ball.X, ball.Z);
    }

    /// <param name="leg">股の位置を求める脚。</param>
    /// <param name="pelvis">骨盤の状態（基節の無い脚は、この位置と向きから股を出す）。</param>
    /// <param name="pelvisShift">骨盤を目標の位置にあるとして解くときの、実際の骨盤からのずれ。基節の脚の股は基節の実際の位置から出るので、同じだけ動かす
    /// （動かさないと、骨盤の高さの目標 <see cref="FighterTuning.HoverLegHeightTarget"/> が基節の脚（四足・多足）に効かない）。</param>
    private Vector3 LegPivot(Leg leg, BodyState pelvis, Vector3 pelvisShift = default)
    {
        if (leg.Coxa is int coxa)
        {
            var root = _world.GetState(coxa);
            return root.Position + pelvisShift + Vector3.Transform(leg.PivotOnCoxa, root.Orientation);
        }

        return pelvis.Position + Vector3.Transform(leg.PivotOnPelvis, pelvis.Orientation);
    }

    private void SetLegHipTarget(Leg leg, BodyState pelvis, Quaternion target)
    {
        if (leg.Coxa is int coxa)
        {
            var parent = _world.GetState(coxa).Orientation;
            target = Quaternion.Concatenate(Quaternion.Concatenate(target, pelvis.Orientation), Quaternion.Conjugate(parent));
        }

        _world.SetAngularServoTarget(leg.HipServo, target);
    }

    /// <summary>
    /// 体（骨盤）を動かす: 移動の指令に少し遅れて付いていき（足が先に踏み出し、体が後から動く）、両足の間の支えの点
    /// （体重のかけ方で前後へ寄る）へは弱く寄せる。足は体の捕捉点と移動の意図から置き場所を決めるので、体は足から離れない。
    /// </summary>
    /// <summary>
    /// 腰から打つ体の体重移動: 前へ打ち込む拳の度合い（<see cref="_wavePush"/> × 前へ打つ割合）だけ、腰の行き先を支えの中心から前へ運ぶ量 [m]（水平）。
    /// 足の運びはこの分を置き直しの基準から外す（足を踏み出さずに前足へ乗る）。
    /// </summary>
    private Vector3 HipShift => UsesHipDrive ? new BodyFrame(Vector3.Zero, _facingYaw).Forward * (_tuning.HipShiftDistance * _wavePush * ForwardPunchShare) : Vector3.Zero;

    private void ApplyBodyOverFeet(in FighterCommand command, float scale, float dt)
    {
        scale *= 1f - SeatedShare; // 掛けている腰は座面の摩擦が留める。立ち上がりで体重が足へ移るほど、腰を足の上へ運ぶ
        var t = _tuning.Footwork;
        var pelvis = _world.GetState(Parts.Pelvis);
        _laggedMove = Vector3.Lerp(_laggedMove, command.ClampedMove, 1f - MathF.Exp(-dt / MathF.Max(1e-3f, t.BodyLag)));
        // 腰から前へ折る（ヒップヒンジ）ほど、お尻を後ろへ引く: 頭が足の上から前へ出ない（前へ出た頭は、振り抜かれるフックの軌道に入る）。
        var back = new BodyFrame(Vector3.Zero, _facingYaw).Forward * (-_restTorso * MathF.Sin(_hinge) * _tuning.HipsBackShare);
        // 蹴って浮いた足は支持点に数えない。片足の外へ重心が逃げれば反作用・脚の損傷で崩れる。
        var leadKick = _legParts[0].Command is not null;
        var rearKick = _legParts[1].Command is not null;
        var support = leadKick != rearKick ? new Vector2(_footwork.Pose(leadKick ? 1 : 0).Ball.X, _footwork.Pose(leadKick ? 1 : 0).Ball.Z) : _footwork.SupportCenter;
        if (_tuning.LoadGait && _rearFootwork is null && (_footwork.Swinging >= 0 || _footwork.WaitingFoot >= 0))
        {
            // 足の荷重を感じて運ぶ: 踏み出したい足には体重を乗せない。待っている間は、重心を着いているもう一方の足の上へ寄せて荷重を抜く。
            // 踏み出している間は、重心を着いている足と着地点の中間へ寄せる（着地点の側へ倒れ込み、降りた足が受け止める。支える足の上へ引き戻さない）。
            var planted = 1 - (_footwork.Swinging >= 0 ? _footwork.Swinging : _footwork.WaitingFoot);
            support = new Vector2(_footwork.Pose(planted).Ball.X, _footwork.Pose(planted).Ball.Z);
            if (_footwork.Swinging >= 0)
            {
                support = Vector2.Lerp(support, _footwork.SwingTarget, 0.5f);
            }
        }
        // 腰から打つ体の体重移動: 前へ打ち込む拳の度合い（_wavePush）だけ、腰の行き先を支えの中心から前へ運ぶ（脚で床を蹴る代わりに腰から）。
        // 置き換えた脚のバネの踏み込みと同じく、前へ打つ割合（ForwardPunchShare）を掛ける。
        var shift = HipShift;
        if (_rearFootwork is not null)
        {
            support = MultiLegSupport(new Vector2(pelvis.Position.X, pelvis.Position.Z));
        }
        var toSupport = support + new Vector2(back.X + shift.X, back.Z + shift.Z) - new Vector2(pelvis.Position.X, pelvis.Position.Z);
        if (VerticalError != Vector2.Zero)
        {
            var shifted = SensedShift(_hoverHeight); // 腰が足の上にあると感じる所へ運ぶ（本当の足の上ではない）
            toSupport -= new Vector2(shifted.X, shifted.Z);
        }

        _centerIntegral = (_centerIntegral * MathF.Exp(-dt / MathF.Max(1e-3f, _tuning.BalanceIntegralSeconds))) + (toSupport * dt);
        var centering = (toSupport * t.Centering) + (_centerIntegral * (_tuning.BalanceKi * t.Centering));
        if (centering.Length() > t.MaxCentering)
        {
            centering *= t.MaxCentering / centering.Length();
        }

        // 足の荷重を感じて運ぶ: 踏み出したい足の荷重を抜く間は、歩く成分で重心を押さない（支える足の上へ重心を移すのが先。押すと荷重が抜けずに止まった）。
        var walkVelocity = _laggedMove * (WalkSpeed * LegsVigor * (_tuning.LoadGait && _footwork.WaitingFoot >= 0 ? Math.Clamp(_tuning.LoadGaitWaitingWalkShare, 0f, 1f) : 1f));
        if (_cpg is not null)
        {
            TrackRun(walkVelocity, dt);
        }

        if (_pushed != Vector3.Zero)
        {
            GiveWay(pelvis.LinearVelocity - walkVelocity, dt);
            walkVelocity += PushedVelocity;
        }

        var desired = walkVelocity + new Vector3(centering.X, 0f, centering.Y);
        // 体は足より先へは行けない: 支えの点から離れるほど、離れる向きの速さを抑える（足が追いつくのを待つ）。
        var away = -toSupport;
        var distance = away.Length();
        var legLength = LegIk.MaxLength(_legParts[0].ThighToKnee, _legParts[0].ShinLength);
        // 基節のある脚は、着いている間に足が付け根の前後へ StrideFraction だけ振れるので、着いた足の中心も体からそれだけ離れる（その分は綱を張らない）。
        var slack = (_cpg is null ? t.Tether : t.Tether + _tuning.Cpg.StrideFraction) * legLength;
        DiagTetherDistance = slack > 0f ? distance / slack : 0f;
        DiagTetherCut = 0f;
        if (distance > 1e-6f)
        {
            var direction = new Vector3(away.X, 0f, away.Y) / distance;
            var outward = Vector3.Dot(desired, direction);
            var allowed = outward * Math.Clamp(1f - ((distance - slack) / slack), 0f, 1f);
            if (outward > allowed)
            {
                DiagTetherCut = outward > 1e-6f ? (outward - allowed) / outward : 0f;
                desired -= direction * (outward - allowed);
            }
        }

        if (_tuning.SupportFromGround)
        {
            desired = KeepCaptureOverFeet(desired);
        }

        var maxAccel = _cpg is not null ? _tuning.Cpg.MaxMoveAccel : UsesHipDrive ? MathF.Max(_tuning.MaxMoveAccel, _tuning.HipDriveAccel) : _tuning.MaxMoveAccel;
        var accel = GlideBrake(FighterMath.MoveAccel(pelvis.LinearVelocity, desired, _cpg is null ? _tuning.MoveGain : _tuning.Cpg.MoveGain, maxAccel), pelvis.LinearVelocity, walkVelocity, pelvis.Position);
        DiagLocomotionAccel = accel.Length();
        DiagLocomotionDesired = new Vector2(desired.X, desired.Z).Length();
        if (CanPushThroughFeet())
        {
            // 足の荷重を感じて運ぶ: 骨盤へ外から掛けず、足が床を押す反力（水平成分）として出す（ApplyLegGravityTorque）。
            _footPush = accel * (SupportedMass * scale);
        }
        else
        {
            ApplyLocomotion(accel * (SupportedMass * scale), dt);
        }

        TrackSpeed(pelvis.LinearVelocity, dt);
    }

    /// <summary>足の置き方 <paramref name="pose"/> の足首の位置と、かかと側の足の姿勢（ワールド）。</summary>
    private static (Vector3 Ankle, Quaternion Foot) AnkleTarget(Leg leg, FootPose pose, float groundY)
    {
        // 母指球を軸にかかとを浮かせ（X 軸回りにつま先側へ）、つま先の向きへ回す。
        var foot = Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitX, leg.Coxa.HasValue ? 0f : pose.HeelRaise),
            Quaternion.CreateFromAxisAngle(Vector3.UnitY, pose.Yaw));
        var ball = new Vector3(pose.Ball.X, groundY + pose.Ball.Y + 0.00282f, pose.Ball.Z);
        return (ball + Vector3.Transform(leg.AnkleOnHeel - leg.BallOnHeel, foot), foot);
    }

    /// <summary>
    /// 着いている足に膝を <see cref="FootworkTuning.KneeBendDegrees"/> 曲げて届く、骨盤の地面からの高さの上限
    /// （構えで足を前後に開くほど低い）。踏み出している足は数えない。
    /// </summary>
    private float LegsAllowHeight(float groundY)
    {
        var pelvis = _world.GetState(Parts.Pelvis);
        var allow = float.PositiveInfinity;
        for (var i = 0; i < _legParts.Length + _rearLegs.Length; i++)
        {
            var (leg, pose) = StanceLeg(i);
            if (pose.Swinging || leg.Command is not null || (_rearFootwork is not null && _detached.Contains(leg.Heel)))
            {
                continue;
            }

            var (ankle, _) = AnkleTarget(leg, pose, groundY);
            var pivot = LegPivot(leg, pelvis);
            var shin = leg.ShinLength;
            if (leg.Coxa.HasValue)
            {
                (ankle, shin) = (pose.Ball with { Y = groundY + pose.Ball.Y }, shin + TarsusLength(leg));
            }

            var horizontal = new Vector2(ankle.X - pivot.X, ankle.Z - pivot.Z).Length();
            var length = LegIk.Length(leg.ThighToKnee, shin, _tuning.Footwork.KneeBendDegrees * MathF.PI / 180f);
            var pivotY = ankle.Y + MathF.Sqrt(MathF.Max(1e-6f, (length * length) - (horizontal * horizontal)));
            allow = MathF.Min(allow, pivotY + (pelvis.Position.Y - pivot.Y) - groundY);
        }

        return allow;
    }

    /// <summary>
    /// ホバーの経路（足の運びの間にホバーが骨盤を支える体。関節駆動で補助 &gt; 0 の体と、関節駆動でない標準の体の両方）で脚の IK へ渡す骨盤の目標
    /// （<see cref="FighterTuning.HoverLegHeightTarget"/>）。0 なら null（今まで通り、脚は今の骨盤の位置を基準に曲がる）。
    /// 正の値は、骨盤の高さだけをホバー自身の目標（<see cref="_hoverHeight"/>）へ寄せる（水平は今の位置）。脚が立つ高さを保つ役を持つ。
    /// <see cref="_hoverHeight"/> は <c>ApplyHover</c> が呼ばれる歩（接地している間）に更新され、足の運びは接地を含むので、古い値は使わない。
    /// </summary>
    private Vector3? HoverLegPelvisTarget(float groundY)
    {
        var share = MathF.Min(1f, _cpg is null ? _tuning.HoverLegHeightTarget : _tuning.Cpg.LegHeightShare) * (1f - SeatedShare); // 掛けている腰の高さは座面が決める
        if (share <= 0f)
        {
            return null;
        }

        var pelvis = PelvisPosition;
        return pelvis with { Y = Lerp(pelvis.Y, groundY + _hoverHeight, share) };
    }

    /// <summary>
    /// 脚の IK: 足の置き方から股・膝・足首・つま先のサーボの目標を決める。骨盤は今の位置と、目標の姿勢にあるとして解く
    /// （今の姿勢から解くと、傾いた骨盤を脚が支え直さず、骨盤が 45° 傾いた）。高さのずれは骨盤の高さの制御が積分で打ち消す。
    /// </summary>
    private void ApplyLegs(float groundY, float dt, Vector3? pelvisTarget = null, Vector3 ankleAdjustment = default)
    {
        var pelvis = _world.GetState(Parts.Pelvis);
        var actualPelvisPosition = pelvis.Position;
        pelvis = pelvis with { Orientation = _pelvisTarget, Position = pelvisTarget ?? pelvis.Position };

        var inverse = Quaternion.Conjugate(pelvis.Orientation);
        var stance = JointStanceContacts();
        for (var i = 0; i < _legParts.Length + _rearLegs.Length; i++)
        {
            var (leg, pose) = StanceLeg(i);
            leg.DriveForce = Vector3.Zero;
            if ((_rearFootwork is not null && _detached.Contains(leg.Heel)) || !_world.HasConstraint(leg.HipServo))
            {
                continue;
            }

            if (leg.KneeDriven && leg.Command is not { IsKneeControl: true })
            {
                // 膝の制御が終わった: 前の目標（膝の点）から足首の目標の速さを出さない。
                leg.KneeDriven = false;
                leg.HasTarget = false;
            }

            var kick = leg.Command;
            if (leg.Coxa.HasValue && kick is null)
            {
                var bend = SolveInsectLeg(leg, LegPivot(leg, pelvis, pelvis.Position - actualPelvisPosition), pose, groundY, pelvis.Orientation);
                leg.ReachRatio = bend.Reach;
                leg.BendTarget = (Quaternion.Concatenate(bend.Thigh, pelvis.Orientation), bend.Shin);
                leg.AnkleTarget = 0f;
                SetLegHipTarget(leg, pelvis, bend.Thigh);
                SetTwistTarget(leg.KneeServo, bend.Knee);
                SetTwistTarget(leg.AnkleServo, 0f);
                SetTwistTarget(leg.ToeServo, 0f);
                if (UsesGroundSupport && (!UsesJointDrive || stance != 0))
                {
                    DriveFoot(leg, bend.Ankle, pose.Swinging, pelvisId: Parts.Pelvis, dt, strength: LegDriveStrength(leg, i), point: leg.AnkleOnHeel);
                }

                continue;
            }

            var (ankle, foot) = AnkleTarget(leg, pose, groundY);
            if (kick is not null && !UsesJointDrive)
            {
                BudgetKickLegServos(leg, dt);
            }

            if (kick is { IsKneeControl: true } kneeControl)
            {
                ApplyKneeControl(leg, kneeControl, pelvis, dt);
                continue;
            }

            var (point, pointTarget) = (leg.AnkleOnHeel, ankle);
            if (kick is { } requested)
            {
                (ankle, foot, point, pointTarget) = RequestedFoot(leg, requested);
            }
            // 足の荷重を感じて運ぶ: 踏み出す足は、実際の骨盤を基準に IK を解く（ホバーの目標の高さを基準にすると、骨盤が目標より沈んだぶん、計画した上げ幅が
            // 床へ押し付けられて足が上がらず、すり足になる。立つ足は目標の高さを基準に、体の高さを保つ）。
            var usesActualPelvis = _tuning.LoadGait && pose.Swinging && kick is null;
            var pivot = LegPivot(leg, usesActualPelvis ? pelvis with { Position = actualPelvisPosition } : pelvis,
                usesActualPelvis ? Vector3.Zero : pelvis.Position - actualPelvisPosition);
            var toes = kick?.KneeTargetLocal is { } kneeGoal ? Frame.LocalToWorld(kneeGoal) - pivot : new Vector3(MathF.Sin(pose.Yaw), 0f, MathF.Cos(pose.Yaw));
            var (thigh, knee, reach) = LegIk.Solve(Vector3.Transform(ankle - pivot, inverse), leg.ThighToKnee, leg.ShinLength, Vector3.Transform(toes, inverse));
            leg.ReachRatio = reach;
            var hipTarget = thigh;
            var frontIndex = i < _legParts.Length ? i : -1;
            var planted = !pose.Swinging && kick is null && frontIndex >= 0 && (stance & (1 << frontIndex)) != 0;
            if (planted)
            {
                // The planted thigh provides the angular reference for holding the pelvis.
                var thighOrientation = _world.GetState(leg.Thigh).Orientation;
                var balanceTarget = Quaternion.Concatenate(thighOrientation, inverse);
                hipTarget = Quaternion.Slerp(thigh, balanceTarget, _tuning.JointStanceHipShare);
            }

            SetLegHipTarget(leg, pelvis, hipTarget);
            SetTwistTarget(leg.KneeServo, knee);
            var shin = Quaternion.Concatenate(Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitX, knee), hipTarget), pelvis.Orientation);
            var anklePitch = LegIk.AnklePitch(shin, foot);
            if (planted && ankleAdjustment != Vector3.Zero)
            {
                var forward = Vector3.Transform(Vector3.UnitZ, Quaternion.CreateFromAxisAngle(Vector3.UnitY, pose.Yaw));
                const float swingLimit = HumanoidRagdoll.AnkleSwingLimitDegrees * MathF.PI / 180f;
                // Feedback may reduce an already unreachable IK target, but must not drive it farther past the stop.
                anklePitch = Math.Clamp(anklePitch + Vector3.Dot(ankleAdjustment, forward),
                    MathF.Min(-swingLimit, anklePitch), MathF.Max(swingLimit, anklePitch));
            }

            leg.AnkleTarget = anklePitch;
            SetTwistTarget(leg.AnkleServo, leg.AnkleTarget);
            SetTwistTarget(leg.ToeServo, kick is null && leg.Coxa is null ? -pose.HeelRaise : 0f);
            if (UsesGroundSupport && (!UsesJointDrive || stance != 0))
            {
                DriveFoot(leg, pointTarget, pose.Swinging || kick is not null, pelvisId: Parts.Pelvis, dt,
                    strength: LegDriveStrength(leg, i), point: point);
            }
        }
    }

    /// <summary>足を引く力（<see cref="DriveFoot"/>）の強さの割合。</summary>
    private float LegDriveStrength(Leg leg, int index) => index < _legParts.Length ? (UsesJointDrive ? AssistOf(_tuning.JointAssistFoot) : 1f) : RearLegStrength(leg) * ControlScale;

    /// <summary>
    /// 足の点の目標（<see cref="LegCommand.Point"/>）から、IK の足首の目標・足の向き（世界）と、PD 力で引く点（かかと側の足のローカル）とその目標（世界）。
    /// 足首の目標はかかと（など）の目標から、目標の足の向きで足首までの差を戻した所: 足がその向きなら選んだ点が目標に来る。
    /// </summary>
    private (Vector3 Ankle, Quaternion Foot, Vector3 Point, Vector3 PointTarget) RequestedFoot(Leg leg, in LegCommand requested)
    {
        var foot = Quaternion.Concatenate(requested.Orientation ?? Quaternion.Identity, Quaternion.CreateFromAxisAngle(Vector3.UnitY, _facingYaw));
        var target = Frame.LocalToWorld(requested.TargetLocal);
        var point = requested.Point == FootPoint.Heel ? leg.HeelOnHeel : leg.AnkleOnHeel;
        return (target + Vector3.Transform(leg.AnkleOnHeel - point, foot), foot, point, target);
    }

    /// <summary>
    /// 膝の制御（蹴り）: 膝の点を目標へ PD 力で引き（反作用は骨盤）、股のサーボの目標を「立った形の腿の向き → 股から膝への向き」へ振る回転 ×
    /// 腿の軸まわりのねじり、膝のサーボの目標を膝の曲げにする。ねじり・曲げがフリー（null）なら今の値を目標にして、バネが効かない（ダンパだけ）。
    /// 足首は引かない（すねの先は膝の曲げと慣性で振られる）。足の曲げの目標だけは足の向きの指令に従う。
    /// </summary>
    private void ApplyKneeControl(Leg leg, LegCommand command, BodyState pelvis, float dt)
    {
        var t = _tuning.Footwork;
        var pivot = LegPivot(leg, pelvis);
        var inverse = Quaternion.Conjugate(pelvis.Orientation);
        var thigh = _world.GetState(leg.Thigh);
        var shin = _world.GetState(leg.Shin);
        var kneeNow = thigh.Position + Vector3.Transform(leg.KneeOnThigh, thigh.Orientation);
        var thighLength = leg.ThighToKnee.Length();

        // 目標の膝は股から腿の長さの球面の上へ（腿は縮まないので、半径方向の目標は引っ張り合いになるだけ）。
        var toGoal = Frame.LocalToWorld(command.KneeLocal!.Value) - pivot;
        var restDirection = Vector3.Transform(Vector3.Normalize(leg.ThighToKnee), pelvis.Orientation);
        var axis = toGoal.LengthSquared() > 1e-8f ? Vector3.Normalize(toGoal) : restDirection;
        var goal = pivot + (axis * thighLength);
        var forward = Vector3.Transform(Vector3.UnitZ, Quaternion.CreateFromAxisAngle(Vector3.UnitY, _facingYaw));
        var reference = LegKnee.BendNormalRef(axis, forward);

        // ねじり: 与えられた角、フリーなら今の腿の向きのねじり（その角を目標にするのでねじりのバネは効かない）。
        var twist = command.KneeTwist ?? ThighTwistAbout(thigh.Orientation, axis, forward);
        var normal = Vector3.Transform(reference, Quaternion.CreateFromAxisAngle(axis, twist));
        var swing = Quaternion.Concatenate(Quaternion.Conjugate(LegIk.Basis(Vector3.Normalize(leg.ThighToKnee), Vector3.UnitZ)),
            LegIk.Basis(Vector3.Transform(axis, inverse), Vector3.Transform(-normal, inverse)));
        SetLegHipTarget(leg, pelvis, swing);

        var bend = command.KneeBend ?? KneeAngle(thigh.Orientation, shin.Orientation);
        bend = Math.Clamp(bend, 0f, LegIk.MaxKnee);
        SetTwistTarget(leg.KneeServo, bend);
        leg.ReachRatio = 0f;

        // 足首の曲げはすねに対する角（Orientation の X 軸まわりの角。正でつま先が下がる）。蹴りのすねは水平に近くなるので、世界の向きでは決めない。
        var orientation = command.Orientation ?? Quaternion.Identity;
        leg.AnkleTarget = LegKnee.Wrap(2f * MathF.Atan2(orientation.X, orientation.W));
        SetTwistTarget(leg.AnkleServo, leg.AnkleTarget);
        SetTwistTarget(leg.ToeServo, 0f);
        if (UsesJointDrive)
        {
            return;
        }

        var velocity = thigh.LinearVelocity + Vector3.Cross(thigh.AngularVelocity, kneeNow - thigh.Position);
        var targetVelocity = leg.HasTarget && dt > 0f ? ClampLength((goal - leg.LastTarget) / dt, _tuning.MaxTargetSpeed) : Vector3.Zero;
        leg.LastTarget = goal;
        leg.HasTarget = true;
        leg.KneeDriven = true;
        leg.LastError = goal - kneeNow;
        var mass = _world.GetMass(leg.Thigh) + _world.GetMass(leg.Shin) + _world.GetMass(leg.Heel) + _world.GetMass(leg.Toe);
        var scale = LegStrength(leg.AigisLeft) * VigorOf(LegRegion(leg)) * Tone;
        // 膝の点を引く力の上限は、股の筋が出せるトルク（蹴りの全力 = サーボの強さと同じ HipMaxTorque × KickLegTorqueGain）を、股から膝までのてこ（腿の長さ）で割った力。
        // 以前の「歩く足の上限（床の摩擦に勝つ分）× 4」は外から足した近道で、速い蹴り（回し蹴り上の前脚: 目標 11.8 に対し体 6.5 m/s）が筋のトルクより小さい力で頭打ちになっていた（P9-1）。
        var force = ClampLength(FighterMath.HandAccel(kneeNow, velocity, goal, targetVelocity, t.KneeKp, t.KneeKd) * mass,
            _tuning.HipMaxTorque * _tuning.TorqueScale * t.KickLegTorqueGain * scale / MathF.Max(1e-3f, thighLength));
        // 力は膝の点にかかる（腿の重心まわりのトルクにもなる）。反作用は骨盤へ（脚の筋肉が体と脚の間で出す力）。
        force = PayLegDrive(leg, leg.Thigh, velocity, force, dt); // 脚の筋肉の仕事はその脚の蓄えから
        if (Attached(leg.Thigh, Parts.Pelvis)) // 作用と反作用は対で（片方だけが外れていたら、どちらにも掛けない）
        {
            _world.ApplyLinearImpulse(leg.Thigh, force * dt);
            _world.ApplyAngularImpulse(leg.Thigh, Vector3.Cross(kneeNow - thigh.Position, force) * dt);
            _world.ApplyLinearImpulse(Parts.Pelvis, -force * dt);
        }
    }

    /// <summary>腿が軸 <paramref name="axis"/> のまわりにいまどれだけねじれているか（<see cref="LegKnee.TwistOf"/> の定義）。</summary>
    private static float ThighTwistAbout(Quaternion thigh, Vector3 axis, Vector3 forward)
    {
        var thighForward = Vector3.Transform(Vector3.UnitZ, thigh);
        var perpendicular = thighForward - (Vector3.Dot(thighForward, axis) * axis);
        return perpendicular.LengthSquared() < 1e-8f ? 0f : LegKnee.TwistOf(axis, forward, -perpendicular);
    }

    /// <summary>膝の曲げ [rad]（腿に対するすねの X 軸まわりの角度）。</summary>
    private static float KneeAngle(Quaternion thigh, Quaternion shin)
    {
        var relative = Quaternion.Concatenate(shin, Quaternion.Conjugate(thigh));
        return LegKnee.Wrap(2f * MathF.Atan2(relative.X, relative.W));
    }

    /// <summary>蹴る脚の膝（腿の先）の位置。左右は本人の左右（Hand と同じ）。</summary>
    public Vector3 KneePosition(Hand leg)
    {
        var p = _legParts[(int)leg];
        var s = _world.GetState(p.Thigh);
        return s.Position + Vector3.Transform(p.KneeOnThigh, s.Orientation);
    }

    /// <summary>腿の体の番号（調べもの・テスト用）。</summary>
    internal int ThighBody(Hand leg) => _legParts[(int)leg].Thigh;

    /// <summary>すねの体の番号（調べもの用: 釣り合いの帳簿が脚の関節を通る力を足から順に数える）。</summary>
    internal int ShinBody(Hand leg) => _legParts[(int)leg].Shin;

    /// <summary>股の中心（腿が回る点）。</summary>
    public Vector3 HipPosition(Hand leg)
    {
        var pelvis = _world.GetState(Parts.Pelvis);
        return LegPivot(_legParts[(int)leg], pelvis);
    }

    /// <summary>膝の曲げ [rad]（0 = 伸びきり）。</summary>
    public float KneeBend(Hand leg)
    {
        var p = _legParts[(int)leg];
        return KneeAngle(_world.GetState(p.Thigh).Orientation, _world.GetState(p.Shin).Orientation);
    }

    /// <summary>腿の軸（股 → 膝）まわりのねじり [rad]（<see cref="LegCommand.KneeTwist"/> と同じ定義）。</summary>
    public float ThighTwist(Hand leg)
    {
        var axis = KneePosition(leg) - HipPosition(leg);
        var forward = Vector3.Transform(Vector3.UnitZ, Quaternion.CreateFromAxisAngle(Vector3.UnitY, _facingYaw));
        return axis.LengthSquared() < 1e-8f ? 0f : ThighTwistAbout(_world.GetState(_legParts[(int)leg].Thigh).Orientation, Vector3.Normalize(axis), forward);
    }

    /// <summary>体フレームでの脚の寸法と立った形の膝（<see cref="FighterSense.SelfLeg"/>。蹴りの経路を体の寸法から出すため）。</summary>
    public LegBody LegBodyOf(Hand leg)
    {
        var p = _legParts[(int)leg];
        var pelvis = _world.GetState(Parts.Pelvis);
        var hip = HipPosition(leg);
        var rest = hip + Vector3.Transform(p.ThighToKnee, pelvis.Orientation);
        return new LegBody(Frame.WorldToLocal(hip), Frame.WorldToLocal(rest), p.ThighToKnee.Length(), p.ShinLength,
            _rearFootwork is null || (!_detached.Contains(p.Heel) && !_legSevered[p.AigisLeft ? 0 : 1] && LegCondition(p.AigisLeft) > 0f),
            p.Coxa.HasValue ? p.BallOnHeel - p.AnkleOnHeel : Vector3.Zero);
    }

    /// <summary>
    /// 足首を目標へ PD 力で引く（手の拳と同じ）。サーボだけでは、すり足の足が床の摩擦に負けて置き場所まで運べない。
    /// 反作用は骨盤へ（脚の筋肉が体と足の間で出す力）。着いている足では目標がそこなので、足を床に留める力になる。
    /// </summary>
    private void DriveFoot(Leg leg, Vector3 ankleTarget, bool swinging, int pelvisId, float dt, float strength = 1f, Vector3? point = null)
    {
        var t = _tuning.Footwork;
        var heel = _world.GetState(leg.Heel);
        // 引く足の点（既定は足首。かかとの制御ならかかと: LegCommand.Point）。点が変わった歩は、前の点の目標から目標の速さを出さない。
        var onHeel = point ?? leg.AnkleOnHeel;
        if (onHeel != leg.DrivenPoint)
        {
            leg.HasTarget = false;
            leg.DrivenPoint = onHeel;
        }

        var ankle = heel.Position + Vector3.Transform(onHeel, heel.Orientation);
        var velocity = heel.LinearVelocity + Vector3.Cross(heel.AngularVelocity, ankle - heel.Position);
        var targetVelocity = leg.HasTarget && dt > 0f ? ClampLength((ankleTarget - leg.LastTarget) / dt, _cpg is null || leg.Command is not null ? _tuning.MaxTargetSpeed : _tuning.Cpg.SwingSpeedRatio * RunSpeed) : Vector3.Zero;
        leg.LastTarget = ankleTarget;
        leg.HasTarget = true;
        leg.LastError = ankleTarget - ankle;
        var mass = _world.GetMass(leg.Heel) + _world.GetMass(leg.Toe) + _world.GetMass(leg.Shin);
        var kickScale = leg.Command is null ? 1f : LegStrength(leg.AigisLeft) * VigorOf(LegRegion(leg)) * Tone;
        // 力の上限: 着いている足は床に留める分（MaxFootForce: 床の摩擦に勝つ値）。足の運びで宙を運ぶ足は、脚を振る股の筋が足首に出せる力
        // （股の筋のトルク ÷ 股から足首までの長さ。蹴りの膝の点を引く上限と同じ考え、傷み・疲れ・張りで下がる）。体の版 153: 宙の足も留める値（150 N）で切っていたので、
        // 大きく動くと足が上限に張り付いたまま計画の経路に遅れ、着く直前に着地点まで脚長の 0.2〜0.5 倍が残った（footlag、docs/BOXING.md §1-5）。
        // 足の運び（立っている間）で宙を運ぶ足。起き上がる間に足を寄せる力（ApplyRiseLegs も swinging で呼ぶ）は、床に着いた足が無いので、前のまま着いた足と同じ上限・足首 1 点。
        var walkSwing = swinging && leg.Command is null && State == FighterState.Standing;
        var cap = leg.Command is not null
            ? t.MaxFootForce * _tuning.TorqueScale / _tuning.Scale * kickScale * t.KickFootForceGain
            : walkSwing && t.SwingFootForce is { } swingForce
                ? swingForce * _tuning.TorqueScale / _tuning.Scale
            : walkSwing
                ? _tuning.HipMaxTorque * _tuning.TorqueScale * LegStrength(leg.AigisLeft) * VigorOf(LegRegion(leg)) * Tone / MathF.Max(1e-3f, LegIk.MaxLength(leg.ThighToKnee, leg.ShinLength))
                : t.MaxFootForce * _tuning.TorqueScale / _tuning.Scale;
        var force = ClampLength(FighterMath.HandAccel(ankle, velocity, ankleTarget, targetVelocity, t.FootKp, t.FootKd) * mass, cap * strength);
        if (!swinging)
        {
            // 着いている足は床から持ち上げない（上向きに引くと、その反作用で骨盤が下へ引かれ、体が目標より沈んでいた）。
            force.Y = MathF.Min(0f, force.Y);
        }

        if (leg.Command is not null)
        {
            // 蹴り・踏み下ろしで足を引く仕事は、その脚の蓄えから払う（歩く足を床に留める力は歩く費用 WalkCost で数える）。
            force = PayLegDrive(leg, leg.Heel, velocity, force, dt);
        }
        if (Attached(leg.Heel, pelvisId)) // 作用と反作用は対で
        {
            leg.DriveForce = force;
            if (walkSwing && t.SwingFootForce is null)
            {
                // 宙を運ぶ足: 力は足・つま先・すねの質量（PD の力を出した質量）へ質量の比で分ける。足首 1 点に掛けると、股の筋の力（数百 N）を足首の関節がすねへ伝え、
                // 足首が 4 cm 開いた（体の版 157、motionaudit の gap、試合 4 本で 2 → 17 回）。脚を振る筋は股から脚全体を動かすので、どの部位も同じ加速度で動くのが近い。
                // 反作用（骨盤へ −F）は骨盤へそのまま返す。床が受ける分として体へ戻す近道（HoldSwingReaction）は試して外した: 体を運ぶ力と別の口で床の水平の力を足すと、
                // 体の進む向きへ踏み出すたびに体を前へ押し、移動の指令の無い体が 1 m/s で歩き続けた（ライトセーバーの構えで待つ間、釣り合いの帳簿で進む向きの力は
                // その近道の +6.3 % W だけ。2026-12-22）。床の水平の力は体を運ぶ力（ApplyBodyOverFeet）だけが出す（§1.5）。
                SplitOverLeg(leg, force * dt);
            }
            else
            {
                _world.ApplyLinearImpulse(leg.Heel, force * dt);
            }

            _world.ApplyLinearImpulse(pelvisId, -force * dt);
        }
    }

    /// <summary>足・つま先・すねへ、質量の比で力積を分ける（外れた部位の分は足へ）。</summary>
    private void SplitOverLeg(Leg leg, Vector3 impulse)
    {
        var heel = _world.GetMass(leg.Heel);
        var toe = _detached.Contains(leg.Toe) ? 0f : _world.GetMass(leg.Toe);
        var shin = _detached.Contains(leg.Shin) ? 0f : _world.GetMass(leg.Shin);
        var sum = heel + toe + shin;
        _world.ApplyLinearImpulse(leg.Heel, impulse * (heel / sum));
        if (toe > 0f)
        {
            _world.ApplyLinearImpulse(leg.Toe, impulse * (toe / sum));
        }

        if (shin > 0f)
        {
            _world.ApplyLinearImpulse(leg.Shin, impulse * (shin / sum));
        }
    }

    internal Vector3 DistalKickDrive(Hand side, int body)
    {
        var leg = _legParts[(int)side];
        if (!Build.FourLegged || body != leg.Toe || leg.Command is null || _detached.Contains(body))
        {
            return Vector3.Zero;
        }

        var axis = Vector3.Transform(-Vector3.UnitY, _world.GetState(body).Orientation);
        return axis * MathF.Max(0f, Vector3.Dot(leg.DriveForce, axis));
    }

    private void ApplyHover(in FighterCommand command, float height, float scale, bool footwork, float legsAllow, float dt)
    {
        var walking = !footwork;
        var bob = walking ? MathF.Sin(_gaitPhase * 2f) * 0.04f * _standHeight * Math.Clamp(_smoothedSpeed / MathF.Max(0.01f, WalkSpeed), 0f, 1f) : 0f;
        // 腰を掛けている間は、体重を座面が持つ（脚は腰を吊らない: Fighter.Seat.cs）。
        scale *= 1f - SeatedShare;
        var hoverScale = State != FighterState.Standing ? scale * Lerp(0.5f, 1f, Math.Clamp(Uprightness, 0f, 1f)) : scale;
        // 立つ高さ: 頭を下げればダッキング（膝と股を曲げて腰から沈む。脚の曲げは足の IK、起き上がり中は ApplyGait が同じ _crouch から決める）。
        // 足の運びの間は、着いた足に膝を少し曲げて届く高さを上限にする（伸びきった脚で足が浮かないように）。
        var stand = StandTargetHeight;
        var target = (float.IsFinite(legsAllow) ? MathF.Min(stand, MathF.Max(_tuning.StandHeightFloor * stand, legsAllow)) : stand) + (_standHeight * _tuning.StandHeightRatio * _crouch); // 沈みは無傷の立つ高さに対する割合（頭を下げた長さ）
        // 意識が薄れて張りが抜けると、脚は体重を支えても伸ばしきれず膝が折れて腰が落ちる（張りが FaintTone で FaintSag だけ、
        // それより抜けると膝立ち・座り込み・床へ）。倒れた後は、意識が戻るのに合わせてゆっくり腰を上げる（Rise）。
        target = MathF.Max(0f, target - (stand * (1f - Rise)));
        target = SeatedHeight(target); // 腰を掛けるときは座面へ（Fighter.Seat.cs）
        _hoverHeight = target;
        var pelvis = _world.GetState(Parts.Pelvis);
        // 足の運びの間は、脚が床と体の間でどれだけ重さを受け持つかが姿勢で変わり、骨盤が目標から数 cm ずれたまま止まる
        // （体全体を浮かせると上へ、上体だけだと下へ）。そのずれを積分して打ち消す（上限は重力の 3 割）。
        var error = target + bob - height;
        // 体を支える力が弱い（打たれて力が落ちた・脚が削られた）間は積分しない。弱い間に溜めると、力が戻ったときに体が跳ねる。
        _hoverIntegral = walking ? 0f : Math.Clamp(_hoverIntegral + (HoverKi * error * dt * Math.Clamp(hoverScale, 0f, 1f)), -0.3f * -_world.Gravity.Y, 0.3f * -_world.Gravity.Y);
        // 体重を支える力は、張りが FaintTone より抜けると減っていき、0 で無くなる（崩れ落ちる）。張りが残っている間は支える（腰が落ちるだけ）。
        var support = -_world.Gravity.Y * Math.Clamp(Tone / MathF.Max(1e-3f, _tuning.FaintTone), 0f, 1f) * _tuning.HoverGravityShare * (1f - SeatedShare) * (_cpg is null ? 1f : _tuning.Cpg.HoverShare);
        // 目標が今の腰よりずっと低い（膝を折って腰を落とす）間は、脚が力を抜いて重力に任せ、股・腹が腰を引き下げる。
        // 立っている間だけ（倒れて起き上がる途中の腰は従来どおり）。目標へ近づくほど（error が 0 へ戻るほど）ブレーキが戻って止まる。
        var release = State == FighterState.Standing
            ? Math.Clamp((-error - _tuning.DropReleaseDeadband) / MathF.Max(1e-4f, _tuning.DropReleaseDepth), 0f, 1f)
            : 0f;
        // 足の運びの間は脚が床に立っていて、脚の重さは床が支える。浮かせるのは上体（骨盤から上）だけ。
        var lifted = walking ? SupportedMass : SupportedMass - SupportedLegMass;
        // 背負った相手の重さ（CarriedLoad、脚で感じる）・掴んだ手にぶら下がる重さ（HandLoad、docs/GRAB.md）も先に足して支える（重さを感じて脚に力を込める）。張りの分だけ。
        // 背負う間は重さが胴の接触と手の両方に分かれて出るので、二重に数えないよう大きい方（近道: docs/DEBT.md「手にぶら下げた重さ」）。
        var handLoad = HandLoad; // 掴んでいなければ 0。そのときは今まで通り CarriedLoad だけ（負の値も丸めない）
        var carried = (handLoad > 0f ? MathF.Max(CarriedLoad, handLoad) : CarriedLoad) / MathF.Max(1e-3f, lifted) * Math.Clamp(Tone / MathF.Max(1e-3f, _tuning.FaintTone), 0f, 1f);
        // 脚が押し上げられる上限: 体重の LegLiftCapacity 倍 × 脚の力（脚の重さは床が支えるので、上体へ出せる加速度に直す）。
        var capacity = MathF.Max(_tuning.MaxHoverAccel,
            ((_tuning.LegLiftCapacity * SupportedMass) - (walking ? 0f : SupportedLegMass)) * -_world.Gravity.Y / MathF.Max(1e-3f, lifted) * MathF.Max(0f, scale));
        var accel = FighterMath.HoverAccel(support + carried + (_hoverIntegral * MathF.Max(0f, hoverScale)), error,
            pelvis.LinearVelocity.Y, _tuning.HoverKp, _tuning.HoverKd, MathF.Max(1e-3f, capacity), hoverScale,
            release, _tuning.DropBrakeKeep, _tuning.DropPull);
        var lift = new Vector3(0f, accel * lifted * dt, 0f);
        ApplySharedImpulse(lift);
        RecordSupportForce(lift);
    }
}
