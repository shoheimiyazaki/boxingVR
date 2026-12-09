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
            foreach (var (tw, stp) in new[] { (0f, 0f), (0.4f, 0f), (0.8f, 0f), (0f, 0.5f), (0f, 1f), (0.8f, 1f) })
            {
                var range = 1.014f;
                var maxYaw = 0f;
                var r = SwingTest.Run(WeaponSwing.Default(family) with { Twist = tw, Step = stp }, range, (game, _, _) =>
                {
                    var q = game.World.GetState(game.Player.Parts.Chest).Orientation;
                    var fwd = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitZ, q);
                    maxYaw = MathF.Max(maxYaw, MathF.Abs(BodyFrame.DeltaAngle(game.Player.Frame.YawRadians, MathF.Atan2(fwd.X, fwd.Z))));
                }, gloves: false);
                Console.WriteLine($"TIP {family} tw {tw} step {stp} range {range:F2}: peak {r.TipSpeed:F1} hit {r.HitTipSpeed:F1} landed {r.Landed} chestYaw {maxYaw:F2} cells {r.Cells}");
            }
        }
    }
}
