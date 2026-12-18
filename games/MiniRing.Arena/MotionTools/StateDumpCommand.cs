using System.Globalization;
using System.Text;
using MiniRing.Bots;
using MiniRing.Replay;

namespace MiniRing.Arena.MotionTools;

/// <summary>
/// statedump（docs/STATE_DIFF.md）: 試合を物理の 1 歩ずつ回し、毎歩のチェックサムと、体・選手ごとの小さなハッシュ（<see cref="BoxingGame.VisitState{TSink}"/>
/// と同じ値・同じ順）を TSV に書く。2 つの枝・2 つの設定で同じ引数で撮り、<c>py -3 tools/statediff.py a.tsv b.tsv</c> で、
/// 最初にずれた歩と、ずれた体・欄を出す（「どこで試合が分かれたか」）。<c>--full-from/--full-to</c> の歩は全部の欄の値も書く。
/// 試合は読むだけで、結果は変わらない。
/// </summary>
internal static class StateDumpCommand
{
    private const float Dt = 1f / 240f;

    public static readonly string[] OptionNames = ["scene", "red", "blue", "seed", "seconds", "replay", "every", "full-from", "full-to", "out", BalanceStage.OptionName, VenueOption.OptionName];

    public static int Run(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        var scene = o.Get("scene") ?? (o.Get("replay") is not null ? "replay" : "bout");
        if ((BalanceStage.Layout(o) is not null || VenueOption.Get(o) is not null) && scene != "bout")
        {
            throw new ArgumentException($"--stage balance・--venue は bout の場面だけに使えます（{scene} は記録・perf と同じ試合の場を作る）。");
        }

        var seed = o.Int("seed", 1);
        var seconds = o.Float("seconds", scene == "replay" ? float.MaxValue : 10f, min: 0.01f);
        var every = o.Int("every", 1, min: 1);
        var fullFrom = o.Int("full-from", int.MaxValue);
        var fullTo = o.Int("full-to", fullFrom);
        var output = o.Get("out") ?? Path.Combine("media_tmp", "statediff", $"{scene}_{seed}.tsv");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        using var writer = new StreamWriter(output, false, new UTF8Encoding(false));
        writer.WriteLine($"# statedump {string.Join(' ', Environment.GetCommandLineArgs().Skip(1).SkipWhile(a => a != "statedump").Skip(1))}");
        writer.WriteLine($"# physics {Fighter.PhysicsVersion} logic {BoxerBot.LogicVersion} dt {Dt.ToString("R", CultureInfo.InvariantCulture)}");
        var steps = 0;
        if (scene == "replay")
        {
            var path = o.Get("replay") ?? throw new ArgumentException("--replay <x.mrrep> を渡してください。");
            using var player = new ReplayPlayer(ReplayFile.Read(path));
            while (!player.Finished && player.Time < seconds)
            {
                player.StepOnce();
                steps++;
                Dump(writer, player.Game, steps, every, fullFrom, fullTo);
            }
        }
        else
        {
            using var game = Create(o, scene, seed);
            var total = (int)MathF.Round(seconds / Dt);
            for (var i = 0; i < total; i++)
            {
                game.Step(default, Dt);
                steps++;
                Dump(writer, game, steps, every, fullFrom, fullTo);
            }
        }

        Console.WriteLine($"{output}: {steps} 歩（{steps * Dt:0.00} s）。比べる: py -3 tools/statediff.py <a>.tsv <b>.tsv");
        return 0;
    }

