using System.Numerics;
using Aigis.Physics;

namespace MiniRing.Locomotion.Walker;

/// <summary>脚 1 本の剛体と、関節の点の剛体ローカルの位置。</summary>
/// <param name="Side">右 = +1、左 = −1（計画書 §4 の「足の左右符号」）。</param>
/// <param name="Thigh">腿。</param>
/// <param name="Shin">すね。</param>
/// <param name="Heel">かかと側の足。</param>
/// <param name="Toe">つま先。</param>
/// <param name="ToeServo">つま先を 0 へ戻すサーボ（ファイターと同じ）。</param>
/// <param name="HipOnPelvis">股の点（骨盤のローカル）。</param>
/// <param name="KneeOnThigh">膝の点（腿のローカル）。</param>
/// <param name="AnkleOnHeel">足首の点（かかとのローカル）。</param>
/// <param name="BallOnHeel">母指球の点（かかとのローカル）。</param>
public readonly record struct WalkerLeg(
    float Side, int Thigh, int Shin, int Heel, int Toe, int ToeServo,
    Vector3 HipOnPelvis, Vector3 KneeOnThigh, Vector3 AnkleOnHeel, Vector3 BallOnHeel);

/// <summary>脚 1 本の関節トルクの上限 [N·m]（ファイターの <c>GetLegTorqueLimits</c> と同じ式: 値 × <see cref="FighterTuning.TorqueScale"/>。傷・疲れは入れない）。</summary>
public readonly record struct WalkerTorqueLimits(float Hip, float Knee, float Ankle, float AnkleRoll);

/// <summary>
/// 下半身だけを作り込んだ簡略の二足の体（ユーザーの指示 2026-12-04）。脚（腿・すね・かかと・つま先）は試合のファイターと同じ寸法・質量・関節（股の球関節・膝の蝶番・
/// 足首の 2 自由度・つま先の蝶番、可動域と減衰のモーターも同じ組み立て <see cref="HumanoidRagdoll.AttachJointAt"/>）・足裏の接触の固さで作る。
/// 上半身（胸・腹・頭・両腕）は、腕を下ろした立ち姿の重心の位置に置いた<b>質点</b>の剛体 <see cref="Upper"/> で、骨盤の上の面の中心（腰の点 <see cref="LumbarOnPelvis"/>）に
/// 球関節でつなぐ（2026-12-04 の 7 つめの依頼。前は骨盤の剛体に固めていた）。質点は腰の筋のサーボ（骨盤に対する向きを目標へ、上限は胴の筋のトルク）だけで
/// 腰のまわりに振れ、上半身の重心を骨盤の外へ動かせる。目標は <see cref="UpperBody"/> が動かす。剛体は小さな箱（半辺 <c>upperRadius</c>）だが、自分の重心まわりの慣性は胸・頭・下ろした両腕の箱から合わせた本物の胴の値を持つ（制御は質点として扱う）。
/// 体は +Z を向いて生成する（右 = −X）。関節は内蔵のサーボを持たず（つま先だけファイターと同じサーボ）、支えの層が関節トルクの入口 <see cref="ApplyJointTorque"/> から駆動する。
/// </summary>
public sealed class WalkerBody
{
    private readonly int[] _all;
    private readonly Dictionary<int, (Vector3 Center, Vector3 Half)> _boxes;

    private WalkerBody(PhysicsWorld world, int pelvis, WalkerLeg[] legs, Vector3 pelvisHalf, Vector3 pelvisBoxCenter, Vector3 heelHalf,
        WalkerTorqueLimits limits, int upper, int upperServo, Vector3 lumbarOnPelvis, Vector3 lumbarOnUpper, float upperTorque, float legLength, float hipWidth,
        Dictionary<int, (Vector3 Center, Vector3 Half)> boxes)
    {
        _boxes = boxes;
        LegLength = legLength;
        HipWidth = hipWidth;
        World = world;
        Pelvis = pelvis;
        Legs = legs;
        PelvisHalf = pelvisHalf;
        PelvisBoxCenter = pelvisBoxCenter;
        HeelHalf = heelHalf;
        Limits = limits;
        Upper = upper;
        UpperServo = upperServo;
        UpperMass = world.GetMass(upper);
        LumbarOnPelvis = lumbarOnPelvis;
        LumbarOnUpper = lumbarOnUpper;
        UpperTorque = upperTorque;
        _all = [pelvis, .. legs.SelectMany(l => new[] { l.Thigh, l.Shin, l.Heel, l.Toe }), upper];
        TotalMass = _all.Sum(world.GetMass);
    }

