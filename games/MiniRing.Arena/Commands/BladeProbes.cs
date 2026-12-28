using System.Globalization;
using MiniRing.Arena;

/// <summary>刃の当たり・切れ方・関節の切れ目を調べる。</summary>
internal partial class Program
{
    private static int TunnelCommand(Options o)
    {
        // 調査: 刃が体のセルを通ったのに接触が何も言わなかった歩（すり抜け）を数える。
        var contenders = VersusLab.Contenders("docs/arena/sword_library.json", "docs/arena/club_swings.json", "docs/arena/bat_swings.json", DefenseDefaults.Value,
            File.Exists("docs/arena/hit_and_away.json") ? AwayLab.Load("docs/arena/hit_and_away.json") : new MiniRing.Bots.HitAndAway(), AimDefaults.Tuning);
        TunnelProbe.Passes = o.Int("passes", MiniRing.BoxingGame.DefaultMaxContactPasses, min: 1);
        TunnelProbe.Hz = o.Float("hz", 240f, min: 30f);
        Aigis.Physics.Voxels.VoxelContact.SampleSpacingScale = o.Float("sample", 0.5f, min: 0.1f);
        // --chars jin,albert --seeds 12023,12024: 名簿のキャラどうし（rosterleague と同じ試合）。
        var report = o.Get("chars") is { } chars
            ? TunnelProbe.RunCharacters(chars.Split(',')[0], chars.Split(',')[1], [.. o.Seeds([1])], o.Float("seconds", 20f, min: 1f), Console.Out)
            : TunnelProbe.Run(contenders, [.. o.List("pairs", ["日本刀-日本刀", "ロングソード-日本刀", "日本刀-拳"])], o.Int("bouts", 4, min: 1), o.Float("seconds", 20f, min: 1f), Console.Out);
        Console.WriteLine(report);
        o.WriteOut(report);

        return 0;
    }

    private static int JointLabCommand(Options o)
    {
        // どの関節でも、刃が隙間を通り抜けるか（docs/VOXEL_DAMAGE.md「関節のつなぎ」）。
        if (o.Get("dims") is not null)
        {
            Console.WriteLine(JointLab.Dimensions());
            return 0;
        }

        if (o.Get("video") is { } video)
        {
            JointLab.Video(JointLab.Parse(o.Get("joint") ?? "LeftElbow"), o.Get("dir") ?? "side", o.Float("offset", 0f), o.Float("speed", 5.707f, min: 0.1f), o.Get("bridges") != "off",
                o.Float("bend", 0f), o.Get("axis") ?? "right", o.Float("slow", 8f, min: 0.25f), video);
            return 0;
        }

        var joints = o.Get("joints") is { } named
            ? [.. named.Split(',').Select(JointLab.Parse)]
            : Enum.GetValues<MiniRing.Body.HumanoidRagdoll.RagdollJoint>().ToArray();
        var report = JointLab.Table(joints,
            [.. o.List("offsets", ["-0.0282", "-0.0141", "0", "0.0141", "0.0282"]).Select(s => float.Parse(s, CultureInfo.InvariantCulture))],
            [.. o.List("speeds", ["15.11"]).Select(s => float.Parse(s, CultureInfo.InvariantCulture))],
            o.Float("bend", 40f), (int)o.Float("parallel", 3f, min: 1f));
        Console.WriteLine(report);
        o.WriteOut(report);

        return 0;
    }

