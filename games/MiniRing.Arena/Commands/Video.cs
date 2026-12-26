using System.Globalization;
using MiniRing.Arena;
using MiniRing.Bots;

/// <summary>試合の動画とテレビ中継の台本。</summary>
internal partial class Program
{
    private static int IntentVideo(Options o)
    {
        var script = MiniRing.IntentScript.Load(o.Get("script") ?? "docs/arena/intent_demo.json");
        var standing = o.Get("blue") == "stand"; // 構えて立つだけの的（空振りの連打で疲れ方を見る）
        var blue = standing ? new Contender("stand", _ => new MiniRing.StandGuard()) : Load(o.Get("blue") ?? "champion");
        if (!standing && blue.Create(1) is not BoxerBot)
        {
            throw new ArgumentException("意図操作の動画の相手は記録できるボクシングボットを指定してください。");
        }

        var output = Path.GetFullPath(o.Get("out") ?? "docs/video/gen10_intent.mp4");
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        new VideoMaker(o.Int("width", 1280, min: 160), o.Int("height", 720, min: 90), 30,
            faceCam: MiniRing.FaceCam.Default, speed: 1f, cameraScale: o.Float("camera-scale", 1f, min: 0.3f)) { Venue = VenueOption.Get(o) }
            .Make(Contender.Named("intent"), blue, o.Int("seed", 31), o.Float("seconds", 14f, min: 1f), output, Console.Out, intentScript: script);
        var recording = MiniRing.Replay.ReplayFile.Read(Path.ChangeExtension(output, ".mrrep"));
        var result = MiniRing.Replay.ReplayPlayer.Verify(recording);
        Console.WriteLine($"意図操作の再生: {result.ChecksumsMatched}/{recording.Checksums.Count} チェックサム一致");
        return result.Reproduced ? 0 : 2;
    }

    // --live の設定。--live が無ければ null。--render off とは一緒に使えない。
    private static LiveOptions? LiveOf(Options o, bool render)
    {
        if (o.Get("live") is not { } url)
        {
            if (o.Get("voices") is not null || o.Get("encoder") is not null || o.Get("bitrate") is not null || o.Get("wait") is not null || o.Get("delay") is not null)
            {
                throw new ArgumentException("--voices / --encoder / --bitrate / --wait / --delay は --live と一緒に使います。");
            }

            return null;
        }

        if (!render)
        {
            throw new ArgumentException("--live と --render off は一緒に使えません。");
        }

        var voices = o.Get("voices");
        if (voices is not null && !File.Exists(voices))
        {
            throw new ArgumentException($"--voices の manifest.json がありません: {voices}");
        }

        var encoder = o.Get("encoder") ?? LiveOutput.DefaultEncoder;
        LiveOutput.EncoderArguments(encoder, LiveOutput.DefaultBitrate, 30); // 知らないエンコーダは、ここで（試合を回す前に）はねる
        var target = url == "on" ? LiveOutput.DefaultUrl : url;
        LiveOutput.Format(target); // 形式の分からない出口も、ここではねる
        LiveOutput.ValidateDelay(o.Float("delay", (float)LiveOutput.DefaultDelaySeconds, min: 0f), o.Get("bitrate") ?? LiveOutput.DefaultBitrate); // 緩衝に収まらない遅延は、試合を回す前にはねる
        return new LiveOptions(target, encoder, o.Get("bitrate") ?? LiveOutput.DefaultBitrate, voices is null ? null : Path.GetFullPath(voices),
            o.Float("wait", (float)LiveOutput.DefaultWaitSeconds, min: 1f),
            o.Float("delay", (float)LiveOutput.DefaultDelaySeconds, min: 0f)); // 配信の遅延 [s]: この秒数ぶんのコマを作ってから送り側を始める // 受け手が繋ぐのを待つ上限 [s]。過ぎたら ffmpeg を止めて失敗にする
    }

