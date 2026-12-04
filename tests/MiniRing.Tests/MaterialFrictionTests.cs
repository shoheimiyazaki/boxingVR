using System.Numerics;
using Aigis.Physics;
using MiniRing.Materials;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 体の摩擦は、もとの外側の面の材質が言う値の平均であること（MaterialTable の摩擦係数、MaterialVersion 3）。
/// 世界の一律 1.0 のままだと、クーロンの摩擦（BodyVersion 116）でグローブが相手のガードに食い込む。
/// </summary>
[TestClass]
[TestCategory("L1")]
public sealed class MaterialFrictionTests
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    public void Fighter_PartsTakeTheirFrictionFromTheirSurfaceMaterials()
    {
        using var game = new BoxingGame(null, seed: 1, corners: new BoxingCorners("still", _ => new StandGuard(GuardPosture.LowGuard)));
        var parts = game.Player.Parts;
        var world = game.Player.World;
        Assert.AreEqual(MaterialTable.SkinFriction, world.GetFriction(parts.RightForearm), 1e-3f, "a forearm is skin on the outside");
        Assert.AreEqual(MaterialTable.SkinFriction, world.GetFriction(parts.Head), 1e-3f, "a head is skin on the outside");
        Assert.IsTrue(world.GetFriction(parts.LeftFoot) > world.GetFriction(parts.RightForearm), "a shoe (rubber sole) grips more than skin");
        Assert.AreEqual(MaterialTable.GloveFriction, world.GetFriction(game.GloveOf(game.Player, Hand.Left)!.Body.BodyId), 1e-3f, "the glove is leather from the moment it is made");
    }

    /// <summary>グローブを床に置き、重さの <paramref name="loadShare"/> 倍の水平の力で 1 秒押したときの動いた距離 [m]。</summary>
    private static float PushedDistance(float loadShare)
    {
        using var world = new PhysicsWorld(totalFriction: true);
        world.AddStaticBox(new Vector3(0f, -0.5f, 0f), new Vector3(20f, 0.5f, 20f)); // 床（上面が y = 0。世界の既定の摩擦 1.0）
        var glove = Weapon.CreateWorn(world, WeaponKind.Glove, BoxerAnatomy.RedGlove, new Vector3(0f, 0.2f, 0f), Quaternion.Identity);
        var id = glove.Body.BodyId;
        for (var i = 0; i < 240; i++)
        {
            world.Step(Dt); // 落ち着かせる
        }

        var start = world.GetState(id).Position;
        var force = loadShare * world.GetMass(id) * MathF.Abs(world.Gravity.Y);
        for (var i = 0; i < 240; i++)
        {
            world.ApplyLinearImpulse(id, new Vector3(force * Dt, 0f, 0f));
            world.Step(Dt);
        }

        return Vector3.Distance(world.GetState(id).Position, start);
    }

    [TestMethod]
    public void Glove_HoldsOnTheFloorBelowItsOwnFrictionAndSlidesAbove()
    {
        // 床（1.0）と革（GloveFriction）の接触は低いほう（GloveFriction）。その下では止まり、上では、世界の 1.0 なら止まる力で滑る。
        var below = PushedDistance(MaterialTable.GloveFriction * 0.7f);
        var above = PushedDistance(MaterialTable.GloveFriction * 1.5f);
        Assert.IsTrue(below < 0.05f, $"below mu x weight the glove holds (moved {below:0.000} m)");
        Assert.IsTrue(above > 0.3f, $"above mu x weight the glove slides although the floor alone would hold it (moved {above:0.000} m)");
    }
}
