using System.Numerics;
using MiniRing.Bots;

namespace MiniRing;

/// <summary>
/// 銃を握っているときの意図操作（docs/FIREARMS.md §7）: 強 = 撃つ、弱 = 狙ったまま構える、掴む = 込める。足・ステップ・回避の頭の動きは普段の意図操作のまま。
/// 構え・照準・込める手順はボットと同じ <see cref="GunHandling"/>。空で撃とうとすれば込め、撃てない間に近い相手へは銃で打つ。
/// </summary>
public sealed class FirearmIntent
{
    /// <summary>撃てない間、これより近い相手には銃で打つ [m]。</summary>
    private const float StrikeRange = 1f;

    /// <summary>撃つのをやめてからも狙いを保つ時間 [s]。</summary>
    private const float AimHold = 0.8f;

    private readonly GunHandling _handling = new();
    private float _aim;
    private bool _reload;

    public GunHandling Handling => _handling;

    /// <summary>1 歩ぶんの指令。<paramref name="motion"/> は足と頭の指令（普段の意図操作から。手は使わない）。</summary>
    public FighterCommand Read(in FighterIntent input, in FighterSense sense, in FirearmSense gun, in FighterCommand motion, float dt)
    {
        _aim = input.Heavy || input.Light ? AimHold : _aim - dt;
        var empty = GunHandling.Empty(gun);
        var full = gun.Full;
        // 押せば満ちるまで込め続ける。撃とうとすれば（弾があれば）途中でやめる。
        _reload = !full && (_reload || input.Grab || (empty && input.Heavy)) && !(input.Heavy && (GunHandling.Loaded(gun) || GunHandling.PartLoaded(gun)));
        var ready = GunHandling.Loaded(gun);
        var distance = ((sense.OpponentChest - sense.Self.Origin) with { Y = 0f }).Length();
        FighterCommand held;
        if (input.Heavy && !ready && distance < StrikeRange)
        {
            held = _handling.Strike(sense, gun, Vector3.Lerp(sense.OpponentChest, sense.OpponentHead, 0.8f), sense.OpponentRight.Position, motion.MoveWorld, motion.FaceDirection, dt);
        }
        else
        {
            var aim = _aim > 0f ? sense.OpponentChest : (Vector3?)null;
            held = _handling.Drive(sense, gun, new GunIntent(aim, input.Heavy, _reload, Tolerance: 0.2f), motion.MoveWorld, motion.FaceDirection, dt);
        }

        return held with { HeadOffset = held.HeadOffset + motion.HeadOffset, Step = motion.Step };
    }
}
