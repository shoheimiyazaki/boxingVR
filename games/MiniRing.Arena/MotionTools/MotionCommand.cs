using System.Diagnostics;
using System.Globalization;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Motion;
using MiniRing.Replay;
using MiniRing.Weapons;

namespace MiniRing.Arena.MotionTools;

/// <summary>
/// motioncard / motionaudit（docs/plans/MOTION_TOOLS_PLAN.md）: 場面を 1 つ回して動きを記録し（<see cref="MotionTrace"/>）、不自然な瞬間を一覧にし
/// （<see cref="MotionAudit"/>）、言葉の説明（<see cref="MotionWords"/>）と自然さの物差しを添えて JSON に書き、tools/motioncard.py で 1 枚の絵にする。
/// 場面は今ある道具の 1 回の試行をそのまま使う（剣は StrikeDrill、蹴りは KickMocap.Doll、鎌は ClawLab.Run、試合・リプレイは BoxingGame）。
/// </summary>
internal static class MotionCommand
{
    private const float Dt = 1f / 240f;

    public static readonly string[] OptionNames =
    [
        "scene", "style", "weapon", "form", "kick", "body", "victim", "rear", "opponent", "aim", "hand", "red", "blue", "red-char", "blue-char",
        "legacy", "gap", "who", "seed", "seconds", "replay", "char", "tune", "from", "to", "hit", "out", "card", "audit-cards", "every", BalanceStage.OptionName,
    ];

    public static int Run(Options o, bool audit)
    {
        ArgumentNullException.ThrowIfNull(o);
        var scene = o.Get("scene") ?? (o.Get("replay") is not null ? "replay" : "jab");
        if (BalanceStage.Layout(o) is not null && scene is not ("jab" or "punch" or "bout"))
        {
            throw new ArgumentException($"--stage balance は jab・bout の場面だけに使えます（{scene} は自分の場を作る）。");
        }

        var seed = o.Int("seed", 1);
        var trace = scene switch
        {
            "jab" or "punch" => Bout(o, seed, punchOnly: true),
            "bout" => Bout(o, seed, punchOnly: false),
            "sword" => Sword(o),
            "kick" => Kick(o, seed),
            "claw" => Claw(o, seed),
            "replay" => Replay(o),
            _ => throw new ArgumentException($"--scene は jab / bout / sword / kick / claw / replay のどれかです（{scene}）。"),
        };

        var findings = MotionAudit.Run(trace);
        var captions = MotionWords.Captions(trace);
        var (from, to) = Window(o, trace, scene);
        var hand = o.Get("hand") ?? (scene is "jab" or "punch" ? "Left" : null);
        var natural = MotionWords.Natural(trace, from, to, hand is null || scene == "claw" ? null : hand.StartsWith('L') || hand.StartsWith('l') ? "handL" : "handR");
        var output = o.Get("out") ?? Path.Combine("media_tmp", "motion", $"{scene}_{trace.Subject}.motion.json");
        if (!output.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            output += ".motion.json";
        }

        var c = CultureInfo.InvariantCulture;
        var fields = MotionHuman.NaturalFields(natural, from, to, (audit ? "motionaudit " : "motioncard ") + string.Join(' ', Environment.GetCommandLineArgs().Skip(1)));
        fields["alignTime"] = AlignTime(trace, from, to, natural.PeakTime).ToString("0.000", c);
        trace.Save(output, findings, captions, fields);
        Console.WriteLine(trace.Summary());
        Console.WriteLine($"version physics {Fighter.PhysicsVersion} logic {BoxerBot.LogicVersion}, seed {trace.Seed}");
        Console.WriteLine(string.Create(c, $"window {from:0.00}-{to:0.00} s"));
        Console.WriteLine(natural.Format());
        Console.WriteLine(MotionAudit.Format(findings));
        Console.WriteLine(output);
        if (audit)
        {
            Console.WriteLine(BodyNextSteps(o, scene, findings, output, from, to));
        }

        if (o.Get("card") is not ("no" or "0" or "off"))
        {
            Card(output, audit ? o.Int("audit-cards", 6, min: 0) : 0);
        }

        return 0;
    }

