using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using MiniRing.Characters;
using MiniRing.Highlights;

namespace MiniRing.Arena;

/// <summary>
/// 武器戦の面白さを測る（docs/EXCITEMENT.md §7）。
/// <c>weaponexcitement --chars jin,konrad,edgar,sean,daichi --bouts 2 --seconds 90 --seed 1 --parallel 3 --out docs/arena/weapon_excitement_日付.md [--events 1] [--only jin:konrad]</c>。
/// 名簿の武器を持つキャラどうしの総当たり（赤青を入れ替えて --bouts 試合）を、決着（最初のダウン・死・ラウンドの終わり）か上限の秒まで回し、
/// 試合ごとの点（技・守り・間合い・緩急・ドラマ・長さ・無謀）と、組ごと・全体の平均を出す。試合は読むだけで変えない。
/// </summary>
internal static class WeaponExcitementLab
{
    public const float StepDt = 1f / 60f;

    /// <summary>診断: 序盤の胸と胸の距離を標準エラーへ出す（<c>--dist 秒</c>）。</summary>
    internal static bool TraceDistance { get; set; }

    /// <summary>構えの目標と実際の握り・刃の向きを、この区間（秒）の 0.1 秒ごとに出す（<c>--trace-stance 4,7</c>）。</summary>
    internal static (float From, float To)? TraceStance { get; set; }

    /// <summary>この試合の動画の出力先（<c>--video a.mp4</c>。1 試合だけ回すとき。同じ試合そのものを撮る）。</summary>
    internal static string? RecordPath { get; set; }

    /// <summary>頭に対する刃の位置（握りと切っ先、体の枠・腕の長さ。構えができているかの判定に使う）。</summary>
    private static (System.Numerics.Vector3 Grip, System.Numerics.Vector3 Tip) BladeFromHead(BoxingGame game, MiniRing.Fighter fighter)
    {
        var held = game.WeaponOf(fighter);
        if (held is null)
        {
            return default;
        }

        var ws = game.World.GetState(held.Body.BodyId);
        var frame = fighter.Frame;
        var reach = fighter.ArmReach;
        var headL = frame.WorldToLocal(fighter.HeadPosition) / reach;
        var grip = frame.WorldToLocal(ws.Position + System.Numerics.Vector3.Transform(MiniRing.Weapons.Weapon.GripOf(held.Kind), ws.Orientation)) / reach;
        var tip = frame.WorldToLocal(ws.Position + System.Numerics.Vector3.Transform(MiniRing.Weapons.Weapon.TipOf(held.Kind), ws.Orientation)) / reach;
        return (grip - headL, tip - headL);
    }

    /// <summary>--trace-stance の間隔 [歩]（既定 12 = 0.05 秒。<c>--trace-every 2</c> で細かく）。</summary>
    internal static int TraceEvery { get; set; } = 12;

    /// <summary>--switch T:名,名…: T 秒から、両者の守り方の真偽の欄（Overhead・Guess・Race・Forecast・Early・Reach）を true にする（同じ試合の途中の瞬間から別の守り方を試す）。</summary>
    internal static (float At, string[] Names)? Switch { get; set; }

    internal static float TraceUntil { get; set; } = 6f;

    /// <summary>守りの台帳（<see cref="MiniRing.Training.DefenseLedger"/>）を書くフォルダ（<c>--ledger dir</c>。試合ごとの <c>赤-青-種.defense.jsonl</c> と集計 <c>summary.md</c>）。</summary>
    internal static string? LedgerDir { get; set; }

    /// <summary>動画の右下に脳の経路（技・受けの枠…）を出さない（<c>--blind 1</c>）。人やエージェントが見た目だけで判断する検証の動画用（docs/WEAPON_DEFENSE.md §32）。</summary>
    internal static bool Blind { get; set; }

    /// <summary>実験: 相手の型と時刻を直接教える選手の id（<c>--oracle jin</c>、docs/WEAPON_DEFENSE.md §36）。型の読みの上限を測るため。</summary>
    private static string? Oracle { get; set; }

    /// <summary>守りだけのドリル: 打たせない選手の id（<c>--passive jin</c>）。相手はふだん通り攻めるので、守りの質だけを多くの打ちで測れる。</summary>
    private static string? PassiveId { get; set; }

    /// <summary>刃の軌道の幾何の記録（<see cref="MiniRing.Training.SwingGeometryLedger"/>）を書く場所（--geom）。</summary>
    internal static string? GeomDir { get; set; }

    internal static int GeomEvery { get; set; } = 1;

    /// <summary>台帳の歩の間隔 [歩]（<c>--ledger-every</c>、既定 1 = 1/60 秒ごと）。</summary>
    internal static int LedgerEvery { get; set; } = 1;

    /// <summary>撮った物の印（コマンド）。動画の左下と台帳の meta に同じ文字を書く。</summary>
    internal static string CommandLine { get; set; } = string.Empty;

    /// <summary>決着を死とラウンドの終わりだけにする（<c>--deathonly 1</c>。ダウンで終えない団体（VFC）の試合の長さで、刃どうしの接触などを数える）。</summary>
    internal static bool DeathOnly { get; set; }

    public sealed record BoutScore(string Red, string Blue, int Seed, WeaponExcitement Score, string EventList, string Winner, int Clashes = 0, MiniRing.Training.DefenseSummary? Defense = null);

