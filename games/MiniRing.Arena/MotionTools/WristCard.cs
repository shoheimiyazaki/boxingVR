using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Characters;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Arena.MotionTools;

/// <summary>
/// wristcard（2026-12-16、刀の握りと手首の可動域）: 名簿のキャラの剣の 1 振り（<see cref="SwordPractice.Swing"/>、motioncard --scene sword --char と同じ）で、
/// 握る手ごとに、前腕と刃のなす角（手首の曲がり）・肘の角度と、刃先の速さの出どころを測る。読むだけで試合を変えない。
/// <list type="bullet">
/// <item>刃先の速さ v = 武器の剛体の速さ + ω_武器 × (刃先 − 武器の重心)。前腕に武器を固めたときの刃先の速さ（腕が運ぶ分）= 前腕の速さ + ω_前腕 × (刃先 − 前腕の重心)、
/// 上腕に固めたときの速さ（肩・胴・脚が運ぶ分）も同じ式。手首の分 = v − 前腕の分、肘の分 = 前腕の分 − 上腕の分。割合は v への射影 (分 · v) / |v|²（足すと 1）。</item>
/// <item>前腕と刃の角: 肘 → 手首（拳の中心）の向きと刃の向き（武器のローカル X）のなす角。0° は刃が前腕の延長、90° は直角。</item>
/// </list>
/// </summary>
internal static class WristCard
{
    public static readonly string[] OptionNames = ["char", "form", "tune", "seed", "victim", "out", "label"];

    private const float Dt = 1f / 240f;

    private sealed record Row(float Time, bool Active, float TipSpeed, float ShoulderShare, float ElbowShare, float WristShare, float AngleR, float AngleL, float ElbowR, float ElbowL, float Elevation, bool GripL = false, Vector3 Wrist = default, float ReachCmd = 0f, float ReachAct = 0f, float Axial = 0f, float ThetaR = 0f, int OwnCells = 0, int FoeCells = 0, float Tilt = 0f, Vector3 BladeBody = default, Vector3 EdgeBody = default, Vector3 VelBody = default);

