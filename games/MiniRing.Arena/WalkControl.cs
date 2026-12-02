using System.Numerics;

namespace MiniRing.Arena;

/// <summary>
/// ただ歩く（拳は構えたまま）。歩き方の動画・観測用（<c>video --red walk</c>）: 進む向きが <see cref="TurnSeconds"/> で 1 周し、体は進む向きを向く。
/// 止まる・また歩き出すを見るため、<see cref="RestEvery"/> 秒ごとに <see cref="RestSeconds"/> 秒だけ止まる。
/// </summary>
internal sealed class WalkControl : IFighterControl
{
    public const float TurnSeconds = 12f;
    public const float RestEvery = 6f;
    public const float RestSeconds = 1.5f;

    private float _clock;

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        _clock += dt;
        var heading = 2f * MathF.PI * _clock / TurnSeconds;
        var direction = new Vector3(MathF.Sin(heading), 0f, MathF.Cos(heading));
        var resting = (_clock % RestEvery) > RestEvery - RestSeconds;
        var reach = sense.ArmReach;
        return new FighterCommand(resting ? Vector3.Zero : direction, direction,
            new HandCommand(AiControl.Guard(Hand.Left, reach), false),
            new HandCommand(AiControl.Guard(Hand.Right, reach), false));
    }
}
