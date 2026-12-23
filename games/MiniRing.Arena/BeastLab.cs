using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Weapons;

namespace MiniRing.Arena;

/// <summary>
/// 多足の狩り手の測り（2026-12-23、docs/BOT_PDCA.md「多足の狩りを攻撃的に」）: 名簿の多足（<c>--beast</c>）を、本物のボットで戦う人間と VFC の決まり
/// （檻・レフェリーなし）で戦わせ、攻めの量（手数・詰める・待つ）と威力（削れ・骨・切断・決着）と転倒を数える。案（<c>--cand</c> の JSON）は基準と同じ種・同じ相手・同じ色で回し、
/// 試合ごとの差の 95 % 区間を付ける。試合は変えない（読むだけ）。
/// <para>案の JSON: <c>{"案の名前": {"set": {"ClawChase": 1}, "build": {"height": 1.5}}}</c>。最初の行は必ず名簿のまま（<c>base</c>）。</para>
/// </summary>
internal static class BeastLab
{
    private const float Dt = 1f / 60f;

    /// <summary>「自分で転んだ」とみなす、直前に打たれていない時間 [s]。</summary>
    private const float UnprovokedSeconds = 1f;

    /// <summary>詰めているとみなす、相手へ近づく速さ [m/s]（歩く速さ 0.92 m/s の 2 割）。</summary>
    private const float ClosingSpeed = 0.18f;

    private static readonly string[] Columns =
        ["勝ち", "負け", "決着秒", "手数/分", "蹴り/分", "待ち%", "詰め%", "間合い内%", "当たり", "当たり速さ", "与ダメ", "被ダメ", "削り", "倒れた相手の削り", "折った", "断った", "倒した", "転んだ", "自分で転んだ", "自傷", "移動m", "断たれた"];

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private sealed record Candidate(string Name, Dictionary<string, float> Set, JsonObject? Build);

    public static int Command(Options o)
    {
        var beast = CharacterRoster.Get(o.Get("beast") ?? "galva");
        var victims = (o.Get("victims") ?? "marcus,narong,ramon,jin,konrad,sean").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var n = int.Parse(o.Get("n") ?? "4", Inv);
        var seed = int.Parse(o.Get("seed") ?? "61001", Inv);
        var seconds = float.Parse(o.Get("seconds") ?? "50", Inv);
        var parallel = int.Parse(o.Get("parallel") ?? "2", Inv);
        var candidates = new List<Candidate> { new("base", [], null) };
        if (o.Get("cand") is { } path)
        {
            foreach (var (name, node) in JsonNode.Parse(File.ReadAllText(path))!.AsObject())
            {
                var set = node!["set"] is JsonObject s ? s.ToDictionary(p => p.Key, p => p.Value!.GetValue<float>()) : [];
                candidates.Add(new Candidate(name, set, node["build"] as JsonObject));
            }
        }

        var only = o.Get("only")?.Split(',');
        candidates = [.. candidates.Where(c => c.Name == "base" || only is null || only.Contains(c.Name))];
        var cases = (from c in candidates from v in victims from i in Enumerable.Range(0, n) select (c, v, i)).ToArray();
        var records = o.Get("records"); // 試合ごとの出来事（HitLog と、自分の刃が自分に触れた所）を書く場所
        if (records is not null)
        {
            Directory.CreateDirectory(records);
        }

        var results = new ConcurrentDictionary<(string, string, int), double[]>();
        Parallel.ForEach(Partitioner.Create(cases, EnumerablePartitionerOptions.NoBuffering), new ParallelOptions { MaxDegreeOfParallelism = parallel },
            x =>
            {
                var clock = System.Diagnostics.Stopwatch.StartNew(); // 進み具合の表示だけ（試合の計算には入らない）
                Console.Error.WriteLine(string.Create(Inv, $"> {x.c.Name} {x.v} {seed + x.i}"));
                results[(x.c.Name, x.v, x.i)] = Run(With(beast, x.c), CharacterRoster.Get(x.v), seed + x.i, (x.i & 1) == 0, seconds, x.c.Set,
                records is null ? null : Path.Combine(records, $"{x.c.Name}-{x.v}-{seed + x.i}.csv"));
                Console.Error.WriteLine(string.Create(Inv, $"< {x.c.Name} {x.v} {seed + x.i} {clock.Elapsed.TotalSeconds:0} s"));
            });

        var text = new StringBuilder();
        text.AppendLine(Inv, $"## {beast.Id} 対 {string.Join(',', victims)}（VFC、種 {seed}〜{seed + n - 1}、{seconds:0} 秒、案ごと {victims.Length * n} 試合、体 {Fighter.BodyVersion}・判断 {BoxerBot.LogicVersion}）").AppendLine();
        foreach (var c in candidates)
        {
            text.AppendLine(Body(With(beast, c), c));
        }

        text.AppendLine().Append("| 量 |").AppendJoin("|", candidates.Select(c => c.Name)).AppendLine("|").Append("|---|").Append(string.Concat(Enumerable.Repeat("---:|", candidates.Count))).AppendLine();
        var keys = (from v in victims from i in Enumerable.Range(0, n) select (v, i)).ToArray();
        for (var col = 0; col < Columns.Length; col++)
        {
            text.Append(Inv, $"| {Columns[col]} |");
            foreach (var c in candidates)
            {
                var mine = keys.Select(k => results[(c.Name, k.v, k.i)][col]).ToArray();
                text.Append(Inv, $" {mine.Average():0.##}");
                if (c.Name != "base")
                {
                    var diff = keys.Select((k, i) => mine[i] - results[("base", k.v, k.i)][col]).ToArray();
                    var (lo, hi) = Interval(diff);
                    text.Append(Inv, $" ({lo:+0.##;-0.##;0}〜{hi:+0.##;-0.##;0}){(lo > 0 || hi < 0 ? "★" : "")}");
                }

                text.Append(" |");
            }

            text.AppendLine();
        }

        text.AppendLine().AppendLine("相手ごと（勝ち − 負け / 削り）").AppendLine().Append("| 案 |").AppendJoin("|", victims).AppendLine("|").Append("|---|").Append(string.Concat(Enumerable.Repeat("---:|", victims.Length))).AppendLine();
        foreach (var c in candidates)
        {
            text.Append(Inv, $"| {c.Name} |");
            foreach (var v in victims)
            {
                var rows = Enumerable.Range(0, n).Select(i => results[(c.Name, v, i)]).ToArray();
                text.Append(Inv, $" {rows.Sum(r => r[0]):0}勝{rows.Sum(r => r[1]):0}敗 / {rows.Average(r => r[12]):0} |");
            }

            text.AppendLine();
        }

        Console.OutputEncoding = Encoding.UTF8;
        Console.Write(text);
        if (o.Get("out") is { } output)
        {
            File.WriteAllText(output, text.ToString(), new UTF8Encoding(false));
        }

        return 0;
    }

