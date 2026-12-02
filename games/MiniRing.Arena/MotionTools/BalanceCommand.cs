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

    public static readonly string[] OptionNames = ["scene", "style", "red", "blue", "who", "seed", "seconds", "push", "push-at", "push-dir", "replay", "from", "to", "every", "out", "tuning", BalanceStage.OptionName];

    public static int Run(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        var scene = o.Get("scene") ?? (o.Get("replay") is not null ? "replay" : "stand");
        var seed = o.Int("seed", 1);
        var seconds = o.Float("seconds", scene == "bout" ? 12f : scene == "walk" ? 8f : scene == "replay" ? float.MaxValue : 4f, min: 0.1f);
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
                game.Step(default, Dt);
                // 押しは物理の歩の後に（試合の当たりの処理と同じ段）: 帳簿が「乱れ」として近道と分ける。
                if (scene == "push" && !pushed && time >= pushAt)
                {
                    Shove(Subject(game), o);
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
        WriteJson(output + ".balance.json", frames, o.Int("every", 4, min: 1), title, scene == "push" ? pushAt : null);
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
            "stand" or "push" => _ => new StandGuard(),
            "walk" => _ => new WalkPattern(),
            _ => throw new ArgumentException($"--scene は stand / walk / push / bout / replay のどれかです（{scene}）。"),
        };
        return (new BoxingCorners("stand", _ => new StandGuard(), player, PlayerBody: style.Build, PlayerFace: style.Face), $"{scene} {style.Name}");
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

    /// <summary>歩く場面の入力: 構えたまま、前・止まる・後ろ・止まる・左・止まる・右・止まる（各 1 秒）。相手の方を向く。</summary>
    private sealed class WalkPattern : IFighterControl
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
            var phase = (int)MathF.Floor(_time) % 8;
            var move = phase switch
            {
                0 => forward,
                2 => -forward,
                4 => left,
                6 => -left,
                _ => Vector3.Zero,
            };
            return command with { MoveWorld = move };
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