    public static int Run(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        var who = CharacterRoster.Get(o.Get("char") ?? "jin");
        var style = who.WeaponStyle ?? throw new ArgumentException($"{who.Id} は武器のボットを持ちません。");
        var forms = (o.Get("form") ?? "flow-kesa").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var seed = o.Int("seed", 1);
        var c = CultureInfo.InvariantCulture;
        var summary = new StringBuilder();
        summary.AppendLine(string.Create(c, $"# wristcard {who.Id} physics {Fighter.PhysicsVersion} logic {MiniRing.Bots.BoxerBot.LogicVersion} seed {seed} {o.Get("label") ?? ""}"));
        summary.AppendLine("form\ttipPeak m/s\tshoulder+trunk\telbow\twrist\tangleR min..max deg\tangleR at peak\telbowR min..max\tcells\tself\timpact m/s\tthrust m/s\tinward elbow max deg\tinward share\tcutting m/s\tcontact m/s\tcontact s\ttilt fast deg\ttilt contact deg\tcmd tilt deg\tcmd roll min..max deg");
        foreach (var form in forms)
        {
            var tuneName = o.Get("tune") ?? "trained";
            var tune = tuneName == "textbook" ? FormTune.Identity : style.Forms?.GetValueOrDefault(form) ?? FormTune.Identity;
            var rows = new List<Row>();
            var outcome = SwordPractice.Swing(who, style, SwordPractice.Technique(who, form, tune), seed, SwordPractice.Victim(o.Get("victim") ?? "standard"),
                (game, t, active) => rows.Add(Measure(game, game.Player, t, active)));
            var swing = rows.Where(r => r.Active).ToList();
            if (swing.Count == 0)
            {
                summary.AppendLine(form + "\t(振らなかった)");
                continue;
            }

            // 刃先の最速（構えから型の始めへ移る跳びを除くため、型の中の後ろ 3/4 で探す: 斬りの本体は振りかぶりの後）。
            var search = swing.Skip(swing.Count / 4).ToList();

            // 斬っている間の刃先の速さ: 相手のセルが減った歩ごとの刃先の速さを、その歩で減ったセルの数で重みづけた平均（構えから型へ移る途中のかすりより、深く斬った歩が効く）。
            // 当たった時の最速: 相手のセルが減った歩それぞれの、直前 0.05 秒（SwordPractice.ImpactWindow）の刃先の最速のうち、いちばん速いもの（刃が相手に入った瞬間の速さ。
            // 押し込んで削り続ける歩は直前も遅いので選ばれない）。その歩の時刻も出す。
            var window = (int)MathF.Round(SwordPractice.ImpactWindow / Dt);
            var cut = swing.Select((r, i) => i == 0 ? 0 : Math.Max(0, swing[i - 1].FoeCells - r.FoeCells)).ToArray();
            var cutting = cut.Sum() == 0 ? 0f : swing.Select((r, i) => r.TipSpeed * cut[i]).Sum() / cut.Sum();
            var contacts = Enumerable.Range(0, cut.Length).Where(i => cut[i] > 0)
                .Select(i => (Speed: swing.Skip(Math.Max(0, i - window)).Take(Math.Min(i, window) + 1).Max(r => r.TipSpeed), At: swing[i].Time)).ToList();
            var (mainHit, mainAt) = contacts.Count == 0 ? (0f, 0f) : contacts.MaxBy(x => x.Speed);
            var peak = search.MaxBy(r => r.TipSpeed)!;
            var fast = search.Where(r => r.TipSpeed >= 0.5f * peak.TipSpeed).ToList();
            float Mean(Func<Row, float> f) => fast.Sum(r => f(r) * r.TipSpeed * r.TipSpeed) / fast.Sum(r => r.TipSpeed * r.TipSpeed);
            summary.AppendLine(string.Create(c,
                $"{form}\t{peak.TipSpeed:0.00}\t{Mean(r => r.ShoulderShare):0.00}\t{Mean(r => r.ElbowShare):0.00}\t{Mean(r => r.WristShare):0.00}\t{swing.Min(r => r.AngleR):0}..{swing.Max(r => r.AngleR):0}\t{peak.AngleR:0}\t{swing.Min(r => r.ElbowR):0}..{swing.Max(r => r.ElbowR):0}\t{outcome.Cells}\t{outcome.SelfCells}\t{outcome.ImpactSpeed:0.00}\t{search.Max(r => r.Axial):0.00}\t{swing.Max(r => r.ThetaR):0}\t{swing.Count(r => r.ThetaR > ElbowCard.InwardDegrees) / (float)swing.Count:0.00}\t{cutting:0.00}\t{mainHit:0.00}\t{mainAt:0.000}\t{Mean(r => r.Tilt):0}\t{TiltAt(swing, mainAt):0}\t{CommandedTilt(SwordPractice.Technique(who, form, tune).Motion):0}\t{CommandedRoll(SwordPractice.Technique(who, form, tune).Motion)}"));
            if (Environment.GetEnvironmentVariable("WRIST_DUMP") is not null)
            {
                var m = SwordPractice.Technique(who, form, tune).Motion;
                for (var i = 0; i < m.Frames.Count; i += 2)
                {
                    var f = m.Frames[i];
                    Console.WriteLine(string.Create(c, $"  cmd {i * m.FrameTime:0.000} right {V(f.Right)} blade {V(f.Blade)} edge {V(f.Edge)} twist {f.Twist:0.00}"));
                }
            }

            if (o.Get("out") is { } outPath)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
                var tsv = new StringBuilder("time\tactive\ttip\tshoulder\telbow\twrist\tangleR\tangleL\telbowR\telbowL\televation\tgripL\tdorsalR\tradialR\ttwistR\treachCmd\treachAct\tthetaR\townCells\tfoeCells\ttilt\tbladeB\tedgeB\tvelB\n");
                foreach (var r in rows.Where(r => r.Active))
                {
                    tsv.AppendLine(string.Create(c, $"{r.Time:0.000}\t{(r.Active ? 1 : 0)}\t{r.TipSpeed:0.000}\t{r.ShoulderShare:0.000}\t{r.ElbowShare:0.000}\t{r.WristShare:0.000}\t{r.AngleR:0.0}\t{r.AngleL:0.0}\t{r.ElbowR:0.0}\t{r.ElbowL:0.0}\t{r.Elevation:0.0}\t{(r.GripL ? 1 : 0)}\t{r.Wrist.X:0.0}\t{r.Wrist.Y:0.0}\t{r.Wrist.Z:0.0}\t{r.ReachCmd:0.00}\t{r.ReachAct:0.00}\t{r.ThetaR:0.0}\t{r.OwnCells}\t{r.FoeCells}\t{r.Tilt:0.0}\t{V(r.BladeBody)}\t{V(r.EdgeBody)}\t{V(Vector3.Normalize(r.VelBody))}"));
                }

                File.WriteAllText(outPath.Replace(".tsv", "", StringComparison.Ordinal) + "." + form + ".tsv", tsv.ToString());
            }
        }

