using System.Numerics;

namespace MiniRing.Training;

/// <summary>
/// 相手の見え方を、本物の相手の位置から <paramref name="shift"/> だけ手前へずらして渡す操作元（本物の相手は遠く、ボットには間合いの所に見える。試し斬りの竹を本物の相手の手前に立てるとき）。
/// ボットが相手として読む位置（頭・胸・両拳・両肩と腰）だけを動かす。相手の形（<see cref="FighterSense.OpponentTargets"/>）は渡さない（狙いを付けない）。
/// </summary>
public sealed class OpponentShifted(IFighterControl inner, Func<FighterSense, Vector3> shift) : IFighterControl
{
    public FighterCommand Read(in FighterSense sense, float dt)
    {
        var d = shift(sense);
        static GloveSense Moved(GloveSense g, Vector3 d) => g with { Position = g.Position + d };
        var body = sense.OpponentBody;
        var moved = sense with
        {
            OpponentHead = sense.OpponentHead + d,
            OpponentChest = sense.OpponentChest + d,
            OpponentLeft = Moved(sense.OpponentLeft, d),
            OpponentRight = Moved(sense.OpponentRight, d),
            OpponentBody = new BodySense(body.LeftShoulder + d, body.RightShoulder + d, body.Pelvis + d),
            OpponentTargets = null,
        };
        return inner.Read(moved, dt);
    }

    public void OnPunchLanded(Hand hand, float damage) => inner.OnPunchLanded(hand, damage);

    public void OnPunchTaken(in HitEvent hit) => inner.OnPunchTaken(hit);

    public void CarryOver(IFighterControl previous) => inner.CarryOver(previous);
}
