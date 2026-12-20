using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Motion;

namespace MiniRing.Studio;

/// <summary>キーと押下（Blender と同じ）: G 移動・R 回転・X/Y/Z 軸の固定・左クリック/Enter 決定・右クリック/Esc 取消。</summary>
internal readonly record struct PoseKeys(bool Grab, bool Rotate, bool X, bool Y, bool Z, bool Confirm, bool Cancel);

/// <summary>
/// 静止した構えの編集（scene = pose）。握りの手の目標を 6 自由度（位置 3 + 向き 3）で渡して止まる（<c>holdpose</c> と同じ目標。姿勢は書かない。
/// 体がバネで追う）。操作は Blender と同じ: 左クリックで握りを選び、G で移動・R で回転（X / Y / Z で体の軸に固定、もう一度押すと外す）、
/// 左クリック / Enter で決定、右クリック / Esc で取り消す。動かす量は画面の上で測り、体フレームへは回転だけで写す（体が遅れても指がずれない）。
/// </summary>
internal sealed class StudioPoseScene(SwordPose initial) : IFighterControl
{
    public enum Mode { None, Grab, Rotate }

    private SwordPose _pose = initial;
    private SwordPose _start = initial;
    private Vector3 _gripWorld;
    private Vector3 _startHit;
    private bool _hasStartHit;
    private Vector2 _startPixel;
    private Vector3 _viewDirection;
    private int _axis = -1; // 0 = X（左）、1 = Y（上）、2 = Z（前）、体フレーム
    private static readonly Vector4[] AxisColors = [new(1f, .3f, .3f, 1f), new(.4f, 1f, .4f, 1f), new(.4f, .6f, 1f, 1f)];

    public SwordPose Current => Volatile.Read(ref _pose);
    public bool Selected { get; private set; }
    public Mode Active { get; private set; }
    public string AxisName => _axis switch { 0 => "X", 1 => "Y", 2 => "Z", _ => "" };

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        var toOpponent = sense.OpponentChest - sense.Self.Origin;
        toOpponent.Y = 0f;
        var face = toOpponent.LengthSquared() > 1e-6f ? Vector3.Normalize(toOpponent) : sense.Self.Forward;
        return MotionImitation.ToCommand(Current.Frame(SwordForms.KatanaSpacing), sense, face, 0f, 0f, 0.5f) with { MoveWorld = Vector3.Zero };
    }

    /// <summary>見えている握りの位置（物理の座標）。武器を持っていなければ null。</summary>
    public static Vector3? Grip(BoxingGame game)
    {
        if (game.WeaponOf(game.Player) is not { } sword) { return null; }
        return game.World.GetState(sword.Body.BodyId).Position;
    }

    public IEnumerable<DebugLine> Lines(BoxingGame game)
    {
        if (Grip(game) is not { } grip) { yield break; }
        var frame = game.Player.Frame;
        var pose = Current;
        var size = DisplaySpace.Standard.Length(Selected ? .3f : .2f);
        var origin = DisplaySpace.Standard.Point(grip);
        for (var i = 0; i < 3; i++)
        {
            var color = Selected ? AxisColors[i] : AxisColors[i] * new Vector4(.55f, .55f, .55f, 1f);
            var direction = DisplaySpace.Standard.Point(grip + frame.Rotate(Vector3.Transform(AxisVector(i), pose.Orientation))) - origin;
            yield return new DebugLine(origin, origin + (Vector3.Normalize(direction) * size), color);
        }
        if (Active != Mode.None && _axis >= 0) // 固定した軸の長い線（体フレーム）
        {
            var line = frame.Rotate(AxisVector(_axis)) * 3f;
            yield return new DebugLine(DisplaySpace.Standard.Point(_gripWorld - line), DisplaySpace.Standard.Point(_gripWorld + line), AxisColors[_axis]);
        }
    }

    /// <summary>左クリック。操作の最中なら決定（true を返す）、でなければ握りの選択（空を押すと選択を外す）。</summary>
    public bool Click(BoxingGame game, Vector3 origin, Vector3 direction)
    {
        if (Active != Mode.None) { Active = Mode.None; return true; }
        Selected = Grip(game) is { } grip && FeedbackPins.Pick(origin, direction, [("0", grip, 0f)]) is not null;
        return false;
    }

    public void Begin(Mode mode, BoxingGame game, Vector2 pixel, Vector3 direction)
    {
        if (!Selected || Grip(game) is not { } grip) { return; }
        Active = mode;
        _axis = -1;
        _start = Current;
        _gripWorld = grip;
        _startPixel = pixel;
        _viewDirection = Vector3.Normalize(direction);
        _hasStartHit = false; // 次の Update の光線で決める
    }

    public void SetAxis(int axis)
    {
        if (Active == Mode.None) { return; }
        _axis = _axis == axis ? -1 : axis;
        Volatile.Write(ref _pose, _start);
        _hasStartHit = false;
    }

    public void Cancel()
    {
        if (Active == Mode.None) { return; }
        Volatile.Write(ref _pose, _start);
        Active = Mode.None;
    }

    /// <summary>光線（物理の座標）と握りの画面上の位置から、今の操作の結果を目標へ反映する。</summary>
    public void Update(BoxingGame game, Vector3 origin, Vector3 direction, Vector2 pixel, Vector2 gripPixel)
    {
        if (Active == Mode.None) { return; }
        var frame = game.Player.Frame;
        if (Active == Mode.Grab)
        {
            var hit = _axis < 0 ? OnViewPlane(origin, direction) : OnAxis(origin, direction, frame.Rotate(AxisVector(_axis)));
            if (!_hasStartHit) { (_startHit, _hasStartHit) = (hit, true); }
            var local = frame.InverseRotate(hit - _startHit);
            Volatile.Write(ref _pose, _start with { Hand = _start.Hand + (local / game.Player.ArmReach) });
            return;
        }

        // 回転: 握りの画面上の位置まわりに、押したときからの角度の変化（Blender と同じ。軸が手前向きなら見た目の反時計回りが正）。
        var a = _startPixel - gripPixel;
        var b = pixel - gripPixel;
        if (a.LengthSquared() < 4f || b.LengthSquared() < 4f) { return; }
        var screenAngle = MathF.Atan2((a.X * b.Y) - (a.Y * b.X), Vector2.Dot(a, b)); // Y 下向きなので、見た目の時計回りが正
        var axisLocal = _axis < 0 ? frame.InverseRotate(-_viewDirection) : AxisVector(_axis); // 軸なし = 視線まわり（手前向き）
        var towardViewer = Vector3.Dot(frame.Rotate(axisLocal), -_viewDirection) >= 0f;
        var angle = towardViewer ? -screenAngle : screenAngle;
        Volatile.Write(ref _pose, _start with { Orientation = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(axisLocal, angle) * _start.Orientation) });
    }

    private static Vector3 AxisVector(int axis) => axis switch { 0 => Vector3.UnitX, 1 => Vector3.UnitY, _ => Vector3.UnitZ };

    private Vector3 OnViewPlane(Vector3 origin, Vector3 direction)
    {
        var denominator = Vector3.Dot(direction, _viewDirection);
        return MathF.Abs(denominator) < 1e-6f ? _gripWorld : origin + (direction * (Vector3.Dot(_gripWorld - origin, _viewDirection) / denominator));
    }

    /// <summary>光線に最も近い、軸（握りを通る直線）の上の点。</summary>
    private Vector3 OnAxis(Vector3 origin, Vector3 direction, Vector3 axis)
    {
        var w = _gripWorld - origin;
        var b = Vector3.Dot(axis, direction);
        var denominator = 1f - (b * b);
        if (denominator < 1e-5f) { return _gripWorld; } // 軸が視線と平行: 動かせない
        var t = ((b * Vector3.Dot(direction, w)) - Vector3.Dot(axis, w)) / denominator;
        return _gripWorld + (axis * t);
    }
}