    private static int Video(Options o)
    {
        TvLocale.Set(o.Get("lang")); // 画面の言葉の言語（既定 ja）。名簿・団体の読み込みより前に決める（locales が本体に重なる）
        if (o.Get("drill") is { } punch)
        {
            return o.Get(BalanceStage.OptionName) is null ? DrillVideo(o, punch) : throw new ArgumentException("--stage は --drill の動画には使えません。");
        }

        // 名簿のキャラクター（--red-char / --blue-char <id>。games/MiniRing/Characters/roster/<id>/fighter.json）: ボットのスタイル・武器・はめる物・体格・顔・表示名をそのキャラクターの値にする。
        var redCharacter = o.Get("red-char") is { } redId ? CharacterArg.Resolve(redId) : null;
        var blueCharacter = o.Get("blue-char") is { } blueId ? CharacterArg.Resolve(blueId) : null;
        if (o.Get("overlay") is { } overlayPath)
        {
            // 教育の差分（weaponexcitement の --overlay と同じ書き方）を、2 人へ重ねて撮る（候補の見た目の確認用）。
            redCharacter = redCharacter is null ? null : MiniRing.Arena.WeaponExcitementLab.WithOverlay(redCharacter, overlayPath);
            blueCharacter = blueCharacter is null ? null : MiniRing.Arena.WeaponExcitementLab.WithOverlay(blueCharacter, overlayPath);
        }

        // 団体の試合なら計量を通す（出られない・階級が違えば止める。IVF はグローブを着ける）。見出しに階級・タイトルマッチを足し、台本の資料に計量と席を足す。
        (redCharacter, blueCharacter, var division) = EnterOrg(o, redCharacter, blueCharacter);
        var hosting = division is null ? OrgOption(o) : OrgOption(o)!.In(division); // 部門の決まり・言葉を重ねた団体
        if (o.Get("standings") is { } standingsPath)
        {
            // 過去の試合を撮るとき、その試合の時点の王座とランキング（見出しの「タイトルマッチ」・比べる表の席・台本の資料）。
            OrgStandings.UseFile(OrgOption(o) ?? throw new ArgumentException("--standings は --org と一緒に渡してください。"), standingsPath);
        }

        var (billing, billingNotes) = division is not null && hosting is { } billedOrg
            ? OrgBouts.Billing(billedOrg, OrgStandings.Of(billedOrg), division, redCharacter!, blueCharacter!)
            : ("", (IReadOnlyList<string>)[]);
        var set = SetOf(o);
        // キャラクターは教科書に教育を重ねた解決済みのスタイル（相手ごとの備えは、もう片方がキャラクターのときだけ効く）。--set はその上にさらに重ねる。
        var red = o.Get("red") == "walk" ? new Contender("walk", _ => new WalkControl()) // ただ歩く（足の運びを見るため。体は --red-char で渡す）
            : o.Get("red") == "dash" ? new Contender("dash", _ => new DashControl()) // 走っては止まる（走る足の運びを見るため）
            : redCharacter is not null ? RosterLeague.ContenderOf(redCharacter, blueCharacter?.Id, set)
            : o.Get("red") == "rush" ? new Contender("rush", _ => new RushControl()) // その場で打ち続ける（疲れ方を見るため。--blue stand と組む）
            : LoadWith(o.Get("red") ?? "champion", set);
        var blue = blueCharacter is not null ? RosterLeague.ContenderOf(blueCharacter, redCharacter?.Id, set)
            : o.Get("blue") == "stand" ? new Contender("stand", _ => new MiniRing.StandGuard()) // 構えて立つだけの的（疲れ方を見るため）
            : LoadWith(o.Get("blue") ?? "jabber", set);
        // 描かずに出来事だけ作る下回し（--render off）と、実時間で描いて流す生配信（--live <url> | on。--voices は実況の声の manifest.json）。
        var render = (o.Get("render") ?? "on") switch
        {
            "on" => true,
            "off" => false,
            _ => throw new ArgumentException("--render は on か off にしてください。"),
        };
        var live = LiveOf(o, render);
        // 生配信の既定の --out は出来事の記録（*.events.json）の置き場所を決めるだけ（映像のファイルは書かない）。
        var output = Path.GetFullPath(o.Get("out") ?? (live is not null ? "videos/live.ts" : $"miniring_{redCharacter?.Id ?? red.Name}_vs_{blueCharacter?.Id ?? blue.Name}.mp4"));
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        var breakName = o.Get("break-sound") ?? MiniRing.Audio.VoxelBreakSound.DefaultStyle.ToString();
        if (!MiniRing.Audio.BreakSoundOption.TryName(breakName, out var breakStyle))
        {
            throw new ArgumentException($"--break-sound '{breakName}' はありません（{string.Join(", ", Enum.GetNames<MiniRing.Audio.BreakStyle>().Select(n => n.ToLowerInvariant()))}）。");
        }

        if (!MiniRing.Audio.HitSoundOption.TryValue(o.Get("hit-sound") ?? "on", out var hitSounds))
        {
            throw new ArgumentException("--hit-sound は on か off にしてください。");
        }

        var faceCam = (o.Get("facecam") ?? "off") switch
        {
            "on" => MiniRing.FaceCam.Default,
            "off" => null,
            _ => throw new ArgumentException("--facecam は on か off にしてください。"),
        };
        var speed = o.Get("speed") is { } speedText
            ? MiniRing.GameSpeed.Parse(speedText) ?? throw new ArgumentException("--speed は 0.5 / 0.75 / 1 のどれかです。")
            : MiniRing.GameSpeed.Standard;
        MiniRing.BoxingGame? played = null;
        // --vitals out.csv: 意識の内訳の時系列（VitalsLog。絵は tools/consciousplot.py）。--vitals-every は書く間隔 [s]。
        using var vitals = o.Get("vitals") is { } vitalsPath ? new VitalsLog(vitalsPath, o.Float("vitals-every", 0.1f, min: 1f / 240f)) : null;
        var tv = (o.Get("tv") ?? "off") switch
        {
            "on" => true,
            "off" => false,
            _ => throw new ArgumentException("--tv は on か off にしてください。"),
        };
        new VideoMaker(o.Int("width", 1280, min: 160), o.Int("height", 720, min: 90), o.Int("fps", 30, min: 10), breakStyle, hitSounds, faceCam, speed, tv,
            tvRounds: o.Int("rounds", MiniRing.MatchRules.Tv.Rounds, min: 1), tvEvent: o.Get("event") ?? TvLocale.T("ファイトナイト", "FIGHT NIGHT"),
            tvBout: string.Join(TvLocale.T("　・　", "  ·  "), new[] { o.Get("bout") ?? "", billing }.Where(s => s.Length > 0)), tvNotes: billingNotes,
            tvBreak: o.Float("break", MiniRing.MatchRules.Tv.BreakSeconds, min: 1f), render: render, live: live,
            tvProgram: o.Get("program") is { } programPath ? TvProgram.FromJson(File.ReadAllText(programPath), TvProgram.RosterName) : null,
            org: hosting, belt: (o.Get("belt") ?? "off") switch { "on" => true, "off" => false, _ => throw new ArgumentException("--belt は on か off にしてください。") },
            ring: BalanceStage.Layout(o) is { } stage ? (o.Get("ring") is null ? stage : throw new ArgumentException("--stage と --ring は一緒に使えません。")) : RingOption(o.Get("ring")),
            rules: PlainRules(o, tv),
            cameraScale: o.Float("camera-scale", 1f, min: 0.3f), focusRed: (o.Get("camera-focus") ?? "both") switch { "both" => false, "red" => true, _ => throw new ArgumentException("--camera-focus は both か red にしてください。") })
            {
                Tuning = TuningOverride.Parse(o.Get("tune")),
                Attire = o.Get("attire"),
                AllCloth = VideoMaker.PbdCloth(o.Get("cloth"), live: o.Get("live") is not null),
                BalanceView = BalanceStage.Layout(o) is not null,
                Venue = VenueOption.Get(o),
                Settle = o.Get("settle") is null ? null : o.Float("settle", 0f, min: 0f), // --settle 0: 殿堂・リーグと同じ試合（助走なし）
                Bare = (o.Get("look") ?? "game") switch { "game" => false, "bare" => true, _ => throw new ArgumentException("--look は game か bare にしてください（bare = 見る AI 向け: 字なし・横から）。") },
            }
            .Make(red, blue, o.Int("seed", 4), o.Float("seconds", 45f, min: 1f), output, Console.Out,
                afterStep: vitals is null ? null : time => vitals.Sample(played!, time), untilKo: (o.Get("until-ko") ?? "no") switch { "yes" => true, "no" => false, _ => throw new ArgumentException("--until-ko は yes か no にしてください。") },
                redWear: o.Get("red-wear") is { } rwear ? MiniRing.Weapons.HandWears.Parse(rwear) : redCharacter?.Wear ?? MiniRing.Weapons.HandWear.Glove,
                blueWear: o.Get("blue-wear") is { } bwear ? MiniRing.Weapons.HandWears.Parse(bwear) : blueCharacter?.Wear ?? MiniRing.Weapons.HandWear.Glove,
                referee: Referee(o),
                redWeapon: o.Get("red-weapon") is { } rw ? Enum.Parse<MiniRing.Weapons.WeaponKind>(rw, ignoreCase: true) : redCharacter?.Weapon,
                blueWeapon: o.Get("blue-weapon") is { } bw ? Enum.Parse<MiniRing.Weapons.WeaponKind>(bw, ignoreCase: true) : blueCharacter?.Weapon,
                redCharacter: redCharacter, blueCharacter: blueCharacter,
                setup: game =>
                {
                    BlindStart(game.Player, o.Get("blind-red"));
                    BlindStart(game.Cpu, o.Get("blind-blue"));
                    game.Player.Concussion = o.Float("daze-red", 0f, min: 0f); // 始めから脳しんとうの残った体（ふらつきを同じ条件で並べる。時間とともに抜ける）
                    game.Cpu.Concussion = o.Float("daze-blue", 0f, min: 0f);
                    played = game;
                });
        if (played is { } finished)
        {
            // 試合の終わりの体: 胴・首・頭がつながりで分かれた破片と、体から外れた部位（docs/VOXEL_DAMAGE.md「つながりで分かれる体」。動画を選ぶため）。
            foreach (var (name, fighter) in new[] { ("red", finished.Player), ("blue", finished.Cpu) })
            {
                var torso = fighter.Voxels?.Fragments.Count(f => f.Kind is MiniRing.BodyPartKind.Chest or MiniRing.BodyPartKind.Abdomen or MiniRing.BodyPartKind.Pelvis or MiniRing.BodyPartKind.Head) ?? 0;
                var off = string.Join(",", fighter.AllParts.Where(id => !fighter.Owns(id)).Select(id => fighter.KindOf(id).ToString()).Distinct());
                Console.WriteLine($"body {name}: torso/head pieces {torso} off [{off}] dead {fighter.DeathCause ?? "-"}");
            }

            Console.WriteLine($"blood: wet area {finished.Spill.WetArea:0.00} m2 cast-offs {finished.Spill.CastOffs} tissue marks {finished.Spill.TissueMarks}");
        }

        return 0;
    }

