using System.Text.Json.Nodes;
using MiniRing.FighterKit;

namespace MiniRing.Tests;

[TestClass]
[TestCategory("slow")]
public sealed class FighterKitMcpEditTests
{
    [TestMethod]
    public void Edit_ValidatesAllChangesBeforeReplacingManifest()
    {
        var root = Path.Combine(Path.GetTempPath(), "vgv_mcp_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Assert.AreEqual(0, FighterKitTests.Kit(root, "new", "mcp-test", "--from", "akira").Code);
            var manifest = Path.Combine(root, "mcp-test", "fighter.json");
            var before = File.ReadAllBytes(manifest);
            var bad = JsonNode.Parse("""[{"path":"body.build.height","value":9}]""")!.AsArray();
            Assert.ThrowsExactly<KitException>(() => FighterMcpData.Edit(root, "mcp-test", bad));
            CollectionAssert.AreEqual(before, File.ReadAllBytes(manifest));
            var good = JsonNode.Parse("""[{"path":"name","value":"MCP Test"}]""")!.AsArray();
            FighterMcpData.Edit(root, "mcp-test", good);
            Assert.AreEqual("MCP Test", (string?)JsonNode.Parse(File.ReadAllText(manifest))!["name"]);
            Assert.ThrowsExactly<KitException>(() => FighterMcpData.Edit(root, "akira", good));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [TestMethod]
    public void Edit_BuildChangeFitsProfileAutomatically()
    {
        var root = Path.Combine(Path.GetTempPath(), "vgv_mcp_fit_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Assert.AreEqual(0, FighterKitTests.Kit(root, "new", "fit-test", "--from", "akira").Code);
            var manifest = Path.Combine(root, "fit-test", "fighter.json");
            var heightBefore = (double)JsonNode.Parse(File.ReadAllText(manifest))!["profile"]!["heightCm"]!;
            // 体格だけを編集しても、紹介の身長・体重が体から決まる値へ合わせられ、厳しい読み込みを通る。
            FighterMcpData.Edit(root, "fit-test", JsonNode.Parse("""[{"path":"body.build.height","value":1.1}]""")!.AsArray());
            var heightAfter = (double)JsonNode.Parse(File.ReadAllText(manifest))!["profile"]!["heightCm"]!;
            Assert.IsTrue(heightAfter > heightBefore, $"{heightBefore} -> {heightAfter}");
            Assert.AreEqual(0, FighterKitTests.Kit(root, "check", "fit-test", "--quick").Code);
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