    /// <summary>
    /// 体の支え・脚に関わる不自然さ（支えの外の重心・足の引っかかり・浮き・関節の隙間・急な加速・滑り）が見つかったら、その原因を力の釣り合いで見る
    /// コマンド（balance、同じ試合の同じ区間）を出す（docs/BALANCE_LEDGER.md §7）。見つからなければ空。
    /// </summary>
    private static string BodyNextSteps(Options o, string scene, IReadOnlyList<MotionFinding> findings, string output, float from, float to)
    {
        // 見ている区間の中の所見だけ（区間の外の所見は、その区間を見るときに案内する）。
        var body = findings.Where(f => f.Kind is "balance" or "snag" or "airborne" or "gap" or "spike" or "slide" && f.To >= from && f.From <= to).ToList();
        if (body.Count == 0)
        {
            return "";
        }

        var c = CultureInfo.InvariantCulture;
        var name = Path.GetFileName(output).Replace(".motion.json", "", StringComparison.OrdinalIgnoreCase);
        var link = DiagnosisLinks.SameMatch(o, scene, "balance", body.Min(f => f.From), body.Max(f => f.To), "media_tmp/balance/" + name);
        var times = string.Join(',', body.OrderByDescending(f => f.To - f.From).Take(4).Select(f => (0.5f * (f.From + f.To)).ToString("0.00", c)).Order());
        return "次に見る: 体の支え・脚の不自然さの原因を力の釣り合いで（誰が体重を持つか・足だけで出せる動きか・関節のモーメント、docs/BALANCE_LEDGER.md）:"
            + Environment.NewLine + "  " + (link is null
                ? "この場面（名簿のキャラの試合・剣・蹴り・鎌）は balance に無い。試合を記録して（recordbout など）両方の道具を --scene replay --replay x.mrrep で、または近い動きを balance --scene stand|walk|push で"
                : link + Environment.NewLine + $"  その瞬間の力の図: py -3 tools/balancecard.py media_tmp/balance/{name}.balance.json --times {times}");
    }

    /// <summary>
    /// 並べ比べでそろえる時刻（docs/plans/MOTION_TOOLS_PLAN.md §A3）: 区間 [<paramref name="from"/>, <paramref name="to"/>] の最初の当たり、
    /// 当たりが無ければ末端の速さの山 <paramref name="peakTime"/>。教科書と練習の後・手本を「当たりの瞬間」で重ねるため。
    /// </summary>
    public static float AlignTime(MotionTrace trace, float from, float to, float peakTime)
    {
        ArgumentNullException.ThrowIfNull(trace);
        return trace.Frames.FirstOrDefault(f => f.Hit is not null && f.Time >= from && f.Time <= to)?.Time ?? peakTime;
    }

