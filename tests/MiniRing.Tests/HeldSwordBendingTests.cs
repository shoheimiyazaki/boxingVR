using System.Numerics;
using Aigis.Physics.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 手の支え（体の版 154）: 握られた剣の折れは、握りの点につながった腕の質量（<see cref="BeamHold"/>）を梁に足して調べる。
/// 見るのは物理の関係だけ（寸法・位置の写しは持たない）: 質量が 0 なら自由な梁と同じ・質量が増えるほど刃の断面の曲げは大きく（握りが動かない片持ちへ近づく）・
/// 握りから打たれた点までの片持ちは自由な梁より柔らかい（力の上限 √(2 E k) が下がる）。
/// </summary>
[TestClass]
public sealed class HeldSwordBendingTests
{
    private static readonly WeaponKind[] Swords = [WeaponKind.Longsword, WeaponKind.IronSword, WeaponKind.Katana];

    private static (VoxelBreak? Worst, Vector3 Grip, Vector3 Tip) Setup(WeaponKind kind, float holdMass, float pushFraction = 0.9f)
    {
        var grid = Weapon.Build(kind);
        var grip = Weapon.GripOf(kind);
        var half = grid.HalfExtents;
        Assert.IsTrue(MathF.Abs(grip.X) < half.X, $"{kind}: the grip is inside the grid");
        // 握りの反対側の端（刃の先）の近くを平たい面の向き（Z）から押す。
        var tipSide = grip.X > 0f ? -1f : 1f;
        var tip = new Vector3(tipSide * half.X * pushFraction, 0f, 0f);
        BeamHold? hold = holdMass > 0f ? new BeamHold(new Vector3(grip.X, 0f, 0f), holdMass) : null;
        return (VoxelBending.WorstBend(grid, tip, Vector3.UnitZ * 200f, hold: hold), grip, tip);
    }

    [TestMethod]
    public void NoMassAtTheGrip_IsTheFreeBeam()
    {
        foreach (var kind in Swords)
        {
            var free = Setup(kind, 0f).Worst!.Value;
            var tiny = Setup(kind, 1e-9f).Worst!.Value;
            Assert.AreEqual(free.Ratio, tiny.Ratio, free.Ratio * 1e-3f, $"{kind}: a mass of nothing changes nothing");
            Assert.AreEqual(free.Slice, tiny.Slice, kind.ToString());
        }
    }

    [TestMethod]
    public void AHeavierHand_NeverBendsLess_TowardAClampedCantilever()
    {
        foreach (var kind in Swords)
        {
            var previous = 0f;
            foreach (var mass in new[] { 0f, 0.3f, 1f, 3f, 30f, 3000f })
            {
                var ratio = Setup(kind, mass).Worst!.Value.Ratio;
                Assert.IsTrue(ratio >= previous * 0.999f, $"{kind}: mass {mass} kg gives {ratio:0.000} < {previous:0.000}");
                previous = ratio;
            }

            // 握りがほとんど動かない（質量が桁違いに大きい）とき、断面が受けるモーメントは F × 打たれた点からの距離（片持ち）に近づく: 30 kg と 3000 kg の差は小さい。
            // 刃は腕よりずっと軽いので、自由に飛ぶ剣でも断面のモーメントは片持ちにほぼ等しい（測った: 差は 1〜10%）。だから手の質量は、モーメントでは小さく効く。
            var a = Setup(kind, 30f).Worst!.Value.Ratio;
            var b = Setup(kind, 3000f).Worst!.Value.Ratio;
            Assert.AreEqual(b, a, b * 0.15f, $"{kind}: 30 kg is nearly a fixed grip");
            var free = Setup(kind, 0f).Worst!.Value.Ratio;
            Assert.IsTrue(b >= free && b < free * 1.5f, $"{kind}: a fixed grip is a cantilever; the free sword (a light blade) is already close to it ({free:0.000} -> {b:0.000})");
        }
    }

    [TestMethod]
    public void BetweenTheGripAndTheBlowThe_BeamIsASofterCantilever_ThanTheFreeBeam()
    {
        foreach (var kind in Swords)
        {
            var (_, grip, tip) = Setup(kind, 0f);
            var grid = Weapon.Build(kind);
            var free = VoxelBending.BeamStiffness(grid, Vector3.UnitZ)!.Value;
            var held = VoxelBending.BeamStiffness(grid, Vector3.UnitZ, heldAt: new Vector3(grip.X, 0f, 0f), pushedAt: tip)!.Value;
            Assert.IsTrue(held < free, $"{kind}: a tip push against the grip is softer ({held:0} < {free:0} N/m)");
            // 押された点が握りの近くなら硬い（片持ちの 3 E I / l³ は l が短いほど大きい）。
            var near = VoxelBending.BeamStiffness(grid, Vector3.UnitZ, heldAt: new Vector3(grip.X, 0f, 0f), pushedAt: new Vector3(grip.X + (tip.X > 0f ? 0.5f : -0.5f) * MathF.Abs(tip.X - grip.X), 0f, 0f))!.Value;
            Assert.IsTrue(near > held, $"{kind}: nearer the grip is stiffer");
        }
    }
}
