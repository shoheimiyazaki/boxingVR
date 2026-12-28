using System.Numerics;
using Aigis.Player;
using Aigis.Render;
using MiniRing.Replay;

namespace MiniRing.Desktop;

/// <summary>リプレイのカメラの方式。</summary>
internal enum ReplayCameraMode
{
    /// <summary>中継のように横から追い、全員が入る大きさへ自動で寄る・引く。</summary>
    Auto,

    /// <summary>回転中心のまわりを回る（中心は WASD・QE・中ドラッグで動かす。追う相手を選べば中心がついて行く）。</summary>
    Orbit,

    /// <summary>選手の後ろにつき、体の向きと一緒に回る。</summary>
    Behind,

    /// <summary>選手の目から見る。</summary>
    FirstPerson,

    /// <summary>自由に飛ぶ（WASD で前後左右、QE で上下、マウスで向き）。</summary>
    Free,
}

/// <summary>カメラが追う体の点。</summary>
internal enum ReplayFollowPart { Chest, Head, LeftHand, RightHand }

/// <summary>覚えておいたカメラ。</summary>
internal readonly record struct ReplayCameraBookmark(ReplayCameraMode Mode, int? Seat, bool Everyone, ReplayFollowPart Part, Vector3 Pivot, Vector3 Position, float Yaw, float Pitch,
    float Distance, float FovDegrees, float YawOffset, float Zoom);

/// <summary>
/// リプレイのカメラ（描画だけ。試合の計算・記録には入らない）。5 つの方式（<see cref="ReplayCameraMode"/>）と、追う相手（なし・全員・1 人）、追う点（胸・頭・手）を組み合わせる。
/// どの方式でもマウスで向きを、ホイールで寄り引きを足せる。カメラは表示の空間（部屋）にあり、選手の姿（物理の空間）は <see cref="DisplaySpace"/> で移す。
/// <para>マウスの上下は「上へ動かすと視線が上を向く」にそろえる（回転中心の方式では、今までの試合のカメラと上下が逆。ユーザーの指定）。</para>
/// </summary>
internal sealed class ReplayCamera : IGameCamera
{
    /// <summary>マウス 1 px あたりの回転 [rad]。</summary>
    public const float RadiansPerPixel = 0.005f;

    /// <summary>飛ぶ速さ [物理の m/s]（人が歩くくらい）。Shift で 3 倍、Ctrl で 0.3 倍。</summary>
    public const float MoveSpeed = 2.5f;

    /// <summary>追う点へ寄る速さ [1/s]（減衰のバネ）。</summary>
    public const float FollowRate = 6f;

    /// <summary>横から追う向き・後ろにつく向き・目の向きが変わる速さ [1/s]。横は、2 人が回り込むたびに画面が振れないようゆっくり。</summary>
    public const float AutoYawRate = 1.2f, BehindYawRate = 3f, LookRate = 10f;

    public const float MinFovDegrees = 12f, MaxFovDegrees = 95f;

    private const float DefaultFovDegrees = Camera.DefaultFovYRadians * 180f / MathF.PI;
    private const float TopFovDegrees = 68f; // 天井の照明の下から、リングの 1 辺が収まる広さ
    private const float MinPitch = -1.5f;
    private const float MaxPitch = 1.5f;
    private const float MinDistance = 0.08f;
    private const float MaxDistance = 12f;

    /// <summary>追う点がこれより遠くへ飛んだら（シーク・ラウンドの始まり）、寄せずにすぐ移る [表示の m]。</summary>
    private const float CutDistance = 0.45f;

    private readonly float _scale = DisplaySpace.Standard.Scale;
    private Vector3? _lastFollowPoint;
    private float _yawOffset;
    private float _pitchOffset;
    private float _zoom = 1f;
    private bool _cut = true;
    private bool _inRoom;

    /// <summary>壁・天井の照明から空ける距離 [表示の m]。</summary>
    private const float WallMargin = 0.05f;

