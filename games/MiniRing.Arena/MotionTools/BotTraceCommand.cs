using System.Text;
using MiniRing.Bots;
using MiniRing.Diagnostics;
using MiniRing.Replay;

namespace MiniRing.Arena.MotionTools;

/// <summary>
/// bottrace（docs/BOT_TRACE.md）: 試合を回して、1 人のボット（<see cref="BoxerBot"/>）が「なぜそう選んだか」を 1 歩ごとに記録する。
/// 歩ごとの判断の材料（間合い・目指す間合い・休む度合い・危険度・開き・戦略・相手の読み）と、乱数で選んだ所（候補と重み・引いた乱数・結果）を
/// <c>.bottrace.jsonl</c> に、要約を <c>.bottrace.txt</c> に書く（絵は tools/bottrace.py）。試合は <c>balance --scene bout</c>・<c>motionaudit</c> と同じ作りなので、
/// 同じ種・引数なら同じ試合。記録は読むだけで、ボットの判断も乱数も変わらない（BotTraceTests）。
/// </summary>
internal static class BotTraceCommand
{
    private const float Dt = 1f / 240f;

    public static readonly string[] OptionNames = ["red", "blue", "red-char", "blue-char", "who", "seed", "seconds", "replay", "from", "to", "out"];

    public static int Run(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        var seed = o.Int("seed", 1);
        var replayPath = o.Get("replay");
        var scene = replayPath is not null ? "replay" : "bout";
        var seconds = o.Float("seconds", replayPath is not null ? float.MaxValue : 12f, min: 0.1f);
        var asBlue = o.Get("who") == "blue";
        var recorder = new BotTraceReport.Recorder();
        string label;
        if (replayPath is not null)
        {
            using var player = new ReplayPlayer(ReplayFile.Read(replayPath));
            label = $"replay {Path.GetFileName(replayPath)}";
            while (!player.Finished && player.Time < seconds)
            {
                Attach(player.Game, asBlue, recorder);
                recorder.Now = player.Time + Dt;
                player.StepOnce();
            }

            if (player.FirstDivergence is { } step)
            {
                Console.WriteLine($"注意: 記録と今のビルドが {step} 歩目でずれた（別の版で撮った記録）。判断は今のビルドのもの。");
            }

            seconds = player.Time;
        }
        else
        {
            BoxingCorners corners;
            var redChar = Character(o.Get("red-char"));
            var blueChar = Character(o.Get("blue-char"));
            if (redChar is not null && blueChar is not null)
            {
                // 名簿のキャラ（体・教科書・教育・武器）。tvscout・maailab と同じ決め方（VideoMaker.WithCharacters）。
                var redContender = RosterLeague.ContenderOf(redChar, blueChar.Id, null);
                var blueContender = RosterLeague.ContenderOf(blueChar, redChar.Id, null);
                corners = VideoMaker.WithCharacters(VideoMaker.Corners(redContender, blueContender, seed, redChar.Wear, blueChar.Wear, redChar.Weapon, blueChar.Weapon,
                    s => blueContender.Create(s), s => redContender.Create(s), referee: false), redChar, blueChar);
                label = $"bout {redChar.Id} vs {blueChar.Id}";
            }
            else if (redChar is not null || blueChar is not null)
            {
                throw new ArgumentException("--red-char と --blue-char は両方渡してください。");
            }
            else
            {
                var red = BotCatalog.Style(o.Get("red") ?? "champion");
                corners = (BotCatalog.Corners(o.Get("blue") ?? "swarmer") with { RedBotStyle = red }).StartingAtCorners();
                label = $"bout {red.Name} vs {o.Get("blue") ?? "swarmer"}";
            }

            using var game = new BoxingGame(seed: seed, corners: corners);
            var steps = (int)MathF.Round(seconds / Dt);
            for (var i = 0; i < steps; i++)
            {
                Attach(game, asBlue, recorder);
                recorder.Now = (i + 1) * Dt;
                game.Step(default, Dt);
            }
        }

        var from = o.Float("from", 0f);
        var to = o.Float("to", float.MaxValue);
        var output = o.Get("out") ?? Path.Combine("media_tmp", "bottrace", $"{scene}_{(asBlue ? "blue" : "red")}");
        output = output.EndsWith(".bottrace", StringComparison.OrdinalIgnoreCase) ? output[..^".bottrace".Length] : output;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        var command = "bottrace " + string.Join(' ', Environment.GetCommandLineArgs().Skip(1).SkipWhile(a => a != "bottrace").Skip(1));
        var title = $"bottrace: {label}（{(asBlue ? "青" : "赤")}のボットを見る）、種 {seed}、physics {Fighter.PhysicsVersion} logic {BoxerBot.LogicVersion}\n{command}";
        var steps2 = recorder.Steps.Where(s => s.Time >= from && s.Time <= to).ToList();
        var choices = recorder.Choices.Where(c => c.Time >= from && c.Time <= to).ToList();
        WriteJsonl(output + ".bottrace.jsonl", steps2, choices);
        var summary = Summarize(steps2, choices, title, from, to);
        File.WriteAllText(output + ".bottrace.txt", summary, Encoding.UTF8);
        Console.WriteLine(summary);
        Console.WriteLine($"書いた: {output}.bottrace.jsonl / .txt");
        Console.WriteLine(NextSteps(o, scene, output, steps2, choices, from, to));
        return 0;
    }

