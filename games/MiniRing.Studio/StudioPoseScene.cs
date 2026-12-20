using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Studio;

/// <summary>
/// 静止した構えの編集（scene = pose）。握りの手の目標（体フレーム、腕の長さ = 1）と刀の向き（方位角・仰角）だけを入力に渡して止まる
/// （<c>holdpose</c> と同じ目標。姿勢は書かない。体がバネで追う）。左ドラッグ: 握り（橙）は手の目標を動かし、切っ先（水色）は刀の向きを変える。
/// 動かした差分は画面に向かう面の上で測り、体フレームの回転だけで目標へ足す（見えている刀の位置が基準で、体が遅れても指がずれない）。
/// </summary>
internal sealed class StudioPoseScene(SwordPose initial) : IFighterControl
{
    private SwordPose _pose = initial;
    private int _drag = -1; // 0 = 握り、1 = 切っ先
    private Vector3 _planePoint;
    private Vector3 _planeNormal;
    private Vector3 _lastHit;
    private static readonly Vector4 GripColor = new(1f, .7f, .2f, 1f);
    private static readonly Vector4 TipColor = new(.25f, .85f, 1f, 1f);

    public SwordPose Current => Volatile.Read(ref _pose);

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        var toOpponent = sense.OpponentChest - sense.Self.Origin;
        toOpponent.Y = 0f;
        var face = toOpponent.LengthSquared() > 1e-6f ? Vector3.Normalize(toOpponent) : sense.Self.Forward;
        return MotionImitation.ToCommand(Current.Frame(SwordForms.KatanaSpacing), sense, face, 0f, 0f, 0.5f) with { MoveWorld = Vector3.Zero };
    }

    /// <summary>見えている握りの位置と切っ先（物理の座標）。武器を持っていなければ null。</summary>
    public static (Vector3 Grip, Vector3 Tip)? Points(BoxingGame game)
    {
        if (game.WeaponOf(game.Player) is not { } sword) { return null; }
        var state = game.World.GetState(sword.Body.BodyId);
        return (state.Position, state.Position + Vector3.Transform(Weapon.TipOf(sword.Kind), state.Orientation));
    }

    public static IEnumerable<DebugLine> Lines(BoxingGame game)
    {
        if (Points(game) is not { } points) { yield break; }
        foreach (var (point, color) in new[] { (points.Grip, GripColor), (points.Tip, TipColor) })
        {
            var p = DisplaySpace.Standard.Point(point);
            var size = DisplaySpace.Standard.Length(.06f);
            yield return new DebugLine(p - Vector3.UnitX * size, p + Vector3.UnitX * size, color);
            yield return new DebugLine(p - Vector3.UnitY * size, p + Vector3.UnitY * size, color);
            yield return new DebugLine(p - Vector3.UnitZ * size, p + Vector3.UnitZ * size, color);
        }
    }

    public void Begin(BoxingGame game, Vector3 origin, Vector3 direction)
    {
        if (Points(game) is not { } points) { return; }
        var pick = FeedbackPins.Pick(origin, direction, [("0", points.Grip, 0f), ("1", points.Tip, 0f)]);
        if (pick is not { } hit) { return; }
        _drag = int.Parse(hit.Part, CultureInfo.InvariantCulture);
        _planePoint = hit.Center;
        _planeNormal = Vector3.Normalize(direction);
        _lastHit = Intersection(origin, direction);
    }

    public void Drag(BoxingGame game, Vector3 origin, Vector3 direction)
    {
        if (_drag < 0 || Points(game) is not { } points) { return; }
        var hit = Intersection(origin, direction);
        var delta = hit - _lastHit;
        _lastHit = hit;
        var frame = game.Player.Frame;
        var pose = Current;
        if (_drag == 0)
        {
            var local = frame.WorldToLocal(points.Grip + delta) - frame.WorldToLocal(points.Grip); // 回転だけの差分
            pose = pose with { Hand = pose.Hand + (local / game.Player.ArmReach) };
        }
        else
        {
            var aim = Vector3.Normalize(points.Tip + delta - points.Grip);
            var local = Vector3.Normalize(frame.InverseRotate(aim));
            pose = pose with { Azimuth = MathF.Atan2(local.X, local.Z), Elevation = MathF.Asin(Math.Clamp(local.Y, -1f, 1f)) };
        }
        Volatile.Write(ref _pose, pose);
    }

    /// <summary>離した。動かしていたなら、そのときの姿勢（保存してよい）。</summary>
    public SwordPose? End()
    {
        if (_drag < 0) { return null; }
        _drag = -1;
        return Current;
    }

    private Vector3 Intersection(Vector3 origin, Vector3 direction)
    {
        var denominator = Vector3.Dot(direction, _planeNormal);
        return MathF.Abs(denominator) < 1e-6f ? _planePoint : origin + direction * (Vector3.Dot(_planePoint - origin, _planeNormal) / denominator);
    }
}

/// <summary>構え 1 つ: 握りの手（体フレーム、腕の長さ = 1、+X が左）と刀の向き（方位角: 正 = 左、仰角: 正 = 上 [rad]）。<c>holdpose --pose</c> と同じ数。</summary>
internal sealed record SwordPose(Vector3 Hand, float Azimuth, float Elevation)
{
    public static SwordPose Default => new(new Vector3(0.15f, 0.55f, 0.45f), 1.2f, -0.3f);

    public MotionFrame Frame(float spacing) => SwordForms.Block(Hand, SwordForms.Direction(Azimuth, Elevation), -Vector3.UnitY, spacing);

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Hand.X:0.00},{Hand.Y:0.00},{Hand.Z:0.00},{Azimuth:0.00},{Elevation:0.00}");

    public static SwordPose Parse(string text)
    {
        var v = text.Split(',').Select(x => float.Parse(x.Trim(), CultureInfo.InvariantCulture)).ToArray();
        return v.Length == 5 ? new SwordPose(new Vector3(v[0], v[1], v[2]), v[3], v[4]) : throw new FormatException("x,y,z,方位角,仰角 の 5 つの数が要ります。");
    }
}
