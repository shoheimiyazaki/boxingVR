using System.Numerics;
using MiniRing.Break;

namespace MiniRing;

/// <summary>腕と胴の形を、腕の通り道を決める側（<see cref="ArmClearance"/>）へ見せる口。読むだけで、体は動かさない。</summary>
public sealed partial class Fighter
{
    /// <summary>
    /// 指令 <paramref name="command"/> のときの腕の骨組み: 肩・拳の目標（<see cref="DriveArms"/> が腕へ渡すのと同じ点。柄を握る手は手首の点、柄に添えた手は利き手の目標から決まる点）・骨の長さ。
    /// 折れた・切れた腕は null。
    /// </summary>
    internal ArmView? ArmFor(Hand side, in FighterCommand command)
    {
        var arm = _arms[(int)side];
        if (arm.Severed)
        {
            return null;
        }

        var frame = Frame;
        var hand = command.For(side);
        var goal = hand.TargetLocal;
        var follows = false;
        if (arm.Support is { Socket: not null } support && arm.SlideSpan is null)
        {
            var main = command.For(support.Main);
            follows = true;
            goal = main.TargetLocal + HandleToWrist(arm.SocketOn(support.GripLocal, handle: true) - support.MainGrip, support.Body, main.Orientation, frame);
        }
        else if (arm.Support is { } sliding && arm.SlideSpan is not null)
        {
            goal += HandleToWrist(arm.SocketOn(Vector3.Zero, handle: true), sliding.Body, null, frame);
        }
        else if (arm.Held is { } handle && (handle.Socket is not null || arm.SlideSpan is not null) && !arm.Glove)
        {
            goal += HandleToWrist(arm.SocketOn(handle.GripLocal, handle: true) - handle.GripLocal, handle.Body, hand.Orientation, frame);
        }

        var half = HalfExtents;
        return new ArmView(arm.ShoulderPosition(_world, Parts.Chest), frame.LocalToWorld(goal), arm.UpperLength, arm.LowerLength,
            (half.UpperArm.Y + half.UpperArm.Z) * 0.5f, (half.Forearm.Y + half.Forearm.Z) * 0.5f, follows);
    }

    /// <summary>この手が武器の柄を握っている（利き手か添えた手。はめる武器・グローブは手が空いている）。</summary>
    internal bool Grips(Hand side) => _arms[(int)side] is { Glove: false } arm && (arm.Held is not null || arm.Support is not null);

    /// <summary>いまの腕の肩・肘・拳（ワールド）。折れた・切れた腕は null。</summary>
    internal (Vector3 Shoulder, Vector3 Elbow, Vector3 Hand)? ArmNow(Hand side)
        => _arms[(int)side].Severed ? null : (ShoulderPosition(side), ElbowPosition(side), _arms[(int)side].GlovePosition(_world));

    /// <summary>腕が避ける胴・頭・腿の形（部位の箱に内接する楕円柱。頭は楕円体）。</summary>
    internal IEnumerable<BodySolid> TrunkSolids()
    {
        var parts = new List<(int Id, bool Round)> { (Parts.Pelvis, false), (Parts.Chest, false), (Parts.Head, true), (Parts.LeftThigh, false), (Parts.RightThigh, false) };
        if (Parts.Abdomen is { } abdomen)
        {
            parts.Add((abdomen, false));
        }

        foreach (var (id, round) in parts)
        {
            var state = _world.GetState(id);
            yield return new BodySolid(state.Position, state.Orientation, HalfExtentsOf(id), round);
        }
    }
}
