using System.Numerics;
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
    [TestMethod]
    public void WithAOneHandedWeapon_TheLeadHandShiftsByTheSameAmountAsTheGrip()
    {
        var shield = SwordForms.SwordShieldFlowGuard;
        Assert.AreNotEqual(default, shield.LeftFacing, "前提: 盾の向きがある（片手の武器）");
        var frame = new GuardStance(Raise: 0.1f, Forward: 0.05f, Tilt: -0.3f).Apply(shield, 1f, 0f);
        var gripMove = frame.Right - shield.Right;
        var leadMove = frame.Left - shield.Left;
        Assert.AreEqual(0f, Vector3.Distance(gripMove, leadMove), 1e-5f, "盾（前の手）は握りと同じだけ動く");
        Assert.AreEqual(shield.LeftFacing, frame.LeftFacing, "盾の向きは変えない");
    }

    [TestMethod]
    public void WithoutAFar_TheStanceIsFullAtAnyDistance()
    {
        var stance = new GuardStance(Sink: 0.05f);
        Assert.AreEqual(1f, stance.Weight(0.3f), 1e-6f);
        Assert.AreEqual(1f, stance.Weight(7f), 1e-6f);
    }

    [TestMethod]
    public void TheWeight_IsContinuousInDistance()
    {
        // 距離を細かく動かしても重みが跳ばない（種類で切り替えず、連続の式であること）。
        var stance = new GuardStance(Tilt: -0.4f, Near: 1.2f, Far: 2.4f);
        var previous = stance.Weight(0f);
        for (var d = 0.001f; d < 4f; d += 0.001f)
        {
            var w = stance.Weight(d);
            Assert.IsTrue(MathF.Abs(w - previous) < 0.01f, $"{d} m で重みが跳ぶ: {previous} → {w}");
            previous = w;
        }
    }

    [TestMethod]
    public void TheStanceInTheKatanaTextbook_RoundTripsThroughJsonAndIsValid()
    {
        var style = WeaponCatalog.Textbook(MiniRing.Weapons.WeaponKind.Katana);
        Assert.IsNotNull(style.Stance, "katana の教科書は構えを持つ");
        var again = WeaponStyle.FromJson(style.ToJson());
        Assert.AreEqual(style.Stance, again.Stance);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new GuardStance(Near: 2f, Far: 1f).Validated());
    }
}
