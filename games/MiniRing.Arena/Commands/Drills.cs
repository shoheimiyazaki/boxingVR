using System.Globalization;
using MiniRing.Arena;
using MiniRing.Bots;
using MiniRing.Training;

/// <summary>拳のドリルと、スタイル・技・守りの調整。</summary>
internal partial class Program
{
    private static int Tune(Options o)
    {
        var start = LoadStyle(o.Get("base") ?? "boxer");
        var gauntlet = o.List("gauntlet", ["legacy", "boxer", "outboxer", "swarmer", "counter", "slugger"]).Select(Load).ToList();
        if (gauntlet.Count == 0)
        {
            throw new ArgumentException("--gauntlet が空です。");
        }

        var logPath = o.Get("log");
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + "\n");
            }
        }

        // 採用のたびに書き出す（途中で止めても、そこまでの王者は残る）。
        var outPath = o.Get("out");
        void Save(BotStyle style)
        {
            if (outPath is not null)
            {
                File.WriteAllText(outPath, style.ToJson());
            }
        }

        var focus = Enum.Parse<TuneFocus>(o.Get("focus") ?? "all", ignoreCase: true);
        var tuner = new StyleTuner(gauntlet, o.Int("bouts", 4, min: 1), o.Float("seconds", 45f, min: 1f), o.Int("seed", 1), Log, Save, focus);
        var tuned = tuner.Run(start, o.Int("gens", 6, min: 0), o.Int("pop", 8, min: 1));
        Save(tuned);
        Console.WriteLine(tuned.ToJson());

        return 0;
    }

    private static int Drill(Options o)
    {
        var book = LoadBook(o.Get("book"));
        var tuner = new DefenseTuner(o.Int("bouts", 8, min: 1), o.Float("seconds", 33.57f, min: 1f), o.Int("seed", 1), Console.WriteLine);
        var (_, results) = tuner.Matrix(book, o.Int("seed", 1) + 500);
        var text = DefenseTuner.MatrixTable(results);
        Console.WriteLine(text);
        o.WriteOut(text);

        return 0;
    }

    private static int DrillTune(Options o)
    {
        var book = LoadBook(o.Get("book"));
        var techniques = o.Get("defense") switch
        {
            null or "all" => DefenseBook.Techniques.ToList(),
            "evasions" => DefenseBook.Evasions.ToList(),
            var list => list.Split(',').Select(n => Enum.Parse<Defense>(n, ignoreCase: true)).ToList(),
        };
        if (techniques.Contains(Defense.None))
        {
            throw new ArgumentException("--defense に None は使えません。");
        }

        var logPath = o.Get("log");
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + "\n");
            }
        }

        var seed = o.Int("seed", 1);
        var ranges = o.List("ranges", [DefenseDrill.DefaultRange.ToString(CultureInfo.InvariantCulture)]).Select(r => float.Parse(r, CultureInfo.InvariantCulture)).ToList();
        var counters = bool.Parse(o.Get("counters") ?? "true");
        var combos = bool.Parse(o.Get("combos") ?? "false");
        var tuner = new DefenseTuner(o.Int("bouts", 8, min: 1), o.Float("seconds", 33.57f, min: 1f), seed, Log, ranges, counters, combos);
        var meterStart = DrillMeter.Total;
        var before = tuner.Matrix(book, seed + 500);
        Log("## 最適化の前の表\n\n" + DefenseTuner.MatrixTable(before.Results));
        var tuned = tuner.Optimize(book, techniques, o.Int("gens", 6, min: 0), o.Int("pop", 8, min: 1));
        var after = tuner.Matrix(tuned, seed + 500);
        Log("## 最適化の後の表（守りを選ぶ重みに使う）\n\n" + DefenseTuner.MatrixTable(after.Results));
        var meterEnd = DrillMeter.Total;
        Log(string.Create(CultureInfo.InvariantCulture,
            $"## 予算（`DefenseDrill.Run`・`DefenseDrill.Punch`・`MeasureBaseline` を呼んだ回数 × 秒数。キャッシュで呼ばなかった分は数えない）\n\n{meterEnd.Calls - meterStart.Calls} 回、合計 {meterEnd.Seconds - meterStart.Seconds:0} 秒（シミュレーション上）。\n"));
        var json = System.Text.Json.JsonSerializer.Serialize(after.Book, IndentedJson);
        o.WriteOut(json);

        return 0;
    }

    private static int CmaTuneCommand(Options o)
    {
        var targets = o.List("target", []);
        if (targets.Count == 0)
        {
            throw new ArgumentException("--target に punch:<型> か defense:<技> を渡してください（例: --target punch:2）。");
        }

        var defenses = o.Get("defenses") is { } list
            ? (IReadOnlyList<Defense>)list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(n => Enum.Parse<Defense>(n, ignoreCase: true)).ToList()
            : null;
        var config = new CmaTuneConfig(targets, defenses, o.Int("gens", 40, min: 1), o.Int("lambda", 0, min: 0), o.Float("sigma", 0.15f, min: 0.001f), o.Int("samples", 48, min: 1),
            o.Float("seconds", 40f, min: 1f), o.Int("seed", 1), o.Int("confirm-n", 96, min: 0), o.Int("match-n", 16, min: 0), o.Float("match-seconds", 45f, min: 1f),
            o.Get("parallel") is null ? null : o.Int("parallel", 1, min: 1));
        if (config.Lambda is > 0 and < 4)
        {
            throw new ArgumentException("--lambda は 0（自動）か 4 以上にしてください。");
        }

        var report = new CmaTune(config, line => Console.Error.WriteLine(line)).Run(o.Get("resume"), o.Get("json"));
        Console.WriteLine(report);
        if (o.Get("out") is { } outPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
            File.WriteAllText(outPath, report);
        }

        return 0;
    }

    private static int KarateLabCommand(Options o)
    {
        var only = o.List("only", ["shapes", "parry", "kicks"]);
        var logPath = o.Get("log");
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + "\n");
            }
        }

        if (o.Get("handsheet") is { } handSheet)
        {
            KarateShapeVideo.HandSheet(handSheet, Log);
        }

        if (o.Get("video") is { } video)
        {
            KarateShapeVideo.Make(video, o.Float("seconds", 30f, min: 1f), o.Int("seed", 1), Log);
        }

        new KarateLab(o.Int("bouts", 2, min: 1), o.Float("seconds", 33.57f, min: 1f), o.Int("seed", 1), Log,
            o.List("cues", ["0", "0.1007"]).Select(c => float.Parse(c, CultureInfo.InvariantCulture)).ToList())
            .Run(only.Contains("shapes"), only.Contains("parry"), only.Contains("kicks"));
        return 0;
    }

    // 詰めのドリル: 意識を止めた相手へ名簿のボットが詰めて打ち、拳ごとに顔・胴・ガード・空振り（外れた向き）を数える（docs/BOT_PDCA.md「詰めのドリル」）。
    private static int FinishLabCommand(Options o)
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

        var levels = o.List("levels", ["0.45", "0.6"]).Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToList();
        FinishLab.Report(o.List("attackers", ["ramon", "yoandry", "marcus"]), o.List("victims", ["dmitri", "joao", "ramon"]), levels,
            o.Int("bouts", 2, min: 1), o.Float("seconds", 33.57f, min: 1f), SetOf(o), Log,
            o.Get("aim") is { } aim ? Enum.Parse<MiniRing.AimGoal>(aim, ignoreCase: true) : (MiniRing.AimGoal?)null,
            o.List("victim-set", []).Select(p => p.Split('=')).ToDictionary(p => p[0], p => float.Parse(p[1], CultureInfo.InvariantCulture)));
        return 0;
    }

    // 拳の経路の実験: 右ストレートの拳の目標を、今の経路・打ち出しの瞬間にあごへ一度に置く・打ち抜く点へ一度に置く、で比べる（docs/BOXING.md「拳の経路」）。
    private static int PunchLabCommand(Options o)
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

        var paths = o.List("paths", ["standard", "instant", "instantthrough"]).Select(p => Enum.Parse<PunchLabPath>(p, ignoreCase: true)).ToList();
        var defenders = o.List("defenders", ["still", "guard"]);
        if (defenders.FirstOrDefault(d => d is not ("still" or "guard")) is { } unknown)
        {
            throw new ArgumentException($"--defenders は still（守らない・動かない）か guard（構えてガードする）です（{unknown}）。");
        }

        var reach = o.Float("reach", 1.05f, min: 0.3f); // 胸と胸の水平の間 [腕の長さ]。1.05 は今の右ストレートが相手（手を下げて立つ）の体に届く間合い（1.55 では届かなかった）
        var far = o.Float("far", reach + 0.25f, min: 0.3f);
        var ranges = o.List("ranges", ["reach", "far"]).Select(r => r switch
        {
            "reach" => (Name: r, Value: reach),
            "far" => (Name: r, Value: far),
            _ => throw new ArgumentException($"--ranges は reach か far です（{r}）。"),
        }).ToList();
        var nocap = o.Get("nocap") is { } n && bool.Parse(n);
        var seeds = o.Seeds([1, 2, 3, 4, 5, 6]).ToList();
        var telegraph = o.Float("telegraph", MiniRing.Bots.BotCatalog.Boxer.Telegraph, min: 0f);
        var aim = Enum.Parse<MiniRing.AimGoal>(o.Get("aim") ?? "chin", ignoreCase: true);
        if (aim is not (MiniRing.AimGoal.Chin or MiniRing.AimGoal.Center))
        {
            throw new ArgumentException($"--aim は chin（あご）か center（頭の真ん中）です（{aim}）。");
        }

        var setups = new List<PunchLab.Setup>();
        if (o.Get("study") is { } study)
        {
            // 頭の向こう側の実験: 腕が伸びきったときに拳の先がちょうどあごに触れる間合いで、手を下げて立つ相手へ、今の経路・0 秒であごへ・0 秒で頭の奥（奥行きごと）。
            // 比べものとして、拳を引く指令の目標を肩から腕の長さの球へ縮める体（62 までの体、測るだけ）。
            if (study != "beyond")
            {
                throw new ArgumentException($"--study は beyond です（{study}）。");
            }

            var depths = o.List("depths", ["0.141", "0.282", "0.563", "1.127"]).Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToList();
            PunchLab.Setup B(PunchLabPath p, float depth = 0f, bool clamp = false) => new(p, "still", "chin", 0f, false, MiniRing.AimGoal.Chin, depth, clamp);
            setups.Add(B(PunchLabPath.Standard));
            setups.Add(B(PunchLabPath.Instant));
            setups.AddRange(depths.Select(d => B(PunchLabPath.Beyond, d)));
            setups.Add(B(PunchLabPath.Instant, clamp: true));
            setups.AddRange(depths.Select(d => B(PunchLabPath.Beyond, d, true)));
            if (o.Get("video") is { } beyondVideo)
            {
                var standard = B(PunchLabPath.Standard);
                var beyondScenes = new List<(PunchLab.Setup, PunchLab.Setup)> { (standard, B(PunchLabPath.Instant)) };
                beyondScenes.AddRange(depths.Select(d => (standard, B(PunchLabPath.Beyond, d))));
                beyondScenes.Add((standard, B(PunchLabPath.Beyond, depths[^1], true)));
                PunchLab.Video(beyondScenes, seeds[0], telegraph, o.Float("slow", 8f, min: 1f), o.Int("width", 1280, min: 320), o.Int("height", 720, min: 240), o.Int("fps", 30, min: 5), beyondVideo, Log, closeUp: true);
                return 0;
            }

            new PunchLab(telegraph, Log).Run(setups, seeds);
            return 0;
        }

        foreach (var d in defenders)
        {
            foreach (var r in ranges)
            {
                foreach (var p in paths)
                {
                    setups.Add(new PunchLab.Setup(p, d, r.Name, r.Value, false, aim));
                }

                if (nocap)
                {
                    setups.AddRange(paths.Where(p => p != PunchLabPath.Standard).Select(p => new PunchLab.Setup(p, d, r.Name, r.Value, true, aim)));
                }
            }
        }

        if (o.Get("video") is { } video)
        {
            // 左に標準、右に比べる経路を並べる場面: 守らない・届く（狙いへ、打ち抜く点、上限なし）、ガード・届く、守らない・半歩遠い（狙い、頭の真ん中）。
            PunchLab.Setup S(PunchLabPath p, string d, string r, bool cap = false, MiniRing.AimGoal? at = null) => new(p, d, r, r == "reach" ? reach : far, cap, at ?? aim);
            var scenes = new List<(PunchLab.Setup, PunchLab.Setup)>
            {
                (S(PunchLabPath.Standard, "still", "reach"), S(PunchLabPath.Instant, "still", "reach")),
                (S(PunchLabPath.Standard, "still", "reach"), S(PunchLabPath.InstantThrough, "still", "reach")),
                (S(PunchLabPath.Standard, "still", "reach"), S(PunchLabPath.Instant, "still", "reach", true)),
                (S(PunchLabPath.Standard, "guard", "reach"), S(PunchLabPath.Instant, "guard", "reach")),
                (S(PunchLabPath.Standard, "still", "far"), S(PunchLabPath.Instant, "still", "far")),
                (S(PunchLabPath.Standard, "still", "reach", at: MiniRing.AimGoal.Center), S(PunchLabPath.Instant, "still", "reach", at: MiniRing.AimGoal.Center)),
                (S(PunchLabPath.Standard, "still", "far", at: MiniRing.AimGoal.Center), S(PunchLabPath.Instant, "still", "far", at: MiniRing.AimGoal.Center)),
            };
            PunchLab.Video(scenes, seeds[0], telegraph, o.Float("slow", 8f, min: 1f), o.Int("width", 1280, min: 320), o.Int("height", 720, min: 240), o.Int("fps", 30, min: 5), video, Log);
            return 0;
        }

        new PunchLab(telegraph, Log, aim).Run(setups, seeds);
        return 0;
    }

    private static int TrainLabCommand(Options o)
    {
        // 練習生: 名簿のキャラ（--char、体と教育まで）か教科書のスタイル（--style、標準の体）。
        var character = o.Get("char") is { } id ? MiniRing.Characters.CharacterRoster.Get(id) : null;
        var style = character?.Style ?? LoadStyle(o.Get("style") ?? "champion");
        var body = character?.Build;
        var seed = o.Int("seed", 1);
        if (o.Get("drill") is "mitts")
        {
            return MittLabCommand(o, character, style, body, seed);
        }

        if (o.Get("drill") is { } drill && drill != "bag")
        {
            Console.Error.WriteLine($"--drill は bag か mitts です（'{drill}'）。");
            return 2;
        }

        if (o.Get("probe") is "noise")
        {
            return TrainLab.Noise(style, body, o.Float("seconds", 20f, min: 1f), o.Int("evals", 8, min: 2), Console.Out);
        }

        if (o.Get("probe") is not null)
        {
            if (o.Get("video") is { } probeVideo)
            {
                var name = character?.HudName ?? style.Name;
                new TrainingVideo(o.Int("width", 1280, min: 64), o.Int("height", 720, min: 64), o.Int("fps", 30, min: 1)).Make(
                    [new TrainingVideo.Clip("サンドバッグ", name, "1 セット", style, body, MiniRing.Training.BagRound.Standard(o.Float("seconds", 6f, min: 1f)), seed, [])], probeVideo, Console.Out);
                return 0;
            }

            return TrainLab.Probe(style, body, o.Float("seconds", 6f, min: 1f), seed, Console.Out);
        }

        var who = character is null ? style.Name : $"{character.Name}（{character.Id}）";
        var run = TrainLab.Train(style, body, o.Int("sets", 12, min: 1), o.Int("evals", 8, min: 2), o.Int("heldout", 16, min: 2), o.Float("seconds", 15f, min: 2f), seed, Console.Out);
        var markdown = TrainLab.Markdown(run, who);
        Console.WriteLine(markdown);
        if (o.Get("out") is { } outPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
            File.WriteAllText(outPath, markdown + "\n");
        }

        if (o.Get("json") is { } jsonPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(jsonPath))!);
            File.WriteAllText(jsonPath, TrainLab.Json(run, who) + "\n");
        }

        if (o.Get("video") is { } videoPath)
        {
            // 練習の前と後の 1 セットずつ（同じ種）。後のセットに育ちの表を出す。
            var name = character?.HudName ?? style.Name;
            var clip = o.Float("clip", 5f, min: 1f);
            var growth = TrainLab.GrowthLines(run);
            new TrainingVideo(o.Int("width", 1280, min: 64), o.Int("height", 720, min: 64), o.Int("fps", 30, min: 1)).Make(
            [
                new TrainingVideo.Clip("サンドバッグ ・ 練習の前", name, "1 セット: ジャブ・ストレート・フック・アッパー・ワンツー", run.Initial, body, MiniRing.Training.BagRound.Standard(clip), seed, []),
                new TrainingVideo.Clip("サンドバッグ ・ 練習の後", name, string.Create(CultureInfo.InvariantCulture, $"{run.Trials.Count} 回の一歩のうち {run.Trials.Count(t => t.Accepted)} 回を採った"), run.Final, body, MiniRing.Training.BagRound.Standard(clip), seed,
                    growth.Count > 0 ? growth : ["（変わった値は無い）"]),
            ], videoPath, Console.Out);
        }

        return 0;
    }

    private static int MittLabCommand(Options o, MiniRing.Characters.FighterCharacter? character, BotStyle style, MiniRing.BodyBuild? body, int seed)
    {
        var name = character?.HudName ?? style.Name;
        var (width, height, fps) = (o.Int("width", 1280, min: 64), o.Int("height", 720, min: 64), o.Int("fps", 30, min: 1));
        if (o.Get("probe") is not null)
        {
            var seconds = o.Float("seconds", 6f, min: 1f);
            if (o.Get("video") is { } probeVideo)
            {
                new MittVideo(width, height, fps).Make([new MittVideo.Clip("ミット打ち", name, style, body, MiniRing.Training.BagRound.Standard(seconds), seed, [])], probeVideo, Console.Out);
                return 0;
            }

            var set = MiniRing.Training.MittSession.Run(style, body, MiniRing.Training.BagRound.Standard(seconds), seed);
            foreach (var technique in set.Thrown.Keys.Order())
            {
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{technique}: 打った {set.Thrown[technique]}・ミット {set.Of(technique).Count()}・1 本あたり {set.EnergyPerThrow(technique):0.00} J"));
            }

            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"返し {set.Returns.Count} 本・かわした {set.EvadeRate:P0}（頭 {set.Returns.Count(r => r.Head)}・ガード {set.Returns.Count(r => r.Guard)}）・守り {string.Join(" ", set.Defenses.Select(d => $"{d.Key}:{d.Value}"))}"));
            return 0;
        }

        var who = character is null ? style.Name : $"{character.Name}（{character.Id}）";
        var run = MittLab.Train(style, body, o.Int("sets", 24, min: 1), o.Int("evals", 12, min: 2), o.Int("heldout", 24, min: 2), o.Float("seconds", 12f, min: 2f), seed, Console.Out);
        var markdown = MittLab.Markdown(run, who);
        Console.WriteLine(markdown);
        if (o.Get("out") is { } outPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
            File.WriteAllText(outPath, markdown + "\n");
        }

        if (o.Get("video") is { } videoPath)
        {
            var clip = o.Float("clip", 5f, min: 1f);
            var accepted = run.Steps.Count(s => s.Accepted);
            new MittVideo(width, height, fps).Make(
            [
                new MittVideo.Clip("ミット打ち ・ 練習の前", name, run.Initial, body, MiniRing.Training.BagRound.Standard(clip), seed, []),
                new MittVideo.Clip("ミット打ち ・ 練習の後", name, run.Final, body,
                    MiniRing.Training.BagRound.Standard(clip), seed, [string.Create(CultureInfo.InvariantCulture, $"{run.Steps.Count} 歩のうち採った {accepted}・ほかの種でも良かった {run.Steps.Count(s => s.Holds)}"), .. (run.Growth.Count > 0 ? run.Growth.Take(8) : ["（変わった値は無い）"])]),
            ], videoPath, Console.Out);
        }

        return 0;
    }

    private static int AttackLabCommand(Options o)
    {
        var combos = o.List("combos", ["1", "2", "3", "4", "5", "6", "1b", "2b", "3b", "4b", "1-2", "1-2-3", "2-3", "3-2", "1-1-2", "6-3", "6-3-2", "3-4", "5-2"]);
        var telegraphs = o.List("telegraphs", ["0", "0.0839", "0.1678", "0.2518", "0.3357"]).Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToList();
        var logPath = o.Get("log");
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + "\n");
            }
        }

        var ranges = o.List("ranges", ["0.9", "1.05", "1.2"]).Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToList();
        // --legacytrunk true: PhysicsVersion 67 の胴のひねり（回旋筋のトルク 28.2 N·m・先行なし）で測る反事実（変更前後の比べ用。試合には使わない）。
        var tuning = o.Get("legacytrunk") is { } legacy && bool.Parse(legacy) ? global::MiniRing.FighterTuning.Default with { TrunkRotatorTorque = 28.2f, TrunkTwistFeedForward = 0f } : MiniRing.Arena.TuningOverride.Parse(o.Get("tune"));
        new AttackLab(o.Int("bouts", 3, min: 1), o.Float("seconds", 33.57f, min: 1f), o.Int("seed", 1), Log, tuning: tuning).Run(combos, telegraphs, ranges);
        return 0;
    }

    private static int ComboLabCommand(Options o)
    {
        // 体の動かし方の組: 名前=BodyLead/Hikite/PunchDrive（例 off=0/0/0;on=0.04/1/0.5）。既定は今まで（off）と教科書の値（style）。
        var style = LoadStyle(o.Get("style") ?? "champion");
        var variants = (o.Get("variants") ?? "off=0/0/0;style").Split(';', StringSplitOptions.RemoveEmptyEntries).Select(v =>
        {
            if (v == "style")
            {
                return new ComboLab.Variant(style.Name, style.BodyLead, style.Hikite, style.PunchDrive);
            }

            var parts = v.Split('=');
            var values = parts[1].Split('/').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            return new ComboLab.Variant(parts[0], values[0], values[1], values[2]);
        }).ToList();
        var logPath = o.Get("out") ?? o.Get("log");
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + "\n");
            }
        }

        new ComboLab(o.Int("bouts", 3, min: 1), o.Float("seconds", 20f, min: 1f), o.Int("seed", 1), Log, o.Float("telegraph", 0f, min: 0f), o.Float("range", 1.05f, min: 0.5f), style)
            .Run(o.List("combos", ["1-2", "1-2-3", "2-3-2", "1-2-5", "3-2-3"]), variants);
        return 0;
    }

    private static int RhythmLabCommand(Options o)
    {
        // 構えのリズムの組: 名前=横/前後/沈み[/速さ[/遅れ]]（腕の長さ・往復/s・周期）。style は教科書の値のまま。
        var style = LoadStyle(o.Get("style") ?? "champion");
        var variants = (o.Get("variants") ?? "off=0/0/0;side=0.15/0/0.03").Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(v => v == "style" ? RhythmLab.Variant.Of(style) : RhythmLab.Variant.Parse(v)).ToList();
        var logPath = o.Get("out");
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + "\n");
            }
        }

        new RhythmLab(o.Int("bouts", 8, min: 1), o.Float("seconds", 60f, min: 1f), o.Int("seed", 1), Log, o.Get("parallel") is null ? null : o.Int("parallel", 4, min: 1))
            .Run(style, variants, o.List("opponents", ["champion", "swarmer", "slugger", "boxer", "outboxer", "counter"]));
        return 0;
    }

    private static int CounterLabCommand(Options o)
    {
        // 守りの本: --style（教科書のスタイルの本。例 champion）か --book（本の JSON）。
        var book = o.Get("style") is { } styleName ? LoadStyle(styleName).Validated().Defenses : LoadBook(o.Get("book"));
        var evasions = o.Get("defense") is { } list && list != "evasions"
            ? list.Split(',').Select(n => Enum.Parse<Defense>(n, ignoreCase: true)).ToList()
            : DefenseBook.Evasions.ToList();
        if (evasions.Any(d => !DefenseBook.Evasions.Contains(d)))
        {
            throw new ArgumentException("counterlab は回避技だけを調べます（ブロックは守り終えてから打ち返す）。");
        }

        var ranges = o.List("ranges", ["1.15", "1.3"]).Select(r => float.Parse(r, CultureInfo.InvariantCulture)).ToList();
        var logPath = o.Get("log");
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + "\n");
            }
        }

        // 候補の返し（--candidates 2,3,3b,6。既定は CounterLab.Candidates の全部）。
        var candidates = o.Get("candidates") is { } given ? given.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList() : null;
        foreach (var c in candidates ?? [])
        {
            _ = Combo.Named(c);
        }

        var lab = new CounterLab(o.Int("bouts", 6, min: 1), o.Float("seconds", 33.57f, min: 1f), o.Int("seed", 1), ranges, Log, bool.Parse(o.Get("combos") ?? "false"), candidates);
        var studied = lab.Run(book, evasions);
        o.WriteOut(System.Text.Json.JsonSerializer.Serialize(studied, IndentedJson));

        return 0;
    }

    private static int Basics(Options o)
    {
        var punch = o.Get("punch") ?? "2";
        _ = Combo.Named(punch);
        var slot = Enum.Parse<Defense>(o.Get("slot") ?? "Duck", ignoreCase: true);
        if (!DefenseBook.Evasions.Contains(slot))
        {
            throw new ArgumentException("basics は回避技を磨きます（ブロックは除く）。");
        }

        var style = LoadStyle(o.Get("style") ?? "swarmer");
        var ranges = o.List("ranges", ["1.0", "1.15"]).Select(r => float.Parse(r, CultureInfo.InvariantCulture)).ToList();
        var guards = o.List("guards", ["0.6", "0.8", "1.0", "1.2", "1.5"]).Select(r => float.Parse(r, CultureInfo.InvariantCulture)).ToList();
        var seed = o.Int("seed", 1);
        var logPath = o.Get("log");
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + "\n");
            }
        }

        var cueList = o.Get("cue") is { } c && c != "none" ? c.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToList() : null;
        var start = o.Get("move") is { } movePath ? LoadMove(movePath) : slot == Defense.Slip ? style.Defenses.Of(Defense.Slip) : style.Defenses.Of(slot);
        var lab = new BasicsLab(punch, slot, o.Int("bouts", 6, min: 1), o.Float("seconds", 33.57f, min: 1f), seed, ranges, Log, cueList, o.Float("telegraph", 0f, min: 0f), o.Float("predict", 0f, min: 0f));
        if (o.Get("cues") is not null)
        {
            var delays = o.List("cues", []).Select(d => float.Parse(d, CultureInfo.InvariantCulture)).ToList();
            var guardHeight = o.Get("guard") is { } gh ? float.Parse(gh, CultureInfo.InvariantCulture) : style.GuardHeight;
            Log($"## 合図の遅れと回避（相手の型 {punch}）\n");
            lab.CueSurvey("外へ外す形", start, guardHeight, delays);
            lab.CueSurvey($"{style.Name} の {slot}", style.Defenses.Of(slot), style.GuardHeight, delays);
            lab.CueSurvey($"{style.Name} の Slip", style.Defenses.Of(Defense.Slip), style.GuardHeight, delays);
            return 0;
        }

        Log($"## 構えの高さ（守らない受け手、相手の型 {punch}）\n");
        lab.GuardSurvey(guards,
            o.List("widths", ["1"]).Select(r => float.Parse(r, CultureInfo.InvariantCulture)).ToList(),
            o.List("reaches", ["1"]).Select(r => float.Parse(r, CultureInfo.InvariantCulture)).ToList());
        if (o.Int("gens", 15, min: 0) == 0)
        {
            return 0; // 構えだけを比べる
        }

        var guard = o.Get("guard") is { } g ? float.Parse(g, CultureInfo.InvariantCulture) : style.GuardHeight;
        Log(string.Create(CultureInfo.InvariantCulture, $"## 出発点（{style.Name} の構え {style.GuardHeight:0.0} と、磨く構え {guard:0.0}）\n"));
        Log(BasicsLab.Header);
        lab.Measure($"{style.Name} の {slot}（今）", style.Defenses.Of(slot), style.GuardHeight, seed);
        lab.Measure($"{style.Name} の Slip（今）", style.Defenses.Of(Defense.Slip), style.GuardHeight, seed);
        lab.Measure("外へ外す形（出発点）", start, guard, seed);
        Log("");
        var tuned = lab.Optimize(start, guard, o.Int("gens", 15, min: 1), o.Int("pop", 8, min: 1));
        Log("## 確認（まだ使っていない種）\n");
        Log(BasicsLab.Header);
        var confirmSeed = seed + 4_000_000;
        lab.Measure($"{style.Name} の {slot}（前）", style.Defenses.Of(slot), style.GuardHeight, confirmSeed);
        lab.Measure("磨いた形（後）", tuned, guard, confirmSeed);
        Log("");
        o.WriteOut(System.Text.Json.JsonSerializer.Serialize(tuned, IndentedJson));

        return 0;
    }

    // 回避の形を体の動きとして測る（頭の沈み・横・前後、腰の沈み、拳と頭の距離）。--set で動きの値を試しに書き換える。
    private static int FormLabCommand(Options o)
    {
        var punch = o.Get("punch") ?? "2";
        _ = Combo.Named(punch);
        var slot = Enum.Parse<Defense>(o.Get("slot") ?? "Slip", ignoreCase: true);
        var style = LoadStyle(o.Get("style") ?? "swarmer");
        var move = FormLab.Apply(o.Get("move") is { } path ? LoadMove(path) : style.Defenses.Of(slot), o.Get("set"));
        // 省略は 0 秒の合図（拳と同時に回避）。none は受け手自身の目と反応。
        float? cue = o.Get("cue") switch { null => 0f, "none" => null, var c => float.Parse(c, CultureInfo.InvariantCulture) };
        var text = FormLab.Run(punch, slot, style, move, cue, o.Int("bouts", 3, min: 1), o.Float("seconds", 33.57f, min: 1f), o.Int("seed", 1));
        Console.WriteLine(text);
        if (o.Get("log") is { } log)
        {
            File.AppendAllText(log, text + "\n");
        }

        return 0;
    }
}
