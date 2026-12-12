using System.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MiniRing.Bots;
using MiniRing.Motion;

namespace MiniRing.Tests;

[TestClass]
public sealed class GuardStanceTests
{
    private static MotionFrame Base => SwordForms.KatanaFlowGuard;

    [TestMethod]
    public void AnEmptyStance_LeavesTheGuardUnchanged()
    {
        var frame = new GuardStance().Apply(Base, 1f, SwordForms.KatanaSpacing);
        Assert.AreEqual(Base, frame);
    }

    [TestMethod]
    public void TheWeight_FallsSmoothlyWithDistance_AndIsOneInsideNear()
    {
        var stance = new GuardStance(Tilt: -0.4f, Near: 1.2f, Far: 2.4f);
        Assert.AreEqual(1f, stance.Weight(1.0f), 1e-6f);
        Assert.AreEqual(0f, stance.Weight(2.6f), 1e-6f);
        var previous = 1f;
        for (var d = 1.2f; d <= 2.4f; d += 0.1f)
        {
            var w = stance.Weight(d);
            Assert.IsTrue(w <= previous + 1e-6f, $"重みは遠いほど小さい（{d} m）");
            previous = w;
        }
    }

    [TestMethod]
    public void ALoweredTipAndSink_MoveTheBladeDownAndTheHeadDown_KeepingTheHandSpacing()
    {
        var stance = new GuardStance(Tilt: -0.4f, Sink: 0.08f);
        var frame = stance.Apply(Base, 1f, SwordForms.KatanaSpacing);
        Assert.IsTrue(frame.Blade.Y < Base.Blade.Y, "剣先が下がる");
        Assert.IsTrue(frame.Head.Y < Base.Head.Y, "頭が沈む");
        Assert.AreEqual(SwordForms.KatanaSpacing, Vector3.Distance(frame.Right, frame.Left), 1e-4f, "両手の間隔は保つ");
        Assert.AreEqual(1f, frame.Blade.Length(), 1e-4f);
    }
}
