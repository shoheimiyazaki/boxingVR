using System.Diagnostics;
using System.Globalization;
using MiniRing.Arena;
using MiniRing.Bots;

/// <summary>武器の型・守り・剣士どうしのドリル。</summary>
internal partial class Program
{
    // 武器の扱いの物差し（docs/arena/weapon_handling_*.md）。--style-katana 等は、その武器を握る全員に渡す WeaponStyle の JSON。
    private static int HandleLabCommand(Options o)
    {
        HandleLab.Overlay = o.Get("overlay");
        var matchups = o.Get("pairs") is { } pairs
            ? [.. pairs.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split(':') is { Length: 2 } ab ? new HandleLab.Matchup(ab[0], ab[1]) : throw new ArgumentException($"--pairs は a:b,c:d の形です（{p}）。"))]
            : HandleLab.DefaultMatchups(o.Get("fist") ?? "marcus");
        static MiniRing.Bots.WeaponStyle? Style(string? path) => path is null ? null : MiniRing.Bots.WeaponStyle.FromJson(File.ReadAllText(path));
        var overrides = new HandleLab.Overrides(Style(o.Get("style-katana")), Style(o.Get("style-longsword")), Style(o.Get("style-club")), Staff: Style(o.Get("style-staff")), SwordShield: Style(o.Get("style-swordshield")), Bat: Style(o.Get("style-bat")));
        var bouts = o.Int("bouts", 6, min: 1);
        var seconds = o.Float("seconds", 40f, min: 1f);
        var seed = o.Int("seed", 1);
        var watch = Stopwatch.StartNew();
        var results = HandleLab.Run(matchups, bouts, seconds, seed, Referee(o), o.Int("parallel", 2, min: 1), overrides, Console.Error);
        var text = HandleLab.Report(results, seconds, seed, o.Get("title") ?? "武器の扱いの物差し");
        Console.WriteLine(text);
        Console.Error.WriteLine($"handlelab done in {watch.Elapsed.TotalSeconds:0.0}s");
        o.WriteOut(text);