    private static FighterCharacter With(FighterCharacter beast, Candidate c)
    {
        if (c.Build is not { } b)
        {
            return beast;
        }

        float V(string key, float now) => b[key]?.GetValue<float>() ?? now;
        var now = beast.Build;
        return beast with
        {
            Build = (now with { Height = V("height", now.Height), Arms = V("arms", now.Arms), Legs = V("legs", now.Legs), Muscle = V("muscle", now.Muscle), ExtraLegPairs = (int)V("extraLegPairs", now.ExtraLegPairs) }).Validate(),
        };
    }

    /// <summary>試合と同じ組み方（VFC の檻・コーナーから・レフェリーなし）。</summary>
    internal static BoxingCorners Corners(FighterCharacter beast, FighterCharacter human, int seed, bool beastRed, IReadOnlyDictionary<string, float>? set)
    {
        var (red, blue) = beastRed ? (beast, human) : (human, beast);
        var redC = RosterLeague.ContenderOf(red, blue.Id, beastRed ? set : null);
        var blueC = RosterLeague.ContenderOf(blue, red.Id, beastRed ? null : set);
        var corners = VideoMaker.Corners(redC, blueC, seed, red.Wear, blue.Wear, red.Weapon, blue.Weapon, s => blueC.Create(s), s => redC.Create(s), referee: false);
        return TvShowRules.Stage(VideoMaker.WithCharacters(corners, red, blue), Organizations.Get("vfc"));
    }

