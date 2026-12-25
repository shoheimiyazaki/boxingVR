using System.Numerics;

namespace MiniRing;

public sealed partial class Fighter
{
    private Vector3? _jointStanceTarget;
    private readonly List<JointWork> _jointWork = [];

    private readonly record struct JointWork(int Parent, int Child, Quaternion Before, Vector3 Torque, MuscleRegion Region, float Hold, int Channel);

    /// <summary>
    /// 関節ごとの筋の努力（活性化でならしたトルク、親の局所の向き）。酸素の仕事はこの値で数える: 実際の筋は活性化に時間がかかり、
    /// 数値の歩ごとのぶれ（PD が毎歩ごとに正負へ振れる）に追従できないので、ぶれと関節の回転が偶然そろった分を仕事として溜めない。
    /// </summary>
    private readonly Dictionary<(int Parent, int Child), Vector3> _muscleEffort = [];
    private readonly Dictionary<(int Parent, int Child), Vector3> _muscleRate = [];

    internal bool UsesJointDrive => _tuning.JointDrive;

    /// <summary>
    /// 腰から打つ体（<see cref="FighterTuning.HipDrive"/>）: 外から駆動するのは骨盤だけで、腹・胸は関節の筋で追う。立っている間だけ
    /// （倒れて起き上がる間は従来の立たせる近道。見た目優先で近道でよい: ユーザーの指定 2026-11-22）。関節駆動の体では使わない。
    /// </summary>
    internal bool UsesHipDrive => _tuning.HipDrive && !_tuning.JointDrive && Parts.Abdomen is not null && State == FighterState.Standing;

    internal bool UsesLegacyGloveImpact => _tuning.JointLegacyGloveImpact;

    private float JointSupportAssist => UsesJointDrive && _tuning.SupportFromGround ? Math.Clamp(_tuning.JointSupportAssist, 0f, 1f) : 0f;

    private bool UsesGroundSupport => !UsesJointDrive || JointSupportAssist > 0f;

    /// <summary>補助の力の種類ごとの強さ: 上書き（<c>JointAssist*</c>）があればその値（0〜1）、無ければ <see cref="JointSupportAssist"/>（今まで通り）。</summary>
    private float AssistOf(float? channel) => channel is { } c ? Math.Clamp(c, 0f, 1f) : JointSupportAssist;

    private void DriveRelativeTorso(int parent, int child, Quaternion parentTarget, Quaternion childTarget, float yawRate, float scale, float dt)
    {
        var a = _world.GetState(parent);
        var b = _world.GetState(child);
        var inverse = Quaternion.Conjugate(a.Orientation);
        var relative = Quaternion.Concatenate(b.Orientation, inverse);
        var target = Quaternion.Concatenate(childTarget, Quaternion.Conjugate(parentTarget));
        var error = FighterMath.RotationError(relative, target);
        var speed = Vector3.Transform(b.AngularVelocity - a.AngularVelocity, inverse);
        var limit = FormValue(_tuning.TrunkRotatorTorque, FighterTuning.DynamicPunch.TrunkRotatorTorque) * _tuning.TorqueScale;
        var stiffness = limit / MathF.Max(0.1f, PunchTwistLimit);
        // 減衰（臨界、回旋の慣性で決めた値）は、1 歩で関節の相対の回りを止めきる量で頭打ちにする: 親と子の慣性の換算の慣性 I_r = I_p I_c / (I_p + I_c) に対し
        // 減衰 × dt ≤ I_r。越えると 1 歩ごとに相対の回りが反転して震え（細い体の腹は慣性が小さく、胸⇔腹が 120 Hz で ±10 rad/s 振れた）、
        // その減衰が筋の上限を埋めて上体を起こす分が押し出された（2026-11-27）。粘る筋は相対の動きを止めるまでで、逆へは回さない。
        var reduced = ReducedInertia(parent, child);
        var damping = Vector3.Min(new Vector3(2f * MathF.Sqrt(stiffness * _world.GetLocalInertiaDiagonal(child).Y)), reduced / MathF.Max(1e-4f, dt));
        var targetSpeed = Vector3.Transform(Vector3.UnitY * (_tuning.TrunkTwistFeedForward * yawRate), inverse);
        var raw = ClampLength((error * stiffness) + ((targetSpeed - speed) * damping), limit) * scale;
        // 酸素が切れて弱るのは軸（背骨のまわり）の回旋筋だけ: 体を起こして保つ筋（傾きの保ち）は疲れで崩れない（立位の近道と同じ決まり）。
        var torque = new Vector3(raw.X, raw.Y * VigorOf(MuscleRegion.Trunk), raw.Z);
        ApplyMuscleCouple(parent, child, Vector3.Transform(torque, a.Orientation) * dt, MuscleRegion.Trunk, dt);
    }

