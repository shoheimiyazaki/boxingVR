using MiniRing.Arena.Campaign;
using MiniRing.Desktop;

namespace MiniRing.Tests;

/// <summary>2026-11-26: メニューのキャンペーン（作る・大会に出る・武器を選び直す・減量・消す・試合の後に戦績を書く）。</summary>
[TestClass]
public sealed class CampaignMenuTests
{
    private static readonly MenuInput Confirm = new(Confirm: true);
    private static readonly MenuInput Cancel = new(Cancel: true);
    private static MenuInput Dir(int x = 0, int y = 0) => new(x, y);

    private static (MatchMenu Menu, string Dir) NewMenu()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"miniring-campaign-menu-{Guid.NewGuid():N}");
        var menu = new MatchMenu("none", Path.Combine(dir, "settings.json"), loadPortraits: false, campaignDirectory: Path.Combine(dir, "campaign"));
        return (menu, dir);
    }

    private static void Select(MatchMenu menu, string org, int tier)
    {
        while (CampaignPlan.Orgs[menu.State.BoardRow].Id != org) { menu.Handle(Dir(y: 1)); }
        while (menu.State.BoardTier != tier) { menu.Handle(Dir(x: Math.Sign(tier - menu.State.BoardTier))); }
    }

    /// <summary>作成画面の「決める」を押す。</summary>
    private static void Save(MatchMenu menu)
    {
        menu.Handle(new MenuInput(Pointer: MakerLayout.ButtonCenter((int)MakerButton.Save), Click: true));
        menu.Handle(new MenuInput());
    }

    private static void Create(MatchMenu menu)
    {
        while (menu.State.CampaignIndex != menu.State.Boxers.Count) { menu.Handle(Dir(y: 1)); }
        menu.Handle(Confirm);
        Assert.AreEqual(MenuPage.Maker, menu.State.Page);
        Assert.AreEqual(MakerTarget.NewBoxer, menu.State.MakerFor);
        Save(menu);
        Assert.AreEqual(MenuPage.Boxer, menu.State.Page);
    }

    [TestMethod]
    public void CreateEnterRecord_WritesTheBoutIntoTheBoxersFile_OnlyWhenTheMatchFinished()
    {
        var (menu, dir) = NewMenu();
        try
        {
            menu.Handle(Dir(x: 1));
            Assert.AreEqual((int)TopItem.Campaign, menu.State.TopIndex);
            menu.Handle(Confirm);
            Assert.AreEqual(MenuPage.Campaign, menu.State.Page);
            Create(menu);
            menu.Handle(Cancel);
            Create(menu);
            Assert.AreEqual(2, menu.State.Boxers.Count);

            // カーソルはおすすめの試合に合っている（標準の体: 何かの新人戦には出られる）。
            Assert.AreEqual(MenuState.HomeBoard, menu.State.HomeIndex);
            Assert.IsNotNull(menu.State.Selected?.Entry);
            var (match, _) = menu.Handle(Confirm);
            Assert.IsNotNull(match);
            Assert.IsNotNull(match.Campaign);
            Assert.IsTrue(match.Event.Tournament, "campaign bouts go through the org's weigh-in and gear");
            var boxerId = match.Campaign.BoxerId;

            menu.Return(outcome: null);
            Assert.AreEqual(MenuPage.Boxer, menu.State.Page, "back to the boxer's page");
            Assert.AreEqual(0, menu.State.Boxers.Single(b => b.Id == boxerId).Career.Bouts.Count, "an unfinished bout is not recorded");
            Assert.AreEqual(0, menu.State.Cards.Count, "no celebration for an unfinished bout");

            (match, _) = menu.Handle(Confirm);
            menu.Return(outcome: new BoutOutcome(BoutResult.Win, Finish: true));
            var boxer = menu.State.Boxers.Single(b => b.Id == boxerId);
            Assert.AreEqual(1, boxer.Career.Wins);
            Assert.AreEqual(match!.Blue.Id, boxer.Career.Bouts[0].Opponent);
            var reloaded = new CampaignStore(Path.Combine(dir, "campaign")).LoadAll().Single(b => b.Id == boxerId);
            Assert.AreEqual(1, reloaded.Career.Wins, "saved to the file");

            // 試合の後の札: 1 回だけ出て、Enter で送り、最後で消える。札の間は本拠地の操作を受けない。
            Assert.IsInstanceOfType<CampaignCard.Result>(menu.State.Cards[0]);
            var count = menu.State.Cards.Count;
            Assert.IsNull(menu.Handle(Dir(y: 1)).Match);
            Assert.AreEqual(count, menu.State.Cards.Count, "moving does not skip a card");
            for (var i = 0; i < count; i++) { Assert.IsNull(menu.Handle(Confirm).Match, "Enter only turns the card"); }
            Assert.AreEqual(0, menu.State.Cards.Count);
            Assert.AreEqual(MenuPage.Boxer, menu.State.Page);
            (match, _) = menu.Handle(Confirm);
            menu.Return(outcome: null);
            Assert.AreEqual(0, menu.State.Cards.Count, "shown once: an unfinished bout afterwards brings nothing back");
        }
        finally
        {
            menu.Dispose();
            if (Directory.Exists(dir)) { Directory.Delete(dir, recursive: true); }
        }
    }

    /// <summary>「全部新人 X になる」（2026-12-28）: 新しい選手は毎回ちがう名前と顔で、後からも作り変えられ、戦績は残る。</summary>
    [TestMethod]
    public void NewBoxersAreDifferentPeople_AndRemakingKeepsTheRecord()
    {
        var (menu, dir) = NewMenu();
        try
        {
            menu.Handle(Dir(x: 1));
            menu.Handle(Confirm);
            for (var i = 0; i < 3; i++) { Create(menu); menu.Handle(Cancel); }
            var boxers = menu.State.Boxers;
            Assert.AreEqual(3, boxers.Select(b => b.Character.Name).Distinct().Count(), string.Join("・", boxers.Select(b => b.Character.Name)));
            Assert.AreEqual(3, boxers.Select(b => System.Text.Json.JsonSerializer.Serialize(MiniRing.Characters.CharacterMaker.FromCharacter(b.Character).Face)).Distinct().Count(), "faces differ");
            Assert.IsFalse(boxers.Any(b => b.Character.Name.StartsWith("新人", StringComparison.Ordinal)));

            menu.State.OpenBoxer(boxers[0].Id);
            menu.Handle(Confirm);
            menu.Return(outcome: new BoutOutcome(BoutResult.Win, Finish: true));
            while (menu.State.Cards.Count > 0) { menu.Handle(Confirm); }
            while (menu.State.HomeIndex != MenuState.HomeRemake) { menu.Handle(Dir(y: 1)); }
            menu.Handle(Confirm);
            Assert.AreEqual((MenuPage.Maker, MakerTarget.Remake), (menu.State.Page, menu.State.MakerFor));
            Assert.AreEqual(boxers[0].Character.Name, menu.State.MakerDraft!.Name, "starts from the boxer as they are");

            menu.Handle(Cancel);
            Assert.AreEqual(MenuPage.Boxer, menu.State.Page);
            Assert.AreEqual(boxers[0].Character.Name, menu.State.Boxer!.Character.Name, "cancelling changes nothing");

            while (menu.State.HomeIndex != MenuState.HomeRemake) { menu.Handle(Dir(y: 1)); }
            menu.Handle(Confirm);
            menu.State.Roll(MiniRing.Characters.GenerateScope.All);
            var wanted = menu.State.MakerDraft!;
            Save(menu);
            Assert.AreEqual(MenuPage.Boxer, menu.State.Page);
            var remade = new CampaignStore(Path.Combine(dir, "campaign")).LoadAll().Single(b => b.Id == boxers[0].Id);
            Assert.AreEqual(wanted.Name, remade.Character.Name);
            Assert.AreEqual(wanted.WeightKg, remade.WeightKg);
            Assert.AreEqual(1, remade.Career.Wins, "the record stays");
            Assert.AreEqual(3, menu.State.Boxers.Count);
        }
        finally
        {
            menu.Dispose();
            if (Directory.Exists(dir)) { Directory.Delete(dir, recursive: true); }
        }
    }

    /// <summary>名簿用の作りかけは、キャンペーンの人を作った後も同じ人のまま（頭の絵も作り直す）。名前を書き換えたら、画面の名前も新しい名前になる。</summary>
    [TestMethod]
    public void RosterDraftSurvivesACampaignBoxer_AndRenamingRenamesTheHud()
    {
        var (menu, dir) = NewMenu();
        try
        {
            void Top(TopItem item)
            {
                menu.Handle(new MenuInput(Pointer: MenuLayout.TopButtonCenter((int)item), Click: true));
                menu.Handle(new MenuInput());
            }

            Top(TopItem.Maker);
            var mine = menu.State.MakerDraft;
            menu.Handle(Cancel);
            Top(TopItem.Campaign);
            menu.Handle(Confirm);
            Assert.AreEqual(MakerTarget.NewBoxer, menu.State.MakerFor);
            Assert.AreNotEqual(mine, menu.State.MakerDraft);

            var old = menu.State.MakerDraft!.HudName;
            menu.Handle(Confirm); // 名前の欄
            Assert.IsTrue(menu.State.MakerEditing);
            menu.Handle(new MenuInput(Typed: "ズ"));
            menu.Handle(Confirm);
            var saved = menu.State.MakerSaveDraft();
            Assert.AreNotEqual(old, saved.HudName);
            Assert.AreEqual(saved.Name, saved.HudName);

            var revision = menu.State.MakerRevision;
            menu.Handle(Cancel);
            Assert.AreEqual(MenuPage.Campaign, menu.State.Page);
            menu.Handle(Cancel);
            Top(TopItem.Maker);
            Assert.AreEqual(mine, menu.State.MakerDraft, "the unfinished roster fighter is still there");
            Assert.AreNotEqual(revision, menu.State.MakerRevision, "and the head is drawn again");
        }
        finally
        {
            menu.Dispose();
            if (Directory.Exists(dir)) { Directory.Delete(dir, recursive: true); }
        }
    }

    [TestMethod]
    public void WeaponsAreChosenPerEvent_WeightCutIsSaved_DeleteNeedsTwoConfirms()
    {
        var (menu, dir) = NewMenu();
        try
        {
            menu.Handle(Dir(x: 1));
            menu.Handle(Confirm);
            Create(menu);
            // 同じ画面の表で VFC の新人戦を選び、Q / E で武器を選んで、そのまま出る。
            Select(menu, "vfc", 0);
            Assert.AreEqual("vfc-rookie", menu.State.Selected!.Event.Id);
            menu.Handle(new MenuInput(Tab: 1));
            Assert.AreEqual(0, menu.State.BoardTier, "changing the weapon keeps the cell");
            var (match, _) = menu.Handle(Confirm);
            Assert.AreEqual("vfc-rookie", match!.Campaign!.Entry.Event.Id, "one Enter starts the selected bout");
            Assert.IsNotNull(match.Red.Weapon, "the picked weapon goes to this event's bout");
            Assert.IsNotNull(match.Campaign.Weapon);
            menu.Return();
            Assert.AreEqual("vfc-rookie", menu.State.Selected!.Event.Id, "an unfinished bout comes back to the same cell");

            // 閉じた段を選んでも始まらない。端で止まる。
            Select(menu, "vfc", 2);
            menu.Handle(Dir(x: 1));
            Assert.AreEqual(2, menu.State.BoardTier, "the columns stop at the end");
            Assert.IsNull(menu.Handle(Confirm).Match, "a closed event does not start anything");
            Assert.AreEqual(MenuPage.Boxer, menu.State.Page);

            while (menu.State.HomeIndex == MenuState.HomeBoard) { menu.Handle(Dir(y: 1)); }
            while (menu.State.HomeIndex != MenuState.HomeWeight) { menu.Handle(Dir(x: 1)); }
            menu.Handle(Confirm);
            Assert.AreEqual(MenuPage.Weight, menu.State.Page);
            var before = menu.State.Boxer!.WeightKg;
            menu.Handle(Dir(x: -3));
            menu.Handle(Dir(y: 1));
            menu.Handle(Confirm);
            Assert.AreEqual(before - 3, menu.State.Boxer!.WeightKg);
            Assert.AreEqual(MenuPage.Boxer, menu.State.Page);
            Assert.IsNull(menu.State.Boxer.Character.Weapon, "the body file never keeps an event's weapon");

            Assert.AreEqual(MenuState.HomeWeight, menu.State.HomeIndex, "back on the weight button");
            while (menu.State.HomeIndex != MenuState.HomeDelete) { menu.Handle(Dir(x: 1)); }
            menu.Handle(Confirm);
            Assert.AreEqual(1, menu.State.Boxers.Count, "first confirm only asks");
            menu.Handle(Confirm);
            Assert.AreEqual(0, menu.State.Boxers.Count);
            Assert.AreEqual(MenuPage.Campaign, menu.State.Page);
        }
        finally
        {
            menu.Dispose();
            if (Directory.Exists(dir)) { Directory.Delete(dir, recursive: true); }
        }
    }
}