    // 基本動作のドリルを動画に: 青（攻め手）は 1 つの型だけを打ち、赤（受け手）は 1 つの回避で外す。
    // --move に basics の --out（動きの JSON）、--cue に合図の遅れ（none で受け手自身の目と反応）。
    // --telegraph に攻め手の打つ前の溜め [s]、--predict に受け手の予測の度合い（--cue none と合わせて、読んで避ける様子を見る）、
    // --width-guard / --reach-guard に受け手の構えの開きと出し。
    // --style に受け手のスタイル（その守りの技の動き・返しと構えを使う）、--counters true で回避から打ち返す。
    // --blind-red / --blind-blue: 始めから目を潰しておく（left / right / both。本人の左 = +X）。
    private static void BlindStart(MiniRing.Fighter fighter, string? which)
    {
        switch (which)
        {
            case null or "none":
                return;
            case "left" or "both":
                fighter.Voxels!.DestroyEye(left: true);
                break;
        }

        if (which is "right" or "both")
        {
            fighter.Voxels!.DestroyEye(left: false);
        }
        else if (which is not ("left" or "both"))
        {
            throw new ArgumentException("--blind-red / --blind-blue は none / left / right / both のどれかです。");
        }
    }

    private static int DrillVideo(Options o, string punch)
    {
        var slot = Enum.Parse<Defense>(o.Get("defense") ?? "Duck", ignoreCase: true);
        if (!DefenseBook.Evasions.Contains(slot))
        {
            throw new ArgumentException("ドリルの動画は回避技を見せます（ブロックは除く）。");
        }

        // --style を渡すと、そのスタイルの守りの技（動き・返し）と構えを使う。渡さなければ、外へ外す形（--move で差し替え）。
        var style = o.Get("style") is { } styleName ? LoadStyle(styleName) : null;
        var move = o.Get("move") is { } path ? LoadMove(path) : style?.Defenses.Of(slot) ?? BasicsLab.SlipOutside;
        var book = (style?.Defenses ?? DefenseBook.Default).With(slot, move);
        var range = o.Float("range", DefenseDrill.DefaultRange, min: 0.8f);
        float? cue = o.Get("cue") is { } c && c != "none" ? float.Parse(c, CultureInfo.InvariantCulture) : 0.0671f;
        var attacker = DefenseDrill.PunchAttacker(punch, range, telegraph: o.Float("telegraph", 0f, min: 0f));
        if (o.Get("attacker-style") is { } attackerStyleName)
        {
            // 攻め手の技の表だけを、そのスタイル（champion に磨いた技を重ねた *.style.json など）の物にする。攻め手の構え・単発の型・間合いはドリルのまま。
            attacker = (attacker with { Punches = LoadStyle(attackerStyleName).Punches }).Validated();
        }

        var defender = DefenseDrill.Defender(book, defend: true, range, counters: bool.Parse(o.Get("counters") ?? "false")) with
        {
            Name = style?.Name ?? "slip",
            GuardHeight = o.Float("guard", style?.GuardHeight ?? 0.8f, min: 0f),
            GuardWidth = o.Float("width-guard", style?.GuardWidth ?? 1f, min: 0.2f),
            GuardReach = o.Float("reach-guard", style?.GuardReach ?? 1f, min: 0.3f),
            Prediction = o.Float("predict", 0f, min: 0f),
        };
        defender = (cue is null ? defender : defender with { DefenseRate = 0f }).Validated();
        var attackers = new List<BoxerBot>();
        var defenders = new List<BoxerBot>();
        var cues = cue is { } d ? DefenseDrill.DrillCue.For(punch, attacker, d) : null;
        var red = new Contender(defender.Name, s => Keep(defenders, new BoxerBot(defender, s, slot)));
        var blue = new Contender(attacker.Name, s => Keep(attackers, new BoxerBot(attacker, s)));
        var output = Path.GetFullPath(o.Get("out") ?? $"miniring_drill_{punch}_{slot}.mp4");
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        new VideoMaker(o.Int("width", 1280, min: 160), o.Int("height", 720, min: 90), o.Int("fps", 30, min: 10))
            .Make(red, blue, o.Int("seed", 4), o.Float("seconds", 20f, min: 1f), output, Console.Out,
                t => { if (defenders.Count > 0) { cues?.Update(t, attackers, defenders[^1]); } });
        return 0;

        static BoxerBot Keep(List<BoxerBot> list, BoxerBot bot)
        {
            list.Add(bot);
            return bot;
        }
    }

