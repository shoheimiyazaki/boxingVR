using MiniRing.Characters;
using MiniRing.Training;

namespace MiniRing.Studio;

/// <summary>BagSession と同じ初期条件と物理刻みで、窓の袋打ちを進める。</summary>
internal sealed class StudioBagPlayback
{
    private readonly BagWorkControl _control;
    private readonly BagMeter _meter = new();
    private int _steps;
    private bool _finished;

    public StudioBagPlayback(FighterCharacter fighter, string combo, float seconds, int seed)
    {
        _control = new BagWorkControl(fighter.Style, [new BagRound(combo, seconds)], seed);
        Game = new BoxingGame(seed: seed, corners: BagSession.Corners(_control, fighter.Build));
    }

    public BoxingGame Game { get; }
    public bool Finished => _finished;
    public IReadOnlyList<BagPunch> Punches => _meter.Punches;
    public IReadOnlyDictionary<MiniRing.Bots.Technique, int> Thrown => _control.Bots.Where(b => b is not null)
        .SelectMany(b => b!.Stats.Techniques).GroupBy(p => p.Key).ToDictionary(g => g.Key, g => g.Sum(p => p.Value.Thrown));

    public void Step()
    {
        if (_finished) { return; }
        Game.Step(default, BagSession.Dt);
        var time = ++_steps * BagSession.Dt;
        _meter.Observe(Game, Game.Cpu, _control, time);
        if (time >= _control.TotalSeconds)
        {
            _meter.Flush(Game.Bag!.Spec.Mass);
            _finished = true;
        }
    }
}
