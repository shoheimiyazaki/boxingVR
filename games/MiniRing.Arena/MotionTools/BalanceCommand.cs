using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using MiniRing.Bots;
using MiniRing.Diagnostics;
using MiniRing.Replay;

namespace MiniRing.Arena.MotionTools;

/// <summary>
/// balance（docs/BALANCE_LEDGER.md）: 場面を 1 つ回して、1 人のファイターの釣り合いの帳簿（<see cref="BalanceLedger"/>）を物理の 1 歩ごとに取り、
/// 要約（<c>.balance.txt</c>）・全部の歩の数（<c>.balance.csv</c>）・絵のための点（<c>.balance.json</c>、tools/balancecard.py が 1 枚にする）を書く。
/// 場面: stand（構えて立つ）・walk（前・止まる・後ろ・止まる・横・止まる）・push（立って、決まった時刻に体全体を押す）・bout（ボット同士の試合）・
/// replay（記録 .mrrep をなぞる。VR・デスクトップで遊んだ記録も同じ帳簿で読める）。--tuning で体の設定（実験の設定）を替える。終わりに、見つけた時刻を別の道具で見るコマンドを出す（<see cref="DiagnosisLinks"/>）。
/// </summary>
internal static class BalanceCommand
{
    private const float Dt = 1f / 240f;

    public static readonly string[] OptionNames = ["scene", "style", "red", "blue", "who", "seed", "seconds", "push", "push-at", "push-dir", "replay", "from", "to", "every", "out", "tuning", "speed", "rhythm", "vel-dir", "vel-speed", "vel-from", "vel-seconds", BalanceStage.OptionName];

    public static int Run(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        var scene = o.Get("scene") ?? (o.Get("replay") is not null ? "replay" : "stand");
        var seed = o.Int("seed", 1);
        var seconds = o.Float("seconds", scene == "bout" ? 12f : scene == "walk" ? 8f : scene == "walk8" ? 16f : scene == "velwalk" ? 10f : scene is "march" or "sway" ? 6f : scene == "replay" ? float.MaxValue : 4f, min: 0.1f);
        var asBlue = o.Get("who") == "blue";
        Fighter Subject(BoxingGame g) => asBlue ? g.Cpu : g.Player;
        var frames = new List<BalanceFrame>();
        var pushAt = o.Float("push-at", 1.5f);
        string label;
        if (scene == "replay")
        {
            var path = o.Get("replay") ?? throw new ArgumentException("--replay <x.mrrep> を渡してください。");
            if (BalanceStage.Layout(o) is not null)
            {
                throw new ArgumentException("--stage は replay に使えません（記録は撮ったときの場でなぞる）。");
            }

            if (o.Get("tuning") is not null)
            {
                throw new ArgumentException("--tuning は replay に使えません（記録は撮ったときの体の設定でなぞる）。設定を替えて比べるなら stand / walk / push / bout で。");
            }

            using var player = new ReplayPlayer(ReplayFile.Read(path));
            using var ledger = new BalanceLedger(player.Game, Subject);
            label = $"replay {Path.GetFileName(path)}";
            while (!player.Finished && player.Time < seconds)
            {
                player.StepOnce();
                if (ledger.Record(player.Time, Dt) is { } frame)
                {
                    frames.Add(frame);
                }
            }

            if (player.FirstDivergence is { } step)
            {
                Console.WriteLine($"注意: 記録と今のビルドが {step} 歩目でずれた（別の版で撮った記録）。帳簿は今のビルドの動き。");
            }

            seconds = player.Time;
        }
        else
        {
            (var corners, label) = Corners(o, scene);
            corners = BalanceStage.Apply(corners, o);
            label += BalanceStage.Layout(o) is null ? "" : "、釣り合いの舞台（--stage balance）";
            var tuning = TuningByName(o.Get("tuning"));
            if (o.Get("tuning") is { } tuningName)
            {
                label += $"、体の設定 {tuningName}";
            }

            using var game = new BoxingGame(tuning, seed: seed, corners: corners);
            using var ledger = new BalanceLedger(game, Subject);
            var pushed = false;
            var steps = (int)MathF.Round(seconds / Dt);
            for (var i = 0; i < steps; i++)
            {
                var time = (i + 1) * Dt;
                if (scene == "velwalk")
                {
                    Subject(game).LocomotionGoal = new MiniRing.Locomotion.LocomotionGoal(null, null, VelocityGoal(Subject(game), o, time));
                }

                game.Step(default, Dt);
                // 押しは物理の歩の後に（試合の当たりの処理と同じ段）: 帳簿が「乱れ」として近道と分ける。
                if (scene == "push" && !pushed && time >= pushAt)
                {
                    Shove(Subject(game), o);
                    pushed = true;
                }
                else if (scene == "lean" && !pushed && time >= pushAt)
                {
                    LeanChest(game, Subject(game), o);
                    pushed = true;
                }

                if (ledger.Record(time, Dt) is { } frame)
                {
                    frames.Add(frame);
                }
            }
        }

        var output = o.Get("out") ?? Path.Combine("media_tmp", "balance", $"{scene}_{(asBlue ? "blue" : "red")}");
        output = output.EndsWith(".balance", StringComparison.OrdinalIgnoreCase) ? output[..^".balance".Length] : output;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        var command = "balance " + string.Join(' ', Environment.GetCommandLineArgs().Skip(1).SkipWhile(a => a != "balance").Skip(1));
        var title = $"balance: {label}（{(asBlue ? "青" : "赤")}を見る）、種 {seed}、physics {Fighter.PhysicsVersion} logic {BoxerBot.LogicVersion}\n{command}";
        var from = o.Float("from", MathF.Min(0.5f, 0.25f * seconds));
        var summary = BalanceSummary.Format(frames, from, o.Float("to", float.MaxValue), title);
        File.WriteAllText(output + ".balance.txt", summary, Encoding.UTF8);
        WriteCsv(output + ".balance.csv", frames);
        WriteJson(output + ".balance.json", frames, o.Int("every", 4, min: 1), title, scene is "push" or "lean" or "lunge" ? pushAt : null);
        Console.WriteLine(summary);
        Console.WriteLine($"書いた: {output}.balance.txt / .csv / .json");
        Console.WriteLine(NextSteps(o, scene, output, frames, from));
        return 0;
    }

