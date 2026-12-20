using System.Globalization;
using System.Text;
using MiniRing.Bots;
using MiniRing.Diagnostics;
using MiniRing.Replay;
using MiniRing.Weapons;

namespace MiniRing.Arena.MotionTools;

/// <summary>
/// hitlog（docs/HIT_LOG.md）: 試合を 1 つ回して、全ての打撃・接触（切った・止まった）・骨折・倒れ・死の年表（<see cref="HitLog"/>）を、
/// 物理が出した量（速さ・エネルギー・圧力・力・削れたセルの材質・曲がり・通った力・被害者の脳しんとうとダメージの変化）つきで書く。
/// 「t 秒のこの一撃は何をして、なぜ切れた / 切れなかった / 倒れた」に、調べもののコードを書かずに答えるための道具。読むだけで、試合は変わらない。
/// 場面: bout（ボット同士。<c>balance</c> / <c>motionaudit</c> と同じ試合）・fist・katana（<c>perf</c> と同じ場面）・replay（記録 .mrrep）。
/// </summary>
internal static class HitLogCommand
{
    private const float Dt = 1f / 240f;

    public static readonly string[] OptionNames = ["scene", "red", "blue", "who", "seed", "seconds", "from", "to", "replay", "kinds", "out"];

    public static int Run(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        var scene = o.Get("scene") ?? (o.Get("replay") is not null ? "replay" : "bout");
        var seed = o.Int("seed", 1);
        var seconds = o.Float("seconds", scene == "replay" ? float.MaxValue : 20f, min: 0.1f);
        var who = o.Get("who") ?? "both";
        if (who is not ("red" or "blue" or "both"))
        {
            throw new ArgumentException($"--who は red / blue / both のどれかです（{who}）。");
        }

        string label;
        HitLog log;
        float end;
        if (scene == "replay")
        {
            var path = o.Get("replay") ?? throw new ArgumentException("--replay <x.mrrep> を渡してください。");
            using var player = new ReplayPlayer(ReplayFile.Read(path));
            log = new HitLog(player.Game);
            label = $"replay {Path.GetFileName(path)}";
            while (!player.Finished && player.Time < seconds)
            {
                player.StepOnce();
                log.Record(player.Time);
            }

            if (player.FirstDivergence is { } step)
            {
                Console.WriteLine($"注意: 記録と今のビルドが {step} 歩目でずれた（別の版で撮った記録）。年表は今のビルドの動き。");
            }

            end = player.Time;
        }
        else
        {
            (var corners, label) = Corners(o, scene);
            using var game = new BoxingGame(seed: seed, corners: corners);
            log = new HitLog(game);
            var steps = (int)MathF.Round(seconds / Dt);
            for (var i = 0; i < steps; i++)
            {
                game.Step(default, Dt);
                log.Record((i + 1) * Dt);
            }

            end = steps * Dt;
        }

        var events = Filter(log, o, who);
        var output = o.Get("out") ?? Path.Combine("media_tmp", "hitlog", $"{scene}_{who}");
        output = output.EndsWith(".hits", StringComparison.OrdinalIgnoreCase) ? output[..^".hits".Length] : output;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        var command = "hitlog " + string.Join(' ', Environment.GetCommandLineArgs().Skip(1).SkipWhile(a => a != "hitlog").Skip(1));
        var title = $"hitlog: {label}、種 {seed}、{end:0.0} 秒、physics {Fighter.PhysicsVersion} logic {BoxerBot.LogicVersion}\n{command}";
        File.WriteAllText(output + ".hits.csv", Csv(events), Encoding.UTF8);
        var summary = Summary(events, title, log.Events);
        File.WriteAllText(output + ".hits.txt", summary, Encoding.UTF8);
        Console.WriteLine(summary);
        Console.WriteLine($"書いた: {output}.hits.txt / .csv（{events.Count} 行）");
        Console.WriteLine(NextSteps(o, scene, output, events));
        return 0;
    }

    /// <summary>--from / --to / --kinds / --who で絞る（<see cref="HitLogReport.Filter"/>）。</summary>
    internal static List<HitLogEvent> Filter(HitLog log, Options o, string who)
        => HitLogReport.Filter(log.Events, o.Float("from", 0f), o.Float("to", float.MaxValue), o.List("kinds", HitLogReport.DefaultKinds), who);

    private static MiniRing.Characters.FighterCharacter CharacterOf(string value)
        => value.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || Directory.Exists(value)
            ? MiniRing.Characters.CharacterRoster.LoadFile(value)
            : MiniRing.Characters.CharacterRoster.Get(value);

