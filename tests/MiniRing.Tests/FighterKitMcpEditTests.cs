using System.Text.Json.Nodes;
using MiniRing.FighterKit;

namespace MiniRing.Tests;

[TestClass]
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
}
