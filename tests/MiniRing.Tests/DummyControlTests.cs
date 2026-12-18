using System.Numerics;
using MiniRing.Bots;

namespace MiniRing.Tests;

[TestClass]
public sealed class DummyControlTests
{
    private static FighterSense Sense => new(new BodyFrame(Vector3.Zero, 0f), 0.6f,
        new Vector3(0, 0.18f, 1), new Vector3(0, 0, 1), true, SelfHead: new Vector3(0, 0.18f, 0));

    [TestMethod]
    public void StillAndGuardHoldTheirHandsWithoutAttacking()
    {
        var sense = Sense;
        var still = new DummyControl(DummyMode.Still);
        var guard = new DummyControl(DummyMode.Guard);
        var baseline = still.Read(in sense, 1f / 60f);
        for (var i = 0; i < 180; i++)
        {
            var idle = still.Read(in sense, 1f / 60f);
            var raised = guard.Read(in sense, 1f / 60f);
            Assert.AreEqual(baseline, idle);
            Assert.IsFalse(raised.Left.Grip || raised.Right.Grip);
            Assert.IsTrue(raised.Left.TargetLocal.Z > 0 && raised.Right.TargetLocal.Z > 0);
            Assert.IsTrue(raised.Left.TargetLocal.Y > sense.SelfHead.Y && raised.Right.TargetLocal.Y > sense.SelfHead.Y);
        }
    }

    [TestMethod]
    public void EvadeUsesDefensePathWithoutPunching()
    {
        var sense = Sense;
        var dummy = new DummyControl(DummyMode.Evade);
        var intent = new IntentControl { Input = new FighterIntent(Vector2.UnitY, Evade: true) };
        var expected = intent.Read(in sense, 1f / 60f);
        var actual = dummy.Read(in sense, 1f / 60f);
        Assert.AreNotEqual(Defense.None, intent.CurrentDefense);
        Assert.AreEqual(expected.HeadOffset, actual.HeadOffset);
        for (var i = 0; i < 240; i++)
        {
            actual = dummy.Read(in sense, 1f / 60f);
            Assert.AreEqual(0f, actual.Left.Spring);
            Assert.AreEqual(0f, actual.Right.Spring);
            Assert.IsNull(actual.LeftLeg);
            Assert.IsNull(actual.RightLeg);
            Assert.IsFalse(actual.Left.Grip || actual.Right.Grip);
        }
    }
}