    private static double[] Run(FighterCharacter beast, FighterCharacter human, int seed, bool beastRed, float seconds, IReadOnlyDictionary<string, float> set, string? record)
    {
        using var game = new BoxingGame(seed: seed, corners: Corners(beast, human, seed, beastRed, set), rules: HuntLab.Rules(seconds));
        var log = record is null ? null : new Diagnostics.HitLog(game);
        var notes = new StringBuilder();
        var joints = new List<(float Time, string Who, BodyPartKind Child, float Load, float Hold, float Left)>();
        var (me, foe) = beastRed ? (game.Player, game.Cpu) : (game.Cpu, game.Player);
        var control = beastRed ? game.PlayerControl : game.CpuControl;
        var bot = (control as GroundStriker)?.Inner as BoxerBot ?? control as BoxerBot;
        int Filled(Fighter f) => f.Voxels!.Parts.Sum(p => p.Body.Grid.FilledCount);
        var foe0 = Filled(foe);
        double dealt = 0, taken = 0, hits = 0, speed = 0, kicks = 0, broke = 0, cut = 0, downs = 0, falls = 0, ownFalls = 0, self = 0, path = 0, groundCells = 0, lostParts = 0;
        double wait = 0, close = 0, within = 0, up = 0;
        var foeDown = false;
        var meDown = false;
        var kicking = false;
        var sinceHurt = 99f;
        var before = foe0;
        var last = me.PelvisPosition;
        var lastGap = float.NaN;
        var lastSpeed = 0f;
        var t = 0f;
        for (; t < seconds && !me.IsDead && !foe.IsDead && !game.MatchOver; t += Dt)
        {
            game.Step(default, Dt);
            log?.Record(t + Dt);
            if (log is not null)
            {
                foreach (var (who, f) in new[] { ("beast", me), ("human", foe) })
                {
                    foreach (var (kind, load, hold, left) in f.ArmJointLoads())
                    {
                        joints.Add((t + Dt, who, kind, load, hold, left));
                    }
                }

                foreach (var touch in game.SelfTouches.Where(x => x.Removed > 0))
                {
                    notes.AppendLine(Inv, $"{t + Dt:0.000},SelfTouch,{log.Label(touch.Fighter)},{log.Label(touch.Fighter)},{touch.Part},{touch.Weapon.Kind},,,,{touch.Removed},{touch.Point.X:0.00} {touch.Point.Y:0.00} {touch.Point.Z:0.00}");
                }
            }

            sinceHurt += Dt;
            foreach (var h in game.RecentHits)
            {
                Count(h.Attacker, h.Damage, h.Speed);
            }

            foreach (var h in game.WeaponHits)
            {
                Count(h.Attacker, h.Damage, h.Speed);
            }

            void Count(Fighter attacker, float damage, float v)
            {
                if (attacker == me)
                {
                    dealt += damage;
                    hits++;
                    speed += v;
                }
                else
                {
                    taken += damage;
                    sinceHurt = 0f;
                }
            }

            broke += game.BrokenBones.Count(b => b.Victim == foe);
            cut += game.RecentSevers.Count(b => b.Victim == foe);
            lostParts += game.RecentSevers.Count(b => b.Victim == me);
            self += game.SelfTouches.Where(s => s.Fighter == me).Sum(s => s.Removed);
            var foeNow = foe.State != FighterState.Standing;
            var meNow = me.State != FighterState.Standing;
            downs += foeNow && !foeDown ? 1 : 0;
            falls += meNow && !meDown ? 1 : 0;
            ownFalls += meNow && !meDown && sinceHurt > UnprovokedSeconds ? 1 : 0;
            if (meNow && !meDown && log is not null)
            {
                var offset = foe.PelvisPosition - me.PelvisPosition;
                notes.AppendLine(Inv, $"{t + Dt:0.00},Fall,beast,why={me.LastFallCause},foe={foe.State},gap={new Vector2(offset.X, offset.Z).Length():0.00},swing={bot?.ClawSwinging},kick={bot?.CurrentKick},hurt={sinceHurt:0.00},speed={lastSpeed:0.00},pelvis={me.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:0.00},tone={me.Tone:0.00},feet={me.SupportHull.Count}");
            }

            lastSpeed = me.PelvisVelocity.Length();
            (foeDown, meDown) = (foeNow, meNow);
            var cells = Filled(foe);
            groundCells += foeNow ? Math.Max(0, before - cells) : 0;
            before = cells;
            var kick = bot?.CurrentKick is not null;
            kicks += kick && !kicking ? 1 : 0;
            kicking = kick;
            path += Vector2.Distance(new Vector2(last.X, last.Z), new Vector2(me.PelvisPosition.X, me.PelvisPosition.Z));
            last = me.PelvisPosition;
            var gap = foe.ChestPosition - me.ChestPosition;
            var d = MathF.Sqrt((gap.X * gap.X) + (gap.Z * gap.Z));
            if (!meNow)
            {
                up += Dt;
                var closing = float.IsNaN(lastGap) ? 0f : (lastGap - d) / Dt;
                var swinging = bot?.ClawSwinging == true || kick;
                within += d < me.ArmReach + (ClawSegment.Length * 0.56f) + 0.1f ? Dt : 0;
                close += !swinging && closing >= ClosingSpeed ? Dt : 0;
                wait += !swinging && closing < ClosingSpeed ? Dt : 0;
            }

            lastGap = d;
        }

        if (record is not null)
        {
            var lines = log!.Events.Select(e => string.Create(Inv,
                $"{e.Time:0.000},{e.Kind},{e.Attacker},{e.Victim},{e.Part},{e.Tool},{e.Speed:0.0},{e.PassedForce:0},{e.BentRatio:0.00},{e.RemovedVictim},{e.Note.Replace(',', ' ')}"));
            foreach (var g in joints.GroupBy(j => (j.Who, j.Child)))
            {
                var ratio = g.Select(j => j.Load / Math.Max(1f, j.Hold)).Order().ToArray();
                var healthy = g.Where(j => j.Left > 0.98f).Select(j => j.Load).DefaultIfEmpty(0f).Max();
                notes.AppendLine(Inv, $"-,JointLoad,{g.Key.Who},{g.Key.Child},p50={ratio[ratio.Length / 2]:0.00},p99={ratio[(int)(0.99 * (ratio.Length - 1))]:0.00},max={ratio[^1]:0.00},hold0={g.First().Hold:0},left_end={g.Last().Left:0.00},healthy_max={healthy:0}");
            }

            File.WriteAllText(record, "time,kind,attacker,victim,part,tool,speed,passed_force,bent,removed,note\n" + string.Join('\n', lines) + "\n" + notes, new UTF8Encoding(false));
        }

        var won = foe.IsDead && !me.IsDead || (game.MatchOver && (beastRed ? game.PlayerWins > game.CpuWins : game.CpuWins > game.PlayerWins));
        var lost = me.IsDead && !foe.IsDead || (game.MatchOver && (beastRed ? game.PlayerWins < game.CpuWins : game.CpuWins < game.PlayerWins));
        var minutes = Math.Max(1e-3, up / 60);
        var strokes = bot?.Stats.Combos.GetValueOrDefault("claw-sweep") ?? 0;
        return [won ? 1 : 0, lost ? 1 : 0, t, strokes / minutes, kicks / minutes, 100 * wait / Math.Max(up, 1e-3), 100 * close / Math.Max(up, 1e-3), 100 * within / Math.Max(up, 1e-3),
            hits, hits > 0 ? speed / hits : 0, dealt, taken, foe0 - before, groundCells, broke, cut, downs, falls, ownFalls, self, path, lostParts];
    }

