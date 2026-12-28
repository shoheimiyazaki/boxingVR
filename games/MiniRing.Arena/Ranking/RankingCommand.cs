using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using MiniRing.Arena.Circuit;
using MiniRing.Characters;

namespace MiniRing.Arena.Ranking;

/// <summary>
/// <c>rankleague</c> のコマンド（docs/RANKING.md）: generate（選手を種から作る）・run（ランキング戦）・fight（子のプロセス）・publish（結果の席を団体の記録へ）・
/// report（順位表と選手の表）・verify（1 試合を記録から再現）・climb（1 人を描画なしで勝ち抜かせる: <see cref="ClimbCommand"/>）。
/// </summary>
internal static class RankingCommand
{
    private const string FightersDir = "games/MiniRing.Arena/Ranking/fighters";
    private const string RosterDir = "games/MiniRing/Characters/roster";
    private const string StandingsFile = "standings.json";

    public static int Run(string[] argv)
    {
        if (argv.Length == 0)
        {
            throw new ArgumentException("rankleague の後に generate・run・publish・report・verify・climb のどれかを書いてください。");
        }

        var o = Options.Parse(argv[1..], "org", "league", "workers", "card", "shard", "of", "out", "bout", "limit", "fighter", "bouts", "seed", "store", "division", "update");
        if (argv[0] == "generate")
        {
            return Generate();
        }

        if (argv[0] == "run" && o.Get("org") == "all")
        {
            return RunAll(o);
        }

        var org = Organizations.Get(argv[0] == "fight" && o.Get("card") is { } card
            ? JsonSerializer.Deserialize<BoutCard>(File.ReadAllText(card), CircuitLeague.Json)!.Org : o.Get("org") ?? throw new ArgumentException("--org を渡してください。"));
        var league = new CircuitLeague(o.Get("league") ?? $"league/ranking/{org.Id}", RankingConfig.Of(org.Id), org) { Command = "rankleague" };
        return argv[0] switch
        {
            "run" => RunRanking(league, o),
            "fight" => CircuitCommand.Fight(league, o),
            "climb" => ClimbCommand.Run(league, o),
            "publish" => Publish(league),
            "report" => Report(league, o),
            "verify" => CircuitCommand.Verify(league, o),
            _ => throw new ArgumentException($"rankleague {argv[0]} は知りません。"),
        };
    }

    /// <summary>
    /// 全団体の選手を種から作り直す（同じ決まりなら同じファイル）。名簿・新人リーグ・ほかの団体の選手と id を重ねない。前に作った、もう出てこないファイルは消す。
    /// </summary>
    private static int Generate()
    {
        var taken = ReservedIds(".");
        Directory.CreateDirectory(FightersDir);
        var written = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in RankingConfig.Orgs)
        {
            var made = ProspectFactory.All(RankingConfig.Of(id), Organizations.Get(id), taken);
            foreach (var p in made)
            {
                var path = Path.Combine(FightersDir, $"{p.Character.Id}.json");
                if (!File.Exists(path) || !IsTrained(File.ReadAllText(path)))
                {
                    File.WriteAllText(path, p.Json);
                }

                taken.Add(p.Character.Id);
                written.Add(p.Character.Id);
            }

            Console.Error.WriteLine($"{id}: {made.Count} 人（武器 {made.Count(p => p.Character.Weapon is not null)} 人・{made.Select(p => p.Character.Weapon).Distinct().Count(w => w is not null)} 種）");
        }

        foreach (var stale in Directory.EnumerateFiles(FightersDir, "*.json").Where(p => !written.Contains(Path.GetFileNameWithoutExtension(p)) && !IsTrained(File.ReadAllText(p))).ToList())
        {
            File.Delete(stale); // このコマンドが作ったまま（鍛えていない）の物だけ
        }

