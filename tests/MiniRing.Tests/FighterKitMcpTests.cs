using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;

namespace MiniRing.Tests;

[TestClass]
[TestCategory("slow")]
public sealed class FighterKitMcpTests
{
    private static readonly string[] ExpectedTools = ["fighter_moves", "fighter_move_validate", "fighter_list", "fighter_new", "fighter_check", "fighter_bout", "fighter_train", "fighter_pack", "fighter_import", "fighter_replay", "fighter_debug", "fighter_fit_profile", "fighter_schema", "kit_version", "fighter_read", "fighter_edit", "fighter_render", "fighter_history", "fighter_restore", "ask_user", "get_feedback", "compare_versions", "ct", "studio_open", "studio_status", "show", "narrate", "capture", "measure", "play", "spar", "drill_scene", "studio_play_scene", "studio_edit_move", "studio_undo_move", "fighter_brain", "fighter_brain_write"];

    [TestMethod]
    public async Task Stdio_ListsToolsAndPreservesCliEnvelopeAndFailedEdits()
    {
        var root = Path.Combine(Path.GetTempPath(), "vgv-mcp-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "vgv-fighter.exe" : "vgv-fighter"))
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        start.ArgumentList.Add("mcp");
        start.Environment["VGV_FIGHTER_ROOT"] = root;
        using var process = Process.Start(start) ?? throw new InvalidOperationException("MCP server did not start.");
        var stderr = process.StandardError.ReadToEndAsync();
        try
        {
            async Task<JsonObject> Request(int id, string method, JsonObject parameters)
            {
                var request = new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method, ["params"] = parameters };
                await process.StandardInput.WriteLineAsync(request.ToJsonString());
                await process.StandardInput.FlushAsync();
                while (true)
                {
                    var line = await process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(90));
                    Assert.IsNotNull(line, "Server exited before answering.");
                    var message = JsonNode.Parse(line)!.AsObject();
                    if ((int?)message["id"] == id)
                    {
                        Assert.IsNull(message["error"], message.ToJsonString());
                        return message["result"]!.AsObject();
                    }
                }
            }

            async Task<JsonObject> Tool(int id, string name, JsonObject args)
            {
                var result = await Request(id, "tools/call", new JsonObject { ["name"] = name, ["arguments"] = args });
                return JsonNode.Parse((string)result["content"]![0]!["text"]!)!.AsObject();
            }

            await Request(1, "initialize", JsonNode.Parse("""{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"test","version":"1"}}""")!.AsObject());
            await process.StandardInput.WriteLineAsync("""{"jsonrpc":"2.0","method":"notifications/initialized"}""");
            await process.StandardInput.FlushAsync();
            var tools = await Request(2, "tools/list", []);
            var names = tools["tools"]!.AsArray().Select(t => (string)t!["name"]!).ToHashSet(StringComparer.Ordinal);
            CollectionAssert.AreEquivalent(ExpectedTools, names.ToArray());

            var cli = FighterKitTests.Kit(root, "list").Json;
            var mcp = await Tool(3, "fighter_list", []);
            Assert.IsTrue(JsonNode.DeepEquals(cli, mcp), "CLI and MCP must return the same envelope.");
            var created = await Tool(4, "fighter_new", new JsonObject { ["id"] = "mcp-test", ["from"] = "akira" });
            Assert.IsTrue((bool)created["ok"]!, created.ToJsonString());
            var moveFolder = Path.Combine(root, "mcp-test", "moves");
            Directory.CreateDirectory(moveFolder);
            var movePath = Path.Combine(moveFolder, "jab.move.json");
            new MiniRing.Motion.MoveFile { Id = "jab", Kind = "punch", Punch = MiniRing.Bots.PunchBook.Default.Jab with { Duration = 1f } }.Save(movePath);
            var moves = await Tool(30, "fighter_moves", new JsonObject { ["id"] = "mcp-test" });
            Assert.AreEqual("jab.move.json", (string?)moves["result"]!["files"]![0]);
            var validMove = await Tool(31, "fighter_move_validate", new JsonObject { ["id"] = "mcp-test", ["file"] = "jab.move.json" });
            Assert.IsTrue((bool)validMove["ok"]!);
            var editedMove = await Tool(32, "studio_edit_move", new JsonObject { ["id"] = "mcp-test", ["move"] = "jab", ["values"] = new JsonObject { ["lateral"] = 0.4 } });
            Assert.IsTrue((bool)editedMove["ok"]!);
            Assert.IsNotNull(editedMove["measure"], editedMove.ToJsonString());
            Assert.IsNotNull(editedMove["measure"]!["before"]!["impulseNs"]);
            Assert.AreEqual(.4f, MiniRing.Motion.MoveFile.Load(movePath).Punch!.Lateral, 1e-6f);
            var beforeInvalidMove = File.ReadAllText(movePath);
            var rejectedEdit = await Tool(33, "studio_edit_move", new JsonObject { ["id"] = "mcp-test", ["move"] = "jab", ["values"] = new JsonObject { ["lateral"] = 999 } });
            Assert.IsFalse((bool)rejectedEdit["ok"]!);
            Assert.AreEqual(beforeInvalidMove, File.ReadAllText(movePath));
            Assert.AreEqual(1f, (float)validMove["result"]!["diff"]!["Duration"]!["after"]!);
            var flowPath = Path.Combine(moveFolder, "flow-men.move.json");
            var flow = MiniRing.Motion.MoveExport.KatanaFlows().Single(m => m.Id == "flow-men");
            var cut = flow.Cuts![0];
            var hand = cut.Hand.ToArray();
            hand[1] = hand[1] with { Fist = hand[1].Fist + new System.Numerics.Vector3(0.2f, 0f, 0f) };
            (flow with { Cuts = [cut with { Hand = hand }] }).Save(flowPath);
            var validFlow = await Tool(33, "fighter_move_validate", new JsonObject { ["id"] = "mcp-test", ["file"] = "flow-men.move.json" });
            Assert.IsTrue((bool)validFlow["ok"]!, validFlow.ToJsonString());
            Assert.IsNotNull(validFlow["result"]!["diff"]!["Cuts"]);
            File.Delete(flowPath);
            File.WriteAllText(movePath, "{}");
            var invalidMove = await Tool(32, "fighter_move_validate", new JsonObject { ["id"] = "mcp-test", ["file"] = "jab.move.json" });
            Assert.IsFalse((bool)invalidMove["ok"]!);
            File.Delete(movePath);            var read = await Tool(5, "fighter_read", new JsonObject { ["id"] = "mcp-test" });
            Assert.AreEqual("mcp-test", (string?)read["result"]!["manifest"]!["id"]);
            Assert.IsNotNull(read["result"]!["resolvedStyle"]);
            var manifest = Path.Combine(root, "mcp-test", "fighter.json");
            var before = File.ReadAllBytes(manifest);
            var bad = await Tool(6, "fighter_edit", JsonNode.Parse("""{"id":"mcp-test","edits":[{"path":"body.build.height","value":9}]}""")!.AsObject());
            Assert.IsFalse((bool)bad["ok"]!);
            CollectionAssert.AreEqual(before, File.ReadAllBytes(manifest));
            var builtin = await Tool(7, "fighter_edit", JsonNode.Parse("""{"id":"akira","edits":[{"path":"name","value":"x"}]}""")!.AsObject());
            Assert.IsFalse((bool)builtin["ok"]!);
            var good = await Tool(8, "fighter_edit", JsonNode.Parse("""{"id":"mcp-test","edits":[{"path":"name","value":"MCP Test"}]}""")!.AsObject());
            Assert.IsTrue((bool)good["ok"]!, good.ToJsonString());
            var noBrain = await Tool(40, "fighter_brain", new JsonObject { ["id"] = "mcp-test" });
            Assert.IsFalse((bool)noBrain["result"]!["hasBrain"]!, noBrain.ToJsonString());
            var brainPath = Path.Combine(root, "mcp-test", "mind", "brain.luau");
            var wrote = await Tool(41, "fighter_brain_write", new JsonObject { ["id"] = "mcp-test", ["script"] = "return function(s) return rules() end" });
            Assert.IsTrue((bool)wrote["ok"]!, wrote.ToJsonString());
            Assert.IsTrue(File.Exists(brainPath));
            var withBrain = await Tool(42, "fighter_brain", new JsonObject { ["id"] = "mcp-test" });
            Assert.IsTrue((bool)withBrain["result"]!["hasBrain"]!);
            var goodBytes = File.ReadAllBytes(brainPath);
            var broken = await Tool(43, "fighter_brain_write", new JsonObject { ["id"] = "mcp-test", ["script"] = "return function(s" });
            Assert.IsFalse((bool)broken["ok"]!, broken.ToJsonString());
            CollectionAssert.AreEqual(goodBytes, File.ReadAllBytes(brainPath), "壊れたスクリプトは元を変えない");
            var removed = await Tool(44, "fighter_brain_write", new JsonObject { ["id"] = "mcp-test", ["script"] = "" });
            Assert.IsTrue((bool)removed["ok"]!, removed.ToJsonString());
            Assert.IsFalse(File.Exists(brainPath));
            var pack = await Tool(9, "fighter_pack", new JsonObject { ["id"] = "mcp-test" });
            Assert.IsTrue((bool)pack["ok"]!, pack.ToJsonString());
            Assert.AreEqual(Path.Combine(root, "mcp-test.zip"), (string?)pack["result"]!["zip"]);
            Assert.IsTrue(File.Exists(Path.Combine(root, "mcp-test.zip")));
        }
        finally
        {
            process.StandardInput.Close();
            if (!process.WaitForExit(5000)) { process.Kill(entireProcessTree: true); process.WaitForExit(); }
            var log = await stderr;
            Assert.AreEqual(0, process.ExitCode, log);
            Directory.Delete(root, recursive: true);
        }
    }
}
