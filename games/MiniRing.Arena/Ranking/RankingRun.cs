using System.Globalization;
using System.Numerics;
using MiniRing.Arena.Circuit;

namespace MiniRing.Arena.Ranking;

/// <summary>ランキング戦に出る 1 人（ファイルとハッシュは記録に書く形）。</summary>
internal sealed record RankingEntrant(string Id, string File, string Hash);

/// <summary>
/// 団体のランキング戦（docs/RANKING.md）: 階級ごとに、王者を除く全員のトーナメント（<see cref="PlacementBracket"/>。2 の冪を超えた分は下のシードどうしの予選で絞る）→
/// 近い強さどうしの順位決定戦（<see cref="StrengthOrder"/>。ここまでの全試合の勝ち負けから強さの順を出し直しながら、決めた回数）→ 上位と王者の、両コーナーの総当たり → 1 位が王者でなければ王座戦。王座は王座戦でしか動かない。試合の回し方と記録は新人リーグと同じ（<see cref="CircuitLeague"/>）。
/// <paramref name="before"/>（前の記録、古い順）があれば軽い更新: トーナメントをせず、前の成績を下敷きに近い強さどうしの試合だけを足す（<see cref="UpdateRules"/>）。
/// 記録にある試合は回さずに読むので、途中で止まっても続きから進む。
/// </summary>
internal sealed class RankingRun(CircuitLeague league, OrgStandings start, Func<IReadOnlyList<BoutSpec>, string, IReadOnlyList<BoutRecord>> fight,
    IReadOnlyList<BoutRecord>? before = null)
{
    private const int Season = 1;

    private RankingRules Rules => league.Config.Ranking!;
    private UpdateRules? Update { get; } = before is null ? null
        : league.Config.Ranking!.Update ?? throw new InvalidDataException($"Orgs/ranking/{league.Org.Id}.json の ranking に update（軽い更新の決まり）がありません。");
    private int Finalists => Update?.RoundRobin ?? Rules.RoundRobin;

    /// <summary>全階級の結果の席。<paramref name="entrants"/> は階級ごとの出場者（王者を含む）。</summary>
    public OrgStandings Run(IReadOnlyDictionary<string, IReadOnlyList<RankingEntrant>> entrants)
    {
        var races = league.Org.Divisions.Where(d => entrants.GetValueOrDefault(d.Id) is { Count: > 0 }) // 本籍の選手がいない部門（全撲連の真剣之部）は、始めの席のまま
            .Select(d => new Race(d.Id, start.For(d), entrants[d.Id], league.Config.Seed, Update is { } u ? StrengthOrder.Fade(before!, u.OldWeight) : [])).ToList();
        var evt = 0;
        if (Update is null)
        {
            // 予選
            Stage(++evt, "prelim", Rules.BracketRounds, races, r => r.PrelimPairs, (r, results) => r.AfterPrelim([.. results.Select(Advancer)]));
            // トーナメント（階級ごとに回の数が違ってよい）
            while (races.Any(r => !r.Bracket.Done))
            {
                Stage(++evt, "bracket", Rules.BracketRounds, races, r => r.Bracket.Pairs, (r, results) => r.Bracket.Advance([.. results.Select(Advancer)]));
            }
        }

        // 順位決定戦: 全試合の勝ち負けから出した強さの順で、近い人どうし
        for (var k = 0; k < (Update?.PlacementRounds ?? Rules.PlacementRounds); k++)
        {
            var flip = k % 2 == 1;
            Stage(++evt, "placement", Rules.BracketRounds, races, r => StrengthOrder.Neighbours(r.Order, r.Before.Select(b => b.Bout).Concat(r.Bouts), flip), (_, _) => { });
        }

        // 総当たり（王者 + 上位）
        Stage(++evt, "roundrobin", Rules.RoundRobinRounds, races, r => RoundRobin(r.Finalists(Finalists)), (r, results) =>
            r.Final = [.. CircuitRules.Order(r.Finalists(Finalists).Select(id => FighterTally.Of(id, results, league.Org.Ranking)), id => (ulong)r.Finalists(Finalists).ToList().IndexOf(id)).Select(t => t.Id)]);
        // 王座戦（赤 = 王者）。空位なら 1 位と 2 位の王座決定戦。
        Stage(++evt, "title", Rules.TitleRounds, races, r => r.TitlePair is { } p ? [p] : [], (r, results) => r.Title = results.Count > 0 ? results[0] : null);
        var standings = start;
        foreach (var r in races)
        {
            standings = standings.WithSeat(r.Seat(Rules.Seats));
        }

        return standings;
    }

    /// <summary>勝ち上がる側: 引き分けなら与えたダメージの多い方、それも同じなら上のシード（赤）。</summary>
    internal static string Advancer(BoutRecord b) => b.WinnerId ?? (b.BlueDealt > b.RedDealt ? b.Blue : b.Red);

    /// <summary>両コーナーの総当たり。</summary>
    internal static IReadOnlyList<(string A, string B)> RoundRobin(IReadOnlyList<string> ids) => [.. ids.SelectMany(a => ids.Where(b => b != a).Select(b => (a, b)))];

    private void Stage(int evt, string kind, int rounds, IReadOnlyList<Race> races, Func<Race, IReadOnlyList<(string A, string B)>> pairs, Action<Race, IReadOnlyList<BoutRecord>> done)
    {
        var specs = races.Select(r => (Race: r, Specs: (IReadOnlyList<BoutSpec>)[.. pairs(r).Select((p, k) =>
        {
            var (red, blue) = (r.Entrant(p.A), r.Entrant(p.B));
            return new BoutSpec(string.Create(CultureInfo.InvariantCulture, $"r{Season}-{evt:00}-{r.Division}-{k + 1:000}"), Season, evt, kind, r.Division,
                league.SeedOf(Season, evt, r.Division, k), rounds, red.Id, blue.Id, red.File, blue.File, red.Hash, blue.Hash);
        })])).ToList();
        var results = fight([.. specs.SelectMany(s => s.Specs)], $"r{Season}-{evt:00}-{kind}").ToDictionary(b => b.Id, StringComparer.Ordinal);
        foreach (var (race, mine) in specs)
        {
            race.Record(kind, [.. mine.Select(s => results[s.Id])]);
            if (mine.Count > 0 || kind is "roundrobin" or "title" or "prelim")
            {
                done(race, [.. mine.Select(s => results[s.Id])]);
            }
        }
    }

    /// <summary>1 階級の進み。</summary>
    private sealed class Race
    {
        private readonly DivisionStanding _start;
        private readonly Dictionary<string, RankingEntrant> _entrants;
        private readonly IReadOnlyList<string> _seeds;
        private readonly List<BoutRecord> _bouts = [];
        private IReadOnlyList<string>? _order;

        public Race(string division, DivisionStanding start, IReadOnlyList<RankingEntrant> entrants, ulong seed, IReadOnlyList<(BoutRecord Bout, double Weight)> before)
        {
            Before = before;
            Division = division;
            _start = start;
            _entrants = entrants.ToDictionary(e => e.Id, StringComparer.Ordinal);
            if (start.Champion is { } c && !_entrants.ContainsKey(c))
            {
                throw new InvalidDataException($"{division} の王者 {c} が出場者にいません（出場の条件か計量の階級が変わっています）。");
            }

            // シード: 今の順位の人が上から、残りは種で混ぜる（作った順・名前の順で組まない）。
            var ranked = start.Ranking.Where(_entrants.ContainsKey).ToList();
            var rest = new CircuitRandom(CircuitRandom.Mix(seed, CircuitRandom.Hash("seeds"), CircuitRandom.Hash(division)))
                .Shuffle(_entrants.Keys.Where(id => id != start.Champion && !ranked.Contains(id)).Order(StringComparer.Ordinal));
            _seeds = [.. ranked, .. rest];
            var size = (int)BitOperations.RoundUpToPowerOf2((uint)_seeds.Count + 1) / 2;
            var extra = _seeds.Count - size;
            PrelimPairs = [.. Enumerable.Range(0, extra).Select(i => (_seeds[size - extra + i], _seeds[^(i + 1)]))];
            Bracket = new PlacementBracket([.. _seeds.Take(size)]); // 予選があれば、その後で組み直す
        }

        public string Division { get; }

        /// <summary>前の記録の試合と重み（軽い更新のときだけ。王者・ほかの階級の試合も入っているが、強さの順が読み飛ばす）。</summary>
        public IReadOnlyList<(BoutRecord Bout, double Weight)> Before { get; }
        public IReadOnlyList<(string A, string B)> PrelimPairs { get; }
        public PlacementBracket Bracket { get; private set; }
        public IReadOnlyList<string> Final { get; set; } = [];
        public BoutRecord? Title { get; set; }

        public RankingEntrant Entrant(string id) => _entrants[id];

        /// <summary>順位を決める試合（予選・トーナメント・順位決定戦）の記録。</summary>
        public IReadOnlyList<BoutRecord> Bouts => _bouts;

        /// <summary>王者を除く全員の、<see cref="Bouts"/> から出した強さの順。</summary>
        public IReadOnlyList<string> Order => _order ??= StrengthOrder.Of(_seeds, Before.Concat(_bouts.Select(b => (b, 1.0))));

        public void Record(string kind, IReadOnlyList<BoutRecord> bouts)
        {
            if (kind is "roundrobin" or "title")
            {
                return; // 上位だけの試合。上位の中の順は総当たりの点が決める
            }

            _bouts.AddRange(bouts);
            _order = null;
        }

        public void AfterPrelim(IReadOnlyList<string> winners)
        {
            Bracket = new PlacementBracket([.. _seeds.Take(_seeds.Count - (2 * PrelimPairs.Count)), .. winners]);
        }

        public IReadOnlyList<string> Finalists(int count)
        {
            IReadOnlyList<string> champion = _start.Champion is { } c && _entrants.ContainsKey(c) ? [c] : [];
            return [.. champion, .. Order.Take(count - champion.Count)];
        }

        public (string A, string B)? TitlePair => _start.Champion is not { } c ? (Final[0], Final[1]) : Final[0] == c ? null : (c, Final[0]);

        public DivisionStanding Seat(int seats)
        {
            var champion = Title is null ? _start.Champion! : _start.Champion is { } held ? Title.WinnerId ?? held : Advancer(Title); // 引き分けは王座の防衛
            var order = Final.Concat(Order.Except(Final)).ToList();
            order.Remove(champion); // 王座を失った前の王者は総当たりの成績の席（全員が戦った直後なので、1 回の王座戦のように 1 位には置かない）
            return new DivisionStanding(Division, champion, [.. order.Take(seats)]);
        }
    }
}
