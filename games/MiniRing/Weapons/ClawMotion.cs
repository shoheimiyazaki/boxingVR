using System.Numerics;

namespace MiniRing.Weapons;

/// <summary>左右で独立した鎌の経路を再生し、毎歩の線分目標を出す。</summary>
public sealed class ClawMotion
{
    private ClawStroke? _stroke;
    private BodyFrame _origin;
    private float _elapsed;
    private bool _pressed;

    public bool Active => _stroke is not null;

    /// <summary>いまの振りの体の拍子（<see cref="ClawStroke.Swing"/>。振っていなければ 0）。直前の <see cref="Read"/> で出した目標の時刻の値。</summary>
    public float Swing { get; private set; }

    /// <summary>いまの振りの残り 0..1（始めは 1、振っていなければ 0）。</summary>
    public float Remaining => _stroke is { } s ? Math.Clamp(1f - (_elapsed / s.Duration), 0f, 1f) : 0f;

    /// <summary>いま溜めの区間か（振る面をまだ決めきっていない）。</summary>
    public bool Loading => _stroke is { } s && _elapsed < s.LoadTime;

    /// <summary>いま振り抜きの区間か（<see cref="ClawStroke.Driving"/>）。</summary>
    public bool Driving { get; private set; }

    public HandCommand Read(Hand hand, bool pressed, bool sweep, in FighterSense sense, Vector3 aimWorld, float dt,
        float drive = 0.31f, float windup = 1f, bool draw = false, ClawCylinder? cylinderWorld = null,
        float load = ClawStroke.DefaultLoad, float recover = ClawStroke.DefaultRecover, bool track = false, float floorGap = 0f)
    {
        var start = pressed && !_pressed && _stroke is null;
        if (start)
        {
            _elapsed = 0f;
        }

        // 溜めの間は、振る面を相手の今の位置へ合わせ直せる（track）。振り抜きに入ったら世界に固定した面のまま。
        if (start || (track && _stroke is { } loading && _elapsed < loading.LoadTime))
        {
            _origin = sense.Self;
            _stroke = ClawStroke.Create(hand, sense.ArmReach, _origin.WorldToLocal(aimWorld), sweep, drive, windup, draw,
                cylinderWorld is { } c ? c with { Axis = _origin.InverseRotate(c.Axis) } : null, load, recover);
        }

        _pressed = pressed;
        if (_stroke is not { } stroke)
        {
            Swing = 0f;
            Driving = false;
            return OffFloor(ClawStroke.Guard(hand, sense.ArmReach), sense, floorGap).ToCommand(hand);
        }

        Swing = stroke.Swing(_elapsed);
        Driving = stroke.Driving(_elapsed);

        var self = sense.Self;
        var guard = ClawStroke.Guard(hand, sense.ArmReach);
        var recovery = new ClawSegment(_origin.WorldToLocal(self.LocalToWorld(guard.Root)), _origin.WorldToLocal(self.LocalToWorld(guard.Tip)),
            _origin.InverseRotate(self.Rotate(guard.Normal)));
        var blade = stroke.Sample(_elapsed, recovery);
        _elapsed += dt;
        if (_elapsed >= stroke.Duration)
        {
            _stroke = null;
        }

        return OffFloor(new ClawSegment(self.WorldToLocal(_origin.LocalToWorld(blade.Root)), self.WorldToLocal(_origin.LocalToWorld(blade.Tip)),
            self.InverseRotate(_origin.Rotate(blade.Normal))), sense, floorGap).ToCommand(hand);
    }

    /// <summary>刃を床から <paramref name="gap"/> [腕の長さ] より上に保つ（0 以下・床が分からなければそのまま）。</summary>
    private static ClawSegment OffFloor(in ClawSegment blade, in FighterSense sense, float gap) =>
        gap > 0f && sense.SelfFloor is { } floor ? blade.Above(floor + (gap * sense.ArmReach) - sense.Self.Origin.Y) : blade;
}