    public ReplayCameraMode Mode { get; private set; } = ReplayCameraMode.Auto;

    /// <summary>追う 1 人の席（赤 0・青 1・追加 2..）。null なら 1 人を選んでいない。</summary>
    public int? Seat { get; private set; }

    /// <summary>全員の真ん中を追う。</summary>
    public bool Everyone { get; private set; } = true;

    public ReplayFollowPart Part { get; private set; }

    /// <summary>マウスの上下を反転する（既定は「上へ動かすと視線が上」）。</summary>
    public bool InvertY { get; set; }

    /// <summary>縦の画角 [度]。</summary>
    public float FovDegrees { get; private set; } = DefaultFovDegrees;

    /// <summary>回転中心（表示の空間）。</summary>
    public Vector3 Pivot { get; private set; }

    public float Distance { get; private set; } = 1.3f;

    /// <summary>向き: 中心を回る方式では中心から見た目の方位、目・自由の方式では視線の方位。</summary>
    public float Yaw { get; private set; }

    /// <summary>上下の角: 中心を回る方式では目の高さの角（正で上から見下ろす）、目・自由の方式では視線の仰角（正で上を見る）。</summary>
    public float Pitch { get; private set; } = 0.3f;

    /// <summary>目・自由の方式の目の位置（表示の空間）。</summary>
    public Vector3 Position { get; private set; }

    private bool Circles => Mode is ReplayCameraMode.Auto or ReplayCameraMode.Orbit or ReplayCameraMode.Behind;

    public Vector3 Eye => Circles ? Pivot + (RoomDistance(Pivot, Direction(Yaw, Pitch), Distance) * Direction(Yaw, Pitch)) : Position;

    /// <summary>中心から目までの距離を、居間の壁・天井の手前で止める（外へ出ると、画面が天井の裏の白で埋まる）。部屋の外の会場ではそのまま。</summary>
    private float RoomDistance(Vector3 from, Vector3 direction, float distance)
    {
        if (!_inRoom) { return distance; }
        var (low, high) = (LivingRoom.KeepInside(new Vector3(-1e6f), WallMargin), LivingRoom.KeepInside(new Vector3(1e6f), WallMargin));
        for (var axis = 0; axis < 3; axis++)
        {
            if (from[axis] <= low[axis] || from[axis] >= high[axis]) { return distance; }
            if (MathF.Abs(direction[axis]) < 1e-5f) { continue; }
            distance = MathF.Min(distance, ((direction[axis] > 0f ? high[axis] : low[axis]) - from[axis]) / direction[axis]);
        }

        return distance;
    }

    /// <summary>視線の向き（単位）。</summary>
    public Vector3 Forward => Circles ? Vector3.Normalize(Pivot - Eye) : Direction(Yaw, Pitch);

    public static string ModeLabel(ReplayCameraMode mode) => mode switch
    {
        ReplayCameraMode.Auto => "自動（横から追う）",
        ReplayCameraMode.Orbit => "回す",
        ReplayCameraMode.Behind => "後ろにつく",
        ReplayCameraMode.FirstPerson => "選手の目",
        _ => "自由に飛ぶ",
    };

    public static string PartLabel(ReplayFollowPart part) => part switch
    {
        ReplayFollowPart.Head => "頭",
        ReplayFollowPart.LeftHand => "左手",
        ReplayFollowPart.RightHand => "右手",
        _ => "胸",
    };

    /// <summary>今の方式と追う相手の短い説明。</summary>
    public string Label(IReadOnlyList<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        var target = Seat is { } seat ? (seat < names.Count ? names[seat] : "") + (Part == ReplayFollowPart.Chest ? "" : $"の{PartLabel(Part)}") : Everyone ? "全員" : "";
        return $"カメラ: {ModeLabel(Mode)}" + (target.Length > 0 && Mode != ReplayCameraMode.Auto ? $"・{target}" : "") + (InvertY ? "・上下反転" : "");
    }

