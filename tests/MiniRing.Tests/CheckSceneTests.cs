using MiniRing.Characters;
using MiniRing.FighterKit;
using ModelContextProtocol.Protocol;
using System.Text.Json.Nodes;

namespace MiniRing.Tests;

[TestClass]
[TestCategory("slow")]
public sealed class CheckSceneTests
{
    [TestMethod]
    public void DrillScenes_ReproduceMeasurements()
    {
        var root = Path.Combine(Path.GetTempPath(), "check_drills_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var (code, json) = FighterKitTests.Kit(root, "check", "akira", "--quick", "--seed", "3");
            Assert.AreEqual(ExitCodes.Ok, code, json.ToJsonString());
            foreach (var name in new[] { "drill-attack", "drill-guard" })
            {
                var step = json["result"]!["steps"]!.AsArray().Single(s => (string?)s!["name"] == name)!;
                var scene = step["scene"]!;
                var replay = DrillScene.Run(root, (string)scene["type"]!, (string)scene["fighter"]!, (int)scene["seed"]!, (float)scene["seconds"]!);
                Assert.AreEqual(step["data"]!.ToJsonString(), replay.ToJsonString(), name);
                var response = FighterMcpTools.DrillSceneReplay((string)scene["type"]!, (string)scene["fighter"]!, (int)scene["seed"]!, (float)scene["seconds"]!, root);
                Assert.IsFalse(response.IsError == true);
                var envelope = JsonNode.Parse(((TextContentBlock)response.Content[0]).Text!)!;
                Assert.IsTrue(JsonNode.DeepEquals(step["data"], envelope["result"]), name);
            }
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [TestMethod]
    public void BoutScenes_ReproduceTheCheckBout()
    {
        var root = Path.Combine(Path.GetTempPath(), "check_scene_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var (code, json) = FighterKitTests.Kit(root, "check", "akira", "--vs", "jin", "--seconds", "1", "--stand-seconds", "0.5", "--seed", "3");
            Assert.AreEqual(ExitCodes.Ok, code, json.ToJsonString());
            var result = json["result"]!;
            foreach (var name in new[] { "bout", "techniques", "self-weapon", "determinism" })
            {
                var scene = result["steps"]!.AsArray().Single(s => (string?)s!["name"] == name)!["scene"]!;
                Assert.AreEqual("spar", (string?)scene["type"]);
                var replay = KitBout.Spar(CharacterRoster.Get((string)scene["red"]!), CharacterRoster.Get((string)scene["blue"]!), (int)scene["seed"]!, (float)scene["seconds"]!, null);
                Assert.AreEqual((string?)result["bout"]!["checksum"], replay.ToJson()["checksum"]!.GetValue<string>());
            }
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
