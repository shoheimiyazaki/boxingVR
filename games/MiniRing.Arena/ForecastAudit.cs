using System.Globalization;
using System.Numerics;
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

    public static readonly string[] OptionNames = ["who", "opponents", "seeds", "seconds", "strike-speed", "parallel", "out", "video", "fps"];

    /// <summary>1 歩の読み。</summary>
    /// <param name="Plain">今の読み（Forecast = false）で脅威を読んだ。</param>
    /// <param name="Forecast">予備動作の読み（Forecast = true）で脅威を読んだ。</param>
    /// <param name="Swing">そのうち振りかぶりからの軌道の読みだった。</param>
    /// <param name="State">ボットのしていたこと: strike（技の最中。守りは技を出していない間だけ）・block（刃を差し入れて受けている）・evade（守っているが刃は出さず足と頭だけ）・idle。</param>
    /// <param name="Pose">歩の終わりの形（守りの分け方に使う）。</param>
    /// <param name="Guess">守りは読みでなく見込みの打ち（<see cref="SwordDefense.Guess"/>）を守っていた。</param>
    internal readonly record struct ReadSample(bool Plain, bool Forecast, bool Swing, string? State, Pose? Pose = null, bool Guess = false);

    /// <summary>1 歩の終わりの、赤が感じた形（守りの分け方に使う）: 体の線・相手の刃と拳・自分の刃・守りの計画。</summary>
    internal readonly record struct Pose(Vector3 Origin, Vector3 Top, Vector3 Bottom, bool Blade, Vector3 Hilt, Vector3 Tip, Vector3 FistLeft, Vector3 FistRight,
        bool Held, Vector3 Grip, Vector3 GripTip, SwordsmanBot.GuardPlan? Plan, SwordDefense Defense, float Reach, RingLayout Ring, float PlanShortfall = float.NaN,
        Vector3 Move = default, Vector3 Step = default);

    /// <summary>
    /// 守っている最中（受け・外し）に受けた打ちの分け方（docs/WEAPON_DEFENSE.md §20.3）。
    /// hopeless = 守りを決めた時の自分の見積もり（読んだ線を計画どおりの体で迎える <see cref="WeaponDefense.PathShortfall"/> の深さ &gt; 0）でも外せなかった（予告が短い・足が遅い）、misread = 見積もりでは外せたが、計画どおり体を動かしても
    /// 実際の刃（拳）の通り道に残った（読み違い）、lagged = 計画どおり動けば外れていたが、体が計画ほど動かなかった（体が遅れた）。
    /// </summary>
    /// <param name="Class">hopeless・misread・lagged（守っていなかった打ちは "-"）。</param>
    /// <param name="Decided">この打ちの守りを決めてから当たるまで [s]。</param>
    /// <param name="Planned">計画の体のずれ（当たる時）[腕の長さ]。</param>
    /// <param name="Moved">実際の体のずれの、計画の向きの成分 [腕の長さ]。</param>
    /// <param name="PlanGap">計画どおり動いた体の線と、実際の刃（拳）の線のいちばん近い距離 [腕の長さ]（Margin より近ければ読み違い）。</param>
    /// <param name="BlockGap">受けていたなら、当たる直前の自分の刃と相手の刃（拳）のいちばん近い距離 [腕の長さ]。受けていなければ NaN。</param>
    /// <param name="Command">守りの間の歩く指令の、最初の計画の向きの成分の平均（1 = 歩く速さで計画の向き）。</param>
    /// <param name="Steady">守りの間の毎歩の計画の足の向きと、最初の計画の向きの cos の平均（1 = 変わらない）。</param>
    /// <param name="StartSpeed">守りを決めた時の体の速さの、計画の向きの成分 [m/s]（負 = 計画の逆へ流れている。技を捨てた直後の踏み込みの勢いなど）。</param>
    /// <param name="MeanSpeed">守りの間の体の速さの、計画の向きの成分の平均 [m/s]。</param>
    /// <param name="FromStrike">守りを決める直前（0.1 s 以内）に技の最中だった。</param>
    /// <param name="WalkSpeed">歩く速さ [m/s]。</param>
    /// <param name="PlanMove">最初の計画の足の指令の大きさ（1 = 歩く速さ）。</param>
    /// <param name="Striking">守りの計画がある歩のうち、技を続けていた（打ちの競りで打ち切らなかった）歩の割合。</param>
    /// <param name="Sprang">守りの間に脚のバネの一気の動き（<see cref="FighterCommand.Step"/>）を出した。</param>
    internal readonly record struct GuardMiss(string Class, float Decided, float Planned, float Moved, float PlanGap, float BlockGap,
        float Command = float.NaN, float Steady = float.NaN, float StartSpeed = float.NaN, float MeanSpeed = float.NaN, bool FromStrike = false, bool Sprang = false, float WalkSpeed = float.NaN, float PlanMove = float.NaN, float Striking = float.NaN)
    {
        public static GuardMiss None { get; } = new("-", float.NaN, float.NaN, float.NaN, float.NaN, float.NaN);
    }

    /// <summary>受けた 1 打ち。</summary>
    internal sealed record Blow(string Opponent, int Seed, float Time, string Kind, string Zone, float Damage, float Range, float LeadPlain, float LeadForecast, bool SwingRead, string State, string StateAtRead,
        GuardMiss Guard = default)
    {
        /// <summary>読めた区分。武器を失って拳のボットに替わった後の打ちは "disarmed"（剣士の守りの読みの外）。</summary>
        public string Class => State == "disarmed" ? "disarmed" : LeadForecast < 0f && LeadPlain < 0f ? "unread" : LeadForecast > LeadPlain + Earlier ? "windup" : "motion";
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
        if (o.Get("video") is { } videoPath)
        {
            MakeVideo(who, opponents[0], seeds[0], seconds, o.Float("strike-speed", 10f, min: 0.5f), videoPath, o.Int("fps", 60, min: 10));
            return 0;
        }

        var strikeSpeed = o.Float("strike-speed", 10f, min: 0.5f);
        var parallel = o.Int("parallel", 2, min: 1);
        var jobs = seeds.SelectMany(seed => opponents.Select(opp => (Seed: seed, Opp: opp))).ToList();
        var results = new List<Blow>[jobs.Count];
        var reads = new (int Steps, int Plain, int Forecast, int Swing, int Conceded, int Striking, int Guarding, int Guessing)[jobs.Count];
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
    internal static (List<Blow> Blows, (int Steps, int Plain, int Forecast, int Swing, int Conceded, int Striking, int Guarding, int Guessing) Reads, RosterLeague.BoutOutcome Outcome) Audit(FighterCharacter who, FighterCharacter opp, int seed, float seconds, float strikeSpeed,
        Action<BoxingGame, float, string>? frame = null)
    {
        var samples = new List<ReadSample>();
        AuditControl? red = null;
        var blows = new List<(float Time, string Kind, string Zone, float Damage, float Range)>();
        var outcome = RosterLeague.RunBout(who, opp, seed, seconds, referee: true,
            mind: (inner, isRed) => isRed ? red = new AuditControl(inner, strikeSpeed, red) : inner,
            observe: (game, i) =>
            {
                samples.Add(red?.Last ?? default);
                frame?.Invoke(game, (i + 1) * StepDt, samples[^1].State ?? "idle");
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
            result.Add(new Blow(opp.Id, seed, time, kind, zone, damage, range, plain, forecast, swing, samples[at].State ?? "idle", first < 0f ? "-" : samples[readAt].State ?? "idle",
                Classify(samples, at, readAt, kind)));
        }

        var reads = (samples.Count, samples.Count(s => s.Plain), samples.Count(s => s.Forecast), samples.Count(s => s.Swing), red?.Conceded ?? 0,
            samples.Count(s => s.State == "strike"), samples.Count(s => s.State is "block" or "evade"), samples.Count(s => s.Guess));
        return (result, reads, outcome);
    }

    /// <summary>
    /// 守っている最中に受けた打ちを分ける（<see cref="GuardMiss"/>）。この打ちの守りを決めた歩（同じ <see cref="SwordsmanBot.GuardPlan.BlowStart"/> の守りが続いた歩のうち、
    /// この打ちを読み始めた歩 <paramref name="readAt"/> より後の最初。守りは途切れずに何秒も続くことがあるので、読み始めより前の計画は別の打ちへのもの）の
    /// 計画で、体の線を当たるまで動かし（足の遅れ・頭を振り切る時間・ロープは <see cref="WeaponDefense.BestStep"/> と同じ見積もり）、実際の刃（拳の打ちなら拳）の線との
    /// いちばん近い距離を測る。
    /// </summary>
    internal static GuardMiss Classify(List<ReadSample> samples, int at, int readAt, string kind)
    {
        if (samples[at].State is not ("evade" or "block") || samples[at].Pose is not { Plan: { } last } pose)
        {
            return GuardMiss.None;
        }

        var start = at;
        var earliest = Math.Max(readAt, at - (int)(LookBack / StepDt));
        while (start > earliest && samples[start - 1].Pose?.Plan is { } p && p.BlowStart == last.BlowStart)
        {
            start--;
        }

        var first = samples[start].Pose!.Value;
        var plan = first.Plan!.Value;
        var defense = pose.Defense;
        var reach = first.Reach;
        var weapon = kind.StartsWith("weapon", StringComparison.Ordinal);
        var planGap = float.MaxValue;
        for (var k = start; k <= at; k++)
        {
            var now = samples[k].Pose!.Value;
            var tau = (k - start) * StepDt;
            var shift = WeaponDefense.Reachable(first.Ring, first.Origin, plan.Move * (plan.WalkSpeed * MathF.Max(0f, tau - defense.StepDelay)), WeaponDefense.RopeMargin * reach);
            var lean = plan.HeadWorld * (defense.HeadTime > 0f ? MathF.Min(1f, tau / defense.HeadTime) : 1f);
            planGap = MathF.Min(planGap, Gap(now, weapon, first.Top + shift + lean, first.Bottom + shift));
        }

        var shiftAt = WeaponDefense.Reachable(first.Ring, first.Origin, plan.Move * (plan.WalkSpeed * MathF.Max(0f, ((at - start) * StepDt) - defense.StepDelay)), WeaponDefense.RopeMargin * reach);
        var planned = shiftAt with { Y = 0f };
        var moved = (pose.Origin - first.Origin) with { Y = 0f };
        var along = planned.LengthSquared() > 1e-8f ? Vector3.Dot(moved, Vector3.Normalize(planned)) : 0f;
        var block = float.NaN;
        if (samples[at].State == "block" && pose.Held)
        {
            block = float.MaxValue;
            for (var k = Math.Max(start, at - 3); k <= at; k++)
            {
                var now = samples[k].Pose!.Value;
                block = MathF.Min(block, Gap(now, weapon, now.Grip, now.GripTip));
            }

            block /= reach;
        }

        var cls = first.PlanShortfall > 0f ? "hopeless" : planGap < defense.Margin * reach ? "misread" : "lagged";
        // 足の運び: 計画の向き（最初の計画の足の向き。無ければ実際の計画のずれの向き）へ、指令・計画・体がどれだけ揃っていたか。
        var dirSource = plan.Move with { Y = 0f };
        var dir = dirSource.LengthSquared() > 1e-8f ? Vector3.Normalize(dirSource) : planned.LengthSquared() > 1e-8f ? Vector3.Normalize(planned) : Vector3.Zero;
        float command = 0f, steady = 0f, speed = 0f;
        var sprang = false;
        var striking = 0;
        var n = at - start + 1;
        for (var k = start; k <= at; k++)
        {
            var now = samples[k].Pose!.Value;
            command += Vector3.Dot(now.Move with { Y = 0f }, dir);
            var m = (now.Plan?.Move ?? Vector3.Zero) with { Y = 0f };
            steady += m.LengthSquared() > 1e-8f ? Vector3.Dot(Vector3.Normalize(m), dir) : 0f;
            sprang |= now.Step != Vector3.Zero;
            striking += samples[k].State == "strike" ? 1 : 0;
            speed += k > 0 && samples[k - 1].Pose is { } before ? Vector3.Dot((now.Origin - before.Origin) with { Y = 0f }, dir) / StepDt : 0f;
        }

        var startSpeed = start > 0 && samples[start - 1].Pose is { } prev ? Vector3.Dot((first.Origin - prev.Origin) with { Y = 0f }, dir) / StepDt : float.NaN;
        var fromStrike = Enumerable.Range(Math.Max(0, start - 6), Math.Min(6, start)).Any(k => samples[k].State == "strike");
        return new GuardMiss(cls, n * StepDt, planned.Length() / reach, along / reach, planGap / reach, block,
            command / n, steady / n, startSpeed, speed / n, fromStrike, sprang, plan.WalkSpeed, (plan.Move with { Y = 0f }).Length(), striking / (float)n);

        // 相手の刃（拳の打ちなら近い方の拳）の線と、線分 ab のいちばん近い距離 [m]。
        static float Gap(Pose now, bool weapon, Vector3 a, Vector3 b) =>
            weapon && now.Blade ? WeaponDefense.Nearest(now.Hilt, now.Tip, a, b).Gap
            : MathF.Min(Vector3.Distance(now.FistLeft, WeaponDefense.ClosestOnSegment(now.FistLeft, a, b)), Vector3.Distance(now.FistRight, WeaponDefense.ClosestOnSegment(now.FistRight, a, b)));
    }

    /// <summary>
    /// 1 試合（<paramref name="opp"/>・<paramref name="seed"/>）を、監査と同じ試合のまま動画に撮る（<c>--video</c>）。先に 1 度回して受けた打ちを分け、2 度目に撮りながら、
    /// 赤の行に赤のしていること、青の行に近くの受けた打ち（当たる 1 秒前から 0.6 秒後まで）の分け方・守りを決めてからの時間・計画と実際の体のずれを書く。
    /// </summary>
    private static void MakeVideo(FighterCharacter who, FighterCharacter opp, int seed, float seconds, float strikeSpeed, string path, int fps)
    {
        var (blows, _, _) = Audit(who, opp, seed, seconds, strikeSpeed);
        foreach (var b in blows)
        {
            Console.Error.WriteLine(string.Create(Inv, $"  {b.Time:0.000} {b.Kind} {b.Zone} {b.Damage:0.0} {b.State} {b.Class} | {b.Guard.Class} {b.Guard.Decided:0.000} {b.Guard.Planned:0.00} {b.Guard.Moved:0.00}"));
        }

        new SparVideo(1920, 1080, fps).MakeCustom($"守りの監査: 赤 {who.Id}（剣士の守り）対 青 {opp.Id}・種 {seed}", step =>
        {
            Audit(who, opp, seed, seconds, strikeSpeed, (game, t, state) =>
            {
                var near = blows.Where(b => b.Time > t - 0.6f && b.Time < t + 1f).OrderBy(b => MathF.Abs(b.Time - t)).FirstOrDefault();
                step(game, t, string.Create(Inv, $"{t:0.00} s  赤（守り）: {StateWord(state)}"), near is null ? "" : Describe(near));
            });
            return string.Create(Inv, $"{blows.Count} blows");
        }, null, path, Console.Error);

        static string StateWord(string state) => state switch { "strike" => "技の最中", "block" => "受け", "evade" => "外し（足と頭）", _ => "構え" };

        static string Describe(Blow b)
        {
            var head = string.Create(Inv, $"{b.Time:0.00} s に {b.Zone} {b.Damage:0}: ");
            return b.Guard.Class switch
            {
                "hopeless" => head + string.Create(Inv, $"気づいた時にはもう外せない（{b.Guard.Decided:0.00} s 前に守りを決めた。予備動作なら {MathF.Max(0f, b.LeadForecast):0.00} s 前に読めた）"),
                "misread" => head + string.Create(Inv, $"読み違い: 計画どおり動いても刃の道に残る（体のずれ 計画 {b.Guard.Planned:0.00}・実際 {b.Guard.Moved:0.00} 腕）"),
                "lagged" => head + string.Create(Inv, $"体が遅れた: 計画どおりなら外れた（体のずれ 計画 {b.Guard.Planned:0.00}・実際 {b.Guard.Moved:0.00} 腕）"),
                _ => head + (b.State == "strike" ? "技の最中（守りは動いていない）" : b.Class == "disarmed" ? "武器を失って素手" : b.Class == "unread" ? "読めなかった" : "構えのまま"),
            };
        }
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

    private static string Report(string who, List<FighterCharacter> opponents, List<int> seeds, float seconds, float strikeSpeed, List<Blow> blows, (int Steps, int Plain, int Forecast, int Swing, int Conceded, int Striking, int Guarding, int Guessing)[] reads)
    {
        var text = new StringBuilder();
        text.AppendLine(Inv, $"forecastaudit {who}: opponents {string.Join(',', opponents.Select(c => c.Id))}; seeds {string.Join(',', seeds)}; {seconds:0} s; strike speed {strikeSpeed:0.#} arm/s");
        text.AppendLine(Inv, $"look back {LookBack} s, gap {Gap} s, windup = forecast read at least {Earlier} s earlier than the plain read");
        var steps = reads.Sum(r => r.Steps);
        text.AppendLine(Inv, $"steps with a read: plain {Share(reads.Sum(r => r.Plain), steps)}, forecast {Share(reads.Sum(r => r.Forecast), steps)}, of which a windup (swing) {Share(reads.Sum(r => r.Swing), steps)}; techniques conceded (race) {reads.Sum(r => r.Conceded)}");
        text.AppendLine(Inv, $"steps striking {Share(reads.Sum(r => r.Striking), steps)}, guarding {Share(reads.Sum(r => r.Guarding), steps)}, of which on a guess (SwordDefense.Guess) {Share(reads.Sum(r => r.Guessing), steps)}");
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

        GuardTable(text, blows);
        text.AppendLine("blows (opponent seed time kind zone damage range[arm] leadPlain leadForecast swing stateAtContact stateAtFirstRead class | guard decided planned moved planGap blockGap):");
        foreach (var b in blows.OrderBy(b => b.Opponent).ThenBy(b => b.Seed).ThenBy(b => b.Time))
        {
            text.AppendLine(Inv, $"  {b.Opponent} {b.Seed} {b.Time:0.000} {b.Kind} {b.Zone} {b.Damage:0.00} {b.Range:0.00} {b.LeadPlain:0.000} {b.LeadForecast:0.000} {(b.SwingRead ? 1 : 0)} {b.State} {b.StateAtRead} {b.Class} | {b.Guard.Class} {b.Guard.Decided:0.000} {b.Guard.Planned:0.00} {b.Guard.Moved:0.00} {b.Guard.PlanGap:0.00} {b.Guard.BlockGap:0.00}");
        }

        return text.ToString();
    }

    private static void Table(StringBuilder text, string title, List<Blow> blows)
    {
        var damage = blows.Sum(b => b.Damage);
        text.AppendLine(Inv, $"{title}: {blows.Count} blows, damage {damage:0.0}");
        foreach (var cls in new[] { "windup", "motion", "unread", "disarmed" })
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

    /// <summary>守っている最中に受けた打ちの分け方の表（受け・外しごと）。</summary>
    private static void GuardTable(StringBuilder text, List<Blow> blows)
    {
        text.AppendLine("blows taken while guarding (hopeless = own estimate could not clear; misread = the planned move would still meet the actual blade; lagged = the plan cleared it but the body fell short):");
        foreach (var state in new[] { "evade", "block" })
        {
            var part = blows.Where(b => b.State == state && b.Guard.Class != "-").ToList();
            var damage = part.Sum(b => b.Damage);
            text.AppendLine(Inv, $"  {state}: {part.Count} blows, damage {damage:0.0}");
            foreach (var cls in new[] { "hopeless", "misread", "lagged" })
            {
                var c = part.Where(b => b.Guard.Class == cls).ToList();
                if (c.Count == 0)
                {
                    text.AppendLine(Inv, $"    {cls,-8}    0");
                    continue;
                }

                var planned = c.Average(b => b.Guard.Planned);
                var moved = c.Average(b => b.Guard.Moved);
                var blockText = state == "block" ? string.Create(Inv, $", own blade within 0.1 arm of theirs {Share(c.Count(b => b.Guard.BlockGap < 0.1f), c.Count)}") : string.Empty;
                var timed = c.Where(b => b.Guard.Decided >= 0.15f).ToList();
                var feet = timed.Count == 0 ? string.Empty : string.Create(Inv,
                    $"\n             decided >= 0.15 s ({timed.Count}): command along the plan {timed.Average(b => b.Guard.Command):0.00} walk, plan steady {timed.Average(b => b.Guard.Steady):0.00}, " +
                    $"body speed along the plan at the decision {timed.Where(b => !float.IsNaN(b.Guard.StartSpeed)).Select(b => b.Guard.StartSpeed).DefaultIfEmpty(0f).Average():0.00} m/s, mean {timed.Average(b => b.Guard.MeanSpeed):0.00} m/s, " +
                    $"plan move {timed.Average(b => b.Guard.PlanMove):0.00} walk, walk speed {timed.Average(b => b.Guard.WalkSpeed):0.00} m/s, right after a technique {Share(timed.Count(b => b.Guard.FromStrike), timed.Count)}, spring step {Share(timed.Count(b => b.Guard.Sprang), timed.Count)}, still striking {timed.Average(b => b.Guard.Striking):P0} of the steps");
                text.AppendLine(Inv, $"    {cls,-8} {c.Count,4} ({Share(c.Count, part.Count)}), damage {c.Sum(b => b.Damage),6:0.0} ({Share(c.Sum(b => b.Damage), damage)}), decided {c.Average(b => b.Guard.Decided):0.000} s before, " +
                    $"planned shift {planned:0.00} arm, moved {moved:0.00} arm, plan gap {c.Average(b => b.Guard.PlanGap):0.00} arm{blockText}; zones {string.Join(' ', c.GroupBy(b => b.Zone).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}"))}{feet}");
            }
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

        /// <summary>武器を失ったら拳のボットへ替える包み。替わった後は剣士のボットが読まれず、守りの状態が止まったまま残るので、監査から外す。</summary>
        private readonly DisarmedFallback? _fallback = FindFallback(inner);

        public ReadSample Last { get; set; } = previous?.Last ?? default;

        /// <summary>このラウンドまでに打ちの競りで捨てた技の数（<see cref="SwordsmanBot.Conceded"/>、ラウンドごとに作り直されたボットの和）。</summary>
        public int Conceded => (_bot?.Conceded ?? 0) + (previous?.Conceded ?? 0);

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            if (_bot is not null && _fallback is { Disarmed: true })
            {
                var fists = inner.Read(sense, dt);
                Last = Last with { State = "disarmed", Pose = null };
                return fists;
            }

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
                var (top, bottom) = WeaponDefense.BodyLine(sense);
                var weapon = sense.SelfWeapon;
                var blade = sense.OpponentBlade;
                var pose = new Pose(sense.Self.Origin, top, bottom, blade.Present, blade.Hilt, blade.Tip, sense.OpponentLeft.Position, sense.OpponentRight.Position,
                    weapon.Held, weapon.Grip, weapon.Grip + (weapon.Blade * weapon.Reach), _bot.Defending ? _bot.Plan : null, _bot.Defense, sense.ArmReach, sense.Arena,
                    _bot.Defending && _bot.Plan is { } plan ? WeaponDefense.PathShortfall(sense, plan.Threat, _bot.Defense, plan.Move, plan.Head, plan.WalkSpeed).Max : float.NaN,
                    command.MoveWorld, command.Step);
                Last = Last with { State = _bot.Striking ? "strike" : _bot.Blocking ? "block" : _bot.Defending ? "evade" : "idle", Pose = pose, Guess = _bot.Guessing && _bot.Defending };
            }

            return command;
        }

        public void OnPunchLanded(Hand hand, float damage) => inner.OnPunchLanded(hand, damage);

        public void OnPunchTaken(in HitEvent hit) => inner.OnPunchTaken(hit);

        public void CarryOver(IFighterControl previousControl) => inner.CarryOver(previousControl is AuditControl a ? a.Inner : previousControl);

        private IFighterControl Inner => inner;

        /// <summary>包み（脳・倒れた相手への攻め・組み技）を、操作元の型の欄をたどってほどき、中の剣士を探す（道具だけの近道）。</summary>
        private static DisarmedFallback? FindFallback(IFighterControl control)
        {
            for (var depth = 0; depth < 8; depth++)
            {
                if (control is DisarmedFallback fallback)
                {
                    return fallback;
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
