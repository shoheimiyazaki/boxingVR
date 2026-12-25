using System.Numerics;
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
        var blows = new List<(float Speed, float Momentum, float Reach)>();
        var held = 0f;
        SwingTest.Run(WeaponSwing.Default(family), 0.9577f, (game, _, _) =>
        {
            var weapon = game.WeaponOf(game.Player);
            held = weapon is null ? held : game.World.GetMass(weapon.Body.BodyId);
            // その点に武器が自分だけで見せる質量と、当たった速さで手首を通る腕の質量（歩の後の姿勢で読むので、式の中の値とは数 % ずれる）。
            blows.AddRange(game.WeaponHits.Where(h => h.Attacker == game.Player).Select(h => (h.Speed, h.Momentum,
                game.Player.PointMass(weapon!.Body.BodyId, h.Point, Vector3.Normalize(h.Swing)) + game.Player.MassBehindHeld(weapon.Body.BodyId, h.Point, h.Swing, h.Speed))));
        }, gloves: false);

        Assert.IsNotEmpty(blows, "the swing lands");
        foreach (var (speed, momentum, reach) in blows)
        {
            Console.WriteLine($"{family}: {speed:F2} m/s, {momentum:F2} kg m/s = {momentum / speed:F2} kg (the weapon and the arms through the wrists {reach:F2} kg, the whole weapon {held:F2} kg)");
            // どこに当たっても、武器とそこへ届く腕の分より多くは運ばない（体の重さを別に足していない）。
            Assert.IsLessThan(1.1f * (1f + VoxelContact.Restitution) * reach, momentum / speed, "nothing beyond the weapon and the arms behind it is added");
        }

        // 振りの打撃（最初の当たり）は打つ端で速く当たる。そこは手から遠く、手首が折れるので、有効質量は武器の全質量に届かない（HeldBladeMassTests）。反発の分だけ運動量は増える。
        // 続く当たりは見ない: 振り終わりに柄寄りで遅く押し込むと、手首が持ちこたえて腕が乗る（体 177 の Side: 先から 21 cm・1.5 m/s で、武器 0.63 kg + 腕 0.46 kg）。
        Assert.IsLessThan((1f + VoxelContact.Restitution) * held, blows[0].Momentum / blows[0].Speed, "the arms and the trunk cannot reach the striking end through the wrists");
    }
}
