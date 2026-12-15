using System.Text.Json.Nodes;
using MiniRing.FighterKit;
using MiniRing.Characters;
using MiniRing.Training;
using ModelContextProtocol.Protocol;

namespace MiniRing.Tests;

/// <summary>MCP play: 袋打ちの 1 発ごとの値は測定器（BagMeter）の値そのまま・同じ種なら同じ・不正な入力と武器のファイターは断る。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class FighterKitPlayTests
{
    private static JsonObject Run(string id, string technique, double seconds, int seed = 1)
    {
        var result = FighterMcpTools.Play(id, technique, seconds, seed);
        var text = ((TextContentBlock)result.Content[0]).Text;
        var json = JsonNode.Parse(text)!.AsObject();
        return json;
    }

    [TestMethod]
    public void ValuesEqualTheBagMeterOfTheSameSession()
    {
        var fighter = CharacterRoster.All.First(c => c.Weapon is null);
        var json = Run(fighter.Id, "jab", 6);
        Assert.IsTrue((bool)json["ok"]!, json.ToJsonString());
        var direct = BagSession.Run(fighter.Style, fighter.Build, [new BagRound("1", 6f)], 1);
        var punches = json["result"]!["punches"]!.AsArray();
        Assert.IsTrue(punches.Count > 0, "a 6 s jab set lands on the bag");
        Assert.AreEqual(direct.Punches.Count, punches.Count);
        for (var i = 0; i < punches.Count; i++)
        {
            Assert.AreEqual(Math.Round(direct.Punches[i].Impulse, 3), (double)punches[i]!["impulseNs"]!, 1e-9);
            Assert.AreEqual(Math.Round(direct.Punches[i].Energy, 3), (double)punches[i]!["energyJ"]!, 1e-9);
            Assert.AreEqual(Math.Round(direct.Punches[i].Speed, 3), (double)punches[i]!["approachSpeedMs"]!, 1e-9);
        }
        Assert.AreEqual(direct.Thrown.Values.Sum(), (int)json["result"]!["thrown"]!);
        Assert.AreEqual(json["result"]!.ToJsonString(), Run(fighter.Id, "jab", 6)["result"]!.ToJsonString(), "same seed, same values");
    }

    [TestMethod]
    public void BadInputsAreRefused()
    {
        var fighter = CharacterRoster.All.First(c => c.Weapon is null);
        Assert.IsFalse((bool)Run(fighter.Id, "kick", 6)["ok"]!);
        Assert.IsFalse((bool)Run(fighter.Id, "jab", 1)["ok"]!);
        var armed = CharacterRoster.All.FirstOrDefault(c => c.Weapon is not null);
        if (armed is not null) { Assert.IsFalse((bool)Run(armed.Id, "jab", 6)["ok"]!, "weapon fighters cannot use the bag"); }
    }
}