    public Matrix4x4 ViewProjection(float aspect)
        => Camera.ViewProjection(Eye, Eye + Forward, Vector3.UnitY, FovDegrees * MathF.PI / 180f, aspect, 0.01f, 200f);

    // ホストのドラッグ・ホイールは使わない（ReplayControls が方式に合わせて読む）。
    public void ApplyDrag(Vector2 pixelDelta) { }

    public void ApplyScroll(float scrollDelta) { }

    /// <summary>最初の視点: 横から全員を追う。</summary>
    public void Reset(ReplayFocus focus)
    {
        Mode = ReplayCameraMode.Auto;
        (Seat, Everyone, Part) = (null, true, ReplayFollowPart.Chest);
        FovDegrees = DefaultFovDegrees;
        Pivot = (focus.RedChest + focus.BlueChest) * 0.5f;
        Yaw = SideYaw(focus.RedChest, focus.BlueChest) ?? 0f;
        ClearOffsets();
    }

    /// <summary>リングの定位置（0 = 中継の横、1 = 真上、2 = 赤の後ろ、3 = 青の後ろ）。回す方式に戻す。</summary>
    public void Preset(int index, ReplayFocus focus)
    {
        var toBlue = focus.BlueChest - focus.RedChest;
        toBlue.Y = 0f;
        var behindRed = toBlue.LengthSquared() > 1e-8f ? MathF.Atan2(-toBlue.X, -toBlue.Z) : 0f;
        SetMode(ReplayCameraMode.Orbit);
        (Seat, Everyone, Part) = (null, index >= 2, ReplayFollowPart.Chest);
        FovDegrees = index == 1 ? TopFovDegrees : DefaultFovDegrees;
        Pivot = index < 2 ? focus.RingCenter : (focus.RedChest + focus.BlueChest) * 0.5f;
        (Yaw, Pitch, Distance) = index switch
        {
            0 => (0f, 0.22f, 2.4f),
            1 => (Yaw, 1.45f, 2.6f),
            2 => (behindRed, 0.18f, 0.9f),
            _ => (behindRed + MathF.PI, 0.18f, 0.9f),
        };
        _lastFollowPoint = null;
    }

    /// <summary>方式を切り替える。回す・自由へは、見ている物が飛ばないよう目の位置と視線を引き継ぐ。ほかは追う位置へ移る。</summary>
    public void SetMode(ReplayCameraMode mode)
    {
        if (mode == Mode) { return; }
        var (eye, forward) = (Eye, Forward);
        if (Circles) { Distance = MathF.Max(MinDistance, Vector3.Distance(eye, Pivot)); }
        Mode = mode;
        ClearOffsets();
        switch (mode)
        {
            case ReplayCameraMode.Free:
                Position = eye;
                (Yaw, Pitch) = Angles(forward);
                (Seat, Everyone) = (null, false); // 自由に飛ぶときは追わない（F で追うと、相手と一緒に動く）
                break;
            case ReplayCameraMode.Orbit:
                Pivot = eye + (forward * Distance);
                (Yaw, Pitch) = Angles(-forward);
                break;
            case ReplayCameraMode.Auto:
                (Seat, Everyone) = (null, true);
                break;
            case ReplayCameraMode.Behind or ReplayCameraMode.FirstPerson:
                Seat ??= 0;
                Everyone = false;
                break;
        }
    }

    /// <summary>回す ⇔ 自由に飛ぶ（ほかの方式からは、回すへ）。</summary>
    public void ToggleMode() => SetMode(Mode == ReplayCameraMode.Orbit ? ReplayCameraMode.Free : ReplayCameraMode.Orbit);

    /// <summary>1 人を追う。自動の方式からは回す方式へ移って寄る。</summary>
    public void FollowSeat(int seat)
    {
        if (Mode == ReplayCameraMode.Auto) { SetMode(ReplayCameraMode.Orbit); }
        (Seat, Everyone) = (seat, false);
        if (Mode == ReplayCameraMode.Orbit) { Distance = MathF.Min(Distance, 0.85f); }
        _lastFollowPoint = null;
    }

