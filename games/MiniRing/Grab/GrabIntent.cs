using System.Numerics;

namespace MiniRing.Grab;

/// <summary>
/// 意図の操作の「掴む」（<see cref="FighterIntent.Grab"/>、掴みの段 G の段 5、docs/GRAB.md）を指令にする選択部。実行部はドリルと同じ
/// <see cref="PropHandling"/>・<see cref="GroundGrab"/>（CLAUDE.md §2: 意図 → 技の選択 → 目標の経路。§1.5: 実行部は一つ）。
/// <list type="bullet">
/// <item>拾える物（<see cref="Weapons.Weapon.IsProp"/>）を握っている間（武器を握っている間は武器の操作のまま）: 弱・強で、物の形から選んだ武器の型の弱・強（<see cref="PropHandling.Technique"/>）。掴むを押すと相手の胸を狙って投げる（<see cref="PropHandling.ThrowAt"/>）。何も押さなければ構えて歩く。</item>
/// <item>掴むを押している間（物を握っていない）: 手に取れる物（<see cref="FighterSense.Prop"/>）と倒れた相手の胸の近い方へ手を伸ばして握る。
/// 相手を掴んだら、強を押している間は持ち上げ（押さなければ低く持って）、方向へ引きずる。</item>
/// </list>
/// どちらでもなければ null（普段の操作へ任せる）。押した瞬間を見るので、1 歩ごとに必ず呼ぶ。
/// </summary>
public sealed class GrabIntent(FighterTuning tuning, GrabTuning? grab = null)
{
    private readonly PropHandling _props = new(tuning, grab);
    private readonly GroundGrab _ground = new(grab);
    private FighterIntent _previous;
    private PropTechnique? _swing;
    private float _swingClock;
    private bool _throwing;
    private bool _wasGrabbing;

    /// <summary>投げた後、掴むを一度離すまで掴みに行かない（押したままだと、投げたばかりの物へ手を伸ばす）。</summary>
    private bool _waitForRelease;

    /// <summary>今出している拾った物の技（無ければ null）。画面の隅に名前を出す。</summary>
    public PropTechnique? Current => _swing;

    /// <summary>
    /// 1 歩の指令。<paramref name="move"/> は意図の方向をワールドの水平へ直した歩く向き（大きさ 0..1）。
    /// </summary>
    public FighterCommand? Read(FighterIntent input, in FighterSense sense, Vector3 move, float dt)
    {
        var grabPressed = input.Grab && !_previous.Grab;
        var lightPressed = input.Light && !_previous.Light;
        var heavyPressed = input.Heavy && !_previous.Heavy;
        _previous = input;
        var face = sense.OpponentChest - sense.Self.Origin;

        if (sense.Prop is { Held: true } held && Weapons.Weapon.IsProp(held.Kind))
        {
            _wasGrabbing = false;
            if (_swing is null && !_throwing && (grabPressed || lightPressed || heavyPressed))
            {
                _throwing = grabPressed;
                _waitForRelease |= grabPressed;
                _swing = grabPressed ? null : _props.Technique(held.Kind, heavy: heavyPressed);
                _swingClock = 0f;
                _props.Reset();
            }

            if (_throwing)
            {
                // 投げは相手の胸を狙う経路（PropHandling.ThrowAt）。放した後は物を握っていないので、下の「握っていない」へ移る。
                _swingClock += dt;
                var thrown = _props.ThrowAt(sense, sense.OpponentChest, _swingClock, dt);
                _throwing = _swingClock < _props.ThrowSeconds;
                return thrown;
            }

            if (_swing is { } technique)
            {
                _swingClock += dt;
                var command = _props.Swing(sense, technique, _swingClock, face);
                if (_swingClock >= technique.Motion.Duration)
                {
                    _swing = null;
                }

                return command;
            }

            return _props.Guard(sense, held.Kind, face) with { MoveWorld = move };
        }

        if (sense.Prop is { Held: true })
        {
            return null; // 拾える物でない武器を握っている: 武器の操作のまま（掴むは効かない）
        }

        _swing = null;
        _throwing = false;
        if (_waitForRelease)
        {
            if (input.Grab)
            {
                return null;
            }

            _waitForRelease = false;
        }

        if (!input.Grab)
        {
            if (_wasGrabbing)
            {
                _ground.Reset();
                _props.Reset();
                _wasGrabbing = false;
            }

            return null;
        }

        _wasGrabbing = true;
        var grapple = sense.Grapple ?? default;
        if (grapple.HoldingLeft || grapple.HoldingRight)
        {
            var away = move.LengthSquared() > 1e-6f ? move : Vector3.Zero;
            return _ground.Hold(sense, face, lift: input.Heavy ? 1f : 0.5f, move: away);
        }

        var propDistance = sense.Prop is { } prop ? Vector3.Distance(prop.Grip, sense.Self.Origin) : float.PositiveInfinity;
        var bodyDistance = sense.OpponentDowned ? Vector3.Distance(sense.OpponentChest, sense.Self.Origin) : float.PositiveInfinity;
        if (float.IsPositiveInfinity(propDistance) && float.IsPositiveInfinity(bodyDistance))
        {
            return null;
        }

        return propDistance <= bodyDistance
            ? _props.PickUp(sense, dt)
            : _ground.Reach(sense, sense.OpponentChest, GrabTouch.Of(sense.Grapple), dt);
    }
}
