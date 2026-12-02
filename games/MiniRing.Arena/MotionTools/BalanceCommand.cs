using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using MiniRing.Bots;
using MiniRing.Diagnostics;

namespace MiniRing.Arena.MotionTools;

/// <summary>
/// balance（docs/BALANCE_LEDGER.md）: 場面を 1 つ回して、1 人のファイターの釣り合いの帳簿（<see cref="BalanceLedger"/>）を物理の 1 歩ごとに取り、
/// 要約（<c>.balance.txt</c>）・全部の歩の数（<c>.balance.csv</c>）・絵のための点（<c>.balance.json</c>、tools/balancecard.py が 1 枚にする）を書く。
/// 場面: stand（構えて立つ）・walk（前・止まる・後ろ・止まる・横・止まる）・push（立って、決まった時刻に体全体を押す）・bout（ボット同士の試合）。
/// </summary>
internal static class BalanceCommand
{
    private const float Dt = 1f / 240f;

    public static readonly string[] OptionNames = ["scene", "style", "red", "blue", "who", "seed", "seconds", "push", "push-at", "push-dir", "from", "to", "every", "out"];

    public static int Run(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        var scene = o.Get("scene") ?? "stand";
        var seed = o.Int("seed", 1);
        var seconds = o.Float("seconds", scene == "bout" ? 12f : scene == "walk" ? 8f : 4f, min: 0.1f);
        var (corners, label) = Corners(o, scene);
        using var game = new BoxingGame(seed: seed, corners: corners);
        var asBlue = o.Get("who") == "blue";
        Fighter Subject(BoxingGame g) => asBlue ? g.Cpu : g.Player;
        using var ledger = new BalanceLedger(game, Subject);
        var frames = new List<BalanceFrame>();
        var pushAt = o.Float("push-at", 1.5f);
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

        var output = o.Get("out") ?? Path.Combine("media_tmp", "balance", $"{scene}_{(asBlue ? "blue" : "red")}");
        output = output.EndsWith(".balance", StringComparison.OrdinalIgnoreCase) ? output[..^".balance".Length] : output;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        var command = "balance " + string.Join(' ', Environment.GetCommandLineArgs().Skip(1).SkipWhile(a => a != "balance").Skip(1));
        var title = $"balance: {label}（{(asBlue ? "青" : "赤")}を見る）、種 {seed}、physics {Fighter.PhysicsVersion} logic {BoxerBot.LogicVersion}\n{command}";
        var summary = BalanceSummary.Format(frames, o.Float("from", MathF.Min(0.5f, 0.25f * seconds)), o.Float("to", float.MaxValue), title);
        File.WriteAllText(output + ".balance.txt", summary, Encoding.UTF8);
        WriteCsv(output + ".balance.csv", frames);
        WriteJson(output + ".balance.json", frames, o.Int("every", 4, min: 1), title, scene == "push" ? pushAt : null);
        Console.WriteLine(summary);
        Console.WriteLine($"書いた: {output}.balance.txt / .csv / .json（絵: py -3 tools/balancecard.py {output}.balance.json）");
        return 0;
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
            _ => throw new ArgumentException($"--scene は stand / walk / push / bout のどれかです（{scene}）。"),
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