    /// <summary>物理の世界。</summary>
    public PhysicsWorld World { get; }

    /// <summary>骨盤（骨盤の箱だけの剛体。原点 = 箱の中心）。</summary>
    public int Pelvis { get; }

    /// <summary>左（0）・右（1）の脚。</summary>
    public IReadOnlyList<WalkerLeg> Legs { get; }

    /// <summary>骨盤の箱の半分の寸法。</summary>
    public Vector3 PelvisHalf { get; }

    /// <summary>骨盤の箱の中心（骨盤の剛体のローカル。上半身を分けたので原点と同じ 0）。</summary>
    public Vector3 PelvisBoxCenter { get; }

    /// <summary>かかと側の足の箱の半分の寸法。</summary>
    public Vector3 HeelHalf { get; }

    /// <summary>関節トルクの上限。</summary>
    public WalkerTorqueLimits Limits { get; }

    /// <summary>上半身の質点の剛体（胸・腹・頭・下ろした両腕の質量を、その重心の 1 点に集めたもの）。</summary>
    public int Upper { get; }

    /// <summary>腰の筋のサーボ（骨盤に対する上半身の向きを目標へ: <see cref="UpperBody"/> が目標を動かす）。</summary>
    public int UpperServo { get; }

    /// <summary>上半身の質点の質量 [kg]。</summary>
    public float UpperMass { get; }

    /// <summary>腰の点（骨盤と上半身の球関節。骨盤の剛体のローカル: 骨盤の箱の上の面の中心）。</summary>
    public Vector3 LumbarOnPelvis { get; }

    /// <summary>腰の点（上半身の質点の剛体のローカル: 質点から真下へ腰までの長さ）。</summary>
    public Vector3 LumbarOnUpper { get; }

    /// <summary>腰（上半身を骨盤のまわりに振る筋）のトルクの上限 [N·m]（ファイターの胴の筋の上限 × <see cref="FighterTuning.TorqueScale"/>）。</summary>
    public float UpperTorque { get; }

    /// <summary>腰から上半身の質点までの長さ [m]。</summary>
    public float UpperArm => LumbarOnUpper.Length();

    /// <summary>体の全質量 [kg]。</summary>
    public float TotalMass { get; }

    /// <summary>体重 [N]。</summary>
    public float Weight => TotalMass * MathF.Abs(World.Gravity.Y);

    /// <summary>剛体 <paramref name="body"/> の当たりの箱（剛体ローカルの中心と半分の寸法。記録・絵の道具用）。</summary>
    public (Vector3 Center, Vector3 Half) BoxOf(int body) => _boxes[body];

    /// <summary>体の剛体すべて（骨盤・腿・すね・かかと・つま先・上半身の質点）。</summary>
    public IReadOnlyList<int> AllBodies => _all;

