using MiniRing.Arena;
using MiniRing.Arena.Circuit;
using MiniRing.Arena.Ranking;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>ランキングの選手（生成・組み込み）とランキング戦の進め方（docs/RANKING.md）。試合は回さず、結果を強さの順で与えて確かめる。</summary>
[TestClass]
public class RankingTests
{
    /// <summary>強い順が決まっているとき、全順位のトーナメントは 1 位と 2 位を正しく決め、全員に 1 つずつ順位を付ける。</summary>
    [TestMethod]
    public void PlacementBracketRanksEveryoneOnce()
    {
        var seeds = Enumerable.Range(0, 32).Select(i => $"f{i:00}").ToList();
        var bracket = new PlacementBracket(seeds);
        var bouts = 0;
        while (!bracket.Done)
        {
            var pairs = bracket.Pairs;
            Assert.AreEqual(16, pairs.Count);
            bouts += pairs.Count;
            bracket.Advance([.. pairs.Select(p => string.CompareOrdinal(p.A, p.B) < 0 ? p.A : p.B)]);
        }

        Assert.AreEqual(5 * 16, bouts);
        CollectionAssert.AreEquivalent(seeds, bracket.Placement.ToList());
        CollectionAssert.AreEqual(seeds, bracket.Placement.ToList(), "シードどおりに勝てば、順位はシードの順");
    }

    [TestMethod]
    public void PlacementBracketRefusesAnOddField()
        => Assert.ThrowsExactly<ArgumentException>(() => new PlacementBracket(["a", "b", "c"]));

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheBeltMovesOnlyInTheTitleBout(bool challengerWinsTitle)
    {
        var org = Organizations.Get("vfc");
        var league = new CircuitLeague("unused", RankingConfig.Of("vfc"), org);
        var start = OrgStandings.Empty(org).WithSeat(new DivisionStanding("open", "champ", ["f05"]));
        // 強い順 f00 > f01 > …。王者は総当たりで f00 にだけ負ける。
        var ids = Enumerable.Range(0, 40).Select(i => $"f{i:00}").Append("champ").ToList();
        static int Strength(string id) => id == "champ" ? 1 : int.Parse(id[1..], System.Globalization.CultureInfo.InvariantCulture) * 2;
        var kinds = new List<string>();
        var run = new RankingRun(league, start, (specs, _) =>
        {
            kinds.AddRange(specs.Select(s => s.Kind).Distinct());
            return [.. specs.Select(s => Result(s, s.Kind == "title" ? (challengerWinsTitle ? "blue" : "red") : Strength(s.Red) < Strength(s.Blue) ? "red" : "blue"))];
        });
        var seat = run.Run(new Dictionary<string, IReadOnlyList<RankingEntrant>> { ["open"] = [.. ids.Select(i => new RankingEntrant(i, "", ""))] }).Divisions[0];

        Assert.AreEqual("prelim bracket bracket bracket bracket bracket placement placement placement placement roundrobin title", string.Join(' ', kinds));
        Assert.AreEqual(challengerWinsTitle ? "f00" : "champ", seat.Champion);
        Assert.AreEqual(challengerWinsTitle ? "champ" : "f00", seat.Ranking[0], "王座を失った前の王者は総当たりの成績（2 位）の席");
        Assert.AreEqual(ids.Count - 1, seat.Ranking.Count);
        Assert.AreEqual(ids.Count, seat.Ranking.Append(seat.Champion).Distinct().Count(), "1 人は 1 つの席だけ");
    }

