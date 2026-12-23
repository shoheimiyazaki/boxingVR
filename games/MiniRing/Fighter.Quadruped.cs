using MiniRing.Body;
using System.Numerics;
using Aigis.Physics;

namespace MiniRing;

public sealed partial class Fighter
{
    private readonly record struct CoxaRig(int Body, int Servo, int Hinge);
    private readonly record struct Coxae(CoxaRig Left, CoxaRig Right);

    /// <summary>前の対と同じ寸法で足した脚の 1 対（後ろの対・足した中の対）: 腿・すね・かかと側の足・つま先と、骨盤とのあいだの基節。</summary>
    private sealed record PairRig(HumanoidRagdoll.Parts Parts, HumanoidRagdoll.JointGroup[] Joints, ToeParts Toes, Coxae Coxae)
    {
        public int[] Limbs => [Parts.LeftThigh, Parts.RightThigh, Parts.LeftShin, Parts.RightShin,
            Parts.LeftFoot, Parts.RightFoot, Toes.AigisLeft, Toes.AigisRight];
        public int[] LimbsPlusX => [Parts.RightThigh, Parts.RightShin, Parts.RightFoot, Toes.AigisRight];
    }

    /// <summary>前の対に足した脚の対のすべて（<paramref name="Pairs"/>[0] が後ろの対、続いて足した中の対を後ろから前へ）と、前の対の基節。</summary>
    private sealed record RearRig(PairRig[] Pairs, Coxae ForeCoxae)
    {
        public PairRig Hind => Pairs[0];

        // 四足（足した対が無い体）の並びは変えない: 後ろの対の脚・前の基節・後ろの基節、続けて足した対ごとの脚・基節。
        public int[] Bodies => [.. Hind.Limbs, ForeCoxae.Left.Body, ForeCoxae.Right.Body, Hind.Coxae.Left.Body, Hind.Coxae.Right.Body,
            .. Pairs.Skip(1).SelectMany(p => p.Limbs.Append(p.Coxae.Left.Body).Append(p.Coxae.Right.Body))];
        public int[] PlusX => [.. Hind.LimbsPlusX, ForeCoxae.Right.Body, Hind.Coxae.Right.Body,
            .. Pairs.Skip(1).SelectMany(p => p.LimbsPlusX.Append(p.Coxae.Right.Body))];
        public HumanoidRagdoll.JointGroup[] Joints => [.. Pairs.SelectMany(p => p.Joints)];
    }

    // The small coxa takes the weight of the thorax. Its anchor springs must be firmer than the angular drives.
    private const float CoxaAnchorHz = 45f;
    private const float ThoraxWeldHz = 35f;

    private readonly Leg[] _rearLegs;
    private readonly Footwork? _rearFootwork;

    /// <summary>
    /// 基節のある脚の体（四足・六足・八足）の足の運び。全部の脚の足の置き方はこれが決める（人の <see cref="Footwork"/> の代わり。
    /// <c>_footwork</c>・<c>_rearFootwork</c> は作ったまま、この体では計画に使わない）。
    /// </summary>
    private readonly CpgGait? _cpg;

    /// <summary>多足の脚の数（前の 2 本・後ろの 2 本と足した対）。多足の体でなければ 0。観測の道具が読むだけ。</summary>
    public int CpgLegCount => _cpg?.Count ?? 0;

    /// <summary>多足の足の運び（調べもの・テスト用。多足の体でなければ null）。</summary>
    internal CpgGait? Cpg => _cpg;

    /// <summary>足の運びの番号（<see cref="CpgGait"/> の脚の番号。前の 2 本、後ろの対、足した対）の脚のつま先の剛体（調べもの・テスト用）。</summary>
    internal int LegToeBody(int index) => StanceLeg(index).Leg.Toe;

    /// <summary>脚 <paramref name="index"/> のかかと側の足とすねの剛体（調べもの用）。</summary>
    internal (int Heel, int Shin, int Thigh, Quaternion ThighTarget, Quaternion ShinTarget) LegLowerBodies(int index)
    {
        var leg = StanceLeg(index).Leg;
        return (leg.Heel, leg.Shin, leg.Thigh, leg.BendTarget.Thigh, leg.BendTarget.Shin);
    }

    /// <summary>足の運びの番号の脚の、IK が足首の目標まで届いていない度合い（1 を超えると届かない）と、股の高さ（調べもの・テスト用）。</summary>
    internal (float Reach, float HipY, bool Swinging, Vector3 Error, float AnkleAngle, float HeelY, float Drive) LegDiagnostics(int index)
    {
        var (leg, pose) = StanceLeg(index);
        return (leg.ReachRatio, LegPivot(leg, _world.GetState(Parts.Pelvis)).Y, pose.Swinging, leg.LastError, leg.AnkleTarget,
            _world.GetState(leg.Heel).Position.Y, leg.DriveForce.Y);
    }

    private CpgGait? CreateCpgGait(FighterTuning tuning)
    {
        if (_rearLegs.Length == 0)
        {
            return null;
        }

        var legs = AllLegs().ToArray();
        var length = LegIk.MaxLength(_legParts[0].ThighToKnee, _legParts[0].ShinLength);
        var outward = tuning.Cpg.HomeOutwardFraction * length;
        var splay = tuning.Cpg.HomeSplayFraction * length;
        var farthest = MathF.Max(1e-3f, legs.Max(leg => MathF.Abs(leg.PivotOnPelvis.Z)));
        // 足の置き場所の基準は、脚の付け根の真下から外へ開いた所。前の脚は前へ、後ろの脚は後ろへも開く（虫の脚の放射状の構え。脚の順は StanceLeg の番号: 前の 2 本、後ろの対、足した対）。
        var home = legs.Select(leg => new Vector2(leg.PivotOnPelvis.X + ((leg.AigisLeft ? -1f : 1f) * outward),
            leg.PivotOnPelvis.Z + (splay * leg.PivotOnPelvis.Z / farthest))).ToArray();
        return new CpgGait(tuning.Cpg, home);
    }