    /// <summary>
    /// 足裏の中点を <paramref name="feetCenter"/>（床の上）に置いて、+Z を向いて立つ体を作る。脚は膝を曲げた立ち姿で生成する（生成の時だけの向き合わせ、CLAUDE.md §1.1）:
    /// 股から足首までを伸び切った長さの <paramref name="legShare"/> にし、足首を股の真下から足裏の中心のぶん後ろへ置く（股の上の重心が足裏の中心の上に来る）。足は平ら。
    /// まっすぐの膝（0°）から立つと、縮むときに膝がどちらへ曲がるかが決まらず、過伸展の止め（−10°）へ入って骨で立ち、膝のトルクが床の力を決められなくなる
    /// （測り: 膝 −2° のまま股と足首だけで沈み、脚が外へ開いて 1.3 秒で倒れた。下半身の部品化の計画 F3 の初めの失敗と同じ）。
    /// </summary>
    /// <param name="world">物理の世界（床は呼ぶ側が作る）。</param>
    /// <param name="fighter">寸法・質量・関節トルクの上限・つま先の関節の値を取るファイターの設定（基準の体なら <see cref="FighterTuning.Default"/>）。</param>
    /// <param name="footContactHz">足（かかと）の接触のばねの固さ [Hz]（下半身の部品化の計画 F0。つま先はかかとと足裏の固さがそろう値）。</param>
    /// <param name="feetCenter">足裏の中点（床の上の点）。</param>
    /// <param name="legShare">股から足首までの距離の、伸び切った長さに対する割合（(0, 1]。1 ならまっすぐ）。</param>
    /// <param name="upperRadius">上半身の質点の剛体の箱の半辺 [m]（当たりと絵の印の大きさだけに効く。慣性は胴の部位から）。</param>
    /// <param name="upperSwing">腰の球関節の、骨盤の上の軸から上半身が傾ける角の上限 [rad]（関節の止め）。</param>
    /// <param name="upperServoHz">腰の筋のサーボの固さ [Hz]（骨盤に対する上半身の向きを目標へ。ソルバーが骨盤と上半身を一緒に解く）。</param>
    public static WalkerBody Build(PhysicsWorld world, FighterTuning fighter, float footContactHz, Vector3 feetCenter, float legShare = 1f,
        float upperRadius = 0.1f, float upperSwing = 1.2f, float upperServoHz = 30f)
    {
        if (!(legShare > 0f && legShare <= 1f))
        {
            throw new ArgumentOutOfRangeException(nameof(legShare), legShare, "脚の割合は (0, 1]。");
        }

        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(fighter);
        if (!(footContactHz >= 0f) || !float.IsFinite(footContactHz))
        {
            throw new ArgumentOutOfRangeException(nameof(footContactHz), footContactHz, "接触の固さは 0 以上の有限の値。");
        }

        var half = fighter.HalfExtents;
        var masses = fighter.Masses;
        var overlap = fighter.JointOverlap;
        var footForward = fighter.FootForwardOffset;
        var torqueScale = fighter.TorqueScale;
        var group = world.NewCollisionGroup();

        // 上半身の質点: 胸（腹を含む）・頭・腕を下ろした両腕の重心（骨盤の箱の中心から、ファイターの組み立てと同じ関節の置き方で積む）。
        var chestY = half.Pelvis.Y + half.Chest.Y - overlap;
        var headY = chestY + half.Chest.Y + half.Head.Y - overlap;
        var shoulderY = chestY + (0.5f * half.Chest.Y);
        var upperArmY = shoulderY - (half.UpperArm.X - overlap);
        var forearmY = upperArmY - half.UpperArm.X - (half.Forearm.X - overlap);
        var upperMass = masses.Chest + masses.Head + (2f * (masses.UpperArm + masses.Forearm));
        var upperY = ((masses.Chest * chestY) + (masses.Head * headY) + (2f * ((masses.UpperArm * upperArmY) + (masses.Forearm * forearmY)))) / upperMass;

        // 上半身の自分の重心まわりの慣性: 胸・頭・下ろした両腕の箱の慣性 + 上半身の重心からの平行軸。制御（UpperBody）は質点として扱うが、剛体には本物の
        // 胴の回りにくさを持たせる: 小さな球（半径 0.1 m、0.14 kg·m²）では、走りの空中で遊脚の股のトルクの反作用に骨盤と上半身が 10〜40° 回り、8 歩で倒れた
        // （球の半径 0.2 m = 0.57 kg·m² から 27 歩走れた）。
        var armX = half.Chest.X + half.UpperArm.Y;
        (float Mass, Vector3 Center, Vector3 Half)[] upperParts =
        [
            (masses.Chest, new Vector3(0f, chestY, 0f), half.Chest),
            (masses.Head, new Vector3(0f, headY, 0f), half.Head),
            (masses.UpperArm, new Vector3(-armX, upperArmY, 0f), Hanging(half.UpperArm)),
            (masses.UpperArm, new Vector3(armX, upperArmY, 0f), Hanging(half.UpperArm)),
            (masses.Forearm, new Vector3(-armX, forearmY, 0f), Hanging(half.Forearm)),
            (masses.Forearm, new Vector3(armX, forearmY, 0f), Hanging(half.Forearm)),
        ];
        var upperInertia = Vector3.Zero;
        foreach (var (m, center, h) in upperParts)
        {
            var r = center - new Vector3(0f, upperY, 0f);
            var own = (m / 3f) * new Vector3((h.Y * h.Y) + (h.Z * h.Z), (h.X * h.X) + (h.Z * h.Z), (h.X * h.X) + (h.Y * h.Y));
            upperInertia += own + (m * new Vector3((r.Y * r.Y) + (r.Z * r.Z), (r.X * r.X) + (r.Z * r.Z), (r.X * r.X) + (r.Y * r.Y)));
        }

        // 骨盤の剛体は骨盤の箱だけ（原点 = 箱の中心）。上半身は質点の剛体に分ける（下の Upper）。
        var boxCenter = Vector3.Zero;
        var p = half.Pelvis;

        // 脚の長さ: 股（骨盤の箱の底の中心。ファイターの脚はここを軸に回る）から足裏まで。
        var thighHalf = half.Thigh;
        var shinHalf = half.Shin;
        var heelHalf = half.Foot;
        var hipToSole = (2f * thighHalf.Y) - overlap + (2f * shinHalf.Y) - overlap + heelHalf.Y + (heelHalf.Y - overlap);
        var pelvisBox = feetCenter + new Vector3(0f, hipToSole + p.Y, 0f);
        var origin = pelvisBox - boxCenter;
        var hipX = HumanoidRagdoll.HipPivotOffsetX(half);
        var hipWorld = pelvisBox - new Vector3(0f, p.Y, 0f);
        // 生成の形: 体全体の重心が足裏の押せる範囲の中心の真上に来るように、股を足裏の中心からずらす量 lead を決める（重心の前後のずれ分だけ戻す。3 回の
        // 固定点の繰り返しで 0.1 mm 以下）。股を足裏の中心の真上に置くだけだと、曲げた膝・足の前の質量で重心が 2 cm 前にあり、押せる範囲の前の縁まで 1.4 cm しか
        // 残らず、生成の直後の荷重の立ち上がりの揺れで捕捉点が縁を越えて一歩が出た（測り: 上半身を質点に分けた体で、立つだけの場面が 0.1 秒で踏み出した）。
        var soleZ = 0f;
        var lead = 0f;
        var pose = StandPose(fighter, legShare, lead);
        for (var iteration = 0; iteration < 3; iteration++)
        {
            var com = (masses.Pelvis + upperMass) * (pelvisBox.Z + pose.Shift.Z);
            for (var leg = 0; leg < 2; leg++)
            {
                var thighAt = pelvisBox + new Vector3(0f, -p.Y - thighHalf.Y + overlap, 0f);
                var shinAt = thighAt + new Vector3(0f, -(thighHalf.Y + shinHalf.Y - overlap), 0f);
                var heelAt = shinAt + new Vector3(0f, -(shinHalf.Y + heelHalf.Y - overlap), heelHalf.Z - footForward);
                var kneeAt = shinAt + new Vector3(0f, shinHalf.Y - overlap, 0f);
                var ankleAt = heelAt + new Vector3(0f, heelHalf.Y - overlap, -(heelHalf.Z - footForward));
                var kneeP = hipWorld + Vector3.Transform(kneeAt - hipWorld, pose.Thigh);
                var ankleP = kneeP + Vector3.Transform(ankleAt - kneeAt, pose.Shin);
                var heelP = ankleP + (heelAt - ankleAt);
                com += masses.Thigh * (hipWorld + Vector3.Transform(thighAt - hipWorld, pose.Thigh)).Z;
                com += masses.Shin * (kneeP + Vector3.Transform(shinAt - kneeAt, pose.Shin)).Z;
                com += masses.Foot * heelP.Z;
                com += fighter.ToeMass * (heelP + FootGeometry.ToeCenterOnHeel(heelHalf)).Z;
                com += (masses.Thigh + masses.Shin + masses.Foot + fighter.ToeMass) * pose.Shift.Z;
                soleZ = ankleAt.Z + pose.Sole; // 足裏の押せる範囲の中心（足は形によらず同じ所に着く）
            }

            var total = masses.Pelvis + upperMass + (2f * (masses.Thigh + masses.Shin + masses.Foot + fighter.ToeMass));
            lead -= (com / total) - soleZ;
            pose = StandPose(fighter, legShare, lead);
        }

        var pelvis = world.AddDynamicBox(origin + pose.Shift, p, masses.Pelvis, group, 0);
        world.SetName(pelvis, "walker.pelvis");

        var right = -Vector3.UnitX; // +Z を向く体の右（前 × 上）
        var legs = new WalkerLeg[2];
        var legLength = 0f;
        var bodies = new List<int> { pelvis };
        var boxes = new Dictionary<int, (Vector3 Center, Vector3 Half)> { [pelvis] = (boxCenter, p) };
        for (var leg = 0; leg < 2; leg++)
        {
            var side = leg == 0 ? -1f : 1f;
            var name = leg == 0 ? "l" : "r";
            var thighPos = pelvisBox + (right * side * hipX) + new Vector3(0f, -p.Y - thighHalf.Y + overlap, 0f);
            var shinPos = thighPos + new Vector3(0f, -(thighHalf.Y + shinHalf.Y - overlap), 0f);
            var heelPos = shinPos + new Vector3(0f, -(shinHalf.Y + heelHalf.Y - overlap), heelHalf.Z - footForward);
            var kneeWorld = shinPos + new Vector3(0f, shinHalf.Y - overlap, 0f);
            var ankleWorld = heelPos + new Vector3(0f, heelHalf.Y - overlap, -(heelHalf.Z - footForward));

            // 生成の形（膝を曲げた立ち姿）: 腿・すねを股・膝のまわりに回し、足は平らのまま足首に付け、全体を pose.Shift だけ動かす（足首はまっすぐの形の位置へ戻る）。
            // 関節の剛体ローカルの点は、まっすぐの形（すべて 0）で取る。
            var kneePosed = hipWorld + Vector3.Transform(kneeWorld - hipWorld, pose.Thigh);
            var anklePosed = kneePosed + Vector3.Transform(ankleWorld - kneeWorld, pose.Shin);
            var thigh = world.AddDynamicBox(hipWorld + Vector3.Transform(thighPos - hipWorld, pose.Thigh) + pose.Shift, pose.Thigh, thighHalf, masses.Thigh, group, 1 + (4 * leg));
            var shin = world.AddDynamicBox(kneePosed + Vector3.Transform(shinPos - kneeWorld, pose.Shin) + pose.Shift, pose.Shin, shinHalf, masses.Shin, group, 2 + (4 * leg));
            var heel = world.AddDynamicBox(anklePosed + (heelPos - ankleWorld) + pose.Shift, heelHalf, masses.Foot, group, 3 + (4 * leg));
            world.SetName(thigh, $"walker.{name}_thigh");
            world.SetName(shin, $"walker.{name}_shin");
            world.SetName(heel, $"walker.{name}_heel");

            // すねは床（動かない当たり）を通り抜ける: すねの箱の下の面は足首の高さ（重なりのぶん足首より下）にあり、膝を曲げて立つと角が床に届いて体重の半分を受けた
            // （測り: 足裏の荷重の和が体重の 46%、残りはすねの下の角）。足裏だけで立つ層の設定（FighterTuning.ShinClearsFloor）と同じ近道で、DEBT「脛の当たり」の項。
            // この体は倒れた後を扱わない（倒れたら歩行の制御が中断する）ので、立っている / いないで切り替えない。
            world.SetPassesThroughImmovables(shin, statics: true, kinematics: false);

            // ファイターと同じ関節の組み立て（HumanoidRagdoll の名前の左右は −X が Left。可動域は左右対称なので名前は形だけ）。
            var aigisLeft = (right * side).X < 0f;
            var legHz = fighter.LegJointHz > 0f ? fighter.LegJointHz : HumanoidRagdoll.DefaultHingeHz;
            HumanoidRagdoll.AttachJointAt(world, aigisLeft ? HumanoidRagdoll.RagdollJoint.LeftHip : HumanoidRagdoll.RagdollJoint.RightHip,
                pelvis, thigh, hipWorld - origin, hipWorld - thighPos, torqueScale, legHz);
            HumanoidRagdoll.AttachJointAt(world, aigisLeft ? HumanoidRagdoll.RagdollJoint.LeftKnee : HumanoidRagdoll.RagdollJoint.RightKnee,
                thigh, shin, kneeWorld - thighPos, kneeWorld - shinPos, torqueScale, legHz);
            HumanoidRagdoll.AttachJointAt(world, aigisLeft ? HumanoidRagdoll.RagdollJoint.LeftAnkle : HumanoidRagdoll.RagdollJoint.RightAnkle,
                shin, heel, ankleWorld - shinPos, ankleWorld - heelPos, torqueScale, ankleBallHz: fighter.LegJointHz, ankleLimitHz: fighter.AnkleLimitHz);

            // つま先: ファイターの AddToes と同じ（母指球の蝶番・可動域・0 へ戻すサーボ）。
            var toeHalf = FootGeometry.ToeHalf(heelHalf);
            var toe = world.AddDynamicBox(world.GetState(heel).Position + FootGeometry.ToeCenterOnHeel(heelHalf), toeHalf, fighter.ToeMass, group, 4 + (4 * leg));
            world.SetName(toe, $"walker.{name}_toe");
            world.AddHinge(heel, toe, FootGeometry.BallOnHeel(heelHalf), FootGeometry.BallOnToe(heelHalf), Vector3.UnitX, Vector3.UnitX, frequency: fighter.ToeHingeHz);
            var deg = MathF.PI / 180f;
            world.AddTwistLimit(heel, toe, HumanoidRagdoll.XAxisTwistBasis, HumanoidRagdoll.XAxisTwistBasis, -60f * deg, 25f * deg, frequency: fighter.ToeStopHz);
            var toeServo = world.AddTwistServo(heel, toe, HumanoidRagdoll.XAxisTwistBasis, HumanoidRagdoll.XAxisTwistBasis, 0f,
                fighter.LegServoHz, 1f, 11.92f, 0f, fighter.ToeMaxTorque * torqueScale);

            // 足裏の接触のばね（部品 F0 と同じ: かかとは footContactHz、つま先は足裏の面積あたりの固さがそろう値）。
            if (footContactHz > 0f)
            {
                var ratio = (masses.Foot / fighter.ToeMass) * (toeHalf.X * toeHalf.Z / (heelHalf.X * heelHalf.Z));
                world.SetContactFrequency(heel, footContactHz);
                world.SetContactFrequency(toe, footContactHz * MathF.Sqrt(ratio));
            }

            legs[leg] = new WalkerLeg(side, thigh, shin, heel, toe, toeServo,
                hipWorld - origin, kneeWorld - thighPos, ankleWorld - heelPos, FootGeometry.BallOnHeel(heelHalf));
            bodies.AddRange([thigh, shin, heel, toe]);
            boxes[thigh] = (Vector3.Zero, thighHalf);
            boxes[shin] = (Vector3.Zero, shinHalf);
            boxes[heel] = (Vector3.Zero, heelHalf);
            boxes[toe] = (Vector3.Zero, toeHalf);
            legLength = Vector3.Distance(hipWorld, ankleWorld);
        }

        // 上半身の質点: 骨盤の箱の中心から upperY 上（腕を下ろした立ち姿の上半身の重心）。腰の点（骨盤の箱の上の面の中心）に球関節でつなぎ、関節の止めは
        // 骨盤の上の軸からの傾きの円錐（ねじれは腰のトルクが骨盤の向きにそろえる）。関節の位置の拘束の固さは脚の関節と同じ。
        var lumbarWorld = pelvisBox + new Vector3(0f, p.Y, 0f) + pose.Shift;
        var upperWorld = pelvisBox + new Vector3(0f, upperY, 0f) + pose.Shift;
        var upperHalf = new Vector3(upperRadius);
        var upper = world.AddDynamicBox(upperWorld, upperHalf, upperMass, group, 9);
        world.ReshapeDynamicBox(upper, Vector3.Zero, upperHalf, upperMass, upperInertia);
        world.SetName(upper, "walker.upper");
        var lumbarOnPelvis = new Vector3(0f, p.Y, 0f);
        var lumbarOnUpper = lumbarWorld - upperWorld;
        var spineHz = fighter.LegJointHz > 0f ? fighter.LegJointHz : HumanoidRagdoll.DefaultHingeHz;
        world.AddBallSocket(pelvis, upper, lumbarOnPelvis, lumbarOnUpper, frequency: spineHz);
        world.AddSwingLimit(pelvis, upper, Vector3.UnitY, Vector3.UnitY, upperSwing, frequency: spineHz);
        var trunk = fighter.TrunkRotatorTorque * torqueScale;
        var upperServo = world.AddAngularServo(pelvis, upper, Quaternion.Identity, upperServoHz, 1f, maxSpeed: 100f, baseSpeed: 0f, maxForce: trunk);
        bodies.Add(upper);
        boxes[upper] = (Vector3.Zero, upperHalf);

        // 自分の体どうしはぶつけない（ファイターの既定と同じ）。
        for (var i = 0; i < bodies.Count; i++)
        {
            for (var j = i + 1; j < bodies.Count; j++)
            {
                world.SetPairCollisionEnabled(bodies[i], bodies[j], false);
            }
        }

        var ankle = fighter.AnkleMaxTorque * torqueScale;
        var limits = new WalkerTorqueLimits(fighter.HipMaxTorque * torqueScale, fighter.KneeMaxTorque * torqueScale, ankle, fighter.AnkleRollTorqueRatio * ankle);
        return new WalkerBody(world, pelvis, legs, p, boxCenter, heelHalf, limits, upper, upperServo, lumbarOnPelvis, lumbarOnUpper, trunk, legLength, 2f * hipX, boxes);
    }

