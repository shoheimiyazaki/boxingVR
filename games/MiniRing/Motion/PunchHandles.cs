using System.Numerics;
using MiniRing.Bots;

namespace MiniRing.Motion;

/// <summary>拳の経路パラメーターと体フレーム上の編集点を相互に変換する。</summary>
public static class PunchHandles
{
    public static Vector3 Windup(PunchMove move, Hand hand, float reach)
        => PunchPath.Windup(hand, move.Lateral, move.Low, reach);

    public static PunchMove WithWindup(PunchMove move, Hand hand, float reach, Vector3 position)
    {
        Check(reach, position);
        return move with
        {
            Lateral = Math.Clamp(((position.X / reach * hand.LocalSide()) - 0.2f) / 0.6f, PunchRanges.Lateral.Min, PunchRanges.Lateral.Max),
            Low = Math.Clamp(((-position.Y / reach) - 0.1f) / 0.5f, PunchRanges.Low.Min, PunchRanges.Low.Max),
        };
    }

    public static Vector3 Through(PunchMove move, Hand hand, Vector3 guard, Vector3 aim, float reach)
        => move.ToSpec().Evaluate(hand, PunchSpec.ArrivalShare * move.Duration, move.Duration, guard, aim, reach);

    public static PunchMove WithThrough(PunchMove move, Hand hand, Vector3 guard, Vector3 aim, float reach, Vector3 position)
    {
        Check(reach, position);
        Check(reach, aim);
        var start = Through(move with { Overshoot = 0f }, hand, guard, aim, reach);
        var delta = Through(move with { Overshoot = 1f }, hand, guard, aim, reach) - start;
        var lengthSquared = delta.LengthSquared();
        if (lengthSquared < 1e-12f) { return move; }
        return move with { Overshoot = Math.Clamp(Vector3.Dot(position - start, delta) / lengthSquared, PunchRanges.Overshoot.Min, PunchRanges.Overshoot.Max) };
    }

    private static void Check(float reach, Vector3 position)
    {
        if (!float.IsFinite(reach) || reach <= 0 || !float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z))
        {
            throw new ArgumentException("位置と腕の長さは有限の値が必要です");
        }
    }
}
