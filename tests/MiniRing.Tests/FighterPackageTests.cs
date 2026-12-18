using System.Text;
using System.Text.Json.Nodes;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Replay;

namespace MiniRing.Tests;

/// <summary>
/// ファイターのパッケージ（段 P0、docs/plans/FIGHTER_PACKAGE_DESIGN.md）: 1 人 1 フォルダの目録・予約のフォルダ・中身のハッシュ・入力元の選び方・
/// リプレイの見出しのパッケージの印・JSON へ移した教科書。
/// </summary>
[TestClass]
public sealed class FighterPackageTests
{
    private static string Manifest(string id) => CharacterRosterTests.RawRosterFileJson(id);

    /// <summary>education.vs の相手として認める id（組み込みの名簿の全員）。</summary>
    private static HashSet<string> Known => [.. CharacterRoster.All.Select(c => c.Id)];

    /// <summary>目録の木を変えて書き戻す。</summary>
    private static string Edit(string json, Action<JsonObject> edit)
    {
        var node = JsonNode.Parse(json)!.AsObject();
        edit(node);
        return CharacterFile.Format(node);
    }

    private static string TempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "miniring_pkg_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static string RenamedTo(string json, string id) => Edit(json, n => n["id"] = id);

    // ---- 名簿 ----

    [TestMethod]
    public void BuiltInRoster_IsPackages_WithFormatAndHash()
    {
        Assert.IsGreaterThanOrEqualTo(29, CharacterRoster.All.Count);
        foreach (var c in CharacterRoster.All)
        {
            Assert.IsTrue(FighterPackage.IsValidHash(c.PackageHash), c.Id);
            Assert.IsTrue(JsonNode.Parse(Manifest(c.Id))!["format"]!.GetValue<int>() is >= FighterPackage.OldestFormat and <= FighterPackage.Format, c.Id);
        }

        Assert.AreEqual(CharacterRoster.All.Count, CharacterRoster.All.Select(c => c.PackageHash).Distinct().Count(), "every package has its own hash");
    }

    [TestMethod]
    public void AutomaticController_FollowsTheBodyAndTheTextbook()
    {
        Assert.AreEqual(FighterController.Swordsman, CharacterRoster.Get("jin").Controller);
        Assert.AreEqual(FighterController.Club, CharacterRoster.Get("sean").Controller);
        Assert.AreEqual(FighterController.Claw, CharacterRoster.Get("galva").Controller);
        Assert.AreEqual(FighterController.Jujutsu, CharacterRoster.Get("ren").Controller);
        Assert.AreEqual(FighterController.Boxer, CharacterRoster.Get("marcus").Controller);
        Assert.IsTrue(CharacterRoster.All.All(c => c.DeclaredController is null), "no built-in fighter chooses a controller yet (behaviour unchanged)");
    }

    [TestMethod]
    public void AutomaticController_ReadsTheResolvedStyle_SoEducationThatAddsGrappleIsJujutsu()
    {
        // 教育が組み技の教科書を足すと、試合では BotCatalog.Bot が組み技のボットを動かす。入力元の表示・宣言の照合もそれに合わせる（教科書の名前だけを見ない）
        var withGrapple = Edit(Manifest("marcus"), n => n["education"]!["style"]!["Grapple"] = "jujutsu");
        Assert.AreEqual(FighterController.Jujutsu, CharacterRoster.FromFiles([("marcus.json", withGrapple)], Known).Single().Controller);
        var declared = CharacterRoster.FromFiles([("marcus.json", Edit(withGrapple, n => n["mind"] = new JsonObject { ["controller"] = "jujutsu" }))], Known).Single();
        Assert.AreEqual(FighterController.Jujutsu, declared.Controller, "declaring the bot that actually runs is accepted");
    }

    // ---- 目録の検証 ----

