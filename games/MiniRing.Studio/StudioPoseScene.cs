using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Motion;
using MiniRing.Training;

namespace MiniRing.Studio;

/// <summary>キーと押下（Blender と同じ）: G 移動・R 回転・X/Y/Z 軸の固定・左クリック/Enter 決定・右クリック/Esc 取消。</summary>
internal readonly record struct PoseKeys(bool Grab, bool Rotate, bool X, bool Y, bool Z, bool Confirm, bool Cancel);

/// <summary>
/// 静止した構えの編集（scene = pose）。右手・左手の目標の位置（各 3 自由度）と刀の向き（3 自由度）を渡して止まる（<c>holdpose</c> と同じ目標。姿勢は書かない。
/// 体がバネで追う）。目標は十字（右手 = 橙、左手 = 水色）で見える（体が遅れても十字は目標の所にある）。操作は Blender と同じ:
/// 左クリックで十字を選び、G でその手の目標を移動、R で刀の向きを回転（X / Y / Z で体の軸に固定、もう一度押すと外す）、
/// 左クリック / Enter で決定、右クリック / Esc で取り消す。左手は動かすまでは右手と刀の向きに付いてくる。
/// 刀の軸まわりの回り（ロール）は弱い目標: 目標へ寄せる重みは <see cref="RollWeight"/> だけで、残りは今の刀の回りのまま
/// （手首・肘・肩が無理のない角度に落ち着く）。
/// </summary>
internal sealed class StudioPoseScene(SwordPose initial, bool attacker = false, Weapons.WeaponKind attackWeapon = Weapons.WeaponKind.Longsword, PoseGrip? grip = null) : IFighterControl
{
    /// <summary>持ち方（両手の間隔と足の置き方）。打ち手と、渡さないときは刀の値。</summary>
    private readonly PoseGrip _grip = grip ?? PoseGrip.Katana;

    /// <summary>編集している体（受け手の構えなら Player、打ち手の姿勢なら Cpu）。</summary>
    private Fighter Body(BoxingGame game) => attacker ? game.Cpu : game.Player;

    private (SwordPose Guard, SwordPose Windup, SwordPose Strike, float StrikeSeconds)? _play;
    private float _playT;
    private readonly StrikeMeter _meter = new(attackWeapon);

    /// <summary>打ち手の測り（刃先の最大の速さ・結果・回数）。</summary>
    public StrikeMeter Meter => _meter;

    /// <summary>打ち手が立つ、相手の胸までの水平の距離 [m]。</summary>
    public float StandDistance { get; set; } = 1.2f;

    /// <summary>構え → 振りかぶり → 切りつけ → 戻る、の再生の最中か。</summary>
    public bool Playing => _play is not null;

    /// <summary>今の姿勢を差し替える（編集する姿勢の切り替え）。</summary>
    public void SetPose(SwordPose pose) { Volatile.Write(ref _pose, pose); Selection = Target.None; Active = Mode.None; }

    /// <summary>
    /// 両手と刀のほかの目標（頭・胴のひねり）を持つフレーム。型の鍵を取らせるとき（技づくり）に渡す: 刀の回りは目標どおりに渡し、左手は右手に付いてくる（選べない）。
    /// null（構えの編集）なら中立の体で、回りは <see cref="RollWeight"/> だけ寄せる。
    /// </summary>
    public MotionFrame? Carrier { get; init; }

    /// <summary>型の鍵のフレームを取らせる（握りは選んだまま）。</summary>
    public void Show(MotionFrame frame)
    {
        Volatile.Write(ref _shownBox, new ShownFrame(frame));
        Volatile.Write(ref _pose, SwordPose.From(frame));
        Active = Mode.None;
    }

    private sealed record ShownFrame(MotionFrame Frame);
    private ShownFrame? _shownBox;

    /// <summary>右手（握り）を選ぶ。</summary>
    public void SelectGrip() => Selection = Target.Right;

    /// <summary>3 つの姿勢を順に再生する（構えから振りかぶり、止めて、<paramref name="strikeSeconds"/> で切りつけ、止めて、構えへ戻る）。目標の経路だけを渡し、体はバネで追う。</summary>
    public void Play(SwordPose guard, SwordPose windup, SwordPose strike, float strikeSeconds)
    {
        if (_play is not null) { return; }
        _play = (guard, windup, strike, strikeSeconds);
        _playT = 0f;
    }

