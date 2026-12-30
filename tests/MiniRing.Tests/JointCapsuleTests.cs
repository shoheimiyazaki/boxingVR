using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics;
using Aigis.Physics.Voxels;
using MiniRing.Materials;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// 関節の皮膚（<see cref="BoxerAnatomy.JointSkin"/>、材料の版 10）: 鈍い木では関節をつなぐ膜を取り除けず、刃なら皮膚と同じに切れる。
/// 元の不具合（2026-12-30）: 木刀で何度も打たれた肘・肩の皮膚が削れて無くなり、保持力が腕の重さほどまで落ちて、腕がちぎれた。
/// </summary>
[TestClass]
[TestCategory("L1")]
public sealed class JointCapsuleTests
{
    private const float Dt = 1f / 240f;
    private const float Cell = 0.0142f;

    /// <summary>骨の上に <paramref name="skin"/> が 1 層だけ乗った塊（肘の面と同じ重なり）を、棒で同じ所へ何度も打つ。失った上の層のセルの数。</summary>
    private static int Lost(byte skin, byte striker, EdgeSection? edge, float speed, int blows, float band = 1f)
    {
        using var world = new PhysicsWorld(gravity: Vector3.Zero);
        var half = new Vector3(4f * Cell, 2f * Cell, 4f * Cell);
        var grid = new VoxelGrid(BoxerAnatomy.Palette, half, Cell, (p, _) => p.Y <= half.Y - Cell ? BoxerAnatomy.Bone : MathF.Abs(p.X) <= band * half.X ? skin : BoxerAnatomy.Skin);
        var target = new VoxelBody(world, world.AddDynamicBox(Vector3.Zero, Quaternion.Identity, half, 20f), grid);
        var before = grid.Remaining(skin);
        var rod = edge is null ? new Vector3(0.10f, 0.014f, 0.014f) : new Vector3(0.10f, 0.014f, 0.0035f); // 木刀の太さの棒か、薄い刃
        for (var blow = 0; blow < blows; blow++)
        {
            var body = world.AddDynamicBox(new Vector3(0f, half.Y + rod.Y + 0.004f, 0f), Quaternion.Identity, rod, 0.6f);
            var weapon = new VoxelBody(world, body, new VoxelGrid(BoxerAnatomy.Palette, rod, 0.007f, (_, _) => striker)) { Edge = edge };
            world.SetPairCollisionEnabled(target.BodyId, body, false);
            world.TranslateBody(target.BodyId, -world.GetState(target.BodyId).Position);
            world.SetLinearVelocity(target.BodyId, Vector3.Zero);
            world.SetAngularVelocity(target.BodyId, Vector3.Zero);
            world.SetLinearVelocity(body, new Vector3(0f, -speed, 0f));
            for (var i = 0; i < 30; i++)
            {
                var (w, t) = (world.GetState(body), world.GetState(target.BodyId));
                world.Step(Dt);
                VoxelContact.Resolve(weapon, w, target, t, massBehindA: 2f);
            }

            world.TranslateBody(body, new Vector3(0f, 10f + blow, 0f));
            world.SetLinearVelocity(body, Vector3.Zero);
        }

        return before - grid.Remaining(skin);
    }

    [TestMethod]
    public void AWoodenRod_ScrapesSkinOffTheBone_ButNotTheCapsuleOfAJoint()
    {
        var skin = Lost(BoxerAnatomy.Skin, BoxerAnatomy.Wood, null, speed: 20f, blows: 6);
        var joint = Lost(BoxerAnatomy.JointSkin, BoxerAnatomy.Wood, null, speed: 20f, blows: 6);
        Console.WriteLine($"木の棒 20 m/s × 6: 皮膚 {skin} セル、関節の皮膚 {joint} セル");
        Assert.IsGreaterThan(0, skin, "the same blows do carry plain skin away");
        Assert.AreEqual(0, joint, "the sheet of fibres that ties the bones is still there");
    }

    [TestMethod]
    public void WhereHalfTheFaceIsPlainSkin_TheSameBlowsStillLeaveTheCapsule()
    {
        // 面が負けると、接触は重なったセルを材質を見ずに擦り減らす。だから帯が細く（1/4）て打ちが速い（20 m/s 以上）と膜も削れる: docs/DEBT.md「関節の保持力」。
        Assert.AreEqual(0, Lost(BoxerAnatomy.JointSkin, BoxerAnatomy.Wood, null, speed: 20f, blows: 6, band: 0.5f));
    }

    [TestMethod]
    public void ABlade_CutsTheCapsule_AsItCutsSkin()
    {
        var edge = new EdgeSection(2, 0.17f, 0.0005f, 0.007f, CutAxis: 1);
        var skin = Lost(BoxerAnatomy.Skin, BoxerAnatomy.Iron, edge, speed: 12f, blows: 1);
        var joint = Lost(BoxerAnatomy.JointSkin, BoxerAnatomy.Iron, edge, speed: 12f, blows: 1);
        Console.WriteLine($"刃 12 m/s: 皮膚 {skin} セル、関節の皮膚 {joint} セル");
        Assert.IsGreaterThan(0, skin);
        Assert.AreEqual(skin, joint, "against an edge the capsule is no harder than the skin over it");
    }

    [TestMethod]
    public void TheCapsule_IsHarderThanWood_SofterThanBone_AndAddsToThePullASkinHolds()
    {
        var joint = MaterialTable.HumanJointSkin;
        Assert.IsGreaterThan(MaterialTable.HumanWood.Strength, joint.Strength);
        Assert.IsLessThan(MaterialTable.HumanBone.Strength, joint.Strength);
        Assert.AreEqual(MaterialTable.HumanSkin.Strength, joint.Cut);
        Assert.IsGreaterThan(MaterialTable.SkinRupture, joint.Rupture!.Value);
        Assert.AreEqual(MaterialTable.HumanSkin.Density, joint.Density, "the body weighs what it did");
    }

    [TestMethod]
    public void EveryArmJoint_IsTiedByTheCapsule_NotByBareSkin()
    {
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("g", _ => new StandGuard(), _ => new StandGuard()));
        foreach (var fighter in new[] { game.Player, game.Cpu })
        {
            foreach (var hand in new[] { Hand.Left, Hand.Right })
            {
                var (upper, fore) = (fighter.UpperArmId(hand), fighter.ForearmId(hand));
                foreach (var (a, b) in new[] { (fighter.Parts.Chest, upper), (upper, fore) })
                {
                    var materials = fighter.Voxels!.JointPairs(a, b).Holding.Select(c => c.Material).ToList();
                    CollectionAssert.Contains(materials, BoxerAnatomy.JointSkin);
                    CollectionAssert.DoesNotContain(materials, BoxerAnatomy.Skin);
                }
            }
        }
    }
}
