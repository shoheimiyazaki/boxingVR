using System.Numerics;

namespace MiniRing.Arena;

/// <summary>
/// 走っては止まる（<c>video --red dash --red-char galva</c>）: リングの中の点を（相手の立つ側を避けて）順に、全力で走って着いたら少し止まる。足の運び（走り出し・走り・止まり・向きの変え）を見るため。
/// 種も乱数も使わない。相手は見ない。
/// </summary>
internal sealed class DashControl : IFighterControl
{
    private static readonly Vector2[] Points = [new(1.4f, -0.3f), new(-1.4f, -1.4f), new(1.4f, -1.4f), new(-1.4f, -0.3f)];

    private const float Arrive = 0.35f;
    private const float RestSeconds = 0.7f;

    /// <summary>始めの両者の真ん中（リングの中心はワールドの原点ではない）。点はここから測る。</summary>
    private Vector2? _center;
    private int _next;
    private float _rest;

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        _center ??= 0.5f * new Vector2(sense.Self.Origin.X + sense.OpponentChest.X, sense.Self.Origin.Z + sense.OpponentChest.Z);
        var goal = _center.Value + Points[_next % Points.Length];
        var to = new Vector3(goal.X - sense.Self.Origin.X, 0f, goal.Y - sense.Self.Origin.Z);
        var distance = to.Length();
        if (_rest <= 0f && distance < Arrive)
        {
            _next++;
            _rest = RestSeconds;
        }

        _rest -= dt;
        var direction = distance > 1e-3f ? to / distance : sense.Self.Forward;
        var reach = sense.ArmReach;
        return new FighterCommand(_rest > 0f ? Vector3.Zero : direction, direction,
            new HandCommand(AiControl.Guard(Hand.Left, reach), false),
            new HandCommand(AiControl.Guard(Hand.Right, reach), false));
    }
}
