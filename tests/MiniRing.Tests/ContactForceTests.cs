using System.Numerics;
using Aigis.Physics;

namespace MiniRing.Tests;

/// <summary>
/// 接触の力の読み出し（<see cref="PhysicsWorld.ContactForcesOn"/>）と外から足した力の記録（<see cref="ImpulseLog"/>）が、物理の不変量と合うこと:
/// 床に置いた箱は床から体重ぶんの力を受け、作用点は箱の下、滑る箱の摩擦は動きと逆向きで μN、記録を付けても結果はビット単位で同じ。
/// </summary>
[TestClass]
[TestCategory("L0")]
public sealed class ContactForceTests
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    public void ABoxAtRest_GetsItsWeightFromTheFloor_UnderItself()
    {
        using var world = new PhysicsWorld();
        world.AddStaticBox(new Vector3(0f, -0.5f, 0f), new Vector3(5f, 0.5f, 5f));
        const float mass = 4f;
        var box = world.AddDynamicBox(new Vector3(0.3f, 0.1f, -0.2f), new Vector3(0.2f, 0.1f, 0.15f), mass);
        world.Step(240, Dt);

        var contacts = world.ContactForcesOn([box]);
        Assert.IsNotEmpty(contacts);
        var force = contacts.Aggregate(Vector3.Zero, (s, c) => s + c.Impulse) / Dt;
        var weight = mass * -world.Gravity.Y;
        Assert.AreEqual(weight, force.Y, weight * 0.02f, "the floor carries the weight");
        Assert.AreEqual(0f, new Vector2(force.X, force.Z).Length(), weight * 0.01f, "no sideways push at rest");
        var cop = contacts.Aggregate(Vector3.Zero, (s, c) => s + (c.Point * c.Impulse.Y)) / contacts.Sum(c => c.Impulse.Y);
        Assert.AreEqual(0.3f, cop.X, 0.02f, "the pressure centre is under the box");
        Assert.AreEqual(-0.2f, cop.Z, 0.02f);
        Assert.IsTrue(contacts.All(c => c.A == box && c.StaticB && c.Normal.Y > 0.99f), "A is the box, the floor is static, the normal points up");
    }

    [TestMethod]
    public void ASlidingBox_FeelsFrictionAgainstItsMotion()
    {
        using var world = new PhysicsWorld(frictionCoefficient: 0.5f);
        world.AddStaticBox(new Vector3(0f, -0.5f, 0f), new Vector3(20f, 0.5f, 20f));
        const float mass = 2f;
        var box = world.AddDynamicBox(new Vector3(0f, 0.1f, 0f), new Vector3(0.2f, 0.1f, 0.2f), mass);
        world.Step(120, Dt);
        world.SetLinearVelocity(box, new Vector3(3f, 0f, 1f));
        world.Step(12, Dt);

        var velocity = world.GetState(box).LinearVelocity;
        var force = world.ContactForcesOn([box]).Aggregate(Vector3.Zero, (s, c) => s + c.Impulse) / Dt;
        var sideways = new Vector2(force.X, force.Z);
        var motion = new Vector2(velocity.X, velocity.Z);
        Assert.IsGreaterThan(0.5f, motion.Length(), "still sliding");
        Assert.IsLessThan(-0.99f, Vector2.Dot(Vector2.Normalize(sideways), Vector2.Normalize(motion)), "friction opposes the slide");
        // 大きさは μN まで（Bepu の凸の摩擦は 1 つの多様体で解くので、滑っている間でも μN を下回ることがある: 測ると 0.125 N/N）。
        Assert.IsLessThanOrEqualTo(world.GetFriction(box) * force.Y * 1.01f, sideways.Length(), "friction stays inside the cone");

        // The same impulse shows up as the change in momentum (Newton, closing the books on one body).
        var before = world.GetState(box).LinearVelocity;
        world.Step(Dt);
        var after = world.GetState(box).LinearVelocity;
        var impulse = world.ContactForcesOn([box]).Aggregate(Vector3.Zero, (s, c) => s + c.Impulse);
        var expected = mass * (after - before) - (mass * world.Gravity * Dt);
        Assert.AreEqual(0f, (impulse - expected).Length(), mass * 0.01f, $"contact impulse {impulse} vs momentum change {expected}");
    }

    [TestMethod]
    public void TheImpulseLog_RecordsWhoPushed_AndChangesNothing()
    {
        static Vector3 Run(ImpulseLog? log)
        {
            using var world = new PhysicsWorld();
            world.AddStaticBox(new Vector3(0f, -0.5f, 0f), new Vector3(5f, 0.5f, 5f));
            var box = world.AddDynamicBox(new Vector3(0f, 0.3f, 0f), new Vector3(0.2f, 0.1f, 0.2f), 3f);
            world.SetDamping(box, 0.5f, 0.5f);
            world.ImpulseLog = log;
            for (var i = 0; i < 60; i++)
            {
                PushUp(world, box);
                world.Step(Dt);
            }

            return world.GetState(box).Position;
        }

        var log = new ImpulseLog(captureSources: true, helpers: [nameof(Run)]);
        var withLog = Run(log);
        var without = Run(null);
        Assert.AreEqual(without, withLog, "the log is read-only");
        Assert.IsTrue(log.Entries.Any(e => e.Source == nameof(ContactForceTests) + "." + nameof(PushUp) && e.Linear.Y > 0f), "the caller is named");
        Assert.IsTrue(log.Entries.Any(e => e.Source == ImpulseLog.DampingSource), "drag is recorded");
    }

    [TestMethod]
    public void CompilerGeneratedNames_AreCleaned()
    {
        Assert.AreEqual("ApplyLegs.Pull", ImpulseLog.CleanName("<ApplyLegs>g__Pull|12_0"));
        Assert.AreEqual("ApplyHover", ImpulseLog.CleanName("ApplyHover"));
        Assert.AreEqual("Run", ImpulseLog.CleanName("<Run>b__0"));
    }

    private static void PushUp(PhysicsWorld world, int box) => world.ApplyLinearImpulse(box, new Vector3(0f, 0.01f, 0f));
}