    private static (BoxingCorners Corners, string Label) Corners(Options o, string scene)
    {
        switch (scene)
        {
            case "bout":
                var red = BotCatalog.Style(o.Get("red") ?? "champion");
                var corners = BotCatalog.Corners(o.Get("blue") ?? "swarmer") with { RedBotStyle = red };
                return (corners.StartingAtCorners(), $"bout {red.Name} vs {o.Get("blue") ?? "swarmer"}");
            case "chars":
                // キャラどうし（rosterleague の 1 試合と同じ組み方・レフェリーあり）。--red / --blue は名簿の id か、キャラのファイル / フォルダ（educonfirm の案）。
                var redChar = CharacterOf(o.Get("red") ?? "jin");
                var blueChar = CharacterOf(o.Get("blue") ?? "albert");
                return (RosterLeague.CornersOf(redChar, blueChar, o.Int("seed", 1), referee: true).Corners, $"chars {redChar.Id} vs {blueChar.Id}");
            case "fist":
                return (BoxingCorners.Default with { CpuName = "swarmer", Cpu = s => BotCatalog.Create("swarmer", s), Player = s => BotCatalog.Create("champion", s) }, "fist champion vs swarmer");
            case "katana":
                return (BoxingCorners.Default with
                {
                    Player = SwordBot.Basic, Cpu = SwordBot.Basic,
                    PlayerWeapon = WeaponKind.Katana, CpuWeapon = WeaponKind.Katana,
                    PlayerTwoHanded = true, CpuTwoHanded = true,
                }, "katana vs katana");
            default:
                throw new ArgumentException($"--scene は bout / chars / fist / katana / replay のどれかです（{scene}）。");
        }
    }

    internal static string Csv(IReadOnlyList<HitLogEvent> events) => HitLogReport.Csv(events);

    /// <summary>要約（<see cref="HitLogReport.Summary"/>）。</summary>
    internal static string Summary(IReadOnlyList<HitLogEvent> events, string title, IReadOnlyList<HitLogEvent>? context = null) => HitLogReport.Summary(events, title, context);

    /// <summary>次に見るもの: 目立つ出来事の時刻を別の道具で見るコマンド。</summary>
    private static string NextSteps(Options o, string scene, string output, IReadOnlyList<HitLogEvent> events)
    {
        var c = CultureInfo.InvariantCulture;
        var lines = new List<string> { "次に見る（docs/HIT_LOG.md §5）:" };
        var picks = new List<HitLogEvent>();
        if (events.Where(e => e.Kind == HitLogKind.Hit).MaxBy(e => e.Energy) is { } strongest)
        {
            picks.Add(strongest);
        }

        if (events.Where(e => e.Kind is HitLogKind.Down or HitLogKind.Death).FirstOrDefault() is { } down)
        {
            picks.Add(down);
        }

        if (events.Where(e => e.Kind is HitLogKind.Bone or HitLogKind.Sever).FirstOrDefault() is { } bone)
        {
            picks.Add(bone);
        }

        foreach (var e in picks.DistinctBy(p => p.Time))
        {
            var victim = e.Victim is "red" or "blue" ? e.Victim : null;
            var from = MathF.Max(0f, e.Time - 0.7f);
            var to = e.Time + 0.4f;
            var name = $"{e.Kind}_{e.Time.ToString("0.0", c)}";
            lines.Add($"  {e.Time:0.00} 秒（{e.Kind}）:");
            foreach (var tool in new[] { "motioncard", "balance" })
            {
                var dest = tool == "balance" ? "media_tmp/balance/" + name : "media_tmp/motion/" + name;
                if (DiagnosisLinks.SameMatch(o, scene, tool, from, to, dest, victim) is { } cmd)
                {
                    lines.Add($"    {tool}: {cmd}");
                }
            }
        }

        if (lines.Count == 1)
        {
            lines.Add("  （目立つ出来事が無い）");
        }

        if (scene is "fist" or "katana" && picks.Count > 0)
        {
            // perf と同じ試合: その時刻の前後のフレーム（1/60 s）の握った刃と体の位置・重さ。
            var frame = (int)(picks.Min(p => p.Time) * 60f);
            lines.Add($"  同じ試合の重さと握った刃の位置: dotnet run --project games/MiniRing.Arena -c Release -- perf --scene {scene} --seeds {o.Int("seed", 1)} --seconds {MathF.Ceiling(picks.Max(p => p.Time) + 1f).ToString("0", c)} --trace {o.Int("seed", 1)}:{Math.Max(0, frame - 20)}-{frame + 20}");
        }

        lines.Add("  その瞬間の前後を細かく: 同じ引数に --from <t-0.5> --to <t+0.5> --kinds hits,cuts,bones,ko,touches（何も壊さない接触も入れる）");
        return string.Join(Environment.NewLine, lines);
    }
}
