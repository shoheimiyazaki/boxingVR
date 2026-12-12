using System.Text.Json.Nodes;
using System.Numerics;
using MiniRing.Characters;
using MiniRing.FighterKit;
using ModelContextProtocol.Protocol;

namespace MiniRing.Tests;

[TestClass]
[TestCategory("slow")]
public sealed class FighterKitSparTests
{
    private static JsonObject Run(string red, string blue, string? dummy = null, double seconds = 1)
    {
        var result = FighterMcpTools.Spar(red, blue, seconds, 7, dummy);
        return JsonNode.Parse(((TextContentBlock)result.Content[0]).Text)!.AsObject();
    }

    [TestMethod]
    public void SameSeedHasSameResultForCharactersAndDummies()
    {
        var fighters = CharacterRoster.All.Where(c => c.Weapon is null).Take(2).ToArray();
        foreach (var mode in new string?[] { null, "still", "guard", "evade" })
        {
            var first = Run(fighters[0].Id, fighters[1].Id, mode);
            var second = Run(fighters[0].Id, fighters[1].Id, mode);
            Assert.IsTrue((bool)first["ok"]!, first.ToJsonString());
            Assert.AreEqual(first["result"]!["checksum"]!.ToString(), second["result"]!["checksum"]!.ToString());
            Assert.IsNotNull(first["result"]!["red"]!["damageTakenByZone"]);
        }
    }

    [TestMethod]
    public void InvalidArgumentsAreRefused()
    {
        var id = CharacterRoster.All[0].Id;
        Assert.IsFalse((bool)Run(id, id, "unknown")["ok"]!);
        Assert.IsFalse((bool)Run(id, id, seconds: double.NaN)["ok"]!);
        Assert.IsFalse((bool)Run(id, id, seconds: double.Epsilon)["ok"]!);
        Assert.IsFalse((bool)Run(id, "missing-fighter")["ok"]!);
    }

    [TestMethod]
    public void UserFightersResolveOnBothSides()
    {
        var root = Path.Combine(Path.GetTempPath(), "spar_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Assert.AreEqual(ExitCodes.Ok, FighterKitTests.Kit(root, "new", "spar-red", "--from", "akira").Code);
            Assert.AreEqual(ExitCodes.Ok, FighterKitTests.Kit(root, "new", "spar-blue", "--from", "akira").Code);
            var result = FighterMcpTools.Spar("spar-red", "spar-blue", 0.1, 1, root: root);
            var json = JsonNode.Parse(((TextContentBlock)result.Content[0]).Text)!;
            Assert.IsTrue((bool)json["ok"]!, json.ToJsonString());
            Assert.AreEqual("spar-blue", (string?)json["result"]!["blue"]!["id"]);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [TestMethod]
    public void GuardHandsArePhysicallyInFrontOfHead()
    {
        var fighter = CharacterRoster.All.First(c => c.Weapon is null);
        var corners = CharacterBout.For(fighter, fighter, 1) with
        {
            Player = _ => new DummyControl(DummyMode.Still),
            Cpu = _ => new DummyControl(DummyMode.Guard),
            RedBotStyle = null,
        };
        using var game = new BoxingGame(seed: 1, corners: corners);
        for (var i = 0; i < 120; i++) { game.Step(default, 1f / 60f); }
        var body = game.Cpu;
        var forward = body.Frame.Forward;
        foreach (var hand in new[] { Hand.Left, Hand.Right })
        {
            var delta = body.GloveCenter(hand) - body.HeadPosition;
            Assert.IsTrue(Vector3.Dot(delta, forward) > 0f, $"{hand}: {delta}");
        }
    }
}