    /// <summary>全員の真ん中を追う。</summary>
    public void FollowEveryone()
    {
        if (Mode is ReplayCameraMode.Behind or ReplayCameraMode.FirstPerson) { SetMode(ReplayCameraMode.Orbit); }
        (Seat, Everyone) = (null, true);
        _lastFollowPoint = null;
    }

    /// <summary>追うのをやめる（1 人につく方式・自動からは、その場で回す方式へ）。</summary>
    public void FollowNobody()
    {
        if (Mode is not ReplayCameraMode.Free) { SetMode(ReplayCameraMode.Orbit); }
        (Seat, Everyone) = (null, false);
        _lastFollowPoint = null;
    }

    /// <summary>追う相手を順に替える（なし → 全員 → 赤 → 青 → …）。後ろ・目の方式では選手だけを順に。</summary>
    public void CycleFollow(int seats)
    {
        if (seats <= 0) { return; }
        if (Mode is ReplayCameraMode.Behind or ReplayCameraMode.FirstPerson) { Seat = ((Seat ?? -1) + 1) % seats; return; }
        if (Seat is { } seat) { if (seat + 1 < seats) { FollowSeat(seat + 1); } else { FollowNobody(); } }
        else if (Everyone) { FollowSeat(0); }
        else { FollowEveryone(); }
    }

    public void SetPart(ReplayFollowPart part)
    {
        Part = part;
        if (Seat is null) { FollowSeat(0); }
        _lastFollowPoint = null;
    }

    public void CyclePart() => SetPart((ReplayFollowPart)(((int)Part + 1) % 4));

    /// <summary>画角を変える（正で望遠 = 狭く）。</summary>
    public void ZoomLens(float notches) => FovDegrees = Math.Clamp(FovDegrees * MathF.Pow(0.92f, notches), MinFovDegrees, MaxFovDegrees);

    public ReplayCameraBookmark Save() => new(Mode, Seat, Everyone, Part, Pivot, Position, Yaw, Pitch, Distance, FovDegrees, _yawOffset, _zoom);

    public void Restore(ReplayCameraBookmark b)
    {
        (Mode, Seat, Everyone, Part) = (b.Mode, b.Seat, b.Everyone, b.Part);
        (Pivot, Position, Yaw, Pitch, Distance, FovDegrees) = (b.Pivot, b.Position, b.Yaw, b.Pitch, b.Distance, b.FovDegrees);
        ClearOffsets();
        (_yawOffset, _zoom) = (b.YawOffset, b.Zoom);
        if (Mode is ReplayCameraMode.Auto) { _pitchOffset = b.Pitch - AutoPitch; }
        if (Mode is ReplayCameraMode.Behind) { _pitchOffset = b.Pitch - BehindPitch; }
    }

    /// <summary>マウスで回す。上へ動かすと視線が上を向く（<see cref="InvertY"/> で逆）。自動・後ろ・目の方式では、追う向きからのずれとして足す。</summary>
    public void Rotate(Vector2 pixelDelta)
    {
        var dy = (InvertY ? -1f : 1f) * pixelDelta.Y * RadiansPerPixel;
        var dx = -pixelDelta.X * RadiansPerPixel;
        var dPitch = Circles ? dy : -dy; // 中心を回る方式: 目を下げると視線が上を向く。目・自由: 仰角を上げる。
        if (Mode is ReplayCameraMode.Orbit or ReplayCameraMode.Free)
        {
            Yaw += dx;
            Pitch = Math.Clamp(Pitch + dPitch, MinPitch, MaxPitch);
            return;
        }

        _yawOffset += dx;
        _pitchOffset += dPitch;
        Yaw += dx;
        Pitch = Math.Clamp(Pitch + dPitch, MinPitch, MaxPitch);
    }

