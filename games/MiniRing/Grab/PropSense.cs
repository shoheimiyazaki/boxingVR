using System.Numerics;
using MiniRing.Weapons;

namespace MiniRing.Grab;

/// <summary>
/// 手に取れる物の見え方（掴みの段 G、docs/GRAB.md）: 自分が握っている物、無ければいちばん近い、誰も握っていない物（拾える物も、床に落ちた武器も同じ）。
/// 読むだけで、体の物理には響かない。
/// </summary>
/// <param name="Kind">物の種類（形を作る鍵。どの技で振るかは形の量から選ぶ: <see cref="NearestWeapon"/>）。</param>
/// <param name="Grip">片手で握る所（ワールド）。</param>
/// <param name="Center">物の中心（ワールド）。</param>
/// <param name="Velocity">物の中心の速さ（ワールド）。</param>
/// <param name="GapLeft">左の拳の中心から、いちばん近い握れる所までの距離が、床の物を握れる距離（<see cref="FighterTuning.FloorGraspReach"/>）をどれだけ超えているか [m]。0 以下なら握れば持てる。</param>
/// <param name="GapRight">右の拳の同じ量 [m]。</param>
/// <param name="Held">自分が握っているか。</param>
public readonly record struct PropSense(WeaponKind Kind, Vector3 Grip, Vector3 Center, Vector3 Velocity, float GapLeft, float GapRight, bool Held)
{
    /// <summary>手の感覚（<see cref="GroundGrab.Reach(in FighterSense, Vector3, GrabTouch, float, GrabHands, float)"/> へ渡す形）。</summary>
    public GrabTouch Touch => new(false, Held, GapLeft, GapRight);
}
