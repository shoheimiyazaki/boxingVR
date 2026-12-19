using MiniRing.Arena;

namespace MiniRing.Tests;

[TestClass]
public sealed class DamageDealtTallyTests
{
    [TestMethod]
    public void Tally_CarriesDamageAcrossABodyRebuild()
    {
        var tally = new DamageDealtTally();
        tally.Observe(30f, 10f);
        tally.Observe(77f, 20f);
        // K.O. の後に世界が作り直され、体の TotalDamage が 0 に戻る。
        tally.Observe(0f, 0f);
        tally.Observe(5f, 2f);

        Assert.AreEqual(82f, tally.Red(5f), 1e-4f, "作り直される前の 77 を持ち越す");
        Assert.AreEqual(22f, tally.Blue(2f), 1e-4f);
    }

    [TestMethod]
    public void Tally_IsPlainWhenNothingIsRebuilt()
    {
        var tally = new DamageDealtTally();
        tally.Observe(10f, 0f);
        tally.Observe(40f, 3f);
        Assert.AreEqual(40f, tally.Red(40f), 1e-4f);
        Assert.AreEqual(3f, tally.Blue(3f), 1e-4f);
    }
}