    /// <summary>回転中心を画面の上で動かす（中ドラッグ）。追うのはやめる。</summary>
    public void Pan(Vector2 pixelDelta)
    {
        if (pixelDelta == Vector2.Zero) { return; }
        Release();
        var forward = Forward;
        var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
        var up = Vector3.Cross(right, forward);
        var perPixel = (Mode == ReplayCameraMode.Orbit ? Distance : 1f) * 0.0015f;
        var move = ((-pixelDelta.X * right) + (pixelDelta.Y * up)) * perPixel;
        if (Mode == ReplayCameraMode.Orbit) { Pivot += move; }
        else { Position += move; }
    }

    /// <summary>ホイール: 中心を回る方式なら寄る・離れる、目なら画角、自由なら前後に動く。</summary>
    public void Scroll(float notches)
    {
        if (notches == 0f) { return; }
        var factor = MathF.Pow(0.88f, notches);
        switch (Mode)
        {
            case ReplayCameraMode.Orbit:
                Distance = Math.Clamp(Distance * factor, MinDistance, MaxDistance);
                break;
            case ReplayCameraMode.Auto or ReplayCameraMode.Behind:
                _zoom = Math.Clamp(_zoom * factor, 0.2f, 6f);
                break;
            case ReplayCameraMode.FirstPerson:
                ZoomLens(notches);
                break;
            default:
                Position += Forward * (notches * 0.25f * _scale);
                break;
        }
    }

    /// <summary>
    /// キーで動かす。<paramref name="local"/> は (右, 上, 前) の向き（各 −1..1）。中心を回る方式では中心ごと水平に動かし、目・自由では視線の向きへ飛ぶ。
    /// 上下（QE）はどちらも鉛直。追っている間に動かすと、その場から手で操る方式へ移る。
    /// </summary>
    public void Move(Vector3 local, float seconds, float speedFactor)
    {
        if (local == Vector3.Zero || !(seconds > 0f)) { return; }
        Release();
        var step = MoveSpeed * _scale * speedFactor * seconds * (Mode == ReplayCameraMode.Orbit ? MathF.Max(0.4f, Distance / 1.3f) : 1f);
        var forward = Forward;
        if (Mode == ReplayCameraMode.Orbit)
        {
            forward.Y = 0f;
            forward = forward.LengthSquared() > 1e-8f ? Vector3.Normalize(forward) : Vector3.UnitZ;
        }

        var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
        var move = ((local.X * right) + (local.Z * forward) + (local.Y * Vector3.UnitY)) * step;
        if (Mode == ReplayCameraMode.Orbit) { Pivot += move; }
        else { Position += move; }
    }

    /// <summary>追う（毎フレーム）。<paramref name="poses"/> は今描いている時刻の全員の姿（物理の空間）。</summary>
    public void Update(ReplayFocus focus, IReadOnlyList<ReplayPose> poses, float seconds)
    {
        ArgumentNullException.ThrowIfNull(poses);
        _inRoom = focus.InRoom;
        if (Seat is { } chosen && poses.Count > 0 && chosen >= poses.Count) { Seat = 0; }
        switch (Mode)
        {
            case ReplayCameraMode.Auto:
                UpdateAuto(focus, poses, seconds);
                break;
            case ReplayCameraMode.Behind when Seat is { } seat && seat < poses.Count:
                UpdateBehind(poses, seat, seconds);
                break;
            case ReplayCameraMode.FirstPerson when Seat is { } seat && seat < poses.Count:
                UpdateFirstPerson(poses[seat], seconds);
                break;
            case ReplayCameraMode.Orbit or ReplayCameraMode.Free:
                UpdateFollow(focus, poses, seconds);
                break;
        }

        _cut = false;
    }

    private const float AutoPitch = 0.2f, BehindPitch = 0.3f;