    /// <summary>bout は balance・motionaudit と同じ試合（コーナーから）。fist・katana・vfc2・royale は perf と同じ試合。</summary>
    private static BoxingGame Create(Options o, string scene, int seed)
    {
        if (scene == "bout")
        {
            var red = BotCatalog.Style(o.Get("red") ?? "champion");
            var corners = BotCatalog.Corners(o.Get("blue") ?? "swarmer") with { RedBotStyle = red };
            return new BoxingGame(seed: seed, corners: VenueOption.Apply(BalanceStage.Apply(corners.StartingAtCorners(), o), o));
        }

        return scene is "fist" or "katana" or "vfc2" or "royale"
            ? PerfCommand.Create(scene, seed)
            : throw new ArgumentException($"--scene は bout・replay・fist・katana・vfc2・royale のどれかです（{scene}）。");
    }

    private static void Dump(StreamWriter writer, BoxingGame game, int step, int every, int fullFrom, int fullTo)
    {
        var full = step >= fullFrom && step <= fullTo;
        if (step % every != 0 && !full)
        {
            return;
        }

        var sink = new Collector(full);
        game.VisitState(ref sink);
        var c = CultureInfo.InvariantCulture;
        writer.Write('S');
        writer.Write('\t');
        writer.Write(step.ToString(c));
        writer.Write('\t');
        writer.WriteLine(game.StateChecksum().ToString("x16", c));
        foreach (var (key, hash) in sink.Groups)
        {
            writer.Write("H\t");
            writer.Write(step.ToString(c));
            writer.Write('\t');
            writer.Write(Label(game, key));
            writer.Write('\t');
            writer.WriteLine(hash.ToString("x16", c));
        }

        if (sink.Values is { } values)
        {
            foreach (var (key, field, value) in values)
            {
                writer.WriteLine($"V\t{step.ToString(c)}\t{Label(game, key)}.{StateFields.Name(key.Group, field)}\t{value.ToString("R", c)}\t{BitConverter.SingleToInt32Bits(value):x8}");
            }
        }
    }

    /// <summary>組の名前: 剛体は世界の名前と id（例 <c>red_pelvis#3</c>）、選手は試合の順と名前。</summary>
    private static string Label(BoxingGame game, (StateGroup Group, int Index) key) => key.Group switch
    {
        StateGroup.Body => $"{game.World.TryGetName(key.Index) ?? ItemName(game, key.Index) ?? "body"}#{key.Index}",
        StateGroup.Fighter => $"fighter{key.Index}",
        StateGroup.Face => $"face{key.Index}",
        StateGroup.WeaponHand => $"hand{key.Index}",
        _ => "match",
    };

    /// <summary>名前の無い剛体のうち、選手のはめた物・持った物（例 <c>cpu.gloveL</c>・<c>player.weapon</c>）。</summary>
    private static string? ItemName(BoxingGame game, int body)
    {
        foreach (var fighter in new[] { game.Player, game.Cpu })
        {
            var who = (game.World.TryGetName(fighter.Parts.Pelvis) ?? "fighter").Split('.')[0];
            if (game.GloveOf(fighter, Hand.Left)?.Body.BodyId == body)
            {
                return who + ".gloveL";
            }

            if (game.GloveOf(fighter, Hand.Right)?.Body.BodyId == body)
            {
                return who + ".gloveR";
            }

            if (game.WeaponOf(fighter)?.Body.BodyId == body)
            {
                return who + ".weapon";
            }
        }

        return null;
    }

    /// <summary>組（体・選手…）ごとに値をハッシュにまとめ、全部の欄の値も（<paramref name="full"/> のとき）覚える。</summary>
    private struct Collector(bool full) : IStateSink
    {
        public List<((StateGroup Group, int Index) Key, ulong Hash)> Groups { get; } = [];

        public List<((StateGroup Group, int Index) Key, int Field, float Value)>? Values { get; } = full ? [] : null;

        public readonly void Add(StateGroup group, int index, int field, float value)
        {
            var key = (group, index);
            if (Groups.Count == 0 || Groups[^1].Key != key)
            {
                Groups.Add((key, 14695981039346656037UL));
            }

            Groups[^1] = (key, StateHash.Mix(Groups[^1].Hash, value));
            Values?.Add((key, field, value));
        }
    }
}
