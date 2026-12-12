using MiniRing.Training;
namespace MiniRing.Tests;
[TestClass]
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
}