    private static int NeckLabCommand(Options o)
    {
        // 関節の隙間の調査（geom）と、首・肩の高さの薙ぎ（cut。既定）。
        NeckLab.ArmsDown = o.Get("arms") == "down";
        if (o.Get("video") is { } slashVideo && o.Get("mode") == "slash")
        {
            NeckLab.SlashVideo(o.Get("dir") ?? "back", o.Float("offset", -0.00845f), o.Float("speed", 5.707f, min: 0.1f), o.Get("bridges") != "off", o.Get("arms") == "down", o.Float("slow", 8f, min: 0.25f), slashVideo, o.Float("tilt", 0f));
            return 0;
        }

        if (o.Get("video") is { } videoPath)
        {
            NeckLab.Video(o.Float("height", 0.3f), o.Float("side", 1f), o.Float("offset", 0f), o.Float("slow", 4f, min: 0.25f), videoPath);
            return 0;
        }

        var report = o.Get("mode") == "geom"
            ? NeckLab.Geometry()
            : o.Get("mode") == "slash"
            ? NeckLab.Slash([.. o.List("offsets", ["-0.0338", "-0.0254", "-0.0169", "-0.00845", "0", "0.00845", "0.0169", "0.0254", "0.0338", "0.0451", "0.0563", "0.0704"]).Select(s => float.Parse(s, CultureInfo.InvariantCulture))],
                [.. o.List("speeds", ["5.707", "15.11"]).Select(s => float.Parse(s, CultureInfo.InvariantCulture))], o.Get("bridges") != "off", o.Float("tilt", 0f))
            : NeckLab.Cut([.. o.List("heights", ["0.2", "0.3", "0.4", "0.5", "0.6", "0.7"]).Select(s => float.Parse(s, CultureInfo.InvariantCulture))],
                [.. o.List("offsets", ["-0.113", "0", "0.113"]).Select(s => float.Parse(s, CultureInfo.InvariantCulture))]);
        Console.WriteLine(report);
        o.WriteOut(report);

        return 0;
    }

    private static int SelfPathCommand(Options o)
    {
        // 技の目標の通り道が自分の体を通るか（判断の側の自傷）。
        var clearance = new MiniRing.Motion.SelfClearance(o.Float("margin", 0.1f, min: 0f), o.Float("from", 0.45f, min: 0f), o.Float("tilt", 0.6f, min: 0f));
        var extraWeapons = o.List("weapons", []).Select(w => Enum.Parse<MiniRing.Weapons.WeaponKind>(w, ignoreCase: true)).ToList(); // 例: --weapons staff,jo（--forms yes のとき型を足す）
        var report = SelfPathLab.Run(o.Get("forms") == "yes" ? SwordFormLab.Library(extraWeapons) : SwordLibraryLab.Load("docs/arena/sword_library.json"), clearance);
        Console.WriteLine(report);
        o.WriteOut(report);

        return 0;
    }

    private static int SelfCutCommand(Options o)
    {
        // 自傷の物差し: 握った武器が自分の体に触れた回数を、技・姿勢で原因に分けて数える（--hitaway off で打って離れるのをやめる）。
        var hitAway = o.Get("hitaway") == "off" ? null : File.Exists("docs/arena/hit_and_away.json") ? AwayLab.Load("docs/arena/hit_and_away.json") : new MiniRing.Bots.HitAndAway();
        var contenders = VersusLab.Contenders("docs/arena/sword_library.json", "docs/arena/club_swings.json", "docs/arena/bat_swings.json", DefenseDefaults.Value, hitAway, AimDefaults.Tuning);
        var seconds = o.Float("seconds", 30f, min: 1f);
        SelfCutLab.Passes = o.Int("passes", MiniRing.BoxingGame.DefaultMaxContactPasses, min: 1);
        MiniRing.BoxingGame.DefaultMaxContactPasses = SelfCutLab.Passes;
        SwordLibraryLab.Pacing = o.Get("pacing") == "on" ? new MiniRing.Motion.SwingPacing(o.Float("slack", 0.25f, min: 0.01f), o.Float("angle", 0.6f, min: 0.01f)) : null;
        SwordLibraryLab.Clearance = o.Get("clearance") == "on" ? new MiniRing.Motion.SelfClearance(o.Float("margin", MiniRing.Motion.SelfClearance.Adopted.Margin, min: 0f), MiniRing.Motion.SelfClearance.Adopted.FromGrip, o.Float("tilt", MiniRing.Motion.SelfClearance.Adopted.MaxTilt, min: 0f)) : null;
        var bouts = SelfCutLab.Collect(contenders, [.. o.List("pairs", ["日本刀-日本刀", "ロングソード-ロングソード", "ロングソード-日本刀", "日本刀-拳"])], o.Int("seeds", 8, min: 1), seconds);
        var report = SelfCutLab.Report(bouts, seconds);
        Console.WriteLine(report);
        o.WriteOut(report);

        return 0;
    }