    /// <summary>関節でつながった 2 部位の、相対の回りに対する換算の慣性 [kg·m²]（軸ごと、各部位のローカルの主慣性を同じ軸とみなす近似）。</summary>
    private Vector3 ReducedInertia(int parent, int child)
    {
        var a = _world.GetLocalInertiaDiagonal(parent);
        var b = _world.GetLocalInertiaDiagonal(child);
        return a * b / Vector3.Max(a + b, new Vector3(1e-6f));
    }

    private void ApplyMuscleCouple(int parent, int child, Vector3 impulse, MuscleRegion region, float dt, int channel = 0)
    {
        if (impulse.LengthSquared() <= 0f)
        {
            return;
        }

        var a = _world.GetState(parent);
        var b = _world.GetState(child);
        // 酸素の予算で締めるのは動かす力（回旋）だけ（2026-11-22）: 胴は、関節の回旋の軸（親の局所の Y）の成分だけを予算で締める。体を起こして保つトルク
        // （傾き・横の成分、等尺性）まで締めると、蓄えの尽きた胴が後ろへ崩れた（のけぞり -30°）。他の部位は力積の全体を締める。
        var index = (int)region;
        var twistAxis = region == MuscleRegion.Trunk ? Vector3.Transform(Vector3.UnitY, a.Orientation) : Vector3.Zero;
        var twist = twistAxis * Vector3.Dot(impulse, twistAxis);
        var gatedPart = region == MuscleRegion.Trunk ? twist : impulse;
        var linear = MathF.Max(0f, Vector3.Dot(gatedPart, b.AngularVelocity - a.AngularVelocity));
        var quadratic = 0.5f * (ImpulseInertiaTerm(parent, a.Orientation) + ImpulseInertiaTerm(child, b.Orientation));
        var gated = FatigueEnabled;
        var scale = gated ? MuscleWork.ForceScale(linear, quadratic, 0f, _budget[index]) : 1f;
        var applied = region == MuscleRegion.Trunk ? (impulse - twist) + (twist * scale) : impulse * scale;
        if (gated)
        {
            var reserved = (linear * scale) + (quadratic * scale * scale);
            _budget[index] = MathF.Max(0f, _budget[index] - reserved);
            StepMuscleAuthorized += reserved;
        }

        var inverse = Quaternion.Conjugate(a.Orientation);
        var instant = Vector3.Transform(applied / dt, inverse);
        var key = (parent, child + (channel * 100000)); // 同じ関節に別の筋（呼吸）が入るときは努力のならしを分ける
        var follow = 1f - MathF.Exp(-dt / MathF.Max(1e-4f, _tuning.MuscleEffortWindow));
        var effort = _muscleEffort.TryGetValue(key, out var previous) ? previous + ((instant - previous) * follow) : instant;
        _muscleEffort[key] = effort;
        // 保つ分（等尺性）: 筋が出している力 = トルク ÷ てこの腕。動かさなくても力を出すだけで酸素を使う（腕の IsometricCost と同じ量）。
        var hold = _tuning.IsometricCost * effort.Length() / MathF.Max(1e-3f, _tuning.TrunkMuscleArm) * dt;
        _jointWork.Add(new JointWork(parent, child, Quaternion.Concatenate(b.Orientation, inverse), effort, region, hold, channel));
        if (Attached(child, parent)) // 関節の筋のトルクは対で（片方だけが外れていたら、どちらにも掛けない）
        {
            _world.ApplyAngularImpulse(child, applied);
            _world.ApplyAngularImpulse(parent, -applied);
        }

        float ImpulseInertiaTerm(int body, Quaternion orientation)
        {
            var local = Vector3.Transform(gatedPart, Quaternion.Conjugate(orientation));
            return Vector3.Dot(local, local / _world.GetLocalInertiaDiagonal(body));
        }
    }