    /// <summary>
    /// 軽い更新: トーナメントをせず、前の成績を下敷きに順位決定戦だけを足す。前に強かった人は少ない試合でも上に残り、試合の数は全部を回すときの半分より少ない。
    /// 前と逆の結果が続いた人は、重みの大きい今の試合の側へ動く。
    /// </summary>
    [TestMethod]
    public void ALightUpdate_BuildsOnTheOldBouts_WithoutTheTournament()
    {
        var org = Organizations.Get("vfc");
        var league = new CircuitLeague("unused", RankingConfig.Of("vfc"), org);
        var start = OrgStandings.Empty(org).WithSeat(new DivisionStanding("open", "champ", []));
        var ids = Enumerable.Range(0, 40).Select(i => $"f{i:00}").Append("champ").ToList();
        IReadOnlyDictionary<string, IReadOnlyList<RankingEntrant>> entrants = new Dictionary<string, IReadOnlyList<RankingEntrant>> { ["open"] = [.. ids.Select(i => new RankingEntrant(i, "", ""))] };
        (OrgStandings Seats, List<BoutRecord> Bouts) Run(Func<string, int> strength, IReadOnlyList<BoutRecord>? before)
        {
            var all = new List<BoutRecord>();
            var run = new RankingRun(league, start, (specs, _) =>
            {
                var now = specs.Select(s => Result(s, strength(s.Red) < strength(s.Blue) ? "red" : "blue")).ToList();
                all.AddRange(now);
                return now;
            }, before);
            return (run.Run(entrants), all);
        }

        static int Usual(string id) => id == "champ" ? -1 : int.Parse(id[1..], System.Globalization.CultureInfo.InvariantCulture);
        var full = Run(Usual, null);
        var light = Run(Usual, full.Bouts);
        Assert.AreEqual("placement roundrobin", string.Join(' ', light.Bouts.Select(b => b.Kind).Distinct()), "王者が 1 位なので王座戦は無い");
        Assert.IsLessThan(full.Bouts.Count / 2, light.Bouts.Count);
        var seats = light.Seats.Divisions[0].Ranking.ToList();
        Assert.AreEqual(40, seats.Count);
        Assert.AreEqual("f00", seats[0]);
        Assert.IsTrue(seats.Take(10).Average(Usual) < 10 && seats.TakeLast(10).Average(Usual) > 29, string.Join(' ', seats));

        // f35 だけが強くなった: 軽い更新でも席が上がる
        var better = Run(id => id == "f35" ? 0 : 1 + Usual(id), full.Bouts).Seats.Divisions[0].Ranking.ToList();
        Assert.IsLessThan(seats.IndexOf("f35"), better.IndexOf("f35"));
    }

