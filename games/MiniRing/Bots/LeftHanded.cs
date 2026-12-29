using System.Numerics;
using MiniRing.Motion;

namespace MiniRing.Bots;

/// <summary>
/// 左利き: 武器の技・構え・守りは右手が主の形で書いてある。右手が使えず左手で武器を受け取った選手は、見える世界の左右を鏡に写して（<see cref="Sense"/>）同じ操作元に
/// 読ませ、出た指令を写し戻す（<see cref="Command"/>）。左手用の技の表・分岐は持たない。力・質量・速さは変えない（写すのは目標だけ）。
/// 面は、リングの中心を通る縦の面（ワールドの X を反転）。向きのヨーは符号が変わり、体のローカルの左右（X）も反転する。
/// 会場の地形・拾える物・危険な場所・組みの感覚・サンドバッグ・銃は写さず、見えないことにする（鏡の側では使わない。DEBT「左手で受けた武器」）。
/// </summary>
public static class LeftHanded
{
    /// <summary>左右の向きを反転する（ワールドの向き・体のローカルの点のどちらも X）。</summary>
    public static Vector3 Flip(Vector3 v) => v with { X = -v.X };

    /// <summary>
    /// 武器の向きの鏡。鏡に写した武器は、平たい面（武器のローカル Z）で左右対称なので、その面を入れ替えれば回転になる: M・R・S（M = X の反転、S = Z の反転）。
    /// 切っ先（+X）と刃（−Y）は、写した向きをそのまま指す。
    /// </summary>
    public static Quaternion Flip(Quaternion q) => Quaternion.Concatenate(HalfTurn, new Quaternion(q.X, -q.Y, -q.Z, q.W));

    private static readonly Quaternion HalfTurn = new(0f, 1f, 0f, 0f);

    private static Vector3 FlipFlat(Vector3 v) => v with { Z = -v.Z };

    public static FighterSense Sense(in FighterSense s)
    {
        var middle = 2f * s.Arena.Center.X;
        Vector3 At(Vector3 p) => p with { X = middle - p.X };
        GloveSense Glove(GloveSense g) => new(At(g.Position), Flip(g.Velocity));
        BodySense Body(BodySense b) => new(At(b.RightShoulder), At(b.LeftShoulder), At(b.Pelvis));
        BladeSense Blade(BladeSense b) => !b.Present ? b : b with
        {
            Hilt = At(b.Hilt), Tip = At(b.Tip), TipVelocity = Flip(b.TipVelocity),
            Point = b.Point is { } point ? At(point) : null, PointVelocity = Flip(b.PointVelocity),
        };
        WeaponSense Weapon(WeaponSense w) => !w.Held ? w : w with { Grip = At(w.Grip), Blade = Flip(w.Blade), OffHand = !w.OffHand };
        return s with
        {
            Self = new BodyFrame(At(s.Self.Origin), -s.Self.YawRadians),
            OpponentHead = At(s.OpponentHead), OpponentChest = At(s.OpponentChest), SelfHead = At(s.SelfHead), SelfChin = At(s.SelfChin),
            OpponentLeft = Glove(s.OpponentRight), OpponentRight = Glove(s.OpponentLeft), OpponentVelocity = Flip(s.OpponentVelocity),
            OpponentBody = Body(s.OpponentBody), SelfBody = Body(s.SelfBody),
            OpponentBlade = Blade(s.OpponentBlade), OpponentOffBlade = Blade(s.OpponentOffBlade),
            SelfWeapon = Weapon(s.SelfWeapon), SelfOffWeapon = Weapon(s.SelfOffWeapon),
            OpponentTargets = s.OpponentTargets?.Mirrored(s.Self.Origin, At),
            SelfVision = Eyes(s.SelfVision), OpponentVision = Eyes(s.OpponentVision),
            SelfLegLeft = Leg(s.SelfLegRight), SelfLegRight = Leg(s.SelfLegLeft),
            SelfLegOxygenLeft = s.SelfLegOxygenRight, SelfLegOxygenRight = s.SelfLegOxygenLeft,
            SelfBladeArmLeft = Arm(s.SelfBladeArmRight), SelfBladeArmRight = Arm(s.SelfBladeArmLeft),
            SelfBladeGripLeft = Grip(s.SelfBladeGripRight), SelfBladeGripRight = Grip(s.SelfBladeGripLeft),
            SelfLeftHanded = false, // 写した側では右手で持つ選手
            Grapple = null, Bag = null, Terrain = null, Prop = null, Hazards = null, SelfFirearm = null,
        };
    }

    public static FighterCommand Command(in FighterCommand c) => c with
    {
        MoveWorld = Flip(c.MoveWorld), FaceDirection = Flip(c.FaceDirection), Step = Flip(c.Step), HeadOffset = Flip(c.HeadOffset), TwistBias = -c.TwistBias,
        Left = HandOf(c.Right), Right = HandOf(c.Left), LeftLeg = LegOf(c.RightLeg), RightLeg = LegOf(c.LeftLeg),
        Stance = c.Stance is { } f ? new FootStance(-f.Length, f.Width, -f.RightToeDegrees, -f.LeftToeDegrees) : null,
        Gaze = null,
    };

    private static HandCommand HandOf(HandCommand h) => h with
    {
        TargetLocal = Flip(h.TargetLocal), Orientation = h.Orientation is { } q ? Flip(q) : null, ElbowTarget = h.ElbowTarget is { } e ? Flip(e) : null,
    };

    private static LegCommand? LegOf(LegCommand? leg) => leg is not { } l ? null : l with
    {
        TargetLocal = Flip(l.TargetLocal), KneeTargetLocal = l.KneeTargetLocal is { } k ? Flip(k) : null, KneeLocal = l.KneeLocal is { } p ? Flip(p) : null,
        KneeTwist = -l.KneeTwist, Orientation = l.Orientation is { } q ? new Quaternion(q.X, -q.Y, -q.Z, q.W) : null, // 足は左右の足が鏡どうし: 面の入れ替えは要らない
    };

    private static VisionState? Eyes(VisionState? v) => v is { } e ? new VisionState(e.Right, e.Left) : null;

    private static LegBody? Leg(LegBody? leg) => leg is { } l ? l with { Hip = Flip(l.Hip), RestKnee = Flip(l.RestKnee), AnkleToTip = Flip(l.AnkleToTip) } : null;

    private static BladeArm? Arm(BladeArm? arm) => arm is { } a ? a with { Shoulder = Flip(a.Shoulder) } : null;

    private static BladeGripSense? Grip(BladeGripSense? grip) => grip is not { } g ? null : g with
    {
        Pose = new BladeKeyPose(Flip(g.Pose.Grip), Flip(g.Pose.Orientation)),
        Support = g.Support is { } hand ? (hand == Hand.Left ? Hand.Right : Hand.Left) : null,
        GripLocal = FlipFlat(g.GripLocal), SupportOffset = g.SupportOffset is { } o ? FlipFlat(o) : null,
    };
}
