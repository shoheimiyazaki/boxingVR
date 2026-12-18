using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>調査用（2026-12-13）: 刀・ロングソードの質量と重心（材質の密度 × 体積）を、握り・鍔からの距離で出す。柄頭のおもりが体に要るかの測り。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class WeaponBalanceProbe
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void Print_CenterOfMass()
    {
        foreach (var kind in new[] { WeaponKind.Longsword, WeaponKind.Katana })
        {
            var grid = Weapon.Build(kind);
            var (nx, ny, nz) = grid.Dimensions;
            double mass = 0, moment = 0;
            for (var x = 0; x < nx; x++)
            {
                for (var y = 0; y < ny; y++)
                {
                    for (var z = 0; z < nz; z++)
                    {
                        var m = grid.At(x, y, z);
                        if (m == 0)
                        {
                            continue;
                        }

                        var dm = grid.CellVolume * grid.Palette[m].MechanicsOrDefault.Density;
                        mass += dm;
                        moment += dm * grid.CellCenter(x, y, z).X;
                    }
                }
            }

            var com = (float)(moment / mass);
            var grip = Weapon.GripOf(kind).X;
            var tip = Weapon.TipOf(kind).X;
            var pommel = -grid.HalfExtents.X;
            TestContext.WriteLine($"{kind}: 質量 {mass:0.000} kg、重心 x={com:0.000}（柄頭の端 {pommel:0.000}、上の手 {grip:0.000}、切っ先 {tip:0.000}）。重心は上の手から {(com - grip) * 100:0.0} cm 先、全長の {(com - pommel) / (tip - pommel) * 100:0} %");
        }
    }
}
