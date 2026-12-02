using System.Reflection;

namespace GaitSpike;

/// <summary>SIMBICON / CPG の表の値を乱数で振って、長く歩ける組を探す（論文も手で表を調整している）。決定的（種つき）。</summary>
internal static class Search
{
    private static readonly string[] Names =
    [
        "Period", "Cd", "Cv", "SwingFlex0", "LiftFlex", "LiftKnee", "ReachKnee", "StanceKnee", "TorsoLean",
        "KTorso", "KTorsoD", "KRoll", "KRollD", "KLat", "Phi0", "CdLat", "CvLat", "PelvisHalfX", "StartSpeed", "LatMargin", "LegLen", "CpgCoupling", "EntrainRate",
    ];

    public static int Run(Dictionary<string, string> opts)
    {
        var trials = opts.TryGetValue("trials", out var t) ? int.Parse(t) : 200;
        var seconds = opts.TryGetValue("seconds", out var s) ? float.Parse(s) : 8f;
        var seed = opts.TryGetValue("seed", out var sd) ? int.Parse(sd) : 1;
        var timing = opts.TryGetValue("timing", out var tm) ? Enum.Parse<Timing>(tm, true) : Timing.Simbicon;
        var smooth = timing != Timing.Simbicon || opts.ContainsKey("Smooth");
        var spread = opts.TryGetValue("spread", out var sp) ? float.Parse(sp) : 0.5f;
        var only = opts.TryGetValue("only", out var on) ? on.Split(',') : null;
        var baseConfig = new BipedConfig { Timing = timing, Smooth = smooth };
        Program.Apply(baseConfig, opts);
        var rng = new Random(seed);
        var candidates = new List<(BipedConfig C, float[] Mult)>();
        for (var i = 0; i < trials; i++)
        {
            var c = Clone(baseConfig);
            var mult = new float[Names.Length];
            for (var k = 0; k < Names.Length; k++)
            {
                if (only is not null && !only.Contains(Names[k]))
                {
                    mult[k] = 1f;
                    continue;
                }

                mult[k] = i == 0 ? 1f : 1f + (((float)rng.NextDouble() * 2f) - 1f) * spread;
                var f = typeof(BipedConfig).GetField(Names[k])!;
                var v = (float)f.GetValue(baseConfig)!;
                f.SetValue(c, v == 0f ? ((float)rng.NextDouble() - 0.5f) * 0.2f * (i == 0 ? 0 : 1) : v * mult[k]);
            }

            candidates.Add((c, mult));
        }

        var results = new (float Score, string Line, BipedConfig C)[trials];
        Parallel.For(0, trials, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, i =>
        {
            var c = candidates[i].C;
            using var b = Biped.Create(c);
            var total = (int)(seconds * 240f);
            for (var n = 0; n < total && !(b.FellAt >= 0f); n++)
            {
                b.Step();
            }

            var end = b.FellAt >= 0f ? b.FellAt : b.Time;
            var dist = b.Pelvis.Z;
            var lateral = MathF.Abs(b.Pelvis.X);
            // 長く立って、前へ進み、まっすぐ進んだ組を上へ。
            var score = (end * 1f) + (MathF.Max(0f, dist) * 1.5f) - (lateral * 1f) + (b.FellAt < 0f ? 5f : 0f);
            if (!float.IsFinite(dist) || MathF.Abs(dist) > 3f * MathF.Max(end, 1f) || c.PelvisHalfX < 0.11f)
            {
                score = -1f; // 物理の発散・体の寸法が極端な解は捨てる
            }
            results[i] = (score, $"fell={(b.FellAt < 0 ? "no  " : $"{b.FellAt:0.0}s")} dist={dist,5:0.00} lat={b.Pelvis.X,5:0.00} steps={b.Steps,3} pitch={b.MaxPitch:0.00} roll={b.MaxRoll:0.00}", c);
        });

        var top = results.Select((r, i) => (r, i)).OrderByDescending(x => x.r.Score).Take(8).ToArray();
        foreach (var (r, i) in top)
        {
            Console.WriteLine($"#{i,3} score={r.Score,5:0.0}  {r.Line}");
        }

        var best = top[0].r.C;
        Console.WriteLine("best config: " + string.Join(" ", Names.Select(n => $"--{n} {((float)typeof(BipedConfig).GetField(n)!.GetValue(best)!):0.###}")));
        return 0;
    }

    private static BipedConfig Clone(BipedConfig c)
    {
        var n = new BipedConfig();
        foreach (var f in typeof(BipedConfig).GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            f.SetValue(n, f.GetValue(c));
        }

        return n;
    }
}