    /// <summary>再生中の、切りつけの区間（切りつけ始め 〜 切りつけ終わりの後の余韻）か。</summary>
    private bool InStrike => _play is { } p && _playT >= StrikeTimeline.StrikeStart && _playT <= StrikeTimeline.MeasureEnd(p.StrikeSeconds);

    /// <summary>世界を 1 歩進めるたびに呼ぶ（打ち手の測り）。</summary>
    public void Observe()
    {
        _meter.Watch();
        if (InStrike) { _meter.Sample(); }
    }

    private MotionFrame PlayFrame(float spacing)
    {
        var (guard, windup, strike, strikeSeconds) = _play!.Value;
        return StrikeTimeline.Frame(new StrikePoseSet(guard.ToStrike(), windup.ToStrike(), strike.ToStrike()), strikeSeconds, _playT, spacing);
    }

    public enum Mode { None, Grab, Rotate }

    /// <summary>刀の軸まわりの回りを目標へ寄せる重み（0..1）。1 で完全に拘束、0 で腕まかせ。腕の関節（手首・肘・肩）が無理なく収まる回りを優先するため弱くする（ユーザーの指定）。</summary>
    public const float RollWeight = 0.15f;

    public enum Target { None, Right, Left }

    private SwordPose _pose = initial;
    private SwordPose _start = initial;
    private BoxingGame? _game;
    private Vector3 _lastRight; // 直近の指令の手の目標（体フレーム）。十字の置き所
    private Vector3 _lastLeft;
    private Vector3 _gripWorld;
    private Vector3 _startHit;
    private bool _hasStartHit;
    private Vector2 _startPixel;
    private Vector3 _viewDirection;
    private int _axis = -1; // 0 = X（左）、1 = Y（上）、2 = Z（前）、体フレーム
    private static readonly Vector4[] AxisColors = [new(1f, .3f, .3f, 1f), new(.4f, 1f, .4f, 1f), new(.4f, .6f, 1f, 1f)];

    public SwordPose Current => Volatile.Read(ref _pose);
    public Target Selection { get; private set; }
    public bool Selected => Selection != Target.None;
    public Mode Active { get; private set; }
    public string AxisName => _axis switch { 0 => "X", 1 => "Y", 2 => "Z", _ => "" };

    public FighterCommand Read(in FighterSense sense, float dt)
    {
        var toOpponent = sense.OpponentChest - sense.Self.Origin;
        toOpponent.Y = 0f;
        var face = toOpponent.LengthSquared() > 1e-6f ? Vector3.Normalize(toOpponent) : sense.Self.Forward;
        var pose = Current;
        MotionFrame frame;
        var move = Vector3.Zero;
        if (_play is { } play)
        {
            _playT += dt;
            frame = PlayFrame(SwordForms.KatanaSpacing);
            if (_playT >= StrikeTimeline.MeasureEnd(play.StrikeSeconds) && !_finished)
            {
                _finished = true;
                _meter.Finish();
            }

            if (_playT >= StrikeTimeline.Total(play.StrikeSeconds)) { _play = null; _finished = false; }
        }
        else
        {
            frame = pose.Frame(_grip.Spacing);
            frame = (Volatile.Read(ref _shownBox)?.Frame ?? Carrier) is { } carrier
                ? carrier with { Right = frame.Right, Left = frame.Left, Blade = frame.Blade, Edge = frame.Edge }
                : frame with { Edge = SoftEdge(frame.Blade, frame.Edge) };
            if (pose.Left is { } left) { frame = frame with { Left = left }; }
            if (attacker && toOpponent.LengthSquared() > 1e-6f)
            {
                move = face * Math.Clamp((MathF.Sqrt(toOpponent.LengthSquared()) - StandDistance) * 3f, -1f, 1f); // 打ち手は立つ間合いへ歩いて止まる
            }
        }

        var command = attacker
            ? MotionImitation.ToCommand(frame, sense, face, 0f, 1f, 0.5f, move) with { Stance = SwordForms.KatanaFeet }
            : MotionImitation.ToCommand(frame, sense, face, 0f, 0f, 0.5f) with { MoveWorld = Vector3.Zero, Stance = _grip.Feet };
        _lastRight = command.Right.TargetLocal;
        _lastLeft = command.Left.TargetLocal;
        return command;
    }

