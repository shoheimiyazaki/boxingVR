using System.Numerics;
using MiniRing.Characters;
using MiniRing.Desktop;

namespace MiniRing.Tests;

/// <summary>作成画面（メニュー「ファイター作成」、2026-12-19）: 状態の動き・文字の入力・スライダー・保存と読み直し・頭の絵。</summary>
[TestClass]
public sealed class MakerMenuTests
{
    private static readonly MenuInput Confirm = new(Confirm: true);

    private static MenuState Open(ulong seed = 7)
    {
        var state = new MenuState(CharacterRoster.All, MenuSettings.Default, 0, 7);
        state.SeedMaker(seed);
        while (state.TopIndex != (int)TopItem.Maker) { state.Apply(new MenuInput(Y: 1)); }
        state.Apply(Confirm);
        Assert.AreEqual(MenuPage.Maker, state.Page);
        return state;
    }

    private static void PressButton(MenuState state, MakerButton button)
    {
        state.Apply(new MenuInput(Pointer: MakerLayout.ButtonCenter((int)button)));
        Assert.IsTrue(state.MakerOnButtons);
        Assert.AreEqual((int)button, state.MakerButtonIndex);
    }

    private static MenuOutcome Click(MenuState state, Vector2 at) => state.Apply(new MenuInput(Pointer: at, Click: true));

    [TestMethod]
    public void Open_RollsADraft_AndTheRandomButtonsRebuildOnlyTheirScope()
    {
        var state = Open();
        var first = state.MakerDraft!;
        Assert.IsFalse(string.IsNullOrWhiteSpace(first.Name));
        first.Face.Values.Validate();

        Click(state, MakerLayout.ButtonCenter((int)MakerButton.RandomName));
        var renamed = state.MakerDraft!;
        Assert.AreNotEqual(first.Name, renamed.Name);
        Assert.AreEqual(System.Text.Json.JsonSerializer.Serialize(first.Face), System.Text.Json.JsonSerializer.Serialize(renamed.Face), "name only must keep the face");

        var revision = state.MakerRevision;
        Click(state, MakerLayout.ButtonCenter((int)MakerButton.RandomFace));
        Assert.AreEqual(renamed.Name, state.MakerDraft!.Name, "face only must keep the name");
        Assert.IsGreaterThan(revision, state.MakerRevision, "a new face asks for a new head picture");
    }

    [TestMethod]
    public void Slider_ArrowsMoveTheFaceValue_AndTheHeadRedrawRevisionChanges()
    {
        var state = Open();
        Click(state, MakerLayout.TabCenter((int)MakerTab.Dimensions));
        Assert.AreEqual(MakerTab.Dimensions, state.MakerTabNow);
        var row = state.MakerRows[0];
        var before = state.MakerFraction(row);
        var revision = state.MakerRevision;
        state.Apply(new MenuInput(X: 1));
        Assert.IsGreaterThan(before, state.MakerFraction(row));
        Assert.IsGreaterThan(revision, state.MakerRevision);
        state.MakerDraft!.Face.Values.Validate();

        // バーを押した位置へ動く（ドラッグ）。
        var bar = MakerLayout.BarCenter(0);
        state.Apply(new MenuInput(Pointer: new Vector2(MakerLayout.BarLeft + 1f, bar.Y), Click: true, Held: true));
        Assert.IsLessThan(0.1f, state.MakerFraction(row));
    }

    [TestMethod]
    public void NameField_TakesTypedText_Backspace_AndEndsOnEnter()
    {
        var state = Open();
        state.Apply(Confirm); // 先頭の行 = 名前
        Assert.IsTrue(state.MakerEditing);
        for (var i = 0; i < 40; i++) { state.Apply(new MenuInput(Backspace: true)); }
        state.Apply(new MenuInput(Typed: "ケンジ\u0007"));
        Assert.AreEqual("ケンジ", state.MakerDraft!.Name, "control characters are dropped");
        state.Apply(new MenuInput(Backspace: true));
        Assert.AreEqual("ケン", state.MakerDraft!.Name);
        state.Apply(new MenuInput(Typed: new string('あ', 60)));
        Assert.AreEqual(MenuState.MakerTextLimit, state.MakerDraft!.Name.Length);
        state.Apply(Confirm);
        Assert.IsFalse(state.MakerEditing);
    }

    [TestMethod]
    public void Save_RefusesAnEmptyName_AndOtherwiseReturnsAnUniqueIdDraft()
    {
        var state = Open();
        state.Apply(Confirm);
        for (var i = 0; i < 40; i++) { state.Apply(new MenuInput(Backspace: true)); }
        state.Apply(Confirm);
        var refused = Click(state, MakerLayout.ButtonCenter((int)MakerButton.Save));
        Assert.AreEqual(MenuAction.None, refused.Action);
        Assert.IsNotNull(refused.Notice);

        Click(state, MakerLayout.ButtonCenter((int)MakerButton.RandomName));
        var saved = Click(state, MakerLayout.ButtonCenter((int)MakerButton.Save));
        Assert.AreEqual(MenuAction.SaveFighter, saved.Action);
        Assert.IsNotNull(saved.Draft);
        Assert.DoesNotContain(saved.Draft.Id, CharacterRoster.All.Select(c => c.Id));
    }

    [TestMethod]
    public void SavedFighter_ReloadsIdentically_AndJoinsTheRosterAndTheMenu()
    {
        var root = Path.Combine(Path.GetTempPath(), "vgv-maker-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var menu = new MatchMenu(Path.Combine(root, "replays"), Path.Combine(root, "settings.json"), loadPortraits: false, userFighterRoot: Path.Combine(root, "fighters"));
            var state = menu.State;
            state.SeedMaker(11);
            while (state.TopIndex != (int)TopItem.Maker) { menu.Handle(new MenuInput(Y: 1)); }
            menu.Handle(Confirm);
            var before = state.Roster.Count;
            menu.Handle(new MenuInput(Pointer: MakerLayout.ButtonCenter((int)MakerButton.Save), Click: true));

            Assert.AreEqual(before + 1, state.Roster.Count, "the saved fighter appears in the menu's roster");
            var added = state.Roster[^1];
            var loaded = UserFighters.Load(Path.Combine(root, "fighters"));
            var again = loaded.Fighters.Single();
            Assert.AreEqual(added.Id, again.Id);
            Assert.AreEqual(added.Name, again.Name);
            Assert.AreEqual(added.HudName, again.HudName);
            Assert.AreEqual(added.Build, again.Build);
            Assert.AreEqual(System.Text.Json.JsonSerializer.Serialize(added.Face), System.Text.Json.JsonSerializer.Serialize(again.Face));
            Assert.IsNotNull(state.MakerDraft, "the next person is rolled");
        }
        finally
        {
            if (Directory.Exists(root)) { Directory.Delete(root, true); }
        }
    }

    [TestMethod]
    public void HeadPreviews_RenderFrontAndThreeQuarterViews()
    {
        var state = Open();
        using var heads = new HeadPreviews(true) { Synchronous = true };
        var images = heads.Get(state.MakerRevision, state.MakerPreviewCharacter);
        Assert.IsNotNull(images);
        Assert.HasCount(2, images);
        Assert.IsTrue(images.All(i => i.Width > 0 && i.Height > 0));
    }
}
