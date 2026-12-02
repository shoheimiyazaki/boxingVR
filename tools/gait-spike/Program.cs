using System.Globalization;
using System.Numerics;
using System.Reflection;

namespace GaitSpike;

internal static class Program
{
    private static int Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (args.Length == 0)
        {
            Console.WriteLine("usage: gait-spike simbicon|cpg|cpg-entrained|multi  [--Field value]... [--seconds N] [--dump path.json]");
            return 1;
        }

        var opts = Parse(args.Skip(1).ToArray());
        switch (args[0])
        {
            case "simbicon":
                return RunBiped(Timing.Simbicon, false, opts);
            case "cpg":
                return RunBiped(Timing.Cpg, true, opts);
            case "cpg-entrained":
                return RunBiped(Timing.CpgEntrained, true, opts);
            case "multi":
                return Multi.Run(opts);
            case "search":
                return Search.Run(opts);
            default:
                Console.WriteLine("unknown command");
                return 1;
        }
    }

    internal static Dictionary<string, string> Parse(string[] args)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i].StartsWith("--", StringComparison.Ordinal))
            {
                var key = args[i][2..];
                var value = i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal) ? args[++i] : "true";
                map[key] = value;
            }
        }

        return map;
    }

    /// <summary>--Field value で設定クラスのフィールドを上書きする。</summary>
    internal static void Apply(object config, Dictionary<string, string> opts)
    {
        foreach (var field in config.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!opts.TryGetValue(field.Name, out var text))
            {
                continue;
            }

            object value = field.FieldType == typeof(bool) ? bool.Parse(text)
                : field.FieldType == typeof(int) ? int.Parse(text)
                : field.FieldType.IsEnum ? Enum.Parse(field.FieldType, text, true)
                : field.FieldType == typeof(string) ? text
                : float.Parse(text);
            field.SetValue(config, value);
        }
    }

    private static int RunBiped(Timing timing, bool smooth, Dictionary<string, string> opts)
    {
        var seconds = opts.TryGetValue("seconds", out var sec) ? float.Parse(sec) : 20f;
        var c = new BipedConfig { Timing = timing, Smooth = smooth };
        Apply(c, opts);
        using var biped = Biped.Create(c);
        biped.Trace = opts.ContainsKey("trace");
        biped.TraceJoints = opts.ContainsKey("joints");
        var total = (int)(seconds * 240f);
        for (var i = 0; i < total; i++)
        {
            biped.Step();
            if (i % 8 == 0)
            {
                biped.Rec.Capture(biped.Time);
            }

            if (biped.FellAt >= 0f && biped.Time > biped.FellAt + 1f)
            {
                break;
            }
        }

        var p = biped.Pelvis;
        var intervals = biped.StepIntervals;
        var meanStep = intervals.Count > 1 ? intervals.Skip(1).Average() : float.NaN;
        var end = biped.FellAt >= 0f ? biped.FellAt : biped.Time;
        Console.WriteLine($"{c.Timing,-13} fell={(biped.FellAt < 0 ? "no" : $"{biped.FellAt:0.00}s")}  distance={p.Z:0.00} m  lateral={p.X:0.00} m  speed={(p.Z - 0f) / MathF.Max(0.1f, end):0.00} m/s  steps={biped.Steps}  stepInterval={meanStep:0.00}s  maxPitch={biped.MaxPitch:0.00} maxRoll={biped.MaxRoll:0.00}");
        if (opts.TryGetValue("dump", out var path))
        {
            biped.Rec.Save(path, $"{c.Timing} biped");
            Console.WriteLine($"dumped {path}");
        }

        return 0;
    }
}
