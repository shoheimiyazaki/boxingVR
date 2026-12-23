using System.Numerics;
using MiniRing.Weapons;

namespace MiniRing.Motion;

/// <summary>
/// VR で銃を持つときの写像（docs/FIREARMS.md §7。<b>実機では確かめていない</b>）: 手の向きがそのまま銃口の向き。引き金 = 引き金の手のトリガー、弾倉を落とす = B、
/// 空いた手のグリップ = 指を閉じる（腰の弾入れで弾倉・散弾を取り、口へ運び、動く部品をつかんで引く）。先台は、添えた手を銃身に沿って引いた分だけ下がる。
/// 照準の補助はしない。
/// </summary>
public static class VrFirearm
{
    /// <summary>コントローラの向き（ワールド）→ 銃の向きの目標（銃のローカル → 体フレーム）: 前 −Z → 銃口 −Y、上 +Y → 上 +X、右 +X → 右 +Z。</summary>
    public static Quaternion Orientation(Quaternion controller, in BodyFrame frame)
    {
        var up = frame.InverseRotate(Vector3.Transform(Vector3.UnitY, controller));
        var back = frame.InverseRotate(Vector3.Transform(Vector3.UnitZ, controller));
        var right = Vector3.Cross(up, back);
        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(new Matrix4x4(up.X, up.Y, up.Z, 0f, back.X, back.Y, back.Z, 0f, right.X, right.Y, right.Z, 0f, 0f, 0f, 0f, 1f)));
    }

    /// <summary>手の指令に、銃の指令を足す。空いた手が弾を持っている間・部品に届いている間は、握り（銃に添える）でなく指を閉じるとして読む。</summary>
    public static FighterCommand Apply(in FighterCommand command, in FirearmSense gun, in VrRawFrame frame, in FighterSense sense, bool offGrip)
    {
        var spec = gun.Spec;
        var off = gun.Main == Hand.Left ? Hand.Right : Hand.Left;
        var hand = command.For(off);
        var trigger = !frame.Focused ? 0f : gun.Main == Hand.Left ? frame.LeftTrigger : frame.RightTrigger;
        var atHandle = spec.SelfLoading && Vector3.Distance(gun.OffFist, gun.At(spec.Handle + new Vector3(0f, gun.Action * spec.Travel, 0f))) < FirearmSpec.HandReachOfPart;
        var atPouch = Vector3.Distance(gun.OffFist, gun.Pouch) < FirearmSpec.HandReachOfPouch;
        var fingers = offGrip && !gun.Supported && (gun.Carried != CarriedAmmo.None || atHandle || atPouch);
        var pulled = gun.Supported && !spec.SelfLoading
            ? Math.Clamp(-Vector3.Dot(sense.Self.LocalToWorld(hand.TargetLocal) - gun.At(spec.Support), gun.Forward) / MathF.Max(1e-3f, spec.Travel), 0f, 1f)
            : 0f;
        var firearm = new FirearmCommand(trigger, frame.Focused && frame.Buttons.B, fingers, pulled);
        hand = hand with { Grip = hand.Grip && !fingers, Orientation = gun.Supported ? hand.Orientation : null };
        return off == Hand.Left ? command with { Left = hand, Firearm = firearm } : command with { Right = hand, Firearm = firearm };
    }
}