    private bool _finished;

    public void Bind(BoxingGame game)
    {
        _game = game;
        if (attacker) { _meter.Bind(game, game.Cpu, game.Player); }
    }

    /// <summary>刃の向き: 今の刀の回り（腕が落ち着かせた回り）に <see cref="RollWeight"/> だけ目標の回りを混ぜる。</summary>
    private Vector3 SoftEdge(Vector3 blade, Vector3 target)
    {
        if (_game is not { } game || game.WeaponOf(Body(game)) is not { } sword) { return target; }
        var actual = Body(game).Frame.InverseRotate(Vector3.Transform(-Vector3.UnitY, game.World.GetState(sword.Body.BodyId).Orientation));
        actual -= Vector3.Dot(actual, blade) * blade;
        if (actual.LengthSquared() < 1e-6f) { return target; }
        var mixed = (Vector3.Normalize(actual) * (1f - RollWeight)) + (target * RollWeight);
        mixed -= Vector3.Dot(mixed, blade) * blade;
        return mixed.LengthSquared() < 1e-6f ? target : Vector3.Normalize(mixed);
    }

    /// <summary>今の刀の回り（腕が落ち着いた値、基準は刃が真下）[rad]。武器が無ければ null。</summary>
    public float? ActualRoll(BoxingGame game)
    {
        if (game.WeaponOf(Body(game)) is not { } sword) { return null; }
        var edge = Body(game).Frame.InverseRotate(Vector3.Transform(-Vector3.UnitY, game.World.GetState(sword.Body.BodyId).Orientation));
        var blade = Current.Blade;
        edge -= Vector3.Dot(edge, blade) * blade;
        if (edge.LengthSquared() < 1e-6f) { return null; }
        return SwordPose.RollOf(blade, Vector3.Normalize(edge));
    }

    /// <summary>手の目標の十字の位置（物理の座標）。</summary>
    public Vector3 TargetWorld(BoxingGame game, Target hand) => Body(game).Frame.LocalToWorld(hand == Target.Left ? _lastLeft : _lastRight);

    /// <summary>選んでいる手の目標（無ければ右手）の位置。回すときの中心。</summary>
    public Vector3 PivotWorld(BoxingGame game) => TargetWorld(game, Selection == Target.None ? Target.Right : Selection);

    /// <summary>見えている握りの位置（物理の座標）。武器を持っていなければ null。</summary>
    public static Vector3? Grip(BoxingGame game)
    {
        if (game.WeaponOf(game.Player) is not { } sword) { return null; }
        return game.World.GetState(sword.Body.BodyId).Position;
    }