    /// <summary>生成の立ち姿: 腿・すねの向き（世界）と、まっすぐの形から全体を動かす量。</summary>
    /// <summary>生成の脚の形: 腿・すねの回り、全体のずらし、足首から足裏の押せる範囲の中心までの前後 [m]。</summary>
    private readonly record struct LegPose(Quaternion Thigh, Quaternion Shin, Vector3 Shift, float Sole);

    /// <summary>
    /// 股から足首までの距離を伸び切った長さの <paramref name="legShare"/> にし、足首を股の真下から足裏の中心の前後のずれ δ だけ後ろへ置く、矢状面の膝の曲げ。
    /// 腿（股 → 膝の長さ a）・すね（膝 → 足首の長さ b）・股 → 足首（矢状面の長さ D）の三角形から、膝の角 κ（cos κ = (D² − a² − b²)/(2ab)）と、腿が股 → 足首の線から前へ開く角
    /// α（sin α = b sin κ / D）を出す。股 → 足首の線は後ろへ φ = atan(δ / 高さ) 傾くので、腿は鉛直から前へ α − φ、すねは後ろへ κ − α + φ。
    /// </summary>
    private static LegPose StandPose(FighterTuning fighter, float legShare, float lead)
    {
        var half = fighter.HalfExtents;
        var overlap = fighter.JointOverlap;
        var heelHalf = half.Foot;
        var a = (2f * half.Thigh.Y) - overlap; // 股の点 → 膝の点（腿の箱の上の端から重なりぶん下が股、下の端から重なりぶん上が膝: 長さ 2h − 重なり）
        var b = (2f * half.Shin.Y) - overlap;
        var hipX = HumanoidRagdoll.HipPivotOffsetX(half);
        var full = MathF.Sqrt(((a + b) * (a + b)) + (hipX * hipX));
        var target = legShare * full;
        var sagittal = MathF.Sqrt(MathF.Max(1e-6f, (target * target) - (hipX * hipX)));

        // 足裏の中心（押せる範囲の中心、SoleCenter と同じ）の、足首からの前後のずれ（平らな足）。
        var heelOnAnkle = new Vector3(0f, -(heelHalf.Y - overlap), heelHalf.Z - fighter.FootForwardOffset);
        var toeOnAnkle = heelOnAnkle + FootGeometry.ToeCenterOnHeel(heelHalf);
        var sole = SoleGeometry.FootPoints(0, 0, heelOnAnkle, Quaternion.Identity, heelHalf, 1, toeOnAnkle, Quaternion.Identity);
        var press = new Vector3[PressCorners.Length];
        for (var i = 0; i < press.Length; i++)
        {
            press[i] = sole[PressCorners[i]].Position;
        }

        var pressCenter = Average(press).Z;
        var delta = Math.Clamp(pressCenter + lead, 0f, 0.5f * sagittal);

        var height = MathF.Sqrt((sagittal * sagittal) - (delta * delta));
        var kappa = MathF.Acos(Math.Clamp(((sagittal * sagittal) - (a * a) - (b * b)) / (2f * a * b), -1f, 1f));
        var alpha = MathF.Asin(Math.Clamp(b * MathF.Sin(kappa) / sagittal, -1f, 1f));
        var phi = MathF.Atan2(delta, height);
        // X 軸まわりの回り: 正の角はぶら下がった線（−Y）の先を −Z（後ろ）へ回す。
        var thigh = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -(alpha - phi));
        var shin = Quaternion.CreateFromAxisAngle(Vector3.UnitX, kappa - alpha + phi);