    public static int Command(Options o)
    {
        var all = CharacterRoster.All;
        List<FighterCharacter> chars = o.Get("chars") is null ? [.. all.Where(c => c.Weapon is not null)] : [.. o.List("chars", []).Select(CharacterRoster.Get)];
        if (chars.Count < 2)
        {
            throw new ArgumentException("--chars には 2 人以上が必要です。");
        }

        chars = [.. chars.Select(c => WithOverlay(c, o.Get("overlay")))];

        var pairs = new List<(FighterCharacter A, FighterCharacter B)>();
        if (o.Get("only") is { } only)
        {
            var p = only.Split(':');
            pairs.Add((WithOverlay(Named(p[0]), o.Get("overlay")), WithOverlay(Named(p[1]), o.Get("overlay"))));
        }
        else
        {
            for (var i = 0; i < chars.Count; i++)
            {
                for (var j = i + 1; j < chars.Count; j++)
                {
                    pairs.Add((chars[i], chars[j]));
                }
            }
        }

        DeathOnly = o.Int("deathonly", 0) != 0;
        TraceStance = o.List("trace-stance", []) is [var from, var to] ? (float.Parse(from, CultureInfo.InvariantCulture), float.Parse(to, CultureInfo.InvariantCulture)) : null;
        RecordPath = o.Get("video");
        LedgerDir = o.Get("ledger");
        Blind = o.Get("blind") is "1" or "true";
        GeomDir = o.Get("geom");
        Oracle = o.Get("oracle");
        PassiveId = o.Get("passive");
        GeomEvery = o.Int("geom-every", 1, min: 1);
        LedgerEvery = o.Int("ledger-every", 1, min: 1);
        CommandLine = "weaponexcitement " + string.Join(' ', Environment.GetCommandLineArgs().SkipWhile(a => a != "weaponexcitement").Skip(1));
        TraceEvery = o.Int("trace-every", 12, min: 1);
        Switch = o.Get("switch") is { } sw && sw.Split(':') is [var at, var names] ? (float.Parse(at, CultureInfo.InvariantCulture), names.Split(',', StringSplitOptions.RemoveEmptyEntries)) : null;
        TraceDistance = o.Float("dist", 0f) > 0f;
        TraceUntil = o.Float("dist", 0f);
        var bouts = o.Int("bouts", 2, min: 1);
        var seconds = o.Float("seconds", 90f, min: 5f);
        var seed = o.Int("seed", 1);
        var jobs = new List<(FighterCharacter Red, FighterCharacter Blue, int Seed)>();
        foreach (var (a, b) in pairs)
        {
            for (var k = 0; k < bouts; k++)
            {
                jobs.Add(k % 2 == 0 ? (a, b, seed + k) : (b, a, seed + k));
            }
        }

        var results = new BoutScore?[jobs.Count];
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = o.Int("parallel", 2, min: 1) }, i =>
        {
            results[i] = RunBout(jobs[i].Red, jobs[i].Blue, jobs[i].Seed, seconds);
            Console.Error.WriteLine($"{jobs[i].Red.Id} vs {jobs[i].Blue.Id} seed {jobs[i].Seed}: {results[i]!.Score.Score:0.0}");
        });
        var text = Report([.. results.Select(r => r!)], seconds, seed, o.Int("events", 0) != 0);
        Console.WriteLine(text);
        if (o.Get("out") is { } outPath)
        {
            File.WriteAllText(outPath, text);
        }

        if (LedgerDir is { } dir)
        {
            var total = new MiniRing.Training.DefenseSummary();
            foreach (var r in results)
            {
                if (r?.Defense is { } d)
                {
                    total.Merge(d);
                }
            }

            var summary = $"# 守りの台帳（{CommandLine}）\n\n{MiniRing.Training.DefenseLedgerMeta.Versions}\n\n{total.Report()}";
            File.WriteAllText(Path.Combine(dir, "summary.md"), summary);
            Console.WriteLine(summary);
        }

        return 0;
    }

    /// <summary>
    /// 名簿の人。<c>id@武器</c>（<c>daichi@naginata</c>・<c>daichi@jo</c>）なら、その体のまま別の武器（種類の名前か武器カタログの id）を持たせる:
    /// 教育は前の武器のためのものなので外し、武器の教科書のまま。名前（記録のファイル名・表）は書いた通り。
    /// </summary>
    internal static FighterCharacter Named(string name)
    {
        if (name.Split('@') is not [var id, var weapon])
        {
            return Ranking.RankedPool.Find(name) ?? CharacterRoster.Get(name);
        }

        return CharacterRoster.Get(id) with { Id = name, Weapon = CharacterRoster.ParseWeaponName(MiniRing.Weapons.WeaponLibrary.Ids.Contains(weapon) ? MiniRing.Weapons.WeaponLibrary.Prefix + weapon : weapon), Education = CharacterEducation.Empty };
    }

    /// <summary>
    /// <c>--overlay file.json</c>（キャラ id → <c>education.weaponBot</c> と同じ書き方の差分）を、そのキャラの教育へ重ねる（候補の教育を試す比べもの。ファイルは書き換えない）。
    /// 差分の鍵だけが、そのキャラのいまの教育を上書きする。<c>flows</c> は技ファイル（<see cref="MiniRing.Motion.MoveFile"/>、パッケージの moves/*.json と同じ中身）の並びで、同じ名前の型の経路を差し替える。
    /// </summary>
    internal static FighterCharacter WithOverlay(FighterCharacter c, string? path)
    {
        if (path is null || JsonNode.Parse(File.ReadAllText(path)) is not JsonObject all || all[c.Id] is not JsonObject overlay)
        {
            return c;
        }

        if (overlay["flows"] is JsonArray flows)
        {
            var moves = new Dictionary<string, MiniRing.Motion.MoveFile>(c.Moves.Flows);
            foreach (var move in flows.Select(f => MiniRing.Motion.MoveFile.Parse(f!.ToJsonString(), path)))
            {
                moves[move.Id] = move;
            }

            c = c with { Moves = c.Moves with { Flows = moves } };
            overlay.Remove("flows");
        }

        // 武器の入れ替え（教育は残す。名前の @武器 は教育を外す）: 武器の形の候補を、同じ戦い方のまま比べる。
        if (overlay["weapon"] is JsonValue weapon)
        {
            c = c with { Weapon = CharacterRoster.ParseWeaponName(weapon.GetValue<string>()) };
            overlay.Remove("weapon");
        }

        // 体格の入れ替え（測りだけ: 差が体と戦い方のどちらから来るかを切り分ける。教育の案には使わない）。
        if (overlay["build"] is JsonObject build)
        {
            if (build.Count == 0 || build.Select(kv => kv.Key).Any(k => k is not ("height" or "arms" or "legs" or "muscle")))
            {
                throw new ArgumentException($"--overlay の {c.Id}.build に書けるのは height / arms / legs / muscle です: {build.ToJsonString()}");
            }

            float Of(string key, float now) => build[key]?.GetValue<float>() ?? now;
            c = c with { Build = c.Build with { Height = Of("height", c.Build.Height), Arms = Of("arms", c.Build.Arms), Legs = Of("legs", c.Build.Legs), Muscle = Of("muscle", c.Build.Muscle) } };
            overlay.Remove("build");
            if (overlay.Count == 0)
            {
                return c;
            }
        }

        // 節の名前（fighter.json の education と同じ style / weaponBot）で書いた形。ボクサーの値（DefenseRate…）は style へ重ねる。
        if (overlay.ContainsKey("style") || overlay.ContainsKey("weaponBot"))
        {
            if (overlay.Select(kv => kv.Key).FirstOrDefault(k => k is not ("style" or "weaponBot")) is { } stray)
            {
                throw new ArgumentException($"--overlay の {c.Id}: '{stray}' は style / weaponBot と並べて書けません。");
            }

            var style = (JsonObject)c.Education.Style.DeepClone();
            if (overlay["style"] is JsonObject s)
            {
                EducationResolver.Merge(style, s);
            }

            var bot = c.Education.WeaponBot is { } w ? (JsonObject)w.DeepClone() : null;
            if (overlay["weaponBot"] is JsonObject b)
            {
                EducationResolver.Merge(bot ??= [], b);
            }

            return c with { Education = c.Education with { Style = style, WeaponBot = bot } };
        }

        // 節の名前が無い形は武器のボットの値（前からの書き方）。武器を持たないキャラでは何にも効かないので、黙って通さない。
        if (c.Weapon is null)
        {
            throw new ArgumentException($"--overlay の {c.Id} は武器を持たないので、この書き方では何も変わりません。{{\"{c.Id}\":{{\"style\":{{...}}}}}} と書いてください。");
        }

        var merged = c.Education.WeaponBot is { } own ? (JsonObject)own.DeepClone() : [];
        EducationResolver.Merge(merged, overlay); // 入れ子の鍵も深く重ねる（Defense の一部だけ変えられる）

        return c with { Education = c.Education with { WeaponBot = merged } };
    }

    /// <summary>被害者の、頭から見た刃の位置（打たれた時・0.1 秒前・0.3 秒前。握り(右,上,前) 切っ先(右,上,前)）。</summary>
    /// <summary>その歩の脳の状態: 重み（構え）・技（自分の攻めの最中）・守り（読んで受ける最中）・受け（受けの枠を出している）。</summary>
    private static string StateOf(object? control) => (control is MiniRing.Bots.DisarmedFallback d ? d.Armed : control) is MiniRing.Bots.SwordsmanBot b
        ? FormattableString.Invariant($"w{b.RaisedWeightNow:0.00}{(b.Striking ? " 技" : string.Empty)}{(b.Defending ? " 守り" : string.Empty)}{(b.Blocking ? " 受け" : string.Empty)}")
        : "-";

    private static string BladeText(List<(float T, bool Red, System.Numerics.Vector3 Grip, System.Numerics.Vector3 Tip, string State)> history, bool red, float t)
    {
        var sb = new StringBuilder("頭から見た刃");
        foreach (var ago in new[] { 0f, 0.1f, 0.3f })
        {
            var e = history.LastOrDefault(x => x.Red == red && x.T <= t - ago + 1e-4f);
            sb.Append(CultureInfo.InvariantCulture, $" -{ago:0.0}[握り({e.Grip.X:0.00},{e.Grip.Y:0.00},{e.Grip.Z:0.00}) 切っ先({e.Tip.X:0.00},{e.Tip.Y:0.00},{e.Tip.Z:0.00}) {e.State}]");
        }

        return sb.Append(' ').ToString();
    }

    /// <summary>相手の武器の切っ先の、自分の頭から見た位置（体の枠・腕の長さ）と速さ [m/s]（読むだけ）。</summary>
    private static string OpponentTip(BoxingGame game, MiniRing.Fighter fighter, MiniRing.Bots.SwordsmanBot bot)
    {
        var other = ReferenceEquals(fighter, game.Player) ? game.Cpu : game.Player;
        if (game.WeaponOf(other) is not { } held)
        {
            return string.Empty;
        }

        var ws = game.World.GetState(held.Body.BodyId);
        var tip = ws.Position + System.Numerics.Vector3.Transform(MiniRing.Weapons.Weapon.TipOf(held.Kind), ws.Orientation);
        var local = (fighter.Frame.WorldToLocal(tip) - fighter.Frame.WorldToLocal(fighter.HeadPosition)) / fighter.ArmReach;
        var velocity = ws.LinearVelocity + System.Numerics.Vector3.Cross(ws.AngularVelocity, tip - ws.Position);
        return FormattableString.Invariant($"相手の切っ先(頭から {local.X:0.00},{local.Y:0.00},{local.Z:0.00}) 速さ {velocity.Length():0.0} 下向き {-velocity.Y:0.0}");
    }

    private static MiniRing.Bots.SwordDefense SwitchedOn(MiniRing.Bots.SwordDefense d, string[] names)
    {
        foreach (var name in names)
        {
            if (name.Split('=') is [var key, var number] && float.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            {
                d = key switch
                {
                    "Horizon" => d with { Horizon = value },
                    "Closing" => d with { Closing = value },
                    "Lift" => d with { Lift = value },
                    "Margin" => d with { Margin = value },
                    "HandSpeed" => d with { HandSpeed = value },
                    "TurnSpeed" => d with { TurnSpeed = value },
                    "ReactDelay" => d with { ReactDelay = value },
                    _ => throw new ArgumentException($"--switch の欄を知りません: {name}"),
                };
                continue;
            }

            d = name switch
            {
                "Overhead" => d with { Overhead = true },
                "Guess" => d with { Guess = true },
                "Race" => d with { Race = true },
                "Forecast" => d with { Forecast = true },
                "Early" => d with { Early = true },
                "Reach" => d with { Reach = true },
                "Across" => d with { Shape = d.ParryFit with { AcrossCost = 1f, BehindCost = 1f, MaxWrist = 1.5f } },
                _ => throw new ArgumentException($"--switch の欄を知りません: {name}"),
            };
        }

        return d;
    }

    /// <summary>動画の右下: その歩の命令を決めた経路（<see cref="MiniRing.Training.DefenseLedger.PathOf"/>）と技の名前。</summary>
    private static string PathText(object? control)
    {
        var bot = (control is MiniRing.Bots.DisarmedFallback d ? d.Armed : control) as MiniRing.Bots.SwordsmanBot;
        var path = MiniRing.Training.DefenseLedger.PathOf(bot);
        return bot?.Current is { } c ? $"{path} {c.Name}" : path;
    }

    private static string Who(object? control) => (control is MiniRing.Bots.DisarmedFallback d ? d.Armed : control) is MiniRing.Bots.SwordsmanBot b
        ? $"攻め={b.Attacking} 退き={b.Retreating} 隙={b.Openings} 圧={b.Pressures} 出端={b.Debanas} 見た届き={b.SeenReach:0.00}"
        : control?.GetType().Name ?? "-";

    private static string ProbeText(List<(float T, int Side, bool Striking, bool Read, float Guess, float Escape, bool Guard, float Inside)> probe, int side, float t)
    {
        var sb = new System.Text.StringBuilder(" 歩ごと:");
        for (var back = 1.6f; back >= 0f; back -= 0.2f)
        {
            var e = probe.LastOrDefault(p => p.Side == side && p.T <= t - back);
            if (e.T > 0f)
            {
                sb.Append(CultureInfo.InvariantCulture, $" -{back:0.0}[打{(e.Striking ? 1 : 0)}読{(e.Read ? 1 : 0)}見{e.Guess:0.00}出{e.Escape:0.00}内{e.Inside:0.00}{(e.Guard ? "守" : "-")}]");
            }
        }

        return sb.ToString();
    }

    public static BoutScore RunBout(FighterCharacter red, FighterCharacter blue, int seed, float seconds, WeaponExcitementTuning? scoring = null,
        Func<FighterCharacter, FighterCharacter, BoxingCorners>? corners = null)
    {
        var made = corners?.Invoke(red, blue) ?? CharacterBout.For(red, blue, seed);
        using var game = new BoxingGame(seed: seed, corners: made);
        var match = new MatchHighlights(null, seconds);
        var weapons = new WeaponHighlights();
        var steps = (int)MathF.Ceiling(seconds / StepDt);
        var end = seconds;
        var clashes = 0;
        var headHits = new List<(float T, bool VictimRed, float Speed, float Down, string Part, bool Defending, int Blocks, int Index, bool HasBlock, float Miss, float Rise, float AimY, float ActY, string Aim, float Age, float Read, string Timeline)>();
        var raisedSince = new float[2] { -1f, -1f };
        var nearSince = new float[2] { -1f, -1f };
        var defSince = new float[2] { -1f, -1f };
        var raiseDist = new float[2];
        var probe = new List<(float T, int Side, bool Striking, bool Read, float Guess, float Escape, bool Guard, float Inside)>();
        foreach (var c in new[] { game.PlayerControl, game.CpuControl })
        {
            if ((c is MiniRing.Bots.DisarmedFallback d ? d.Armed : c) is MiniRing.Bots.SwordsmanBot pb)
            {
                pb.ProbeReads = true;
            }
        }
        // 実験: 型の読みの上限（--oracle jin）。その選手の守りに、相手の型と時刻を直接教える。
        static MiniRing.Bots.SwordsmanBot? Sword(object? c) => (c is MiniRing.Bots.DisarmedFallback d ? d.Armed : c) as MiniRing.Bots.SwordsmanBot;
        foreach (var (id, me, other) in new[] { (red.Id, Sword(game.PlayerControl), Sword(game.CpuControl)), (blue.Id, Sword(game.CpuControl), Sword(game.PlayerControl)) })
        {
            if (id == PassiveId && me is not null)
            {
                me.Passive = true;
            }

            if (id == Oracle && me is not null && other is not null)
            {
                me.FormOracle = () => other.CueNow;
            }
        }

        var hitIndex = new Dictionary<bool, int>();
        var decided = false;
        var switched = false;
        using var recorder = RecordPath is null ? null : new FrameRecorder(RecordPath, 1280, 720, 30) { Footer = $"{MiniRing.Training.DefenseLedgerMeta.Versions}  |  {FrameRecorder.ShortCommand(CommandLine)}" };
        var ledger = LedgerDir is null ? null : new MiniRing.Training.DefenseLedger(game, LedgerEvery);
        StreamWriter? geomFile = null;
        if (GeomDir is { } gdir)
        {
            Directory.CreateDirectory(gdir);
            geomFile = new StreamWriter(Path.Combine(gdir, MiniRing.Training.SwingGeometryLedger.FileName(red.Id, blue.Id, seed)), false, new UTF8Encoding(false));
        }

        using var geomOut = geomFile;
        var geom = geomFile is null ? null : new MiniRing.Training.SwingGeometryLedger(game, geomFile, GeomEvery);
        geom?.WriteHeader(new Dictionary<string, string> { ["command"] = CommandLine, ["red"] = red.Id, ["blue"] = blue.Id, ["seed"] = seed.ToString(CultureInfo.InvariantCulture), ["versions"] = MiniRing.Training.DefenseLedgerMeta.Versions });
        var bladeHistory = new List<(float T, bool Red, System.Numerics.Vector3 Grip, System.Numerics.Vector3 Tip, string State)>();
        for (var i = 0; i < steps; i++)
        {
            game.Step(default, StepDt);
            var t = (i + 1) * StepDt;
            if (Switch is { } swap && !switched && t >= swap.At)
            {
                switched = true;
                foreach (var c in new[] { game.PlayerControl, game.CpuControl })
                {
                    if ((c is MiniRing.Bots.DisarmedFallback sd ? sd.Armed : c) is MiniRing.Bots.SwordsmanBot sw)
                    {
                        sw.SwapDefense(d => SwitchedOn(d, swap.Names));
                    }
                }
            }

            ledger?.Observe(t);
            geom?.Observe(t);
            recorder?.Frame(game, t, $"{red.Id} vs {blue.Id}  種 {seed}", $"{t:0.00} s", Blind ? string.Empty : $"赤 {PathText(game.PlayerControl)} | 青 {PathText(game.CpuControl)}", (game.Player.HeadPosition + game.Cpu.HeadPosition) * 0.5f);
            if (i % 6 == 0)
            {
                // 頭から見た刃の位置の履歴（40 Hz。決着の打ちの前の 0.5 秒ぶんだけ後で引く）
                var (gr, tr) = BladeFromHead(game, game.Player);
                bladeHistory.Add((t, true, gr, tr, StateOf(game.PlayerControl)));
                (gr, tr) = BladeFromHead(game, game.Cpu);
                bladeHistory.Add((t, false, gr, tr, StateOf(game.CpuControl)));
            }

            match.Observe(game, t, StepDt);
            weapons.Observe(game, t, StepDt);
            clashes += game.PlasmaClashes.Count(c => c.Fresh);
            // 時刻表の材料: 攻め手の武器が受け手の頭より上へ上がっている区間・間合い（胸と胸 2.5 m 以内）の区間・受け手が守っている区間の始まり
            var chestDist = System.Numerics.Vector2.Distance(new(game.Player.ChestPosition.X, game.Player.ChestPosition.Z), new(game.Cpu.ChestPosition.X, game.Cpu.ChestPosition.Z));
            for (var side = 0; side < 2; side++)
            {
                var attacker = side == 0 ? game.Player : game.Cpu;
                var victim = side == 0 ? game.Cpu : game.Player;
                var top = float.NegativeInfinity;
                if (game.WeaponOf(attacker) is { } wp)
                {
                    var ws = game.World.GetState(wp.Body.BodyId);
                    foreach (var endX in MiniRing.Weapons.Weapon.StrikeEndsX(wp.Kind))
                    {
                        top = MathF.Max(top, (ws.Position + System.Numerics.Vector3.Transform(MiniRing.Weapons.Weapon.TipOf(wp.Kind) with { X = endX }, ws.Orientation)).Y);
                    }
                }

                var up = top > victim.HeadPosition.Y;
                if (up && raisedSince[side] < 0f)
                {
                    (raisedSince[side], raiseDist[side]) = (t, chestDist);
                }
                else if (!up)
                {
                    raisedSince[side] = -1f;
                }

                nearSince[side] = chestDist < 2.5f ? (nearSince[side] < 0f ? t : nearSince[side]) : -1f;
                var vc = side == 0 ? game.CpuControl : game.PlayerControl;
                var vb = (vc is MiniRing.Bots.DisarmedFallback vd ? vd.Armed : vc) as MiniRing.Bots.SwordsmanBot;
                if (vb is not null)
                {
                    probe.Add((t, side, vb.Striking, vb.LastRead, vb.LastGuess.Earliest?.Time ?? -1f, vb.LastGuess.Escape, vb.LastGuess.Guard is not null, vb.LastInside));
                }

                defSince[side] = vb?.Defending == true ? (defSince[side] < 0f ? t : defSince[side]) : -1f;
            }

            foreach (var h in game.WeaponHits)
            {
                var victimRed = ReferenceEquals(h.Victim, game.Player);
                if (TraceStance is { } hitWindow && t >= hitWindow.From && t <= hitWindow.To)
                {
                    Console.Error.WriteLine(FormattableString.Invariant($"  t={t:0.000} 当たり 被害者={(victimRed ? red.Id : blue.Id)} 部位={h.Part} 速さ={h.Speed:0.0} m/s 向き下={-(h.Swing.LengthSquared() > 1e-8f ? System.Numerics.Vector3.Normalize(h.Swing).Y : 0f):0.00}"));
                }

                hitIndex[victimRed] = hitIndex.GetValueOrDefault(victimRed) + 1;
                var control = victimRed ? game.PlayerControl : game.CpuControl;
                var bot = (control is MiniRing.Bots.DisarmedFallback dd ? dd.Armed : control) as MiniRing.Bots.SwordsmanBot;
                // 受けの外れ: 被害者の武器（柄頭から切っ先）の線と当たった点の離れ [m]、と、切っ先の高さ − 頭の高さ [m]
                var miss = -1f;
                var aimY = 0f;
                var actY = 0f;
                var rise = 0f;
                if (game.WeaponOf(h.Victim) is { } mine)
                {
                    var ws = game.World.GetState(mine.Body.BodyId);
                    var ends = MiniRing.Weapons.Weapon.StrikeEndsX(mine.Kind);
                    var tip = ws.Position + System.Numerics.Vector3.Transform(MiniRing.Weapons.Weapon.TipOf(mine.Kind) with { X = ends[0] }, ws.Orientation);
                    var back = ws.Position + System.Numerics.Vector3.Transform(MiniRing.Weapons.Weapon.TipOf(mine.Kind) with { X = ends.Count > 1 ? ends[1] : 0f }, ws.Orientation);
                    var ab = tip - back;
                    var u = ab.LengthSquared() > 1e-8f ? Math.Clamp(System.Numerics.Vector3.Dot(h.Point - back, ab) / ab.LengthSquared(), 0f, 1f) : 0f;
                    miss = System.Numerics.Vector3.Distance(h.Point, back + (ab * u));
                    rise = tip.Y - h.Victim.HeadPosition.Y;
                    actY = ab.LengthSquared() > 1e-8f ? System.Numerics.Vector3.Normalize(ab).Y : 0f;
                    aimY = bot?.BlockFrame is { } frame && frame.Blade.LengthSquared() > 1e-8f ? System.Numerics.Vector3.Normalize(frame.Blade).Y : 0f;
                }

                var swing = h.Swing.LengthSquared() > 1e-8f ? System.Numerics.Vector3.Normalize(h.Swing) : default;
                headHits.Add((t, victimRed, h.Speed, -swing.Y, h.Part.ToString(), bot?.Defending ?? false, bot?.Blocks ?? 0, hitIndex[victimRed], bot?.HasBlock ?? false, miss, rise, aimY, actY, bot?.BlockFrame is { } bf ? FormattableString.Invariant($"({bf.Blade.X:0.0},{bf.Blade.Y:0.0},{bf.Blade.Z:0.0}) 手({bf.Right.X:0.00},{bf.Right.Y:0.00},{bf.Right.Z:0.00})") : "-", bot?.BlockAge ?? -1f, bot?.ReadAge ?? -1f, BladeText(bladeHistory, victimRed, t) + FormattableString.Invariant($"上段の構え 重み {bot?.RaisedWeightNow ?? 0f:0.00} 続いた {bot?.RaisedFor ?? -1f:0.00} 最後の発動から {bot?.RaisedAgo ?? -1f:0.00} ") + FormattableString.Invariant($"振りかぶりの上がり {(raisedSince[victimRed ? 1 : 0] < 0f ? -1f : t - raisedSince[victimRed ? 1 : 0]):0.00} 間合い入り {(nearSince[victimRed ? 1 : 0] < 0f ? -1f : t - nearSince[victimRed ? 1 : 0]):0.00} 守り始め {(defSince[victimRed ? 1 : 0] < 0f ? -1f : t - defSince[victimRed ? 1 : 0]):0.00} 上がった時の間合い {raiseDist[victimRed ? 1 : 0]:0.00} 当たった間合い {chestDist:0.00}") + ProbeText(probe, victimRed ? 1 : 0, t)));
            }
            if (TraceStance is { } window && i % TraceEvery == 0 && t >= window.From && t <= window.To)
            {
                foreach (var (who, fighter, control) in new[] { (red.Id, game.Player, game.PlayerControl), (blue.Id, game.Cpu, game.CpuControl) })
                {
                    if ((control is MiniRing.Bots.DisarmedFallback dz ? dz.Armed : control) is MiniRing.Bots.SwordsmanBot sb && game.WeaponOf(fighter) is { } held)
                    {
                        var ws = game.World.GetState(held.Body.BodyId);
                        var grip = ws.Position + System.Numerics.Vector3.Transform(MiniRing.Weapons.Weapon.GripOf(held.Kind), ws.Orientation);
                        var tipW = ws.Position + System.Numerics.Vector3.Transform(MiniRing.Weapons.Weapon.TipOf(held.Kind), ws.Orientation);
                        var frame = fighter.Frame;
                        var reach = fighter.ArmReach;
                        var headL = frame.WorldToLocal(fighter.HeadPosition) / reach;
                        var gripL = frame.WorldToLocal(grip) / reach;
                        var tipL = frame.WorldToLocal(tipW) / reach;
                        var bl = System.Numerics.Vector3.Normalize(tipL - gripL);
                        var tg = sb.GuardTarget;
                        var tb = System.Numerics.Vector3.Normalize(tg.Blade);
                        // 頭に対する刃の位置と向き（体の枠、腕の長さ）: 握りと切っ先の、頭からの相対位置。目標も同じ頭の相対にして比べる。
                        var wantTip = tg.Right + (tb * (tipL - gripL).Length());
                        var gripErr = (gripL - tg.Right).Length();
                        var tipErr = (tipL - wantTip).Length();
                        var angle = MathF.Acos(Math.Clamp(System.Numerics.Vector3.Dot(bl, tb), -1f, 1f)) * 180f / MathF.PI;
                        var gr = gripL - headL;
                        var tr = tipL - headL;
                        var wg = tg.Right - headL;
                        var wt = wantTip - headL;
                        Console.Error.WriteLine(FormattableString.Invariant($"  t={t:0.00} {who,-7} 重み {sb.RaisedWeightNow:0.00} 技 {(sb.Striking ? sb.Current?.Name : "-")} 守り中 {(sb.Defending ? 1 : 0)} 受け {(sb.Blocking ? 1 : 0)} | 頭から見た 握り({gr.X:0.00},{gr.Y:0.00},{gr.Z:0.00}) 切っ先({tr.X:0.00},{tr.Y:0.00},{tr.Z:0.00}) / 目標 握り({wg.X:0.00},{wg.Y:0.00},{wg.Z:0.00}) 切っ先({wt.X:0.00},{wt.Y:0.00},{wt.Z:0.00}) | 握りの差 {gripErr:0.00} 切っ先の差 {tipErr:0.00} 刃の向きの差 {angle:0}° | 読 {(sb.LastRead ? 1 : 0)} 見込み {(sb.LastGuess.Earliest?.Time ?? -1f):0.00} 出る {sb.LastGuess.Escape:0.00} 内 {sb.LastInside:0.00} {OpponentTip(game, fighter, sb)} {(sb.BlockFrame is { } bf ? FormattableString.Invariant($"受けの枠 手({bf.Right.X:0.00},{bf.Right.Y:0.00},{bf.Right.Z:0.00}) 刃({bf.Blade.X:0.00},{bf.Blade.Y:0.00},{bf.Blade.Z:0.00}) 頭から手({bf.Right.X - headL.X:0.00},{bf.Right.Y - headL.Y:0.00},{bf.Right.Z - headL.Z:0.00})") : string.Empty)}"));
                    }
                }
            }

            if (TraceDistance && i % 15 == 0 && t < TraceUntil)
            {
                var d = new System.Numerics.Vector2(game.Player.ChestPosition.X - game.Cpu.ChestPosition.X, game.Player.ChestPosition.Z - game.Cpu.ChestPosition.Z).Length();
                Console.Error.WriteLine(FormattableString.Invariant($"  t={t:0.00} 胸と胸 {d:0.00} m  {Who(game.PlayerControl)} | {Who(game.CpuControl)}"));
            }

            // 決着 = 最初のダウン・死・ラウンドの終わり（数えの後は追い打ちで、勝負はもうついている）
            if (game.Player.IsDead || game.Cpu.IsDead || (!DeathOnly && (game.Player.IsKnockedDown || game.Cpu.IsKnockedDown)) || game.RoundOver)
            {
                end = t;
                decided = true;
                break;
            }
        }

        match.Finish();
        weapons.Finish();
        var score = WeaponExcitement.From(match, weapons, end, decided, null, scoring);
        var list = new StringBuilder();
        foreach (var e in match.Events.Concat(weapons.Events).OrderBy(e => e.Time))
        {
            list.Append(CultureInfo.InvariantCulture, $"{e.Time,6:0.00}s  {e.Kind,-12} {(e.Red ? red.Id : blue.Id),-12} 強さ {e.Intensity:0.00}  {e.Note}\n");
        }

        foreach (var (who, control) in new[] { (red.Id, game.PlayerControl), (blue.Id, game.CpuControl) })
        {
            if (control is not null && (control is MiniRing.Bots.DisarmedFallback d ? d.Armed : control) is not MiniRing.Bots.SwordsmanBot) { list.Append(CultureInfo.InvariantCulture, $"{end,6:0.00}s  型 {who} {control.GetType().Name}\n"); }
            if ((control is MiniRing.Bots.DisarmedFallback d2 ? d2.Armed : control) is MiniRing.Bots.SwordsmanBot guard)
            {
                list.Append(CultureInfo.InvariantCulture, $"{end,6:0.00}s  守り         {who,-12} 受けの試み {guard.Blocks} 外し {guard.Evasions} 上段の構えの発動 {guard.RaisedSeconds:0.00} s / {guard.ActiveSeconds:0.00} s\n");
            }
        }

        // 決着の打ち: 最初のダウン・死の直前 1 秒の、倒れた側が受けた武器の打ち（部位・上からか・守りの状態・その試合で何番目の被弾か）
        var down = game.Player.IsDead || game.Player.IsKnockedDown ? true : game.Cpu.IsDead || game.Cpu.IsKnockedDown ? false : (bool?)null;
        if (down is { } fell)
        {
            var deciding = headHits.Where(h => h.VictimRed == fell && h.T > end - 1f).ToList();
            foreach (var h in deciding)
            {
                list.Append(CultureInfo.InvariantCulture, $"{h.T,6:0.00}s  決着の打ち   {(fell ? red.Id : blue.Id),-12} 部位 {h.Part} 上から {h.Down:0.00} 速さ {h.Speed:0.0} 守り中 {(h.Defending ? 1 : 0)} 受けの試み {h.Blocks} 被弾の番号 {h.Index} 受けの構え {(h.HasBlock ? 1 : 0)} 受けの外れ {h.Miss:0.00} 切っ先の高さ-頭 {h.Rise:0.00} 目標の刃の上向き {h.AimY:0.00} 実際の刃の上向き {h.ActY:0.00} 目標の刃(体の左,上,前){h.Aim} 構えてから {h.Age:0.00} 読んでから {h.Read:0.00} 【{h.Timeline}】\n");
            }

            if (deciding.Count == 0)
            {
                list.Append(CultureInfo.InvariantCulture, $"{end,6:0.00}s  決着の打ち   {(fell ? red.Id : blue.Id),-12} 武器の打ち無し\n");
            }
        }

        var winner = match.Winner > 0 ? red.Id : match.Winner < 0 ? blue.Id : "-";
        MiniRing.Training.DefenseSummary? defense = null;
        if (ledger is not null && LedgerDir is { } dir)
        {
            Directory.CreateDirectory(dir);
            var meta = new Dictionary<string, string>
            {
                ["command"] = CommandLine,
                ["red"] = red.Id,
                ["blue"] = blue.Id,
                ["seed"] = seed.ToString(CultureInfo.InvariantCulture),
                ["seconds"] = seconds.ToString(CultureInfo.InvariantCulture),
                ["end"] = end.ToString("0.000", CultureInfo.InvariantCulture),
                ["checksum"] = game.StateChecksum().ToString("x16", CultureInfo.InvariantCulture),
                ["versions"] = MiniRing.Training.DefenseLedgerMeta.Versions,
                ["video"] = RecordPath ?? string.Empty,
            };
            using (var file = new StreamWriter(Path.Combine(dir, MiniRing.Training.DefenseLedger.FileName(red.Id, blue.Id, seed)), false, new UTF8Encoding(false)))
            {
                ledger.Write(file, meta, [red.Id, blue.Id]);
            }

            defense = MiniRing.Training.DefenseSummary.Of(ledger);
        }

        return new BoutScore(red.Id, blue.Id, seed, score, list.ToString(), winner, clashes, defense);
    }

    public static string Report(IReadOnlyList<BoutScore> all, float seconds, int seed, bool events)
    {
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"# 武器戦の面白さ（上限 {seconds:0} 秒、種 {seed}〜、{all.Count} 試合）\n\n");
        sb.Append("| 赤 | 青 | 種 | 面白さ | 技 | 守り | 間合い | 緩急 | ドラマ | 長さ | 無謀 | 秒 | 決着 | 勝ち |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|\n");
        foreach (var b in all)
        {
            var s = b.Score;
            sb.Append(CultureInfo.InvariantCulture, $"| {b.Red} | {b.Blue} | {b.Seed} | {s.Score:0.0} | {s.Technique:0} | {s.Defense:0} | {s.Rhythm:0} | {s.Pacing:0} | {s.Drama:0} | {s.Length:0.00} | {s.Reckless:0.00} | {s.Seconds:0.0} | {(s.Decided ? "○" : "")} | {b.Winner} |\n");
        }

        float Avg(Func<WeaponExcitement, float> f) => all.Count == 0 ? 0f : all.Average(b => f(b.Score));
        sb.Append(CultureInfo.InvariantCulture, $"\n**平均**: 面白さ {Avg(s => s.Score):0.0}（技 {Avg(s => s.Technique):0}・守り {Avg(s => s.Defense):0}・間合い {Avg(s => s.Rhythm):0}・緩急 {Avg(s => s.Pacing):0}・ドラマ {Avg(s => s.Drama):0}・長さ {Avg(s => s.Length):0.00}・無謀 {Avg(s => s.Reckless):0.00}）、")
            .Append(CultureInfo.InvariantCulture, $"決着 {all.Count(b => b.Score.Decided) * 100f / Math.Max(1, all.Count):0}%、平均 {Avg(s => s.Seconds):0.0} 秒、間合いの中 {Avg(s => s.InShare) * 100f:0}%、往復 {Avg(s => s.CyclesPerMinute):0.0}/分、守りなしの被弾 {all.Sum(b => b.Score.UndefendedHits)}/{all.Sum(b => b.Score.Hits)}、相打ち {all.Sum(b => b.Score.Trades)}\n\n");
        sb.Append(CultureInfo.InvariantCulture, $"刃どうしが新しく触れた（ライトセーバー）: {all.Sum(b => b.Clashes)}、全試合の秒 {all.Sum(b => b.Score.Seconds):0}\n\n").Append("出来事の合計: ").Append(string.Join(" ", WeaponExcitement.TechniqueKinds.Append(HighlightKind.Trade).Select(k => $"{k}={all.Sum(b => b.Score.Counts.GetValueOrDefault(k))}"))).Append("\n\n");
        var perChar = all.SelectMany(b => new[] { (b.Red, b.Score), (b.Blue, b.Score) }).GroupBy(p => p.Item1).OrderByDescending(g => g.Average(p => p.Item2.Score));
        sb.Append("キャラごと（出た試合の平均）: ").Append(string.Join("、", perChar.Select(g => $"{g.Key} {g.Average(p => p.Item2.Score):0.0}"))).Append("\n\n");
        if (events)
        {
            foreach (var b in all)
            {
                sb.Append(CultureInfo.InvariantCulture, $"### {b.Red} vs {b.Blue} 種 {b.Seed}\n\n{b.Score.Line()}\n\n```\n{b.EventList}```\n\n");
            }
        }

        return sb.ToString();
    }
}