    public IEnumerable<DebugLine> Lines(BoxingGame game)
    {
        var frame = Body(game).Frame;
        var pose = Current;
        var right = TargetWorld(game, Target.Right);
        var left = TargetWorld(game, Target.Left);
        // 手の目標の十字（右 = 橙、左 = 水色。選んでいる方は大きく明るい）
        foreach (var (hand, point, hue) in new[] { (Target.Right, right, new Vector4(1f, .65f, .1f, 1f)), (Target.Left, left, new Vector4(.2f, .85f, 1f, 1f)) })
        {
            if (hand == Target.Left && Carrier is not null) { continue; }
            var selected = Selection == hand;
            var color = selected ? hue : hue * new Vector4(.6f, .6f, .6f, 1f);
            var arm = .045f * (selected ? 1.5f : 1f);
            for (var i = 0; i < 3; i++)
            {
                var axis = AxisVector(i) * arm;
                yield return new DebugLine(DisplaySpace.Standard.Point(point - axis), DisplaySpace.Standard.Point(point + axis), color);
            }
        }
        // 刀の向きの目標: 右手の十字から刃の向きへ細い線と、3 軸
        var origin = DisplaySpace.Standard.Point(right);
        var size = DisplaySpace.Standard.Length(Selected ? .3f : .2f);
        yield return new DebugLine(origin, DisplaySpace.Standard.Point(right + (frame.Rotate(pose.Blade) * .9f)), new Vector4(1f, 1f, 1f, .7f));
        for (var i = 0; i < 3; i++)
        {
            var color = Selected ? AxisColors[i] : AxisColors[i] * new Vector4(.55f, .55f, .55f, 1f);
            var direction = DisplaySpace.Standard.Point(right + frame.Rotate(Vector3.Transform(AxisVector(i), pose.Orientation))) - origin;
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
        var hit = FeedbackPins.Pick(origin, direction, [("R", TargetWorld(game, Target.Right), 0f), ("L", TargetWorld(game, Target.Left), 0f)]);
        Selection = hit?.Part switch { "R" => Target.Right, "L" when Carrier is null => Target.Left, _ => Target.None };
        return false;
    }

    public void Begin(Mode mode, BoxingGame game, Vector2 pixel, Vector3 direction)
    {
        if (!Selected) { return; }
        Active = mode;
        _axis = -1;
        _start = Current;
        _gripWorld = PivotWorld(game);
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
        var frame = Body(game).Frame;
        if (Active == Mode.Grab)
        {
            var hit = _axis < 0 ? OnViewPlane(origin, direction) : OnAxis(origin, direction, frame.Rotate(AxisVector(_axis)));
            if (!_hasStartHit) { (_startHit, _hasStartHit) = (hit, true); }
            var local = frame.InverseRotate(hit - _startHit);
            var delta = local / Body(game).ArmReach;
            Volatile.Write(ref _pose, Selection == Target.Left
                ? _start with { Left = _start.LeftOrDefault(_grip.Spacing) + delta }
                : _start with { Hand = _start.Hand + delta });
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

/// <summary>構えの編集での武器の持ち方: 両手の間隔 [腕の長さ] と足の置き方（null = 体の調整の構え）。武器の型と教科書から読む。</summary>
internal sealed record PoseGrip(float Spacing, FootStance? Feet)
{
    public static PoseGrip Katana { get; } = new(SwordForms.KatanaSpacing, SwordForms.KatanaFeet);

    /// <summary>そのファイターが試合で使う持ち方。両手の間隔を持たない（片手・型の無い）武器は、前と同じ刀の値。</summary>
    public static PoseGrip Of(Characters.FighterCharacter fighter)
        => fighter.Weapon is { } w && Bots.FormSwordsman.HasForms(w) && Bots.FormSwordsman.Spacing(w) is not 0f and var spacing
            ? new PoseGrip(spacing, fighter.WeaponStyle?.Feet)
            : Katana;

    /// <summary>そのファイターが試合で取る今の構え（編集の始まり）。型の無い武器は <see cref="SwordPose.Default"/>。</summary>
    public static SwordPose GuardOf(Characters.FighterCharacter fighter)
        => fighter.Weapon is { } w && Bots.FormSwordsman.HasForms(w) && Bots.FormSwordsman.Spacing(w) != 0f
            ? SwordPose.From(Bots.FormSwordsman.Guard(w))
            : SwordPose.Default;
}

/// <summary>構え 1 つ（握りの目標の 6 自由度）: 手の位置（体フレーム、腕の長さ = 1、+X が左）と向き（刀の先 = +Z、刃の向き = −Y を基準とする回転）。</summary>
internal sealed record SwordPose(Vector3 Hand, Quaternion Orientation, Vector3? Left = null)
{
    /// <summary>打ち手の姿勢（<see cref="StrikePose"/>）へ。</summary>
    public StrikePose ToStrike()
    {
        var (az, el, roll) = Angles();
        return new StrikePose(Hand, az, el, roll, Left);
    }

    /// <summary>打ち手の姿勢から。</summary>
    public static SwordPose From(StrikePose pose) => FromAngles(pose.Hand, pose.Azimuth, pose.Elevation, pose.Roll) with { Left = pose.Left };

    /// <summary>型の 1 フレームから（左手は右手と棒・刀の向きに付いてくる）。</summary>
    public static SwordPose From(in MotionFrame frame)
        => FromAngles(frame.Right, MathF.Atan2(frame.Blade.X, frame.Blade.Z), MathF.Asin(Math.Clamp(frame.Blade.Y, -1f, 1f)), RollOf(frame.Blade, frame.Edge));

    /// <summary>左手の目標。動かしていなければ右手から刃の逆向きへ <paramref name="spacing"/>（腕の長さ単位）。</summary>
    public Vector3 LeftOrDefault(float spacing) => Left ?? (Hand - (Blade * spacing));

    public static SwordPose Default => FromAngles(new Vector3(0.15f, 0.55f, 0.45f), 1.2f, -0.3f, 0f);

    public Vector3 Blade => Vector3.Transform(Vector3.UnitZ, Orientation);

    public Vector3 Edge => Vector3.Transform(-Vector3.UnitY, Orientation);

    public MotionFrame Frame(float spacing) => SwordForms.Block(Hand, Blade, Edge, spacing) with { Left = LeftOrDefault(spacing) };

    /// <summary>方位角（正 = 左）・仰角（正 = 上）・刀の軸まわりの回り（基準は刃が真下）[rad] から作る。</summary>
    public static SwordPose FromAngles(Vector3 hand, float azimuth, float elevation, float roll)
    {
        var blade = SwordForms.Direction(azimuth, elevation);
        var edge = SwordForms.EdgeFor(blade, roll);
        var side = Vector3.Cross(-edge, blade);
        var matrix = new Matrix4x4(side.X, side.Y, side.Z, 0, -edge.X, -edge.Y, -edge.Z, 0, blade.X, blade.Y, blade.Z, 0, 0, 0, 0, 1);
        return new SwordPose(hand, Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(matrix)));
    }

    private static Vector3 Reference(Vector3 blade) => SwordForms.EdgeReference(blade);

    public (float Azimuth, float Elevation, float Roll) Angles()
    {
        var blade = Blade;
        var reference = Reference(blade);
        return (MathF.Atan2(blade.X, blade.Z), MathF.Asin(Math.Clamp(blade.Y, -1f, 1f)), RollOf(blade, Edge));
    }

    /// <summary>保存した行（<see cref="ToString"/> の形）から。読めなければ null。</summary>
    public static SwordPose? Parse(string line)
    {
        var parts = line.Trim().Split(";左=");
        var n = parts[0].Split(',');
        if (n.Length != 6 || n.Any(x => !float.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out _))) { return null; }
        var v = n.Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        var pose = FromAngles(new Vector3(v[0], v[1], v[2]), v[3], v[4], v[5]);
        if (parts.Length != 2) { return pose; }
        var l = parts[1].Split(',');
        return l.Length == 3 && l.All(x => float.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
            ? pose with { Left = new Vector3(float.Parse(l[0], CultureInfo.InvariantCulture), float.Parse(l[1], CultureInfo.InvariantCulture), float.Parse(l[2], CultureInfo.InvariantCulture)) }
            : pose;
    }

    /// <summary>保存のファイルの最後の行の構え。無い・読めなければ null。</summary>
    public static SwordPose? LoadLast(string path)
        => File.Exists(path) ? File.ReadLines(path).Where(l => l.Trim().Length > 0).Select(Parse).LastOrDefault(p => p is not null) : null;

    /// <summary>刃の向き <paramref name="blade"/> に垂直な刃筋 <paramref name="edge"/> の、基準（刃が真下側）からの回り [rad]。</summary>
    public static float RollOf(Vector3 blade, Vector3 edge)
    {
        var reference = Reference(blade);
        return MathF.Atan2(Vector3.Dot(Vector3.Cross(reference, edge), blade), Vector3.Dot(reference, edge));
    }

    /// <summary><c>x,y,z,方位角,仰角,回り</c>（<c>holdpose --pose</c> と同じ数）。</summary>
    public override string ToString()
    {
        var (az, el, roll) = Angles();
        var left = Left is { } l ? string.Create(CultureInfo.InvariantCulture, $";左={l.X:0.00},{l.Y:0.00},{l.Z:0.00}") : "";
        return string.Create(CultureInfo.InvariantCulture, $"{Hand.X:0.00},{Hand.Y:0.00},{Hand.Z:0.00},{az:0.00},{el:0.00},{roll:0.00}") + left;
    }
}
