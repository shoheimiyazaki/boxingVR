using System.Numerics;
using System.Text.Json.Nodes;
using MiniRing.Characters;
using MiniRing.Desktop;
using MiniRing.FighterKit;

namespace MiniRing.Tests;

/// <summary>
/// ゲームがユーザーのフォルダのファイター（ファイターキットで作ったパッケージ）を読む: 厳しい読み込みを通った人は組み込みの後ろに並んで選べ、試合が組める。
/// 読めないパッケージは理由を知らせて外す（ゲームは落ちない）。キットとゲームは同じ場所を見る。
/// </summary>
[TestClass]
public sealed class UserFightersTests
{
    private string _root = "";

    [TestInitialize]
    public void Setup()
    {
        _root = Path.Combine(Path.GetTempPath(), "vgv_user_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [TestMethod]
    public void KitAndGame_LookAtTheSameFolder()
    {
        Assert.AreEqual(UserFighters.DefaultRoot, MiniRing.FighterKit.Kit.DefaultRoot);
        Assert.AreEqual(0, UserFighters.Load(Path.Combine(_root, "missing")).Fighters.Count, "フォルダが無ければ空");
    }

    [TestMethod]
    public void Load_KeepsGoodPackages_AndRefusesBrokenOnesWithAReason()
    {
        Assert.AreEqual(ExitCodes.Ok, FighterKitTests.Kit(_root, "new", "user-good", "--from", "akira", "--name", "良い人").Code);
        Assert.AreEqual(ExitCodes.Ok, FighterKitTests.Kit(_root, "new", "user-bad", "--from", "akira").Code);
        var bad = Path.Combine(_root, "user-bad", "fighter.json");
        var manifest = JsonNode.Parse(File.ReadAllText(bad))!.AsObject();
        manifest["body"]!["build"]!["height"] = 1.9; // 範囲の外
        File.WriteAllText(bad, manifest.ToJsonString());
        File.WriteAllText(Path.Combine(_root, "user-bad", "..", "user-junk.txt"), "x"); // フォルダでない物は見ない
        Directory.CreateDirectory(Path.Combine(_root, "akira"));
        File.WriteAllText(Path.Combine(_root, "akira", "fighter.json"), CharacterRoster.BuiltInManifest("akira")); // 組み込みと同じ id

        var load = UserFighters.Load(_root);

        CollectionAssert.AreEqual(new List<string> { "user-good" }, load.Fighters.Select(f => f.Id).ToList());
        CollectionAssert.AreEquivalent(new List<string?> { "user-bad", "akira" }, load.Errors.Select(e => Path.GetFileName(e.Directory)).ToList());
        StringAssert.Contains(load.Notice, "読めないファイター 2 人");
        var roster = UserFighters.WithBuiltIns(load);
        Assert.AreEqual(CharacterRoster.All.Count + 1, roster.Count);
        Assert.AreEqual("user-good", roster[^1].Id, "組み込みの後ろ");
    }

    [TestMethod]
    public void Menu_ShowsUserFighters_AndTheNotice_AndBuildsAMatchWithThem()
    {
        Assert.AreEqual(ExitCodes.Ok, FighterKitTests.Kit(_root, "new", "user-pick", "--from", "jin", "--name", "選べる人").Code);
        Directory.CreateDirectory(Path.Combine(_root, "user-broken"));
        File.WriteAllText(Path.Combine(_root, "user-broken", "fighter.json"), "{ not json");
        var load = UserFighters.Load(_root);
        var dir = Path.Combine(_root, "menu");
        using var menu = new MatchMenu("none", Path.Combine(dir, "settings.json"), roster: UserFighters.WithBuiltIns(load), loadPortraits: false,
            campaignDirectory: Path.Combine(dir, "campaign"), startupNotice: load.Notice);

        Assert.IsTrue(menu.State.Roster.Any(c => c.Id == "user-pick"), "選びの名簿に入る");
        var text = string.Concat(menu.Text(new Vector2(1280, 720)).Select(t => t.Text));
        StringAssert.Contains(text, "読めないファイター", "壊れた物は知らせの行で言う");

        var pick = menu.State.Roster.Single(c => c.Id == "user-pick");
        var corners = new MatchSelection(MatchMode.Spectate, pick, CharacterRoster.Get("akira")).Corners;
        using var game = new BoxingGame(seed: 3, corners: corners.StartingAtCorners());
        for (var i = 0; i < 30; i++)
        {
            game.Step(default, 1f / 60f);
        }

        Assert.AreEqual("選べる人", corners.PlayerLabel);
        Assert.AreEqual("user-pick", corners.Packages![0].Id, "記録の印もユーザーのパッケージ");
    }
}
