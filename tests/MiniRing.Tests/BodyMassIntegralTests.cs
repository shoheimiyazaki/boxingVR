namespace MiniRing.Tests;

/// <summary>
/// 部位の剛体の質量が、ボクセルの積分（セルごとの材質の密度 × セルの体積の和）と一致する（物理レイヤー整理 P4、docs/plans/PHYSICS_LAYERS_REPLAN_2026-12-08.md）。
/// 体の種類・部位の種類で分けず、体のすべての部位を同じ式で比べる。重心・慣性の非対角はまだ剛体へ入れていない（箱の中心が剛体の原点）ので、
/// ここでは質量だけを守る（ずれの大きさは MassCentroidProbe）。
/// </summary>
[TestClass]
public sealed class BodyMassIntegralTests
{
    [TestMethod]
    public void EveryPartsRigidMass_EqualsItsVoxelIntegral()
    {
        using var game = new BoxingGame(seed: 1);
        var checkedGroups = 0;
        foreach (var fighter in new[] { game.Player, game.Cpu })
        {
            var layers = fighter.Voxels!.Layers;
            foreach (var group in layers.GroupBy(l => l.Body.BodyId))
            {
                checkedGroups++;
                var integral = group.Sum(layer => MiniRing.Voxels.BodyMassTable.MassOf(layer.Body.Grid));
                var world = game.World.GetMass(group.Key);
                Assert.AreEqual(integral, world, 1e-3f * integral, $"{group.First().Kind}: rigid mass {world:0.000} kg, voxel integral {integral:0.000} kg");
            }
        }

        Assert.IsGreaterThan(20, checkedGroups, "the body's parts were checked, not nothing");
    }

    /// <summary>素手の拳と握る手の質量は、手の格子の組織の密度の積分と一致する（0.16 → 0.61 kg、体の版 120）。実物の手 0.45 kg より重いのは格子が大きい近道（docs/DEBT.md）。</summary>
    [TestMethod]
    public void TheBareFist_WeighsWhatItsTissuesWeigh_AndTheGrippingHandUsesTheSameTotal()
    {
        var grid = MiniRing.Weapons.Weapon.Build(MiniRing.Weapons.WeaponKind.Fist);
        var integral = MiniRing.Voxels.BodyMassTable.MassOf(grid);
        Assert.AreEqual(integral, MiniRing.Weapons.Weapon.MassOf(MiniRing.Weapons.WeaponKind.Fist), 1e-3f * integral, "the fist's mass is its cells' density times volume");
        Assert.AreEqual(integral, grid.FilledCount * MiniRing.Weapons.GripHand.MassPerCell, 0.01f * integral, "a gripping hand weighs the same as the bare fist");
        Assert.IsInRange(0.4f, 0.7f, integral, $"about a real hand (0.45 kg), a little over: {integral:0.000} kg");
    }
}
