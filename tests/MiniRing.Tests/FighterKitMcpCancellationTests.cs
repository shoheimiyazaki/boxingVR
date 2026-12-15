using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;

namespace MiniRing.Tests;

[TestClass]
[TestCategory("slow")]
public sealed class FighterKitMcpCancellationTests
{
    [TestMethod]
    public async Task CancelledBoutAndTrain_DoNotOverwriteFiles()
    {
        var root = Path.Combine(Path.GetTempPath(), "vgv-mcp-cancel-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        Assert.AreEqual(0, FighterKitTests.Kit(root, "new", "mcp-cancel", "--from", "akira").Code);
        var manifest = Path.Combine(root, "mcp-cancel", "fighter.json");
        var before = File.ReadAllBytes(manifest);
        var replay = Path.Combine(root, "existing.mrrep");
        File.WriteAllText(replay, "keep");
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "vgv-fighter.exe" : "vgv-fighter"))
        {
            UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
        };
        start.ArgumentList.Add("mcp");
        start.Environment["VGV_FIGHTER_ROOT"] = root;
        using var process = Process.Start(start) ?? throw new InvalidOperationException("MCP server did not start.");
        var stderr = process.StandardError.ReadToEndAsync();
        try
        {
            async Task Send(JsonObject message)
            {
                await process.StandardInput.WriteLineAsync(message.ToJsonString());
                await process.StandardInput.FlushAsync();
            }
            async Task<JsonObject> Read() => JsonNode.Parse((await process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(90)))!)!.AsObject();
            async Task<JsonObject> UntilId(int id)
            {
                while (true)
                {
                    var message = await Read();
                    if ((int?)message["id"] == id) { return message; }
                }
            }
            async Task StartCall(int id, string name, JsonObject arguments, string expectedProgress)
            {
                await Send(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = "tools/call",
                    ["params"] = new JsonObject { ["name"] = name, ["arguments"] = arguments, ["_meta"] = new JsonObject { ["progressToken"] = id } } });
                while (true)
                {
                    var message = await Read();
                    if ((string?)message["method"] == "notifications/progress" && (int?)message["params"]?["progressToken"] == id && ((string?)message["params"]?["message"])?.Contains(expectedProgress, StringComparison.Ordinal) == true) { return; }
                    if ((int?)message["id"] == id) { Assert.Fail("Long operation ended before cancellation: " + message); }
                }
            }
            async Task CancelAndWait(int id, int ping)
            {
                await Send(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = "notifications/cancelled", ["params"] = new JsonObject { ["requestId"] = id, ["reason"] = "test" } });
                await Send(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = ping, ["method"] = "tools/call", ["params"] = new JsonObject { ["name"] = "kit_version", ["arguments"] = new JsonObject() } });
                var reply = await UntilId(ping);
                Assert.IsNull(reply["error"], reply.ToJsonString());
            }

            await Send(JsonNode.Parse("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"test","version":"1"}}}""")!.AsObject());
            _ = await UntilId(1);
            await Send(JsonNode.Parse("""{"jsonrpc":"2.0","method":"notifications/initialized"}""")!.AsObject());
            await StartCall(2, "fighter_bout", new JsonObject { ["red"] = "mcp-cancel", ["blue"] = "akira", ["seconds"] = 900, ["replay"] = replay }, "試合");
            await CancelAndWait(2, 3);
            Assert.AreEqual("keep", File.ReadAllText(replay));
            Assert.IsFalse(Directory.EnumerateFiles(root, ".vgv-replay-*").Any());
            CollectionAssert.AreEqual(before, File.ReadAllBytes(manifest));

            await StartCall(4, "fighter_train", new JsonObject { ["id"] = "mcp-cancel", ["drill"] = "bag", ["steps"] = 20, ["evals"] = 8, ["heldout"] = 8, ["seconds"] = 10 }, "練習開始");
            await CancelAndWait(4, 5);
            CollectionAssert.AreEqual(before, File.ReadAllBytes(manifest));
            Assert.IsFalse(File.Exists(Path.Combine(root, "mcp-cancel", "card", "train-backup.json")));
            Assert.IsFalse(Directory.EnumerateDirectories(root).Any(d => Path.GetFileName(d).StartsWith(".mcp-train-", StringComparison.Ordinal)));
            await StartCall(12, "fighter_check", new JsonObject { ["id"] = "mcp-cancel", ["seconds"] = 300, ["standSeconds"] = 30 }, "試合");
            await CancelAndWait(12, 13);
            Assert.IsFalse(File.Exists(Path.Combine(root, "mcp-cancel", "card", "check.json")));
            Assert.IsFalse(File.Exists(Path.Combine(root, "mcp-cancel", "card", "check.md")));
            await Send(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = 6, ["method"] = "tools/call", ["params"] = new JsonObject
            {
                ["name"] = "fighter_check", ["arguments"] = new JsonObject { ["id"] = "mcp-cancel", ["quick"] = true, ["seconds"] = 1, ["standSeconds"] = 0.5 },
            } });
            var check = await UntilId(6);
            var checkEnvelope = JsonNode.Parse((string)check["result"]!["content"]![0]!["text"]!)!;
            Assert.IsTrue((bool)checkEnvelope["ok"]!, check.ToJsonString());
            var zip = Path.Combine(root, "fighter.zip");
            await Send(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = 7, ["method"] = "tools/call", ["params"] = new JsonObject
            {
                ["name"] = "fighter_pack", ["arguments"] = new JsonObject { ["id"] = "mcp-cancel", ["output"] = zip },
            } });
            var pack = await UntilId(7);
            var packEnvelope = JsonNode.Parse((string)pack["result"]!["content"]![0]!["text"]!)!;
            Assert.IsTrue((bool)packEnvelope["ok"]!, pack.ToJsonString());
            Assert.IsTrue(File.Exists(zip));
            await Send(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = 10, ["method"] = "tools/call", ["params"] = new JsonObject
            {
                ["name"] = "fighter_debug", ["arguments"] = new JsonObject { ["kind"] = "hitlog", ["red"] = "mcp-cancel", ["blue"] = "akira", ["seconds"] = 0.1, ["kinds"] = "hits" },
            } });
            var debug = await UntilId(10);
            var debugEnvelope = JsonNode.Parse((string)debug["result"]!["content"]![0]!["text"]!)!;
            Assert.IsTrue((bool)debugEnvelope["ok"]!, debug.ToJsonString());
            Assert.IsTrue(File.Exists(Path.Combine(root, "mcp-cancel_vs_akira_hitlog.hits.csv")));
            await Send(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = 11, ["method"] = "tools/call", ["params"] = new JsonObject
            {
                ["name"] = "fighter_debug", ["arguments"] = new JsonObject { ["kind"] = "hitlog", ["red"] = "akira", ["blue"] = "mcp-cancel", ["seconds"] = 0.1 },
            } });
            var debugSecond = await UntilId(11);
            var debugSecondEnvelope = JsonNode.Parse((string)debugSecond["result"]!["content"]![0]!["text"]!)!;
            Assert.IsTrue((bool)debugSecondEnvelope["ok"]!, debugSecond.ToJsonString());
            Assert.IsTrue(File.Exists(Path.Combine(root, "akira_vs_mcp-cancel_hitlog.hits.csv")));
            Assert.IsTrue(File.Exists(Path.Combine(root, "mcp-cancel_vs_akira_hitlog.hits.csv")));
            var cliTrain = FighterKitTests.Kit(root, "train", "mcp-cancel", "--drill", "bag", "--steps", "1", "--evals", "2",
                "--heldout", "2", "--seconds", "2", "--dry-run").Json;
            await Send(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = 8, ["method"] = "tools/call", ["params"] = new JsonObject
            {
                ["name"] = "fighter_train", ["arguments"] = new JsonObject { ["id"] = "mcp-cancel", ["drill"] = "bag",
                    ["steps"] = 1, ["evals"] = 2, ["heldout"] = 2, ["seconds"] = 2, ["dryRun"] = true },
            } });
            var trainReply = await UntilId(8);
            var trainEnvelope = JsonNode.Parse((string)trainReply["result"]!["content"]![0]!["text"]!)!;
            Assert.IsTrue(JsonNode.DeepEquals(cliTrain, trainEnvelope), "CLI and MCP dry-run training must match: " + trainEnvelope);
            CollectionAssert.AreEqual(before, File.ReadAllBytes(manifest));

            await Send(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = 9, ["method"] = "tools/call", ["params"] = new JsonObject
            {
                ["name"] = "fighter_train", ["arguments"] = new JsonObject { ["id"] = "mcp-cancel", ["drill"] = "bag",
                    ["steps"] = 1, ["evals"] = 2, ["heldout"] = 2, ["seconds"] = 2 },
            } });
            var savedReply = await UntilId(9);
            var savedEnvelope = JsonNode.Parse((string)savedReply["result"]!["content"]![0]!["text"]!)!;
            Assert.IsTrue((bool)savedEnvelope["ok"]!, savedReply.ToJsonString());
            CollectionAssert.AreEqual(before, File.ReadAllBytes(Path.Combine(root, "mcp-cancel", "card", "train-backup.json")));
            Assert.IsTrue(JsonNode.Parse(File.ReadAllText(manifest))!["record"]!.AsArray().Any(r => (string?)r!["kind"] == "train"));
        }
        finally
        {
            process.StandardInput.Close();
            if (!process.WaitForExit(5000)) { process.Kill(entireProcessTree: true); process.WaitForExit(); }
            _ = await stderr;
            Directory.Delete(root, recursive: true);
        }
    }
}