    /// <summary>
    /// 移動の指令 1 が求める速さ [m/s]。二足は <see cref="FighterTuning.WalkSpeed"/>（構えのすり足）。基節のある脚（四足・多足）は、脚の長さの振り子の速さ √(g L) に
    /// <see cref="CpgGaitTuning.RunFroude"/> を掛けた値 × 残っている脚の割合（脚を失うほど、床を押す回数が減って遅い）。
    /// 脚が無くなっても人のすり足の速さは下回らない（腕で床を引いて這う: <see cref="StrideSpeedRatio"/> が残りの長さの分だけ落とす。0 で割ることも無い）。
    /// </summary>
    internal float WalkSpeed => _cpg is null ? _tuning.WalkSpeed : MathF.Max(_tuning.WalkSpeed, RunSpeed * AttachedLegShare);

    private float RunSpeed => _tuning.Cpg.RunFroude * MathF.Sqrt(-_world.Gravity.Y * LegIk.MaxLength(_legParts[0].ThighToKnee, _legParts[0].ShinLength));

    /// <summary>向きを変える角速度の上限 [rad/s]。基節のある脚は脚の長さの振り子の速さに比例（<see cref="CpgGaitTuning.TurnFroude"/>）。</summary>
    private float TurnSpeed => _cpg is null ? _tuning.TurnSpeedRadians
        : _tuning.Cpg.TurnFroude * MathF.Sqrt(-_world.Gravity.Y / LegIk.MaxLength(_legParts[0].ThighToKnee, _legParts[0].ShinLength));

    private float AttachedLegShare
    {
        get
        {
            var attached = 0;
            for (var i = 0; i < LegCount; i++)
            {
                attached += _detached.Contains(LegAt(i).Heel) ? 0 : 1;
            }

            return attached / (float)LegCount;
        }
    }

    /// <summary>足の下の床の高さ [m、ワールド]（最後に床に着いていた歩の値。まだ着いていなければ null）。床を突かずに鎌を振るための、自分の足が感じる高さ（<see cref="FighterSense.SelfFloor"/>）。</summary>
    internal float? FloorY { get; private set; }

    /// <summary>足の運びが受け持っている走りの速さ [m/s、水平、ワールド]: 移動の指令の速さを、床の摩擦で出せる加速度（<see cref="CpgGaitTuning.MaxMoveAccel"/>）の範囲で追う。</summary>
    private Vector2 _runVelocity;

    /// <summary>走りの速さ <see cref="_runVelocity"/> を、指令の速さ <paramref name="wanted"/> へ 1 歩分進める。</summary>
    private void TrackRun(Vector3 wanted, float dt)
    {
        var change = new Vector2(wanted.X, wanted.Z) - _runVelocity;
        var limit = _tuning.Cpg.MaxMoveAccel * dt;
        _runVelocity += change.Length() > limit ? change * (limit / change.Length()) : change;
    }

    /// <summary>
    /// 体の速さ <paramref name="velocity"/> のうち、足の運びが受け持っていない分（押された・打たれた・行き過ぎた）。釣り合いの捕捉点（<see cref="BalanceOf"/>）はこの分で見る:
    /// 走る虫は、走りの速さで重心が今の足の外へ出ていくのを、次々に着く足で受け止め続ける（止まれるかどうかではない）。走りの速さまで倒れかけと数えると、体を起こす力が
    /// 走る間ずっと切れて、1 秒で前へ転がった（2026-12-24）。人の体（足が着いてから体を運ぶ）は今まで通り全部を数える。
    /// </summary>
    private Vector2 UnplannedVelocity(Vector2 velocity)
    {
        var planned = _runVelocity.Length();
        if (_cpg is null || planned < 1e-4f)
        {
            return velocity;
        }

        var direction = _runVelocity / planned;
        return velocity - (direction * Math.Clamp(Vector2.Dot(velocity, direction), 0f, planned));
    }

    /// <summary>
    /// 部位 <paramref name="part"/> が、歩いて床に着く所か（床に落ちた衝撃として数えない）: 足とつま先。基節のある脚は細い足（跗節）がすねの延長で、
    /// すねの先も一緒に床へ着くので、立っている間はすねも含む（すねを落下と数えて、走り回るだけですねが削れて切れていた、2026-12-24）。
    /// </summary>
    internal bool StepsOn(int part) => KindOf(part) is BodyPartKind.Foot or BodyPartKind.Toe
        || (_cpg is not null && State == FighterState.Standing && KindOf(part) == BodyPartKind.Shin);

    /// <summary>股のサーボの固有振動数 [Hz]（基節のある脚は、親が軽いので高い: <see cref="CpgGaitTuning.HipServoHz"/>）。</summary>
    private float HipServoFrequency => _cpg is null ? _tuning.LegServoHz : _tuning.Cpg.HipServoHz;