    /// <summary>体の大きさ: 紙の身長（<see cref="BodySizing.PhysicalHeightMeters"/>）・体重と、1.5 秒立たせた後に測った見えている体のいちばん高い所（頭・背、ボクセルの角）。</summary>
    private static string Body(FighterCharacter beast, Candidate c)
    {
        using var game = new BoxingGame(seed: 1, corners: Corners(beast, CharacterRoster.Get("marcus"), 1, true, null), rules: HuntLab.Rules(10f));
        for (var i = 0; i < 90; i++)
        {
            game.Step(default, Dt);
        }

        var f = game.Player;
        var floor = BoxingGame.RingSurfaceHeight;
        float Top(BodyPartKind kind) => f.Voxels!.Parts.Where(p => p.Kind == kind && p.FragmentOf is null).Select(p => TopOf(game, p.Body)).DefaultIfEmpty(float.NaN).Max() - floor;
        return string.Create(Inv, $"- {c.Name}: 紙 {BodySizing.PhysicalHeightMeters(beast.Build):0.00} m・{BodySizing.PhysicalMassKg(beast.Build):0} kg、構えた高さ 頭 {Top(BodyPartKind.Head):0.00} m・胸 {Top(BodyPartKind.Chest):0.00} m・背 {Top(BodyPartKind.Pelvis):0.00} m、腕 {f.ArmReach:0.00} m、脚 {beast.Build.LegPairs * 2} 本 / {string.Join(' ', c.Set.Select(p => $"{p.Key}={p.Value}"))}");
    }

    private static float TopOf(BoxingGame game, Aigis.Physics.Voxels.VoxelBody body)
    {
        var s = game.World.GetState(body.BodyId);
        var grid = body.Grid;
        var top = float.NegativeInfinity;
        for (var i = 0; i < grid.CellCount; i++)
        {
            var (x, y, z) = grid.Coordinates(i);
            if (grid.At(x, y, z) != 0)
            {
                top = MathF.Max(top, (s.Position + Vector3.Transform(grid.CellCenter(x, y, z), s.Orientation)).Y);
            }
        }

        return top;
    }

    private static (double Lo, double Hi) Interval(double[] diff)
    {
        var random = new Random(1);
        var means = new double[1500];
        for (var i = 0; i < means.Length; i++)
        {
            var sum = 0d;
            for (var j = 0; j < diff.Length; j++)
            {
                sum += diff[random.Next(diff.Length)];
            }

            means[i] = sum / diff.Length;
        }

        Array.Sort(means);
        return (means[37], means[1462]);
    }
}