/// <summary>構え 1 つ（握りの目標の 6 自由度）: 手の位置（体フレーム、腕の長さ = 1、+X が左）と向き（刀の先 = +Z、刃の向き = −Y を基準とする回転）。</summary>
internal sealed record SwordPose(Vector3 Hand, Quaternion Orientation)
{
    public static SwordPose Default => FromAngles(new Vector3(0.15f, 0.55f, 0.45f), 1.2f, -0.3f, 0f);

    public Vector3 Blade => Vector3.Transform(Vector3.UnitZ, Orientation);

    public Vector3 Edge => Vector3.Transform(-Vector3.UnitY, Orientation);

    public MotionFrame Frame(float spacing) => SwordForms.Block(Hand, Blade, Edge, spacing);

    /// <summary>方位角（正 = 左）・仰角（正 = 上）・刀の軸まわりの回り（基準は刃が真下）[rad] から作る。</summary>
    public static SwordPose FromAngles(Vector3 hand, float azimuth, float elevation, float roll)
    {
        var blade = SwordForms.Direction(azimuth, elevation);
        var edge = Vector3.Transform(Reference(blade), Quaternion.CreateFromAxisAngle(blade, roll));
        var side = Vector3.Cross(-edge, blade);
        var matrix = new Matrix4x4(side.X, side.Y, side.Z, 0, -edge.X, -edge.Y, -edge.Z, 0, blade.X, blade.Y, blade.Z, 0, 0, 0, 0, 1);
        return new SwordPose(hand, Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(matrix)));
    }

    private static Vector3 Reference(Vector3 blade)
    {
        var edge = -Vector3.UnitY - (Vector3.Dot(-Vector3.UnitY, blade) * blade);
        return edge.LengthSquared() > 1e-6f ? Vector3.Normalize(edge) : Vector3.Normalize(Vector3.UnitZ - (Vector3.Dot(Vector3.UnitZ, blade) * blade));
    }

    public (float Azimuth, float Elevation, float Roll) Angles()
    {
        var blade = Blade;
        var reference = Reference(blade);
        var roll = MathF.Atan2(Vector3.Dot(Vector3.Cross(reference, Edge), blade), Vector3.Dot(reference, Edge));
        return (MathF.Atan2(blade.X, blade.Z), MathF.Asin(Math.Clamp(blade.Y, -1f, 1f)), roll);
    }

    /// <summary><c>x,y,z,方位角,仰角,回り</c>（<c>holdpose --pose</c> と同じ数）。</summary>
    public override string ToString()
    {
        var (az, el, roll) = Angles();
        return string.Create(CultureInfo.InvariantCulture, $"{Hand.X:0.00},{Hand.Y:0.00},{Hand.Z:0.00},{az:0.00},{el:0.00},{roll:0.00}");
    }
}
