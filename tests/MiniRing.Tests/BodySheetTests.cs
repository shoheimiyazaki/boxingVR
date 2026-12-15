using MiniRing.Characters;
using MiniRing.Diagnostics;
using MiniRing.FighterKit;
using ModelContextProtocol.Protocol;
using System.Text.Json.Nodes;

namespace MiniRing.Tests;

[TestClass]
public sealed class BodySheetTests
{
    [TestMethod]
    public void ReadsPhysicalBodyAndCirculation()
    {
        var red = CharacterRoster.All[0];
        using var game = new BoxingGame(seed: 1, corners: CharacterBout.For(red, CharacterRoster.All[1], 1));
        var fighter = game.Player;
        var sheet = BodySheet.Read(fighter);
        Assert.AreEqual(fighter.TotalMass, sheet.Body.MassKg, 0.001f);
        Assert.AreEqual(fighter.AllParts.Sum(game.World.GetMass), sheet.Body.Parts.Sum(p => p.MassKg), 0.001f);
        Assert.AreEqual(red.Build.SectionRatio, sheet.Body.MuscleSectionRatio, 0.0001f);
        Assert.AreEqual(fighter.HeartCapacity, sheet.Circulation.HeartCapacityWatts, 0.0001f);
        Assert.AreEqual(fighter.DeliveryOf(MuscleRegion.LeftArm), sheet.Circulation.Regions.Single(r => r.Region == MuscleRegion.LeftArm).DeliveryWatts, 0.0001f);
        Assert.AreEqual(fighter.Voxels!.Parts.Sum(p => p.Body.Grid.FilledCount), sheet.Materials.Sum(m => m.Cells));
    }

    [TestMethod]
    public void ConditionChangesHeartCapacityByItsConfiguredMultiplier()
    {
        var red = CharacterRoster.All[0];
        var condition = BodyConditions.Get("heart-failure").Tissues;
        var plain = red with { Build = red.Build with { Condition = MiniRing.Materials.TissueCondition.None } };
        var sick = plain with { Build = plain.Build with { Condition = condition } };
        var opponent = CharacterRoster.All[1];
        using var normalGame = new BoxingGame(seed: 1, corners: CharacterBout.For(plain, opponent, 1));
        using var sickGame = new BoxingGame(seed: 1, corners: CharacterBout.For(sick, opponent, 1));
        var normal = BodySheet.Read(normalGame.Player).Circulation.HeartCapacityWatts;
        var affected = BodySheet.Read(sickGame.Player).Circulation.HeartCapacityWatts;
        Assert.AreEqual(normal * condition.HeartPower, affected, 0.001f);
    }

    [TestMethod]
    public void MeasureWorksWithoutAWindowAndRejectsUnknownKinds()
    {
        var id = CharacterRoster.All[0].Id;
        foreach (var kind in new[] { "body", "circulation", "materials" })
        {
            var result = FighterMcpTools.Measure(id, kind);
            Assert.IsFalse(result.IsError == true);
            var json = JsonNode.Parse(((TextContentBlock)result.Content[0]).Text)!;
            Assert.AreEqual(kind, (string?)json["result"]!["kind"]);
            Assert.IsNotNull(json["result"]!["measurement"]);
        }
        Assert.IsTrue(FighterMcpTools.Measure(id, "invalid").IsError == true);
    }
}
