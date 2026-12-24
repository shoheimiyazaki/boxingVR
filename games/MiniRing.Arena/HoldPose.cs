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
        var weapon = MiniRing.Characters.CharacterRoster.ParseWeaponName(o.Get("weapon") ?? "katana");
        var seconds = o.Float("seconds", 5f, min: 1f);
        var seed = o.Int("seed", 1);
        var video = o.Get("out");
        using var recorder = video is null ? null : new FrameRecorder(video, o.Int("width", 1280, min: 320), o.Int("height", 720, min: 240), 30);
        var hands = MiniRing.Bots.FormSwordsman.HasForms(weapon) ? MiniRing.Bots.FormSwordsman.Spacing(weapon) : 0f;
        var spacing = hands != 0f ? hands : MiniRing.Motion.SwordForms.KatanaSpacing;
        var control = new HoldControl(spec, spacing) { Feet = hands != 0f ? MiniRing.Bots.WeaponCatalog.Textbook(weapon).Feet : MiniRing.Motion.SwordForms.KatanaFeet,
            From = o.Get("from-guard") is not null ? MiniRing.Bots.FormSwordsman.Guard(weapon) : null };
        using var game = new BoxingGame(null, seed: seed, corners: new BoxingCorners("stand", _ => new MiniRing.StandGuard(), _ => control, PlayerWeapon: weapon, PlayerTwoHanded: true).StartingAtCorners()); // 長柄の先が相手に触れない距離から
        var sword = game.WeaponOf(game.Player)!;
        const float Dt = 1f / 240f;
        // 守りの台帳と同じ量（頭から見た握り・切っ先と、命令との差）を、後半の半分（落ち着いた後）で集める: 静止の構えのぶれ = 「構えができている」の許容値の材料。
        var ledger = new MiniRing.Training.DefenseLedger(game, every: 4);
        var i = 0;
        var leftGrips = false;
        for (var t = 0f; t < seconds; t += Dt)
        {
            game.Step(default, Dt);
            ledger.Observe(++i * Dt);
            var gripping = game.Player.GripsWeapon(Hand.Left);
            if (gripping != leftGrips) { Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{t:0.00} s 左手が{(gripping ? "握った" : "放した")}")); leftGrips = gripping; }
            recorder?.Frame(game, t, $"静止した構え  {spec}", "刀を顔の上へ", null, game.Player.HeadPosition);
        }

        var settled = ledger.Samples.Where(s => s.Side == 0 && s.T >= seconds * 0.5f).ToList();
        if (settled.Count > 0)
        {
            var mean = new MiniRing.Training.HeadVec(settled.Average(s => s.Grip.Right), settled.Average(s => s.Grip.Up), settled.Average(s => s.Grip.Forward));
            var meanTip = new MiniRing.Training.HeadVec(settled.Average(s => s.Tip.Right), settled.Average(s => s.Tip.Up), settled.Average(s => s.Tip.Forward));
            static float P(IEnumerable<float> xs, float q)
            {
                var a = xs.Where(float.IsFinite).OrderBy(x => x).ToArray();
                return a.Length == 0 ? float.NaN : a[Math.Clamp((int)MathF.Round(q * (a.Length - 1)), 0, a.Length - 1)];
            }

            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"台帳の量（後半 {settled.Count} 歩、頭から見た 右・上・前 / 腕の長さ）: 握りの平均 {mean} 切っ先の平均 {meanTip}"));
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"  平均からのぶれ 握り p50 {P(settled.Select(s => s.Grip.DistanceTo(mean)), 0.5f):0.000} p99 {P(settled.Select(s => s.Grip.DistanceTo(mean)), 0.99f):0.000}・切っ先 p50 {P(settled.Select(s => s.Tip.DistanceTo(meanTip)), 0.5f):0.000} p99 {P(settled.Select(s => s.Tip.DistanceTo(meanTip)), 0.99f):0.000}"));
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"  命令との差 握り p50 {P(settled.Select(s => MiniRing.Training.DefenseJudge.TrackingError(s).Grip), 0.5f):0.000} p99 {P(settled.Select(s => MiniRing.Training.DefenseJudge.TrackingError(s).Grip), 0.99f):0.000}・切っ先 p50 {P(settled.Select(s => MiniRing.Training.DefenseJudge.TrackingError(s).Tip), 0.5f):0.000} p99 {P(settled.Select(s => MiniRing.Training.DefenseJudge.TrackingError(s).Tip), 0.99f):0.000}"));
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"  頭の上の覆いの離れ（高さ {MiniRing.Training.DefenseTolerances.Default.CoverHeight:0.00} 腕より上）p50 {P(settled.Select(s => MiniRing.Training.DefenseJudge.CoverDistance(s.Grip, s.Tip, MiniRing.Training.DefenseTolerances.Default.CoverHeight)), 0.5f):0.000}"));
        }

        var state = game.World.GetState(sword.Body.BodyId);
        var body = game.Player.Frame;
        Vector3 Local(Vector3 p) => body.WorldToLocal(p) / game.Player.ArmReach;
        var axis = body.InverseRotate(Vector3.Transform(Vector3.UnitX, state.Orientation));
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"落ち着いた所（体フレーム、腕の長さ） 右手 {Local(game.Player.GloveCenter(Hand.Right)):0.00} 左手 {Local(game.Player.GloveCenter(Hand.Left)):0.00} 武器の向き {axis:0.00}（方位角 {MathF.Atan2(axis.X, axis.Z):0.00} 仰角 {MathF.Asin(Math.Clamp(axis.Y, -1f, 1f)):0.00}）"));
        string Grip(Hand h) => game.Player.GripsWeapon(h) && game.Player.GripX(h) is { } x ? string.Create(CultureInfo.InvariantCulture, $"握っている（柄の {x:+0.00;-0.00} m）") : "握っていない";
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{Weapon.NameOf(weapon)} 質量 {Weapon.MassOf(Weapon.Build(weapon)):0.00} kg・右手から先 {Weapon.TipOf(weapon).X - Weapon.GripOf(weapon).X:0.00} m"));
        Console.WriteLine($"握り 右手 {Grip(Hand.Right)}・左手 {Grip(Hand.Left)}");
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
        // 体の枠のローカルは +X が左（BodyFrame.Right はヨー 0 で −X）。2026-12-21 まで「体の右」と書いていたのは誤り。
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"頭から見た（体の枠のローカル） 握り({gr.X:0.00},{gr.Y:0.00},{gr.Z:0.00}) 切っ先({tr.X:0.00},{tr.Y:0.00},{tr.Z:0.00})（体の左,上,前 / 腕の長さ）"));
        return 0;
    }
}
