using MiniRing.Arena;
using MiniRing.Arena.Campaign;
using MiniRing.Characters;
using MiniRing.Desktop;

namespace MiniRing.Tests;

/// <summary>ランキング挑戦（docs/RANKING.md）: 届く席・勝ち抜き・本人を抜いた順位・戦績の保存・メニューの道。</summary>
[TestClass]
public sealed class RankingClimbTests
{
    private static readonly OrgStandings Hundred = Standings(100);

    private static OrgStandings Standings(int ranked)
    {
        // 席の数だけを試すための順位（席の選手は名簿とランキングの選手から。誰が何位かは問わない）。
        var org = Organizations.Get("vfc");
        var ids = MiniRing.Arena.Ranking.RankedPool.Ids.Select(id => MiniRing.Arena.Ranking.RankedPool.Find(id)!).Where(c => c.Org == "vfc").Select(c => c.Id).Take(ranked + 1).ToList();
        return OrgStandings.Of(org).WithSeat(OrgStandings.Of(org).For(org.Divisions[0]) with { Champion = ids[0], Ranking = [.. ids.Skip(1)] });
    }

    private static CampaignBoxer New(string id) => new(CharacterRoster.Get(id), CampaignCareer.Empty);

    [TestMethod]
    public void Reach_JumpsFarBelow_AndOneByOneNearTheTop()
    {
        Assert.AreEqual((100, 100), CampaignLadder.Reach(null, 100, 0.25f), "from outside: the last seat");
        Assert.AreEqual((75, 99), CampaignLadder.Reach(100, 100, 0.25f));
        Assert.AreEqual((4, 4), CampaignLadder.Reach(5, 100, 0.25f));
        Assert.AreEqual((1, 1), CampaignLadder.Reach(2, 100, 0.25f));
        Assert.IsNull(CampaignLadder.Reach(1, 100, 0.25f), "the first seat goes for the title");
        Assert.AreEqual((9, 9), CampaignLadder.Reach(10, 20, 0f), "no share = the next seat");
        Assert.AreEqual((16, 20), CampaignLadder.Reach(60, 20, 0.25f), "a seat below a shorter ranking counts from its end");
    }

    [TestMethod]
    public void WinningEveryBout_ClimbsFromOutsideToTheChampion_AndLosingKeepsTheSeat()
    {
        var org = Organizations.Get("vfc");
        var boxer = New("jin");
        var wins = 0;
        while (true)
        {
            var climb = RankingClimb.Of(org, boxer, Hundred).Climb!;
            Assert.AreEqual(1, climb.Rows.Count(r => r.Challenger));
            Assert.AreEqual(climb.Rows.Count, climb.Rows.Select(r => r.Id).Distinct().Count());
            if (climb.Seat == 0) { break; }
            var row = climb.Rows.ToList().FindIndex(r => r.Open);
            var entry = climb.Enter(row).Entry!;
            Assert.IsTrue(climb.Seat is null || entry.OpponentSeat < climb.Seat, "every opponent sits above");
            Assert.AreEqual(climb.Seat, boxer.AfterBout(entry, BoutResult.Loss, true, null).Career.SeatIn("vfc", "open"), "a loss keeps the seat");
            boxer = boxer.AfterBout(entry, BoutResult.Win, true, null);
            Assert.AreEqual(entry.OpponentSeat, boxer.Career.SeatIn("vfc", "open"));
            Assert.IsTrue(++wins < 30, "the climb must end");
        }

        Assert.IsTrue(wins >= 10, $"a hundred seats take more than a few wins ({wins})");
        var defense = RankingClimb.Of(org, boxer, Hundred).Climb!;
        var challenger = defense.Enter(1).Entry!;
        Assert.AreEqual(1, boxer.AfterBout(challenger, BoutResult.Loss, true, null).Career.SeatIn("vfc", "open"), "losing the belt leaves the first seat");
    }

