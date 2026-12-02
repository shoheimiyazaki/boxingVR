using System.Globalization;
using System.Text;
using MiniRing.Bots;
using MiniRing.Diagnostics;
using MiniRing.Replay;
using MiniRing.Weapons;

namespace MiniRing.Arena.MotionTools;

/// <summary>
/// hitlog（docs/HIT_LOG.md）: 試合を 1 つ回して、全ての打撃・接触（切った・止まった）・骨折・倒れ・死の年表（<see cref="HitLog"/>）を、
/// 物理が出した量（速さ・エネルギー・圧力・力・削れたセルの材質・曲がり・通った力・被害者の脳しんとうとダメージの変化）つきで書く。
/// 「t 秒のこの一撃は何をして、なぜ切れた / 切れなかった / 倒れた」に、調べもののコードを書かずに答えるための道具。読むだけで、試合は変わらない。
/// 場面: bout（ボット同士。<c>balance</c> / <c>motionaudit</c> と同じ試合）・fist・katana（<c>perf</c> と同じ場面）・replay（記録 .mrrep）。
/// </summary>
internal static class HitLogCommand
{
    private const float Dt = 1f / 240f;
    private const float DownLookback = 2.5f;

    public static readonly string[] OptionNames = ["scene", "red", "blue", "who", "seed", "seconds", "from", "to", "replay", "kinds", "out"];

    public static int Run(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        var scene = o.Get("scene") ?? (o.Get("replay") is not null ? "replay" : "bout");
        var seed = o.Int("seed", 1);
        var seconds = o.Float("seconds", scene == "replay" ? float.MaxValue : 20f, min: 0.1f);
        var who = o.Get("who") ?? "both";
        if (who is not ("red" or "blue" or "both"))
        {
            throw new ArgumentException($"--who は red / blue / both のどれかです（{who}）。");
        }

        string label;
        HitLog log;
        float end;
        if (scene == "replay")
        {
            var path = o.Get("replay") ?? throw new ArgumentException("--replay <x.mrrep> を渡してください。");
            using var player = new ReplayPlayer(ReplayFile.Read(path));
            log = new HitLog(player.Game);
            label = $"replay {Path.GetFileName(path)}";
            while (!player.Finished && player.Time < seconds)
            {
                player.StepOnce();
                log.Record(player.Time);
            }

            if (player.FirstDivergence is { } step)
            {
                Console.WriteLine($"注意: 記録と今のビルドが {step} 歩目でずれた（別の版で撮った記録）。年表は今のビルドの動き。");
            }

            end = player.Time;
        }
        else
        {
            (var corners, label) = Corners(o, scene);
            using var game = new BoxingGame(seed: seed, corners: corners);
            log = new HitLog(game);
            var steps = (int)MathF.Round(seconds / Dt);
            for (var i = 0; i < steps; i++)
            {
                game.Step(default, Dt);
                log.Record((i + 1) * Dt);
            }

            end = steps * Dt;
        }

        var events = Filter(log, o, who);
        var output = o.Get("out") ?? Path.Combine("media_tmp", "hitlog", $"{scene}_{who}");
        output = output.EndsWith(".hits", StringComparison.OrdinalIgnoreCase) ? output[..^".hits".Length] : output;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        var command = "hitlog " + string.Join(' ', Environment.GetCommandLineArgs().Skip(1).SkipWhile(a => a != "hitlog").Skip(1));
        var title = $"hitlog: {label}、種 {seed}、{end:0.0} 秒、physics {Fighter.PhysicsVersion} logic {BoxerBot.LogicVersion}\n{command}";
        File.WriteAllText(output + ".hits.csv", Csv(events), Encoding.UTF8);
        var summary = Summary(events, title, log.Events);
        File.WriteAllText(output + ".hits.txt", summary, Encoding.UTF8);
        Console.WriteLine(summary);
        Console.WriteLine($"書いた: {output}.hits.txt / .csv（{events.Count} 行）");
        Console.WriteLine(NextSteps(o, scene, output, events));
        return 0;
    }

