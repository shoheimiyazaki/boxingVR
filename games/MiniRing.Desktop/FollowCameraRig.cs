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
    /// 自分の選手の真後ろからの視点（TPS、<c>--control mouse</c>）: 始めは相手を正面に見る真後ろ。向きと高さはマウス <paramref name="look"/> [px] だけで動き、相手が動いても勝手には回らない。
    /// 中ボタンで真後ろへ戻る。ホイールで寄り引き。
    /// </summary>
    public void UpdateBehind(InputSnapshot input, FighterSense sense, Vector2 look, int round)
        => FollowBehind(sense, Elapsed(), look, input.ScrollDelta, recenter: input.WasMouseButtonPressed(MouseButton.Middle) || round != _round, round);

    internal void FollowBehind(FighterSense sense, float dt, Vector2 look = default, float zoom = 0f, bool recenter = false, int round = 0)
    {
        var player = sense.Self.Origin;
        _round = round;
        if (!_placed || recenter)
        {
            _yaw = CameraFollow.BehindYaw(player, sense.OpponentChest, _placed ? _yaw : camera.YawRadians);
            _pitch = CameraFollow.BehindPitch;
        }

        // 向きはこのクラスが持つ（カメラから読み戻すと、置いた時のずれが毎コマ積もって震える）。
        _yaw = MathF.IEEERemainder(_yaw - (look.X * LookRadiansPerPixel), 2f * MathF.PI);
        _pitch = Math.Clamp(_pitch + (look.Y * LookRadiansPerPixel), MinPitch, MaxPitch);
        _zoom = Math.Clamp(_zoom * MathF.Pow(0.9f, zoom), 0.6f, 2f);
        _pivot = _placed ? CameraFollow.DampTarget(_pivot, player, PivotRate, dt) : player;
        _placed = true;
        room.Clear(player, player, dt);
        var (eye, target) = CameraFollow.BehindView(_pivot, _yaw, _pitch, _zoom);
        camera.SetView(DisplaySpace.Standard.Point(eye), DisplaySpace.Standard.Point(target));
    }

    private const float LookRadiansPerPixel = 0.003f; // マウス 100 px で 17°
    private const float MinPitch = -0.15f, MaxPitch = 1.1f; // 床すれすれ〜見下ろし
    private const float PivotRate = 8f; // 体を追う速さ [1/s]。歩きには 0.13 s で追い、踏み込み・打ちの揺れは拾わない
    private float _yaw, _pitch;
    private float _zoom = 1f;
    private int _round;
    private Vector3 _pivot;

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