    // 刃の切れ味の計測台（docs/BLADE_CUT_STUDY.md）。--mode study（全部の表と CSV）| one（1 振り）| film（1 振りの動画）| ingame（試合の中の刃の当たり）。
    private static int BladeCutCommand(Options o)
    {
        var mode = o.Get("mode") ?? "study";
        var parallel = o.Int("parallel", 4, min: 1);
        switch (mode)
        {
            case "study":
            {
                var speeds = o.Get("speeds") is null ? null : o.List("speeds", []).Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToList();
                var targets = o.Get("targets") is null ? null : o.List("targets", []).Select(BladeCutLab.ParseTarget).ToList();
                var blades = o.Get("weapons") is null ? null : o.List("weapons", []).Select(BladeCutLab.ParseBlade).ToList();
                var (markdown, csv) = BladeCutLab.Study(parallel, Console.Out, speeds, targets, blades, extras: o.Get("speeds") is null);
                var output = o.Get("out") ?? "docs/arena/bladecut.md";
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
                File.WriteAllText(output, markdown);
                File.WriteAllText(o.Get("csv") ?? Path.ChangeExtension(output, ".csv"), csv);
                Console.WriteLine(output);
                return 0;
            }

            case "edge":
            {
                var (markdown, csv) = BladeCutLab.EdgeStudy(parallel, Console.Out);
                var output = o.Get("out") ?? "docs/arena/bladecut_edge.md";
                File.WriteAllText(output, markdown);
                File.WriteAllText(o.Get("csv") ?? Path.ChangeExtension(output, ".csv"), csv);
                Console.WriteLine(output);
                return 0;
            }

            case "ingame":
            {
                var pairs = o.List("pairs", ["jin-konrad", "edgar-jin", "konrad-edgar"]).Select(p => p.Split('-')).Select(p => (p[0], p[1])).ToList();
                var text = BladeCutLab.InGame(pairs, o.Int("seeds", 2, min: 1), o.Float("seconds", 40f, min: 1f), Console.Out, o.Int("parallel", 3, min: 1));
                Console.WriteLine(text);
                o.WriteOut(text);

                return 0;
            }

            case "audit":
            {
                // 試合の中の刃の斬り込みを 1 回ずつ記録する調べもの（docs/BLADE_CUT_STUDY.md §9）。
                var pairs = o.List("pairs", ["jin-konrad", "jin-edgar", "konrad-jin"]).Select(p => p.Split('-')).Select(p => (p[0], p[1])).ToList();
                var csv = BladeAuditLab.Run(pairs, o.Int("seeds", 4, min: 1), o.Float("seconds", 60f, min: 1f), o.Int("parallel", 3, min: 1), Console.Out);
                File.WriteAllText(o.Get("out") ?? "docs/arena/bladeaudit.csv", csv);
                return 0;
            }

            case "plan":
            {
                // 実装案の見込みを測る調べもの（docs/BLADE_CUT_STUDY.md §9）: 刃物 × 部位 × 速さ × 質量の倍率 × 押す手 × 刃筋の傾きの総当たり。生の CSV だけ。
                var blades = o.List("weapons", ["katana"]).Select(BladeCutLab.ParseBlade).ToList();
                var targets = o.List("targets", ["neck", "upperarm", "forearm", "thigh", "torso"]).Select(BladeCutLab.ParseTarget).ToList();
                var speeds = o.List("speeds", ["4", "6", "8", "12", "16", "22"]).Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToList();
                var masses = o.List("masses", ["1"]).Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToList();
                var drives = o.List("drives", ["0"]).Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToList();
                var tilts = o.List("tilts", ["0"]).Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToList();
                var slides = o.List("slides", ["0"]).Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToList();
                var behinds = o.List("behinds", ["0"]).Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToList();
                var imposed = o.Get("imposed") == "on" ? BladeCutLab.Mode.Imposed : BladeCutLab.Mode.Free;
                var cases = (from w in blades from t in targets from v in speeds from m in masses from d in drives from tilt in tilts from sl in slides from bh in behinds
                             select new BladeCutLab.Case(w, t, v, d, m, o.Float("fromtip", 0.12f, min: 0f), imposed, tilt, sl, bh)).ToList();
                var rows = BladeCutLab.RunAll(cases, parallel, Console.Out);
                File.WriteAllText(o.Get("out") ?? "docs/arena/bladecut_plan.csv", BladeCutLab.Csv(rows));
                return 0;
            }

            case "tiltcheck":
            {
                // 斬り込みの記録（audit）の刃筋の傾きの式が、計測台の傾き（--tilt）と合うかの確かめ。
                foreach (var tilt in new[] { 0f, 10f, 20f, 35f })
                {
                    var done = false;
                    BladeCutLab.Run(new BladeCutLab.Case(MiniRing.Weapons.WeaponKind.Katana, BladeCutLab.Target.Neck, 12f, 0f, 1f, 0.12f, BladeCutLab.Mode.Free, tilt), (game, stage, since) =>
                    {
                        if (done || since < 0f)
                        {
                            return;
                        }

                        done = true;
                        var st = game.World.GetState(stage.Weapon.Body.BodyId);
                        var d = System.Numerics.Vector3.Normalize(st.LinearVelocity + System.Numerics.Vector3.Cross(st.AngularVelocity, stage.Aim.Point - st.Position));
                        var x = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitX, st.Orientation);
                        var edge = System.Numerics.Vector3.Transform(-System.Numerics.Vector3.UnitY, st.Orientation);
                        var flat = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitZ, st.Orientation);
                        Console.WriteLine($"lab tilt {tilt}: audit-formula {MathF.Atan2(MathF.Abs(System.Numerics.Vector3.Dot(d, flat)), System.Numerics.Vector3.Dot(d, edge)) * 180f / MathF.PI:0.0} deg, slide {MathF.Abs(System.Numerics.Vector3.Dot(d, x)):0.00}");
                    });
                }

                return 0;
            }