    private void UpdateAuto(ReplayFocus focus, IReadOnlyList<ReplayPose> poses, float seconds)
    {
        var (center, radius) = Group(focus, poses, ReplayPoint.Pelvis);
        // 体が縦に入る距離と、全員が横に入る距離の遠い方（横の画角は 16:9 の目安）。
        var half = MathF.Tan(FovDegrees * MathF.PI / 360f);
        var tall = 0.5f * 2.9f * _scale / half; // 人の背丈に頭上の余裕と、下のバーに隠れる分
        var wide = (radius + (0.9f * _scale)) / (half * (16f / 9f));
        var distance = Math.Clamp(MathF.Max(tall, wide) * _zoom, MinDistance, MaxDistance);
        // 横の 2 つの側のうち、今の向きに近い方へ。
        var target = Yaw - _yawOffset;
        if (SideYaw(focus.RedChest, focus.BlueChest) is { } side)
        {
            var away = MathF.IEEERemainder(side - target, 2f * MathF.PI);
            target += MathF.Abs(away) > 0.5f * MathF.PI ? away - (MathF.Sign(away) * MathF.PI) : away;
        }

        Place(center, target + _yawOffset, AutoPitch + _pitchOffset, distance, AutoYawRate, seconds);
    }

    private void UpdateBehind(IReadOnlyList<ReplayPose> poses, int seat, float seconds)
    {
        var pose = poses[seat];
        var chest = Point(pose, ReplayFollowPart.Chest);
        // 体の向き = いちばん近い相手への向き（拳を振るたびに胸が回っても、画面は振れない）。相手がいなければ顔の向き。
        var facing = pose.Look;
        var nearest = float.MaxValue;
        for (var i = 0; i < poses.Count; i++)
        {
            var to = poses[i][ReplayPoint.Chest] - pose[ReplayPoint.Chest];
            to.Y = 0f;
            if (i != seat && to.Length() is > 0.1f and var d && d < nearest) { (facing, nearest) = (to, d); }
        }

        var yaw = MathF.Atan2(-facing.X, -facing.Z);
        // 肩越し: 中心を右へ少しずらし、本人の体で相手が隠れないようにする。
        var right = new Vector3(MathF.Cos(yaw), 0f, -MathF.Sin(yaw));
        Place(chest + (right * (0.28f * _scale)) + new Vector3(0f, 0.25f * _scale, 0f), yaw + _yawOffset, BehindPitch + _pitchOffset,
            Math.Clamp(1.9f * _scale * _zoom, MinDistance, MaxDistance), BehindYawRate, seconds);
    }

    private void UpdateFirstPerson(ReplayPose pose, float seconds)
    {
        var (yaw, pitch) = Angles(pose.Look);
        // 顔のボクセルの外（顔の面より少し前）に目を置く。
        Position = DisplaySpace.Standard.Point(pose[ReplayPoint.Head] + (pose.Look * 0.17f) + new Vector3(0f, 0.03f, 0f));
        Yaw = Damp(Yaw, yaw + _yawOffset, LookRate, seconds);
        var target = Math.Clamp(pitch + _pitchOffset, MinPitch, MaxPitch);
        Pitch = _cut ? target : Pitch + ((target - Pitch) * (1f - MathF.Exp(-LookRate * seconds)));
    }

    private void UpdateFollow(ReplayFocus focus, IReadOnlyList<ReplayPose> poses, float seconds)
    {
        Vector3? target = Seat is { } seat && seat < poses.Count ? Point(poses[seat], Part) : Everyone ? Group(focus, poses).Center : null;
        if (target is not { } point)
        {
            _lastFollowPoint = null;
            return;
        }

        if (Mode == ReplayCameraMode.Orbit)
        {
            Pivot = _lastFollowPoint is { } before && Vector3.Distance(before, point) > CutDistance ? point : CameraFollow.DampTarget(Pivot, point, FollowRate, seconds);
        }
        else if (_lastFollowPoint is { } last)
        {
            Position += point - last;
        }

        _lastFollowPoint = point;
    }

