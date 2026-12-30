using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using MiniRing.Arena.Circuit;
using MiniRing.Arena.Ranking;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Highlights;
using MiniRing.Motion.Stick;
using MiniRing.Weapons;

namespace MiniRing.Arena;

/// <summary>
/// 団体の決まり（一本・反則・主審・渡す武器）のまま、1 人の教育の案を同じ相手・同じ種・同じ赤白で回して比べる（<c>orgduel</c>）。順位の記録には残さない。
/// 1 試合 1 行の JSON に、勝敗・一本と、剣士の技 1 回ごとの「始めた時に相手が何をしていたか」を書く。後の先（相手が先に振り、その打ちを外させて返す）を数えるため。読むだけで試合は変えない。
/// <para>案は <c>--cands</c> のフォルダの JSON（<c>{"weaponBot":{…},"style":{…}}</c>。ファイル名が案の名前）。</para>
/// <para>案の <c>flows</c>（型のファイルの中身の並び）は選手の技になる（同じ名前なら差し替え）。使える技の一覧を持つ団体（<c>entry.forms</c>）では、一覧に無い名前の技は出ない。</para>
/// </summary>
internal static class OrgDuel
{
    /// <summary>相手の技が終わってからこの時間のうちに始めた技は、その技の振り終わりを打ったとみなせる上限として残す [s]（分けるのは読む側）。</summary>
    private const float Forget = 9f;

    /// <summary><c>--still yes</c> の 1 試合の長さ [s]。</summary>
    private const float StillSeconds = 40f;

    public static int Run(string[] argv)
    {
        var o = Options.Parse(argv, "org", "division", "who", "opponents", "cands", "bouts", "seed", "workers", "shard", "still", "passive", "out");
        var still = o.Get("still") == "yes";
        // --passive yes: 調べる選手は打たず守るだけ。相手はふだん通り攻めるので、守りの質だけを同じ長さの試技で比べられる。
        var passive = o.Get("passive") == "yes";

        var org = Organizations.Get(o.Get("org") ?? "vkf");
        if ((still || passive) && org.Match is { Points: { } points } match)
        {
            // 技の当たり方だけを見る: 本数で終わらせず、短い 1 本戦にして、案どうしで試技の時間をそろえる。
            org = org with { Match = match with { RoundSeconds = StillSeconds, Rounds = 1, Points = points with { Points = 99 }, Official = null } };
        }
        var output = o.Get("out") ?? throw new ArgumentException("--out を渡してください。");
        var workers = o.Int("workers", 1, min: 1);
        if (workers > 1)
        {
            // 同じプロセスの中で並べると同じ種でも違う試合になる（TvScout.Run の注釈）ので、子のプロセスに分ける。
            var parts = Enumerable.Range(0, workers).Select(i => $"{output}.{i}").ToList();
            var children = parts.Select((part, i) => Process.Start(CircuitLeague.ChildProcess(
                ["orgduel", .. Without(argv, "--workers", "--out"), "--shard", string.Create(CultureInfo.InvariantCulture, $"{i}/{workers}"), "--out", part]))
                ?? throw new InvalidOperationException("子のプロセスを起こせません。")).ToList();
            children.ForEach(c => c.WaitForExit());
            if (children.Any(c => c.ExitCode != 0))
            {
                throw new InvalidOperationException("子のプロセスが失敗しました。");
            }

            File.WriteAllLines(output, parts.SelectMany(File.ReadAllLines).Order(StringComparer.Ordinal));
            parts.ForEach(File.Delete);
            return 0;
        }

        var who = Find(o.Get("who") ?? throw new ArgumentException("--who を渡してください。"));
        var opponents = o.List("opponents", []).Select(Find).Select(c => still ? Still(c) : c).ToList();
        var cands = Directory.GetFiles(o.Get("cands") ?? throw new ArgumentException("--cands を渡してください。"), "*.json").Order(StringComparer.Ordinal).ToList();
        var shard = (o.Get("shard") ?? "0/1").Split('/').Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        var seed = o.Int("seed", 1, min: 0);
        var jobs = (from b in Enumerable.Range(0, o.Int("bouts", 2, min: 1)) from i in Enumerable.Range(0, opponents.Count) from c in cands select (Bout: b, Opponent: i, Cand: c)).ToList();
        using var writer = new StreamWriter(output);
        for (var n = shard[0]; n < jobs.Count; n += shard[1])
        {
            var (bout, i, cand) = jobs[n];
            // 赤白は 1 試合ごとに入れ替え、2 試合で 1 つの種を使う。案が違っても種は同じ（対の比べ）。
            writer.WriteLine(Fight(org, o.Get("division"), Taught(who, cand), opponents[i], seed + (1000 * i) + (bout / 2), bout % 2 == 0, Path.GetFileNameWithoutExtension(cand), still, passive));
            writer.Flush();
        }

        return 0;
    }

