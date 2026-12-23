namespace MiniRing.Tests;

/// <summary>調べもの: <see cref="HeldBladeMassTests"/> の比べを、ほかの武器と刃の全部の所で並べる。</summary>
[TestClass]
[TestCategory("Probe")]
public class BladeMassProbe
{
    [TestMethod]
    public void EveryWeapon_AlongTheWholeBlade()
    {
        foreach (var id in new[] { "jin", "konrad", "sean", "edgar", "daichi" })
        {
            Console.WriteLine($"== {id}");
            HeldBladeMassTests.Measure(id, [0.05f, 0.2f, 0.35f, 0.5f, 0.65f, 0.8f, 0.95f]).ForEach(Console.WriteLine);
        }
    }
}