    /// <summary>軽い更新の始めに、前の版の記録は 1 試合も失わずに下敷きへ移る。今の版の記録（途中まで回した物）には触らない。</summary>
    [TestMethod]
    public void TheOldRecordMovesUnderTheUpdate_AndTheCurrentOneStays()
    {
        var root = Path.Combine(Path.GetTempPath(), $"ranking-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var league = new CircuitLeague(root, RankingConfig.Of("vfc"), Organizations.Get("vfc"));
            BoutRecord Bout(string id, int physics) => Result(new BoutSpec(id, 1, 1, "bracket", "open", 1, 3, "a", "b", "", "", "", ""), "red") with { Physics = physics, Logic = MiniRing.Bots.BoxerBot.LogicVersion };
            var before = Path.Combine(root, "before.jsonl");
            BoutLedger.Append(league.LedgerPath, [Bout("r1", Fighter.PhysicsVersion - 1), Bout("r2", Fighter.PhysicsVersion - 1)]);
            RankingCommand.SetAside(league);
            Assert.AreEqual(0, league.Ledger().Count);
            Assert.AreEqual(2, BoutLedger.Read(before).Count);

            BoutLedger.Append(league.LedgerPath, [Bout("r1", Fighter.PhysicsVersion)]);
            RankingCommand.SetAside(league);
            Assert.AreEqual(1, league.Ledger().Count, "途中まで回した今の版の記録は残る");
            Assert.AreEqual(2, BoutLedger.Read(before).Count);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>前の試合の重みは、版が古いほど小さい。</summary>
    [TestMethod]
    public void OlderBoutsCountForLess()
    {
        var bout = Result(new BoutSpec("x", 1, 1, "bracket", "open", 1, 3, "a", "b", "", "", "", ""), "red");
        var faded = StrengthOrder.Fade([bout with { Physics = 1 }, bout with { Physics = 2 }, bout with { Physics = 2 }], 0.5);
        Assert.IsTrue(faded.Select(f => f.Weight).SequenceEqual([0.25, 0.5, 0.5]));
        var order = StrengthOrder.Of(["b", "a"], [(bout, 0.5), (bout with { Winner = "blue" }, 1.0)]);
        Assert.AreEqual("b", order[0], "新しい 1 勝は、古い 1 勝の半分の重みに勝つ");
    }

    /// <summary>引き分けの勝ち上がり: 多く傷つけた方、同じなら上のシード（赤）。</summary>
    [TestMethod]
    public void ADrawAdvancesTheOneWhoDealtMore()
    {
        var spec = new BoutSpec("x", 1, 1, "bracket", "open", 1, 3, "a", "b", "", "", "", "");
        Assert.AreEqual("b", RankingRun.Advancer(Result(spec, null) with { RedDealt = 1f, BlueDealt = 2f }));
        Assert.AreEqual("a", RankingRun.Advancer(Result(spec, null)));
    }

    /// <summary>組み込みの約 500 人は、決まりの種から作った物と同じ人数・同じ団体で、武器カタログの全部に使い手がいる。</summary>
    [TestMethod]
    public void EmbeddedFightersCoverTheRulesAndEveryCatalogWeapon()
    {
        var fighters = RankedPool.Ids.Select(id => RankedPool.Find(id)!).ToList();
        foreach (var org in RankingConfig.Orgs)
        {
            // 種から作った人数は決まりどおり。鍛えるために足した選手（record の先頭が generated でない）は、その外。
            Assert.AreEqual(RankingConfig.Of(org).Total, fighters.Count(f => f.Org == org && (string?)f.Record[0]["kind"] == "generated"), org);
            Assert.IsTrue(fighters.Where(f => f.Org == org).All(f => OrgBouts.Ineligible(Organizations.Get(org), f) is null), $"{org} に出られない選手がいます");
        }

        Assert.IsTrue(fighters.Count >= 500);
        Assert.IsFalse(RankedPool.Ids.Intersect(CharacterRoster.All.Select(c => c.Id)).Any(), "名簿と id が重なっています");
        var used = fighters.SelectMany(f => new[] { f.Weapon, f.OffWeapon }).ToHashSet(); // 二刀の選手の左手も
        var unused = MiniRing.Weapons.WeaponLibrary.Ids.Where(id => !used.Contains(MiniRing.Weapons.WeaponLibrary.Get(id).Kind)).ToList();
        Assert.AreEqual(0, unused.Count, $"使い手のいない武器: {string.Join(", ", unused)}");
    }

    /// <summary>組み込みの選手のファイルは、同じ決まりから作り直した物と同じ（手で書き換えていない）。</summary>
    [TestMethod]
    [DataRow("wvc")]
    [DataRow("vkf")] // 得意技は使ってよい技の決まりでなく、生成の一覧から（決まりを緩めても別人にならない）
    public void EmbeddedFighterIsWhatTheSeedMakes(string org)
    {
        var config = RankingConfig.Of(org);
        var slot = ProspectFactory.Slots(config)[0];
        var made = ProspectFactory.Make(config, Organizations.Get(org), 0, slot.Division, slot.Country, RankingCommand.ReservedIds(OrganizationTests.RepoRoot()), ProspectFactory.Gear(config)[0]);
        var embedded = RankedPool.Find(made.Character.Id);
        Assert.IsNotNull(embedded, $"{made.Character.Id} が組み込まれていません（rankleague generate を流し直してください）");
        Assert.AreEqual(CharacterFile.Write(made.Character), CharacterFile.Write(embedded));
    }

    /// <summary>鍛えた選手は、ファイルの moves に自分の技の経路を持ち、試合に出るときも、書き出して読み直しても残る。作り直しの対象からも外れる。</summary>
    [TestMethod]
    public void TrainedFighterCarriesItsOwnMovesInItsOneFile()
    {
        var trained = RankedPool.Find("haruki-miyagi")!;
        Assert.AreEqual("flow-do flow-gyaku-do flow-kote flow-men", string.Join(' ', trained.Moves.Flows.Keys.Order(StringComparer.Ordinal)));
        var (red, _, _) = OrgBouts.Enter(Organizations.Get("vkf"), trained, RankedPool.Find("dongwook-park")!, "open");
        Assert.AreSame(trained.Moves.Flows["flow-men"], red.WeaponStyle!.FlowMoves!["flow-men"], "団体の木刀を持っても自分の技");

        var text = CharacterFile.Write(trained);
        var again = CharacterRoster.FromFiles([("haruki-miyagi.json", text)], [.. CharacterRoster.All.Select(c => c.Id)]).Single();
        Assert.AreEqual(text, CharacterFile.Write(again));
        Assert.AreEqual(trained.WeaponStyle!.ToJson(), again.WeaponStyle!.ToJson());
        Assert.HasCount(4, again.Moves.Flows);

        Assert.IsTrue(RankingCommand.IsTrained(text));
        Assert.IsFalse(RankingCommand.IsTrained(CharacterFile.Write(RankedPool.Find("dongwook-park")!)));
    }

    /// <summary>技の欄 moves は技のファイルと同じ検査を通る: 同じ id が 2 つ・武器を握らない人の武器の型は断る。</summary>
    [TestMethod]
    public void InlineMovesAreCheckedLikeMoveFiles()
    {
        var node = CharacterFile.ToNode(RankedPool.Find("haruki-miyagi")!);
        void Refused(Action<System.Text.Json.Nodes.JsonObject> change, string says)
        {
            var copy = node.DeepClone().AsObject();
            change(copy);
            var error = Assert.ThrowsExactly<InvalidDataException>(() => CharacterRoster.FromFiles([("haruki-miyagi.json", copy.ToJsonString())]));
            StringAssert.Contains(error.Message, says);
        }

        Refused(n => n["moves"]!.AsArray().Add(n["moves"]![0]!.DeepClone()), "duplicate move id");
        Refused(n => { n["body"]!["weapon"] = null; n["education"]!["weaponBot"] = null; }, "武器の型の技");
    }

    /// <summary>団体の席は 100（IVF は 5 階級 × 20）で、どの席の選手も読める。</summary>
    [TestMethod]
    public void EveryOrganizationRanksAHundred()
    {
        foreach (var id in RankingConfig.Orgs)
        {
            var org = Organizations.Get(id);
            var held = MiniRing.Arena.Campaign.CampaignEvents.All.Where(e => e.Org == id).Select(e => e.Division.Id).ToHashSet(); // 大会のある部門（全撲連の真剣之部は、まだ順位が無い）
            var standings = OrgStandings.Of(org) with { Divisions = [.. OrgStandings.Of(org).Divisions.Where(d => held.Contains(d.Division))] };
            Assert.IsNotEmpty(standings.Divisions, id);
            var seats = org.HasWeightClasses ? 20 : 100;
            Assert.IsTrue(standings.Divisions.All(d => d.Ranking.Count == seats), $"{id}: 部門・階級ごとに {seats} 位まで");
            Assert.IsTrue(standings.Divisions.All(d => d.Champion is not null), $"{id} に空位があります");
            Assert.IsTrue(standings.Divisions.SelectMany(d => d.Ranking).All(f => RankedPool.Find(f) is not null), id);
        }
    }

    /// <summary>強さの順は、誰に勝って誰に負けたかの全部から出る: 1 敗しても、強い相手に勝っていれば、弱い相手にだけ勝った人より上。</summary>
    [TestMethod]
    public void StrengthOrderCountsWhoWasBeaten()
    {
        BoutRecord Bout(string winner, string loser) => Result(new BoutSpec("x", 1, 1, "bracket", "open", 1, 3, winner, loser, "", "", "", ""), "red");
        // a が b・c を破り、b は c・d を破り、c は d を破る。e は d にだけ勝つ。
        var bouts = new[] { Bout("a", "b"), Bout("a", "c"), Bout("b", "c"), Bout("b", "d"), Bout("c", "d"), Bout("e", "d") };
        var order = StrengthOrder.Of(["d", "e", "c", "b", "a"], bouts);
        Assert.AreEqual("a", order[0]);
        Assert.AreEqual("d", order[^1]);
        Assert.IsLessThan(order.ToList().IndexOf("c"), order.ToList().IndexOf("b"));
        Assert.AreEqual("x y z", string.Join(' ', StrengthOrder.Of(["x", "y", "z"], Array.Empty<BoutRecord>())), "試合が無ければ元の並びのまま");
    }

    /// <summary>順位決定戦の組は、全員が 1 回まで・近い強さどうしで、まだ当たっていない相手を先に選ぶ。</summary>
    [TestMethod]
    public void NeighboursMeetSomeoneNewAndClose()
    {
        var spec = new BoutSpec("x", 1, 1, "bracket", "open", 1, 3, "a", "b", "", "", "", "");
        var pairs = StrengthOrder.Neighbours(["a", "b", "c", "d", "e"], [Result(spec, "red")], flip: false);
        CollectionAssert.AreEqual(new[] { ("a", "c"), ("b", "d") }, pairs.ToArray());
        CollectionAssert.AreEqual(new[] { ("c", "a"), ("d", "b") }, StrengthOrder.Neighbours(["a", "b", "c", "d", "e"], [Result(spec, "red")], flip: true).ToArray());
    }

    /// <summary>癖は戦い方の差分だけ: どの癖を引いても教育の検査を通り、武器の人には得意技があり、教科書の合わない癖は出ない。</summary>
    [TestMethod]
    public void EveryQuirkIsAUsableEducation()
    {
        var quirks = FighterQuirks.Default;
        Assert.AreEqual(quirks.Fist.Count + quirks.Weapon.Count, quirks.Fist.Concat(quirks.Weapon).Select(q => q.Id).Distinct().Count(), "id は 1 つずつ");
        var seen = RankedPool.Ids.Select(id => RankedPool.Find(id)!).Select(f => (Fighter: f, Quirk: quirks.Fist.Concat(quirks.Weapon).Single(q => f.Tagline!.Contains($"癖「{q.Ja}」", StringComparison.Ordinal)))).ToList();
        CollectionAssert.AreEquivalent(quirks.Fist.Concat(quirks.Weapon).Select(q => q.Id).ToList(), seen.Select(x => x.Quirk.Id).Distinct().ToList(), "どの癖にも使い手がいる");
        foreach (var (fighter, quirk) in seen)
        {
            Assert.AreEqual(fighter.Weapon is not null, quirks.Weapon.Contains(quirk), $"{fighter.Id}: 武器の人には武器の癖");
            Assert.IsTrue(quirk.Textbooks is not { } books || books.Any(b => b == fighter.StyleName), $"{fighter.Id}: {quirk.Ja} は {fighter.StyleName} の癖ではない");
            Assert.IsTrue(fighter.Weapon is null || fighter.Tagline!.Contains("得意技「", StringComparison.Ordinal), fighter.Id);
        }
    }

    private static BoutRecord Result(BoutSpec s, string? winner) => new()
    {
        Id = s.Id, Kind = s.Kind, Org = "wvc", Division = s.Division, Commit = "", Red = s.Red, Blue = s.Blue, RedFile = "", BlueFile = "", RedHash = s.RedHash, BlueHash = s.BlueHash,
        Winner = winner, Method = winner is null ? "DRAW" : "KO", Checksum = "",
    };

    [TestMethod]
    public void CommandsThatOnlyKnowTheRoster_RefuseToOverwriteARankingWithOthers()
    {
        var org = Organizations.Get("vfc");
        var stand = OrgStandings.Of(org).For(org.Divisions[0]);
        var roster = OrgStandings.Of(org).WithSeat(stand with { Champion = "jin", Ranking = ["konrad"] });
        roster.RequireRosterOnly("rankings");
        var outsider = RankedPool.Ids[0];
        Assert.ThrowsExactly<ArgumentException>(() => roster.WithSeat(stand with { Champion = outsider, Ranking = ["konrad"] }).RequireRosterOnly("rankings"));
        Assert.ThrowsExactly<ArgumentException>(() => roster.WithSeat(stand with { Champion = "jin", Ranking = [outsider] }).RequireRosterOnly("rankings"));
    }

    [TestMethod]
    public void RunAll_PassesTheTrialOptionsToEveryOrganization()
    {
        CollectionAssert.AreEqual(new[] { "rankleague", "run", "--org", "wvc", "--workers", "9", "--league", Path.Combine("tmp", "wvc"), "--limit", "8" }, RankingCommand.ChildArguments("wvc", 9, "tmp", "8").ToArray());
        Assert.AreEqual(6, RankingCommand.ChildArguments("wvc", 9, null, null).Count);
    }

    /// <summary>試合の条件のハッシュは、決まりの値と技のデータで変わり、団体の言葉では変わらない。</summary>
    [TestMethod]
    public void TheConditionsOfABout_FollowTheRulesAndTheData_NotTheWords()
    {
        const string Org = """{ "text": { "a": "x" }, /* 注釈 */ "match": { "rounds": 3 }, "entry": {} }""";
        var now = BoutConditions.Of(Org, [1]);
        Assert.AreEqual(now, BoutConditions.Of(Org.Replace("\"x\"", "\"y\"", StringComparison.Ordinal), [1]));
        Assert.AreNotEqual(now, BoutConditions.Of(Org.Replace("3", "5", StringComparison.Ordinal), [1]));
        Assert.AreNotEqual(now, BoutConditions.Of(Org, [2]));
        Assert.AreNotEqual(BoutConditions.Of("vfc"), BoutConditions.Of("vkf"));
    }

    [TestMethod]
    public void AnOldRecord_IsNotReusedUnderOtherConditions()
    {
        var spec = new BoutSpec("b", 1, 1, "bracket", "open", 7, 3, "a", "b", "", "", "x", "y");
        var same = new BoutRecord
        {
            Id = "b", Kind = "bracket", Org = "vfc", Division = "open", Commit = "c", Red = "a", Blue = "b", RedFile = "", BlueFile = "", RedHash = "x", BlueHash = "y",
            Method = "KO", Checksum = "", Seed = 7, Rounds = 3, Physics = Fighter.PhysicsVersion, Logic = MiniRing.Bots.BoxerBot.LogicVersion,
            Conditions = BoutConditions.Of("vfc"),
        };
        Assert.IsTrue(RankingCommand.SameBout(spec, same));
        foreach (var other in new[] { same with { Seed = 8 }, same with { Rounds = 5 }, same with { Physics = same.Physics - 1 }, same with { Logic = same.Logic - 1 }, same with { RedHash = "z" }, same with { Conditions = null } })
        {
            Assert.IsFalse(RankingCommand.SameBout(spec, other));
        }
    }
}