    // テレビ中継の動画の下見: 動画と同じ試合を描画せずに種ごとに回し、決着とダウンを並べる（--seeds 1,2,3）。
    private static int TvScoutCommand(Options o)
    {
        var speed = o.Get("speed") is { } speedText
            ? MiniRing.GameSpeed.Parse(speedText) ?? throw new ArgumentException("--speed は 0.5 / 0.75 / 1 のどれかです。")
            : MiniRing.GameSpeed.Standard;
        // 名簿のキャラクター（--red-char / --blue-char）は video と同じ決め方（スタイル・武器・はめる物・体格・顔）。
        var redCharacter = o.Get("red-char") is { } redId ? CharacterArg.Resolve(redId) : null;
        var blueCharacter = o.Get("blue-char") is { } blueId ? CharacterArg.Resolve(blueId) : null;
        (redCharacter, blueCharacter, var division) = EnterOrg(o, redCharacter, blueCharacter); // 撮影と同じ計量・はめる物・部門
        var rounds = o.Int("rounds", MiniRing.MatchRules.Tv.Rounds, min: 1);
        var red = redCharacter is not null ? RosterLeague.ContenderOf(redCharacter, blueCharacter?.Id, null) : Load(o.Get("red") ?? "champion");
        var blue = blueCharacter is not null ? RosterLeague.ContenderOf(blueCharacter, redCharacter?.Id, null) : Load(o.Get("blue") ?? "karate");
        var redWear = o.Get("red-wear") is { } rwear ? MiniRing.Weapons.HandWears.Parse(rwear) : redCharacter?.Wear ?? MiniRing.Weapons.HandWear.Glove;
        var blueWear = o.Get("blue-wear") is { } bwear ? MiniRing.Weapons.HandWears.Parse(bwear) : blueCharacter?.Wear ?? MiniRing.Weapons.HandWear.Glove;
        var redWeapon = o.Get("red-weapon") is { } rw ? Enum.Parse<MiniRing.Weapons.WeaponKind>(rw, ignoreCase: true) : redCharacter?.Weapon;
        var blueWeapon = o.Get("blue-weapon") is { } bw ? Enum.Parse<MiniRing.Weapons.WeaponKind>(bw, ignoreCase: true) : blueCharacter?.Weapon;
        Console.WriteLine($"{redCharacter?.Id ?? red.Name}({redWear}{(redWeapon is { } rk ? "+" + MiniRing.Characters.FighterCharacter.WeaponLabel(rk) : "")}) vs {blueCharacter?.Id ?? blue.Name}({blueWear}{(blueWeapon is { } bk ? "+" + MiniRing.Characters.FighterCharacter.WeaponLabel(bk) : "")}), {OrgOption(o)?.Match.Rounds ?? rounds} R");
        var org = OrgOption(o) ?? Organization.Default;
        org = division is null ? org : org.In(division);
        // --hitlog <接頭辞>: 種ごとに、その試合の当たり・骨・切断の年表（hitlog と同じ形）を <接頭辞>_seed<種>.hits.csv / .hits.txt に書く（読むだけ。試合は変えない）。
        var hitlogPrefix = o.Get("hitlog");
        var hitlogs = new Dictionary<int, MiniRing.Diagnostics.HitLog>();
        var cellLogs = new Dictionary<int, System.Text.StringBuilder>();
        var holdLogs = new Dictionary<int, System.Text.StringBuilder>();
        var snapLogs = new Dictionary<int, MiniRing.Diagnostics.SnapLog>();
        var accelLogs = new Dictionary<int, Dictionary<string, List<float>>>();
        var results = TvScout.Run(red, blue, redWear, blueWear, redWeapon, blueWeapon,
            rounds, o.Seeds([1, 2, 3, 4, 5, 6, 7, 8]), speed, o.Int("fps", 30, min: 10),
            redCharacter, blueCharacter, Referee(o), o.Float("break", MiniRing.MatchRules.Tv.BreakSeconds, min: 1f), org,
            hitlogPrefix is null ? null : (Func<int, MiniRing.BoxingGame, Action<float>?>)((seed, game) =>
            {
                var log = new MiniRing.Diagnostics.HitLog(game);
                hitlogs[seed] = log;
                // 武器の折れの年表（折れなかった打撃の限界比も）。観測口は 1 つなので、次の種の試合が始まると前の種の分は止まる（試合は 1 本ずつ順に回る）。
                var snaps = new MiniRing.Diagnostics.SnapLog(game);
                snapLogs[seed] = snaps;
                // 腕の部位ごとの残りセル（肉・骨）を 0.05 秒ごとに残す: 削れたセル数を数字で見る（読むだけ）。
                var cells = new System.Text.StringBuilder("time\tfighter\tpart\tbody\tflesh\tbone\twields\n");
                cellLogs[seed] = cells;
                var next = 0f;
                // 肘の保持力（組織がちぎれずに耐える力）の最初の値と、前腕の加速度の幅（読むだけ）。
                var holdLog = new System.Text.StringBuilder();
                holdLogs[seed] = holdLog;
                var accel = new Dictionary<string, List<float>>();
                accelLogs[seed] = accel;
                var lastVelocity = new Dictionary<string, System.Numerics.Vector3>();
                var lastTime = 0f;
                var wasWielding = new Dictionary<string, bool>();
                var first = true;
                return time =>
                {
                    log.Record(time);
                    snaps.Advance(time);
                    var step = time - lastTime;
                    lastTime = time;
                    foreach (var (who, fighter) in new[] { ("red", game.Player), ("blue", game.Cpu) })
                    {
                        foreach (var hand in new[] { MiniRing.Hand.Left, MiniRing.Hand.Right })
                        {
                            var key = $"{who}.{hand}";
                            // 握っていた武器を放した（折れて捨てた・落とした）瞬間を残す（読むだけ。折れた回数と並べて数える）。
                            var wields = fighter.Wields(hand);
                            if (wasWielding.TryGetValue(key, out var was) && was && !wields)
                            {
                                holdLog.AppendLine(string.Create(CultureInfo.InvariantCulture, $"letgo: {key} t={time:0.00}"));
                            }

                            wasWielding[key] = wields;
                            var forearmId = fighter.ForearmId(hand);
                            var upperId = fighter.UpperArmId(hand);
                            if (first && fighter.Voxels is { } vox)
                            {
                                holdLog.AppendLine(string.Create(CultureInfo.InvariantCulture,
                                    $"{key}: forearm mass {game.World.GetMass(forearmId):0.00} kg, upper {game.World.GetMass(upperId):0.00} kg, elbow hold F0 {vox.JointHold(upperId, forearmId):0} N"));
                            }

                            var v = game.World.GetState(forearmId).LinearVelocity;
                            if (!first && step > 0f && lastVelocity.TryGetValue(key, out var previous))
                            {
                                if (!accel.TryGetValue(key, out var list)) { accel[key] = list = []; }
                                list.Add((v - previous).Length() / step);
                            }

                            lastVelocity[key] = v;
                        }
                    }

                    first = false;
                    if (time < next) { return; }
                    next = time + 0.05f;
                    foreach (var (name, fighter) in new[] { ("red", game.Player), ("blue", game.Cpu) })
                    {
                        if (fighter.Voxels is not { } voxels) { continue; }
                        foreach (var part in voxels.Parts.Where(q => q.Kind is MiniRing.BodyPartKind.UpperArm or MiniRing.BodyPartKind.Forearm))
                        {
                            var grid = part.Body.Grid;
                            int flesh = 0, bone = 0;
                            for (var i = 0; i < grid.CellCount; i++)
                            {
                                var m = grid.MaterialAt(i);
                                if (m == 0) { continue; }
                                if (grid.Palette[m].Tissue == Aigis.Foundation.Voxels.VoxelTissue.Bone) { bone++; } else { flesh++; }
                            }
                            var wield = part.Kind == MiniRing.BodyPartKind.Forearm ? (MiniRing.Hand.Left, MiniRing.Hand.Right) is var hs && ((fighter.ForearmId(hs.Item1) == part.Body.BodyId && fighter.Wields(hs.Item1)) || (fighter.ForearmId(hs.Item2) == part.Body.BodyId && fighter.Wields(hs.Item2))) ? 1 : 0 : -1;
                            cells.Append(string.Create(CultureInfo.InvariantCulture, $"{time:0.000}\t{name}\t{part.Kind}\t{part.Body.BodyId}\t{flesh}\t{bone}\t{wield}\n"));
                        }
                    }
                };
            }));
        foreach (var (seed, text) in holdLogs)
        {
            // 前腕の重心の加速度（歩ごとの速度の差 ÷ 刻み）の幅: 保持力が耐えるべき慣性の力の目安（前腕の質量 × (g + a)）。
            foreach (var (key, list) in accelLogs[seed].OrderBy(k => k.Key))
            {
                list.Sort();
                float At(double q) => list[Math.Min(list.Count - 1, (int)(q * list.Count))];
                text.AppendLine(string.Create(CultureInfo.InvariantCulture, $"{key}: forearm accel [m/s^2] p50 {At(0.5):0} p90 {At(0.9):0} p99 {At(0.99):0} p99.9 {At(0.999):0} max {list[^1]:0} (n={list.Count})"));
            }

            File.WriteAllText($"{hitlogPrefix}_seed{seed}.hold.txt", text.ToString(), System.Text.Encoding.UTF8);
            Console.WriteLine(text.ToString());
        }

        foreach (var (seed, snaps) in snapLogs)
        {
            snaps.Dispose();
            File.WriteAllText($"{hitlogPrefix}_seed{seed}.snaps.tsv", snaps.Tsv(), System.Text.Encoding.UTF8);
        }

        foreach (var (seed, text) in cellLogs)
        {
            File.WriteAllText($"{hitlogPrefix}_seed{seed}.cells.tsv", text.ToString(), System.Text.Encoding.UTF8);
        }
        foreach (var (seed, log) in hitlogs)
        {
            var path = $"{hitlogPrefix}_seed{seed}";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            var all = log.Events;
            File.WriteAllText(path + ".hits.csv", MiniRing.Diagnostics.HitLogReport.Csv(all), System.Text.Encoding.UTF8);
            File.WriteAllText(path + ".hits.txt", MiniRing.Diagnostics.HitLogReport.Summary(all, $"hitlog (tvscout): {redCharacter?.Id ?? red.Name} vs {blueCharacter?.Id ?? blue.Name}, org {org.Id}, 種 {seed}", all), System.Text.Encoding.UTF8);
            Console.WriteLine($"hitlog: {path}.hits.txt / .csv（{all.Count} 行）");
        }

        var roundSeconds = MiniRing.MatchRules.Tv.RoundSeconds;
        Console.WriteLine($"org {org.Id}");
        TvScout.Print(results, rounds, roundSeconds, Console.Out, org.Drama);
        // 最後の 2 行は機械が読む（tools/tvshow/tvshow.ps1 が種を選び、どの版の物理・ボットで選んだかを残す）。
        Console.WriteLine(MiniRing.PhysicsVersions.Label);
        Console.WriteLine($"best seed {TvShowRules.Best(results, rounds, roundSeconds, org.Drama).Seed}");
        return 0;
    }

