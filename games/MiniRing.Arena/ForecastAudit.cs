using System.Globalization;
using System.Reflection;
using System.Text;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.Arena;

/// <summary>
/// 予備動作の読みの監査（<c>forecastaudit</c>、docs/WEAPON_DEFENSE.md §20 の (1)）: 名簿の剣士を赤にして相手と試合をさせ、赤が受けた打ちの 1 つずつについて、
/// 当たる前に (a) 予備動作の読み（<see cref="SwordDefense.Forecast"/> = true の <see cref="WeaponDefense.Read"/>）と (b) 今の読み（Forecast = false）が、
/// 何秒前から途切れずに脅威を読めていたかを並べる。打ちを「予備動作で早く読めた」「動きで読めた（予備動作で早まらない）」「読めなかった」に分ける。
/// 読みは、赤のボットの守りの値（教科書 ＋ 教育）で、赤が感じた同じ <see cref="FighterSense"/> から毎歩計算し直す。ボットへは何も渡さないので試合は変わらない（読むだけ）。
/// 赤のボットが実際に使う守りが Forecast かどうかは <c>--who</c> の教育のまま（予備動作の案のファイルを渡せば、その案の試合で数える）。
/// </summary>
internal static class ForecastAudit
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    /// <summary><see cref="RosterLeague.RunBout"/> の 1 歩 [s]（中で物理を 240 Hz で 4 回回す。読みはその 4 回のどれかで読めたら読めた）。</summary>
    private const float StepDt = 1f / 60f;

    /// <summary>当たる前に、この秒数まで遡って読みを探す [s]。刀の振りかぶりから打ちまでがおよそ 0.5〜0.8 s。</summary>
    private const float LookBack = 1.2f;

    /// <summary>読みの途切れをこの秒数まで同じ打ちの読みとみなす [s]（受けの <see cref="SwordDefense.HoldTime"/> と同じ桁）。</summary>
    private const float Gap = 0.1f;

    /// <summary>予備動作の読みが今の読みより、この秒数以上早ければ「予備動作で早く読めた」 [s]（反応の 1 段 ≈ 12 歩）。</summary>
    private const float Earlier = 0.05f;

    public static readonly string[] OptionNames = ["who", "opponents", "seeds", "seconds", "strike-speed", "parallel", "out"];

    /// <summary>1 歩の読み。</summary>
    /// <param name="Plain">今の読み（Forecast = false）で脅威を読んだ。</param>
    /// <param name="Forecast">予備動作の読み（Forecast = true）で脅威を読んだ。</param>
    /// <param name="Swing">そのうち振りかぶりからの軌道の読みだった。</param>
    /// <param name="State">ボットのしていたこと: strike（技の最中。守りは技を出していない間だけ）・block（刃を差し入れて受けている）・evade（守っているが刃は出さず足と頭だけ）・idle。</param>
    internal readonly record struct ReadSample(bool Plain, bool Forecast, bool Swing, string? State);

    /// <summary>受けた 1 打ち。</summary>
    internal sealed record Blow(string Opponent, int Seed, float Time, string Kind, string Zone, float Damage, float Range, float LeadPlain, float LeadForecast, bool SwingRead, string State, string StateAtRead)
    {
        public string Class => LeadForecast < 0f && LeadPlain < 0f ? "unread" : LeadForecast > LeadPlain + Earlier ? "windup" : "motion";
    }

    public static int Run(Options o)
    {
        ArgumentNullException.ThrowIfNull(o);
        var whoArg = o.Get("who") ?? throw new ArgumentException("--who に赤の剣士（名簿の id かキャラのファイル）を渡してください。");
        var who = whoArg.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || Directory.Exists(whoArg) ? CharacterRoster.LoadFile(whoArg) : CharacterRoster.Get(whoArg);
        var opponents = o.List("opponents", []).Select(CharacterRoster.Get).ToList();
        if (opponents.Count == 0)
        {
            throw new ArgumentException("--opponents に相手の名簿の id をカンマで区切って渡してください。");
        }

        var seeds = o.List("seeds", ["101", "102", "103", "104"]).Select(s => int.Parse(s, Inv)).ToList();
        var seconds = o.Float("seconds", 40f, min: 1f);
        var strikeSpeed = o.Float("strike-speed", 10f, min: 0.5f);
        var parallel = o.Int("parallel", 2, min: 1);
        var jobs = seeds.SelectMany(seed => opponents.Select(opp => (Seed: seed, Opp: opp))).ToList();
        var results = new List<Blow>[jobs.Count];
        var reads = new (int Steps, int Plain, int Forecast, int Swing, int Conceded)[jobs.Count];
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = parallel }, j =>
        {
            (results[j], reads[j], _) = Audit(who, jobs[j].Opp, jobs[j].Seed, seconds, strikeSpeed);
            Console.Error.WriteLine(string.Create(Inv, $"  {who.Id} vs {jobs[j].Opp.Id} seed {jobs[j].Seed}: {results[j].Count} blows taken"));
        });

        var text = Report(who.Id, opponents, seeds, seconds, strikeSpeed, results.SelectMany(r => r).ToList(), reads);
        Console.WriteLine(text);
        if (o.Get("out") is { } path)
        {
            File.WriteAllText(path, text);
        }

        return 0;
    }

    /// <summary>1 試合を回し、赤が受けた打ちと、読みのあった歩の数（全部・今の読み・予備動作の読み・そのうち振りかぶりの読み）と、試合の結果を返す。</summary>
    internal static (List<Blow> Blows, (int Steps, int Plain, int Forecast, int Swing, int Conceded) Reads, RosterLeague.BoutOutcome Outcome) Audit(FighterCharacter who, FighterCharacter opp, int seed, float seconds, float strikeSpeed)
    {
        var samples = new List<ReadSample>();
        AuditControl? red = null;
        var blows = new List<(float Time, string Kind, string Zone, float Damage, float Range)>();
        var outcome = RosterLeague.RunBout(who, opp, seed, seconds, referee: true,
            mind: (inner, isRed) => isRed ? red = new AuditControl(inner, strikeSpeed, red) : inner,
            observe: (game, i) =>
            {
                samples.Add(red?.Last ?? default);
                if (red is not null)
                {
                    red.Last = default;
                }

                var t = (i + 1) * StepDt;
                var gap = game.Player.ChestPosition - game.Cpu.ChestPosition;
                var range = MathF.Sqrt((gap.X * gap.X) + (gap.Z * gap.Z)) / game.Player.ArmReach;
                foreach (var hit in game.RecentHits)
                {
                    if (hit.Victim == game.Player)
                    {
                        blows.Add((t, hit.Kick ? "kick" : hit.Elbow ? "elbow" : "fist", hit.Zone.ToString(), hit.Damage, range));
                    }
                }

                foreach (var hit in game.WeaponHits)
                {
                    if (hit.Victim == game.Player)
                    {
                        blows.Add((t, "weapon:" + hit.Part, hit.Zone.ToString(), hit.Damage, range));
                    }
                }
            });

        var result = new List<Blow>();
        foreach (var (time, kind, zone, damage, range) in blows)
        {
            var at = Math.Min(samples.Count - 1, (int)MathF.Round(time / StepDt) - 1);
            var plain = Lead(samples, at, s => s.Plain);
            var forecast = Lead(samples, at, s => s.Forecast);
            var swing = Lead(samples, at, s => s.Swing) >= 0f;
            var first = MathF.Max(plain, forecast);
            var readAt = first < 0f ? at : Math.Max(0, at - (int)MathF.Round(first / StepDt) + 1);
            result.Add(new Blow(opp.Id, seed, time, kind, zone, damage, range, plain, forecast, swing, samples[at].State ?? "idle", first < 0f ? "-" : samples[readAt].State ?? "idle"));
        }

        var reads = (samples.Count, samples.Count(s => s.Plain), samples.Count(s => s.Forecast), samples.Count(s => s.Swing), red?.Conceded ?? 0);
        return (result, reads, outcome);
    }

    /// <summary>当たった歩から遡り、読みが途切れずに（<see cref="Gap"/> まで許す）続いていた最も早い時刻までの長さ [s]。当たる直前 <see cref="Gap"/> に読みが無ければ −1。</summary>
    private static float Lead(List<ReadSample> samples, int at, Func<ReadSample, bool> read)
    {
        var gapSteps = (int)(Gap / StepDt);
        var limit = Math.Max(0, at - (int)(LookBack / StepDt));
        var earliest = -1;
        var miss = 0;
        for (var i = at; i >= limit; i--)
        {
            if (read(samples[i]))
            {
                earliest = i;
                miss = 0;
            }
            else if (++miss > gapSteps)
            {
                break;
            }
        }

        return earliest < 0 ? -1f : (at - earliest + 1) * StepDt;
    }

    private static string Report(string who, List<FighterCharacter> opponents, List<int> seeds, float seconds, float strikeSpeed, List<Blow> blows, (int Steps, int Plain, int Forecast, int Swing, int Conceded)[] reads)
    {
        var text = new StringBuilder();
        text.AppendLine(Inv, $"forecastaudit {who}: opponents {string.Join(',', opponents.Select(c => c.Id))}; seeds {string.Join(',', seeds)}; {seconds:0} s; strike speed {strikeSpeed:0.#} arm/s");
        text.AppendLine(Inv, $"look back {LookBack} s, gap {Gap} s, windup = forecast read at least {Earlier} s earlier than the plain read");
        var steps = reads.Sum(r => r.Steps);
        text.AppendLine(Inv, $"steps with a read: plain {Share(reads.Sum(r => r.Plain), steps)}, forecast {Share(reads.Sum(r => r.Forecast), steps)}, of which a windup (swing) {Share(reads.Sum(r => r.Swing), steps)}; techniques conceded (race) {reads.Sum(r => r.Conceded)}");
        text.AppendLine();
        Table(text, "all blows taken", blows);
        foreach (var opp in opponents)
        {
            Table(text, "vs " + opp.Id, blows.Where(b => b.Opponent == opp.Id).ToList());
        }

        foreach (var kind in blows.Select(b => b.Kind.Split(':')[0]).Distinct().Order())
        {
            Table(text, "kind " + kind, blows.Where(b => b.Kind.Split(':')[0] == kind).ToList());
        }

        text.AppendLine("blows (opponent seed time kind zone damage range[arm] leadPlain leadForecast swing stateAtContact stateAtFirstRead class):");
        foreach (var b in blows.OrderBy(b => b.Opponent).ThenBy(b => b.Seed).ThenBy(b => b.Time))
        {
            text.AppendLine(Inv, $"  {b.Opponent} {b.Seed} {b.Time:0.000} {b.Kind} {b.Zone} {b.Damage:0.00} {b.Range:0.00} {b.LeadPlain:0.000} {b.LeadForecast:0.000} {(b.SwingRead ? 1 : 0)} {b.State} {b.StateAtRead} {b.Class}");
        }

        return text.ToString();
    }

    private static void Table(StringBuilder text, string title, List<Blow> blows)
    {
        var damage = blows.Sum(b => b.Damage);
        text.AppendLine(Inv, $"{title}: {blows.Count} blows, damage {damage:0.0}");
        foreach (var cls in new[] { "windup", "motion", "unread" })
        {
            var part = blows.Where(b => b.Class == cls).ToList();
            var leadF = part.Where(b => b.LeadForecast >= 0f).Select(b => b.LeadForecast).DefaultIfEmpty(0f).Average();
            var leadP = part.Where(b => b.LeadPlain >= 0f).Select(b => b.LeadPlain).DefaultIfEmpty(0f).Average();
            text.AppendLine(Inv, $"  {cls,-7} {part.Count,4} blows ({Share(part.Count, blows.Count)}), damage {part.Sum(b => b.Damage),7:0.0} ({Share(part.Sum(b => b.Damage), damage)}), " +
                $"lead forecast {leadF:0.000} s, plain {leadP:0.000} s");
            text.AppendLine(Inv, $"          at contact {States(part.Select(b => b.State), part.Count)}; at first read {States(part.Select(b => b.StateAtRead), part.Count)}");
        }

        text.AppendLine();
    }

    private static readonly string[] StateNames = ["strike", "block", "evade", "idle"];

    private static string States(IEnumerable<string> states, int count)
    {
        var list = states.ToList();
        return string.Join(' ', StateNames.Select(k => $"{k} {Share(list.Count(s => s == k), count)}"));
    }

    private static string Share(double part, double whole) => whole > 0 ? (part / whole).ToString("0%", Inv) : "-";

    /// <summary>
    /// 赤の操作元を包み、毎歩、同じ感覚から 2 通りの読み（予備動作あり・なし）を計算して残す。ボットへの入力・出力はそのまま。
    /// 守りの値はボットの中の剣士（<see cref="SwordsmanBot.Defense"/>）から。ラウンドで作り直されても、前の包みの記録の口を引き継ぐ。
    /// </summary>
    private sealed class AuditControl(IFighterControl inner, float strikeSpeed, AuditControl? previous) : IFighterControl
    {
        private readonly SwordsmanBot? _bot = Find(inner);

        public ReadSample Last { get; set; } = previous?.Last ?? default;

        /// <summary>このラウンドまでに打ちの競りで捨てた技の数（<see cref="SwordsmanBot.Conceded"/>、ラウンドごとに作り直されたボットの和）。</summary>
        public int Conceded => (_bot?.Conceded ?? 0) + (previous?.Conceded ?? 0);

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            if (_bot is not null)
            {
                var defense = _bot.Defense;
                var lines = WeaponDefense.Lines(sense, defense.WatchFists);
                var plain = WeaponDefense.Read(sense, lines, defense with { Forecast = false });
                var forecast = WeaponDefense.Read(sense, lines, defense with { Forecast = true, StrikeSpeed = defense.Forecast ? defense.StrikeSpeed : strikeSpeed });
                Last = new ReadSample(Last.Plain || plain is not null, Last.Forecast || forecast is not null, Last.Swing || forecast?.Swing is not null, Last.State);
            }

            var command = inner.Read(sense, dt);
            if (_bot is not null)
            {
                Last = Last with { State = _bot.Striking ? "strike" : _bot.Blocking ? "block" : _bot.Defending ? "evade" : "idle" };
            }

            return command;
        }

        public void OnPunchLanded(Hand hand, float damage) => inner.OnPunchLanded(hand, damage);

        public void OnPunchTaken(in HitEvent hit) => inner.OnPunchTaken(hit);

        public void CarryOver(IFighterControl previousControl) => inner.CarryOver(previousControl is AuditControl a ? a.Inner : previousControl);

        private IFighterControl Inner => inner;

        /// <summary>包み（脳・倒れた相手への攻め・組み技）を、操作元の型の欄をたどってほどき、中の剣士を探す（道具だけの近道）。</summary>
        private static SwordsmanBot? Find(IFighterControl control)
        {
            for (var depth = 0; depth < 8; depth++)
            {
                if (control is SwordsmanBot bot)
                {
                    return bot;
                }

                var next = control.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                    .Where(f => typeof(IFighterControl).IsAssignableFrom(f.FieldType)).Select(f => f.GetValue(control) as IFighterControl).FirstOrDefault(c => c is not null);
                if (next is null)
                {
                    return null;
                }

                control = next;
            }

            return null;
        }
    }
}
