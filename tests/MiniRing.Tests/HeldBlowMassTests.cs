using Aigis.Physics.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 握った武器の打撃が頭を揺らす質量（<see cref="BoxingGame"/> の HeldBlow）: 斬るエネルギーと同じ有効質量で、拳と同じ衝突の式で運ぶ。
/// 前は、拳の後ろの体の重さをそのまま足していて、ロングソードの 1 打が 5〜15 kg の物で打ったのと同じだけ頭を回していた。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class HeldBlowMassTests
{
    [TestMethod]
    [DataRow(SwingFamily.Chop)]
    [DataRow(SwingFamily.Side)]
    public void AHeldBlow_WithTheStrikingEnd_CarriesNoMoreThanTheWholeWeaponWould(SwingFamily family)
    {
        var blows = new List<(float Speed, float Momentum)>();
        var held = 0f;
        SwingTest.Run(WeaponSwing.Default(family), 0.9577f, (game, _, _) =>
        {
            var weapon = game.WeaponOf(game.Player);
            held = weapon is null ? held : game.World.GetMass(weapon.Body.BodyId);
            blows.AddRange(game.WeaponHits.Where(h => h.Attacker == game.Player).Select(h => (h.Speed, h.Momentum)));
        }, gloves: false);

        Assert.IsNotEmpty(blows, "the swing lands");
        foreach (var (speed, momentum) in blows)
        {
            Console.WriteLine($"{family}: {speed:F2} m/s, {momentum:F2} kg m/s = {momentum / speed:F2} kg (the whole weapon {held:F2} kg)");
            // 打つ端は手から遠く、手首が折れるので、そこの有効質量は武器の全質量に届かない（HeldBladeMassTests）。反発の分だけ運動量は増える。
            Assert.IsLessThan((1f + VoxelContact.Restitution) * held, momentum / speed, "the arms and the trunk cannot reach the striking end through the wrists");
        }
    }
}