    /// <summary>膝・足首・つま先のサーボの固有振動数 [Hz]（基節のある脚は <see cref="CpgGaitTuning.LegServoHz"/>）。</summary>
    private float LegServoFrequency => _cpg is null ? _tuning.LegServoHz : _tuning.Cpg.LegServoHz;

    /// <summary>
    /// 基節のある脚が曲がる面の向き: 付け根から足へ向かう水平の向き（虫の脚: 基節が前後へ回り、腿とすねは付け根と足を通る縦の面の中で曲がる。膝は上・外へ出る）。
    /// 足が付け根の真下に来たときに向きが飛ばないよう、体の外への向きを少し混ぜる。
    /// </summary>
    private Vector3 LegPlane(Leg leg, Vector3 pivot, Vector3 foot)
    {
        var outward = Frame.Rotate(leg.AigisLeft ? -Vector3.UnitX : Vector3.UnitX);
        var length = LegIk.MaxLength(leg.ThighToKnee, leg.ShinLength);
        var toFoot = new Vector3(foot.X - pivot.X, 0f, foot.Z - pivot.Z) + (outward * (0.1f * length));
        return toFoot.LengthSquared() > 1e-8f ? Vector3.Normalize(toFoot) : outward;
    }

    /// <summary>足首から足先までの長さ（虫の跗節）。</summary>
    private static float TarsusLength(Leg leg) => leg.AnkleOnHeel.Y - leg.BallOnHeel.Y;

