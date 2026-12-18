using System.Numerics;

namespace MiniRing;

/// <summary>通常の体に付ける、攻撃しないスパーリング用入力。</summary>
public enum DummyMode { Still, Guard, Evade }

public sealed class DummyControl : IFighterControl
{
    private readonly DummyMode _mode;
    private readonly StandGuard _stand;
    private readonly IntentControl _evade = new();
    private bool _pressed;

    public DummyControl(DummyMode mode)
    {
        if (!Enum.IsDefined(mode)) { throw new ArgumentOutOfRangeException(nameof(mode)); }
        _mode = mode;
        _stand = new StandGuard(mode == DummyMode.Guard ? GuardPosture.HighGuard : GuardPosture.Upright);
    }

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        if (_mode != DummyMode.Evade) { return _stand.Read(in sense, dt); }
        // 意図操作の回避選択と DefenseBook の経路を共有する。攻撃ボタンは押さない。
        _pressed = !_pressed && _evade.CurrentDefense == Bots.Defense.None;
        _evade.Input = new FighterIntent(Vector2.UnitY, Evade: _pressed);
        return _evade.Read(in sense, dt) with { MoveWorld = Vector3.Zero, Step = Vector3.Zero };
    }
}
