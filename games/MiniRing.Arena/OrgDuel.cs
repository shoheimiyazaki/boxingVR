using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using MiniRing.Arena.Circuit;
using MiniRing.Arena.Ranking;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.Arena;

/// <summary>
/// 団体の決まり（一本・反則・主審・渡す武器）のまま、1 人の教育の案を同じ相手・同じ種・同じ赤白で回して比べる（<c>orgduel</c>）。順位の記録には残さない。
/// 1 試合 1 行の JSON に、勝敗・一本と、剣士の技 1 回ごとの「始めた時に相手が何をしていたか」を書く。後の先（相手が先に振り、その打ちを外させて返す）を数えるため。読むだけで試合は変えない。
/// <para>案は <c>--cands</c> のフォルダの JSON（<c>{"weaponBot":{…},"style":{…}}</c>。ファイル名が案の名前）。</para>
/// <para>案の <c>flows</c>（型のファイルの中身の並び）は選手の技になる（同じ名前なら差し替え）。団体の一覧に無い名前の技は試合では使えない（重み 0）ので、
/// 比べる間だけ案の重みで使わせる（<see cref="WithOwnMoves"/>）。試合に出すには団体の一覧（<c>entry.forms</c>）に名前が要る。</para>
/// </summary>
internal static class OrgDuel
{
    /// <summary>相手の技が終わってからこの時間のうちに始めた技は、その技の振り終わりを打ったとみなせる上限として残す [s]（分けるのは読む側）。</summary>
    private const float Forget = 9f;

    public static int Run(string[] argv)
    {
        var o = Options.Parse(argv, "org", "division", "who", "opponents", "cands", "bouts", "seed", "workers", "shard", "out");
        var org = Organizations.Get(o.Get("org") ?? "vkf");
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
        var opponents = o.List("opponents", []).Select(Find).ToList();
        var cands = Directory.GetFiles(o.Get("cands") ?? throw new ArgumentException("--cands を渡してください。"), "*.json").Order(StringComparer.Ordinal).ToList();
        var shard = (o.Get("shard") ?? "0/1").Split('/').Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        var seed = o.Int("seed", 1, min: 0);
        var jobs = (from b in Enumerable.Range(0, o.Int("bouts", 2, min: 1)) from i in Enumerable.Range(0, opponents.Count) from c in cands select (Bout: b, Opponent: i, Cand: c)).ToList();
        using var writer = new StreamWriter(output);
        for (var n = shard[0]; n < jobs.Count; n += shard[1])
        {
            var (bout, i, cand) = jobs[n];
            // 赤白は 1 試合ごとに入れ替え、2 試合で 1 つの種を使う。案が違っても種は同じ（対の比べ）。
            writer.WriteLine(Fight(org, o.Get("division"), Taught(who, cand), opponents[i], seed + (1000 * i) + (bout / 2), bout % 2 == 0, Path.GetFileNameWithoutExtension(cand)));
            writer.Flush();
        }

        return 0;
    }

    private static IEnumerable<string> Without(string[] argv, params string[] names) =>
        argv.Where((a, i) => !names.Contains(a) && (i == 0 || !names.Contains(argv[i - 1])));

    private static FighterCharacter Find(string id) => RankedPool.Find(id) ?? throw new ArgumentException($"選手 '{id}' がいません。");

    private static FighterCharacter Taught(FighterCharacter c, string path)
    {
        var all = new System.Text.Json.Nodes.JsonObject { [c.Id] = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path)) };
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

    /// <summary>団体の武器を持った <paramref name="entered"/> に、案（<paramref name="taught"/>）が新しい名前の技へ付けた重みを戻す。無ければそのまま。</summary>
    internal static FighterCharacter WithOwnMoves(FighterCharacter entered, FighterCharacter taught)
    {
        const string key = nameof(WeaponStyle.TechniqueWeights);
        var known = FormSwordsman.FormNames(entered.Weapon!.Value);
        var own = taught.Education.WeaponBot?[key]?.AsObject().Where(p => entered.Moves.Flows.ContainsKey(p.Key) && !known.Contains(p.Key)).ToList() ?? [];
        if (own.Count == 0)
        {
            return entered;
        }

        var bot = entered.Education.WeaponBot?.DeepClone().AsObject() ?? [];
        var weights = bot[key]?.AsObject() ?? [];
        own.ForEach(p => weights[p.Key] = p.Value?.DeepClone());
        bot[key] = weights;
        return entered with { Education = entered.Education with { WeaponBot = bot } };
    }

    private static string Fight(Organization org, string? division, FighterCharacter who, FighterCharacter opponent, int seed, bool whoRed, string cand)
    {
        var (red, blue, entered) = OrgBouts.Enter(org, whoRed ? who : opponent, whoRed ? opponent : who, division);
        (red, blue) = whoRed ? (WithOwnMoves(red, who), blue) : (red, WithOwnMoves(blue, who));
        var techs = new List<Tech>();
        var result = TvScout.Run(RosterLeague.ContenderOf(red, blue.Id, null), RosterLeague.ContenderOf(blue, red.Id, null), red.Wear, blue.Wear, red.Weapon, blue.Weapon,
            MatchRules.Tv.Rounds, [seed], CircuitLeague.Speed, CircuitLeague.Fps, red, blue, referee: true, MatchRules.Tv.BreakSeconds, org.In(entered),
            (_, game) => Watch(game, whoRed ? 0 : 1, techs)).Single();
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
            techs,
        }, Json);
    }

    private static readonly JsonSerializerOptions Json = new(CircuitLeague.Json) { WriteIndented = false };

    /// <summary>歩ごとに両者の技の始まり・終わりと一本を見る。</summary>
    private static Action<float> Watch(BoxingGame game, int whoIndex, List<Tech> techs)
    {
        var sides = new[] { new Side(), new Side() };
        var calls = 0;
        return now =>
        {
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

    private sealed class Side
    {
        public SwordsmanBot? Bot { get; set; }
        public int Seen { get; set; }
        public bool Started { get; set; }
        public float? Start { get; set; }
        public float Ended { get; set; }
        public Tech? Now { get; set; }
    }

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
    }
}
