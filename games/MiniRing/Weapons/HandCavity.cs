using System.Collections.Concurrent;
using System.Numerics;

namespace MiniRing.Weapons;

/// <summary>
/// 握った拳が物を包んでいる所（指と掌の内側）: 手の格子（<see cref="WeaponHand"/>）の中心から見た箱。中に物のセルが 1 つも無い手は、何も握っていない。
/// 種類の表（柄の範囲・太さ）からではなく、実際に置く手の形から出すので、柄・銃の先台・椅子の柱・皿の縁を同じ式で見られる。
/// 傷の無い手の形で測る（手の傷で物を落とすのは、握る力の側の話: <see cref="Fighter.CanHoldWeapon"/>）。
/// </summary>
internal static class HandCavity
{
    private static readonly ConcurrentDictionary<(bool Along, Hand Hand, float Oblique, Quaternion Turn), (Vector3 Center, Vector3 HalfExtents)> Boxes = new();

    /// <summary>柄に沿う握り（<see cref="AlongGripHand"/>）の拳の内側。左右で同じ。</summary>
    public static (Vector3 Center, Vector3 HalfExtents) Along => Boxes.GetOrAdd((true, Hand.Right, 0f, Quaternion.Identity), static key =>
    {
        _ = new BareHandState().Placed(AlongGripHand.Pose, out var grid);
        return Inside(grid);
    });

    /// <summary>上から添える握り（<see cref="GripHand"/>）の拳の内側。<paramref name="turn"/> は手形ごと回して置く手（銃の添える手）の向き。</summary>
    public static (Vector3 Center, Vector3 HalfExtents) Above(Hand hand, float oblique, Quaternion turn) => Boxes.GetOrAdd((false, hand, oblique, turn), static key =>
    {
        var place = GripHand.Placement(key.Hand, key.Oblique);
        _ = new BareHandState().Placed(GripHand.Pose, out var grid, GripHand.Held(0f), key.Turn.IsIdentity ? place : p => Vector3.Transform(place(p), key.Turn));
        return Inside(grid);
    });

    /// <summary>手の組織を囲む箱から、指と掌の厚み（手の 1 セル）を除いた内側。</summary>
    private static (Vector3 Center, Vector3 HalfExtents) Inside(Aigis.Foundation.Voxels.VoxelGrid hand)
    {
        var (center, half) = hand.OccupiedBounds() ?? throw new InvalidOperationException("手の格子が空です。");
        return (center, half - new Vector3(HandSkeleton.Cell));
    }
}
