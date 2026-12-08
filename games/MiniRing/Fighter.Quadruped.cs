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
    private bool _rearStepsNext;

    /// <summary>
    /// 多足（足した脚の対がある体）の足の運び。あれば、全部の脚の足の置き方はこれが決める（前後 2 対までの <see cref="Footwork"/> の代わり。
    /// <c>_footwork</c>・<c>_rearFootwork</c> は作ったまま、多足では計画に使わない）。
    /// </summary>
    private readonly CpgGait? _cpg;

    /// <summary>多足の脚の数（前の 2 本・後ろの 2 本と足した対）。多足の体でなければ 0。観測の道具が読むだけ。</summary>
    public int CpgLegCount => _cpg?.Count ?? 0;

    /// <summary>多足の足の運び（調べもの・テスト用。多足の体でなければ null）。</summary>
    internal CpgGait? Cpg => _cpg;

    /// <summary>足の運びの番号（<see cref="CpgGait"/> の脚の番号。前の 2 本、後ろの対、足した対）の脚のつま先の剛体（調べもの・テスト用）。</summary>
    internal int LegToeBody(int index) => StanceLeg(index).Leg.Toe;

    /// <summary>足の運びの番号の脚の、IK が足首の目標まで届いていない度合い（1 を超えると届かない）と、股の高さ（調べもの・テスト用）。</summary>
    internal (float Reach, float HipY, bool Swinging, Vector3 Error, float AnkleAngle, float HeelY, float Drive) LegDiagnostics(int index)
    {
        var (leg, pose) = StanceLeg(index);
        return (leg.ReachRatio, LegPivot(leg, _world.GetState(Parts.Pelvis)).Y, pose.Swinging, leg.LastError, leg.AnkleTarget,
            _world.GetState(leg.Heel).Position.Y, leg.DriveForce.Y);
    }

    private CpgGait? CreateCpgGait(FighterTuning tuning)
    {
        if (_rearLegs.Length == 0 || tuning.Build.ExtraLegPairs == 0)
        {
            return null;
        }

        var legs = AllLegs().ToArray();
        var length = LegIk.MaxLength(_legParts[0].ThighToKnee, _legParts[0].ShinLength);
        var outward = tuning.Cpg.HomeOutwardFraction * length;
        // 足の置き場所の基準は、脚の付け根の真下から外へ少し開いた所（脚の順は StanceLeg の番号: 前の 2 本、後ろの対、足した対）。
        var home = legs.Select(leg => new Vector2(leg.PivotOnPelvis.X + ((leg.AigisLeft ? -1f : 1f) * outward), leg.PivotOnPelvis.Z)).ToArray();
        return new CpgGait(tuning.Cpg, home);
    }

    /// <summary>
    /// 脚の膝の向き（足の向きの前向き成分の混ぜ方）。四足は前の対が前へ 0.65、後ろの対が後ろへ −0.30（膝が体の外・脚の付け根の前後へ曲がる）。
    /// 多足（足の運びが <see cref="CpgGait"/>）は全部の脚が <see cref="CpgGaitTuning.KneeForward"/>: 後ろの向きにすると足首が可動域の端（約 +2 rad）に当たって
    /// 足の裏が床に着かない（測った値: つま先の高さ 15 cm、前向きなら 4 cm）。
    /// </summary>
    private float KneeForwardBias(int index) => _cpg is not null ? _tuning.Cpg.KneeForward : index < _legParts.Length ? 0.65f : -0.30f;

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
                    var hindHip = HumanoidRagdoll.AttachJointAt(world, joint.Joint, hindCoxa.Body, rear[i], coxaPivot, local, tuning.TorqueScale);
                    world.SetJointSpring(hindHip.PrimaryConstraintId, CoxaAnchorHz, dampingRatio: 1f);
                    rearJoints.Add(hindHip);
                    foreach (var id in joint.AllConstraintIds)
                    {
                        world.RemoveConstraint(id, forget: true);
                    }
                    frontJoints[index] = HumanoidRagdoll.AttachJointAt(world, joint.Joint, foreCoxa.Body, front[0], coxaPivot, local, tuning.TorqueScale);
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
                var hip = HumanoidRagdoll.AttachJointAt(world, hipSource.Joint.Joint, coxa.Body, copy[0], pivot,
                    hipSource.Anchor + shift - hipSource.Child, tuning.TorqueScale);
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

    private void UpdateQuadrupedGait(Footwork rear, FootworkInput input, float dt, float twistLimit)
    {
        // A walk uses one swing at a time, so the other three feet can bear the load.
        var mayStep = _legParts[0].Command is null && _legParts[1].Command is null;
        var first = _rearStepsNext ? rear : _footwork;
        var second = _rearStepsNext ? _footwork : rear;
        var firstWasSwinging = first.Swinging >= 0;
        UpdateLegPair(first, _rearStepsNext ? _rearLegs : _legParts, input, dt, twistLimit, mayStep && second.Swinging < 0);
        UpdateLegPair(second, _rearStepsNext ? _legParts : _rearLegs, input, dt, twistLimit,
            mayStep && !firstWasSwinging && first.Swinging < 0);
        if (_footwork.Swinging >= 0 || rear.Swinging >= 0)
        {
            _rearStepsNext = _footwork.Swinging >= 0;
        }
    }

    private void UpdateLegPair(Footwork gait, Leg[] pair, FootworkInput input, float dt, float twistLimit, bool allowStep)
    {
        var forward = new Vector2(MathF.Sin(_facingYaw), MathF.Cos(_facingYaw));
        var offset = forward * pair[0].PivotOnPelvis.Z;
        // Translate the two-foot planner to each pair's hips. A held front leg leaves the other three available for support.
        gait.Update(input with
        {
            Body = input.Body + offset,
            Com = input.Com is { } com ? com + offset : null,
            Twist = 0f,
            Weight = 0f,
            HipOffset = MathF.Abs(pair[0].PivotOnPelvis.X),
            LeadBall = BallOnGround(pair[0]),
            RearBall = BallOnGround(pair[1]),
            LeadOverreach = pair[0].Command is null && pair[0].ReachRatio > 0.995f,
            RearOverreach = pair[1].Command is null && pair[1].ReachRatio > 0.995f,
            LeadFree = pair[0].Command is not null,
            RearFree = pair[1].Command is not null,
            LegHeld = _legParts.Any(l => l.Command is not null),
        }, dt, twistLimit, canShiftLoad: false, allowStep: allowStep);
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
            SetAngularStrength(leg.HipServo, _tuning.LegServoHz, silenced ? SilencedServoLimit : _tuning.HipMaxTorque * strength, LegServoSpeed);
            SetTwistStrength(leg.KneeServo, _tuning.LegServoHz, silenced ? SilencedServoLimit : _tuning.KneeMaxTorque * strength);
            SetTwistStrength(leg.AnkleServo, _tuning.LegServoHz, silenced ? SilencedServoLimit : _tuning.AnkleMaxTorque * strength);
            SetTwistStrength(leg.ToeServo, _tuning.LegServoHz, silenced ? SilencedServoLimit : _tuning.ToeMaxTorque * strength);
        }
    }
}
