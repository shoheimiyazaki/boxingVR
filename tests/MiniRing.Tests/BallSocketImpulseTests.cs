using System.Numerics;
using Aigis.Physics;

namespace MiniRing.Tests;

/// <summary>玉継手の拘束の力（<see cref="PhysicsWorld.TryGetPinForceOnB"/>）: 吊るした物の重さを、物へ向きを付けて返す（関節の肉が耐える力を測る土台）。</summary>
[TestClass]
[TestCategory("L1")]
public sealed class BallSocketImpulseTests
{
    [TestMethod]
    public void AHangingBody_IsPulledTowardTheAnchor_WithItsWeight()
    {
        using var world = new PhysicsWorld();
        var anchor = world.AddDynamicBox(new Vector3(0f, 3f, 0f), new Vector3(0.1f, 0.1f, 0.1f), 1f);
        world.MakeKinematic(anchor);
        var mass = 2f;
        var hanging = world.AddDynamicBox(new Vector3(0f, 2f, 0f), new Vector3(0.05f, 0.4f, 0.05f), mass);
        var joint = world.AddBallSocket(anchor, hanging, new Vector3(0f, -0.5f, 0f), new Vector3(0f, 0.5f, 0f), frequency: 30f, dampingRatio: 1f);
        const float dt = 1f / 240f;
        for (var i = 0; i < 480; i++)
        {
            world.Step(dt);
        }

        Assert.IsTrue(world.TryGetPinForceOnB(joint, dt, out var force));
        var weight = mass * MathF.Abs(world.Gravity.Y);
        var toAnchor = Vector3.Normalize(world.GetState(anchor).Position - world.GetState(hanging).Position);
        Assert.AreEqual(weight, Vector3.Dot(force, toAnchor), weight * 0.1f, "the joint pulls the hanging body up with exactly its weight");
    }
}