    /// <summary>次に見るもの（docs/BALANCE_LEDGER.md §7）: 目立つ時刻の力の図・同じ試合の動きの不自然さ・変更の前後の比べ。</summary>
    private static string NextSteps(Options o, string scene, string output, List<BalanceFrame> frames, float from)
    {
        var c = CultureInfo.InvariantCulture;
        var window = frames.Where(f => f.Time >= from && f.Time <= o.Float("to", float.MaxValue)).ToList();
        var times = new List<float>();
        foreach (var value in new Func<BalanceFrame, float>[] { f => f.NeededOutside, f => f.GhostMoment.Length() / f.Weight, f => f.CaptureOutside })
        {
            if (window.Where(f => float.IsFinite(value(f))).MaxBy(value) is { } worst && times.All(t => MathF.Abs(t - worst.Time) > 0.05f))
            {
                times.Add(worst.Time);
            }
        }

        var lines = new List<string> { "次に見る（docs/BALANCE_LEDGER.md §7）:" };
        if (times.Count > 0)
        {
            lines.Add($"  目立つ時刻の力の図: py -3 tools/balancecard.py {output}.balance.json --times {string.Join(',', times.Order().Select(t => t.ToString("0.00", c)))}");
            if (DiagnosisLinks.SameMatch(o, scene, "motionaudit", times.Min(), times.Max(), "media_tmp/motion/" + Path.GetFileName(output)) is { } audit)
            {
                lines.Add($"  同じ試合の動きの不自然さ（足の滑り・関節の隙間・震え）と 3 面の絵: {audit}");
            }
        }

        lines.Add($"  変更の前後を比べる: 変更の前に同じ引数で --out <前> を撮り、py -3 tools/balancecard.py --compare <前>.balance.json,{output}.balance.json --labels 前,後");
        lines.Add("  見た目で確かめる（動画）: verify-visual スキル");
        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>
    /// 体の設定（<see cref="FighterTuning"/> の静的な設定の名前、例 <c>HybridPunch</c>・実験の設定）。枝で試している設定を、同じ帳簿で前後に比べるため。
    /// null なら既定（<see cref="FighterTuning.Default"/>）。replay は記録の設定のまま（渡せない）。
    /// </summary>
    internal static FighterTuning TuningByName(string? name)
    {
        // 名前の後ろに +legacyfriction: 115 までの世界の摩擦（TotalFriction を偽にする。BodyVersion 116 の前後を比べる）。
        const string legacySuffix = "+legacyfriction";
        if (name is not null && name.EndsWith(legacySuffix, StringComparison.OrdinalIgnoreCase))
        {
            var baseName = name[..^legacySuffix.Length];
            return TuningByName(baseName.Length == 0 ? null : baseName) with { TotalFriction = false };
        }

        if (name is null)
        {
            return FighterTuning.Default;
        }

        var presets = typeof(FighterTuning).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(p => p.PropertyType == typeof(FighterTuning)).ToList();
        return presets.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))?.GetValue(null) as FighterTuning
            ?? throw new ArgumentException($"--tuning は FighterTuning の設定の名前です（{name}）。あるもの: {string.Join(", ", presets.Select(p => p.Name))}");
    }

    private static (BoxingCorners Corners, string Label) Corners(Options o, string scene)
    {
        if (scene == "bout")
        {
            var red = BotCatalog.Style(o.Get("red") ?? "champion");
            var corners = BotCatalog.Corners(o.Get("blue") ?? "swarmer") with { RedBotStyle = red };
            return (corners.StartingAtCorners(), $"bout {red.Name} vs {o.Get("blue") ?? "swarmer"}");
        }

        var style = BotCatalog.Style(o.Get("style") ?? "champion");
        ControlFactory player = scene switch
        {
            "stand" or "push" or "lean" or "velwalk" => _ => new StandGuard(),
            "walk" => _ => new WalkPattern(),
            "walk8" => _ => new WalkPattern(8, o.Float("speed", 0.6f, min: 0f)),
            "march" => _ => new MarchPattern(o.Float("rhythm", 0.6f, min: 0.1f), o.Float("speed", 0.3f, min: 0f), sway: false),
            "sway" => _ => new MarchPattern(o.Float("rhythm", 2f, min: 0.1f), o.Float("speed", 0.15f, min: 0f), sway: true),
            "onefoot" => _ => new OneFootPattern(),
            "lunge" => _ => new LungePattern(o.Float("push-at", 1.5f), o.Float("push", 1f, min: 0f)),
            _ => throw new ArgumentException($"--scene は stand / walk / walk8 / push / lean / march / sway / onefoot / lunge / bout / replay のどれかです（{scene}）。"),
        };
        return (new BoxingCorners("stand", _ => new StandGuard(), player, PlayerBody: style.Build, PlayerFace: style.Face), $"{scene} {style.Name}");
    }

    /// <summary>
    /// 速さの目標で歩く場面（<c>velwalk</c>、部品を積んだ層 <c>LocomotionGoal.Velocity</c>。<c>--tuning SupportPairFight --who blue</c> が standbench の歩きと同じ体）の目標: <c>--vel-from</c> 秒（既定 3）から <c>--vel-seconds</c> 秒（既定 3）のあいだ、
    /// <c>--vel-speed</c> m/s（既定 0.25）を <c>--vel-dir</c>（front / back / left / right。standbench の前・後ろ・左・右と同じ向き: 前 = 骨盤の +Z 軸を水平にした向き）へ。
    /// </summary>
    private static System.Numerics.Vector2? VelocityGoal(Fighter me, Options o, float time)
    {
        var from = o.Float("vel-from", 3f);
        if (time < from || time >= from + o.Float("vel-seconds", 3f))
        {
            return null;
        }

        var forward = Vector3.Transform(Vector3.UnitZ, me.World.GetState(me.Parts.Pelvis).Orientation);
        forward.Y = 0f;
        forward = forward.LengthSquared() > 1e-6f ? Vector3.Normalize(forward) : Vector3.UnitZ;
        var left = Vector3.Cross(Vector3.UnitY, forward);
        var direction = (o.Get("vel-dir") ?? "front") switch
        {
            "back" => -forward,
            "left" => left,
            "right" => -left,
            _ => forward,
        };
        var velocity = direction * o.Float("vel-speed", 0.25f, min: 0f);
        return new System.Numerics.Vector2(velocity.X, velocity.Z);
    }

    /// <summary>体全体へ同じ速さの変化を与える（<see cref="Fighter.Push"/>。向きは顔の向きの座標系で back / front / left / right）。</summary>
    private static void Shove(Fighter me, Options o)
    {
        var speed = o.Float("push", 0.6f, min: 0f);
        var forward = me.Frame.Forward;
        var left = Vector3.Cross(Vector3.UnitY, forward);
        var direction = (o.Get("push-dir") ?? "back") switch
        {
            "front" => forward,
            "left" => left,
            "right" => -left,
            _ => -forward,
        };
        me.Push(direction * speed);
    }

    /// <summary>
    /// 胸だけへ速さ <c>--push</c>（m/s、体の質量でなく胸の質量に掛ける衝撃）を与える（<c>lean</c> 場面: 上体だけが押されて、体が傾く）。向きは <c>--push-dir</c>。
    /// 物理の歩の後に与えるので、帳簿は「乱れ」として近道と分ける。
    /// </summary>
    private static void LeanChest(BoxingGame game, Fighter me, Options o)
    {
        var speed = o.Float("push", 0.8f, min: 0f);
        var forward = me.Frame.Forward;
        var left = Vector3.Cross(Vector3.UnitY, forward);
        var direction = (o.Get("push-dir") ?? "back") switch
        {
            "front" => forward,
            "left" => left,
            "right" => -left,
            _ => -forward,
        };
        game.World.ApplyLinearImpulse(me.Parts.Chest, direction * (speed * game.World.GetMass(me.Parts.Chest)));
    }

    /// <summary>
    /// 踏み込みの場面（<c>lunge</c>、docs/plans/SWORD_LUNGE_PLAN.md）: 構えたまま、<c>--push-at</c> 秒（既定 1.5）に相手へ向けて脚のバネを割合 <c>--push</c>（既定 1）で
    /// <see cref="TechniqueExecution.LungePulseSeconds"/> 秒だけ放つ（ステップの指令。コントローラのステップと同じ長さ）。
    /// </summary>
    private sealed class LungePattern(float at, float share) : IFighterControl
    {
        private readonly StandGuard _guard = new();
        private float _time;

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            _time += dt;
            var command = _guard.Read(sense, dt);
            return _time >= at && _time < at + TechniqueExecution.LungePulseSeconds ? command with { Step = command.FaceDirection * share } : command;
        }
    }

    /// <summary>
    /// 歩く場面の入力: 構えたまま、方向 <c>directions</c> 個（4: 前・後ろ・左・右の順に飛ばして 8 を等分した向き）を 1 秒動いて 1 秒止まる。相手の方を向く。
    /// 4 方向（既定）は前・止まる・後ろ・止まる・左・止まる・右・止まる。8 方向は前から始めて 45° ずつ（前・前左・左・後ろ左・後ろ・後ろ右・右・前右）。
    /// </summary>
    private sealed class WalkPattern : IFighterControl
    {
        private readonly StandGuard _guard = new();
        private readonly int _directions;
        private readonly float _speed;
        private float _time;

        public WalkPattern(int directions = 4, float speed = 1f)
        {
            _directions = directions;
            _speed = speed;
        }

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            _time += dt;
            var command = _guard.Read(sense, dt);
            var forward = command.FaceDirection with { Y = 0f };
            forward = forward.LengthSquared() > 1e-6f ? Vector3.Normalize(forward) : Vector3.UnitZ;
            var left = Vector3.Cross(Vector3.UnitY, forward);
            var slot = (int)MathF.Floor(_time);
            var move = Vector3.Zero;
            if (_directions == 8)
            {
                if (slot % 2 == 0)
                {
                    // 前から 45° ずつ左回り: 前・前左・左・後ろ左・後ろ・後ろ右・右・前右。
                    var angle = (slot / 2 % 8) * MathF.PI / 4f;
                    move = ((forward * MathF.Cos(angle)) + (left * MathF.Sin(angle))) * _speed;
                }
            }
            else
            {
                move = (slot % 8) switch
                {
                    0 => forward,
                    2 => -forward,
                    4 => left,
                    6 => -left,
                    _ => Vector3.Zero,
                } * _speed;
            }

            return command with { MoveWorld = move };
        }
    }

    /// <summary>
    /// その場の足踏み・体重移動の場面の入力: 構えたまま、左右へゆっくり往復する指令（正弦、周期 <c>rhythm</c> 秒、速さの振幅 <c>speed</c> m/s）。
    /// <c>sway = false</c>（march）は速い拍の足踏み（足を置き直し続ける）、<c>true</c>（sway）はゆっくりの体重の左右の移し。
    /// 層（Locomotion）ができたら、<c>LocomotionGoal</c> の <c>Rhythm</c>・<c>WeightShift</c> へ置き換える（同じ場面で今の体の値が撮れる）。
    /// </summary>
    private sealed class MarchPattern(float period, float amplitude, bool sway) : IFighterControl
    {
        private readonly StandGuard _guard = new();
        private float _time;

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            _time += dt;
            var command = _guard.Read(sense, dt);
            var forward = command.FaceDirection with { Y = 0f };
            forward = forward.LengthSquared() > 1e-6f ? Vector3.Normalize(forward) : Vector3.UnitZ;
            var left = Vector3.Cross(Vector3.UnitY, forward);
            var wave = _time < 1f ? 0f : MathF.Sin(2f * MathF.PI * (_time - 1f) / period);
            return command with { MoveWorld = left * (amplitude * (sway ? wave : MathF.Sign(wave))) };
        }
    }

    /// <summary>
    /// 片足立ちの場面の入力: 構えたまま、1 秒から後ろの脚を足首の目標で持ち上げる（立つときの足首の位置から、腕の長さの 70% 上（かかとが床から約 20 cm。25% では 1 cm も上がらなかった））。
    /// 軸足は体重を全部受ける。足の目標の座標系は肩中心の体フレーム（<see cref="LegCommand"/>）。
    /// </summary>
    private sealed class OneFootPattern : IFighterControl
    {
        private readonly StandGuard _guard = new();
        private float _time;

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            _time += dt;
            var command = _guard.Read(sense, dt);
            if (_time < 1f)
            {
                return command;
            }

            var leg = sense.SelfLeg(Hand.Right);
            // 立つときの足首: 股の真下へ、腿とすねの長さぶり。そこから腕の長さの 70% 持ち上げる。
            var stand = leg.Hip + new Vector3(leg.RestKnee.X, -(leg.Thigh + leg.Shin) * 0.97f, 0f);
            var target = stand + new Vector3(0f, 0.7f * sense.ArmReach, 0f);
            return command with { RightLeg = new LegCommand(target) };
        }
    }

    private static void WriteCsv(string path, List<BalanceFrame> frames)
    {
        var c = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("time," + string.Join(',', BalanceSummary.Columns.Select(x => x.Name)) + ",sources");
        foreach (var f in frames)
        {
            sb.Append(f.Time.ToString("0.0000", c));
            foreach (var (_, value) in BalanceSummary.Columns)
            {
                sb.Append(',').Append(value(f).ToString("0.####", c));
            }

            sb.Append(',').AppendLine(string.Join(' ', f.Sources.Take(6).Select(s => $"{s.Source}:{(s.Force.Y / f.Weight).ToString("0.000", c)}")));
        }

        File.WriteAllText(path, sb.ToString());
    }

    private static void WriteJson(string path, List<BalanceFrame> frames, int every, string title, float? pushAt)
    {
        using var stream = File.Create(path);
        using var json = new Utf8JsonWriter(stream);
        json.WriteStartObject();
        json.WriteString("title", title);
        json.WriteNumber("dt", Dt);
        json.WriteNumber("gravity", frames.Count > 0 ? -frames[0].Gravity.Y : 9.81f);
        if (pushAt is { } p)
        {
            json.WriteNumber("pushAt", p);
        }

        json.WriteStartArray("columns");
        foreach (var (name, _) in BalanceSummary.Columns)
        {
            json.WriteStringValue(name);
        }

        json.WriteEndArray();
        json.WriteStartArray("frames");
        for (var i = 0; i < frames.Count; i += every)
        {
            var f = frames[i];
            json.WriteStartObject();
            json.WriteNumber("t", f.Time);
            json.WriteNumber("weight", f.Weight);
            if (float.IsFinite(f.Floor))
            {
                json.WriteNumber("floor", f.Floor);
            }
            else
            {
                json.WriteNull("floor"); // 床の無い歩（落ちている）: 絵は描かない
            }

            json.WriteBoolean("cancel", f.FloorWallCancel);
            if (f.MaxPenetrationBody is { } deepBody)
            {
                json.WriteString("penetrationBody", deepBody);
            }
            else
            {
                json.WriteNull("penetrationBody");
            }

            Vec(json, "forward", f.Forward);
            Vec(json, "left", f.Left);
            Vec(json, "com", f.Com);
            Vec(json, "accel", f.ComAccel);
            Vec(json, "ground", f.Ground);
            Vec(json, "ghost", f.GhostForce);
            Vec(json, "ghostMoment", f.GhostMoment);
            Vec(json, "needed", f.NeededGround);
            Opt(json, "cop", f.Cop);
            Opt(json, "cmp", f.Cmp);
            Opt(json, "neededPoint", f.NeededPoint);
            Opt(json, "capture", f.CapturePoint);
            Vec(json, "footL", f.FootForce[0]);
            Vec(json, "footR", f.FootForce[1]);
            Opt(json, "copL", f.FootCop[0]);
            Opt(json, "copR", f.FootCop[1]);
            json.WriteStartArray("hull");
            foreach (var v in f.Hull)
            {
                json.WriteStartArray();
                json.WriteNumberValue(v.X);
                json.WriteNumberValue(v.Y);
                json.WriteEndArray();
            }

            json.WriteEndArray();
            json.WriteStartObject("points");
            foreach (var (name, point) in f.Points)
            {
                Vec(json, name, point);
            }

            json.WriteEndObject();
            json.WriteStartArray("values");
            foreach (var (_, value) in BalanceSummary.Columns)
            {
                var v = value(f);
                if (float.IsFinite(v))
                {
                    json.WriteNumberValue(v);
                }
                else
                {
                    json.WriteNullValue();
                }
            }

            json.WriteEndArray();
            json.WriteStartArray("sources");
            foreach (var s in f.Sources.Take(8))
            {
                json.WriteStartObject();
                json.WriteString("name", s.Kind == SourceKind.Shortcut ? s.Source : $"{s.Source} ({s.Kind})");
                Vec(json, "force", s.Force);
                Vec(json, "moment", s.Moment);
                json.WriteNumber("gross", s.Gross);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteEndObject();
    }

    private static void Vec(Utf8JsonWriter json, string name, Vector3 v)
    {
        json.WriteStartArray(name);
        json.WriteNumberValue(Finite(v.X));
        json.WriteNumberValue(Finite(v.Y));
        json.WriteNumberValue(Finite(v.Z));
        json.WriteEndArray();
    }

    private static void Opt(Utf8JsonWriter json, string name, Vector3? v)
    {
        if (v is { } value)
        {
            Vec(json, name, value);
        }
        else
        {
            json.WriteNull(name);
        }
    }

    private static float Finite(float v) => float.IsFinite(v) ? v : 0f;
}