    /// <summary>--from / --to / --kinds / --who で絞る（who は被害者か打つ側がその選手の行。倒れ・死・脱落は被害者）。</summary>
    internal static List<HitLogEvent> Filter(HitLog log, Options o, string who)
    {
        var from = o.Float("from", 0f);
        var to = o.Float("to", float.MaxValue);
        var kinds = o.List("kinds", ["hits", "cuts", "bones", "ko"]).Select(k => k.ToLowerInvariant()).ToHashSet();
        // 何も壊さない接触（構えたグローブどうしが触れ続ける・刃が当たって弾かれただけ）は "touches"。既定では入れない（素手の 20 秒で千行を超える）。
        static bool Damaged(HitLogEvent e) => e.RemovedVictim.Length > 0 || e.RemovedTool.Length > 0 || e.Crushed.Length > 0 || e.BentRatio > 0f;
        bool Wanted(HitLogEvent e) => e.Kind switch
        {
            HitLogKind.Hit or HitLogKind.WeaponHit or HitLogKind.SelfWeaponHit => kinds.Contains("hits"),
            HitLogKind.Cut => Damaged(e) ? kinds.Contains("cuts") : kinds.Contains("touches"),
            HitLogKind.Bone or HitLogKind.Sever => kinds.Contains("bones"),
            _ => kinds.Contains("ko"),
        };

        return log.Events.Where(e => e.Time >= from && e.Time <= to && Wanted(e) && (who == "both" || e.Victim == who || e.Attacker == who)).ToList();
    }

    private static (BoxingCorners Corners, string Label) Corners(Options o, string scene)
    {
        switch (scene)
        {
            case "bout":
                var red = BotCatalog.Style(o.Get("red") ?? "champion");
                var corners = BotCatalog.Corners(o.Get("blue") ?? "swarmer") with { RedBotStyle = red };
                return (corners.StartingAtCorners(), $"bout {red.Name} vs {o.Get("blue") ?? "swarmer"}");
            case "fist":
                return (BoxingCorners.Default with { CpuName = "swarmer", Cpu = s => BotCatalog.Create("swarmer", s), Player = s => BotCatalog.Create("champion", s) }, "fist champion vs swarmer");
            case "katana":
                return (BoxingCorners.Default with
                {
                    Player = SwordBot.Basic, Cpu = SwordBot.Basic,
                    PlayerWeapon = WeaponKind.Katana, CpuWeapon = WeaponKind.Katana,
                    PlayerTwoHanded = true, CpuTwoHanded = true,
                }, "katana vs katana");
            default:
                throw new ArgumentException($"--scene は bout / fist / katana / replay のどれかです（{scene}）。");
        }
    }

    private static string F(float v) => float.IsNaN(v) ? "" : v.ToString("0.####", CultureInfo.InvariantCulture);

    private static string Q(string s) => s.Contains(',', StringComparison.Ordinal) || s.Contains('"', StringComparison.Ordinal) ? $"\"{s.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : s;

    internal static string Csv(IReadOnlyList<HitLogEvent> events)
    {
        var sb = new StringBuilder();
        sb.AppendLine("n,time,kind,attacker,victim,part,tool,zone,speed,energy,pressure,force,energy_spent,stopped,removed_victim,removed_tool,crushed,bent_ratio,passed_force,face,d_concussion,d_damage,concussion,tone,stamina,total_damage,px,py,pz,note");
        for (var i = 0; i < events.Count; i++)
        {
            var e = events[i];
            sb.AppendLine(string.Join(',', (i + 1).ToString(CultureInfo.InvariantCulture), e.Time.ToString("0.0000", CultureInfo.InvariantCulture), e.Kind, e.Attacker, e.Victim,
                e.Part, Q(e.Tool), e.Zone, F(e.Speed), F(e.Energy), F(e.Pressure), F(e.Force), F(e.EnergySpent), e.Stopped is { } s ? (s ? "1" : "0") : "",
                Q(e.RemovedVictim), Q(e.RemovedTool), Q(e.Crushed), F(e.BentRatio), F(e.PassedForce), e.Face, F(e.DConcussion), F(e.DDamage), F(e.Concussion), F(e.Tone), F(e.Stamina),
                F(e.TotalDamage), F(e.Point.X), F(e.Point.Y), F(e.Point.Z), Q(e.Note)));
        }

        return sb.ToString();
    }

    private static int Cells(string tally) => tally.Split(' ', StringSplitOptions.RemoveEmptyEntries).Sum(t => int.TryParse(t[(t.LastIndexOf(':') + 1)..], CultureInfo.InvariantCulture, out var n) ? n : 0);

    /// <summary>削れたセル（接触なら相手の体の側、武器の打撃なら Note の cells=）。</summary>
    private static float CellsOf(HitLogEvent e)
    {
        if (e.Kind == HitLogKind.Cut)
        {
            return Cells(e.RemovedVictim);
        }

        const string key = "cells=";
        var at = e.Note.IndexOf(key, StringComparison.Ordinal);
        return at >= 0 && int.TryParse(e.Note[(at + key.Length)..].Split(' ')[0], CultureInfo.InvariantCulture, out var n) ? n : 0;
    }

    /// <summary>倒れた原因の候補: 打撃・骨折・何かを削った / 潰した接触（ただ触れただけの接触は除く）。</summary>
    private static bool Damaging(HitLogEvent e) => e.Kind switch
    {
        HitLogKind.Hit or HitLogKind.WeaponHit or HitLogKind.Bone or HitLogKind.Sever => true,
        HitLogKind.Cut => e.RemovedVictim.Length > 0 || e.Crushed.Length > 0,
        _ => false,
    };

