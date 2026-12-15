using MiniRing.Training;
using MiniRing.Characters;
namespace MiniRing.Tests;
[TestClass]
[TestCategory("slow")]
public sealed class AttackLabMigrationTests
{
    [TestMethod]
    public void Measure_MatchesArenaBeforeMigration()
    {
        var result = new AttackLab(1, 4f, 1, _ => { }).Measure("1", 0.08f, 1.05f);
        Assert.AreEqual(1, result.Thrown);
        Assert.AreEqual(1, result.Hits);
        Assert.AreEqual(1, result.HeadHits);
        Assert.AreEqual(32.570713f, result.Energy, 0.001f);
    }

    [TestMethod]
    public void Measure_UsesFighterBodyAndIsRepeatable()
    {
        var fighter = CharacterRoster.Get("akira");
        var taller = fighter with { Build = fighter.Build with { Height = 1.2f, Arms = 1.2f } };
        AttackLab.Result Measure(MiniRing.Characters.FighterCharacter character) =>
            new AttackLab(1, 4f, 1, _ => { }, fighter: character).Measure("1", 0.08f, 1.05f);

        var original = Measure(fighter);
        Assert.AreEqual(original, Measure(fighter));
        Assert.AreNotEqual(original, Measure(taller));
    }
}
