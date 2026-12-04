using System.Numerics;

namespace MiniRing.Tests;

[TestClass]
public sealed class LimbPairFilterTests
{
    [TestMethod]
    public void KickAndElbowCanIndependentlyReleaseTheirCollisionPairs()
    {
        const float dt = 1f / 60f;
        using var game = new BoxingGame(corners: new BoxingCorners("still", _ => new StandGuard()), voxelModel: VoxelModel.Lite);
        var fighter = game.Player;
        var target = game.Cpu.Parts.Chest;
        var idle = new StandGuard().Read(game.PlayerSense, dt);
        game.Step(new BoxingInput(idle), dt);

        var kick = idle with { RightLeg = new LegCommand(new Vector3(0f, -0.55f, 0.28f)) };
        var both = kick with { Left = kick.Left with { ElbowTarget = new Vector3(0.16f, 0f, 0.26f) } };
        game.Step(new BoxingInput(both), dt);

        var parts = fighter.Voxels!.Parts.Select(p => p.Body.BodyId).ToArray();
        var kickBodies = parts.Where(id => fighter.IsKickingBody(Hand.Right, id)).ToArray();
        var elbowBodies = parts.Where(id => fighter.IsElbowingBody(Hand.Left, id)).ToArray();
        Assert.IsNotEmpty(kickBodies);
        Assert.IsNotEmpty(elbowBodies);

        void CheckPairs(int[] ids, bool enabled)
        {
            foreach (var id in ids)
            {
                Assert.AreEqual(enabled, game.World.IsPairCollisionEnabled(id, target));
                Assert.AreEqual(enabled, game.World.IsPairCollisionEnabled(target, id));
            }
        }

        CheckPairs(kickBodies, enabled: false);
        CheckPairs(elbowBodies, enabled: false);
        game.Step(new BoxingInput(both), dt);
        CheckPairs(kickBodies, enabled: false);
        CheckPairs(elbowBodies, enabled: false);

        game.Step(new BoxingInput(kick), dt);
        CheckPairs(kickBodies, enabled: false);
        CheckPairs(elbowBodies, enabled: true);
        game.Step(new BoxingInput(idle), dt);
        CheckPairs(kickBodies, enabled: true);
    }
}