    private float _chinTarget;

    /// <summary>
    /// 気道を開く反射（2026-11-22、慢性の疲れの見た目）: 息が上がるほど（<see cref="Winded"/>）、首の筋の目標を後ろへ反らす（あごが上がる）。
    /// 頭を動かす筋の目標であって頭の位置の書き込みではない: 首のバネが追うので、打たれれば崩れ、首が折れれば無い（バランスの反射と同じ扱い）。
    /// </summary>
    private void ApplyChinReflex()
    {
        if (!_world.HasConstraint(_neck))
        {
            return;
        }

        var target = _tuning.ChinReflexRadians * Winded;
        if (MathF.Abs(target - _chinTarget) < 1e-3f)
        {
            return;
        }

        _chinTarget = target;
        _world.SetAngularServoTarget(_neck, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -target)); // X まわりの正が前へ倒す向き: 負が顔を上げる
    }

    /// <summary>
    /// 呼吸の筋（横隔膜・肋間筋）: 吸うたびに胸を反らす周期のトルクを、腹と胸の関節へ入れる（吐くのは胴の筋のばねの戻り）。深さは息の上がり方 <see cref="Winded"/> で
    /// 息の上がり方に比例して（安静では出さない）、周期は <see cref="BreathPhase"/>（<see cref="TiredLook.BreathsPerSecond"/>）。
    /// 胴の関節の筋と同じ経路（<see cref="ApplyMuscleCouple"/>）なので、この仕事も胴の酸素に数える。
    /// </summary>
    private void ApplyBreathing(int parent, int chest, float dt)
    {
        if (IsDead || Winded < 0.02f)
        {
            return;
        }

        var phase = BreathPhase - MathF.Floor(BreathPhase);
        var pulse = MathF.Sin(MathF.PI * phase);
        var depth = Winded; // 安静の呼吸は筋の力を出さない（胸のばねの戻りだけ）。息が上がった分だけ呼吸の筋が胸を反らす
        var axis = Vector3.Transform(Vector3.UnitX, _world.GetState(parent).Orientation);
        ApplyMuscleCouple(parent, chest, -axis * (_tuning.BreathTorque * depth * pulse * pulse * dt), MuscleRegion.Trunk, dt, channel: 1);
    }

    /// <summary>
    /// 腹を打たれた体が丸まる反射: 腹筋が縮み、腹と胸の関節を前へ折るトルク（<see cref="FighterTuning.GuardingTorque"/> × 反射の強さ）。姿勢の書き込みではなく筋の力なので、
    /// 胴を起こす筋・当たり・体の重さと釣り合った所まで折れ、反射が鎮まれば戻る。仕事は胴の酸素に数える。
    /// </summary>
    private void ApplyGuarding(int parent, int chest, float dt)
    {
        if (IsDead || Voxels is not { BellyReflex: > 0.02f and var reflex })
        {
            return;
        }

        var axis = Vector3.Transform(Vector3.UnitX, _world.GetState(parent).Orientation);
        ApplyMuscleCouple(parent, chest, axis * (_tuning.GuardingTorque * reflex * Strength(parent) * dt), MuscleRegion.Trunk, dt, channel: 2);
    }

    private Vector3 _hipEffort;
    private Vector3 _hipRate;

    /// <summary>
    /// 腰の駆動（骨盤を外から回す力積）の酸素の仕事を数える。胴の関節の筋（<see cref="ApplyMuscleCouple"/>）と同じ数え方: ならした努力 × ならした骨盤の回転の速さの
    /// 正の部分（動かす分）+ 努力の大きさに比例する等尺性の費用（保つ分）。骨盤を回す筋（臀筋・腹斜筋）は足と床を支えにして回すので、床に対する骨盤の角速度で数える。
    /// </summary>
    private void CountHipWork(Vector3 impulse, Vector3 spin, float dt)
    {
        var follow = 1f - MathF.Exp(-dt / MathF.Max(1e-4f, _tuning.MuscleEffortWindow));
        _hipEffort += ((impulse / dt) - _hipEffort) * follow;
        _hipRate += (spin - _hipRate) * follow;
        var move = MathF.Max(0f, Vector3.Dot(_hipEffort, _hipRate)) * dt;
        var hold = _tuning.IsometricCost * _hipEffort.Length() / MathF.Max(1e-3f, _tuning.TrunkMuscleArm) * dt;
        Draw((int)MuscleRegion.Trunk, move + hold);
    }

    private void SettleJointWork(float dt)
    {
        // The constraints have now reacted to the applied torque. Use actual rotation at the
        // joint, including when the foot held it nearly still. Negative work does not refill fuel.
        foreach (var motor in _jointWork)
        {
            var parent = _world.GetState(motor.Parent);
            var child = _world.GetState(motor.Child);
            var after = Quaternion.Concatenate(child.Orientation, Quaternion.Conjugate(parent.Orientation));
            var displacement = FighterMath.RotationError(motor.Before, after);
            // 動かす分（ならした筋の努力 × ならした関節の実際の回転の速さ、の正の部分）+ 保つ分。両方を同じ時間でならすので、
            // 歩ごとの振動（努力と回転が偶然そろう）は仕事に数えず、数 Hz のパンチ・ひねりの仕事は残る。
            var key = (motor.Parent, motor.Child + (motor.Channel * 100000));
            var follow = 1f - MathF.Exp(-dt / MathF.Max(1e-4f, _tuning.MuscleEffortWindow));
            var instant = displacement / dt;
            var rate = _muscleRate.TryGetValue(key, out var previous) ? previous + ((instant - previous) * follow) : instant;
            _muscleRate[key] = rate;
            Draw((int)motor.Region, (MathF.Max(0f, Vector3.Dot(motor.Torque, rate)) * dt) + motor.Hold);
        }

        _jointWork.Clear();
    }

    /// <summary>層が切った脚のサーボの力の上限 [N·m]（0 でなく微小値: 0 のときのソルバーの扱いは確かめていない。バネとしては働かない大きさ）。</summary>
    private const float SilencedServoLimit = 1e-3f;

    private void SetJointLegStrength(float scale, float dt)
    {
        foreach (var leg in _legParts)
        {
            var region = LegRegion(leg);
            var index = (int)region;
            var unassigned = 4;
            var strength = scale * _tuning.TorqueScale * LegStrength(leg.AigisLeft) * VigorOf(region);
            var speed = LegServoSpeed;
            Set(leg.HipServo, Parts.Pelvis, leg.Thigh, _tuning.HipMaxTorque, angular: true);
            Set(leg.KneeServo, leg.Thigh, leg.Shin, _tuning.KneeMaxTorque);
            Set(leg.AnkleServo, leg.Shin, leg.Heel, _tuning.AnkleMaxTorque);
            Set(leg.ToeServo, leg.Heel, leg.Toe, _tuning.ToeMaxTorque);

            void Set(int joint, int parent, int child, float torque, bool angular = false)
            {
                var allowance = _budget[index] / unassigned--;
                if (!_world.HasConstraint(joint))
                {
                    return;
                }

                // 重心と足裏の層が脚のトルクを全部持つ間は、内蔵サーボのバネを切る（床の力のトルクと別のバネとして足されて喧嘩する: LOCOMOTION_LAYER_PLAN §13 P0b の詰め）。
                // 切ったサーボは酸素の予算を使わない（層のトルクも数えない: DEBT「層のトルクは筋の上限・傷・疲れを通らない」）。
                var limit = LocomotionSilencesLegs ? SilencedServoLimit : ReserveServo(region, joint, parent, child, torque * strength, allowance, dt);

                if (angular)
                {
                    SetAngularStrength(joint, LegServoFrequency, limit, speed);
                }
                else
                {
                    SetTwistStrength(joint, LegServoFrequency, limit, speed);
                }
            }
        }
    }

    /// <summary>診断（試合の結果には響かない）: 直前の歩で、重力の関節トルクの先出しが脚の関節の上限を使った割合の最大（1 を超えれば上限で切れた）。</summary>
    internal float LegFeedForwardUse { get; private set; }

    /// <summary>診断（試合の結果には響かない）: 体を足へ運ぶ力（<c>ApplyBodyOverFeet</c>）の直前の歩の値。足からの距離 ÷ たるみ・つなぎ止めで切られた割合・求めた加速 [m/s²]・求めた水平の速さ [m/s]。</summary>
    internal float DiagTetherDistance { get; private set; }

    /// <inheritdoc cref="DiagTetherDistance"/>
    internal float DiagTetherCut { get; private set; }

    /// <inheritdoc cref="DiagTetherDistance"/>
    internal float DiagLocomotionAccel { get; private set; }

    /// <inheritdoc cref="DiagTetherDistance"/>
    internal float DiagLocomotionDesired { get; private set; }

    /// <summary>診断: i 番目の足の、足の運びが計画した母指球の位置と実際の母指球の水平の距離 [m]（物理の足が計画に遅れる量）。</summary>
    internal float DiagFootLag(int i)
    {
        var plan = _footwork.Pose(i).Ball;
        var leg = _legParts[i];
        var heel = _world.GetState(leg.Heel);
        var ball = heel.Position + Vector3.Transform(leg.BallOnHeel, heel.Orientation);
        return new Vector2(plan.X - ball.X, plan.Z - ball.Z).Length();
    }

    /// <summary>診断: i 番目の足の母指球の実際の位置（水平面、<c>footlag</c>）。</summary>
    internal Vector2 DiagBall(int i) => BallOnGround(_legParts[i]);

    /// <summary>診断: i 番目の足の、足の運びが計画した今の母指球の位置（水平面。踏み出している足は宙の途中、<c>footlag</c>）。</summary>
    internal Vector2 DiagPlannedBall(int i)
    {
        var plan = _footwork.Pose(i).Ball;
        return new Vector2(plan.X, plan.Z);
    }

    /// <summary>診断: 荷重の門で待っている足（なければ -1）。</summary>
    internal int DiagWaitingFoot => _footwork.WaitingFoot;

    /// <summary>診断: i 番目の足のかかとの位置（ワールド）。</summary>
    internal Vector3 DiagHeelPosition(int i) => _world.GetState(_legParts[i].Heel).Position;

    /// <summary>診断: i 番目の足のかかとの高さ [m]（ワールド）。</summary>
    internal float DiagHeelHeight(int i) => _world.GetState(_legParts[i].Heel).Position.Y;

    /// <summary>診断: i 番目の足首を置き場所へ引いている外の力の大きさ [N]（<c>DriveFoot</c>。反作用は骨盤）。</summary>
    internal float DiagFootDriveForce(int i) => _legParts[i].DriveForce.Length();

    /// <summary>診断: i 番目の足を置き場所へ引く外の力のベクトル [N]（ワールド。<c>DriveFoot</c>）と、目標と足首のずれ（<c>LastError</c>）。</summary>
    internal (Vector3 Force, Vector3 Error) DiagFootDrive(int i) => (_legParts[i].DriveForce, _legParts[i].LastError);

    /// <summary>診断: 足の運びで今踏み出している足（なければ -1）。</summary>
    internal int DiagSwingingFoot => _footwork.Swinging;

    /// <summary>診断: i 番目の脚のかかとの体の水平の速さ [m/s]（足が床で滑る・運ばれる量を見る）。</summary>
    internal float DiagHeelSpeed(int i)
    {
        var v = _world.GetState(_legParts[i].Heel).LinearVelocity;
        return new Vector2(v.X, v.Z).Length();
    }

    /// <summary>診断: 足の運びで踏み出した歩数（累計）。</summary>
    internal int FootworkSteps => _footwork.Steps;

    /// <summary>
    /// 立っている間、支える足の脚の関節（股・膝・足首）へ、体重を支えるトルクを先に出す（<see cref="FighterTuning.JointGravityTorqueShare"/>、既定 0 = 出さない）。
    /// 重力の補償（フィードフォワード）で、位置の誤差を待たない: バネのサーボは目標からのずれを直す役だけになり、硬さ（慣性 × 帯域²）と荷重が切り離される。
    /// 計算: 体重 W = <c>share × SupportedMass × g</c> を、床に着いた足へ重心の位置（足の間の線上の梃子）で配分し、各足の床反力 F = (0, W_i, 0) を足の中心
    /// （かかとと母指球の中点）に掛け、関節 j のトルク <c>(足の点 − 関節) × F</c>（ヤコビアン転置）を、親の体へ +、子の体へ − の対で掛ける（<see cref="ApplyMuscleCouple"/>、
    /// 内力なので外力の物差し M1 は増えない）。上限は関節の筋の上限（脚の強さ・活力を掛けた <c>HipMaxTorque</c> など）。
    /// 近似（読む人へ）: 脚の部位自身の重さ（腿・すね・足）は入れていない（残りはサーボが直す）。四足・足を失った体は対象外。
    /// </summary>
    private void ApplyLegGravityTorque(float dt)
    {
        LegFeedForwardUse = 0f;
        var share = Math.Clamp(_tuning.JointGravityTorqueShare, 0f, 1f);
        // 体を運ぶ水平の力（LoadGait）: ApplyBodyOverFeet が置いた分を、足の床反力の水平成分として同じ配分で出す。
        var push = _footPush;
        _footPush = Vector3.Zero;
        if ((share <= 0f && push == Vector3.Zero) || !UsesJointDrive || _rearLegs.Length != 0 || State != FighterState.Standing || dt <= 0f || _world.Gravity.Y >= 0f)
        {
            return;
        }

        var stance = JointStanceContacts();
        if (stance == 0)
        {
            return;
        }

        var points = new Vector3[_legParts.Length];
        for (var i = 0; i < _legParts.Length; i++)
        {
            var leg = _legParts[i];
            var heel = _world.GetState(leg.Heel);
            points[i] = heel.Position + Vector3.Transform(0.5f * (leg.BallOnHeel + leg.HeelOnHeel), heel.Orientation);
        }

        // 足への配分: 両足が着いていれば、重心の水平の位置を 2 つの足の点を結ぶ線へ落とした梃子の割合（近い足ほど多く持つ）。片足なら全部。
        // 足の運びが踏み出している足（宙に運ぶ計画の足）には配らない: 体重の乗った足は持ち上がらない（床との摩擦）。踏み出す足が床に触れたままでも、
        // 重みは着いているもう一方の足が全部受ける（体重を抜いてから足を運ぶ）。
        var swinging = _footwork.Swinging;
        var weights = new float[_legParts.Length];
        if (_legParts.Length == 2 && swinging is 0 or 1 && (stance & (1 << (1 - swinging))) != 0)
        {
            weights[1 - swinging] = 1f;
        }
        else if (_tuning.LoadGait && _tuning.LoadGaitMeasuredWeights && _legParts.Length == 2 && FootLoadShares is { } measured)
        {
            // 足の荷重を感じて運ぶ: 配る体重を、足が実際に受けている荷重（測った割合）にする。
            weights[0] = measured.Lead;
            weights[1] = measured.Rear;
        }
        else if (_legParts.Length == 2 && (stance & 3) == 3)
        {
            var axis = new Vector2(points[1].X - points[0].X, points[1].Z - points[0].Z);
            var com = CenterOfMass;
            var along = axis.LengthSquared() > 1e-6f ? Vector2.Dot(new Vector2(com.X - points[0].X, com.Z - points[0].Z), axis) / axis.LengthSquared() : 0.5f;
            along = Math.Clamp(along, 0f, 1f);
            weights[0] = 1f - along;
            weights[1] = along;
        }
        else
        {
            for (var i = 0; i < _legParts.Length; i++)
            {
                weights[i] = (stance & (1 << i)) != 0 ? 1f : 0f;
            }
        }

        var load = share * SupportedMass * -_world.Gravity.Y;
        if (_tuning.LoadGait && _tuning.LoadGaitPushOff > 0f && swinging is 0 or 1 && _tuning.LoadGaitPushOffFraction > 0f)
        {
            // 足を踏み出し始めるとき、着いている足が体重より余分に床を押して体をわずかに浮かせ、踏み出す足の荷重を抜く（半波）。
            var u = _footwork.SwingFraction / _tuning.LoadGaitPushOffFraction;
            if (u < 1f)
            {
                load *= 1f + (_tuning.LoadGaitPushOff * MathF.Sin(MathF.PI * u));
            }
        }

        DiagPushKept = 1f;
        if (_tuning.LoadGait && _tuning.LoadGaitZmpLimit && push != Vector3.Zero && load > 0f)
        {
            // 床反力の作用点（ZMP）= 重心 − 水平の力 × 高さ / 荷重 が、荷重を持つ足（かかと〜母指球）の凸包に収まるまで、水平の力を小さくする。
            var com = CenterOfMass;
            var groundHeight = 0f;
            var count = 0;
            var hull = new List<Vector2>(4);
            for (var i = 0; i < _legParts.Length; i++)
            {
                if (weights[i] <= 0f)
                {
                    continue;
                }

                var leg = _legParts[i];
                var heel = _world.GetState(leg.Heel);
                var ball = heel.Position + Vector3.Transform(leg.BallOnHeel, heel.Orientation);
                var back = heel.Position + Vector3.Transform(leg.HeelOnHeel, heel.Orientation);
                hull.Add(new Vector2(ball.X, ball.Z));
                hull.Add(new Vector2(back.X, back.Z));
                groundHeight += MathF.Min(ball.Y, back.Y);
                count++;
            }

            if (count > 0)
            {
                var height = MathF.Max(0.3f, com.Y - (groundHeight / count)); // 0.3 m: 重心が足の高さ近くへ落ちたときの 0 割りの防ぎ
                var wanted = new Vector2(push.X, push.Z);
                var zmp = new Vector2(com.X, com.Z) - (wanted * (height / load));
                var kept = NearestInHull(zmp, hull.ToArray());
                var limited = (new Vector2(com.X, com.Z) - kept) * (load / height);
                var wantedLength = wanted.Length();
                DiagPushKept = wantedLength > 1e-6f ? Math.Clamp(Vector2.Dot(limited, wanted) / (wantedLength * wantedLength), 0f, 1f) : 1f;
                // 注意: 作用点を足の凸包へ動かすので、求めた力と向きが違う力（重心がすでに倒れている向き、足が線分で横幅が無いときの横の力）になりうる。DiagPushKept は求めた向きの成分の割合で、逆向きは 0 に見える。荷重 N は脚が持つ分（share × 体重）なので、s < 1 では倒立振子の限界の share 倍に限る。実験（§13.4）。
                push = new Vector3(limited.X, 0f, limited.Y);
            }
        }

        for (var i = 0; i < _legParts.Length; i++)
        {
            var leg = _legParts[i];
            if (weights[i] <= 0f || !_world.HasConstraint(leg.HipServo))
            {
                continue;
            }

            var force = new Vector3(push.X * weights[i], load * weights[i], push.Z * weights[i]);
            var region = LegRegion(leg);
            var strength = _tuning.TorqueScale * LegStrength(leg.AigisLeft) * VigorOf(region);
            var pelvis = _world.GetState(Parts.Pelvis);
            var thigh = _world.GetState(leg.Thigh);
            var shin = _world.GetState(leg.Shin);
            var foot = _world.GetState(leg.Heel);
            Couple(Parts.Pelvis, leg.Thigh, pelvis.Position + Vector3.Transform(leg.PivotOnPelvis, pelvis.Orientation), _tuning.HipMaxTorque);
            Couple(leg.Thigh, leg.Shin, thigh.Position + Vector3.Transform(leg.KneeOnThigh, thigh.Orientation), _tuning.KneeMaxTorque);
            Couple(leg.Shin, leg.Heel, foot.Position + Vector3.Transform(leg.AnkleOnHeel, foot.Orientation), _tuning.AnkleMaxTorque);

            void Couple(int parent, int child, Vector3 joint, float maxTorque)
            {
                // 遠位（子の側）が関節から受けるトルクは −(r × F)（床反力 F が足の点に上向きに掛かるのを釣り合わせる）。ApplyMuscleCouple は子に +、親に −。
                var torque = Vector3.Cross(points[i] - joint, force);
                var limit = maxTorque * strength;
                var length = torque.Length();
                LegFeedForwardUse = MathF.Max(LegFeedForwardUse, limit > 0f ? length / limit : float.PositiveInfinity);
                if (length > limit && length > 0f)
                {
                    torque *= limit / length;
                }

                ApplyMuscleCouple(parent, child, -torque * dt, region, dt, channel: 3);
            }
        }
    }

    /// <summary>
    /// 足の荷重を感じて運ぶ層（<see cref="FighterTuning.LoadGait"/>）で、体を運ぶ水平の力を足の床反力で出せるか: 関節駆動の人型で、立っていて、足が床に着いている。
    /// 出せないとき（宙・倒れている・脚を失った・四足）は、今まで通り骨盤へ外から掛ける。
    /// </summary>
    private bool CanPushThroughFeet() => _tuning.LoadGait && UsesJointDrive && _rearLegs.Length == 0 && State == FighterState.Standing && !LegSevered && JointStanceContacts() != 0;

    /// <summary>体を運ぶ水平の力 [N]（<c>ApplyBodyOverFeet</c> が求め、<see cref="ApplyLegGravityTorque"/> が足の床反力として出す）。</summary>
    private Vector3 _footPush;

    private void DriveThroughFeet(in FighterCommand command, float height, float groundY, float dt)
    {
        // A step moves the support plan and the leg IK target. The floor supplies the net wrench.
        var intent = ClampLength(command.ClampedMove + command.ClampedStep, 1f);
        StepFeet(command with { MoveWorld = intent }, height, dt);
        var pelvis = PelvisPosition;
        var center = CenterOfMass with { Y = 0f };
        var velocity = CenterOfMassVelocity with { Y = 0f };
        var lead = _footwork.Pose(Footwork.Lead);
        var rear = _footwork.Pose(Footwork.Rear);
        var support = lead.Swinging ? rear.Ball : rear.Swinging ? lead.Ball : (lead.Ball + rear.Ball) * 0.5f;
        support -= Frame.Forward * HalfExtents.Foot.Z;
        var requested = support + (intent * (0.12f * _standHeight));
        _jointStanceTarget = Vector3.Lerp(_jointStanceTarget ?? requested, requested, 1f - MathF.Exp(-dt / 0.14f));
        var horizontal = 1.8f * (_jointStanceTarget.Value - center) - (0.38f * velocity);
        var target = pelvis + ClampLength(horizontal, 0.18f * _standHeight);
        target.Y = groundY + (StandTargetHeight * (1f + _crouch))
            - Math.Clamp(0.20f * _world.GetState(Parts.Pelvis).LinearVelocity.Y, -0.08f, 0.08f);
        var ankleAdjustment = Vector3.Zero;
        if (_tuning.JointStanceAnkleGain != 0f && _world.Gravity.Y < 0f)
        {
            var comHeight = MathF.Max(HalfExtents.Pelvis.Y, CenterOfMass.Y - groundY);
            var captureTime = MathF.Sqrt(comHeight / -_world.Gravity.Y);
            // Apply the correction only as a target angle for a planted ankle.
            ankleAdjustment = (center + velocity * captureTime - _jointStanceTarget.Value)
                * (_tuning.JointStanceAnkleGain / comHeight);
        }

        ApplyLegs(groundY, dt, target, ankleAdjustment);
    }

    private int JointStanceContacts()
    {
        if (!UsesJointDrive || (_tuning.JointStanceHipShare <= 0f && _tuning.JointStanceAnkleGain == 0f && JointSupportAssist <= 0f))
        {
            return 0;
        }

        var stance = 0;
        foreach (var contact in _world.Contacts())
        {
            // Static contacts are reported with the body as A and the outward normal.
            if (!contact.StaticB || contact.Normal.Y < 0.5f)
            {
                continue;
            }

            for (var i = 0; i < _legParts.Length; i++)
            {
                if (contact.A == _legParts[i].Heel || contact.A == _legParts[i].Toe)
                {
                    stance |= 1 << i;
                }
            }
        }

        return stance;
    }
}
