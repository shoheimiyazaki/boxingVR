using System.Diagnostics;
using System.Globalization;
using MiniRing.Arena;

/// <summary>団体の計量・ランキング・王座。</summary>
internal partial class Program
{
    // 名簿の計量の表: weighin --org ivf
    private static int WeighInCommand(Options o)
    {
        var org = OrgOption(o) ?? Organization.Default;
        Console.Write(OrgBouts.WeighIn(org, OrgStandings.Of(org), MiniRing.Characters.CharacterRoster.All));
        return 0;
    }

    // 階級ごとの総当たりでランキングを決め直す（王者は王者のまま。空位は --crown on で 1 位が王者に）。
    //   rankings --org ivf [--division middle] [--seeds 1,2] [--rounds 5] [--break 10] [--crown on|off] [--out <standings.json>] [--report <file.md>]
    private static int RankingsCommand(Options o)
    {
        var org = OrgOption(o) ?? throw new ArgumentException($"--org を渡してください（{string.Join("・", Organizations.All.Keys)}）。");
        var seeds = o.Seeds([1]).ToList();
        var rounds = o.Int("rounds", MiniRing.MatchRules.Tv.Rounds, min: 1);
        var breakSeconds = o.Float("break", MiniRing.MatchRules.Tv.BreakSeconds, min: 1f);
        var crown = (o.Get("crown") ?? "on") switch
        {
            "on" => true,
            "off" => false,
            _ => throw new ArgumentException("--crown は on か off にしてください。"),
        };
        var only = o.Get("division") is { } id ? org.Division(id) : null;
        org = Organizations.Get(org.Id); // 部門を絞っても、組・記録は団体の全体で
        var standings = OrgStandings.Of(org);
        standings.RequireRosterOnly("rankings");
        var pool = OrgBouts.Pool(org, MiniRing.Characters.CharacterRoster.All);
        var report = new System.Text.StringBuilder();
        report.AppendLine(CultureInfo.InvariantCulture, $"# {org.LogoText} ランキング（{DateTime.Now:yyyy-MM-dd}）");
        report.AppendLine();
        var basis = string.Create(CultureInfo.InvariantCulture,
            $"階級ごとの総当たり（両コーナー × 種 {string.Join(",", seeds)}・{rounds}R・休み {breakSeconds:0} 秒）。physics {MiniRing.Fighter.PhysicsVersion}・logic {MiniRing.Bots.BoxerBot.LogicVersion}");
        report.AppendLine(basis);
        report.AppendLine();
        var watch = Stopwatch.StartNew();
        foreach (var division in org.Divisions.Where(d => only is null || d == only))
        {
            var fighters = pool[division.Id];
            Console.Error.WriteLine($"{division.Name}: {string.Join(", ", fighters.Select(f => f.Id))}");
            var bouts = OrgLeague.Play(org, fighters, seeds, rounds, breakSeconds, Console.Error);
            var table = OrgLeague.Table(org.Ranking, fighters, bouts);
            var seat = OrgLeague.Seat(standings.For(division), table, crown);
            standings = standings.WithSeat(seat); // 階級を移った選手は前の階級から外れる
            report.Append(OrgLeague.Report(org, division, table, seat, bouts));
        }

        standings = standings with { AsOf = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Basis = basis };
        var output = o.Get("out") ?? Path.Combine("games", "MiniRing.Arena", "Orgs", "standings", $"{org.Id}.json");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        File.WriteAllText(output, standings.ToJson());
        Console.Write(report.ToString());
        if (o.Get("report") is { } reportPath)
        {
            File.WriteAllText(reportPath, report.ToString());
        }

        Console.Error.WriteLine($"rankings done in {watch.Elapsed.TotalSeconds:0.0}s → {output}（組み込みの記録なので、使うにはビルドし直す）");
        return 0;
    }

    // 試合の結果で王座とランキングを動かす: title --org ivf --winner marcus --loser dmitri
    private static int TitleCommand(Options o)
    {
        var org = OrgOption(o) ?? throw new ArgumentException($"--org を渡してください（{string.Join("・", Organizations.All.Keys)}）。");
        var winner = Ranked(o.Get("winner") ?? throw new ArgumentException("--winner <キャラの id> を渡してください。"));
        var loser = Ranked(o.Get("loser") ?? throw new ArgumentException("--loser <キャラの id> を渡してください。"));
        static MiniRing.Characters.FighterCharacter Ranked(string id) => MiniRing.Arena.Ranking.RankedPool.Find(id) ?? throw new ArgumentException($"選手 '{id}' は名簿にもランキングの選手にもいません。");
        var (_, _, division) = OrgBouts.Enter(org, winner, loser);
        if (org.Ranking.MembersOnly && (winner.Org != org.Id || loser.Org != org.Id))
        {
            throw new ArgumentException($"{org.LogoText} の順位は所属の選手だけです（{winner.Id}: {winner.Org}、{loser.Id}: {loser.Org}）。");
        }

        var before = OrgStandings.Of(org);
        var after = before.AfterBout(division, winner.Id, loser.Id) with { AsOf = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) };
        var output = o.Get("out") ?? Path.Combine("games", "MiniRing.Arena", "Orgs", "standings", $"{org.Id}.json");
        File.WriteAllText(output, after.ToJson());
        var seat = after.For(division);
        Console.WriteLine($"{org.BeltName(division)}: 王者 {seat.Champion ?? "空位"}・ランキング {string.Join(" > ", seat.Ranking)} → {output}");
        return 0;
    }
}
