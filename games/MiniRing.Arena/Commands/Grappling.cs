using System.Globalization;
using MiniRing.Arena;
using MiniRing.Bots;

/// <summary>組み技・投げ・倒れた相手への攻めのドリル。</summary>
internal partial class Program
{
    // 投げ技の練習（docs/GRAPPLING.md §15）: 教科書の技の経路を少しずつ変えて、良くなったら採る。
    private static int PracticeLabCommand(Options o)
    {
        var logPath = o.Get("log");
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + Environment.NewLine);
            }
        }

        foreach (var name in o.List("only", ["seoi-nage"]))
        {
            new PracticeLab(o.Int("seed", 1), Log).Run(MiniRing.Bots.GrappleBook.Jujutsu.Technique(name), o.Int("candidates", 20, min: 1), o.Int("bouts", 2, min: 1),
                o.Float("seconds", 16.78f, min: 1f), o.Int("validate", 301), o.Float("sigma", 0.06f, min: 0.001f));
        }

        return 0;
    }

    // 背負い投げを鍛える（docs/GRAPPLING.md §11）。
    private static int SeoiLabCommand(Options o)
    {
        var logPath = o.Get("log");
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + Environment.NewLine);
            }
        }

        if (o.Get("reference") == "train")
        {
            new SeoiLab(o.Int("seed", 1), Log).TrainToReference(o.Int("candidates", 24, min: 1), o.Int("bouts", 2, min: 1), o.Float("seconds", 16.78f, min: 1f), o.Int("validate", 101));
            return 0;
        }

        if (o.Get("reference") == "yes")
        {
            var technique = MiniRing.Bots.GrappleBook.Jujutsu.Technique("seoi-nage");
            foreach (var victim in o.List("victims", ["stand", "champion"]))
            {
                SeoiReference.Run(technique, victim, o.Int("validate", 101), o.Int("bouts", 4, min: 1), o.Float("seconds", 20.14f, min: 1f), Log);
            }

            return 0;
        }

        if (o.Get("compare") == "yes")
        {
            var p0 = SeoiLab.Params.Initial;
            new SeoiLab(o.Int("seed", 1), Log).Compare([
                ("深さ 0.85", p0 with { Depth = 0.845f }), ("深さ 0.42", p0), ("深さ 0.14", p0 with { Depth = 0.141f }), ("深さ -0.14", p0 with { Depth = -0.141f })],
                o.Int("validate", 101), o.Int("bouts", 2, min: 1), o.Float("seconds", 16.78f, min: 1f));
            return 0;
        }

        new SeoiLab(o.Int("seed", 1), Log).Train(o.Int("candidates", 24, min: 1), o.Int("bouts", 2, min: 1), o.Float("seconds", 16.78f, min: 1f), o.Int("validate", 101));
        return 0;
    }

    // 揺さぶりのドリル（docs/GRAPPLING.md §9。2026-11-19 に rhythmlab から改名: master の rhythmlab は間の層の測り）。
    private static int SwayLabCommand(Options o)
    {
        var logPath = o.Get("log");
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + Environment.NewLine);
            }
        }

        static float F(string v) => float.Parse(v, CultureInfo.InvariantCulture);
        new SwayLab(o.Int("bouts", 2, min: 1), o.Float("seconds", 25.18f, min: 1f), o.Int("seed", 1), Log)
            .Run([.. o.List("hz", ["0", "0.447", "0.596", "0.894", "1.19", "1.49", "1.79"]).Select(F)], [.. o.List("ki", ["0", "3"]).Select(F)], o.Int("cycles", 3, min: 1), o.Float("push", 0.25f, min: 0f));
        return 0;
    }

    // 姿勢のモデルの比べもの（docs/GRAPPLING.md §7）。
    private static int BalanceLabCommand(Options o)
    {
        var logPath = o.Get("log");
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + "\n");
            }
        }

        new BalanceLab(o.Int("seed", 1), Log).Run(o.List("only", []));
        return 0;
    }

    // 組み技のドリル: 柔術家が 1 つの技だけを受けにかけ続け、投げ・掴めず・取りの転倒・受けの肘の荷重と靭帯を数える（docs/GRAPPLING.md）。
    private static int ThrowLabCommand(Options o)
    {
        var logPath = o.Get("log");
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + "\n");
            }
        }

        var techniques = o.List("only", [.. MiniRing.Bots.GrappleBook.Jujutsu.Techniques.Select(t => t.Name)]);
        if (o.Get("video") is { } video)
        {
            // 1 つの技だけをかけ続ける柔術家（青、素手）と、構えて立つ受け（赤）を撮る。
            var only = techniques[0];
            var book = MiniRing.Bots.GrappleBook.Jujutsu with { Rate = 29.8f };
            var victim = o.List("victims", ["stand"])[0];
            var red = new Contender(victim, s => ThrowLab.Victim(victim, s));
            var blue = new Contender("jujutsu", s => new MiniRing.Bots.JujutsuBot(new MiniRing.Bots.Closer(), book, s, only: only));
            var output = Path.GetFullPath(video);
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            new VideoMaker(o.Int("width", 1280, min: 160), o.Int("height", 720, min: 90), 30, speed: o.Float("speed", MiniRing.GameSpeed.Standard, min: 0.1f))
                .Make(red, blue, o.Int("seed", 1), o.Float("seconds", 12f, min: 1f), output, Console.Out, blueWear: MiniRing.Weapons.HandWear.None);
            return 0;
        }

        new ThrowLab(o.Int("bouts", 2, min: 1), o.Float("seconds", 33.57f, min: 1f), o.Int("seed", 1), Log, o.Get("trace") == "yes")
            .Run(techniques, o.List("victims", ["stand", "champion"]));
        return 0;
    }

    // 倒れた相手への攻めのドリル: 受け手を気絶させて倒したまま、攻め手が 1 つの技を選んで打ち下ろす（鉄槌 hammer・突き下ろし thrust・踏みつけ stomp）。
    // VFC の名簿の組で、倒れてから死・起き上がり・ゴングまでの時間（docs/BOT_PDCA.md「VFC の倒れた相手への攻め」）。--out に 1 試合 1 行の JSON。
    // --compare 前.jsonl,後.jsonl で要約と、同じ組・同じ種の対の比べ（--confirm yes なら docs/arena/confirm.jsonl に残す）。--shard k/n で n 個のプロセスに分ける。
    private static int GroundTimeCommand(Options o)
    {
        var logPath = o.Get("log");
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + "\n");
            }
        }

        if (o.Get("compare") is { } compare)
        {
            var files = compare.Split(',');
            if (files.Length != 2)
            {
                throw new ArgumentException("--compare は 前.jsonl,後.jsonl の 2 つです。");
            }

            var labels = o.List("labels", ["before", "after"]);
            var before = GroundTime.Read(files[0]);
            var after = GroundTime.Read(files[1]);
            Log(GroundTime.SummaryHeader);
            Log(GroundTime.Summary(labels[0], before));
            Log(GroundTime.Summary(labels[1], after));
            Log("");
            Log($"- {labels[0]} の攻め: {GroundTime.MoveCounts(before)}");
            Log($"- {labels[1]} の攻め: {GroundTime.MoveCounts(after)}");
            var (seconds, finished, n) = GroundTime.Compare(before, after);
            Log($"- 最初の攻められる場面（両方の版で場面があった {n} 試合を同じ組・同じ種で対に、A = {labels[1]}、B = {labels[0]}）");
            Log($"  - 倒れてから終わるまで [s]: {seconds}");
            Log($"  - 死で終わった割合: {finished}");
            Log($"- 3 秒を超えて倒れていた場面: {labels[0]} {GroundTime.LongDowns(before)} / {labels[1]} {GroundTime.LongDowns(after)}");
            var (killed, floor, bouts) = GroundTime.CompareBouts(before, after);
            Log($"- 試合ごと（{bouts} 試合を同じ組・同じ種で対に）");
            Log($"  - 倒れた相手が倒れたまま死んで決着: {killed}");
            Log($"  - 相手が倒れていた秒の合計: {floor}");
            if (after.Any(b => b.Chances is not null) && before.Any(b => b.Chances is not null))
            {
                Log("");
                Log(GroundTime.ChanceHeader);
                Log(GroundTime.ChanceSummary(labels[0], before));
                Log(GroundTime.ChanceSummary(labels[1], after));
                var (share, first, nc) = GroundTime.CompareChances(before, after);
                Log($"- チャンスのあった試合ごと（{nc} 試合を同じ組・同じ種で対に）");
                Log($"  - チャンスのうち倒した割合: {share}");
                Log($"  - 最初のチャンスが終わるまでの秒（短いほど早く決めた）: {first}");
                if ((o.Get("confirm") ?? "no") == "yes")
                {
                    var seeds2 = after.Select(b => b.Seed).Distinct().Order().ToList();
                    var d2 = new Dictionary<string, string> { ["bouts"] = nc.ToString(CultureInfo.InvariantCulture) };
                    ConfirmLog.Append("groundtime", "チャンスのうち倒した割合（試合ごと）", labels[1], labels[0], seeds2, share, d2);
                    ConfirmLog.Append("groundtime", "最初のチャンスが終わるまでの秒", labels[1], labels[0], seeds2, first, d2);
                }
            }
            if ((o.Get("confirm") ?? "no") == "yes")
            {
                var seeds = after.Select(b => b.Seed).Distinct().Order().ToList();
                var detail = new Dictionary<string, string> { ["pairs"] = n.ToString(CultureInfo.InvariantCulture) };
                ConfirmLog.Append("groundtime", "VFC: 倒れてから終わるまでの秒（最初の攻められる場面）", labels[1], labels[0], seeds, seconds, detail);
                ConfirmLog.Append("groundtime", "VFC: 最初の攻められる場面が死で終わった割合", labels[1], labels[0], seeds, finished, detail);
                ConfirmLog.Append("groundtime", "VFC: 倒れた相手が倒れたまま死んで決着した試合の割合", labels[1], labels[0], seeds, killed, detail);
                ConfirmLog.Append("groundtime", "VFC: 試合ごとの、相手が倒れていた秒の合計", labels[1], labels[0], seeds, floor, detail);
            }

            return 0;
        }

        if (o.Get("finish-practice") is { } finishId)
        {
            // フィニッシュの練習: --finish-practice id [--victims a,b,c --seeds 2,3 --hold-victims d,e --hold-seeds 102,103 --gens 6 --lambda 10 --seconds 10 --parallel 4]
            static IReadOnlyList<int> Ints2(IReadOnlyList<string> s) => [.. s.Select(x => int.Parse(x, CultureInfo.InvariantCulture))];
            var wvc = FinishPractice.Victims.Where(v => v != finishId).ToList();
            new FinishPractice(Log, o.Int("parallel", 1, min: 1)).Practice(finishId,
                o.List("victims", wvc.Take(4).ToList()), Ints2(o.List("seeds", ["2", "3", "6", "7"])),
                o.List("hold-victims", wvc.Skip(4).ToList()), Ints2(o.List("hold-seeds", ["102", "103", "104", "105"])),
                o.Int("gens", 6, min: 1), o.Int("lambda", 10, min: 4), o.Float("seconds", 10f, min: 2f), o.Int("seed", 1), o.Get("out") ?? $"{finishId}.finish.json");
            return 0;
        }

        if (o.Get("finish") is { } finishIds)
        {
            // フィニッシュのドリルの表: --finish a,b --victims c,d --seeds 2,3 --seconds 10
            var seconds2 = o.Float("seconds", 10f, min: 2f);
            foreach (var id in finishIds.Split(','))
            {
                var runs = o.List("victims", ["marcus", "ramon"]).Where(v => v != id).SelectMany(v => o.List("seeds", ["2", "3"]).Select(s => FinishChance.Run(id, v, int.Parse(s, CultureInfo.InvariantCulture), seconds2))).ToList();
                Log(string.Create(CultureInfo.InvariantCulture, $"| {id} | {runs.Count} | 倒した {runs.Count(r => r.Downed)} | 中央値 {GroundTime.Median(runs.Where(r => r.Downed).Select(r => r.Seconds)):0.0} s | 平均 {runs.Average(r => r.Seconds):0.0} s | ダメージ {runs.Average(r => r.Damage):0.0} |"));
            }

            return 0;
        }

        if (o.Get("recheck") is { } recheckPath)
        {
            // 練習の結果を別の受け手・種で比べ直す: --recheck id.json --hold-victims a,b --hold-seeds 201,202 [--parallel 4]
            new GroundPractice(Log).Recheck(recheckPath, o.List("hold-victims", GroundTime.VfcRoster), [.. o.List("hold-seeds", ["201", "202", "203", "204"]).Select(x => int.Parse(x, CultureInfo.InvariantCulture))],
                o.Float("seconds", 12f, min: 2f), o.Int("parallel", 1, min: 1));
            return 0;
        }

        if (o.Get("practice") is { } practiceId)
        {
            // とどめの練習: --practice <id> --victims a,b,c --seeds 1 --hold-victims d,e --hold-seeds 101,102 --gens 8 --lambda 12 --seconds 12 --out <id>.json
            static IReadOnlyList<int> Ints(IReadOnlyList<string> s) => [.. s.Select(x => int.Parse(x, CultureInfo.InvariantCulture))];
            var others = GroundTime.VfcRoster.Where(v => v != practiceId).ToList();
            new GroundPractice(Log, o.Int("parallel", 1, min: 1)).Practice(practiceId,
                o.List("victims", others.Take(4).ToList()), Ints(o.List("seeds", ["1"])),
                o.List("hold-victims", others.Skip(4).ToList()), Ints(o.List("hold-seeds", ["101", "102"])),
                o.Int("gens", 8, min: 1), o.Int("lambda", 12, min: 4), o.Float("seconds", 12f, min: 2f), o.Int("seed", 1), null,
                o.Get("out") ?? $"{practiceId}.ground.json");
            return 0;
        }

        if (o.Get("drill") is { } drill)
        {
            // とどめのドリル: --drill 攻め手,... --victims 受け手,...（既定は攻め手どうしの残り）。
            var attackers = drill.Split(',');
            if (o.Get("video") is { } drillVideo)
            {
                FinishDrillVideo.Make(attackers[0], o.List("victims", ["gaston"])[0], int.Parse(o.List("seeds", ["1"])[0], CultureInfo.InvariantCulture), o.Float("seconds", 20f, min: 1f), drillVideo, Console.Out,
                    GroundPractice.Override(attackers[0], o.List("victims", ["gaston"])[0], (o.Get("teach") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(kv => kv.Split('=')).ToDictionary(kv => kv[0], kv => float.Parse(kv[1], CultureInfo.InvariantCulture))));
                return 0;
            }

            var victims = o.List("victims", GroundTime.VfcRoster);
            var drillSeeds = o.Seeds([1, 2]).ToList();
            var seconds = o.Float("seconds", 20f, min: 1f);
            Log($"## とどめのドリル（受け手は気を失って倒れたまま、檻・レフェリーなし、上限 {seconds:0} 秒、physics {MiniRing.Fighter.PhysicsVersion} logic {MiniRing.Bots.BoxerBot.LogicVersion}）");
            Log("");
            Log("| 攻め手 | 本 | 死 | 死までの中央値 [s] | 平均 [s]（死ななければ上限） | 打ち始め / 本 | 攻め手が倒れた / 本 | 攻め | 死因 |");
            Log("|---|---|---|---|---|---|---|---|---|");
            foreach (var attacker in attackers)
            {
                var teach = (o.Get("teach") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(kv => kv.Split('=')).ToDictionary(kv => kv[0], kv => float.Parse(kv[1], CultureInfo.InvariantCulture));
                var runs = victims.Where(v => v != attacker).SelectMany(v => drillSeeds.Select(s => FinishDrill.Run(attacker, v, s, seconds, GroundPractice.Override(attacker, v, teach)))).ToList();
                foreach (var r in runs)
                {
                    Console.Error.WriteLine(string.Create(CultureInfo.InvariantCulture, $"run {r.Attacker} {r.Victim} {r.Seed} {r.Killed} {r.Seconds:0.000} {r.Cells} {r.AttackerFalls}"));
                }

                var moves = runs.SelectMany(r => r.Moves).GroupBy(kv => kv.Key).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Key} {g.Sum(kv => kv.Value)}");
                var causes = runs.Where(r => r.Killed).GroupBy(r => r.Cause).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}");
                Log(string.Create(CultureInfo.InvariantCulture,
                    $"| {attacker} | {runs.Count} | {runs.Count(r => r.Killed)} ({runs.Average(r => r.Cells):0} cells) | {GroundTime.Median(runs.Where(r => r.Killed).Select(r => r.Seconds)):0.0} | {runs.Average(r => r.Seconds):0.0} | {runs.Average(r => r.Strikes):0.0} | {runs.Average(r => r.AttackerFalls):0.00} | {string.Join(", ", moves)} | {string.Join(", ", causes)} |"));
            }

            Log("");
            return 0;
        }

        var chars = o.List("chars", GroundTime.VfcRoster);
        var seedList = o.Seeds([1, 2]).ToList();
        var rounds = o.Int("rounds", MiniRing.MatchRules.Vfc.Rounds, min: 1);
        var (shard, shards) = o.Get("shard") is { } sh ? (int.Parse(sh.Split('/')[0], CultureInfo.InvariantCulture), int.Parse(sh.Split('/')[1], CultureInfo.InvariantCulture)) : (0, 1);
        var org = Organizations.Get(o.Get("org") ?? "vfc");
        var outPath = o.Get("out") ?? throw new ArgumentException("--out <file.jsonl> が要ります。");
        var jobs = GroundTime.Pairs(chars).SelectMany(p => seedList.Select(s => (p.Red, p.Blue, Seed: s))).Where((_, i) => i % shards == shard).ToList();
        foreach (var (red, blue, seed) in jobs)
        {
            var bout = GroundTime.Run(red, blue, seed, rounds, org, (o.Get("set") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(kv => kv.Split('=')).ToDictionary(kv => kv[0], kv => float.Parse(kv[1], CultureInfo.InvariantCulture)));
            File.AppendAllText(outPath, GroundTime.ToJson(bout) + "\n");
            var chances = bout.Episodes.Where(e => e.AttackerStanding).ToList();
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{red} vs {blue} seed {seed}: {bout.Finish} R{bout.Round} {bout.RoundTime:0.0}s  down {bout.Episodes.Count} chances {chances.Count} [{string.Join(' ', chances.Select(e => $"{e.Seconds:0.0}s/{e.End}/{e.Strikes}"))}]"));
        }

        return 0;
    }

    private static int GroundLabCommand(Options o)
    {
        var logPath = o.Get("log");
        void Log(string line)
        {
            Console.WriteLine(line);
            if (logPath is not null)
            {
                File.AppendAllText(logPath, line + "\n");
            }
        }

        var style = o.Get("style") ?? "karate";
        var moves = o.List("moves", ["hammer", "thrust", "stomp"]);
        if (o.Get("char") is { } videoChar && o.Get("video") is { } weaponVideo)
        {
            var weaponOutput = Path.GetFullPath(weaponVideo);
            Directory.CreateDirectory(Path.GetDirectoryName(weaponOutput)!);
            GroundLab.VideoWeapon(videoChar, o.Get("victim") ?? "marcus", o.List("moves", ["kesa"])[0], o.Int("seed", 1), o.Float("seconds", 12f, min: 2f), weaponOutput, Console.Out,
                oneHand: o.Get("one-hand") == "yes", fight: o.Get("fight") == "yes", sideView: o.Get("side") == "yes");
            return 0;
        }

        if (o.Get("video") is { } video)
        {
            var output = Path.GetFullPath(video);
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            GroundLab.Video(style, moves[0], o.Int("seed", 1), o.Float("seconds", 12f, min: 2f), output, Console.Out);
            return 0;
        }

        var lab = new GroundLab(o.Int("bouts", 3, min: 1), o.Float("seconds", 20.14f, min: 2f), o.Int("seed", 1), Log);
        if (o.Get("char") is { } weaponChar)
        {
            lab.RunWeapon(weaponChar, o.Get("victim") ?? "marcus", o.List("moves", ["cut", "thrust", "kesa", "sweep", "juji", "sweep-cut"]), o.Get("one-hand") == "yes");
            return 0;
        }

        if (o.Get("practice") == "yes")
        {
            foreach (var move in moves)
            {
                if (move == "heel")
                {
                    lab.PracticeHeel(style, o.Int("candidates", 20, min: 1), o.Float("sigma", 0.08f, min: 0.001f), o.Int("validate", 301)); // 1 撃の威力を点にする
                    continue;
                }

                lab.Practice(style, move, o.Int("candidates", 20, min: 1), o.Float("sigma", 0.08f, min: 0.001f), o.Int("validate", 301));
            }

            return 0;
        }

        lab.Run(style, moves);
        return 0;
    }
}
