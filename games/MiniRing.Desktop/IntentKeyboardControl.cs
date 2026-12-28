using System.Numerics;
using Aigis.Platform;
using Silk.NET.Input;
using MiniRing.Weapons;

namespace MiniRing.Desktop;

/// <summary>キーを意図へ写すだけのホスト側。経路の生成はゲーム本体へ委ねる。<paramref name="mouse"/> ならマウスの動きも読む（<see cref="MouseStance"/>）。</summary>
internal sealed class IntentKeyboardControl(WeaponKind? weapon = null, bool karate = false, MiniRing.Bots.BotStyle? style = null, bool bladePlan = false, bool mouse = false,
    MiniRing.Bots.WeaponStyle? weaponStyle = null)
{
    private MouseStance _stance = new();
    private DesktopFighterControl _control = new(weapon, karate, style, bladePlan, weaponStyle);
    private int? _round;

    /// <summary>
    /// マウスの動きのうち、カメラを回す分 [px]: ボタン（素手では Space も）を押している間は体・武器の向きに使うので 0（視点は止まる）。
    /// </summary>
    public static Vector2 Look(InputSnapshot input, FighterSense sense)
        => ForBody(input, sense.SelfWeapon.Held) ? Vector2.Zero : MouseStance.Clean(input.MouseDelta);

    private static bool ForBody(InputSnapshot input, bool armed)
        => input.IsMouseButtonDown(MouseButton.Left) || input.IsMouseButtonDown(MouseButton.Right) || (!armed && input.IsKeyDown(Key.Space));

    // cameraYaw はカメラの向き（OrbitCamera.YawRadians）。矢印・WASD はカメラ基準で、入力の段階でワールドの方向へ直す。
    public BoxingInput Read(InputSnapshot input, FighterSense sense, float dt, int round, float cameraYaw)
    {
        // ラウンドのやり直しはキーボードの R だけ。コントローラの Start / Back では押し間違えで試合が戻っていた（ユーザーの指定）。
        var reset = input.WasKeyPressed(Key.R);
        if (reset || _round != round)
        {
            _control = new DesktopFighterControl(weapon, karate, style, bladePlan, weaponStyle);
            _stance = new MouseStance();
            _round = round;
        }

        static float Axis(bool positive, bool negative) => (positive ? 1f : 0f) - (negative ? 1f : 0f);
        var keys = new Vector2(
            Axis(input.IsKeyDown(Key.Right) || input.IsKeyDown(Key.D), input.IsKeyDown(Key.Left) || input.IsKeyDown(Key.A)),
            Axis(input.IsKeyDown(Key.Up) || input.IsKeyDown(Key.W), input.IsKeyDown(Key.Down) || input.IsKeyDown(Key.S)));
        var pad = GamepadIntent.Map(input.GamepadLeftStick,
            input.IsGamepadButtonDown(GamepadButton.West), input.IsGamepadButtonDown(GamepadButton.North),
            input.IsGamepadButtonDown(GamepadButton.South), cameraYaw);
        var movement = CameraFollow.ToWorld(keys, cameraYaw) + pad.World!.Value;
        if (movement.LengthSquared() > 1f)
        {
            movement = Vector2.Normalize(movement);
        }
        var light = input.IsKeyDown(Key.J) || input.IsMouseButtonDown(MouseButton.Right) || pad.Light;
        var heavy = input.IsKeyDown(Key.K) || input.IsMouseButtonDown(MouseButton.Left) || pad.Heavy;
        Vector2? lean = mouse ? _stance.Update(ForBody(input, sense.SelfWeapon.Held) ? input.MouseDelta : Vector2.Zero, sense.SelfWeapon.Held, heavy, light, dt) : null;
        var intent = new FighterIntent(Vector2.Zero, light, heavy,
            input.IsKeyDown(Key.Space) || pad.Evade, movement,
            Step: input.IsKeyDown(Key.L) || input.IsKeyDown(Key.ShiftLeft) || input.IsKeyDown(Key.ShiftRight) || input.IsGamepadButtonDown(GamepadButton.East),
            Grab: input.IsKeyDown(Key.G) || input.IsGamepadButtonDown(GamepadButton.RightShoulder), Lean: lean);
        return new BoxingInput(_control.Read(intent, sense, dt, input.IsKeyDown(Key.F), input.IsKeyDown(Key.ControlLeft)), reset);
    }
}
