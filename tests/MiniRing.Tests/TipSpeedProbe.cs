using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>調べもの: 握った武器の振りの先の速さ（打ちの間の最高 / 当たった所）を型ごとに見る。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class TipSpeedProbe
{
    [TestMethod]
    public void Probe_TipSpeedByFamily()
    {
        foreach (var family in new[] { SwingFamily.Chop, SwingFamily.Side, SwingFamily.Thrust, SwingFamily.Bat })
        {
            foreach (var st in new[] { 0.2f, 0.17f, 0.15f, 0.13f, 0.11f })
            {
                var range = 1.014f;
                var r = SwingTest.Run(WeaponSwing.Default(family) with { StrikeTime = st }, range, gloves: false);
                Console.WriteLine($"TIP {family} st {st} range {range:F2}: peak {r.TipSpeed:F1} hit {r.HitTipSpeed:F1} landed {r.Landed} cells {r.Cells}");
            }
        }
    }
}