    /// <summary>tools/motioncard.py を呼ぶ（Python と matplotlib が要る）。</summary>
    internal static void Card(string json, int auditCards)
    {
        var script = Path.Combine("tools", "motioncard.py");
        if (!File.Exists(script))
        {
            Console.WriteLine($"{script} が見つかりません（リポジトリの根で実行してください）。絵は作りません。");
            return;
        }

        var start = new ProcessStartInfo("py", $"-3 \"{script}\" \"{json}\" --audit-cards {auditCards}") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        using var process = Process.Start(start) ?? throw new IOException("py を起動できません（Python 3 が PATH にありますか）。");
        Console.Write(process.StandardOutput.ReadToEnd());
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new IOException($"motioncard.py が失敗しました: {error}");
        }
    }

    /// <summary>絵と自然さを測る区間: --from/--to、無ければ N 回目の当たり（--hit N、--hand で手を絞る）の前 0.7 s〜後 0.4 s、当たりが無ければ末端の速さの山の前後。</summary>
    private static (float From, float To) Window(Options o, MotionTrace trace, string scene)
    {
        var frames = trace.Frames;
        if (o.Get("from") is not null || o.Get("to") is not null)
        {
            return (o.Float("from", frames[0].Time), o.Float("to", frames[^1].Time));
        }

        var hand = o.Get("hand") ?? (scene is "jab" or "punch" ? "Left" : null);
        var nth = o.Int("hit", 1, min: 1);
        var hits = frames.Where(f => f.Hit is { } h && (hand is null || h.Contains(hand + ":", StringComparison.OrdinalIgnoreCase))).ToList();
        float at;
        if (hits.Count >= nth)
        {
            at = hits[nth - 1].Time;
        }
        else
        {
            var names = new[] { "handL", "handR", "tip", "tipL", "toeL", "toeR" };
            var speeds = names.Select(n => MotionMetrics.Speeds(trace.Series(n), trace.Dt)).ToList();
            var best = Enumerable.Range(0, frames.Count).MaxBy(i => speeds.Max(s => s[i]) * (frames[i].Down ? 0f : 1f));
            at = frames[best].Time;
        }

        return (MathF.Max(frames[0].Time, at - 0.7f), MathF.Min(frames[^1].Time, at + 0.4f));
    }

    private static FighterCharacter? Character(string? id) => id is null ? null
        : id.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || Directory.Exists(id) ? CharacterRoster.LoadFile(id) : CharacterRoster.Get(id);

    /// <summary>
    /// 試合の場面: --scene jab は赤（--style、既定 champion）がその場で構えて立つ相手を打つ。--scene bout は --red/--blue（スタイル）か --red-char/--blue-char
    /// （名簿のキャラ）の試合。記録するのは --who（red / blue、既定 red）。
    /// </summary>
    private static MotionTrace Bout(Options o, int seed, bool punchOnly)
    {
        var seconds = o.Float("seconds", punchOnly ? 6f : 20f, min: 0.5f);
        BoxingCorners corners;
        string label;
        if (punchOnly)
        {
            var style = BotCatalog.Style(o.Get("style") ?? "champion");
            corners = new BoxingCorners("stand", _ => new StandGuard(), s => BotCatalog.Bot(style, s), PlayerBody: style.Build, PlayerFace: style.Face);
            label = $"jab {style.Name} vs stand";
        }
        else
        {
            var redChar = Character(o.Get("red-char"));
            var blueChar = Character(o.Get("blue-char"));
            if (redChar is not null || blueChar is not null)
            {
                var red = redChar is not null ? RosterLeague.ContenderOf(redChar, blueChar?.Id, null) : throw new ArgumentException("--red-char と --blue-char は両方渡してください。");
                var blue = blueChar is not null ? RosterLeague.ContenderOf(blueChar, redChar.Id, null) : throw new ArgumentException("--red-char と --blue-char は両方渡してください。");
                corners = VideoMaker.WithCharacters(VideoMaker.Corners(red, blue, seed, redChar.Wear, blueChar.Wear, redChar.Weapon, blueChar.Weapon, s => blue.Create(s), s => red.Create(s), referee: false), redChar, blueChar);
                label = $"bout {redChar.Id} vs {blueChar.Id}";
            }
            else
            {
                var red = BotCatalog.Style(o.Get("red") ?? "champion");
                corners = BotCatalog.Corners(o.Get("blue") ?? "swarmer") with { RedBotStyle = red };
                corners = corners.StartingAtCorners();
                label = $"bout {red.Name} vs {o.Get("blue") ?? "swarmer"}";
            }
        }

        using var game = new BoxingGame(seed: seed, corners: BalanceStage.Apply(corners, o));
        var asBlue = o.Get("who") == "blue";
        var me = asBlue ? game.Cpu : game.Player;
        var trace = new MotionTrace(label, me == game.Player ? "red" : "blue", seed, me.LegLength, me.ArmReach, o.Int("every", 2, min: 1));
        var steps = (int)MathF.Round(seconds / Dt);
        for (var i = 0; i < steps; i++)
        {
            game.Step(default, Dt);
            trace.Record(game, asBlue ? game.Cpu : game.Player, (i + 1) * Dt); // ラウンドの間で世界ごと作り直すので、毎回いまの体を引く
        }

        return trace;
    }

    /// <summary>剣の型を構えて立つ相手へ 1 回（StrikeDrill と同じ。--weapon katana / longsword / bat、--form 型の名前、既定 katana の kesa）。</summary>
    private static MotionTrace Sword(Options o)
    {
        if (o.Get("char") is { } id)
        {
            return CharacterSword(o, CharacterRoster.Get(id));
        }

        var weapon = Enum.Parse<WeaponKind>(o.Get("weapon") ?? "katana", ignoreCase: true);
        // 刀・ロングソード・片手剣と盾・バットの既定の型はラボの流れる型（flow-…）。--legacy yes で退避した本体の手作りの型（kesa・shomen…）を、
        // その型の構えから撮る（今の型 / 流れる型の並べ比べ）。退避した型の無い武器（棒・こん棒）は既定の型のまま。
        var legacyForms = (o.Get("legacy") is "yes" or "1") ? LegacyForms(weapon) : null;
        var legacy = legacyForms is not null;
        var pool = legacyForms?.Forms ?? FormSwordsman.Forms(weapon);
        var name = o.Get("form") ?? (legacy ? (weapon == WeaponKind.Katana ? "kesa" : pool[0].Name) : pool.Any(f => f.Name == "flow-kesa") ? "flow-kesa" : pool[0].Name);
        // 静止した構えの確かめ: --form hold:x,y,z,方位角,仰角（手の位置 = 体フレームで腕の長さ 1、刀の向き = 方位角（正 = 左）・仰角（正 = 上）[rad]）。
        // 中段から 0.5 秒で取り、3 秒止まる。相手は立っているだけ（攻めない）。
        var motion = name.StartsWith("hold:", StringComparison.Ordinal) ? HoldPose(name["hold:".Length..], weapon)
            : pool.FirstOrDefault(f => f.Name == name)
            ?? throw new ArgumentException($"{weapon} に型 {name} がありません（{string.Join(", ", pool.Select(f => f.Name))}）。");
        float armReach;
        using (var probe = new BoxingGame(SwordStance.Tuning))
        {
            armReach = probe.Player.ArmReach;
        }

        var technique = new MotionTechnique(motion.Name, weapon, motion, 0f);
        technique = technique with { Range = StrikeDrill.ReachOf(technique, armReach) };
        MotionTrace? trace = null;
        StrikeDrill.Run(technique, legacyForms?.Guard ?? FormSwordsman.Guard(weapon), SwordStance.Rate, SwordStance.Tuning, (game, t, _) =>
        {
            trace ??= new MotionTrace($"sword {weapon} {name} vs stand", "red", 1, game.Player.LegLength, game.Player.ArmReach, o.Int("every", 2, min: 1));
            trace.Record(game, game.Player, t);
        });
        return trace!;
    }

    private static SwordMotion HoldPose(string spec, WeaponKind weapon)
    {
        var v = spec.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        if (v.Length != 5)
        {
            throw new ArgumentException("--form hold:x,y,z,方位角,仰角 の 5 つの数が要ります。");
        }

        var guard = FormSwordsman.Guard(weapon);
        var start = new SwordKey(0f, guard.Right, MathF.Atan2(guard.Blade.X, guard.Blade.Z), MathF.Asin(Math.Clamp(guard.Blade.Y, -1f, 1f)));
        var pose = new System.Numerics.Vector3(v[0], v[1], v[2]);
        return SwordForms.FromKeys("hold", [start, new SwordKey(0.5f, pose, v[3], v[4]), new SwordKey(3.5f, pose, v[3], v[4])], SwordForms.KatanaSpacing);
    }

    /// <summary>退避した本体の手作りの型とその構え（<c>FormSwordsman.Legacy…</c>）。退避した型の無い武器は null。</summary>
    private static (IReadOnlyList<SwordMotion> Forms, MotionFrame Guard)? LegacyForms(WeaponKind weapon) => weapon switch
    {
        WeaponKind.Katana => (FormSwordsman.LegacyKatanaForms, FormSwordsman.LegacyKatanaForms[0].Frames[0]),
        WeaponKind.Longsword => (FormSwordsman.LegacyLongswordForms, FormSwordsman.LegacyLongswordGuard),
        WeaponKind.IronSword => (FormSwordsman.LegacySwordShieldForms, SwordShieldForms.Guard()),
        WeaponKind.Bat => (FormSwordsman.LegacyBatForms, BatForms.Guard()),
        _ => null,
    };

    /// <summary>
    /// 名簿のキャラの剣の 1 振り（swordpractice と同じ <see cref="SwordPractice.Swing"/>）: --char の体・武器で、--form の型を --tune textbook（教科書の経路）か
    /// trained（名簿の教育の差分 weaponBot.Forms）で、無防備の --victim（既定 standard）へ。並べ比べ（motioncompare）で教科書と練習の後を同じ種で撮る。
    /// </summary>
    private static MotionTrace CharacterSword(Options o, FighterCharacter who)
    {
        var style = who.WeaponStyle ?? throw new ArgumentException($"{who.Id} は武器のボットを持ちません。");
        var name = o.Get("form") ?? FormSwordsman.Forms(who.Weapon!.Value)[0].Name;
        var tuneName = o.Get("tune") ?? "trained";
        var tune = tuneName switch
        {
            "textbook" => FormTune.Identity,
            "trained" => style.Forms?.GetValueOrDefault(name) ?? FormTune.Identity,
            _ => throw new ArgumentException($"--tune は textbook / trained です（{tuneName}）。"),
        };
        if (tuneName == "trained" && style.Forms?.ContainsKey(name) != true)
        {
            Console.WriteLine($"注意: {who.Id} の教育に型 {name} の差分が無い（trained = 教科書と同じ）。差分のある型: {string.Join(", ", style.Forms?.Keys ?? [])}");
        }

        var seed = o.Int("seed", 1);
        MotionTrace? trace = null;
        SwordPractice.Swing(who, style, SwordPractice.Technique(who, name, tune), seed, SwordPractice.Victim(o.Get("victim") ?? "standard"), (game, t, _) =>
        {
            trace ??= new MotionTrace($"sword {who.Id} {who.Weapon} {name} {tuneName} ({SwordPractice.Describe(tune)}) vs {o.Get("victim") ?? "standard"}", "red", seed,
                game.Player.LegLength, game.Player.ArmReach, o.Int("every", 2, min: 1));
            trace.Record(game, game.Player, t);
        });
        return trace!;
    }

    /// <summary>蹴りを 1 本（KickShin の練習の前の差分 = 教科書。--kick roundhouse / roundhouse_low / roundhouse_high / front、--body・--victim は standard か名簿の id、--rear yes で後ろ足）。</summary>
    private static MotionTrace Kick(Options o, int seed)
    {
        var file = o.Get("kick") ?? "roundhouse_mid";
        var height = KickShin.Heights.FirstOrDefault(h => h.File == file || h.File == file + "_mid" || h.Technique.ToString().Equals(file, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"--kick は {string.Join(" / ", KickShin.Heights.Select(h => h.File))} のどれかです。");
        var tune = KickShin.Baseline(height);
        var spec = KickSpec.Of(height.Technique) with { Tunes = new KickTunes(tune, tune) };
        var rear = o.Get("rear") is not ("no" or "0");
        static BodyBuild Body(string id) => id == "standard" ? BodyBuild.Standard : CharacterRoster.Get(id).Build;
        MotionTrace? trace = null;
        KickMocap.Doll(Body(o.Get("body") ?? "standard"), spec, rear ? Hand.Right : Hand.Left, tune.Standoff, tune.Seconds, seed, (game, _, t) =>
        {
            trace ??= new MotionTrace($"kick {height.File} {(rear ? "rear" : "front")} leg vs stand", "red", seed, game.Player.LegLength, game.Player.ArmReach, o.Int("every", 2, min: 1));
            trace.Record(game, game.Player, t);
        }, victimBody: Body(o.Get("victim") ?? "standard"));
        return trace!;
    }

    /// <summary>ガルヴァの鎌の 1 振り（ClawLab と同じ。--opponent、--aim 0 首 / 1 腕 / 2 胴、--hand left / right）。</summary>
    private static MotionTrace Claw(Options o, int seed)
    {
        var hand = (o.Get("hand") ?? "right").Equals("left", StringComparison.OrdinalIgnoreCase) ? Hand.Left : Hand.Right;
        MotionTrace? trace = null;
        ClawLab.Run(o.Get("opponent") ?? "jin", seed, o.Float("gap", 0.94f), o.Int("aim", 0, min: 0), hand, 0.31f, 1f, afterStep: (game, t) =>
        {
            trace ??= new MotionTrace($"claw galva {hand} aim {o.Int("aim", 0)} vs {o.Get("opponent") ?? "jin"}", "red", seed, game.Player.LegLength, game.Player.ArmReach, o.Int("every", 2, min: 1));
            trace.Record(game, game.Player, t);
        });
        return trace!;
    }

    /// <summary>記録（.mrrep）を今のビルドで再生しながら記録する（--who red / blue、--seconds で途中まで）。</summary>
    private static MotionTrace Replay(Options o)
    {
        var path = o.Get("replay") ?? throw new ArgumentException("--replay <x.mrrep> を渡してください。");
        using var player = new ReplayPlayer(ReplayFile.Read(path));
        var game = player.Game;
        var asBlue = o.Get("who") == "blue";
        var me = asBlue ? game.Cpu : game.Player;
        var trace = new MotionTrace($"replay {Path.GetFileName(path)}", me == game.Player ? "red" : "blue", 0, me.LegLength, me.ArmReach, o.Int("every", 2, min: 1));
        var limit = o.Float("seconds", float.MaxValue, min: 0.1f);
        while (!player.Finished && player.Time < limit)
        {
            player.StepOnce();
            trace.Record(game, asBlue ? game.Cpu : game.Player, player.Time); // ラウンドの間で世界ごと作り直すので、毎回いまの体を引く
        }

        if (player.FirstDivergence is { } step)
        {
            Console.WriteLine($"注意: 記録と今のビルドが {step} 歩目でずれた（別の版で撮った記録）。動きは今のビルドのもの。");
        }

        return trace;
    }
}
