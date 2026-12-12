using System.Text.Json.Nodes;
using MiniRing.Characters;
using MiniRing.FighterKit;

namespace MiniRing.Tests;

/// <summary>版の履歴（card/history）: 編集のたびに前の目録が残る・上限・戻すと中身のハッシュが元と同じ・戻すのも版として残る・不正な入力はファイルを変えない。</summary>
[TestClass]
public sealed class FighterKitHistoryTests
{
    private static string NewRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "vgv_hist_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        Assert.AreEqual(0, FighterKitTests.Kit(root, "new", "hist-test", "--from", "akira").Code);
        return root;
    }

    private static JsonArray Edit(string path, object value) => JsonNode.Parse($$"""[{"path":"{{path}}","value":{{System.Text.Json.JsonSerializer.Serialize(value)}}}]""")!.AsArray();

    [TestMethod]
    public void EditKeepsThePreviousManifestAndRestoreReturnsTheSameHash()
    {
        var root = NewRoot();
        try
        {
            var manifest = FighterPackage.ManifestPath(root, "hist-test");
            var original = File.ReadAllBytes(manifest);
            var originalHash = FighterMcpHistory.HashOf(original);
            Assert.AreEqual(originalHash, FighterPackage.ReadDirectory(FighterPackage.DirectoryOf(root, "hist-test")).Hash, "history hash equals the package hash");
            Assert.AreEqual(0, ((JsonArray)FighterMcpHistory.List(root, "hist-test")["versions"]!).Count);

            FighterMcpData.Edit(root, "hist-test", Edit("name", "First"));
            FighterMcpData.Edit(root, "hist-test", Edit("name", "Second"));
            var list = FighterMcpHistory.List(root, "hist-test");
            Assert.AreEqual(2, ((JsonArray)list["versions"]!).Count);
            Assert.IsTrue(((JsonArray)list["versions"]!).Any(v => (string?)v!["hash"] == originalHash), "the very first manifest is in the history");
            // 履歴を置いても、パッケージの中身のハッシュ（card は外）は編集後の目録だけで決まる
            Assert.AreEqual((string?)list["current"], FighterPackage.ReadDirectory(FighterPackage.DirectoryOf(root, "hist-test")).Hash);

            var restored = FighterMcpHistory.Restore(root, "hist-test", originalHash);
            Assert.IsTrue((bool)restored["changed"]!);
            CollectionAssert.AreEqual(original, File.ReadAllBytes(manifest));
            Assert.AreEqual(originalHash, FighterPackage.ReadDirectory(FighterPackage.DirectoryOf(root, "hist-test")).Hash);
            // 戻すのも 1 つの版: 戻す前の "Second" が履歴に残り、そこへも戻せる
            var after = FighterMcpHistory.List(root, "hist-test");
            Assert.AreEqual(3, ((JsonArray)after["versions"]!).Count);
            Assert.AreEqual(originalHash, (string?)after["current"]);
            Assert.IsFalse((bool)FighterMcpHistory.Restore(root, "hist-test", originalHash)["changed"]!, "restoring the current version is a no-op");
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [TestMethod]
    public void HistoryIsCappedAtFiftyAndDropsTheOldest()
    {
        var root = NewRoot();
        try
        {
            var first = FighterMcpHistory.HashOf(File.ReadAllBytes(FighterPackage.ManifestPath(root, "hist-test")));
            for (var i = 0; i < FighterMcpHistory.MaxVersions + 5; i++) { FighterMcpData.Edit(root, "hist-test", Edit("name", "Name " + i)); }
            var versions = (JsonArray)FighterMcpHistory.List(root, "hist-test")["versions"]!;
            Assert.AreEqual(FighterMcpHistory.MaxVersions, versions.Count);
            Assert.IsFalse(versions.Any(v => (string?)v!["hash"] == first), "the oldest version was dropped");
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [TestMethod]
    public void BadRestoreInputsLeaveTheManifestUntouched()
    {
        var root = NewRoot();
        try
        {
            var manifest = FighterPackage.ManifestPath(root, "hist-test");
            var before = File.ReadAllBytes(manifest);
            Assert.ThrowsExactly<KitException>(() => FighterMcpHistory.Restore(root, "hist-test", "sha256:xyz"));
            Assert.ThrowsExactly<KitException>(() => FighterMcpHistory.Restore(root, "hist-test", FighterPackage.HashPrefix + new string('a', 64)));
            Assert.ThrowsExactly<KitException>(() => FighterMcpHistory.Restore(root, "akira", FighterPackage.HashPrefix + new string('a', 64)), "built-ins have no history");
            Assert.ThrowsExactly<KitException>(() => FighterMcpHistory.List(root, "../x"));
            CollectionAssert.AreEqual(before, File.ReadAllBytes(manifest));
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