            case "perf":
            {
                // 胴を 1 本の腕の剣で斬り抜く 1 振りの、物理 1 フレームの時間（docs/PERFORMANCE.md §12.9）。
                var blades = o.List("weapons", ["katana", "sword"]).Select(BladeCutLab.ParseBlade).ToList();
                var speeds = o.List("speeds", ["14"]).Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToList();
                var imposed = o.Get("imposed") != "off" ? BladeCutLab.Mode.Imposed : BladeCutLab.Mode.Free;
                var drive = o.Float("drive", 0f, min: 0f);
                var cases = blades.SelectMany(w => speeds.Select(v => new BladeCutLab.Case(w, BladeCutLab.ParseTarget(o.Get("target") ?? "torso"), v, drive, 1f, o.Float("fromtip", 0.12f, min: 0f), imposed, o.Float("tilt", 0f)))).ToList();
                var intervals = o.List("everys", ["1", "2"]).Select(int.Parse).ToList();
                var text = BladeCutPerf.Run(cases, intervals, o.Int("repeats", 5, min: 1), o.Get("series") == "on", Console.Out);
                Console.WriteLine(text);
                o.WriteOut(text);

                return 0;
            }

            case "thrust":
            {
                // 突き: 刃を打つ向きへまっすぐ向けて先から当てる。武器 × 部位 × 速さ × 後ろの質量。
                var kinds = o.List("weapons", ["catalog:su-yari", "catalog:naginata", "katana", "longsword"]).Select(BladeCutLab.ParseBlade).ToList();
                var targets = o.List("targets", ["torso", "thigh", "neck"]).Select(BladeCutLab.ParseTarget).ToList();
                var speeds = o.List("speeds", ["4", "6", "8", "12"]).Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToList();
                var behinds = o.List("behinds", ["0", "4"]).Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToList();
                var thrusts = kinds.SelectMany(w => targets.SelectMany(t => behinds.SelectMany(b => speeds.Select(v => new BladeCutLab.Case(w, t, v, o.Float("drive", 0f, min: 0f), Behind: b, Thrust: true))))).ToList();
                foreach (var r in BladeCutLab.RunAll(thrusts, o.Int("parallel", 6, min: 1), TextWriter.Null))
                {
                    Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                        $"{r.Case.Label}: {r.Outcome} 深さ {r.Depth * 100f:0.0}/{r.Thickness * 100f:0.0} cm 皮{r.Skin} 肉{r.Muscle} 骨{r.Bone} 臓{r.Organ} 他{r.Other} E {r.Energy:0.0} J 使った {r.Spent:0.0} J {r.FirstPart} {(r.Stopped ? "止" : "抜")}"));
                }

                return 0;
            }

            case "one" or "film":
            {
                var c = new BladeCutLab.Case(BladeCutLab.ParseBlade(o.Get("weapon") ?? "katana"), BladeCutLab.ParseTarget(o.Get("target") ?? "forearm"), o.Float("speed", 10f, min: 0.1f),
                    o.Float("drive", 0f, min: 0f), o.Float("mass", 1f, min: 0.01f), o.Float("fromtip", 0.12f, min: 0f), o.Get("imposed") == "on" ? BladeCutLab.Mode.Imposed : BladeCutLab.Mode.Free, o.Float("tilt", 0f), Behind: o.Float("behind", 0f, min: 0f), Thrust: o.Get("thrust") == "on");
                var row = mode == "film" ? BladeCutLab.Film(c, o.Get("out") ?? "videos/bladecut.mp4", o.Float("slow", 20f, min: 1f), o.Get("view") == "close") : BladeCutLab.Run(c);
                Console.WriteLine(BladeCutLab.Csv([row]));
                return 0;
            }

            default:
                throw new ArgumentException("--mode は study / edge / thrust / one / film / ingame / perf のどれかにしてください。");
        }
    }

    private static int LadderCommand(Options o)
    {
        // 武器の当たりの費用を、種類ごとに独立に測る梯子（docs/PERFORMANCE.md §12.10）。
        var mode = o.Get("mode") ?? "probe";
        string text;
        switch (mode)
        {
            case "probe":
                text = MiniRing.Arena.ContactLadder.Probe(BladeCutLab.ParseBlade(o.Get("weapon") ?? "sword"), o.Float("ramp", 0.3f, min: 0.05f), Console.Out);
                break;
            case "run":
            {
                var blade = BladeCutLab.ParseBlade(o.Get("weapon") ?? "katana");
                var all = MiniRing.Arena.ContactLadder.Rungs(blade, o.Float("speed", 14f, min: 1f));
                var ids = o.Get("rungs") is null ? null : o.List("rungs", []).ToHashSet();
                var chosen = all.Where(r => ids is null || ids.Contains(r.Id) || r.Id == "base").ToList();
                MiniRing.Arena.ContactLadder.AlignPeak = o.Get("align") == "peak";
                MiniRing.Arena.ContactLadder.SelfFactor = o.Float("selffactor", MiniRing.BoxingGame.DefaultSelfSampleFactor, min: 1f);
                MiniRing.Arena.ContactLadder.OtherFactor = o.Float("otherfactor", MiniRing.BoxingGame.DefaultOtherSampleFactor, min: 1f);
                text = MiniRing.Arena.ContactLadder.Run(chosen, o.Int("repeats", 5, min: 1), o.Get("series") == "on", Console.Out);
                break;
            }

            default:
                throw new ArgumentException("--mode は probe / run のどれかにしてください。");
        }

        Console.WriteLine(text);
        o.WriteOut(text);

        return 0;
    }

    private static int BladeProbeCommand(Options o)
    {
        // 調査: 刃が相手の体にめり込んだまま何も起きない場面を数える。
        var contenders = VersusLab.Contenders("docs/arena/sword_library.json", "docs/arena/club_swings.json", "docs/arena/bat_swings.json", DefenseDefaults.Value);
        var report = BladeProbe.Run(contenders, [.. o.List("pairs", ["日本刀-日本刀", "ロングソード-日本刀", "日本刀-拳", "バット-日本刀"])], o.Int("bouts", 2, min: 1), o.Float("seconds", 20f, min: 1f), Console.Out);
        Console.WriteLine(report);
        o.WriteOut(report);

        return 0;
    }
}