    private static string Describe(HitLogEvent e)
    {
        var c = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.Append(string.Create(c, $"{e.Time,6:0.00}s {e.Kind,-13} {(e.Attacker.Length > 0 ? e.Attacker : "-")}→{(e.Victim.Length > 0 ? e.Victim : "-")} {e.Part} {e.Tool} {e.Zone}").TrimEnd());
        if (!float.IsNaN(e.Speed))
        {
            sb.Append(c, $" v={e.Speed:0.0}m/s");
        }

        if (!float.IsNaN(e.Energy))
        {
            sb.Append(c, $" E={e.Energy:0.0}J");
        }

        if (!float.IsNaN(e.Pressure))
        {
            sb.Append(c, $" p={e.Pressure:0}Pa F={e.Force:0}N spent={e.EnergySpent:0.0}J{(e.Stopped == true ? " 止まった" : "")}");
        }

        if (e.RemovedVictim.Length > 0)
        {
            sb.Append(c, $" 削れ[{e.RemovedVictim}]");
        }

        if (e.Crushed.Length > 0)
        {
            sb.Append(c, $" 潰れ[{e.Crushed}]");
        }

        if (!float.IsNaN(e.BentRatio))
        {
            sb.Append(c, $" 曲がり={e.BentRatio:0.00}");
        }

        if (!float.IsNaN(e.PassedForce) && e.PassedForce > 0)
        {
            sb.Append(c, $" 通った力={e.PassedForce:0}N");
        }

        if (!float.IsNaN(e.DConcussion) && (MathF.Abs(e.DConcussion) > 1e-6f || MathF.Abs(e.DDamage) > 1e-6f))
        {
            sb.Append(c, $" Δ脳しんとう={e.DConcussion:+0.000;-0.000;+0.000} Δダメージ={e.DDamage:+0.00;-0.00;+0.00}");
        }

        if (e.Note.Length > 0)
        {
            sb.Append(c, $" ({e.Note})");
        }

        return sb.ToString();
    }

    /// <param name="events">表に載せる出来事（--from・--to・--kinds・--who で絞った物）。</param>
    /// <param name="title">見出し。</param>
    /// <param name="context">倒れる前・折れる前を振り返るときに見る全部の出来事（--from・--kinds で絞った後でも、振り返りは絞らない）。</param>
    internal static string Summary(IReadOnlyList<HitLogEvent> events, string title, IReadOnlyList<HitLogEvent>? context = null)
    {
        var c = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine(title);
        sb.AppendLine();
        sb.AppendLine("## 数（種類 × 打つ側）");
        foreach (var g in events.GroupBy(e => (e.Kind, e.Attacker)).OrderBy(g => g.Key.Kind).ThenBy(g => g.Key.Attacker, StringComparer.Ordinal))
        {
            sb.AppendLine(c, $"  {g.Key.Kind,-13} {(g.Key.Attacker.Length > 0 ? g.Key.Attacker : "-"),-6} {g.Count()}");
        }

        void Top(string heading, IEnumerable<HitLogEvent> source, Func<HitLogEvent, float> key, int n = 8)
        {
            sb.AppendLine();
            sb.AppendLine(heading);
            var list = source.Where(e => !float.IsNaN(key(e)) && key(e) > 0).OrderByDescending(key).Take(n).ToList();
            if (list.Count == 0)
            {
                sb.AppendLine("  （無し）");
            }

            foreach (var e in list)
            {
                sb.AppendLine("  " + Describe(e));
            }
        }

        Top("## エネルギーの大きい打撃（拳・蹴り・肘）", events.Where(e => e.Kind == HitLogKind.Hit), e => e.Energy);
        Top("## 削れたセルの多い接触・打撃（相手の体）", events.Where(e => e.Kind is HitLogKind.Cut or HitLogKind.WeaponHit), CellsOf);
        Top("## 止まった接触（圧力が材質の強さを下回って、そこで止まった: 削れた材質つき）", events.Where(e => e.Kind == HitLogKind.Cut && e.Stopped == true), e => e.Force);

        sb.AppendLine();
        sb.AppendLine(c, $"## 倒れ・死: 直前 {DownLookback:0.0} 秒の打撃と、被害者の脳しんとうの増え方（なぜ倒れたか）");
        var downs = events.Where(e => e.Kind is HitLogKind.Down or HitLogKind.Death or HitLogKind.Eliminated).ToList();
        if (downs.Count == 0)
        {
            sb.AppendLine("  （無し）");
        }

        foreach (var d in downs)
        {
            sb.AppendLine("  " + Describe(d) + $" 〔脳しんとう={d.Concussion:0.000} 張り={d.Tone:0.00} スタミナ={d.Stamina:0.00} 総ダメージ={d.TotalDamage:0.0}〕");
            var before = (context ?? events).Where(e => e.Victim == d.Victim && e.Time <= d.Time && e.Time >= d.Time - DownLookback && Damaging(e)).ToList();
            var total = before.GroupBy(e => e.Time).Sum(g => g.First().DConcussion);
            foreach (var e in before)
            {
                sb.AppendLine("      " + Describe(e));
            }

            sb.AppendLine(c, $"      打撃のあった歩の脳しんとうの増えの合計（打撃の無い歩の増減は入らない）: {total:+0.000;-0.000;+0.000}");
        }

        sb.AppendLine();
        sb.AppendLine("## 骨折・断絶（直前 0.1 秒の同じ被害者への打撃・接触から、原因の見込み）");
        var bones = events.Where(e => e.Kind is HitLogKind.Bone or HitLogKind.Sever).ToList();
        if (bones.Count == 0)
        {
            sb.AppendLine("  （無し）");
        }

        foreach (var b in bones)
        {
            sb.AppendLine("  " + Describe(b));
            var cause = (context ?? events).Where(e => e.Victim == b.Victim && e.Time <= b.Time && e.Time >= b.Time - 0.1f && e.Kind is HitLogKind.Hit or HitLogKind.WeaponHit or HitLogKind.Cut)
                .OrderByDescending(e => e.Part == b.Part ? 1 : 0).ThenByDescending(e => float.IsNaN(e.PassedForce) ? 0f : e.PassedForce).ThenByDescending(e => float.IsNaN(e.Energy) ? 0f : e.Energy).FirstOrDefault();
            sb.AppendLine(cause is null ? "      原因の打撃は見つからない（骨折の原因を特定できない）" : "      原因の見込み: " + Describe(cause));
        }

        return sb.ToString();
    }