    // テレビ中継の実況の骨組みの下書き（events.json → script.json）。書き手はこれに解説との掛け合いを足す。
    private static int TvDraftCommand(Options o)
    {
        var events = o.Get("events") ?? throw new ArgumentException("--events <x.events.json> を渡してください。");
        var output = o.Get("out") ?? events.Replace(".events.json", ".draft.json", StringComparison.Ordinal);
        // 中身が同じなら書かない（ファイルの時刻が変わると、司令塔が台本を作り直して声を入れ直してしまう）。
        // テレビ中継の標準は実況と解説の 2 人: 実況の骨組みに、解説の台詞と休みの問いと答え（TvAnalyst）を重ねたものを下書きにする。
        var draft = TvDraft.BuildBroadcast(File.ReadAllText(events), OrgOption(o));
        if (!File.Exists(output) || File.ReadAllText(output) != draft)
        {
            File.WriteAllText(output, draft);
        }

        Console.WriteLine(output);
        return 0;
    }

    // 下書き（骨組み）に書き手の足す台詞（extras.json）を重ねて台本にする。入らなかった台詞を知らせる。
    private static int TvMergeCommand(Options o)
    {
        var draft = o.Get("draft") ?? throw new ArgumentException("--draft <x.draft.json> を渡してください。");
        var extras = o.Get("extras") ?? draft.Replace(".draft.json", ".extras.json", StringComparison.Ordinal);
        var output = o.Get("out") ?? draft.Replace(".draft.json", ".script.json", StringComparison.Ordinal);
        var dropped = new List<string>();
        File.WriteAllText(output, TvDraft.Merge(File.ReadAllText(draft), File.ReadAllText(extras), dropped));
        foreach (var line in dropped)
        {
            Console.WriteLine($"入らなかった台詞: {line}");
        }

        Console.WriteLine(output);
        return 0;
    }

