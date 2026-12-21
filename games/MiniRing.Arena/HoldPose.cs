using System.Globalization;
using System.Numerics;
using MiniRing.Weapons;

namespace MiniRing.Arena;

/// <summary>
/// 静止した構えの確かめ（<c>holdpose --pose x,y,z,方位角,仰角 [--weapon katana] [--seconds 5] --out a.mp4</c>）: 相手は立っているだけ（攻めない）で、
/// 握りの手の位置（体フレーム、腕の長さ = 1）と刀の向き（方位角: 正 = 左、仰角: 正 = 上 [rad]）を目標に渡して止まる。
/// 体はバネで追うだけ（姿勢を書き込まない）。終わりに、刀の位置を顔・頭の位置と並べて出す。
/// </summary>
internal static class HoldPose
{
    public static int Run(Options o)
    {
        var spec = o.Get("pose") ?? throw new ArgumentException("--pose x,y,z,方位角,仰角 が要ります。");
        var weapon = Enum.Parse<WeaponKind>(o.Get("weapon") ?? "Katana", ignoreCase: true);
        var seconds = o.Float("seconds", 5f, min: 1f);
        var seed = o.Int("seed", 1);
        var video = o.Get("out");
        using var recorder = video is null ? null : new FrameRecorder(video, o.Int("width", 1280, min: 320), o.Int("height", 720, min: 240), 30);
        var spacing = MiniRing.Motion.SwordForms.KatanaSpacing;
        var control = new HoldControl(spec, spacing);
        using var game = new BoxingGame(null, seed: seed, corners: new BoxingCorners("stand", _ => new MiniRing.StandGuard(), _ => control, PlayerWeapon: weapon, PlayerTwoHanded: true));
        var sword = game.WeaponOf(game.Player)!;
        const float Dt = 1f / 240f;
        for (var t = 0f; t < seconds; t += Dt)
        {
            game.Step(default, Dt);
            recorder?.Frame(game, t, $"静止した構え  {spec}", "刀を顔の上へ", null, game.Player.HeadPosition);
        }

        var state = game.World.GetState(sword.Body.BodyId);
        var tip = state.Position + Vector3.Transform(Weapon.TipOf(sword.Kind), state.Orientation);
        var head = game.Player.HeadPosition;
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"頭 {head.Y:0.00} m、刀の先 高さ {tip.Y:0.00} m（頭との差 {tip.Y - head.Y:+0.00;-0.00}）、刀の位置 高さ {state.Position.Y:0.00} m（頭との差 {state.Position.Y - head.Y:+0.00;-0.00}）"));
        // 頭に対する刃の位置と向き（体の枠、腕の長さ。weaponexcitement --trace-stance と同じ量）: 構えができているかの判定に使う。
        var frame = game.Player.Frame;
        var reach = game.Player.ArmReach;
        var headL = frame.WorldToLocal(head) / reach;
        var gripL = frame.WorldToLocal(state.Position + Vector3.Transform(Weapon.GripOf(sword.Kind), state.Orientation)) / reach;
        var tipL = frame.WorldToLocal(tip) / reach;
        var gr = gripL - headL;
        var tr = tipL - headL;
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"頭から見た 握り({gr.X:0.00},{gr.Y:0.00},{gr.Z:0.00}) 切っ先({tr.X:0.00},{tr.Y:0.00},{tr.Z:0.00})（体の右,上,前 / 腕の長さ）"));
        return 0;
    }
}