        Console.Write(summary.ToString());
        return 0;
    }

    /// <summary>
    /// 型の目標（体フレーム）の刃筋のずれ [deg]: 目標の剣先の速さが刃の面から外れた角度を、速さの 2 乗で重みづけた平均（剣先が 2 腕長 / s 以上の間）。
    /// 実際の <c>tilt fast</c> との差が、体（手首の可動域・サーボの遅れ・胴の回り）で出たずれ。
    /// </summary>
    private static float CommandedTilt(SwordMotion motion)
    {
        const float Blade = 1.7f;
        var frames = motion.Frames;
        double sum = 0, weight = 0;
        for (var i = 1; i < frames.Count - 1; i++)
        {
            var f = frames[i];
            var v = ((frames[i + 1].Right + (frames[i + 1].Blade * Blade)) - (frames[i - 1].Right + (frames[i - 1].Blade * Blade))) / (2f * motion.FrameTime);
            if (v.Length() < 2f)
            {
                continue;
            }

            var flat = Vector3.Normalize(Vector3.Cross(f.Blade, f.Edge));
            var tilt = MathF.Atan2(MathF.Abs(Vector3.Dot(v, flat)), Vector3.Dot(v, f.Edge)) * 180f / MathF.PI;
            var w = v.LengthSquared();
            sum += tilt * w;
            weight += w;
        }

        return weight > 0 ? (float)(sum / weight) : 0f;
    }

    /// <summary>型の目標の、刃の長さ軸まわりの回り（構えの刃の向きを、剣の向きの最短の回りで運んだ向きからの角度）の最小..最大 [deg]。手首の回内外の可動域（±80° の 8 割）と比べる。</summary>
    private static string CommandedRoll(SwordMotion motion)
    {
        var f0 = motion.Frames[0];
        float lo = 0f, hi = 0f;
        foreach (var f in motion.Frames)
        {
            var axis = Vector3.Cross(f0.Blade, f.Blade);
            var carried = f0.Edge;
            if (axis.LengthSquared() > 1e-8f)
            {
                axis = Vector3.Normalize(axis);
                var angle = MathF.Acos(Math.Clamp(Vector3.Dot(f0.Blade, f.Blade), -1f, 1f));
                carried = Vector3.Transform(f0.Edge, Quaternion.CreateFromAxisAngle(axis, angle));
            }

            var roll = MathF.Atan2(Vector3.Dot(Vector3.Cross(carried, f.Edge), f.Blade), Vector3.Dot(carried, f.Edge)) * 180f / MathF.PI;
            lo = MathF.Min(lo, roll);
            hi = MathF.Max(hi, roll);
        }

        return $"{lo:0}..{hi:0}";
    }

    private static string V(Vector3 v) => string.Create(CultureInfo.InvariantCulture, $"{v.X:0.00},{v.Y:0.00},{v.Z:0.00}");

    private static Vector3 Dir(Fighter me, Vector3 local, Quaternion orientation) =>
        me.Frame.WorldToLocal(me.Frame.Origin + Vector3.Transform(local, orientation)) - me.Frame.WorldToLocal(me.Frame.Origin);

    /// <summary>時刻 <paramref name="at"/> の刃筋のずれ（当たりが無ければ 0）。</summary>
    private static float TiltAt(IReadOnlyList<Row> swing, float at) => at <= 0f ? 0f : swing.MinBy(r => MathF.Abs(r.Time - at))!.Tilt;

    private static Row Measure(BoxingGame game, Fighter me, float t, bool active)
    {
        var world = game.World;
        var hand = me.WieldedBody(Hand.Right) is not null ? Hand.Right : Hand.Left;
        var weaponBody = me.WieldedBody(hand);
        var weapon = game.WeaponOf(me);
        if (weaponBody is not { } wb || weapon is null)
        {
            return new Row(t, active, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
        }

        var w = world.GetState(wb);
        var f = world.GetState(me.ForearmId(hand));
        var u = world.GetState(me.UpperArmId(hand));
        var tip = w.Position + Vector3.Transform(Weapon.TipOf(weapon.Kind), w.Orientation);
        var vTip = w.LinearVelocity + Vector3.Cross(w.AngularVelocity, tip - w.Position);
        var vArm = f.LinearVelocity + Vector3.Cross(f.AngularVelocity, tip - f.Position);
        var vUpper = u.LinearVelocity + Vector3.Cross(u.AngularVelocity, tip - u.Position);
        var sq = MathF.Max(vTip.LengthSquared(), 1e-6f);
        var blade = Vector3.Transform(Vector3.UnitX, w.Orientation);
        return new Row(t, active, vTip.Length(), Vector3.Dot(vUpper, vTip) / sq, Vector3.Dot(vArm - vUpper, vTip) / sq, Vector3.Dot(vTip - vArm, vTip) / sq,
            Angle(me, Hand.Right, blade), Angle(me, Hand.Left, blade), ElbowAngle(me, Hand.Right), ElbowAngle(me, Hand.Left),
            MathF.Asin(Math.Clamp(blade.Y, -1f, 1f)) * 180f / MathF.PI, me.HandGripOn(Hand.Left) is not null,
            me.WristAngles(Hand.Right) is { } a ? new Vector3(a.Dorsal, a.Radial, a.Twist) * (180f / MathF.PI) : new Vector3(float.NaN),
            Vector3.Distance(me.HandTargetWorld(Hand.Right), me.ShoulderPosition(Hand.Right)) / me.ArmReach,
            Vector3.Distance(me.GloveCenter(Hand.Right), me.ShoulderPosition(Hand.Right)) / me.ArmReach, Vector3.Dot(vTip, blade),
            ElbowCard.Theta(me, Hand.Right), me.Voxels?.Parts.Sum(p => p.Body.Grid.FilledCount) ?? 0, game.Cpu.Voxels?.Parts.Sum(p => p.Body.Grid.FilledCount) ?? 0,
            EdgeTilt(vTip, w.Orientation), Dir(me, Vector3.UnitX, w.Orientation), Dir(me, -Vector3.UnitY, w.Orientation), Dir(me, vTip, Quaternion.Identity));
    }

    /// <summary>
    /// 刃筋のずれ [deg]: 刃先の速さ（刃の長さ軸に垂直な分）が、刃の面（長さ軸と縁の軸のなす面）から外れた角度。0° は縁が進行方向を向いた「刃筋が通った」振り、
    /// 90° は刃の腹で打つ。<c>bladecut --mode audit</c> の tilt と同じ式（縁 = 武器のローカル −Y、腹の法線 = ローカル Z）。
    /// </summary>
    internal static float EdgeTilt(Vector3 velocity, Quaternion orientation)
    {
        var edge = Vector3.Transform(-Vector3.UnitY, orientation);
        var flat = Vector3.Transform(Vector3.UnitZ, orientation);
        return MathF.Atan2(MathF.Abs(Vector3.Dot(velocity, flat)), Vector3.Dot(velocity, edge)) * 180f / MathF.PI;
    }

    /// <summary>前腕（肘 → 拳の中心）と刃の向きのなす角 [deg]。</summary>
    private static float Angle(Fighter me, Hand hand, Vector3 blade)
    {
        var forearm = me.GloveCenter(hand) - me.ElbowPosition(hand);
        return forearm.LengthSquared() < 1e-8f ? 0f : MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(forearm), blade), -1f, 1f)) * 180f / MathF.PI;
    }

    /// <summary>肘の角度 [deg]（180° = 伸び切り）。</summary>
    private static float ElbowAngle(Fighter me, Hand hand) => MotionMetrics.AngleAt(me.ShoulderPosition(hand), me.ElbowPosition(hand), me.GloveCenter(hand));
}