    private static IEnumerable<string> Without(string[] argv, params string[] names) =>
        argv.Where((a, i) => !names.Contains(a) && (i == 0 || !names.Contains(argv[i - 1])));

    private static FighterCharacter Find(string id) => RankedPool.Find(id) ?? throw new ArgumentException($"選手 '{id}' がいません。");

    /// <summary><c>--still yes</c>: 打たず受けず、構えて立つだけの相手（技の経路と間合いが的を通るかを測る）。</summary>
    private static FighterCharacter Still(FighterCharacter c) => Overlay(c, """{"weaponBot":{"Defense":{"Enabled":false}}}""");

    private static FighterCharacter Taught(FighterCharacter c, string path) => Overlay(c, File.ReadAllText(path));

    private static FighterCharacter Overlay(FighterCharacter c, string json)
    {
        var all = new System.Text.Json.Nodes.JsonObject { [c.Id] = System.Text.Json.Nodes.JsonNode.Parse(json) };
        var temporary = Path.GetTempFileName();
        try
        {
            File.WriteAllText(temporary, all.ToJsonString());
            return WeaponExcitementLab.WithOverlay(c, temporary);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private static string Fight(Organization org, string? division, FighterCharacter who, FighterCharacter opponent, int seed, bool whoRed, string cand, bool still, bool passive)
    {
        var (red, blue, entered) = OrgBouts.Enter(org, whoRed ? who : opponent, whoRed ? opponent : who, division);
        var techs = new List<Tech>();
        var guard = new GuardCount();
        // 面白さ（docs/EXCITEMENT.md §7）: 武器戦と同じ観測と採点。読むだけで試合は変わらない。
        var (highlights, weapons, seconds) = (new MatchHighlights(null, org.In(entered).Match?.RoundSeconds ?? MatchRules.Tv.RoundSeconds), new WeaponHighlights(), 0f);
        var result = TvScout.Run(RosterLeague.ContenderOf(red, blue.Id, null), RosterLeague.ContenderOf(blue, red.Id, null), red.Wear, blue.Wear, red.Weapon, blue.Weapon,
            MatchRules.Tv.Rounds, [seed], CircuitLeague.Speed, CircuitLeague.Fps, red, blue, referee: true, MatchRules.Tv.BreakSeconds, org.In(entered),
            (_, game) =>
            {
                var watch = Watch(game, whoRed ? 0 : 1, techs, still, passive, guard);
                return now =>
                {
                    watch(now);
                    highlights.Observe(game, now, now - seconds);
                    weapons.Observe(game, now, now - seconds);
                    seconds = now;
                };
            }).Single();
        highlights.Finish();
        weapons.Finish();
        var fun = WeaponExcitement.From(highlights, weapons, seconds, result.Winner != 0);
        var mine = whoRed ? 1 : -1;
        return JsonSerializer.Serialize(new
        {
            cand,
            opp = opponent.Id,
            seed,
            red = whoRed,
            win = result.Winner * mine,
            ko = result.Ko,
            finish = result.Finish,
            round = result.Round,
            time = MathF.Round(result.RoundTime, 2),
            dealt = MathF.Round(whoRed ? result.RedDealt : result.BlueDealt, 1),
            taken = MathF.Round(whoRed ? result.BlueDealt : result.RedDealt, 1),
            downs = whoRed ? result.BlueDowns : result.RedDowns,
            downed = whoRed ? result.RedDowns : result.BlueDowns,
            calls = result.Calls,
            total = MathF.Round(seconds, 1),
            fun = new { fun.Score, fun.Technique, fun.Defense, fun.Rhythm, fun.Pacing, fun.Drama, fun.Length, fun.Reckless },
            blocks = guard.Blocks,
            foeDrops = guard.FoeDrops,
            ownDrops = guard.OwnDrops,
            techs,
        }, Json);
    }

    private static readonly JsonSerializerOptions Json = new(CircuitLeague.Json) { WriteIndented = false };

    /// <summary>歩ごとに両者の技の始まり・終わりと一本を見る。</summary>
    private static Action<float> Watch(BoxingGame game, int whoIndex, List<Tech> techs, bool still, bool passive, GuardCount guard)
    {
        var sides = new[] { new Side(), new Side() };
        var calls = 0;
        return now =>
        {
            if (still && TechLedger.BotOf(whoIndex == 0 ? game.CpuControl : game.PlayerControl) is { } standing)
            {
                standing.Passive = true;
            }

            var own = TechLedger.BotOf(whoIndex == 0 ? game.PlayerControl : game.CpuControl);
            if (passive && own is not null)
            {
                own.Passive = true;
            }

            guard.See(own, game.WeaponOf(whoIndex == 0 ? game.Player : game.Cpu) is not null, game.WeaponOf(whoIndex == 0 ? game.Cpu : game.Player) is not null);

            for (var i = 0; i < 2; i++)
            {
                var side = sides[i];
                var bot = TechLedger.BotOf(i == 0 ? game.PlayerControl : game.CpuControl);
                var active = bot?.CueNow is not null;
                side.Started = bot is not null && ReferenceEquals(bot, side.Bot) && bot.Used.Count > side.Seen;
                side.Ended = active ? float.NaN : float.IsNaN(side.Ended) || side.Started ? now : side.Ended;
                (side.Bot, side.Seen) = (bot, bot?.Used.Count ?? 0);
            }

            for (var i = 0; i < 2; i++)
            {
                if (!sides[i].Started)
                {
                    continue;
                }

                var (side, foe) = (sides[i], sides[1 - i]);
                var tech = new Tech
                {
                    Me = i == whoIndex,
                    T = MathF.Round(now, 2),
                    Name = side.Bot!.Used[^1],
                    Dist = MathF.Round(side.Bot.UsedAt[^1], 2),
                    // 相手の技: 始めてから何秒か・終わってから何秒か（出している最中なら −1）。まだ何も出していなければ null。
                    FoeStart = foe.Start is { } s && now - s < Forget ? MathF.Round(now - s, 2) : null,
                    FoeEnd = foe.Start is null ? null : float.IsNaN(foe.Ended) ? -1f : now - foe.Ended < Forget ? MathF.Round(now - foe.Ended, 2) : null,
                    // 相手の次の打ちが着くまで [s]。−1 は振り終わり（技の途中だが打ちは残っていない）、null は技を出していない。
                    FoeStrike = foe.Bot?.StrikeIn is { } next ? float.IsFinite(next) ? MathF.Round(next, 2) : -1f : null,
                    Counter = side.Bot.Countering,
                };
                techs.Add(tech);
                side.Now = tech;
            }

            for (var i = 0; i < 2; i++)
            {
                sides[i].Start = sides[i].Started ? now : sides[i].Start;
            }

            SeeBlades(game, sides, now);

            foreach (var hit in game.WeaponHits)
            {
                // 技ごとに、いちばん速い当たりの部位・速さ・刃筋（どこが足りずに一本にならないかを見る）。
                var i = hit.Attacker == game.Player ? 0 : 1;
                if (sides[i].Now is not { } hitting || hit.Weapon is not { } weapon || (hitting.Hit is { } best && best.Speed >= hit.Speed))
                {
                    continue;
                }

                var read = BoxingGame.ReadStrike(hit, weapon);
                hitting.Hit = new Touch(read.Zone.ToString(), MathF.Round(read.Speed, 1), MathF.Round(read.FromTip, 2), MathF.Round(read.EdgeDegrees), MathF.Round(read.AxisDegrees),
                    MathF.Round(now - hitting.T, 2), weapon == game.OffWeaponOf(hit.Attacker));
            }

            for (; calls < game.PointCalls.Count; calls++)
            {
                var call = game.PointCalls[calls];
                if (call.Point && call.Fighter is { } scorer && sides[scorer == game.Player ? 0 : 1].Now is { } scored)
                {
                    scored.Point = call.Name;
                    scored.PointAt = MathF.Round(now - scored.T, 2);
                }
            }
        };
    }

    /// <summary>木刀どうしが触れたとみなす、軸と軸の距離 [m]（2 本の太さの半分の和 ＋ 1 歩の動き）。</summary>
    private const float BladeTouch = 0.045f;

    /// <summary>触れてから相手の刀の向きの変わりを測るまでの時間 [s]。</summary>
    private const float KnockTime = 0.1f;

    /// <summary>技の間に、相手の刀に初めて触れた時刻と、その 0.1 秒後までに相手の刀の向きが変わった角を書く（払えたかを数える。読むだけ）。</summary>
    private static void SeeBlades(BoxingGame game, Side[] sides, float now)
    {
        if (game.WeaponOf(game.Player) is not { } red || game.WeaponOf(game.Cpu) is not { } blue)
        {
            return;
        }

        var lines = new[] { Line(game, red), Line(game, blue) };
        var apart = StickMath.SegmentDistance(lines[0].Grip, lines[0].Tip, lines[1].Grip, lines[1].Tip);
        var touching = apart < BladeTouch;
        for (var i = 0; i < 2; i++)
        {
            var foe = Vector3.Normalize(lines[1 - i].Tip - lines[1 - i].Grip);
            if (sides[i].Now is { } swinging && sides[i].Bot is { SeekGap: var gap, CueNow: { } at } && gap != default)
            {
                if (at.Time < 0.13f)
                {
                    swinging.Gap = [MathF.Round(gap.X, 2), MathF.Round(gap.Y, 2), MathF.Round(gap.Z, 2)];
                }

                if (at.Time is > 0.05f and < 0.22f && apart < (swinging.Near ?? float.MaxValue))
                {
                    swinging.Near = MathF.Round(apart, 2);
                }
            }

            if (sides[i].Now is not { } tech || (tech.Clash is null && !touching))
            {
                continue;
            }

            if (tech.Clash is null)
            {
                (tech.Clash, tech.FoeBlade) = (MathF.Round(now - tech.T, 2), foe);
                tech.ClashPhase = sides[i].Bot?.CueNow is { } cue ? MathF.Round(cue.Time, 3) : null;
            }
            else if (tech.Turned is null && now - tech.T - tech.Clash >= KnockTime)
            {
                tech.Turned = MathF.Round(MathF.Acos(Math.Clamp(Vector3.Dot(tech.FoeBlade, foe), -1f, 1f)) * 180f / MathF.PI);
            }
        }
    }

    private static (Vector3 Grip, Vector3 Tip) Line(BoxingGame game, Weapon weapon)
    {
        var state = game.World.GetState(weapon.Body.BodyId);
        var axis = Vector3.Transform(Vector3.UnitX, state.Orientation);
        var grip = state.Position + Vector3.Transform(Weapon.GripOf(weapon.Kind), state.Orientation);
        return (grip, grip + (axis * BokkenReach));
    }

    /// <summary>握りから切っ先までのおよその長さ [m]（木刀）。</summary>
    private const float BokkenReach = 0.78f;

    /// <summary>調べる選手が刀で受けに入った回数と、両者が武器を手放した回数。</summary>
    private sealed class GuardCount
    {
        private SwordsmanBot? _bot;
        private int _seen;
        private bool _own;
        private bool _foe;

        public int Blocks { get; private set; }
        public int FoeDrops { get; private set; }
        public int OwnDrops { get; private set; }

        public void See(SwordsmanBot? bot, bool ownHeld, bool foeHeld)
        {
            // ラウンドごとにボットは作り直されるので、数え始めを取り直す。
            _seen = ReferenceEquals(bot, _bot) ? _seen : 0;
            Blocks += (bot?.Blocks ?? _seen) - _seen;
            (_bot, _seen) = (bot, bot?.Blocks ?? 0);
            OwnDrops += _own && !ownHeld ? 1 : 0;
            FoeDrops += _foe && !foeHeld ? 1 : 0;
            (_own, _foe) = (ownHeld, foeHeld);
        }
    }

    private sealed class Side
    {
        public SwordsmanBot? Bot { get; set; }
        public int Seen { get; set; }
        public bool Started { get; set; }
        public float? Start { get; set; }
        public float Ended { get; set; }
        public Tech? Now { get; set; }
    }

    /// <summary>打ちの当たり方: 部位・速さ [m/s]・切っ先からの長さ [m]・刃筋 [度]・剣の軸と動きの角度 [度]・技の始めからの時刻 [s]・左手の武器か。</summary>
    private sealed record Touch(string Zone, float Speed, float FromTip, float Edge, float Axis, float At, bool Off);

    private sealed class Tech
    {
        public bool Me { get; init; }
        public float T { get; init; }
        public string Name { get; init; } = "";
        public float Dist { get; init; }
        public float? FoeStart { get; init; }
        public float? FoeEnd { get; init; }
        public float? FoeStrike { get; init; }
        public bool Counter { get; init; }
        public string? Point { get; set; }
        public float PointAt { get; set; }
        public Touch? Hit { get; set; }

        /// <summary>相手の刀に初めて触れた時刻（技の始めから [s]。触れなければ null）と、その 0.1 秒後までに相手の刀の向きが変わった角 [度]。</summary>
        public float? Clash { get; set; }
        public float? Turned { get; set; }

        /// <summary>触れた時の型の時刻 [型の秒]（払いの打ちか、その後かを分ける）。</summary>
        public float? ClashPhase { get; set; }

        /// <summary>払いの打ちの前に読んだ、相手の刀へ出会うまでに要るずれ [腕の長さ]（左・上・前）と、払いの間に両者の刀がいちばん近づいた距離 [m]。</summary>
        public float[]? Gap { get; set; }
        public float? Near { get; set; }

        [System.Text.Json.Serialization.JsonIgnore]
        public Vector3 FoeBlade { get; set; }
    }
}
