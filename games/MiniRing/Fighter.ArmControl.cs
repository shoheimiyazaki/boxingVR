using System.Numerics;
using Aigis.Physics;

namespace MiniRing;

/// <summary>向き・直立・動き・歩き・腕・握りの駆動（L3b。Fighter.cs から移しただけで挙動は変えない）。</summary>
public sealed partial class Fighter
{
    /// <summary>
    /// 体の軸の向き: 向き（相手へロックオン）＋ 両手の位置からのひねり（前に出た手・横切る手の側の肩が前へ）
    /// ＋ 頭の位置からの前傾・横傾き。腰は胸のひねりの一部だけ回る。
    /// </summary>
    private void ApplyFacingAndUpright(in FighterCommand command, float scale, float dt, bool grounded, float groundY)
    {
        if (command.FaceDirection.LengthSquared() > 1e-4f)
        {
            var desired = BodyFrame.YawOf(command.FaceDirection, _facingYaw);
            var maxStep = TurnSpeed * dt;
            _facingYaw += Math.Clamp(BodyFrame.DeltaAngle(_facingYaw, desired), -maxStep, maxStep);
        }

        var bias = !_tuning.SplitTorso && float.IsFinite(command.TwistBias) ? command.TwistBias : 0f;
        var maxTwist = PunchTwistLimit;
        var armTwist = PunchMechanics.TorsoTwist(command.Left.TargetLocal, command.Right.TargetLocal, ArmReach, maxTwist);
        // 腰がひねりの指令を先に受ける。胸の指令は筋の応答時間で追い、両部位は各自の PD で回る。
        var response = 1f - MathF.Exp(-dt / _tuning.ChestTwistResponseSeconds);
        _chestTwistBias = Lerp(_chestTwistBias, bias, response);
        var chestTwist = Math.Clamp(armTwist + _chestTwistBias, -maxTwist, maxTwist);
        var pelvisTwist = Math.Clamp(armTwist + bias, -maxTwist, maxTwist) * _tuning.HipTwistShare;
        var abdomenRate = 0f;
        if (Parts.Abdomen is not null)
        {
            // 拳は手の位置差で回す。肘打ちでは拳を畳むので、その位置差の代わりに技の回旋指令を使う。
            // どちらも同じ腰→腹→胸の順で伝える。
            var hasElbowTwist = (command.Left.ElbowTarget is not null || command.Right.ElbowTarget is not null) && float.IsFinite(command.TwistBias);
            // 握った武器の振り（WeaponSwing.Twist）は、手の位置差の回旋（armTwist）への上乗せ。分割胴は以前、この指令を捨てていた（肘打ちだけが読んだ）。
            var holdsWeapon = _arms.Any(x => x.Gripping && x.WeaponBody is not null && !x.Glove);
            var twistTarget = hasElbowTwist ? Math.Clamp(command.TwistBias, -maxTwist, maxTwist)
                : holdsWeapon && float.IsFinite(command.TwistBias) ? Math.Clamp(armTwist + command.TwistBias, -maxTwist, maxTwist) : armTwist;
            var previous = _abdomenTwist;
            var hipResponse = 1f - MathF.Exp(-dt / _tuning.WavePelvisSeconds);
            var abdomenResponse = 1f - MathF.Exp(-dt / _tuning.WaveAbdomenSeconds);
            var chestResponse = 1f - MathF.Exp(-dt / _tuning.WaveChestSeconds);
            (_wavePelvisTwist, _abdomenTwist, _splitChestTwist) = AdvanceTorsoChain(
                twistTarget, _wavePelvisTwist, previous, _splitChestTwist, hipResponse, abdomenResponse, chestResponse);
            pelvisTwist = _wavePelvisTwist * _tuning.HipTwistShare;
            chestTwist = _splitChestTwist;
            abdomenRate = (_abdomenTwist - previous) / MathF.Max(1e-4f, dt);
        }

        var rateLimit = _tuning.TrunkTwistMaxRate;
        var smoothing = Math.Clamp(_tuning.TargetVelocitySmoothing * dt, 0f, 1f);
        var step = MathF.Max(1e-4f, dt);
        _twistRate = Lerp(_twistRate, Math.Clamp((chestTwist - _twist) / step, -rateLimit, rateLimit), smoothing);
        var pelvisLimit = rateLimit * _tuning.HipTwistShare;
        _pelvisTwistRate = Lerp(_pelvisTwistRate, Math.Clamp((pelvisTwist - _pelvisTwist) / step, -pelvisLimit, pelvisLimit), smoothing);
        _twist = chestTwist;
        _pelvisTwist = pelvisTwist;
        var torsoLength = MathF.Max(0.141f, HeadPosition.Y - PelvisPosition.Y);
        var head = command.HeadOffset;
        // 釣り合いの傾き: 体の加速度（移動の指令からの見込み ＋ 支えの外へ出た捕捉点を戻す分）と重力を合わせた向きへ傾ける（Fighter.Balance.cs）。
        var balance = BalanceLean(command, groundY, dt);
        if (VerticalError != Vector2.Zero && State == FighterState.Standing)
        {
            var misjudged = MisjudgedLean();
            balance = (balance.Pitch + misjudged.Pitch, balance.Roll + misjudged.Roll);
        }

        // 腰の沈みで届かない分の頭の下げは、股から上体を前へ折って（ヒップヒンジ）下げる。首だけ・背中を丸めるだけでは沈まない。
        // 脚のバネが空いて腰が伸び上がる分（StepSinkShare）は頭の指令ではないので、頭を下げる量に数えない（数えると、ステップの後に頭の高さを保とうと
        // 上体を 20° 前へ折り、バネが貯まるまで 1 秒折ったままだった。2026-11-27）。
        var hipDrop = -_headCrouch * _standHeight * _tuning.StandHeightRatio;
        var rest = MathF.Max(0f, -head.Y - hipDrop);
        var hinge = MathF.Min(_tuning.MaxHingeRadians, MathF.Acos(Math.Clamp(1f - (rest / _restTorso), -1f, 1f)));
        _hinge = hinge;
        var restPitch = Build.FourLegged ? 0.13f : 0f;
        var pitch = Math.Clamp(restPitch + balance.Pitch + MathF.Atan2(head.Z, torsoLength), -_tuning.MaxLeanRadians, _tuning.MaxLeanRadians) + hinge;
        if (UsesHipDrive)
        {
            pitch = MathF.Min(pitch, _tuning.MaxTrunkPitchRadians); // 関節の筋で追う胸は目標まで届くので、前傾を倒れる線の手前で頭打ちに
        }
        var roll = Math.Clamp(balance.Roll + MathF.Atan2(-head.X, torsoLength), -_tuning.MaxLeanRadians, _tuning.MaxLeanRadians); // 頭を右（−X）へ → 右へ傾く
        // 姿勢 = 向き（ヨー）×（向きの座標系での）傾き × 胴自身のひねり。傾きは向きの座標系で与えるので、
        // ひねっていても「前へ出した頭」は前傾のまま。傾きは主に胸、腰はその一部（脚の付け根が後ろへ振れないように）。
        var facing = Quaternion.CreateFromAxisAngle(Vector3.UnitY, _facingYaw);
        Quaternion Upright(float twist, float leanShare, float pitchAngle)
        {
            var lean = Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, roll * leanShare), Quaternion.CreateFromAxisAngle(Vector3.UnitX, pitchAngle));
            return Quaternion.Concatenate(Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitY, twist), lean), facing);
        }

        // 後ろへ反らす（スウェー）ときは、腰から上体ごと後ろへ倒す（首だけで反らない）。前へ倒すときの腰は一部だけ
        // （脚の付け根が後ろへ振れないように。前へ深く折るのはヒップヒンジ）。
        // 頭を後ろへ引いた分（後ろへ歩くときの傾き・ヒップヒンジは含めない）だけ、腰の受け持ちを増やす。
        var sway = Math.Clamp(MathF.Atan2(head.Z, torsoLength), -_tuning.MaxLeanRadians, 0f);
        _pelvisTarget = Upright(_pelvisTwist, 0.25f, (0.25f * pitch) + ((_tuning.HipBackLeanShare - 0.25f) * sway));
        var chestTarget = Upright(_twist, 1f, pitch);
        if (Build.FourLegged)
        {
            // The welded sections share an orientation target instead of twisting against each other.
            var thoraxRate = _tuning.TrunkTwistFeedForward * _twistRate;
            _pelvisTarget = chestTarget;
            var assist = UsesJointDrive ? (grounded && UsesGroundSupport ? AssistOf(_tuning.JointAssistUpright) : 0f) : 1f;
            ApplyUprightImpulse(Parts.Pelvis, chestTarget, scale * assist, dt, thoraxRate);
            ApplyUprightImpulse(Parts.Chest, chestTarget, scale * assist * 0.9f, dt, thoraxRate);
            return;
        }
        if (UsesJointDrive)
        {
            if (grounded && UsesGroundSupport)
            {
                var assist = scale * AssistOf(_tuning.JointAssistUpright);
                ApplyUprightImpulse(Parts.Pelvis, _pelvisTarget, assist, dt, tiltOnly: true);
                ApplyUprightImpulse(Parts.Chest, chestTarget, assist * 0.9f, dt, tiltOnly: true);
            }

            if (Parts.Abdomen is { } middle && !_detached.Contains(middle) && !_detached.Contains(Parts.Pelvis))
            {
                var waistPitch = (0.25f * pitch) + ((_tuning.HipBackLeanShare - 0.25f) * sway);
                var middleTarget = Upright(_abdomenTwist, 0.6f, Lerp(waistPitch, pitch, 0.5f));
                DriveRelativeTorso(Parts.Pelvis, middle, _pelvisTarget, middleTarget, abdomenRate - _pelvisTwistRate, scale, dt);
                DriveRelativeTorso(middle, Parts.Chest, middleTarget, chestTarget, _twistRate - abdomenRate, scale * 0.9f, dt);
            }
            else if (Parts.Abdomen is null && !_detached.Contains(Parts.Pelvis))
            {
                DriveRelativeTorso(Parts.Pelvis, Parts.Chest, _pelvisTarget, chestTarget, _twistRate - _pelvisTwistRate, scale * 0.9f, dt);
            }

            return;
        }

        if (UsesHipDrive && Parts.Abdomen is { } waist && !_detached.Contains(waist) && !_detached.Contains(Parts.Chest) && !_detached.Contains(Parts.Pelvis))
        {
            // 腰から打つ体: 外から回す・起こすのは骨盤だけ（脚と床の代わり。支えのモデルが床で出せる分へ直す）。
            // 腹・胸は骨盤 → 腹 → 胸の関節の筋のトルク（反作用つき）で追う: 胸の回旋・前傾は腰の動きから物理で伝わる。
            ApplyUprightImpulse(Parts.Pelvis, _pelvisTarget, scale, dt, _tuning.TrunkTwistFeedForward * _pelvisTwistRate);
            var waistPitch = (0.25f * pitch) + ((_tuning.HipBackLeanShare - 0.25f) * sway);
            var middleTarget = Upright(_abdomenTwist, 0.6f, Lerp(waistPitch, pitch, 0.5f));
            DriveRelativeTorso(Parts.Pelvis, waist, _pelvisTarget, middleTarget, abdomenRate - _pelvisTwistRate, scale, dt);
            DriveRelativeTorso(waist, Parts.Chest, middleTarget, chestTarget, _twistRate - abdomenRate, scale * 0.9f, dt);
            ApplyBreathing(waist, Parts.Chest, dt);
            ApplyGuarding(waist, Parts.Chest, dt);
            return;
        }

        var feedForward = _tuning.TrunkTwistFeedForward * _twistRate;
        ApplyUprightImpulse(Parts.Pelvis, _pelvisTarget, scale, dt, _tuning.TrunkTwistFeedForward * _pelvisTwistRate);
        if (Parts.Abdomen is { } abdomen && !_detached.Contains(abdomen))
        {
            var waistPitch = (0.25f * pitch) + ((_tuning.HipBackLeanShare - 0.25f) * sway);
            ApplyUprightImpulse(abdomen, Upright(_abdomenTwist, 0.6f, Lerp(waistPitch, pitch, 0.5f)), scale, dt,
                _tuning.TrunkTwistFeedForward * Math.Clamp(abdomenRate, -rateLimit, rateLimit));
        }

        ApplyUprightImpulse(Parts.Chest, chestTarget, scale * 0.9f, dt, feedForward);
    }

    // 各部位が一つ手前の指令を追う。関節の位置は物理で解く。
    private static (float Pelvis, float Abdomen, float Chest) AdvanceTorsoChain(
        float handTwist, float pelvis, float abdomen, float chest, float hipResponse, float abdomenResponse, float chestResponse)
        => (Lerp(pelvis, handTwist, hipResponse), Lerp(abdomen, pelvis, abdomenResponse), Lerp(chest, abdomen, chestResponse));

    private FighterCommand AdvanceHandWave(in FighterCommand command, float dt)
    {
        var left = command.Left.TargetLocal;
        var right = command.Right.TargetLocal;
        if (!FiniteLegTarget(left) || !FiniteLegTarget(right))
        {
            _wavePush = 0f;
            _waveYawPush = 0f;
            PunchForm = 0f;
            return command;
        }

        if (_tuning.AdaptivePunchForm)
        {
            // 肩の中央から前方への目標を腕長で正規化し、近い打ち抜き目標から奥の打ち抜き目標へ滑らかにつなぐ。
            const float compactReach = 1.15f;
            const float dynamicReach = 1.55f;
            var reach = MathF.Max(left.Z, right.Z) / MathF.Max(1e-4f, ArmReach);
            var u = Math.Clamp((reach - compactReach) / (dynamicReach - compactReach), 0f, 1f);
            PunchForm = u * u * (3f - 2f * u);
        }

        var dynamicTuning = FighterTuning.DynamicPunch;
        var previous = _waveHands ?? (left, right);
        var response = 1f - MathF.Exp(-dt / FormValue(_tuning.WaveHandSeconds, dynamicTuning.WaveHandSeconds));
        var following = (Left: Vector3.Lerp(previous.Left, left, response), Right: Vector3.Lerp(previous.Right, right, response));
        _waveHands = following;

        // 握りの目標が前へ逃げる量で脚のばねを解放する。実際に押せる力は接地とばね残量で決まる。
        var footReference = _waveFootReference ?? (left.Z, right.Z);
        var footResponse = 1f - MathF.Exp(-dt / FormValue(_tuning.WaveFootSeconds, dynamicTuning.WaveFootSeconds));
        _waveFootReference = (Lerp(footReference.Left, left.Z, footResponse), Lerp(footReference.Right, right.Z, footResponse));
        var leftError = MathF.Max(0f, left.Z - footReference.Left);
        var rightError = MathF.Max(0f, right.Z - footReference.Right);
        var travel = MathF.Max(1e-4f, ArmReach * FormValue(_tuning.WaveFootTravelShare, dynamicTuning.WaveFootTravelShare));
        _wavePush = Math.Clamp(MathF.Max(leftError, rightError) / travel, 0f, 1f);
        // +Y の回旋で右腰（−X）が前（+Z）、左腰（+X）が後ろへ動く。
        _waveYawPush = Math.Clamp((rightError - leftError) / travel, -1f, 1f);
        var retract = _waveYawPush * (1f - ForwardPunchShare);
        var leftTarget = RetractGuard(Hand.Left, following.Left, retract);
        var rightTarget = _tuning.AdaptivePunchForm ? RetractGuard(Hand.Right, following.Right, -retract) : following.Right;
        return command with
        {
            Left = command.Left with { TargetLocal = leftTarget },
            Right = command.Right with { TargetLocal = ProbeRightHandTarget?.Invoke(rightTarget) ?? rightTarget },
        };
    }

    private Vector3 RetractGuard(Hand hand, Vector3 target, float weight)
    {
        if (weight <= 0f || _tuning.CompactLeftRetractShare <= 0f)
        {
            return target;
        }

        var arm = _arms[(int)hand];
        var chest = _world.GetState(Parts.Chest);
        var restShoulder = arm.ShoulderOnChest - arm.ShoulderCenterOnChest;
        var offset = target - restShoulder - Vector3.UnitZ * (_tuning.CompactLeftRetractShare * ArmReach);
        var shoulderLocal = Frame.WorldToLocal(arm.ShoulderPosition(_world, Parts.Chest));
        var facing = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -_facingYaw);
        var chestInFrame = Quaternion.Concatenate(chest.Orientation, facing);
        var shoulderTarget = shoulderLocal + Vector3.Transform(offset, chestInFrame);
        return Vector3.Lerp(target, shoulderTarget, weight);
    }

    private readonly Vector3[] _uprightIntegral = new Vector3[3];
    private Vector2 _centerIntegral;

    /// <summary>
    /// 体の軸を目標の向きへ起こす・回す PD（部位の角速度の力積）。傾き（前後・左右）は <see cref="FighterTuning.UprightKp"/> のバネ、鉛直軸まわり（ひねり）は
    /// 回旋筋のトルクから決めたバネ（<see cref="FighterTuning.TrunkRotatorTorque"/>）と、ひねりの目標の動く速さの先行 <paramref name="yawRate"/> [rad/s]。
    /// </summary>
    private void ApplyUprightImpulse(int body, Quaternion target, float scale, float dt, float yawRate = 0f, bool tiltOnly = false)
    {
        var s = _world.GetState(body);
        var error = FighterMath.RotationError(s.Orientation, target);
        // 釣り合いの PID（docs/GRAPPLING.md §9）: 漏れのある積分 I（時定数 BalanceIntegralSeconds）が、ずれたままの姿勢を
        // 遅れて押し戻す（戻りすぎて揺れ返す）。Ki = BalanceKi × Kp。BalanceKi = 0 で前の PD のまま。
        var slot = body == Parts.Pelvis ? 0 : body == Parts.Chest ? 1 : 2;
        _uprightIntegral[slot] = (_uprightIntegral[slot] * MathF.Exp(-dt / MathF.Max(1e-3f, _tuning.BalanceIntegralSeconds))) + (error * dt);
        // 腰から打つ体の骨盤: ねじりの力積は骨盤から上の胴全体の慣性で効かせるので、減衰も胴全体の回り（慣性の重みの平均の角速度、UpperBodyAboutPelvis）で見る。
        var hipRoot = UsesHipDrive && body == Parts.Pelvis;
        // 関節の筋で上体を追う体（JointDrive）の骨盤の傾きの保ちも、骨盤が担ぐ上体（腹・胸・頭・腕）の慣性で効かせる: 傾きを起こす力は担ぐ重さに比例する筋の力で、
        // 骨盤自身の慣性（胸が 1.39 倍・骨盤が 0.88 倍になった基準の体では担ぐ物の 1/50 以下）に比例させると、頭を下げる守り（ダッキング）で上体の重さに負けて
        // 骨盤が目標より 8° 前へ傾き、胸が倒れる線（66°）を越えた（HybridMatch、BASE_BODY_PLAN §10.8。同じ頭を下げる指令を保つ 1 体で、胸の最大 61° → 50°、立っているだけの胸の傾き 13° → 4°）。
        var carried = hipRoot || (UsesJointDrive && tiltOnly && body == Parts.Pelvis);
        // 多足（虫の胴）も同じ: 細い胴 1 個の慣性では、胸・腕・長い鎌を 35° 傾いたまま支えるだけの力（体重 × 9 cm）しか出ず、試合の半分の時間を 30° 以上傾いて過ごして転んだ
        // （2026-12-24、InsectGaitProbe.Bouts と釣り合いの帳簿）。
        var crawler = _cpg is not null && body == Parts.Pelvis;
        carried |= crawler;
        var ownInertia = _world.GetLocalInertiaDiagonal(body);
        var upper = carried ? UpperBodyAboutPelvis(s) : (Inertia: ownInertia, Spin: s.AngularVelocity);
        // 傾き（前後・左右）の減衰だけを胴の回りで見る: 胸・頭は骨盤から 0.3〜0.5 m 離れているので、傾きの合成の慣性は骨盤自身の約 50 倍になり、骨盤だけの角速度で
        // 減衰すると 1 歩で回りを反転させて震えた。ひねり（鉛直軸）は骨盤自身の回りのまま: 打つときは腰が胸より先に回る（腰 → 腹 → 胸の波）ので、遅れて付いてくる
        // 胴の平均で減衰すると先に回る腰を止め、腰の強さが拳に乗らなくなった（腰の強い体と弱い体の右ストレートの差 210 対 152 J → 185 対 189 J、PunchWeightTests）。
        // ひねりの慣性の比は約 10 倍で、1 歩の減衰は回りを反転させない。
        var spin = new Vector3(upper.Spin.X, s.AngularVelocity.Y, upper.Spin.Z);
        // 傾きを起こすバネは脚と胴の筋が出す: 固さと上限に筋の材質の断面あたりの力（TissuePhysiology.MuscleStress、人は 1）を掛け、減衰は同じ減衰比（√倍）。
        // 腕の力（MaxHandForce・サーボ）は材質の分だけ強いのに体を立てて保つ筋だけ人のままだと、腕の反作用で胴が倒れる（2026-11-26、ガルヴァの筋 4 倍:
        // 胴を斬る鎌の振りが相手の腕で止まり、反作用で骨盤ごと 50° 横へ回って倒れた。ClawAimProbe.LongClawTorsoStrokeFall）。ひねりは下で回旋筋の力（TorqueScale）から。
        var muscle = _tuning.Tissue.MuscleStress;
        var accel = ((error * _tuning.UprightKp) + (_uprightIntegral[slot] * (_tuning.BalanceKi * _tuning.UprightKp))) * muscle - (spin * (_tuning.UprightKd * MathF.Sqrt(muscle)));
        // 鉛直軸まわり（ひねり）: 回旋筋のトルクから決めたバネ。Kp は可動域の端の誤差でちょうど最大のトルク、減衰比は傾きのバネと同じ。
        // 腰から打つ体の骨盤: 外からのねじりで骨盤から上の胴全体（関節でつながった腹・胸・頭・腕）を起こし・回すので、その合成の慣性で効かせる。
        // 腰の駆動も胴の筋: 胴の酸素が切れれば腰の回転（鉛直軸まわりのひねり）が遅れる（2026-11-22、スタミナの仕様）。立つための起こす力（傾き）は
        // 意識で決まり、疲れでは崩れない（脚を弱めて崩れ落ちた過去の失敗。docs/BOXING.md §2）。
        var yawVigor = hipRoot ? VigorOf(MuscleRegion.Trunk) : 1f;
        var inertia = upper.Inertia;
        if (crawler)
        {
            // 多足の骨盤: 傾きを起こす分だけを担ぐ上体の慣性で効かせる。鉛直軸まわり（向き）は今まで通り骨盤自身。
            inertia = Vector3.Lerp(ownInertia, inertia, _tuning.Cpg.UprightCarryShare) with { Y = ownInertia.Y };
        }

        var chestYawInertia = MathF.Max(1e-4f, hipRoot ? inertia.Y : _world.GetLocalInertiaDiagonal(Parts.Chest).Y);
        var trunkTorque = FormValue(_tuning.TrunkRotatorTorque, FighterTuning.DynamicPunch.TrunkRotatorTorque);
        var torque = body == Parts.Pelvis ? _tuning.PelvisRotatorTorque ?? trunkTorque : trunkTorque;
        var rotatorTorque = torque * _tuning.TorqueScale;
        var yawKp = rotatorTorque / (chestYawInertia * MathF.Max(1e-3f, PunchTwistLimit));
        var yawKd = _tuning.UprightKd / MathF.Sqrt(_tuning.UprightKp) * MathF.Sqrt(yawKp); // 2ζ√Kp（ζ = UprightKd / 2√UprightKp）
        if (hipRoot)
        {
            // 胴全体の慣性で効かせる減衰を骨盤自身の回りで見るので、1 歩で骨盤の回りを止めきる量（骨盤の慣性 ÷ (胴全体の慣性 × dt)）で頭打ち
            // （胴の関節の筋の減衰と同じ決まり。小さく軽い体ほど比が大きく、越えると骨盤がひねりの向きに 1 歩ごとに反転して震えた）。
            yawKd = MathF.Min(yawKd, _world.GetLocalInertiaDiagonal(body).Y / (MathF.Max(1e-4f, inertia.Y) * MathF.Max(1e-4f, dt)));
        }
        var yaw = (error.Y * yawKp) + (_uprightIntegral[slot].Y * (_tuning.BalanceKi * yawKp)) + ((yawRate - spin.Y) * yawKd);
        var yawLimit = rotatorTorque / MathF.Max(1e-4f, inertia.Y);
        accel = ClampLength(new Vector3(accel.X, 0f, accel.Z) * scale, _tuning.MaxUprightAccel * muscle) + new Vector3(0f, tiltOnly ? 0f : Math.Clamp(yaw * scale * yawVigor, -yawLimit, yawLimit), 0f);
        // 加速度を慣性で力積へ（PhysicsWorld.GetLocalInertiaDiagonal の推奨式）。
        var local = Vector3.Transform(accel, Quaternion.Conjugate(s.Orientation));
        var impulse = Vector3.Transform(local * inertia * dt, s.Orientation);
        if (tiltOnly)
        {
            impulse.Y = 0f;
        }

        if (hipRoot)
        {
            CountHipWork(impulse, s.AngularVelocity, dt);
        }

        BodyTorque(body, impulse);
        RecordSupportTorque(impulse);
    }

    /// <summary>
    /// 骨盤の中心まわりの、骨盤から上の体（脚・足を除く、付いている部位）の合成の慣性 [kg·m²]（骨盤のローカル軸。各部位の慣性は骨盤の軸に揃っているとみなす近似）と、
    /// 胴（骨盤・腹・胸・頭）の回る速さ [rad/s、ワールド]（各部位の角速度を、骨盤まわりの慣性で重みづけた平均 = 角運動量 ÷ 慣性。部位の並進の寄与・腕は除く近似）。
    /// 腰から打つ体で、骨盤へ外からかけるねじりの効き（慣性）と、その減衰が見る回り（速さ）を、それが起こし・回す胴全体に揃える（立つ近道。<see cref="FighterTuning.HipDrive"/>）。
    /// 関節の筋で追う体（JointDrive）の骨盤の傾きの保ちも、担ぐ上体の慣性で効かせるのにこれを使う（BASE_BODY_PLAN §10.8）。
    /// 減衰を骨盤だけの角速度で見ると、胴全体の慣性 ÷ 骨盤の慣性（約 50 倍）だけ 1 歩の減衰が強すぎて、骨盤が 1 歩ごとに向きを反転して震える
    /// （2026-11-27: 太さ 0.75 で ±39 rad/s・120 Hz。胴の関節の筋の上限がこの震えの減衰で埋まり、上体を起こす分が押し出されて胸が 30° 前へ垂れた）。
    /// </summary>
    private (Vector3 Inertia, Vector3 Spin) UpperBodyAboutPelvis(BodyState pelvis)
    {
        var inverse = Quaternion.Conjugate(pelvis.Orientation);
        var sum = Vector3.Zero;
        var momentum = Vector3.Zero;
        var trunk = Vector3.Zero;
        foreach (var id in _all)
        {
            if (_detached.Contains(id) || KindOf(id) is BodyPartKind.Coxa or BodyPartKind.Thigh or BodyPartKind.Shin or BodyPartKind.Foot or BodyPartKind.Toe)
            {
                continue;
            }

            var m = _world.GetMass(id);
            var state = _world.GetState(id);
            var r = Vector3.Transform(state.Position - pelvis.Position, inverse);
            var own = _world.GetLocalInertiaDiagonal(id);
            var about = own + (m * new Vector3((r.Y * r.Y) + (r.Z * r.Z), (r.X * r.X) + (r.Z * r.Z), (r.X * r.X) + (r.Y * r.Y)));
            sum += about;
            if (id == Parts.Pelvis || id == Parts.Abdomen || id == Parts.Chest || id == Parts.Head)
            {
                // 回りの平均は胴（骨盤・腹・胸・頭）だけで取る: 腕の回り（フックの腕は 15 rad/s）が入ると、腰のひねりの減衰が打つ腕に引かれて腰を止める。
                trunk += about;
                momentum += about * Vector3.Transform(state.AngularVelocity, inverse);
            }
        }

        sum = Vector3.Max(sum, new Vector3(1e-4f));
        return (sum, Vector3.Transform(momentum / Vector3.Max(trunk, new Vector3(1e-4f)), pelvis.Orientation));
    }

    private void ApplyMovement(in FighterCommand command, float scale, float dt)
    {
        var pelvis = _world.GetState(Parts.Pelvis);
        // 倒れている・起き上がる間は、走る足が床を押していないので、走りの速さを求めない（二足はどちらも同じ値）。
        var wanted = State == FighterState.Standing ? WalkSpeed : _tuning.WalkSpeed;
        var accel = FighterMath.MoveAccel(pelvis.LinearVelocity, command.ClampedMove * (wanted * LegsVigor * StrideSpeedRatio), _tuning.MoveGain, _tuning.MaxMoveAccel);
        ApplyLocomotion(accel * (SupportedMass * scale), dt);
        TrackSpeed(pelvis.LinearVelocity, dt);
    }

    /// <summary>
    /// 脚を失った体の歩く速さの、無傷の体に対する比: 歩く・膝で進む速さは脚の長さ L の平方根に比例する（振り子の脚。フルード数が同じ）。
    /// L は腰の高さに使える脚の長さ（無傷の長さ − 失った分）。両脚とも付け根近くで無い体は腕で床を引いて這うので、L は上腕の長さ
    /// （1 回の引きで体が進む長さ）を下限にする。無傷なら 1。
    /// </summary>
    private float StrideSpeedRatio
    {
        get
        {
            var shortfall = LegShortfall;
            return shortfall <= 0f ? 1f : MathF.Sqrt(MathF.Max(_legFull - shortfall, _arms[0].UpperLength) / _legFull);
        }
    }

    private void TrackSpeed(Vector3 v, float dt)
    {
        var blend = 1f - MathF.Exp(-3.575f * dt);
        _smoothedSpeed = Lerp(_smoothedSpeed, new Vector2(v.X, v.Z).Length(), blend);
        _forwardSpeed = Lerp(_forwardSpeed, Vector3.Dot(v, new BodyFrame(Vector3.Zero, _facingYaw).Forward), blend);
    }

    private void ApplyGait(float dt)
    {
        var speed = _smoothedSpeed;
        var blend = Math.Clamp(speed / MathF.Max(0.01f, WalkSpeed), 0f, 1f);
        var direction = _forwardSpeed < -0.25f * speed ? -1f : 1f; // 後退中は位相を逆回し
        _gaitPhase += direction * 2f * MathF.PI * speed / MathF.Max(0.01f, _tuning.StrideLength) * dt;
        // 沈み込み: 腿を前へ θ・すねを後ろへ θ 傾けると、脚の高さは cos θ 倍になる（股 −θ・膝 +2θ・足首は下で水平に戻す）。
        // 起き上がる途中（腰を上げきれていない）の分も膝を曲げる: 脚が先に伸びきって体を押し上げない。
        // 脚ごとに: 腰の高さ（無傷の脚の長さから、失った分 LegShortfall を引いた高さ）へ、その脚の体重を受けられる長さで届く角度。
        // 短い脚（切り株）はまっすぐ床へ伸び、長い脚はその分だけ曲げる。無傷なら両脚とも従来の 1 つの角度。
        var height = 1f + MathF.Min(0f, _crouch) - (1f - Rise) - (LegShortfall / _legFull); // 無傷の脚の長さに対する割合
        float Squat(int i) => MathF.Acos(Math.Clamp(height * (_legFull / MathF.Max(1e-3f, _legSupport[i])), 0f, 1f));
        LegPose PoseFor(float squat) => FighterMath.Gait(_gaitPhase, blend, _tuning.NeutralHipRadians - squat, _tuning.NeutralKneeRadians + (2f * squat),
            _tuning.GaitHipSwingRadians, _tuning.GaitKneeLiftRadians);
        var leftSquat = Squat(0);
        var rightSquat = Squat(1);
        var pose = PoseFor(leftSquat);
        if (rightSquat != leftSquat)
        {
            var right = PoseFor(rightSquat);
            pose = pose with { RightHip = right.RightHip, RightKnee = right.RightKnee };
        }
        // 切り落とされた脚のサーボは外してある（無い拘束には書かない）。
        if (_world.HasConstraint(_legs.LeftHip))
        {
            _world.SetAngularServoTarget(_legs.LeftHip, Quaternion.CreateFromAxisAngle(Vector3.UnitX, pose.LeftHip));
        }

        if (_world.HasConstraint(_legs.RightHip))
        {
            _world.SetAngularServoTarget(_legs.RightHip, Quaternion.CreateFromAxisAngle(Vector3.UnitX, pose.RightHip));
        }

        SetTwistTarget(_legs.LeftKnee, pose.LeftKnee);
        SetTwistTarget(_legs.RightKnee, pose.RightKnee);
        // 足裏を水平に保つ: 足首 = −(股 + 膝)（3 関節とも同じ矢状軸・同じ符号規約）。
        SetTwistTarget(_legs.LeftAnkle, -(pose.LeftHip + pose.LeftKnee));
        SetTwistTarget(_legs.RightAnkle, -(pose.RightHip + pose.RightKnee));
    }

    private void DriveArms(in FighterCommand command, float scale, bool weightShift, float dt)
    {
        // 腕ごとの蓄えから、肩・肘・手首のサーボの分を先に取り置く（拳を引く PD・体からの移送が残りを使い、最後に戻してサーボへ渡す）。
        var leftAllowance = _budget[(int)MuscleRegion.LeftArm] * _tuning.StaminaServoShare;
        var rightAllowance = _budget[(int)MuscleRegion.RightArm] * _tuning.StaminaServoShare;
        _budget[(int)MuscleRegion.LeftArm] -= leftAllowance;
        _budget[(int)MuscleRegion.RightArm] -= rightAllowance;
        var frame = Frame;
        var com = CenterOfMass;
        var torso = TorsoOrientation;
        UpdateSlidingGrips(command, frame, dt);
        foreach (var arm in _arms)
        {
            var hand = command.For(arm.Hand);
            if (!arm.Severed && !_world.HasConstraint(arm.ShoulderServo))
            {
                // 肩の筋が体から外れた（腕がつながっていた胴が割れて関節が付け替わった）のに腕が駆動したままだった: 駆動しなくなった腕として扱う
                // （無い関節へ目標を書いて落ちていた、VFC の長い試合。2026-12-13）。
                DisableArm(arm, arm.UpperArm, handGone: false);
            }

            if (arm.Severed)
            {
                // 折れた・切れた腕: 折れ目より体に近い側（残った肩・肘の筋肉）は、入力の拳の目標から決まる本来の形へ動く。その先は肉のバネで
                // ぶら下がるだけ（拳を目標へ引く力は掛けない: 手は駆動していない先に付いている）。
                arm.ElbowAim = null; // 折れた腕は肘で打たない
                arm.DriveStump(_world, frame, hand.TargetLocal, Parts.Chest, hand.Tuck);
                continue;
            }

            arm.ElbowAim = hand.ElbowTarget is { } elbowTarget && float.IsFinite(elbowTarget.X + elbowTarget.Y + elbowTarget.Z) ? elbowTarget : null;
            arm.Swivel = float.IsFinite(hand.Swivel) ? Math.Clamp(hand.Swivel, -MathF.PI, MathF.PI) : 0f;
            var target = hand.TargetLocal;
            if (arm.Support is { } support)
            {
                target = SupportTarget(arm, support, command, frame);
            }
            // はめた鎌（刃の弦を持つ手）は、入力元の刃元の目標をそのまま追う。2026-11-25 まで、手首の遅れた分を腕の目標へ足し戻していた（刃の向きの誤差
            // × 0.5 を拳の目標へ）が、手首を固めた（PhysicsVersion 103）あとは、その帰還が腕と手首の間で発振し、構えたまま前腕が 10〜30 rad/s で回って
            // 刃の向きが 40〜80° 外れた（ClawAimProbe）。外すと止めた構えの刃の向きの誤差は 2〜5°・刃元は 1〜3 cm。体が目標を書き換えない（§1.1）。
            else if (_bladeChords[(int)arm.Hand] is null && _strikeReach[(int)arm.Hand] is { } reach && arm.Glove && arm.Held is { } worn)
            {
                // 目標は「打つ面の点」を運ぶ点: 肩から目標への向きにいちばん前に出ている手のセル（指先・拳頭・掌の根元…）が目標へ届くよう、
                // 握りの点の目標を、いまの手の向きで回した「握りの点 → 打つ面の点」のずれだけ引く。
                var handState = _world.GetState(worn.Body);
                var aim = frame.LocalToWorld(target);
                var toward = aim - arm.ShoulderPosition(_world, Parts.Chest);
                if (toward.LengthSquared() > 1e-8f
                    && reach(Vector3.Transform(toward, Quaternion.Conjugate(handState.Orientation))) is { } offset)
                {
                    target = frame.WorldToLocal(aim - Vector3.Transform(offset, handState.Orientation));
                }
            }

            if (arm.Support is null && arm.Held is { } handle && (handle.Socket is not null || arm.SlideSpan is not null) && !arm.Glove)
            {
                // （握りを滑らせている棒の手も同じ: 拳の点が手首のまま柄から同じずれにいれば、握り直す所 TryRegrip が柄の上の点で測れる。）
                // 柄を握る手: 指令の目標は「柄を握る所」（型の鍵・VR のコントローラ・ボットの経路はどれも手が柄を持つ所を書く）。腕が引くのは前腕の先
                // （手首の点: 柄から手首へのずれ GripHand.WristFromHandle）なので、武器の向きの目標（無ければ今の向き）で回したそのずれを足す。
                target += HandleToWrist(arm.SocketOn(handle.GripLocal, handle: true) - handle.GripLocal, handle.Body, hand.Orientation, frame);
            }

            arm.CarriedMass = CarriedMass(arm);
            arm.HeldLoad = HeldLoad(arm) * Math.Clamp(scale * VigorOf(arm.Region), 0f, 1f);
            arm.UpdateLead(_tuning.LeadSpringHz, _tuning.LeadSpringDamping, dt);
            var spring = State == FighterState.Standing && float.IsFinite(hand.Spring) ? Math.Clamp(hand.Spring, 0f, 1f) : 0f; // 倒れている間は移さない
            var armScale = scale * VigorOf(arm.Region); // 疲れはその腕の酸素から（呼吸・循環のモデル）
            if (!UsesJointDrive && !UsesHipDrive && spring > 0f) // 腰から打つ体は胴の動きが関節を通って拳へ届く（近道の移送はしない）
            {
                TransferBodyMotion(arm, frame.LocalToWorld(target), spring * armScale, dt);
            }
            else
            {
                arm.BodyStore = null; // 次の拳の出し始めで蓄え直す
            }

            var orientation = arm.Support is { } held && arm.SlideSpan is null ? command.For(held.Main).Orientation ?? MainHandRest(held.Main, frame) : hand.Orientation;
            arm.GripWeapon = GripWeapon(arm, frame, orientation);
            var drive = arm.Drive(_world, _tuning, frame, target, armScale * ArmStrength(arm.Hand), _inertia, com, torso, SupportedMass, dt, Parts.Chest, spring, HandSlownessOf(arm.Hand), hand.Tuck);
            if (!UsesJointDrive)
            {
                ApplyArmDrive(arm, drive.Force, drive.ArmPart, drive.Internal, weightShift, dt);
            }
            arm.DriveWrist(_world, frame, orientation);
            arm.EngageWristStops(_world, _tuning); // 握ったが可動域の外だった手首は、中へ入った歩から止めが効く
            DriveBladeTip(arm, frame, frame.LocalToWorld(target), orientation, armScale * ArmStrength(arm.Hand), dt);
        }

        EnsureSlideWrists();
        DriveGripRolls(command, frame, scale, dt);
        UpdateSharedGrips();
        // 添え手の握りが成立して新しい手首が生まれた歩も含め、すべての目標・直接力積を与えた後に関節を制約する。
        _budget[(int)MuscleRegion.LeftArm] += leftAllowance;
        _budget[(int)MuscleRegion.RightArm] += rightAllowance;
        BudgetArmServos(leftAllowance, rightAllowance, dt);
    }

    /// <summary>
    /// 切っ先を目標へ合わせる手首の力（2026-11-25、ユーザーの指定「切っ先の位置にも目標を作って、そこに合わせて震えを抑えて持っていく」。
    /// docs/plans/FORM_DECAY_STUDY.md §10）。人は剣を、手首の角度だけでなく切っ先の位置を見て合わせる。
    /// <list type="bullet">
    /// <item>切っ先の目標 = 手の目標の位置 ＋ 武器の向きの目標で回した「握り → 切っ先」（<see cref="FighterCommand"/> の手の位置と向きから。新しい指令は無い）。</item>
    /// <item>実際の切っ先 = 武器の剛体の点。誤差のうち、手の位置のずれ（拳を引く筋肉が受け持つ）を除いた、握りのまわりの回りの分だけを使う:
    /// 握りから見た切っ先の目標 − 握りから見た実際の切っ先（てこ）。</item>
    /// <item>PD: 加速度 = Kp × 誤差 ＋ Kd × (目標のてこの速さ − 実際のてこの速さ)。速さはワールドで見る: 手首のサーボの減衰は前腕に対する回りの速さしか見ないので、
    /// 腕ごと刀が振れるのを止めない。切っ先のワールドの速さで減衰させると、腕と刀が一緒に振れるのも抑える。</item>
    /// <item>力の出どころ: 切っ先に外から力を掛けない（§1.1）。切っ先の力 × てこ（握り → 切っ先）を手首のトルクにして、武器と前腕に逆向きに掛ける（作用・反作用）。
    /// 大きさは手首が出せるトルク（<see cref="Arm.WristTorque"/> × 割合 × 肉の残り）までで、手首のサーボと同じ上限（§1.7）。切っ先の有効質量は武器の握りのまわりの
    /// 慣性 ÷ てこの長さ²（武器の形と質量から連続に。種類で分けない）。</item>
    /// <item>素手・はめた物（グローブ・鎌）は切っ先を持たない（拳そのものが打つ点）ので何もしない: 素手の試合は変わらない。</item>
    /// </list>
    /// </summary>
    private void DriveBladeTip(Arm arm, BodyFrame frame, Vector3 handTargetWorld, Quaternion? orientationLocal, float scale, float dt)
    {
        arm.Tip = null;
        arm.TipTarget = null;
        // 手首の筋肉（サーボ）が付いていなければ（両手で滑らせて持つ棒）、手首はトルクを出せないので切っ先の力も出さない。
        if (arm.Glove || arm.Held is not { Socket: not null } held || !_bladeTips.TryGetValue(held.Body, out var tipLocal))
        {
            arm.LastTipLever = null;
            return;
        }

        var weapon = _world.GetState(held.Body);
        var pivot = arm.SocketOn(held.GripLocal, handle: true); // 物が回る点は前腕の先（手首の点）。拳の目標もこの点
        var lever = tipLocal - pivot;
        var leverWorld = Vector3.Transform(lever, weapon.Orientation);
        arm.Tip = weapon.Position + Vector3.Transform(tipLocal, weapon.Orientation);
        if (orientationLocal is not { } q)
        {
            arm.LastTipLever = null;
            return;
        }

        // 切っ先の目標は、力を出さないとき（手首の筋肉が無い・切っ先の力を使わない体）も読めるように出す（測る・採点に使う）。
        var desired = Quaternion.Concatenate(q, Quaternion.CreateFromAxisAngle(Vector3.UnitY, frame.YawRadians));
        var targetLever = Vector3.Transform(lever, desired);
        arm.TipTarget = handTargetWorld + targetLever;
        var targetLeverVelocity = arm.LastTipLever is { } last ? (targetLever - last) / dt : Vector3.Zero;
        arm.LastTipLever = targetLever;
        if (_tuning.BladeTipHz <= 0f || !arm.HasWrist)
        {
            return;
        }

        // 手首の筋は前腕と手（武器）の間の関節の筋なので、粘り（減衰）は前腕に対する相対の回りで見る（世界の回りで見ると、体ごと回った分まで止めようとして
        // 反作用が前腕から胴へ抜け、胴の回りを外から止める支えのように働いた。胴の震えを止めた体で、片手の刀の腕が長軸まわりに回り続け、両手の構えでは胴のひねりを
        // 戻す釣り合いに落ちた。2026-11-27）。目標の動く速さも前腕に対する分にする。
        var forearmSpin = _world.GetState(arm.GloveBody).AngularVelocity;
        var leverVelocity = Vector3.Cross(weapon.AngularVelocity - forearmSpin, leverWorld);
        var targetRelative = targetLeverVelocity - Vector3.Cross(forearmSpin, targetLever);
        var omega = 2f * MathF.PI * _tuning.BladeTipHz;
        var accel = (omega * omega * (targetLever - leverWorld)) + (2f * _tuning.BladeTipDampingRatio * omega * (targetRelative - leverVelocity));
        var length2 = MathF.Max(1e-4f, leverWorld.LengthSquared());
        var diagonal = _world.GetLocalInertiaDiagonal(held.Body);
        var aboutGrip = (0.5f * (diagonal.Y + diagonal.Z)) + (_world.GetMass(held.Body) * pivot.LengthSquared());
        var torque = Vector3.Cross(leverWorld, accel * (aboutGrip / length2));
        var budget = arm.WristTorqueBudget(_tuning) * Math.Max(0.01f, scale);
        if (torque.LengthSquared() > budget * budget)
        {
            torque *= budget / torque.Length();
        }

        _world.ApplyAngularImpulse(held.Body, torque * dt);
        _world.ApplyAngularImpulse(arm.GloveBody, -torque * dt);
    }

    /// <summary>
    /// 添える手の拳の目標（体フレームのローカル）。握る前は武器の上の握る所そのもの（そこへ手を伸ばし、届いたら握る）。握った後は、
    /// 利き手の指令から決まる握りの上の位置: 利き手の拳の目標 + 武器の向きの目標で回した「利き手の握り → 添える手の握り」。
    /// 利き手の指令に向きが無ければ、武器の今の向きで回す。
    /// </summary>
    private Vector3 SupportTarget(Arm arm, SupportGrip support, in FighterCommand command, BodyFrame frame)
    {
        var weapon = _world.GetState(support.Body);
        var gripWorld = weapon.Position + Vector3.Transform(arm.SocketOn(support.GripLocal, handle: true), weapon.Orientation); // 添える手の手首の点
        if (arm.SlideSpan is not null && !support.Reaching)
        {
            // 滑らせられる武器（棒）: 握っていても滑っていても、添える手の目標はその手自身の指令（握りの位置は手に付いてくる）。指令は柄を握る所なので、
            // 利き手と同じく柄から手首へのずれ（棒の今の向きで回す）を足す。
            return command.For(arm.Hand).TargetLocal + HandleToWrist(arm.SocketOn(Vector3.Zero, handle: true), support.Body, null, frame);
        }

        if (support.Socket is null)
        {
            if (Vector3.Distance(arm.GlovePosition(_world), gripWorld) <= _tuning.SupportGripReach)
            {
                arm.CloseSupport(_world, _tuning);
                arm.SetWristStrength(_world, _tuning, _arms[(int)support.Main].LastWristScale); // 今の腕の強さ（肉・意識）で
                var closedMain = _arms[(int)support.Main];
                if (closedMain.WristShare < 1f && closedMain.SlideSpan is null)
                {
                    // 片手で持っていた武器に添えて両手持ちになった（拾う・添える）: 利き手の手首のバネも両手の割合（1）へ戻る。
                    closedMain.WristShare = 1f;
                    closedMain.SetWristStrength(_world, _tuning, closedMain.LastWristScale);
                }
            }

            // 握りが腕の届かない所にあれば、腕の届く所まで握りへ手を伸ばす（2026-11-25、docs/plans/FORM_DECAY_STUDY.md §10。それまではその手の指令どおりに
            // 構えを保った: 切っ先を目標へ合わせる手首の力で刀が構えの向きに保たれると、添える所が肩から腕の長さの 2〜3 cm 先になり、構えの位置の手が
            // 添える所の 6 cm 手前で止まって握れなかった。伸ばせば 1 cm 以内まで来て握る）。
            var shoulder = arm.ShoulderPosition(_world, Parts.Chest);
            return frame.WorldToLocal(ArmIk.ClampReach(shoulder, gripWorld, arm.UpperLength + arm.LowerLength));
        }

        // 利き手の目標は、利き手の腕の届く所までに縮めてから使う（届かない所を両手で取り合わない）。
        var main = command.For(support.Main);
        var mainArm = _arms[(int)support.Main];
        var mainTarget = frame.WorldToLocal(ArmIk.ClampReach(mainArm.ShoulderPosition(_world, Parts.Chest), frame.LocalToWorld(main.TargetLocal), mainArm.UpperLength + mainArm.LowerLength));
        // 利き手の目標は柄を握る所。添える手の目標は、その所から添える手の手首の点（握る所 + 柄から手首へのずれ）まで。
        return mainTarget + HandleToWrist(arm.SocketOn(support.GripLocal, handle: true) - support.MainGrip, support.Body, main.Orientation, frame);
    }

    /// <summary>
    /// 武器のローカルのずれ <paramref name="offset"/> を、武器の向きの目標 <paramref name="orientation"/>（体フレーム。無ければ武器 <paramref name="body"/> の今の向き）で
    /// 回した体フレームのずれ。柄を握る所から手首の点までを、腕の目標へ足す。
    /// </summary>
    private Vector3 HandleToWrist(Vector3 offset, int body, Quaternion? orientation, BodyFrame frame) => orientation is { } q
        ? Vector3.Transform(offset, q)
        : frame.InverseRotate(Vector3.Transform(offset, _world.GetState(body).Orientation));

    /// <summary>
    /// 向きの指令が無いとき、利き手の手首が武器を保つ向き（体フレーム）: 手に置いた向きか、前腕に沿わせた向き（<see cref="Arm.HeldInFrame"/>）。
    /// 添える手も同じ武器の向きを目標にする（指令があるときに両手が同じ向きを追うのと同じ。別々の向きを持つと両手の手首が武器を取り合って震えた）。
    /// </summary>
    private Quaternion? MainHandRest(Hand main, BodyFrame frame)
    {
        var mainArm = _arms[(int)main];
        return mainArm.Held is { Socket: not null } && !mainArm.Severed && mainArm.FromAbove && !mainArm.Glove ? mainArm.HeldInFrame(_world, frame) : null;
    }

    /// <summary>
    /// 柄を握った手（握りが成立した利き手・添える手。滑らせる武器は除く）の、武器の向きの目標 <paramref name="orientation"/>（体フレーム）をワールドにしたもの。
    /// 腕の IK が、手首がこの向きをいちばん楽に持てる肘の向きを選ぶ（<see cref="Arm.GripWeapon"/>）。向きの目標が無ければ null（今までの肘の向き）。
    /// </summary>
    private static Quaternion? GripWeapon(Arm arm, BodyFrame frame, Quaternion? orientation)
    {
        var gripping = !arm.Glove && arm.FromAbove && (arm.Held is { Socket: not null } || arm.Support is { Socket: not null });
        return gripping && orientation is { } q ? Quaternion.Concatenate(q, Quaternion.CreateFromAxisAngle(Vector3.UnitY, frame.YawRadians)) : null;
    }

    /// <summary>
    /// 棒のように握りを滑らせられる武器（<see cref="Arm.SlideSpan"/>）で、手の位置の指令 <paramref name="command"/> に従う握りの管理（毎歩、腕の駆動の前）:
    /// 滑らせる指令（<see cref="HandCommand.Slide"/>）の手は握りを放し（棒に力を伝えない）、滑らせない指令に戻った手は、拳が棒の軸の
    /// <see cref="FighterTuning.SupportGripReach"/> 以内にあればそこを新しい握りにする。両手とも握っているときは、手の目標の距離と握りの間隔の
    /// 矛盾を、棒の中心に近い方の手を滑らせて詰める（<see cref="ResolveGripConflict"/>）。
    /// </summary>
    private void UpdateSlidingGrips(in FighterCommand command, BodyFrame frame, float dt)
    {
        foreach (var arm in _arms)
        {
            if (arm.SlideSpan is not { } span || arm.Severed || arm.WeaponBody is not { } body || arm.Support is { Reaching: true })
            {
                continue;
            }

            var slide = command.For(arm.Hand).Slide;
            if (slide)
            {
                arm.GripHome = null; // 手を滑らせる指令（VR の手など）が出たら、握る所はその指令が決める
            }

            if (arm.Gripping && slide)
            {
                arm.SlideOff(_world);
            }
            else if (!arm.Gripping && !slide)
            {
                TryRegrip(arm, body, span);
            }
        }

        var a = _arms[0];
        var b = _arms[1];
        if (a.SlideSpan is { } both && !a.Severed && !b.Severed && a.Gripping && b.Gripping && a.WeaponBody == b.WeaponBody)
        {
            if (SlideToHome(a, dt) | SlideToHome(b, dt)) // 両手を同じ歩に動かす（短絡しない）
            {
                return;
            }

            ResolveGripConflict(a, b, Vector3.Distance(frame.LocalToWorld(command.For(a.Hand).TargetLocal), frame.LocalToWorld(command.For(b.Hand).TargetLocal)), both, dt);
        }
    }

    /// <summary>
    /// 重心をはさんで持ち上げた長柄を、両手で握れたら、この手の握る所（<see cref="Arm.GripHome"/>: 右手なら後ろの端）まで滑らせる
    /// （速さは <see cref="FighterTuning.GripSlideSpeed"/> まで）。滑らせている間は true。
    /// </summary>
    private bool SlideToHome(Arm arm, float dt)
    {
        if (arm.GripHome is not { } home || arm.GripX is not { } x)
        {
            return false;
        }

        var step = _tuning.GripSlideSpeed * dt;
        var next = x + Math.Clamp(home - x, -step, step);
        arm.MoveGrip(_world, next);
        arm.GripHome = MathF.Abs(home - next) < 1e-4f ? null : home;
        return true;
    }

    /// <summary>
    /// 棒・長柄（<see cref="Arm.SlideSpan"/>）を持つ手が、感じている重さを支えるために先に出す力 [N]（ワールド）。滑る握りの手首は柄を立てるトルクを
    /// 出さないので、柄の傾きは 2 つの拳の偶力だけで支える: 重心のまわりで釣り合うよう、重さをてこの比で 2 つの手へ分ける（重心が両手より前なら、前の手が
    /// 重さより大きく持ち上げ、後ろの手が押し下げる）。バネの誤差で支えると、柄の先が重さで垂れたまま止まる（六尺棒で 0.4 m、ハルバードで 0.8 m）。
    /// 背負った重さを脚が先に足す（<see cref="CarriedLoad"/>）のと同じ。力は腕の筋の上限（<see cref="Arm.Drive"/>）の中で、超える重さは支えられない。
    /// </summary>
    private Vector3 HeldLoad(Arm arm)
    {
        if (arm.SlideSpan is null || arm.GripX is not { } x || arm.WeaponBody is not { } body)
        {
            return Vector3.Zero;
        }

        var weight = -_world.Gravity * _world.GetMass(body);
        var other = _arms[1 - (int)arm.Hand];
        return other.WeaponBody == body && other.GripX is { } ox && MathF.Abs(ox - x) >= 0.5f * _tuning.GripMinSpacing
            ? weight * (ox / (ox - x)) // 重心は武器のローカルの原点
            : weight;
    }

    /// <summary>滑っていた手が、拳が棒の軸の近く（範囲の中、もう一方の手から <see cref="FighterTuning.GripMinSpacing"/> 以上）に来たら、そこを握る。</summary>
    private void TryRegrip(Arm arm, int body, (float Min, float Max) span)
    {
        var weapon = _world.GetState(body);
        var axis = Vector3.Transform(Vector3.UnitX, weapon.Orientation);
        // 拳の点は手首（柄から峰の側へ GripHand.WristFromHandle ずれた所）なので、柄の上の握る所は手首からそのずれを戻した点で測る。
        var fist = arm.GlovePosition(_world) - Vector3.Transform(arm.SocketOn(Vector3.Zero, handle: true), weapon.Orientation);
        var x = Math.Clamp(Vector3.Dot(fist - weapon.Position, axis), span.Min, span.Max);
        if (Vector3.Distance(fist, weapon.Position + (axis * x)) > _tuning.SupportGripReach)
        {
            return;
        }

        var other = _arms[1 - (int)arm.Hand];
        if (other.Gripping && other.WeaponBody == body && other.GripX is { } ox && MathF.Abs(x - ox) < _tuning.GripMinSpacing)
        {
            return;
        }

        arm.GripAt(_world, x);
        arm.SetWristStrength(_world, _tuning, arm.LastWristScale);
    }

    /// <summary>
    /// 両手で握った棒の、手の目標の距離 <paramref name="commandedSpan"/> と握りの間隔の食い違いを、棒の中心に近い方の手の握りを軸に沿って
    /// 動かして詰める（端を握っている手は固定。速さは <see cref="FighterTuning.GripSlideSpeed"/> まで）。VR の 2 つのコントローラの距離は
    /// 一定でないので、握りの間隔に合わせると片方の拳が目標から引き離され続ける。握ったまま滑る近道（摩擦の上限から出した値ではない）。
    /// </summary>
    private void ResolveGripConflict(Arm a, Arm b, float commandedSpan, (float Min, float Max) span, float dt)
    {
        if (!float.IsFinite(commandedSpan) || a.GripX is not { } xa || b.GripX is not { } xb)
        {
            return;
        }

        var (anchor, mover) = MathF.Abs(xa) >= MathF.Abs(xb) ? (a, b) : (b, a);
        var xf = anchor.GripX!.Value;
        var xm = mover.GripX!.Value;
        var direction = xm > xf ? 1f : xm < xf ? -1f : (xf > 0f ? -1f : 1f);
        var wanted = xf + (direction * MathF.Max(commandedSpan, _tuning.GripMinSpacing));
        var step = _tuning.GripSlideSpeed * dt;
        var next = Math.Clamp(xm + Math.Clamp(wanted - xm, -step, step), span.Min, span.Max);
        if (next != xm && MathF.Abs(next - xf) >= _tuning.GripMinSpacing)
        {
            mover.MoveGrip(_world, next);
        }
    }

    /// <summary>
    /// 両手で握った棒・長柄（<see cref="Arm.SlideSpan"/>）を、柄の軸まわりに支えて回す手（2026-12-23、docs/BOJUTSU.md「柄の軸まわりの回り」）。
    /// 両手の間は手首の角度のサーボが無く、2 つの玉継手はどちらも柄の軸の上にあるので、軸まわりだけは何も支えていなかった（15 秒の試合で 13〜30 回転し、
    /// 薙刀の刃の向きがでたらめになった）。実物の手は柄を握り締め、摩擦で軸まわりのトルクを伝える。
    /// <list type="bullet">
    /// <item>大きさの上限: 握りの摩擦（<see cref="FighterTuning.GripRollFriction"/> × 指と掌の 2 つの面を押す握力 × 柄の半径 × 前腕の肉の残り）と、手首・前腕の筋が
    /// 出せるトルク（<see cref="Arm.WristTorqueBudget"/>）の小さい方。超えるトルクが掛かれば柄は手の中で滑って回る。</item>
    /// <item>目標: 武器の向きの指令の、軸まわりの分だけ（軸の向きは今まで通り 2 つの拳の偶力）。近づく速さは、握り込んだ手首のサーボと同じ緩み ω / 2ζ。
    /// 指令が無ければ、前腕に対して回さずに握っている。</item>
    /// <item>反作用は前腕へ返る（柄と前腕の間の拘束）。回した仕事はその腕の蓄えから払う。握りを滑らせている手は伝えない。</item>
    /// </list>
    /// </summary>
    private void DriveGripRolls(in FighterCommand command, BodyFrame frame, float scale, float dt)
    {
        foreach (var arm in _arms)
        {
            var other = _arms[1 - (int)arm.Hand];
            if (arm.SlideSpan is null || arm.Severed || arm.HasWrist || !arm.Gripping || !other.Gripping || arm.WeaponBody is not { } body || other.WeaponBody != body)
            {
                arm.RemoveGripRoll(_world);
                continue;
            }

            var weapon = _world.GetState(body);
            var axis = Vector3.Transform(Vector3.UnitX, weapon.Orientation);
            var forearmSpin = _world.GetState(arm.GloveBody).AngularVelocity;
            if (arm.GripRoll is { } motor && _world.HasConstraint(motor))
            {
                var turned = MathF.Abs(Vector3.Dot(weapon.AngularVelocity - forearmSpin, axis));
                SpendMuscleEnergy(arm.Region, _world.GetConstraintImpulseMagnitude(motor) * turned);
            }

            var main = arm.Support?.Main ?? arm.Hand; // 向きの指令は利き手の物（刀の添える手と同じ: 別々の向きを追うと両手が柄を取り合う）
            var speed = 0f;
            if (command.For(main).Orientation is { } local)
            {
                var desired = Quaternion.Concatenate(local, Quaternion.CreateFromAxisAngle(Vector3.UnitY, frame.YawRadians));
                var ahead = arm.LastRollTarget is { } last ? AxialError(last, desired) / dt : 0f; // 指令そのものが軸まわりに回る速さ
                var settle = 2f * MathF.PI * arm.WristHz(_tuning) / (2f * arm.WristDamping(_tuning));
                speed = Math.Clamp((settle * AxialError(weapon.Orientation, desired)) + ahead - Vector3.Dot(forearmSpin, axis), -_tuning.ArmMuscleSpeed, _tuning.ArmMuscleSpeed);
                arm.LastRollTarget = desired;
            }
            else
            {
                arm.LastRollTarget = null;
            }

            var strength = Math.Max(0.01f, scale * VigorOf(arm.Region) * ArmStrength(arm.Hand));
            var friction = _tuning.GripRollFriction * 2f * _tuning.GripSqueezeForce * arm.GripRadius;
            arm.HoldGripRoll(_world, body, speed, MathF.Min(friction, arm.WristTorqueBudget(_tuning)) * strength);
        }
    }

    /// <summary>
    /// 向き <paramref name="actual"/> から <paramref name="desired"/> への差のうち、武器の軸（ローカル X）まわりの分 [rad]（右ねじの向きが正）。軸の向きが大きく
    /// 違うほど「軸まわりの差」は決まらなくなる（逆向きでは不定）ので、軸の向きが合っている割合 cos²(軸のずれ / 2) を掛けて連続に消す。
    /// </summary>
    internal static float AxialError(Quaternion actual, Quaternion desired)
    {
        var q = Quaternion.Concatenate(desired, Quaternion.Conjugate(actual)); // 柄のローカルで見た差
        var roll = 2f * MathF.Atan2(q.X, q.W);
        roll = roll > MathF.PI ? roll - (2f * MathF.PI) : roll < -MathF.PI ? roll + (2f * MathF.PI) : roll;
        return roll * ((q.X * q.X) + (q.W * q.W));
    }

    /// <summary>
    /// 滑らせられる武器の手首の筋肉: 両手とも握っているときは外す（棒は 2 つの拳の位置のバネの偶力だけで回る）、片手だけ握っているときは
    /// その手に付ける（向きの目標はその手の指令。無ければ握った瞬間の向き）。両手持ちの武器を片手で持つので、バネは
    /// <see cref="FighterTuning.OneHandWristShare"/>（添えに行っている最中を除く）。滑っている手には付けない。
    /// </summary>
    private void EnsureSlideWrists()
    {
        foreach (var arm in _arms)
        {
            if (arm.SlideSpan is null || arm.Severed || arm.WeaponBody is null)
            {
                continue;
            }

            var other = _arms[1 - (int)arm.Hand];
            var both = arm.Gripping && other.Gripping && other.WeaponBody == arm.WeaponBody;
            if (arm.Gripping && !both)
            {
                arm.AddWrist(_world, _tuning);
                var twoHanded = arm.Support is not null || other.Support is not null;
                arm.WristShare = twoHanded && other.Support is not { Reaching: true } ? _tuning.OneHandWristShare : 1f;
                arm.SetWristStrength(_world, _tuning, arm.LastWristScale);
            }
            else if (arm.HasWrist)
            {
                arm.RemoveWrist(_world);
            }
        }
    }
}