    // テレビ中継の台本の点検（主語・長さ・言わない言葉・言い直し・掛け合い・コール・ずれ）。見つからなければ「OK」、あれば 1 行ずつ。
    private static int TvLintCommand(Options o)
    {
        var script = o.Get("script") ?? throw new ArgumentException("--script <x.script.json> を渡してください。");
        var events = o.Get("events") ?? script.Replace(".script.json", ".events.json", StringComparison.Ordinal);
        var manifest = o.Get("manifest") is { } m && File.Exists(m) ? File.ReadAllText(m) : null;
        var issues = TvLint.Check(File.ReadAllText(script), File.ReadAllText(events), manifest, OrgOption(o));
        foreach (var issue in issues)
        {
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{issue.At,6:0.0}s [{issue.Rule}] {issue.Message}"));
        }

        Console.WriteLine(issues.Count == 0 ? "OK" : $"{issues.Count} issues");
        return 0;
    }

    // テレビ中継の台本を書くための要約（events.json → Markdown）。実況・解説の台本を書く人（エージェント）はこれを読む。
    private static int TvDigestCommand(Options o)
    {
        var events = o.Get("events") ?? throw new ArgumentException("--events <x.events.json> を渡してください。");
        var output = o.Get("out") ?? Path.ChangeExtension(events, null).Replace(".events", "", StringComparison.Ordinal) + ".digest.md";
        File.WriteAllText(output, TvDigest.Build(File.ReadAllText(events), OrgOption(o)));
        Console.WriteLine(output);
        return 0;
    }
}