    /// <summary>次に見るもの: 目立つ出来事の時刻を別の道具で見るコマンド。</summary>
    private static string NextSteps(Options o, string scene, string output, IReadOnlyList<HitLogEvent> events)
    {
        var c = CultureInfo.InvariantCulture;
        var lines = new List<string> { "次に見る（docs/HIT_LOG.md §5）:" };
        var picks = new List<HitLogEvent>();
        if (events.Where(e => e.Kind == HitLogKind.Hit).MaxBy(e => e.Energy) is { } strongest)
        {
            picks.Add(strongest);
        }

        if (events.Where(e => e.Kind is HitLogKind.Down or HitLogKind.Death).FirstOrDefault() is { } down)
        {
            picks.Add(down);
        }

        if (events.Where(e => e.Kind is HitLogKind.Bone or HitLogKind.Sever).FirstOrDefault() is { } bone)
        {
            picks.Add(bone);
        }

        foreach (var e in picks.DistinctBy(p => p.Time))
        {
            var victim = e.Victim is "red" or "blue" ? e.Victim : null;
            var from = MathF.Max(0f, e.Time - 0.7f);
            var to = e.Time + 0.4f;
            var name = $"{e.Kind}_{e.Time.ToString("0.0", c)}";
            lines.Add($"  {e.Time:0.00} 秒（{e.Kind}）:");
            foreach (var tool in new[] { "motioncard", "balance" })
            {
                var dest = tool == "balance" ? "media_tmp/balance/" + name : "media_tmp/motion/" + name;
                if (DiagnosisLinks.SameMatch(o, scene, tool, from, to, dest, victim) is { } cmd)
                {
                    lines.Add($"    {tool}: {cmd}");
                }
            }
        }

        if (lines.Count == 1)
        {
            lines.Add("  （目立つ出来事が無い）");
        }

        if (scene is "fist" or "katana" && picks.Count > 0)
        {
            // perf と同じ試合: その時刻の前後のフレーム（1/60 s）の握った刃と体の位置・重さ。
            var frame = (int)(picks.Min(p => p.Time) * 60f);
            lines.Add($"  同じ試合の重さと握った刃の位置: dotnet run --project games/MiniRing.Arena -c Release -- perf --scene {scene} --seeds {o.Int("seed", 1)} --seconds {MathF.Ceiling(picks.Max(p => p.Time) + 1f).ToString("0", c)} --trace {o.Int("seed", 1)}:{Math.Max(0, frame - 20)}-{frame + 20}");
        }

        lines.Add("  その瞬間の前後を細かく: 同じ引数に --from <t-0.5> --to <t+0.5> --kinds hits,cuts,bones,ko,touches（何も壊さない接触も入れる）");
        return string.Join(Environment.NewLine, lines);
    }
}