    [TestMethod]
    public void OnlyOpenSeatsCanBeChallenged_AndARankedFighterNeverMeetsHimself()
    {
        var org = Organizations.Get("vfc");
        var self = Hundred.For(org.Divisions[0]).Ranking[49];
        var climb = RankingClimb.Of(org, new CampaignBoxer(MiniRing.Arena.Ranking.RankedPool.Find(self)!, CampaignCareer.Empty), Hundred).Climb!;
        Assert.AreEqual(101, climb.Rows.Count, "champion + 99 others + the challenger");
        Assert.AreEqual(1, climb.Rows.Count(r => r.Id == self));
        Assert.IsNull(climb.Enter(0).Entry);
        StringAssert.Contains(climb.Enter(0).Reason, "まだ挑めません");
        Assert.IsNull(climb.Enter(climb.Rows.Count - 1).Entry, "not the own row");
    }

    [TestMethod]
    public void IneligibleFighters_AreToldWhy()
    {
        var (climb, reason) = RankingClimb.Of(Organizations.Get("ivf"), New("jin"));
        Assert.IsNull(climb);
        Assert.IsFalse(string.IsNullOrEmpty(reason));
    }

    [TestMethod]
    public void Menu_ChallengeWinAndReload_KeepsTheSeat_AndABrokenFileIsNotOverwritten()
    {
        var dir = Directory.CreateTempSubdirectory("ladder-test").FullName;
        try
        {
            using (var menu = NewMenu(dir))
            {
                var start = ToMatch(menu);
                Assert.AreEqual(MatchMode.Spectate, start.Mode, "the bot fights by itself");
                Assert.AreEqual(menu.State.Challenger!.Id, start.Red.Id);
                menu.Finish(new BoutSummary("a", "b", 0, "K.O.", 1, "0:10", Campaign: true), new BoutOutcome(BoutResult.Win, true));
                Assert.AreEqual(MenuPage.Result, menu.State.Page);
                menu.Handle(new MenuInput(Confirm: true));
                Assert.AreEqual(MenuPage.Ladder, menu.State.Page, "back to the ranking");
                Assert.AreEqual(start.Campaign!.Entry.OpponentSeat, menu.State.Ladder!.Seat);

                // 決着の前に抜けた試合は書かない。
                ToMatchFromLadder(menu);
                menu.Return();
                Assert.AreEqual(MenuPage.Ladder, menu.State.Page);
                Assert.AreEqual(1, menu.State.Challenger!.Career.Bouts.Count);
            }

            var file = Directory.GetFiles(Path.Combine(dir, "ladder")).Single();
            using (var again = NewMenu(dir))
            {
                var start = ToMatch(again);
                Assert.AreEqual(1, again.State.Challenger!.Career.Wins, "the career is read back");
                File.WriteAllText(file, "{ broken");
                again.RecordBout(start.Campaign!, new BoutOutcome(BoutResult.Win, true));
                Assert.AreEqual("{ broken", File.ReadAllText(file));
            }
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    private static MatchMenu NewMenu(string dir)
        => new(Path.Combine(dir, "replays"), Path.Combine(dir, "settings.json"), loadPortraits: false, userFighterRoot: Path.Combine(dir, "fighters"));

    private static MatchSelection ToMatch(MatchMenu menu)
    {
        menu.Handle(new MenuInput(Pointer: MenuLayout.TopButtonCenter((int)TopItem.Ranking), Click: true));
        Assert.AreEqual(MenuPage.Challenger, menu.State.Page);
        menu.Handle(new MenuInput(Confirm: true));
        Assert.AreEqual(MenuPage.LadderOrg, menu.State.Page);
        while (menu.State.LadderOrg.Id != "vfc") { menu.Handle(new MenuInput(Y: 1)); } // 誰でも出られる団体
        menu.Handle(new MenuInput(Confirm: true));
        Assert.AreEqual(MenuPage.Ladder, menu.State.Page);
        return ToMatchFromLadder(menu);
    }

    private static MatchSelection ToMatchFromLadder(MatchMenu menu)
    {
        Assert.IsTrue(menu.State.Ladder!.Rows[menu.State.LadderIndex].Open, "the cursor starts on a seat that can be challenged");
        return menu.Handle(new MenuInput(Confirm: true)).Match ?? throw new AssertFailedException("no match");
    }
}