        return 0;
    }

    // 武器の教科書を練習試合で育てる。--trainee は武器を握る名簿のキャラ（jin・konrad・sean）。採った（または始めの）値は --best（既定 docs/arena/weapon_<id>_best.json）へ。
    private static int SwordPracticeCommand(Options o)
    {
        var who = o.List("who", ["jin", "konrad", "edgar"]).Select(MiniRing.Characters.CharacterRoster.Get).ToList();
        var seeds = o.Seeds([1, 2, 3]).ToList();
        var held = o.List("held-seeds", ["11", "12", "13"]).Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToList();
        var victims = o.List("victims", ["standard"]);
        var heldVictims = o.List("held-victims", ["standard", "heavy"]);
        var parallel = o.Int("parallel", Environment.ProcessorCount, min: 1);
        if (o.Get("video") is { } video)
        {
            // 教科書の型と練習した型（--tunes <id>=<json>,...。無ければ docs/arena/swordpractice_<id>.json）を、同じ種・同じ相手へ 1 振りずつ並べて撮る。
            var tunes = o.List("tunes", []).Select(x => x.Split('=')).ToDictionary(x => x[0], x => x[1]);
            var shots = new List<SwingVideo.Shot>();
            foreach (var character in who)
            {
                var tunePath = tunes.GetValueOrDefault(character.Id) ?? $"docs/arena/swordpractice_{character.Id}.json";
                var trained = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, MiniRing.Motion.FormTune>>(File.ReadAllText(tunePath))!;
                foreach (var form in o.List("forms", [.. trained.Keys]).Where(trained.ContainsKey))
                {
                    shots.Add(SwordPractice.Shot(character, form, MiniRing.Motion.FormTune.Identity, "教科書", seeds[0], o.Get("victim") ?? "standard"));
                    shots.Add(SwordPractice.Shot(character, form, trained[form], "練習後", seeds[0], o.Get("victim") ?? "standard"));
                }
            }

            new SwingVideo(1280, 720, 30, o.Float("slow", 4f, min: 1f)).Make(shots, video, Console.Out);
            return 0;
        }

        var report = new System.Text.StringBuilder();
        report.AppendLine(string.Create(CultureInfo.InvariantCulture, $"# 剣の型の練習（swordpractice、physics {MiniRing.Fighter.PhysicsVersion}）"));
        report.AppendLine();
        foreach (var character in who)
        {
            if (o.Get("baseline") == "yes")
            {
                report.AppendLine(SwordPractice.Baseline(character, seeds, victims, parallel, Console.Out));
                continue;
            }

            var forms = o.List("forms", [.. MiniRing.Bots.FormSwordsman.Forms(character.Weapon!.Value).Select(f => f.Name)]);
            var adopted = new Dictionary<string, MiniRing.Motion.FormTune>();
            foreach (var form in forms)
            {
                var (tune, text) = SwordPractice.Train(character, form, o.Int("gens", 10, min: 1), o.Int("lambda", 4, min: 1), o.Float("sigma", 0.4f, min: 0.01f), o.Int("seed", 1),
                    seeds, victims, held, heldVictims, parallel, Console.Out);
                report.AppendLine(text);
                if (tune is not null)
                {
                    adopted[form] = tune;
                }
            }

            if (adopted.Count > 0)
            {
                // 採った差分は JSON で出すだけ（名簿のファイルへ写すのは人かエージェントが確かめてから: education.weaponBot.Forms）。
                var json = o.Get("write") ?? $"docs/arena/swordpractice_{character.Id}.json";
                File.WriteAllText(json, System.Text.Json.JsonSerializer.Serialize(adopted, IndentedJson));
                report.AppendLine(string.Create(CultureInfo.InvariantCulture, $"採った差分（{string.Join(", ", adopted.Keys)}）を {json} へ書いた。"));
                report.AppendLine();
            }
        }

        Console.WriteLine(report);
        o.WriteOut(report.ToString());

        return 0;
    }

    private static int HandleSparCommand(Options o)
    {
        var trainee = o.Get("trainee") ?? throw new ArgumentException("--trainee jin|konrad|sean を指定してください。");
        var character = MiniRing.Characters.CharacterRoster.Get(trainee);
        var start = o.Get("start") is { } from ? MiniRing.Bots.WeaponStyle.FromJson(File.ReadAllText(from)) : character.WeaponStyle ?? throw new ArgumentException($"{trainee} は武器のボットを持ちません。");
        var (best, report) = HandleSpar.Run(trainee, start, o.List("opponents", ["konrad", "sean", "jin", "marcus"]).Where(x => x != trainee).ToList(),
            o.List("held-out", ["dmitri", "albert", "vikram", "gaston"]), o.Int("gens", 4, min: 1), o.Int("lambda", 4, min: 1), o.Int("bouts", 2, min: 2), o.Float("seconds", 30f, min: 1f),
            o.Int("seed", 1), Referee(o), o.Int("parallel", 2, min: 1), Console.Out);
        Console.WriteLine(report);
        File.WriteAllText(o.Get("best") ?? $"docs/arena/weapon_{trainee}_best.json", best.ToJson());
        o.WriteOut(report);

        return 0;
    }

    private static int SwingLabCommand(Options o)
    {
        if (o.Get("video") is { } video)
        {
            // 研究の出発点の振りと、見つけた振り（--best の JSON）を動画に。
            var found = SwingLab.Load(o.Get("best") ?? "docs/arena/club_swings.json");
            var list = found.Select(f => ($"{SwingLab.Name(f.Swing.Family)} — 出発点", MiniRing.Weapons.WeaponSwing.Default(f.Swing.Family), 1.070f))
                .Concat(found.Select(f => ($"{SwingLab.Name(f.Swing.Family)} — 研究で見つけた振り", f.Swing, f.Range))).ToList();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(video))!);
            new SwingVideo(o.Int("width", 1280, min: 160), o.Int("height", 720, min: 90), o.Int("fps", 30, min: 10), o.Float("slow", 4f, min: 1f)).Make(list, video, Console.Out);
            return 0;
        }

        var lab = new SwingLab(o.Int("gens", 10, min: 1), o.Int("lambda", 8, min: 1), o.Int("seed", 1));
        var bat = (o.Get("families") ?? "").Contains("bat", StringComparison.OrdinalIgnoreCase);
        var best = o.Get("best") ?? (bat ? "docs/arena/bat_swings.json" : "docs/arena/club_swings.json");
        if (o.Get("fight") == "only")
        {
            Console.WriteLine(lab.FightOnly(best, Console.Out, o.Int("bouts", 6, min: 1), o.Float("seconds", 60f, min: 1f)));
            return 0;
        }

        // --families bat / chop,side,thrust（既定: 片手の 3 型）。片手と両手は握り方が違うので、同じ研究（同じボット）には混ぜない。
        var families = (o.Get("families") ?? "chop,side,thrust").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(f => Enum.Parse<MiniRing.Weapons.SwingFamily>(f, ignoreCase: true)).ToList();
        if (families.Select(f => f == MiniRing.Weapons.SwingFamily.Bat).Distinct().Count() > 1)
        {
            throw new ArgumentException("片手の型と両手の型（bat）は同じ研究に混ぜられません。");
        }

        var report = lab.Run(best, Console.Out, o.Int("bouts", 6, min: 1), o.Float("seconds", 60f, min: 1f), families);
        Console.WriteLine(report);
        o.WriteOut(report);

        return 0;
    }

    private static int VersusCommand(Options o)
    {
        ApplySimplify(o);
        MiniRing.BoxingGame.DefaultMaxContactPasses = o.Int("passes", MiniRing.BoxingGame.DefaultMaxContactPasses, min: 1);
        SwordLibraryLab.Pacing = o.Get("pacing") == "on" ? new MiniRing.Motion.SwingPacing(o.Float("slack", 0.25f, min: 0.01f), o.Float("angle", 0.6f, min: 0.01f)) : null;
        SwordLibraryLab.Clearance = o.Get("clearance") == "on" ? new MiniRing.Motion.SelfClearance(o.Float("margin", MiniRing.Motion.SelfClearance.Adopted.Margin, min: 0f), MiniRing.Motion.SelfClearance.Adopted.FromGrip, o.Float("tilt", MiniRing.Motion.SelfClearance.Adopted.MaxTilt, min: 0f)) : null;
        // 武器ごとの練習試合（拳・棍棒・バット・日本刀・ロングソードの総当たり）。
        // --defense: off・legacy（はじめの守り）・step（足と頭で外す）・parry（受け流し＋足と頭）。既定は守りのドリルで選んだもの。
        var defense = o.Get("defense") switch
        {
            "off" => MiniRing.Bots.SwordDefense.None,
            "legacy" => new MiniRing.Bots.SwordDefense(),
            "step" => new MiniRing.Bots.SwordDefense(Mode: MiniRing.Bots.DefenseMode.Step),
            "parry" => MiniRing.Bots.SwordDefense.Parrying,
            null => DefenseDefaults.Value,
            var other => throw new ArgumentException($"--defense は off・legacy・step・parry のどれか（{other}）。"),
        };
        // --hitaway: off（打って離れない）・default（始めの値）・JSON のパス（awaylab で育てた値）。既定は育てた値があればそれ。
        var hitAway = (o.Get("hitaway") ?? (File.Exists("docs/arena/hit_and_away.json") ? "docs/arena/hit_and_away.json" : "default")) switch
        {
            "off" => null,
            "default" => new MiniRing.Bots.HitAndAway(),
            var file => AwayLab.Load(file),
        };
        var contenders = VersusLab.Contenders("docs/arena/sword_library.json", "docs/arena/club_swings.json", "docs/arena/bat_swings.json", defense, hitAway, AimDefaults.Tuning);
        if (o.Get("video") is { } video)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(video))!);
            var red = contenders.Single(c => c.Name == (o.Get("red") ?? "拳"));
            var blue = contenders.Single(c => c.Name == (o.Get("blue") ?? "日本刀"));
            new SparVideo(1280, 720, 30).MakeVersus(red, blue, o.Int("seed", 1), o.Float("seconds", 30f, min: 1f), video, Console.Out);
            return 0;
        }

        var report = VersusLab.Run(contenders, o.Int("bouts", 4, min: 2), o.Float("seconds", 30f, min: 1f), o.Int("seed", 1), Console.Out);
        Console.WriteLine(report);
        o.WriteOut(report);

        return 0;
    }

    private static int GuardLabCommand(Options o)
    {
        // 守りのドリル: 日本刀の受け手へ、いろいろな武器の打ち手が 1 本ずつ打ち込み、守り方ごとに失ったものを比べる。
        // --only 名前の一部（打ち手を絞る）、--variants 0,4,7（守り方を番号で選ぶ）。
        // --defender swordshield: 受け手を片手剣と盾にする（--variants は GuardLab.ShieldVariants の番号）。
        GuardLab.Shielded = o.Get("defender") == "swordshield";
        // --ledger <フォルダ>: 打ち手ごと・種ごとに守りの台帳（docs/WEAPON_DEFENSE.md §31）を書く。
        GuardLab.LedgerDir = o.Get("ledger");
        WeaponExcitementLab.CommandLine = "guardlab " + string.Join(' ', Environment.GetCommandLineArgs().SkipWhile(a => a != "guardlab").Skip(1));
        // --defender longsword / katana-onehand / longsword-onehand: 受け手の武器と持ち方（既定は日本刀の両手）。
        var defenderName = o.Get("defender") ?? "";
        GuardLab.DefenderWeapon = defenderName.StartsWith("longsword", StringComparison.Ordinal) ? MiniRing.Weapons.WeaponKind.Longsword : MiniRing.Weapons.WeaponKind.Katana;
        GuardLab.DefenderOneHand = defenderName.EndsWith("-onehand", StringComparison.Ordinal);
        var library = SwordLibraryLab.Load("docs/arena/sword_library.json");
        var attacks = o.Get("forms") == "yes"
            ? GuardLab.DirectionalAttacks(SwingLab.Load("docs/arena/club_swings.json"))
            : GuardLab.Attacks(library, SwingLab.Load("docs/arena/club_swings.json"), SwingLab.Load("docs/arena/bat_swings.json"));
        if (o.Get("techniques") is { } names)
        {
            var selected = names.Split(',', StringSplitOptions.RemoveEmptyEntries);
            foreach (var name in selected)
            {
                if (!attacks.Any(a => a.Technique == name))
                {
                    throw new ArgumentException($"技がありません: {name}（--forms yes と型の技名を指定）。");
                }
            }

            attacks = [.. attacks.Where(a => selected.Contains(a.Technique, StringComparer.Ordinal))];
        }
        if (o.Get("only") is { } only)
        {
            attacks = [.. attacks.Where(a => only.Split(',').Any(x => a.Name.Contains(x, StringComparison.Ordinal)))];
        }

        // --compare cycle2: 2 周目の比較表（GuardLab.Cycle2。--variants はその番号）。
        var pool = o.Get("compare") == "cycle6" ? GuardLab.Cycle6 : o.Get("compare") == "cycle5" ? GuardLab.Cycle5 : o.Get("compare") == "cycle4margin" ? GuardLab.Cycle4Margin : o.Get("compare") == "cycle4" ? GuardLab.Cycle4 : o.Get("compare") == "cycle3" ? GuardLab.Cycle3 : o.Get("compare") == "cycle2" ? GuardLab.Cycle2 : GuardLab.Shielded ? GuardLab.ShieldVariants : GuardLab.Variants;
        var variants = o.Get("variants") is { } picked
            ? [.. picked.Split(',').Select(s => pool[int.Parse(s, System.Globalization.CultureInfo.InvariantCulture)])]
            : o.Get("compare") == "yes" ? GuardLab.Comparison : pool;
        if (attacks.Count == 0 || variants.Count == 0)
        {
            throw new ArgumentException("打ち手と守り方を 1 つ以上選んでください。");
        }
        // --try "Parry:lead:deflect:forte;ParryAndStep:..."（受け流しの値を試す。値は腕の長さ・rad・刀の割合）。
        if (o.Get("try") is { } tries)
        {
            variants = [.. variants, .. tries.Split(';').Select(t =>
            {
                var x = t.Split(':');
                if (x.Length < 4)
                {
                    throw new ArgumentException($"--try の 1 つは Mode:lead:deflect:forte[:drive[:horizon[:bind[:flat]]]]（{t}）。");
                }

                float F(int i) => float.Parse(x[i], System.Globalization.CultureInfo.InvariantCulture);
                return new GuardLab.Variant(t,
                    new MiniRing.Bots.SwordDefense(Counter: false, Mode: Enum.Parse<MiniRing.Bots.DefenseMode>(x[0]), Lead: F(1), Deflect: F(2), Forte: F(3), Drive: x.Length > 4 ? F(4) : 0f, Horizon: x.Length > 5 ? F(5) : 0.25f, Bind: x.Length > 6 ? F(6) : 1f, Flat: x.Length > 7 && x[7] == "flat"));
            })];
        }

        if (o.Get("video") is { } video)
        {
            // 動画: 選んだ打ち手を、選んだ守り方（最後の 1 つ。--try があればそれ）で続けて撮る。
            new SparVideo(1280, 720, 30).MakeGuard(library, attacks, variants[^1], o.Int("seed", 1), o.Float("seconds", 7.553f), video, Console.Out);
            return 0;
        }

        var report = GuardLab.Run(library, attacks, variants, o.Int("seeds", 2), o.Float("seconds", 7.553f), Console.Out, out _, o.Int("seed", 1), o.Int("parallel", 2, min: 1));
        Console.WriteLine(report);
        o.WriteOut("# 守りのドリル（guardlab）\n\n" + report);

        return 0;
    }

    private static int AimLabCommand(Options o)
    {
        // 狙いのドリル: 技 × 狙う部位 × 的の構えで、狙った部位を打てるかを測り、狙いの付け方を選んで、技ごとの打てた割合を一覧へ書く。
        var library = o.Get("library") ?? "docs/arena/sword_library.json";
        // --maxshift 0.6,1,1.4: 前の回で選んだ付け方（aim_tuning.json）のまま、ずらせる上限だけを変えて比べる。
        List<MiniRing.Motion.AimTuning> candidates = o.Get("maxshift") is { } shifts
            ? [.. shifts.Split(',').Select(s => AimDefaults.Tuning with { MaxShift = float.Parse(s, System.Globalization.CultureInfo.InvariantCulture) })]
            : o.Get("quick") == "yes"
            ? [new()]
            : [.. from gain in AimGrid.Gains from lead in AimGrid.Leads from forward in AimGrid.Forwards
                  select new MiniRing.Motion.AimTuning(gain, lead, 0.6f, forward)];
        var input = o.Get("forms") == "yes" ? SwordFormLab.Library() : SwordLibraryLab.Load(library);
        if (o.Get("only") is { } only)
        {
            var names = only.Split(',').ToHashSet(StringComparer.Ordinal);
            input = input with { Techniques = [.. input.Techniques.Where(t => names.Contains(t.Name))] };
            if (input.Techniques.Count == 0) { throw new ArgumentException("指定された型がありません。"); }
        }
        var report = AimLab.Run(input, candidates, o.Get("library-out") ?? library, o.Get("tuning-out") ?? "docs/arena/aim_tuning.json", Console.Out);
        Console.WriteLine(report);
        o.WriteOut(report);

        return 0;
    }

    private static int GuardSparCommand(Options o)
    {
        // 守りを練習試合で育てる: 育てる剣士（既定は日本刀）の守りの値を変えながら相手たちと戦わせ、最後にロングソードでも比べ直す。
        const string Library = "docs/arena/sword_library.json";
        IReadOnlyList<Contender> With(MiniRing.Bots.SwordDefense d) =>
            VersusLab.Contenders(Library, "docs/arena/club_swings.json", "docs/arena/bat_swings.json", d, HitAwayDefaults.Value, AimDefaults.Tuning);
        var traineeName = o.Get("trainee") ?? "日本刀";
        if (traineeName is not ("日本刀" or "ロングソード"))
        {
            throw new ArgumentException($"--trainee は剣士（日本刀・ロングソード）だけ（守りの値は剣士だけが使う）: {traineeName}");
        }

        var checkName = traineeName == "日本刀" ? "ロングソード" : "日本刀";
        var opponents = With(DefenseDefaults.Value).Where(c => o.List("opponents", ["日本刀", "ロングソード", "バット", "棍棒", "拳"]).Contains(c.Name)).ToList();
        var start = o.Get("start") is { } from ? GuardSpar.Load(from) : DefenseDefaults.Value;
        var trainer = new MatchTrainer<MiniRing.Bots.SwordDefense>(d => With(d).Single(c => c.Name == traineeName), GuardSpar.Mutate, GuardSpar.Describe);
        var (best, report) = trainer.Run($"守りを練習試合で育てる（{traineeName}）", opponents, start, o.Int("gens", 5, min: 1), o.Int("lambda", 4, min: 1),
            o.Int("bouts", 4, min: 2), o.Float("seconds", 30f, min: 1f), o.Int("seed", 1), Console.Out,
            [(checkName, d => With(d).Single(c => c.Name == checkName))]);
        Console.WriteLine(report);
        GuardSpar.Save(o.Get("best") ?? "docs/arena/sword_defense.json", best);
        o.WriteOut(report);

        return 0;
    }

    private static int AwayLabCommand(Options o)
    {
        // 打って離れる剣士を練習試合で育てる。
        var defense = DefenseDefaults.Value;
        IReadOnlyList<Contender> Contenders(MiniRing.Bots.HitAndAway? h) =>
            VersusLab.Contenders("docs/arena/sword_library.json", "docs/arena/club_swings.json", "docs/arena/bat_swings.json", defense, h, AimDefaults.Tuning);
        var trainee = o.Get("trainee") ?? "日本刀";
        var start = o.Get("start") is { } from ? AwayLab.Load(from) : new MiniRing.Bots.HitAndAway();
        var (best, report) = AwayLab.Run(Contenders, trainee, o.List("opponents", ["日本刀", "ロングソード", "バット", "棍棒", "拳"]), start,
            o.Int("gens", 6, min: 0), o.Int("lambda", 6, min: 1), o.Int("bouts", 2, min: 2), o.Float("seconds", 30f, min: 1f), o.Int("seed", 1), Console.Out);
        Console.WriteLine(report);
        AwayLab.Save(o.Get("best") ?? "docs/arena/hit_and_away.json", best);
        o.WriteOut(report);

        return 0;
    }

    private static int SwordLibCommand(Options o)
    {
        // 両手の剣の技の一覧（モーションキャプチャと型から）を作り、間合いを決め、剣士同士を戦わせる。
        var lab = new SwordLibraryLab(o.Int("seed", 1));
        var best = o.Get("best") ?? "docs/arena/sword_library.json";
        if (o.Get("video") is { } video)
        {
            // 剣士同士の 1 試合（--red / --blue: katana か longsword）。
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(video))!);
            var red = Enum.Parse<MiniRing.Weapons.WeaponKind>(o.Get("red") ?? "Katana", ignoreCase: true);
            var blue = Enum.Parse<MiniRing.Weapons.WeaponKind>(o.Get("blue") ?? "Katana", ignoreCase: true);
            static string Ja(MiniRing.Weapons.WeaponKind k) => k == MiniRing.Weapons.WeaponKind.Katana ? "日本刀" : "ロングソード";
            new SparVideo(1280, 720, 30).MakeBout(SwordLibraryLab.Load(best), red, blue, o.Int("seed", 1), o.Float("seconds", 30f, min: 1f),
                $"剣士同士（赤 {Ja(red)} 対 青 {Ja(blue)}、両手持ち）", video, Console.Out);
            return 0;
        }

        var report = o.Get("fight") == "only"
            ? lab.FightOnly(best, Console.Out, o.Int("bouts", 4, min: 1), o.Float("seconds", 30f, min: 1f))
            : lab.Run(best, Console.Out, o.Int("bouts", 4, min: 1), o.Float("seconds", 30f, min: 1f));
        Console.WriteLine(report);
        o.WriteOut(report);

        return 0;
    }

    private static int SparLabCommand(Options o)
    {
        var best = o.Get("best") ?? "docs/arena/sword_style.json";
        if (o.Get("video") is { } video)
        {
            // 磨いた流儀同士の稽古を 1 試合、ふつうの速さで。
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(video))!);
            var style = SwordSparLab.Load(best);
            new SparVideo(o.Int("width", 1280, min: 160), o.Int("height", 720, min: 90), o.Int("fps", 30, min: 10))
                .Make(style, o.Int("seed", 1), o.Float("seconds", 30f, min: 1f), video, Console.Out);
            return 0;
        }

        var lab = new SwordSparLab(o.Int("gens", 10, min: 1), o.Int("lambda", 6, min: 1), o.Int("bouts", 4, min: 2), o.Float("seconds", 20f, min: 1f), o.Int("seed", 1));
        var report = lab.Run(o.Get("start") ?? "docs/arena/sword_techniques.json", best, Console.Out, o.Int("final-bouts", 6, min: 2), o.Float("final-seconds", 45f, min: 1f));
        Console.WriteLine(report);
        o.WriteOut(report);

        return 0;
    }

    private static int SwordLabCommand(Options o)
    {
        var best = o.Get("best") ?? "docs/arena/sword_techniques.json";
        if (o.Get("video") is { } video)
        {
            // 基本の技と、磨いた技（--best の JSON）を、技ごとに並べて動画に。
            var found = File.Exists(best) ? SwordLab.Load(best) : [];
            var shots = MiniRing.Weapons.SwordTechnique.Basics.SelectMany(b =>
            {
                var list = new List<SwingVideo.Shot> { SwingVideo.Sword($"{b.Title} — 基本", b) };
                if (found.FirstOrDefault(t => t.Name == b.Name) is { } t)
                {
                    list.Add(SwingVideo.Sword($"{b.Title} — 磨いた技", t));
                }

                return list;
            }).ToList();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(video))!);
            new SwingVideo(o.Int("width", 1280, min: 160), o.Int("height", 720, min: 90), o.Int("fps", 30, min: 10), o.Float("slow", 4f, min: 1f)).Make(shots, video, Console.Out);
            return 0;
        }

        var lab = new SwordLab(o.Int("gens", 10, min: 1), o.Int("lambda", 8, min: 1), o.Int("seed", 1));
        if (o.Get("fight") == "only")
        {
            Console.WriteLine(lab.FightOnly(best, Console.Out, o.Int("bouts", 6, min: 1), o.Float("seconds", 60f, min: 1f)));
            return 0;
        }

        var only = o.Get("techniques")?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal);
        if (only is not null && only.Except(MiniRing.Weapons.SwordTechnique.Basics.Select(t => t.Name)).FirstOrDefault() is { } unknown)
        {
            throw new ArgumentException($"知らない技: {unknown}（使えるもの: {string.Join(", ", MiniRing.Weapons.SwordTechnique.Basics.Select(t => t.Name))}）");
        }

        var report = lab.Run(best, Console.Out, o.Int("bouts", 6, min: 1), o.Float("seconds", 60f, min: 1f), only);
        Console.WriteLine(report);
        o.WriteOut(report);

        return 0;
    }

    private static int WeaponLabCommand(Options o)
    {
        var video = (o.Get("video") ?? "on") == "off" ? null : Path.GetFullPath(o.Get("out") ?? "videos/weaponlab.mp4");
        if (video is not null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(video)!);
        }

        var lab = new WeaponLab(o.Int("width", 1280, min: 160), o.Int("height", 720, min: 90), o.Int("fps", 30, min: 10), o.Float("slow", 4f, min: 1f));
        var table = lab.Run(video, Console.Out);
        Console.WriteLine(table);
        if (o.Get("table") is { } path)
        {
            File.WriteAllText(path, table);
        }

        return 0;
    }
}
