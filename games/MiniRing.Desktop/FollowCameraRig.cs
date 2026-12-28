using System.Diagnostics;
using System.Numerics;
using Aigis.Platform;
using Aigis.Player;
using Silk.NET.Input;

namespace MiniRing.Desktop;

/// <summary>
/// 軌道カメラを、試合開始時の横アングルを基準に減衰のバネでゆっくり追従させる（描画だけ。試合の計算・記録には入らない）。
/// 中ボタンで回した分は、そのまま「後ろからのずれ」として保つ（離しても元の後ろへは戻さない）。
/// カメラは表示の空間（部屋）にあり、追う点は物理の空間で決めて <see cref="DisplaySpace"/> で移す。
/// </summary>
internal sealed class FollowCameraRig(RoomCamera room)
{
    private readonly OrbitCamera camera = room.Orbit;
    private const float RadiansPerPixel = 0.005f; // OrbitCamera.ApplyDrag の既定
    private long _last = Stopwatch.GetTimestamp();
    private float _userOffset;
    private bool _placed;

    public void Update(InputSnapshot input, FighterSense sense) => Follow(input, sense, Elapsed());

    /// <summary>
    /// 2 人の真ん中だけを追う（向きは変えない）: 1 人の後ろにつかない場面（観戦・2 人の対戦・従来の操作）。
    /// 前はこの場面のカメラが動かず、広い試合場で選手が画面の外へ出た。
    /// </summary>
    public void UpdateBoth(FighterSense sense) => FollowBoth(sense, Elapsed());

    /// <summary>
    /// 自分の選手の肩越し（TPS）: いつも選手の背中側の右肩の上から、相手を画面の中ほどに見る。「画面の右・上」が選手の右・上になるので、マウスの向きがそのまま刃の向きになる。
    /// 中ボタンで回した分は、離すと背中へ戻る（向きの意味を崩さない）。ホイールの寄り引きは残る。
    /// </summary>
    public void UpdateShoulder(InputSnapshot input, FighterSense sense)
        => FollowShoulder(sense, Elapsed(), orbiting: input.IsMouseButtonDown(MouseButton.Middle), zoom: input.ScrollDelta);

    internal void FollowShoulder(FighterSense sense, float dt, bool orbiting = false, float zoom = 0f)
    {
        var player = sense.Self.Origin;
        _shoulderZoom = Math.Clamp(_shoulderZoom * MathF.Pow(0.9f, zoom), 0.6f, 2f);
        room.Clear(player, sense.OpponentChest, dt);
        var behind = CameraFollow.BehindYaw(player, sense.OpponentChest, camera.YawRadians);
        var yaw = !_placed ? behind : orbiting ? camera.YawRadians : CameraFollow.DampYaw(camera.YawRadians, behind, ShoulderYawRate, dt);
        var (eye, target) = CameraFollow.ShoulderView(player, yaw, Gap(sense), _shoulderZoom);
        _shoulderTarget = _placed ? CameraFollow.DampTarget(_shoulderTarget, target, ShoulderMoveRate, dt) : target;
        _placed = true;
        var offset = eye - target;
        camera.SetView(DisplaySpace.Standard.Point(_shoulderTarget + offset), DisplaySpace.Standard.Point(_shoulderTarget));
    }

    // 肩越しは狙う視点なので、追うだけの視点（CameraFollow.DefaultRate）より速く、体の揺れは拾わない速さ [1/s]。
    private const float ShoulderYawRate = 6f;
    private const float ShoulderMoveRate = 9f;
    private float _shoulderZoom = 1f;
    private Vector3 _shoulderTarget;

    internal void FollowBoth(FighterSense sense, float dt)
    {
        room.Widen(sense.Self.Origin, sense.OpponentChest, dt);
        room.Clear(sense.Self.Origin, sense.OpponentChest, dt);
        camera.Target = CameraFollow.DampTarget(camera.Target, DisplaySpace.Standard.Point(CameraFollow.Focus(sense.Self.Origin, sense.OpponentChest, room.FocusHeight, 0.5f)), CameraFollow.DefaultRate, dt);
    }

    private static float Gap(FighterSense sense) => Vector2.Distance(new(sense.Self.Origin.X, sense.Self.Origin.Z), new(sense.OpponentChest.X, sense.OpponentChest.Z));

    private float Elapsed()
    {
        var now = Stopwatch.GetTimestamp();
        var dt = Math.Clamp((float)Stopwatch.GetElapsedTime(_last, now).TotalSeconds, 0f, 0.1f);
        _last = now;
        return dt;
    }

    /// <summary><paramref name="dt"/> 秒ぶん追う（<paramref name="input"/> が null なら手の操作なし）。</summary>
    internal void Follow(InputSnapshot? input, FighterSense sense, float dt)
    {
        var player = sense.Self.Origin;
        var opponent = sense.OpponentChest;
        var share = CameraFollow.ShareToSeeBoth(Gap(sense), room.HalfWidth);
        var focus = DisplaySpace.Standard.Point(CameraFollow.Focus(player, opponent, room.FocusHeight, share));
        var behind = CameraFollow.BehindYaw(player, opponent, camera.YawRadians);
        if (!_placed)
        {
            _placed = true;
            _userOffset = MathF.IEEERemainder(camera.YawRadians - behind, 2f * MathF.PI);
            return;
        }

        room.Widen(sense.Self.Origin, sense.OpponentChest, dt);
        room.Clear(sense.Self.Origin, sense.OpponentChest, dt);
        camera.Target = CameraFollow.DampTarget(camera.Target, focus, CameraFollow.DefaultRate, dt);
        var stick = input is null ? Vector2.Zero : GamepadIntent.Stick(input.GetGamepadRightStick(0));
        if (stick != Vector2.Zero)
        {
            camera.ApplyDrag(stick * (GamepadIntent.CameraRadiansPerSecond * dt / RadiansPerPixel), RadiansPerPixel);
            _userOffset = MathF.IEEERemainder(camera.YawRadians - behind, 2f * MathF.PI);
            return;
        }
        if (input?.IsMouseButtonDown(MouseButton.Middle) == true)
        {
            _userOffset = MathF.IEEERemainder(camera.YawRadians - behind, 2f * MathF.PI);
            return;
        }

        var next = CameraFollow.DampYaw(camera.YawRadians, behind + _userOffset, CameraFollow.DefaultRate, dt);
        camera.ApplyDrag(new Vector2(-(next - camera.YawRadians) / RadiansPerPixel, 0f), RadiansPerPixel);
    }
}