        Console.Error.WriteLine($"→ {FightersDir}（{written.Count} 人。組み込みなのでビルドし直す）");
        return 0;
    }

    /// <summary>作った後に鍛えた選手か（育ちの記録に、種からの生成 <c>kind: generated</c> のほかの行がある）。作り直しで上書きも削除もしない。</summary>
    internal static bool IsTrained(string json)
        => System.Text.Json.Nodes.JsonNode.Parse(json)?["record"] is System.Text.Json.Nodes.JsonArray record && record.Any(r => (string?)r?["kind"] != "generated");

    /// <summary>全団体を子のプロセスで同時に回す（各団体の回の終わりの待ちを、ほかの団体が埋める）。--workers は全部の合計、--league は団体ごとのフォルダの親。</summary>
    private static int RunAll(Options o)
    {
        var workers = o.Int("workers", RankingConfig.Orgs.Count, min: RankingConfig.Orgs.Count);
        var runs = RankingConfig.Orgs.Select(id => (Org: id, Process: Process.Start(CircuitLeague.ChildProcess(ChildArguments(id, workers / RankingConfig.Orgs.Count, o.Get("league"), o.Get("limit"), o.Get("update"))))
            ?? throw new InvalidOperationException("子のプロセスを起こせません。"))).ToList();
        runs.ForEach(r => r.Process.WaitForExit());
        // 未処理の例外の終了コードは Windows では負なので、大小で比べない。
        var failed = runs.Where(r => r.Process.ExitCode != 0).ToList();
        failed.ForEach(r => Console.Error.WriteLine($"{r.Org} のランキング戦が失敗しました（終了コード {r.Process.ExitCode}）。"));
        return failed.Count > 0 ? 1 : 0;
    }

    internal static IReadOnlyList<string> ChildArguments(string org, int workers, string? league, string? limit, string? update = null) =>
    [
        "rankleague", "run", "--org", org, "--workers", workers.ToString(CultureInfo.InvariantCulture),
        .. league is null ? Array.Empty<string>() : ["--league", Path.Combine(league, org)],
        .. limit is null ? Array.Empty<string>() : ["--limit", limit],
        .. update is null ? Array.Empty<string>() : ["--update", update],
    ];

    /// <summary>記録の試合が、今回そうとする試合と同じ物か（選手・ファイル・種・ラウンド数・体と判断の版・団体の決まりと武器や型のデータ）。違えば続きに使えない。</summary>
    internal static bool SameBout(BoutSpec s, BoutRecord r) => r.Red == s.Red && r.Blue == s.Blue && r.RedHash == s.RedHash && r.BlueHash == s.BlueHash
        && r.Seed == s.Seed && r.Rounds == s.Rounds && r.Physics == Fighter.PhysicsVersion && r.Logic == Bots.BoxerBot.LogicVersion
        && r.Conditions == BoutConditions.Of(r.Org);

    /// <summary>ランキングの選手が使えない id: 名簿と、新人リーグの新人（<paramref name="root"/> = リポジトリの根）。</summary>
    internal static HashSet<string> ReservedIds(string root)
        => [.. CharacterRoster.All.Select(c => c.Id), .. Directory.EnumerateFiles(Path.Combine(root, "league/ivf/prospects"), "*.json").Select(p => Path.GetFileNameWithoutExtension(p)!)];

    private static int RunRanking(CircuitLeague league, Options o)
    {
        var workers = o.Int("workers", 1, min: 1);
        var limit = o.Int("limit", int.MaxValue, min: 4); // 試しに少ない人数で回すとき
        var commit = CircuitLeague.Commit();
        var update = o.Get("update") is not null;
        if (update)
        {
            SetAside(league);
        }

        var before = BoutLedger.Read(BeforePath(league), sameIds: true);
        if (!update && before.Count > 0 && league.Ledger().Count > 0)
        {
            throw new InvalidDataException($"{league.Root} は軽い更新の記録です。続きは --update yes、全部を回し直すなら記録を消してください。");
        }

        if (update && before.Count == 0)
        {
            if (league.Ledger().Count == 0 || !File.Exists(Path.Combine(league.Root, StandingsFile)))
            {
                throw new InvalidDataException($"{league.Root} に下敷きにする前の記録がありません。--update なしで全部を回してください。");
            }

            Console.Error.WriteLine($"{league.Org.LogoText}: 今の版で全部を回し終えた記録があるので、そのまま使います。");
            return Report(league, o);
        }

        var start = OrgStandings.Of(league.Org);
        var startPath = Path.Combine(league.Root, "start.json");
        if (File.Exists(startPath))
        {
            start = OrgStandings.FromJson(File.ReadAllText(startPath), league.Org, RankedPool.KnownIds); // 続きから: 始めの席は最初に回したときの物
        }
        else
        {
            Directory.CreateDirectory(league.Root);
            File.WriteAllText(startPath, start.ToJson());
        }

        var ranked = RankedPool.Ids.Select(id => RankedPool.Find(id)!).Where(c => c.Org == league.Org.Id);
        var pool = OrgBouts.Pool(league.Org, CharacterRoster.All.Concat(ranked));
        var entrants = pool.ToDictionary(p => p.Key, p =>
        {
            var champion = start.Divisions.First(d => d.Division == p.Key).Champion;
            return (IReadOnlyList<RankingEntrant>)[.. p.Value.OrderByDescending(c => c.Id == champion).Take(limit).Select(c =>
            {
                var (file, hash) = CharacterRoster.All.Any(r => r.Id == c.Id) ? league.Snapshot(FighterPackage.ManifestPath(RosterDir, c.Id), keepCopy: true)
                    : league.Snapshot(Path.Combine(FightersDir, $"{c.Id}.json"), keepCopy: false);
                return new RankingEntrant(c.Id, file, hash);
            })];
        });
        Console.Error.WriteLine($"{league.Org.LogoText}: {string.Join("・", entrants.Select(e => $"{e.Key} {e.Value.Count} 人"))}");
        var run = new RankingRun(league, start, (specs, tag) =>
        {
            var done = league.Ledger().ToDictionary(b => b.Id, StringComparer.Ordinal);
            var stale = specs.Where(s => done.TryGetValue(s.Id, out var r) && !SameBout(s, r)).ToList();
            if (stale.Count > 0)
            {
                throw new InvalidDataException($"記録の試合 {stale[0].Id} が今の条件（選手・種・ラウンド数・体と判断の版・決まりと技のデータ）と違います。続きには使えないので、記録 {league.LedgerPath} を新しく始めてください。");
            }

            var todo = specs.Where(s => !done.ContainsKey(s.Id)).ToList();
            var ran = league.Run(new BoutCard(league.Org.Id, commit, league.Config.Season.BreakSeconds, todo), workers, tag, TextWriter.Null);
            BoutLedger.Append(league.LedgerPath, ran);
            Console.Error.WriteLine($"{DateTime.Now:HH:mm:ss} {tag}: {specs.Count} 試合（回した {ran.Count}・KO {ran.Count(r => r.Method == "KO")}・引き分け {ran.Count(r => r.Winner is null)}）");
            var all = done.Values.Concat(ran).ToDictionary(b => b.Id, StringComparer.Ordinal);
            return [.. specs.Select(s => all[s.Id])];
        }, update ? before : null);
        var standings = run.Run(entrants) with
        {
            AsOf = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Basis = $"ランキング戦（docs/RANKING.md: {(update ? "軽い更新。前の成績を下敷きに近い強さどうし" : "全順位のトーナメント")} → 上位の総当たり → 王座戦、{league.Ledger().Count} 試合）。physics {Fighter.PhysicsVersion}・logic {Bots.BoxerBot.LogicVersion}",
        };
        File.WriteAllText(Path.Combine(league.Root, StandingsFile), standings.ToJson());
        if (Directory.Exists(league.WorkDir))
        {
            Directory.Delete(league.WorkDir, recursive: true); // 子のプロセスへ渡したカードと受け取った結果（記録に写した後）
        }

        return Report(league, o);
    }

    /// <summary>軽い更新の下敷き: 前までのランキング戦の全試合（古い順）。</summary>
    private static string BeforePath(CircuitLeague league) => Path.Combine(league.Root, "before.jsonl");

    /// <summary>今の版より前の記録を下敷きへ移す（始めの席も今の席から取り直す）。今の版の記録なら途中から続ける物なので触らない。</summary>
    internal static void SetAside(CircuitLeague league)
    {
        var ledger = league.Ledger();
        if (ledger.Count == 0)
        {
            return;
        }

        var current = ledger.Count(b => b.Physics == Fighter.PhysicsVersion && b.Logic == Bots.BoxerBot.LogicVersion);
        if (current == ledger.Count)
        {
            return;
        }

        if (current > 0)
        {
            throw new InvalidDataException($"{league.LedgerPath} に今の版と前の版の試合が混ざっています。");
        }

        BoutLedger.Append(BeforePath(league), ledger);
        File.Delete(league.LedgerPath); // 中身は上で下敷きへ写した
        File.Delete(Path.Combine(league.Root, "start.json"));
    }

    private static OrgStandings Result(CircuitLeague league)
        => OrgStandings.FromJson(File.ReadAllText(Path.Combine(league.Root, StandingsFile)), league.Org, RankedPool.KnownIds);

    private static int Publish(CircuitLeague league)
    {
        var path = $"games/MiniRing.Arena/Orgs/standings/{league.Org.Id}.json";
        File.WriteAllText(path, Result(league).ToJson());
        Console.Error.WriteLine($"→ {path}（組み込みなのでビルドし直す）");
        return 0;
    }

    private static int Report(CircuitLeague league, Options o)
    {
        var standings = Result(league);
        var ledger = league.Ledger();
        var career = BoutLedger.Read(BeforePath(league), sameIds: true).Concat(ledger).ToList(); // 戦績は、下敷きにした前の試合から数える
        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"# {league.Org.LogoText} ランキング（{standings.AsOf}）").AppendLine().AppendLine(standings.Basis);
        foreach (var division in league.Org.Divisions)
        {
            var seat = standings.For(division);
            sb.AppendLine().AppendLine(CultureInfo.InvariantCulture, $"## {division.Name}").AppendLine();
            sb.AppendLine("| 席 | 選手 | 国 | 体 | 教科書 | 装備 | 戦績 | 総当たり |").AppendLine("|---:|---|---|---|---|---|---|---|");
            var seats = (seat.Champion is { } c ? [("王者", c)] : Array.Empty<(string, string)>()).Concat(seat.Ranking.Select((id, i) => (string.Create(CultureInfo.InvariantCulture, $"{i + 1}"), id)));
            foreach (var (label, id) in seats)
            {
                var f = RankedPool.Find(id)!;
                var league16 = FighterTally.Of(id, ledger.Where(b => b.Kind == "roundrobin"), league.Org.Ranking);
                sb.AppendLine(CultureInfo.InvariantCulture, $"| {label} | {f.Name}（{id}） | {f.Country.Name} | {CharacterProfile.HeightOf(f.Build)} cm・{CharacterProfile.WeightOf(f.Build)} kg | {f.StyleName} | {f.EquipmentName} | {FighterTally.Of(id, career, league.Org.Ranking).Text} | {(league16.Bouts > 0 ? league16.Text : "—")} |");
            }
        }

        var path = o.Get("out") ?? Path.Combine(league.Root, "report.md");
        File.WriteAllText(path, sb.ToString());
        Console.WriteLine($"→ {path}");
        return 0;
    }
}