    [TestMethod]
    public void Manifest_FormatIsRequiredForPackages_AndOptionalForSingleFiles()
    {
        var dir = TempDir();
        try
        {
            var noFormat = Edit(RenamedTo(Manifest("marcus"), "rookie"), n => n.Remove("format"));
            Assert.AreEqual("rookie", CharacterRoster.FromFiles([("rookie.json", noFormat)], Known).Single().Id, "a single-file character from before packages still reads");

            Directory.CreateDirectory(Path.Combine(dir, "rookie"));
            File.WriteAllText(Path.Combine(dir, "rookie", FighterPackage.ManifestName), noFormat);
            Assert.Contains("format", Assert.ThrowsExactly<InvalidDataException>(() => CharacterRoster.LoadFile(Path.Combine(dir, "rookie"))).Message);

            var future = Edit(RenamedTo(Manifest("marcus"), "rookie"), n => n["format"] = FighterPackage.Format + 1);
            Assert.Contains($"format {FighterPackage.Format + 1}", Assert.ThrowsExactly<InvalidDataException>(() => CharacterRoster.FromFiles([("rookie.json", future)], Known)).Message);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [TestMethod]
    public void Manifest_ReservedFieldsAreRefusedWithTheStage()
    {
        var marcus = Manifest("marcus");
        Assert.Contains("P1", Assert.ThrowsExactly<InvalidDataException>(
            () => CharacterRoster.FromFiles([("marcus.json", Edit(marcus, n => n["extends"] = "human-boxer"))], Known)).Message);
        // 脳のスクリプトはパッケージ（フォルダ）の mind/ に置く物: 1 つの json のファイルでは読めない（LuauBrainPackageTests がフォルダの側を見る）。
        var scripts = Assert.ThrowsExactly<InvalidDataException>(
            () => CharacterRoster.FromFiles([("marcus.json", Edit(marcus, n => n["mind"] = new JsonObject { ["scripts"] = new JsonArray("mind/plan.luau") }))], Known)).Message;
        Assert.Contains("mind/", scripts);
        Assert.Contains("controller", Assert.ThrowsExactly<InvalidDataException>(
            () => CharacterRoster.FromFiles([("marcus.json", Edit(marcus, n => n["mind"] = new JsonObject { ["controller"] = "wizard" }))], Known)).Message);
        Assert.ThrowsExactly<InvalidDataException>(
            () => CharacterRoster.FromFiles([("marcus.json", Edit(marcus, n => n["mind"] = new JsonObject { ["unknown"] = 1 }))], Known), "unknown keys stay refused");
    }

    [TestMethod]
    public void DeclaredController_SameAsAutomatic_ChangesNothing()
    {
        var jin = CharacterRoster.Get("jin");
        var declared = CharacterRoster.FromFiles([("jin.json", Edit(Manifest("jin"), n => n["mind"] = new JsonObject { ["controller"] = "swordsman" }))],
            Known).Single();
        Assert.AreEqual(FighterController.Swordsman, declared.DeclaredController);
        Assert.AreEqual(jin.Style.ToJson(), declared.Style.ToJson());
        Assert.AreEqual(jin.WeaponStyle!.ToJson(), declared.WeaponStyle!.ToJson());
        var written = CharacterFile.Write(declared);
        Assert.Contains("\"controller\": \"swordsman\"", written);
        Assert.AreEqual(written, CharacterFile.Write(CharacterRoster.FromFiles([("jin.json", written)], Known).Single()), "the choice round-trips");
    }

    [TestMethod]
    public void DeclaredController_BoxerDropsTheGrappleBook_OtherSwapsWaitForP2()
    {
        var ren = CharacterRoster.Get("ren");
        Assert.IsNotNull(ren.Style.Grapple);
        var boxer = CharacterRoster.FromFiles([("ren.json", Edit(Manifest("ren"), n => n["mind"] = new JsonObject { ["controller"] = "boxer" }))],
            Known).Single();
        Assert.AreEqual(FighterController.Boxer, boxer.Controller);
        Assert.IsNull(boxer.Style.Grapple, "the boxer controller is the striking bot only");
        Assert.IsInstanceOfType<BoxerBot>(BotCatalog.Bot(boxer.Style, 1));
        Assert.IsInstanceOfType<JujutsuBot>(BotCatalog.Bot(ren.Style, 1));

        var message = Assert.ThrowsExactly<InvalidDataException>(() => CharacterRoster.FromFiles(
            [("jin.json", Edit(Manifest("jin"), n => n["mind"] = new JsonObject { ["controller"] = "boxer" }))], Known)).Message;
        Assert.Contains("swordsman", message);
        Assert.Contains("P2", message);
    }

    // ---- フォルダ ----

    [TestMethod]
    public void PackageFolder_ReservedAndUnknownFilesAreRefused_CardIsIgnored()
    {
        var dir = TempDir();
        try
        {
            var package = Path.Combine(dir, "rookie");
            Directory.CreateDirectory(package);
            File.WriteAllText(Path.Combine(package, FighterPackage.ManifestName), RenamedTo(Manifest("marcus"), "rookie"));
            var plain = CharacterRoster.LoadFile(package);
            Assert.AreEqual("rookie", plain.Id);
            Assert.AreEqual(plain.PackageHash, CharacterRoster.LoadFile(Path.Combine(package, FighterPackage.ManifestName)).PackageHash, "the folder and its manifest are the same package");
            Assert.AreEqual(plain.PackageHash, CharacterRoster.LoadDirectory(dir).Single().PackageHash);

            Directory.CreateDirectory(Path.Combine(package, "card"));
            File.WriteAllBytes(Path.Combine(package, "card", "face.png"), [1, 2, 3]);
            Assert.AreEqual(plain.PackageHash, CharacterRoster.LoadFile(package).PackageHash, "card/ is outside the hash");

            var moves = Path.Combine(package, "moves");
            Directory.CreateDirectory(moves);
            var movePath = Path.Combine(moves, "jab.move.json");
            new MiniRing.Motion.MoveFile { Id = "jab", Kind = "punch", Punch = PunchBook.Default.Jab }.Save(movePath);
            var withMove = CharacterRoster.LoadFile(package).PackageHash;
            Assert.AreNotEqual(plain.PackageHash, withMove);
            new MiniRing.Motion.MoveFile { Id = "jab", Kind = "punch", Punch = PunchBook.Default.Jab with { Lateral = 0.1f } }.Save(movePath);
            Assert.AreNotEqual(withMove, CharacterRoster.LoadFile(package).PackageHash);
            File.WriteAllText(movePath, "{}");
            Assert.Contains("jab.move.json", Assert.ThrowsExactly<InvalidDataException>(() => CharacterRoster.LoadFile(package)).Message);
            File.Delete(movePath);
            foreach (var (folder, file, stage) in new[] { ("mind", "mind.json", "P2"), ("body", "body.json", "P3") })
            {
                Directory.CreateDirectory(Path.Combine(package, folder));
                var path = Path.Combine(package, folder, file);
                File.WriteAllText(path, "{}");
                Assert.Contains(stage, Assert.ThrowsExactly<InvalidDataException>(() => CharacterRoster.LoadFile(package)).Message, file);
                File.Delete(path);
            }

            File.WriteAllText(Path.Combine(package, "notes.txt"), "x");
            Assert.Contains("知らない", Assert.ThrowsExactly<InvalidDataException>(() => CharacterRoster.LoadFile(package)).Message);
            File.Delete(Path.Combine(package, "notes.txt"));

            var other = Path.Combine(dir, "someone");
            Directory.CreateDirectory(other);
            File.WriteAllText(Path.Combine(other, FighterPackage.ManifestName), RenamedTo(Manifest("marcus"), "rookie2"));
            Assert.Contains("フォルダ名", Assert.ThrowsExactly<InvalidDataException>(() => CharacterRoster.LoadFile(other)).Message);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ---- ハッシュ ----

    [TestMethod]
    public void Hash_IgnoresLineEndingsBomAndOrder_ButSeesContent()
    {
        var lf = Encoding.UTF8.GetBytes("{\n  \"a\": 1\n}\n");
        var crlf = Encoding.UTF8.GetBytes("{\r\n  \"a\": 1\r\n}\r\n");
        var bom = Encoding.UTF8.GetPreamble().Concat(lf).ToArray();
        var vox = new byte[] { 0x0D, 0x0A, 0x01 };
        var a = FighterPackage.Hash([("fighter.json", lf), ("body/body.vox", vox)]);
        Assert.IsTrue(FighterPackage.IsValidHash(a));
        Assert.AreEqual(a, FighterPackage.Hash([("body\\body.vox", vox), ("fighter.json", crlf)]), "line endings, path separators and order do not matter");
        Assert.AreEqual(a, FighterPackage.Hash([("fighter.json", bom), ("body/body.vox", vox), ("card/x.png", [9])]), "BOM and card/ do not matter");
        Assert.AreNotEqual(a, FighterPackage.Hash([("fighter.json", lf), ("body/body.vox", new byte[] { 0x0A, 0x01 })]), "binary files are hashed as they are");
        Assert.AreNotEqual(a, FighterPackage.Hash([("fighter.json", Encoding.UTF8.GetBytes("{\n  \"a\": 2\n}\n")), ("body/body.vox", vox)]));
        Assert.AreNotEqual(a, FighterPackage.Hash([("other.json", lf), ("body/body.vox", vox)]), "the path is part of the content");
    }

    // ---- リプレイ ----

    [TestMethod]
    public void Replay_CarriesThePackageMarks_AndTellsWhetherTheyChanged()
    {
        var jin = CharacterRoster.Get("jin");
        var marcus = CharacterRoster.Get("marcus");
        var corners = RoyaleCorners.From([jin, marcus]);
        CollectionAssert.AreEqual(new[] { new FighterPackageRef(0, "jin", jin.PackageHash!), new FighterPackageRef(1, "marcus", marcus.PackageHash!) }, corners.Packages!.ToArray());
        using var game = new BoxingGame(seed: 5, corners: corners);
        using var stream = new MemoryStream();
        using (new ReplayRecorder(stream, game, "test"))
        {
        }

        var header = ReplayFile.Read(new MemoryStream(stream.ToArray())).Header;
        CollectionAssert.AreEqual(corners.Packages!.ToArray(), header.Packages!.ToArray());
        CollectionAssert.AreEqual(corners.Packages!.ToArray(), header.Corners.Packages!.ToArray(), "re-recording a replay keeps the marks");
        Assert.Contains("同じパッケージ", header.Packages![0].Compare(CharacterRoster.All));
        Assert.Contains("変わっています", (header.Packages[0] with { Hash = "sha256:" + new string('0', 64) }).Compare(CharacterRoster.All));
        Assert.Contains("いません", (header.Packages[0] with { Id = "nobody" }).Compare(CharacterRoster.All));
    }

    [TestMethod]
    public void Replay_WithoutCharacters_HasNoMarks_AndBrokenMarksAreRejected()
    {
        using var game = new BoxingGame(seed: 1, corners: BotCatalog.Corners("boxer"));
        using var stream = new MemoryStream();
        using (new ReplayRecorder(stream, game, "test"))
        {
        }

        Assert.IsNull(ReplayFile.Read(new MemoryStream(stream.ToArray())).Header.Packages);

        using var broken = new MemoryStream();
        using (var writer = new BinaryWriter(broken, Encoding.UTF8, leaveOpen: true))
        {
            Assert.ThrowsExactly<InvalidDataException>(() => ReplayFile.WriteHeader(writer, new ReplayHeader(1, System.Text.Json.JsonSerializer.Serialize(FighterTuning.Default),
                "x", "0", DateTime.UnixEpoch, BotCatalog.Boxer.Name, BotCatalog.Boxer.ToJson(), BoxerBot.LogicVersion, Packages: [new FighterPackageRef(0, "jin", "md5:bad")])));
        }
    }

    // ---- 教科書 ----

    [TestMethod]
    public void Textbooks_AreAllEmbeddedJson_AndStableThroughTheirJson()
    {
        var resources = typeof(BotCatalog).Assembly.GetManifestResourceNames();
        foreach (var style in BotCatalog.Styles)
        {
            Assert.Contains($"MiniRing.Bots.{style.Name}.json", resources, style.Name);
            Assert.AreEqual(style.ToJson(), BotStyle.FromJson(style.ToJson()).ToJson(), style.Name);
            Assert.AreEqual(style.ToJson(), style.Validated().ToJson(), $"{style.Name}: the textbook is already inside the validated ranges");
        }
    }
}
