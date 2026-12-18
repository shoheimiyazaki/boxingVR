using System.Numerics;
using Aigis.Render;
using MiniRing.Bots;
using MiniRing.Motion;

namespace MiniRing.Studio;

/// <summary>目標の経路の編集と、同じ目標を体に送るプレビュー。</summary>
internal sealed class StudioPunchScene(MoveFile move, Hand lead) : IFighterControl
{
    private readonly StandGuard _guard = new();
    private float _time;
    private Vector3? _home;
    public MoveFile Saved { get; private set; } = move;
    public MoveFile Preview { get; private set; } = move;
    public bool Clamped { get; private set; }
    private int _drag = -1;
    public bool DurationDragging => _drag == 2;
    private Vector3 _planePoint;
    private Vector3 _planeNormal;
    private Vector3 _grabOffset;
    private static readonly Vector4 PathColor = new(.25f, .85f, 1f, 1f);
    private static readonly Vector4 HandleColor = new(1f, .7f, .2f, 1f);

    private Hand Hand => HandOf(Preview.Punch!);
    private Hand HandOf(PunchMove punch) => PunchBook.Default.MoveOf(PunchBook.Names[Saved.Id]).Lead ? lead : lead == Hand.Left ? Hand.Right : Hand.Left;
    private static Vector3 Guard(Hand hand, float reach) => new Vector3(hand.LocalSide() * .15f, .1f, .45f) * reach;
    private static Vector3 Aim(float reach) => new Vector3(0f, .1f, 1f) * reach;
    private static Vector3 Offset(BodyFrame frame, float reach) => frame.Rotate(new Vector3(1.3f * reach, 0, 0));

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        var command = _guard.Read(sense, dt);
        _home ??= sense.Self.Origin;
        var towardHome = _home.Value - sense.Self.Origin;
        towardHome.Y = 0f;
        var distance = towardHome.Length();
        var rules = MatchRules.Tv;
        var move = distance > rules.CornerArrive ? Vector3.Normalize(towardHome) * MathF.Min(1f, distance / rules.CornerSlowDown) * rules.RestWalk : Vector3.Zero;
        var spec = Saved.Punch!.ToSpec();
        _time = (_time + dt) % (spec.Duration + .6f);
        var hand = HandOf(Saved.Punch!);
        var target = spec.Evaluate(hand, MathF.Min(_time, spec.Duration), spec.Duration, Guard(hand, sense.ArmReach), Aim(sense.ArmReach), sense.ArmReach);
        var handCommand = new HandCommand(target, false);
        return hand == Hand.Left ? command with { MoveWorld = move, Left = handCommand } : command with { MoveWorld = move, Right = handCommand };
    }

    private static Vector3 World(Fighter fighter, Vector3 local) => fighter.Frame.LocalToWorld(local) + Offset(fighter.Frame, fighter.ArmReach);
    private static Vector3 Local(Fighter fighter, Vector3 world) => fighter.Frame.WorldToLocal(world - Offset(fighter.Frame, fighter.ArmReach));
    private Vector3[] Handles(Fighter fighter) =>
    [World(fighter, PunchHandles.Windup(Preview.Punch!, Hand, fighter.ArmReach)), World(fighter, PunchHandles.Through(Preview.Punch!, Hand, Guard(Hand, fighter.ArmReach), Aim(fighter.ArmReach), fighter.ArmReach))];

    public IEnumerable<DebugLine> Lines(Fighter fighter)
    {
        var reach = fighter.ArmReach;
        var samples = PunchPath.Sample(Preview.Punch!.ToSpec(), Hand, Guard(Hand, reach), Aim(reach), reach, 101);
        for (var i = 1; i < samples.Count; i++)
        {
            yield return new DebugLine(DisplaySpace.Standard.Point(World(fighter, samples[i - 1])), DisplaySpace.Standard.Point(World(fighter, samples[i])), PathColor);
        }
        foreach (var point in Handles(fighter))
        {
            var p = DisplaySpace.Standard.Point(point);
            var size = DisplaySpace.Standard.Length(.055f);
            yield return new DebugLine(p - Vector3.UnitX * size, p + Vector3.UnitX * size, HandleColor);
            yield return new DebugLine(p - Vector3.UnitY * size, p + Vector3.UnitY * size, HandleColor);
            yield return new DebugLine(p - Vector3.UnitZ * size, p + Vector3.UnitZ * size, HandleColor);
        }
    }

    public void Begin(Fighter fighter, Vector3 origin, Vector3 direction)
    {
        Clamped = false;
        var points = Handles(fighter);
        var pick = FeedbackPins.Pick(origin, direction, points.Select((p, i) => (i.ToString(System.Globalization.CultureInfo.InvariantCulture), p, 0f)));
        if (pick is not { } hit) { return; }
        _drag = int.Parse(hit.Part, System.Globalization.CultureInfo.InvariantCulture);
        _planePoint = hit.Center;
        _planeNormal = Vector3.Normalize(direction);
        _grabOffset = hit.Center - Intersection(origin, direction);
    }

    public void BeginDuration() { Clamped = false; _drag = 2; }

    public Vector3 HandleLocal(Fighter fighter, int handle) => Local(fighter, Handles(fighter)[handle]);

    // 診断用も窓と同じ光線の選択・ドラッグを通す。
    public void BeginAt(Fighter fighter, int handle, Vector3 destination)
    {
        var point = Handles(fighter)[handle];
        var delta = World(fighter, destination) - point;
        var axis = MathF.Abs(Vector3.Dot(Vector3.Normalize(delta == Vector3.Zero ? Vector3.UnitX : delta), Vector3.UnitY)) < .9f ? Vector3.UnitY : Vector3.UnitX;
        var direction = Vector3.Normalize(Vector3.Cross(delta == Vector3.Zero ? Vector3.UnitX : delta, axis));
        Begin(fighter, point - direction, direction);
    }

    public void DragTo(Fighter fighter, Vector3 local)
    {
        Drag(fighter, World(fighter, local) - _planeNormal, _planeNormal);
    }

    public void DragDuration(float fraction)
    {
        if (_drag != 2 || !float.IsFinite(fraction)) { return; }
        var range = PunchRanges.Duration;
        Clamped = fraction is < 0f or > 1f;
        Preview = Preview with { Punch = Preview.Punch! with { Duration = range.Min + (Math.Clamp(fraction, 0f, 1f) * (range.Max - range.Min)) } };
    }

    private Vector3 Intersection(Vector3 origin, Vector3 direction)
    {
        var denominator = Vector3.Dot(direction, _planeNormal);
        return MathF.Abs(denominator) < 1e-6f ? _planePoint : origin + direction * (Vector3.Dot(_planePoint - origin, _planeNormal) / denominator);
    }

    public void Drag(Fighter fighter, Vector3 origin, Vector3 direction)
    {
        if (_drag is < 0 or 2) { return; }
        var position = Local(fighter, Intersection(origin, direction) + _grabOffset);
        var punch = _drag == 0 ? PunchHandles.WithWindup(Preview.Punch!, Hand, fighter.ArmReach, position)
            : PunchHandles.WithThrough(Preview.Punch!, Hand, Guard(Hand, fighter.ArmReach), Aim(fighter.ArmReach), fighter.ArmReach, position);
        if (_drag == 0)
        {
            var constrained = PunchHandles.Windup(punch, Hand, fighter.ArmReach);
            Clamped = MathF.Abs(position.X - constrained.X) > 1e-5f || MathF.Abs(position.Y - constrained.Y) > 1e-5f;
        }
        else
        {
            var low = PunchHandles.Through(punch with { Overshoot = PunchRanges.Overshoot.Min }, Hand, Guard(Hand, fighter.ArmReach), Aim(fighter.ArmReach), fighter.ArmReach);
            var high = PunchHandles.Through(punch with { Overshoot = PunchRanges.Overshoot.Max }, Hand, Guard(Hand, fighter.ArmReach), Aim(fighter.ArmReach), fighter.ArmReach);
            var axis = high - low;
            var along = Vector3.Dot(position - low, axis);
            Clamped = along < 0f || along > axis.LengthSquared();
        }
        Preview = Preview with { Punch = punch };
    }

    public MoveFile? End()
    {
        if (_drag < 0) { return null; }
        _drag = -1;
        return Preview == Saved ? null : Preview;
    }

    public void MarkSaved(MoveFile move) => Saved = Preview = move;
}