    /// <summary>
    /// 基節のある脚の IK: 跗節（足首から先）をすねのまっすぐな延長とし、腿と「すね＋跗節」の 2 本で足先を目標へ届かせる。体重は脚の軸に沿って床へ抜けるので、
    /// 軽い足首に体重のモーメントが掛からない（足を床に垂直に立てると、足首が折れて足先が横倒しになった）。脚の曲がる面は <see cref="LegPlane"/>。
    /// </summary>
    /// <returns>腿の回転（骨盤に対する）・膝の角度・届き・足首の目標（ワールド）・すねと跗節の向き（ワールド）。</returns>
    private (Quaternion Thigh, float Knee, float Reach, Vector3 Ankle, Quaternion Shin) SolveInsectLeg(Leg leg, Vector3 pivot, FootPose pose, float groundY, Quaternion pelvis)
    {
        var tip = new Vector3(pose.Ball.X, groundY + pose.Ball.Y + 0.00282f, pose.Ball.Z);
        var inverse = Quaternion.Conjugate(pelvis);
        var tarsus = TarsusLength(leg);
        var (thigh, knee, reach) = LegIk.Solve(Vector3.Transform(tip - pivot, inverse), leg.ThighToKnee, leg.ShinLength + tarsus,
            Vector3.Transform(LegPlane(leg, pivot, tip) + Vector3.UnitY, inverse));
        var shin = Quaternion.Concatenate(Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitX, knee), thigh), pelvis);
        return (thigh, knee, reach, tip + Vector3.Transform(Vector3.UnitY * tarsus, shin), shin);
    }

    /// <summary>
    /// 足の運びの無い間（倒れている・起き上がる・足が床を離れた）の、基節のある脚の目標: 全部の足を今の体の下の定位置（<see cref="CpgGait.HomeOf"/>）へ置き、
    /// 歩く間と同じ <see cref="SolveInsectLeg"/> で曲げる。腰が上がるにつれて同じ足の置き方のまま脚が伸びる。人の歩行の形（<see cref="ApplyGait"/>）は前の 2 本だけを
    /// 真下へ伸ばし、残りの脚は倒れる前の角度のままだったので、大型は腰が立つ高さの 8 割で止まって起き上がれなかった（2026-12-24、InsectGaitProbe.Rising）。
    /// </summary>
    private void GatherInsectLegs(CpgGait cpg, float groundY)
    {
        var pelvis = _world.GetState(Parts.Pelvis);
        // 腰を押し上げる脚: 今の腰より RiseLead だけ高い腰から解いて、足を床へ押し付ける（今の高さから解くと足先が床から数 cm 浮いたまま釣り合い、
        // 足が床に着いていないので腰を上げる上限 RiseCap も上がらなかった）。
        var push = Math.Clamp((groundY + StandTargetHeight) - pelvis.Position.Y, 0f, RiseLead * StandTargetHeight) * ControlScale;
        for (var i = 0; i < LegCount; i++)
        {
            var leg = LegAt(i);
            if (_detached.Contains(leg.Thigh) || !_world.HasConstraint(leg.HipServo))
            {
                continue;
            }

            var home = cpg.HomeOf(i, new Vector2(pelvis.Position.X, pelvis.Position.Z), _facingYaw);
            var bend = SolveInsectLeg(leg, LegPivot(leg, pelvis, Vector3.UnitY * push), new FootPose(new Vector3(home.X, 0f, home.Y), _facingYaw, 0f, false), groundY, pelvis.Orientation);
            SetLegHipTarget(leg, pelvis, bend.Thigh);
            SetTwistTarget(leg.KneeServo, bend.Knee);
            SetTwistTarget(leg.AnkleServo, 0f);
            SetTwistTarget(leg.ToeServo, 0f);
        }
    }

    /// <summary>
    /// 生成の直後に、脚を虫の構え（足は <see cref="CpgGait"/> の置き場所の基準・腰は体の記述の <see cref="BodyPlan.StanceHeight"/> の高さ）へ置き直し、足が床にある高さまで
    /// 体を下げる。立つ高さ（<c>_standHeight</c>）はこの構えの高さ。人（基節の無い体）と、関節トルクだけで立つ層の体（脚を真っ直ぐ下ろした形から立つ。凍結中）は何もしない。
    /// </summary>
    private void SprawlLegs()
    {
        if (_cpg is not { } cpg || _tuning.Locomotion is not null)
        {
            return;
        }

        var pelvis = _world.GetState(Parts.Pelvis);
        var straight = _standHeight;
        var height = straight * Build.Plan.StanceHeight;
        var ground = pelvis.Position.Y - height;
        for (var i = 0; i < LegCount; i++)
        {
            var leg = LegAt(i);
            var pivot = LegPivot(leg, pelvis);
            var home = cpg.HomeOf(i, new Vector2(pelvis.Position.X, pelvis.Position.Z), _facingYaw);
            var pose = new FootPose(new Vector3(home.X, 0f, home.Y), _facingYaw, 0f, false);
            var (thigh, _, _, ankle, shinTurn) = SolveInsectLeg(leg, pivot, pose, ground, pelvis.Orientation);
            var foot = shinTurn;
            var thighTurn = Quaternion.Concatenate(thigh, pelvis.Orientation);
            var kneeAt = pivot + Vector3.Transform(leg.ThighToKnee, thighTurn);
            var shin = _world.GetState(leg.Shin);
            var heel = _world.GetState(leg.Heel);
            var toe = _world.GetState(leg.Toe);
            var kneeOnShin = Vector3.Transform(pivot + Vector3.Transform(leg.ThighToKnee, pelvis.Orientation) - shin.Position, Quaternion.Conjugate(shin.Orientation));
            var toeOnHeel = Vector3.Transform(toe.Position - heel.Position, Quaternion.Conjugate(heel.Orientation));
            var heelAt = ankle - Vector3.Transform(leg.AnkleOnHeel, foot);
            _world.SetDynamicPose(leg.Thigh, kneeAt - Vector3.Transform(leg.KneeOnThigh, thighTurn), thighTurn);
            _world.SetDynamicPose(leg.Shin, kneeAt - Vector3.Transform(kneeOnShin, shinTurn), shinTurn);
            _world.SetDynamicPose(leg.Heel, heelAt, foot);
            _world.SetDynamicPose(leg.Toe, heelAt + Vector3.Transform(toeOnHeel, foot), foot);
        }

        ShiftBody(new Vector3(0f, height - straight, 0f));
        _standHeight = height;
    }

    /// <summary>
    /// 基節のある脚の膝と足首の継ぎ目: 走る脚は 1 秒に 3 回、体重と脚の遠心の力を受けるので、位置の拘束を基節と同じ固さにする（既定の固さでは継ぎ目が開く）。
    /// 足首（跗節の根元）は、すねの延長としてほぼまっすぐに保つ（人の足首の可動域 40° は使わない）。
    /// </summary>
    private static HumanoidRagdoll.JointGroup FirmLegJoint(PhysicsWorld world, FighterTuning tuning, HumanoidRagdoll.JointGroup joint)
    {
        var ankle = joint.Joint is HumanoidRagdoll.RagdollJoint.LeftAnkle or HumanoidRagdoll.RagdollJoint.RightAnkle;
        if (tuning.Locomotion is not null || (!ankle && joint.Joint is not (HumanoidRagdoll.RagdollJoint.LeftKnee or HumanoidRagdoll.RagdollJoint.RightKnee)))
        {
            return joint;
        }

        world.SetJointSpring(joint.PrimaryConstraintId, tuning.Cpg.ChainHz, dampingRatio: 1f);
        if (!ankle)
        {
            return joint;
        }

        const float bend = 10f * MathF.PI / 180f;
        var ids = joint.AllConstraintIds.ToArray(); // 位置の拘束・振れの止め・ねじりの止め・抵抗（AnkleGroup）
        world.RemoveConstraint(ids[1], forget: true);
        world.RemoveConstraint(ids[2], forget: true);
        ids[1] = world.AddSwingLimit(joint.ParentPart, joint.ChildPart, Vector3.UnitY, Vector3.UnitY, bend, frequency: tuning.Cpg.ChainHz, dampingRatio: 1f);
        ids[2] = world.AddTwistLimit(joint.ParentPart, joint.ChildPart, HumanoidRagdoll.YAxisTwistBasis, HumanoidRagdoll.YAxisTwistBasis, -bend, bend, frequency: tuning.Cpg.ChainHz, dampingRatio: 1f);
        return joint with { TorqueConstraintId = ids[1], AllConstraintIds = ids };
    }

    /// <summary>
    /// 基節のある脚の股の可動域: 虫の脚は体の横へ張り出すので、腿は水平より上まで上がり、曲がる面は前から後ろまで回る
    /// （人の股のねじり ±40° では、膝を体の外へ向けた脚が可動域の端に当たって、足の裏が床に着かなかった）。
    /// </summary>
    private static HumanoidRagdoll.JointGroup OpenHip(PhysicsWorld world, HumanoidRagdoll.JointGroup hip)
    {
        const float swing = 130f * MathF.PI / 180f;
        const float twist = 160f * MathF.PI / 180f;
        // 並びは BallGroup: 位置の拘束・振れの止め・ねじりの止め・抵抗。
        var ids = hip.AllConstraintIds.ToArray();
        world.RemoveConstraint(ids[1], forget: true);
        world.RemoveConstraint(ids[2], forget: true);
        ids[1] = world.AddSwingLimit(hip.ParentPart, hip.ChildPart, Vector3.UnitY, Vector3.UnitY, swing);
        ids[2] = world.AddTwistLimit(hip.ParentPart, hip.ChildPart, HumanoidRagdoll.YAxisTwistBasis, HumanoidRagdoll.YAxisTwistBasis, -twist, twist);
        return hip with { TorqueConstraintId = ids[1], AllConstraintIds = ids };
    }

    /// <summary>後ろ脚の本数（四足の体だけ 2、人は 0）。観測の道具（motioncard の記録）が読むだけで、試合の計算には使わない。</summary>
    public int RearLegCount => _rearLegs.Length;

    /// <summary>後ろ脚の腿・すね・かかと・つま先の剛体（観測だけ）。<paramref name="leg"/> は前の脚と同じ側の番号（0 = <see cref="ToeId"/>(0) と同じ側）。</summary>
    public (int Thigh, int Shin, int Heel, int Toe) RearLegBodies(int leg)
    {
        var rear = _rearLegs.First(r => r.AigisLeft == _legParts[leg].AigisLeft);
        return (rear.Thigh, rear.Shin, rear.Heel, rear.Toe);
    }

    /// <summary>
    /// 足の番号の脚。0・1 は前の対（<see cref="Footwork.Lead"/> / <see cref="Footwork.Rear"/>）、2 以降は後ろの対と足した対（四足・多足）。
    /// 脚が 2 本の体では <c>_legParts[foot]</c> と同じ（足の番号を取る部品が、脚の数に依らず同じ口を通る）。
    /// </summary>
    private Leg LegAt(int foot) => foot < _legParts.Length ? _legParts[foot] : _rearLegs[foot - _legParts.Length];

    /// <summary>脚の数（前の対 + 後ろの対 + 足した対）。足の番号は 0 から <c>LegCount - 1</c>。</summary>
    internal int LegCount => _legParts.Length + _rearLegs.Length;

    private IEnumerable<Leg> AllLegs()
    {
        foreach (var leg in _legParts)
        {
            yield return leg;
        }
        foreach (var leg in _rearLegs)
        {
            yield return leg;
        }
    }

    private (Leg Leg, FootPose Pose) StanceLeg(int index) => _cpg is { } cpg
        ? (index < _legParts.Length ? _legParts[index] : _rearLegs[index - _legParts.Length], cpg.Pose(index))
        : index < _legParts.Length
            ? (_legParts[index], _footwork.Pose(index))
            : (_rearLegs[index - _legParts.Length], _rearFootwork!.Pose(index - _legParts.Length));

    private IEnumerable<(Leg Leg, FootPose Pose)> StanceLegs()
    {
        if (_cpg is not null)
        {
            for (var i = 0; i < _legParts.Length + _rearLegs.Length; i++)
            {
                yield return StanceLeg(i);
            }

            yield break;
        }

        for (var i = 0; i < _legParts.Length; i++)
        {
            yield return (_legParts[i], _footwork.Pose(i));
        }
        if (_rearFootwork is { } rear)
        {
            for (var i = 0; i < _rearLegs.Length; i++)
            {
                yield return (_rearLegs[i], rear.Pose(i));
            }
        }
    }

    /// <summary>
    /// 多足の足の運びを 1 ステップ進める。蹴っている脚・千切れた脚・関節の無い脚は使えない（足はそこに留まり、残りの脚で歩く）。
    /// 足の置き場所の基準は体の骨盤、倒れかけの判断は全身の重心の速度から。
    /// </summary>
    private void UpdateCpgGait(in FootworkInput input, float dt)
    {
        var cpg = _cpg!;
        for (var i = 0; i < cpg.Count; i++)
        {
            var leg = i < _legParts.Length ? _legParts[i] : _rearLegs[i - _legParts.Length];
            cpg.SetAvailable(i, leg.Command is null && !_detached.Contains(leg.Heel) && _world.HasConstraint(leg.HipServo));
        }

        cpg.Update(new CpgInput(input.FacingYaw, input.Body, input.ComVelocity ?? input.BodyVelocity, input.Intent, input.Omega, input.LegLength), dt);
        for (var i = 0; i < cpg.Count; i++)
        {
            if (cpg.JustLanded(i) && StanceLeg(i).Leg is var leg && !_detached.Contains(leg.Heel))
            {
                cpg.Settle(i, BallOnGround(leg));
            }
        }
    }

    /// <summary>多足: 今の足の位置で、足の運びを置き直す（<see cref="ResetFootwork"/>）。</summary>
    private void ResetCpgGait(Func<Leg, Vector2> ballOnGround)
    {
        var feet = new Vector2[_legParts.Length + _rearLegs.Length];
        for (var i = 0; i < feet.Length; i++)
        {
            feet[i] = ballOnGround(StanceLeg(i).Leg);
        }

        _cpg!.Reset(feet);
    }

    /// <summary>支えの領域へ足す、踏み出している足の着地点（二足・四足は 1 本、多足は宙に出ている全部）。</summary>
    private void AddLandingSupports(SupportPolygon polygon)
    {
        if (_cpg is { } cpg)
        {
            for (var i = 0; i < cpg.Count; i++)
            {
                if (cpg.Landing(i) is { } ball)
                {
                    polygon.Add(ball);
                }
            }

            return;
        }

        if (LandingFoot is { } landing)
        {
            AddLandingSupport(polygon, landing);
        }
    }

    private BodyPartKind? RearKindOf(int part)
    {
        foreach (var leg in _rearLegs)
        {
            if (part == leg.Coxa)
            {
                return BodyPartKind.Coxa;
            }
            if (part == leg.Thigh)
            {
                return BodyPartKind.Thigh;
            }
            if (part == leg.Shin)
            {
                return BodyPartKind.Shin;
            }
            if (part == leg.Heel)
            {
                return BodyPartKind.Foot;
            }
            if (part == leg.Toe)
            {
                return BodyPartKind.Toe;
            }
        }

        return null;
    }

    private static void JoinThorax(PhysicsWorld world, HumanoidRagdoll.Parts parts, Span<HumanoidRagdoll.JointGroup> joints, Vector3 advance)
    {
        foreach (var id in (int[])[parts.Chest, parts.Head, parts.LeftUpperArm, parts.RightUpperArm, parts.LeftForearm, parts.RightForearm])
        {
            var state = world.GetState(id);
            world.SetDynamicPose(id, state.Position + advance, state.Orientation);
        }

        for (var i = 0; i < joints.Length; i++)
        {
            var spine = joints[i];
            if (spine.Joint != HumanoidRagdoll.RagdollJoint.Spine)
            {
                continue;
            }

            foreach (var id in spine.AllConstraintIds)
            {
                world.RemoveConstraint(id, forget: true);
            }

            var weld = world.AddWeld(parts.Pelvis, parts.Chest, frequency: ThoraxWeldHz);
            joints[i] = spine with { PrimaryConstraintId = weld, TorqueConstraintId = weld, AllConstraintIds = [weld] };
            return;
        }
        throw new InvalidOperationException("Quadruped thorax requires the original spine joint.");
    }

    // The femur through the tip reuse the original leg controller. The coxa adds a lateral pivot.
    private static RearRig AddRearRig(PhysicsWorld world, FighterTuning tuning, string name, HumanoidRagdoll.Parts parts,
        HumanoidRagdoll.HalfExtents half, ToeParts frontToes, ref IReadOnlyList<HumanoidRagdoll.JointGroup> joints)
    {
        var spread = Vector3.UnitZ * (half.Pelvis.Z * 0.76f);
        var frontJoints = joints.ToArray();
        JoinThorax(world, parts, frontJoints, spread);
        var coxaJoints = new List<HumanoidRagdoll.JointGroup>();
        var rearJoints = new List<HumanoidRagdoll.JointGroup>();
        var coxaHalf = tuning.CoxaHalf;
        var coxaMass = tuning.CoxaMass;
        var pelvis = world.GetState(parts.Pelvis).Position;

        CoxaRig AddCoxa(string label, HumanoidRagdoll.RagdollJoint kind, Vector3 outer, float side)
        {
            var center = outer - (coxaHalf.X * side * Vector3.UnitX);
            var inner = center - (coxaHalf.X * side * Vector3.UnitX);
            var id = world.AddDynamicBox(center, coxaHalf, coxaMass);
            world.SetName(id, name + "." + label + "_coxa");
            var hinge = world.AddHinge(parts.Pelvis, id, inner - pelvis, inner - center, Vector3.UnitZ, Vector3.UnitZ, CoxaAnchorHz);
            var limit = world.AddTwistLimit(parts.Pelvis, id, Quaternion.Identity, Quaternion.Identity, -0.30f, 0.30f, tuning.ToeStopHz);
            var spring = world.AddTwistServo(parts.Pelvis, id, Quaternion.Identity, Quaternion.Identity, 0f,
                tuning.LegServoHz, 1f, 11.92f, 0f, tuning.HipMaxTorque * tuning.TorqueScale);
            coxaJoints.Add(new HumanoidRagdoll.JointGroup(kind, parts.Pelvis, id, hinge, limit, [hinge, limit, spring], false));
            return new CoxaRig(id, spring, hinge);
        }

        int Copy(int source, Vector3 size, string label, Vector3 translation, string tag = "hind")
        {
            var state = world.GetState(source);
            var id = world.AddDynamicBox(state.Position + translation, size, world.GetMass(source));
            world.SetName(id, name + "." + tag + "_" + label);
            return id;
        }

        // 足す中の対の前後の位置（骨盤の中心から。後ろの対 −spread と前の対 +spread のあいだを等間隔に割る）。後ろから前へ。
        var extraPairs = tuning.Build.ExtraLegPairs;
        var middleZ = Enumerable.Range(1, extraPairs)
            .Select(m => spread * (-1f + (2f * m / (extraPairs + 1)))).ToArray();

        (int Thigh, int Shin, int Heel, CoxaRig ForeCoxa, CoxaRig HindCoxa, List<(int Thigh, int Shin, int Heel, CoxaRig Coxa, List<HumanoidRagdoll.JointGroup> Joints)> Middle) CopyLeg(bool left)
        {
            var side = left ? "l_" : "r_";
            var sign = left ? -1f : 1f;
            var lateral = sign * 2f * coxaHalf.X * Vector3.UnitX;
            var front = left ? new[] { parts.LeftThigh, parts.LeftShin, parts.LeftFoot, frontToes.AigisLeft }
                : new[] { parts.RightThigh, parts.RightShin, parts.RightFoot, frontToes.AigisRight };
            var rear = new[] { Copy(front[0], half.Thigh, side + "thigh", lateral - spread), Copy(front[1], half.Shin, side + "shin", lateral - spread),
                Copy(front[2], half.Foot, side + "foot", lateral - spread) };

            // 足す中の対は、前の脚の関節（股・膝・足首）と同じ位置・向きでつなぐ。前の股の関節は後で基節へつなぎ直すので、先に読んでおく（読むだけ）。
            var source = new (HumanoidRagdoll.JointGroup Joint, Vector3 Anchor, Vector3 Parent, Vector3 Child)[extraPairs > 0 ? 3 : 0];
            for (var i = 0; i < source.Length; i++)
            {
                var joint = frontJoints[Array.FindIndex(frontJoints, j => j.ChildPart == front[i])];
                source[i] = (joint, world.GetJointAnchors(joint.PrimaryConstraintId)?.AnchorA
                    ?? throw new InvalidOperationException($"Missing leg anchor for {joint.Joint}."),
                    world.GetState(joint.ParentPart).Position, world.GetState(joint.ChildPart).Position);
            }

            CoxaRig foreCoxa = default;
            CoxaRig hindCoxa = default;
            for (var i = 0; i < rear.Length; i++)
            {
                var index = Array.FindIndex(frontJoints, j => j.ChildPart == front[i]);
                var joint = frontJoints[index];
                var parent = world.GetState(joint.ParentPart).Position;
                var child = world.GetState(joint.ChildPart).Position;
                var anchor = world.GetJointAnchors(joint.PrimaryConstraintId)?.AnchorA
                    ?? throw new InvalidOperationException($"Missing leg anchor for {joint.Joint}.");
                var shift = i == 0 ? new Vector3(child.X - anchor.X, 0f, 0f) : Vector3.Zero;
                var local = anchor + shift - child;
                if (i == 0)
                {
                    var outer = anchor + shift + lateral;
                    foreCoxa = AddCoxa(side + "fore", joint.Joint, outer + spread, sign);
                    hindCoxa = AddCoxa(side + "hind", joint.Joint, outer - spread, sign);
                    var coxaPivot = sign * coxaHalf.X * Vector3.UnitX;
                    var hindHip = OpenHip(world, HumanoidRagdoll.AttachJointAt(world, joint.Joint, hindCoxa.Body, rear[i], coxaPivot, local, tuning.TorqueScale));
                    world.SetJointSpring(hindHip.PrimaryConstraintId, CoxaAnchorHz, dampingRatio: 1f);
                    rearJoints.Add(hindHip);
                    foreach (var id in joint.AllConstraintIds)
                    {
                        world.RemoveConstraint(id, forget: true);
                    }
                    frontJoints[index] = OpenHip(world, HumanoidRagdoll.AttachJointAt(world, joint.Joint, foreCoxa.Body, front[0], coxaPivot, local, tuning.TorqueScale));
                    world.SetJointSpring(frontJoints[index].PrimaryConstraintId, CoxaAnchorHz, dampingRatio: 1f);
                }
                else
                {
                    rearJoints.Add(HumanoidRagdoll.AttachJointAt(world, joint.Joint, rear[i - 1], rear[i], anchor - parent, local, tuning.TorqueScale));
                }
            }

            // 足した中の対（前の脚の寸法・関節の写し）。前の脚はまだ元の位置にある（下で前へ運ぶ）。
            var middle = new List<(int Thigh, int Shin, int Heel, CoxaRig Coxa, List<HumanoidRagdoll.JointGroup> Joints)>();
            for (var m = 0; m < middleZ.Length; m++)
            {
                var z = middleZ[m] * Vector3.UnitZ;
                var tag = "mid" + m;
                var copy = new[] { Copy(front[0], half.Thigh, side + "thigh", lateral + z, tag), Copy(front[1], half.Shin, side + "shin", lateral + z, tag),
                    Copy(front[2], half.Foot, side + "foot", lateral + z, tag) };
                var hipSource = source[0];
                var shift = new Vector3(hipSource.Child.X - hipSource.Anchor.X, 0f, 0f);
                var coxa = AddCoxa(side + tag, hipSource.Joint.Joint, hipSource.Anchor + shift + lateral + z, sign);
                var pivot = sign * coxaHalf.X * Vector3.UnitX;
                var legJoints = new List<HumanoidRagdoll.JointGroup>();
                var hip = OpenHip(world, HumanoidRagdoll.AttachJointAt(world, hipSource.Joint.Joint, coxa.Body, copy[0], pivot,
                    hipSource.Anchor + shift - hipSource.Child, tuning.TorqueScale));
                world.SetJointSpring(hip.PrimaryConstraintId, CoxaAnchorHz, dampingRatio: 1f);
                legJoints.Add(hip);
                for (var i = 1; i < copy.Length; i++)
                {
                    var s = source[i];
                    legJoints.Add(HumanoidRagdoll.AttachJointAt(world, s.Joint.Joint, copy[i - 1], copy[i], s.Anchor - s.Parent, s.Anchor - s.Child, tuning.TorqueScale));
                }

                middle.Add((copy[0], copy[1], copy[2], coxa, legJoints));
            }

            foreach (var id in front)
            {
                var state = world.GetState(id);
                world.SetDynamicPose(id, state.Position + lateral + spread, state.Orientation);
            }

            return (rear[0], rear[1], rear[2], foreCoxa, hindCoxa, middle);
        }

        var left = CopyLeg(true);
        var right = CopyLeg(false);
        var hind = parts with
        {
            LeftThigh = left.Thigh, LeftShin = left.Shin, LeftFoot = left.Heel,
            RightThigh = right.Thigh, RightShin = right.Shin, RightFoot = right.Heel,
        };
        var toes = AddToes(world, tuning, name + "_hind", hind, half);
        var pairs = new List<PairRig> { new(hind, [.. rearJoints], toes, new Coxae(left.HindCoxa, right.HindCoxa)) };
        for (var m = 0; m < middleZ.Length; m++)
        {
            var l = left.Middle[m];
            var r = right.Middle[m];
            var middlePair = parts with
            {
                LeftThigh = l.Thigh, LeftShin = l.Shin, LeftFoot = l.Heel,
                RightThigh = r.Thigh, RightShin = r.Shin, RightFoot = r.Heel,
            };
            pairs.Add(new PairRig(middlePair, [.. l.Joints, .. r.Joints], AddToes(world, tuning, name + "_mid" + m, middlePair, half), new Coxae(l.Coxa, r.Coxa)));
        }

        var rig = new RearRig([.. pairs], new Coxae(left.ForeCoxa, right.ForeCoxa));
        int[] frontBodies = [.. parts.All, frontToes.AigisLeft, frontToes.AigisRight];
        foreach (var body in rig.Bodies)
        {
            foreach (var other in frontBodies.Concat(rig.Bodies))
            {
                if (body != other)
                {
                    world.SetPairCollisionEnabled(body, other, false);
                }
            }
        }

        for (var i = 0; i < frontJoints.Length; i++)
        {
            frontJoints[i] = FirmLegJoint(world, tuning, frontJoints[i]);
        }

        foreach (var pair in rig.Pairs)
        {
            for (var i = 0; i < pair.Joints.Length; i++)
            {
                pair.Joints[i] = FirmLegJoint(world, tuning, pair.Joints[i]);
            }
        }

        joints = [.. frontJoints, .. rig.Joints, .. coxaJoints];
        return rig;
    }

    /// <summary>後ろの脚（右・左の順）、続けて足した中の対の脚（後ろの対から前へ、各対で右・左の順）。先頭の 2 本が後ろの対であることは変えない（観測の道具が読む）。</summary>
    private static Leg[] CreateRearLegs(PhysicsWorld world, FighterTuning tuning, HumanoidRagdoll.HalfExtents half, RearRig rear)
    {
        var legs = new List<Leg>();
        foreach (var pair in rear.Pairs)
        {
            var s = HumanoidRagdoll.AddLegServos(world, pair.Parts, tuning.LegServoHz,
                anklePitchMaxForce: tuning.AnkleMaxTorque * tuning.TorqueScale, kneeMaxForce: tuning.KneeMaxTorque * tuning.TorqueScale,
                leftHipParent: pair.Coxae.Left.Body, rightHipParent: pair.Coxae.Right.Body);
            legs.Add(Leg.Create(world, pair.Parts, pair.Joints, half, false, pair.Toes.AigisRight, pair.Toes.AigisRightServo, s.RightHip, s.RightKnee, s.RightAnkle, pair.Coxae.Right, pair.Toes.AigisRightHinge));
            legs.Add(Leg.Create(world, pair.Parts, pair.Joints, half, true, pair.Toes.AigisLeft, pair.Toes.AigisLeftServo, s.LeftHip, s.LeftKnee, s.LeftAnkle, pair.Coxae.Left, pair.Toes.AigisLeftHinge));
        }

        return [.. legs];
    }

    private Vector2 MultiLegSupport(Vector2 fallback)
    {
        var sum = Vector2.Zero;
        var count = 0;
        foreach (var (leg, pose) in StanceLegs())
        {
            if (pose.Swinging || leg.Command is not null || _detached.Contains(leg.Heel))
            {
                continue;
            }
            sum += new Vector2(pose.Ball.X, pose.Ball.Z);
            count++;
        }

        return count == 0 ? fallback : sum / count;
    }

    private bool HasFullLengthRearSupport() => _rearLegs.Any(leg => RearLegStrength(leg) > 0f);

    private float RearLegStrength(Leg leg) =>
        _detached.Contains(leg.Heel) ? 0f : 0.5f * (Strength(leg.Thigh) + Strength(leg.Shin)) * _tuning.Build.LegTorqueRatio;

    private float MultiLegStrength()
    {
        var strength = LegStrength(true) + LegStrength(false);
        foreach (var leg in _rearLegs)
        {
            strength += RearLegStrength(leg);
        }
        return strength / (_legParts.Length + _rearLegs.Length);
    }

    private void TuneRearLegs(float scale)
    {
        // 重心と足裏の層が脚のトルクを全部持つ間は、内蔵サーボのバネを切る（前の脚の <c>SetJointLegStrength</c> と同じ）。
        var silenced = LocomotionSilencesLegs;
        foreach (var leg in _rearLegs)
        {
            var strength = _tuning.TorqueScale * MathF.Max(0.01f, scale * RearLegStrength(leg));
            SetAngularStrength(leg.HipServo, HipServoFrequency, silenced ? SilencedServoLimit : _tuning.HipMaxTorque * strength, LegServoSpeed);
            SetTwistStrength(leg.KneeServo, LegServoFrequency, silenced ? SilencedServoLimit : _tuning.KneeMaxTorque * strength, LegServoSpeed);
            SetTwistStrength(leg.AnkleServo, LegServoFrequency, silenced ? SilencedServoLimit : _tuning.AnkleMaxTorque * strength);
            SetTwistStrength(leg.ToeServo, LegServoFrequency, silenced ? SilencedServoLimit : _tuning.ToeMaxTorque * strength);
        }
    }
}
