using MiniRing.Bots;

namespace MiniRing.Motion;

/// <summary>Exports the existing punch book and katana cut tables without changing execution.</summary>
public static class MoveExport
{
    public static void Write(string directory)
    {
        Directory.CreateDirectory(directory);
        foreach (var (id, technique) in PunchBook.Names)
        {
            new MoveFile { Id = id, Kind = "punch", Punch = PunchBook.Default.MoveOf(technique) }.Save(Path.Combine(directory, id + ".move.json"));
        }

        foreach (var move in KatanaFlows())
        {
            move.Save(Path.Combine(directory, move.Id + ".move.json"));
        }
    }

    public static IReadOnlyList<MoveFile> KatanaFlows()
    {
        var result = new List<MoveFile>();
        var b = SwordForms.KatanaFlowCuts;
        var cuts = new Dictionary<string, FlowForms.Cut>
        {
            ["men"] = b.Men, ["kesa"] = b.Kesa, ["gyaku-kesa"] = b.GyakuKesa, ["do"] = b.Do,
            ["gyaku-do"] = b.GyakuDo, ["kote"] = b.Kote, ["tsuki"] = b.Tsuki,
            ["tsubame"] = b.Tsubame, ["kirikaeshi"] = b.Kirikaeshi,
        };
        var combos = new (string Name, float Gap, FlowForms.Cut[] Cuts)[]
        {
            ("men-tsuki", FlowForms.DefaultGap, [b.Men, b.Tsuki]),
            ("kesa-gyaku-kesa", FlowForms.DefaultGap, [b.Kesa, b.GyakuKesa]),
            ("men-do", FlowForms.DefaultGap, [b.Men, b.Do]),
            ("kote-men", 0.20f, [b.Kote, b.Men]),
            ("do-gyaku-do", FlowForms.DefaultGap, [b.Do, b.GyakuDo]),
            ("men-do-tsuki", 0.25f, [b.Men, b.Do, b.Tsuki]),
            ("kesa-gyaku-kesa-men", 0.18f, [b.Kesa, b.GyakuKesa, b.Men]),
            ("tsuki-gyaku-kesa", FlowForms.DefaultGap, [b.Tsuki, b.GyakuKesa]),
        };
        foreach (var (name, gap, sequence) in combos)
        {
            var id = "flow-" + name;
            result.Add(new MoveFile { Id = id, Kind = "flow", Cuts = sequence, Gaps = [.. sequence.Skip(1).Select(_ => gap)] });
        }
        foreach (var (name, cut) in cuts)
        {
            var id = "flow-" + name;
            result.Add(new MoveFile { Id = id, Kind = "flow", Cuts = [cut], Gaps = [] });
        }
        return result;
    }
}