    private static MiniRing.Characters.FighterCharacter? Character(string? id) => id is null ? null
        : id.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || Directory.Exists(id) ? MiniRing.Characters.CharacterRoster.LoadFile(id) : MiniRing.Characters.CharacterRoster.Get(id);

    /// <summary>その側のボット（包まれていても中身の <see cref="BoxerBot"/>。<see cref="BotTraceReport.BotOf"/>）。ボットでなければ null。</summary>
    internal static BoxerBot? BotOf(IFighterControl? control) => BotTraceReport.BotOf(control);

    private static void Attach(BoxingGame game, bool asBlue, IBotTraceSink sink) => BotTraceReport.Attach(game, asBlue, sink);

    private static void WriteJsonl(string path, List<BotTraceStep> steps, List<BotTraceChoice> choices) => BotTraceReport.WriteJsonl(path, steps, choices);

    private static string Summarize(List<BotTraceStep> steps, List<BotTraceChoice> choices, string title, float from, float to)
        => BotTraceReport.Summarize(steps, choices, title, from, to);

    /// <summary>次に見るもの: 同じ区間を動きで見る（motioncard・motionaudit）・体の釣り合い（balance）・絵。</summary>
    private static string NextSteps(Options o, string scene, string output, List<BotTraceStep> steps, List<BotTraceChoice> choices, float from, float to)
    {
        var lines = new List<string> { "次に見る（docs/BOT_TRACE.md）:", $"  1 枚の絵（間合い・危険度・選択・相手の読み）: py -3 tools/bottrace.py {output}.bottrace.jsonl" };
        if (steps.Count > 0)
        {
            var lo = MathF.Max(from, steps[0].Time);
            var hi = to == float.MaxValue ? steps[^1].Time : to;
            var name = Path.GetFileName(output);
            foreach (var tool in new[] { "motioncard", "balance" })
            {
                if (DiagnosisLinks.SameMatch(o, scene, tool, lo, hi, (tool == "balance" ? "media_tmp/balance/" : "media_tmp/motion/") + name) is { } same)
                {
                    lines.Add($"  同じ試合を {(tool == "balance" ? "体の釣り合いで" : "動きの絵で")}: {same}");
                }
            }
        }

        lines.Add("  見た目で確かめる（動画）: verify-visual スキル");
        return string.Join(Environment.NewLine, lines);
    }
}
