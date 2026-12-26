using System.Globalization;
using MiniRing.Arena;

/// <summary>蹴り・膝・爪のドリル。</summary>
internal partial class Program
{
    // 軸足に乗って蹴る練習: 1 種の蹴りだけを出し続け、蹴り 1 本ごとに倒れた・当たった・渡したエネルギーを、教育の値の組（体重を移す間・頭の寄せ）ごとに数える。
    private static int KickBalanceCommand(Options o)
    {
        var logPath = o.Get("log");
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + "\n");
            }
        }

        var kinds = o.List("kicks", ["Front", "Side"]).Select(k => Enum.Parse<MiniRing.Bots.KickTechnique>(k, ignoreCase: true)).ToList();
        var teachings = o.List("teachings", ["0:0:0"]).Select(t =>
        {
            var v = t.Split(':').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            return new KickBalanceLab.Teaching(v[0], v.Length > 1 ? v[1] : 0f, v.Length > 2 ? v[2] : 0f);
        }).ToList();
        if (o.Get("video") is { } video)
        {
            var output = Path.GetFullPath(video);
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            KickBalanceLab.Video(o.Get("style") ?? "karate", kinds[0], teachings[0], o.Int("seed", 1), o.Float("seconds", 12f, min: 2f), output, Console.Out);
            return 0;
        }

        new KickBalanceLab(o.Int("bouts", 3, min: 1), o.Float("seconds", 33.57f, min: 1f), o.Int("seed", 1), Log)
            .Run(o.Get("style") ?? "karate", kinds, teachings, o.Int("confirm", 0));
        return 0;
    }

    // 棒人形でモーションを考える（docs/STICK_MOTION.md）: 蹴りの経路を評価する（--kicks）・体重移しの値を探す（--design）。
    private static int StickCommand(Options o)
    {
        var logPath = o.Get("log");
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + "\n");
            }
        }

        if (o.Get("swing") is not null)
        {
            StickSwingLab.Run(o, Log);
            return 0;
        }

        var lab = new StickLab(Log);
        var style = o.Get("style") ?? "karate";
        if (o.Get("forms") is { } formChar)
        {
            lab.Forms(formChar, o.Get("png"), o.Get("detail") == "yes", o.Get("bvh"), StickSwingLab.BvhScale(o));
            return 0;
        }

    #if STICK_GROUND // 倒れた相手への攻め（GroundLab・BotStyle.Ground）は投げの枝 claude/throwing-grappling-mechanics-de662d にだけある。その枝を master へ入れたらこの #if を外す。
        if (o.Get("ground") is { } who)
        {
            if (o.Get("design") is { } designMove)
            {
                lab.DesignGround(who, designMove, o.Int("candidates", 40, min: 1), o.Int("seed", 1), o.Get("out"));
                return 0;
            }

            lab.Ground(who, o.List("moves", ["cut", "thrust-down"]), o.Get("png"), o.Get("path"));
            return 0;
        }
    #endif
        if (o.Get("design") is { } design)
        {
            lab.Design(style, Enum.Parse<MiniRing.Bots.KickTechnique>(design, ignoreCase: true), o.Int("candidates", 40, min: 1), o.Int("seed", 1), o.Float("approach", 0f, min: 0f));
            return 0;
        }

        var kinds = o.List("kicks", ["Front", "Low", "Middle", "High", "Knee", "Side", "Back", "Axe"]).Select(k => Enum.Parse<MiniRing.Bots.KickTechnique>(k, ignoreCase: true)).ToList();
        var teachings = o.List("teachings", ["0:0:0"]).Select(t =>
        {
            var v = t.Split(':').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            return new StickKick.Teaching(v[0], v.Length > 1 ? v[1] : 0f, v.Length > 2 ? v[2] : 0f);
        }).ToList();
        lab.Kicks(style, kinds, teachings, o.Get("png"), o.Float("approach", 0f, min: 0f));
        return 0;
    }

    // 蹴りの間合いのドリル: テコンドー家の体が、立つだけの相手へ間合いを刻んで回し蹴りを蹴り、当たり・すねの当たった点・渡したエネルギーを表にする（docs/TAEKWONDO.md）。
    private static int KickLabCommand(Options o)
    {
        var logPath = o.Get("log") ?? o.Get("out"); // --out は --log と同じ（tools/remote-arena.sh が --out を付ける）
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + "\n");
            }
        }

        float[] Floats(string key, string[] fallback) => o.List(key, fallback).Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray();
        int[] Ints(string key, string[] fallback) => o.List(key, fallback).Select(t => int.Parse(t, CultureInfo.InvariantCulture)).ToArray();
        KickLab.Report(o.Get("body") ?? "taeyun", Enum.Parse<MiniRing.Bots.KickTechnique>(o.Get("kick") ?? "Roundhouse", ignoreCase: true),
            Floats("distances", ["1.0", "1.05", "1.1", "1.15", "1.2", "1.25", "1.3", "1.4"]), Ints("seeds", ["1", "2", "3", "4", "5", "6"]),
            Ints("confirm-seeds", ["11", "12", "13", "14", "15", "16"]),
            o.Get("shin") is { } shin ? float.Parse(shin, CultureInfo.InvariantCulture) : null,
            o.Get("overshoot") is { } overshoot ? float.Parse(overshoot, CultureInfo.InvariantCulture) : null,
            o.Get("side") is { } side ? Enum.Parse<MiniRing.Hand>(side, ignoreCase: true) : null, Log);
        return 0;
    }

    // 人の回し蹴りのモーションキャプチャ: 読み替えの表と、手本の書き出し（--export games/MiniRing/Bots/kicks）。
    private static int KickMocapCommand(Options o)
    {
        var logPath = o.Get("log");
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + "\n");
            }
        }

        if (o.Get("video") is { } videoPath)
        {
            KickMocap.Video(o.Get("dir") ?? "data/mocap/kyokushin", videoPath, Log);
            return 0;
        }

        if (o.Get("export-mid") is { } midDir)
        {
            KickMocap.ExportMid(o.Get("dir") ?? "data/mocap/kyokushin", midDir, o.Get("body") ?? "standard", Log);
            return 0;
        }

        if (o.Get("doll") is { } doll)
        {
            float[] Floats(string key, string[] fallback) => o.List(key, fallback).Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray();
            KickMocap.Compare(doll, Floats("durations", ["0.839", "1.007", "1.259", "1.511"]), Floats("distances", ["1.0", "1.2", "1.4"]), Log);
            return 0;
        }

        KickMocap.Report(o.Get("dir") ?? "data/mocap/kyokushin", o.Get("export"), Log);
        return 0;
    }

    // 回し蹴りの段階練習: 段 1 = 膝を空中に止めて伸ばすだけで蹴り、当てる所（膝の位置・ねじり）を探す。
    private static int KneeLabCommand(Options o)
    {
        var logPath = o.Get("log");
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + "\n");
            }
        }

        float[] Floats(string key, string[] fallback) => o.List(key, fallback).Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray();
        float[] Radians(string key, string[] fallback) => Floats(key, fallback).Select(d => d * MathF.PI / 180f).ToArray();
        var sides = o.List("sides", ["Left", "Right"]).Select(s => Enum.Parse<MiniRing.Hand>(s, ignoreCase: true)).ToArray();
        if (o.Int("stage", 1) == 2)
        {
            var impact = new KneeLab.Spot(o.Float("impact-az", 20f) * MathF.PI / 180f, o.Float("impact-el", 10f) * MathF.PI / 180f, o.Float("impact-twist", 0f));
            KneePractice.Stage2(o.Get("body") ?? "taeyun", impact, o.Float("foot", MiniRing.Bots.KickSpec.Of(MiniRing.Bots.KickTechnique.Roundhouse).FootPitch),
                Floats("distances", ["1.2", "1.4"]), Floats("confirm", ["1.1", "1.3"]), o.Int("gens", 12, min: 1), o.Int("lambda", 8, min: 4), o.Get("video"), Log);
            return 0;
        }

        if (o.Get("video") is { } video1)
        {
            var spot = new KneeLab.Spot(o.Float("impact-az", 20f) * MathF.PI / 180f, o.Float("impact-el", 10f) * MathF.PI / 180f, o.Float("impact-twist", 0f));
            KneeLab.Stage1Video(o.Get("body") ?? "taeyun", spot, sides[0], o.Float("distance", 1.2f), video1, Log);
            return 0;
        }

        KneeLab.Stage1(o.List("bodies", ["taeyun", "standard"]), Floats("distances", ["1.2"]), Radians("azimuths", ["20", "50", "80"]),
            Radians("elevations", ["0", "25", "50"]), Floats("twists", ["-1.5", "0", "1.5", "3"]), sides, Log);
        return 0;
    }

    // 膝の制御の回し蹴りの動画: 間合いを変えて 1 本ずつ、真横から撮る（金の線 = 膝の制御点、隅に曲げ・ねじり・当たった点とエネルギー）。
    private static int KickVideoCommand(Options o)
    {
        var distances = o.List("distances", ["1.05", "1.25", "1.5"]).Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray();
        KickVideo.Make(o.Get("body") ?? "taeyun", Enum.Parse<MiniRing.Bots.KickTechnique>(o.Get("kick") ?? "Roundhouse", ignoreCase: true), distances,
            Enum.Parse<MiniRing.Hand>(o.Get("side") ?? "Left", ignoreCase: true), o.Float("slow", 0.25f, min: 0.05f), o.Int("width", 1280, min: 320), o.Int("height", 720, min: 240),
            o.Int("fps", 30, min: 5), o.Get("out") ?? "kick.mp4", Console.Out);
        return 0;
    }

    private static int ClawLabCommand(Options o) => ClawLab.Report(Console.Out, natural: o.Get("natural") is "yes" or "1" or "true", cards: o.Get("cards") is "yes" or "1" or "true");

    private static int KickShinCommand(Options o)
    {
        var logPath = o.Get("log");
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + "\n");
            }
        }

        var kind = Enum.Parse<MiniRing.Bots.KickTechnique>(o.Get("kick") ?? "Roundhouse", ignoreCase: true);
        var spec = MiniRing.Bots.KickSpec.Of(kind);
        if (o.Get("diag") is not null)
        {
            KickShin.Diag(o.Get("body") ?? "standard", spec, o.Float("standoff", spec.Standoff), o.Float("seconds", spec.Seconds ?? 1.091f), Log);
            return 0;
        }

        var wanted = o.List("heights", ["low", "mid", "high"]);
        var heights = KickShin.Heights.Where(h => wanted.Contains(h.File.Replace("roundhouse_", "", StringComparison.Ordinal))).ToList();
        if (o.Get("video") is { } videoOut)
        {
            KickShin.Video(o.Get("dir") ?? "data/mocap/kyokushin", videoOut, o.Get("body") ?? "taeyun", o.Get("victim") ?? "standard", heights, Log, o.Get("compare") is "yes");
            return 0;
        }

        KickShin.Run(heights,o.Get("practice") is "yes", o.Int("gens", 8, min: 1), o.Int("lambda", 12, min: 4), o.Int("parallel", 6, min: 1), o.Get("json"), Log, o.Int("seed", 7, min: 1));
        return 0;
    }
}