    /// <summary>中心・向き・距離へなめらかに寄せる（方式を替えた直後とシークで飛んだときは、すぐ移る）。</summary>
    private void Place(Vector3 pivot, float yaw, float pitch, float distance, float yawRate, float seconds)
    {
        var jump = _cut || (_lastFollowPoint is { } last && Vector3.Distance(last, pivot) > CutDistance);
        _lastFollowPoint = pivot;
        Pivot = jump ? pivot : CameraFollow.DampTarget(Pivot, pivot, FollowRate, seconds);
        Yaw = jump && _cut ? yaw : Damp(Yaw, yaw, yawRate, seconds);
        Pitch = Math.Clamp(pitch, MinPitch, MaxPitch);
        Distance = _cut ? distance : Distance + ((distance - Distance) * (1f - MathF.Exp(-FollowRate * 0.5f * seconds)));
    }

    private float Damp(float from, float to, float rate, float seconds) =>
        _cut ? to : from + (MathF.IEEERemainder(to - from, 2f * MathF.PI) * (1f - MathF.Exp(-rate * seconds)));

    /// <summary>全員の胸（<paramref name="point"/>）の真ん中と、いちばん遠い人までの距離（表示の空間）。</summary>
    private static (Vector3 Center, float Radius) Group(ReplayFocus focus, IReadOnlyList<ReplayPose> poses, ReplayPoint point = ReplayPoint.Chest)
    {
        if (poses.Count == 0)
        {
            return ((focus.RedChest + focus.BlueChest) * 0.5f, 0.5f * Vector3.Distance(focus.RedChest, focus.BlueChest));
        }

        var center = Vector3.Zero;
        foreach (var pose in poses) { center += DisplaySpace.Standard.Point(pose[point]) / poses.Count; }
        return (center, poses.Max(p => Vector3.Distance(DisplaySpace.Standard.Point(p[point]), center)));
    }

    /// <summary>自動・1 人につく方式で手で動かしたら、その場から手で操る方式へ移り、追うのをやめる。</summary>
    private void Release()
    {
        if (Mode is ReplayCameraMode.Auto or ReplayCameraMode.Behind) { SetMode(ReplayCameraMode.Orbit); }
        else if (Mode is ReplayCameraMode.FirstPerson) { SetMode(ReplayCameraMode.Free); }
        if (Mode == ReplayCameraMode.Orbit) { (Seat, Everyone) = (null, false); }
        _lastFollowPoint = null;
    }

    private void ClearOffsets()
    {
        (_yawOffset, _pitchOffset, _zoom, _cut) = (0f, 0f, 1f, true);
        _lastFollowPoint = null;
    }

    private static Vector3 Point(ReplayPose pose, ReplayFollowPart part) => DisplaySpace.Standard.Point(part switch
    {
        ReplayFollowPart.Head => pose[ReplayPoint.Head],
        ReplayFollowPart.LeftHand => pose.Find(ReplayPoint.LeftHand) ?? pose[ReplayPoint.LeftShoulder],
        ReplayFollowPart.RightHand => pose.Find(ReplayPoint.RightHand) ?? pose[ReplayPoint.RightShoulder],
        _ => pose[ReplayPoint.Chest],
    });

    /// <summary>2 人を真横から見る方位（重なっていれば null）。</summary>
    private static float? SideYaw(Vector3 red, Vector3 blue)
    {
        var line = blue - red;
        return new Vector2(line.X, line.Z).LengthSquared() > 1e-6f ? MathF.Atan2(line.X, line.Z) + (MathF.PI * 0.5f) : null;
    }

    private static (float Yaw, float Pitch) Angles(Vector3 direction) =>
        (MathF.Atan2(direction.X, direction.Z), Math.Clamp(MathF.Asin(Math.Clamp(direction.Y, -1f, 1f)), MinPitch, MaxPitch));

    /// <summary>方位と仰角の向き（yaw = pitch = 0 で +Z、pitch 正で上）。</summary>
    private static Vector3 Direction(float yaw, float pitch)
        => new(MathF.Cos(pitch) * MathF.Sin(yaw), MathF.Sin(pitch), MathF.Cos(pitch) * MathF.Cos(yaw));
}