        // 足首をまっすぐの形の位置へ戻す動き: まっすぐの形の足首は股の真下 a + b、曲げた形は股から (下へ height、後ろへ delta)。
        var shift = new Vector3(0f, height - (a + b), delta);
        return new LegPose(thigh, shin, shift, pressCenter);
    }

    /// <summary>体の重心（世界）。</summary>
    public Vector3 Com()
    {
        var sum = Vector3.Zero;
        foreach (var id in _all)
        {
            sum += World.GetState(id).Position * World.GetMass(id);
        }

        return sum / TotalMass;
    }

    /// <summary>体の重心の速さ（世界）。</summary>
    public Vector3 ComVelocity()
    {
        var sum = Vector3.Zero;
        foreach (var id in _all)
        {
            sum += World.GetState(id).LinearVelocity * World.GetMass(id);
        }

        return sum / TotalMass;
    }

    /// <summary>体全体の重心まわりの角運動量（世界）: 各部位の自転 I ω と、重心に対する並進の r × m v の和。</summary>
    public Vector3 AngularMomentum()
    {
        var com = Com();
        var velocity = ComVelocity();
        var sum = Vector3.Zero;
        foreach (var id in _all)
        {
            var s = World.GetState(id);
            sum += World.GetAngularMomentum(id) + Vector3.Cross(s.Position - com, (s.LinearVelocity - velocity) * World.GetMass(id));
        }

        return sum;
    }

    /// <summary>脚 <paramref name="leg"/> の鎖（剛体と関節の点、世界）。<see cref="LegStatics"/> がこの形で受け取る。</summary>
    public LegChainInfo Chain(int leg)
    {
        var l = Legs[leg];
        var pelvis = World.GetState(Pelvis);
        var thigh = World.GetState(l.Thigh);
        var heel = World.GetState(l.Heel);
        return new LegChainInfo(
            leg, Pelvis, l.Thigh, l.Shin, l.Heel, l.Toe,
            pelvis.Position + Vector3.Transform(l.HipOnPelvis, pelvis.Orientation),
            thigh.Position + Vector3.Transform(l.KneeOnThigh, thigh.Orientation),
            heel.Position + Vector3.Transform(l.AnkleOnHeel, heel.Orientation),
            heel.Position + Vector3.Transform(l.BallOnHeel, heel.Orientation));
    }

    /// <summary>股から足首までの、脚を伸ばし切った長さ [m]（生成の形 = 関節がすべて 0 で測る。腿の軸の横のずれを含む）。</summary>
    public float LegLength { get; }

    /// <summary>
    /// 左右の腿の間隔 [m]（2 × 股の横のずれ、<see cref="HumanoidRagdoll.HipPivotOffsetX"/>）: 脚を真下に下ろした時の足首の間隔。股の関節の点そのものは骨盤の真ん中（左右 0）にあり、
    /// 腿の箱が横へずれて付く（ファイターの体と同じ）ので、股の点の間隔ではなくこれが脚の幅。
    /// </summary>
    public float HipWidth { get; }

    /// <summary>足の剛体（かかと・つま先）の足裏の 8 つの角（世界）。</summary>
    public SolePoint[] SolePoints(int leg)
    {
        var l = Legs[leg];
        var heel = World.GetState(l.Heel);
        var toe = World.GetState(l.Toe);
        return SoleGeometry.FootPoints(leg, l.Heel, heel.Position, heel.Orientation, HeelHalf, l.Toe, toe.Position, toe.Orientation);
    }

    /// <summary>
    /// 足裏の 8 角（<see cref="SoleGeometry.FootPoints"/> の並び: 0–3 かかと、4–7 つま先）のうち、足首のトルクで押せる範囲の角: かかとの 4 角と、つま先の後ろの 2 角（母指球の線）。
    /// つま先の前の角は入れない: つま先は弱いサーボで 0 へ戻るだけで、母指球より前の圧力中心は足首では保てない（足がつま先の蝶番で転がってかかとが浮く）。
    /// </summary>
    public static ReadOnlySpan<int> PressCorners => [0, 1, 2, 3, 4, 6];

    /// <summary>足 <paramref name="leg"/> の押せる範囲の角（<see cref="PressCorners"/>、世界）。</summary>
    public Vector3[] PressPoints(int leg)
    {
        var all = SolePoints(leg);
        var corners = PressCorners;
        var points = new Vector3[corners.Length];
        for (var i = 0; i < corners.Length; i++)
        {
            points[i] = all[corners[i]].Position;
        }

        return points;
    }

    /// <summary>足裏の中心（押せる範囲の角 <see cref="PressCorners"/> の平均、世界）。足のアンカー・着地点・止まる点はこの点で言う。</summary>
    public Vector3 SoleCenter(int leg) => Average(PressPoints(leg));

    /// <summary>腕の箱（ファイターの組み立てでは長い軸が X = 横へ広げた形）を下ろした形の半分の寸法（長い軸を Y へ）。</summary>
    private static Vector3 Hanging(Vector3 half) => new(half.Y, half.X, half.Z);

    private static Vector3 Average(ReadOnlySpan<Vector3> points)
    {
        var sum = Vector3.Zero;
        foreach (var point in points)
        {
            sum += point;
        }

        return sum / points.Length;
    }

    /// <summary>
    /// 足 <paramref name="leg"/> の足裏の測り（部品 F1 の <see cref="FootSole.Summarize"/>）: 直前の物理の歩で床が足へかけた力・荷重・圧力中心・縁までの余裕。
    /// </summary>
    public SoleReading ReadSole(int leg, float dt)
    {
        var l = Legs[leg];
        var (forward, left) = FootSole.FootFrame(World.GetState(l.Heel).Orientation);
        var contacts = World.ContactForcesOn([l.Heel, l.Toe]);
        return FootSole.Summarize(contacts, [l.Heel, l.Toe], dt, Weight, forward, left);
    }

    /// <summary>
    /// 関節トルクの入口（ファイターの <c>ApplyJointTorque</c> と同じ: 子へ +、親へ − を <paramref name="dt"/> の間。体の中の力なので外の力は足さない）。
    /// </summary>
    public void ApplyJointTorque(int parent, int child, Vector3 torque, float dt)
    {
        if (!float.IsFinite(torque.X + torque.Y + torque.Z) || !(dt > 0f))
        {
            throw new ArgumentException("関節トルクと刻みは有限の値。", nameof(torque));
        }

        World.ApplyAngularImpulse(child, torque * dt);
        World.ApplyAngularImpulse(parent, -torque * dt);
    }
}
