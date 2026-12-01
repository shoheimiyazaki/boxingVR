using MiniRing.Arena;
using MiniRing.Weapons;

namespace MiniRing.Tests;

[TestClass]
[TestCategory("slow")]
public sealed class BladeCutLiteTests
{
    [TestMethod]
    public void ClubAtFourteen_BendsTheForearmWhileItStaysAttached()
    {
        var scenario = new BladeCutLab.Case(WeaponKind.WoodenClub, BladeCutLab.Target.Forearm, 14f);
        var hit = BladeCutLab.RunLite(scenario, withBlunt: true);
        Assert.IsTrue(hit.Bent, hit.Outcome);
        Assert.IsFalse(hit.Fell);
    }

    [TestMethod]
    public void StrongClubImpact_ReachesOrganCellsWhileTheWeakImpactDoesNot()
    {
        var scenario = new BladeCutLab.Case(WeaponKind.WoodenClub, BladeCutLab.Target.Torso, 4f);
        var weak = BladeCutLab.RunLite(scenario, withBlunt: true);
        var strong = BladeCutLab.RunLite(scenario with { Speed = 30f }, withBlunt: true);

        Assert.AreEqual(0, weak.Organ);
        Assert.IsGreaterThan(weak.Organ, strong.Organ);
    }

    [TestMethod]
    public void KatanaAtFourteen_SeparatesTheForearmButStopsInTheTorso()
    {
        var scenario = new BladeCutLab.Case(WeaponKind.Katana, BladeCutLab.Target.Forearm, 14f);
        var arm = BladeCutLab.RunLite(scenario);
        var torso = BladeCutLab.RunLite(scenario with { Target = BladeCutLab.Target.Torso });
        var flat = BladeCutLab.RunLite(scenario with { Tilt = 90f });

        Assert.IsTrue(arm.BoneCut);
        Assert.IsTrue(arm.Fell);
        Assert.IsTrue(torso.Stopped);
        Assert.IsFalse(torso.Fell);
        Assert.IsLessThan(torso.Thickness, torso.Depth);
        Assert.IsTrue(flat.Stopped);
        Assert.IsFalse(flat.BoneCut);
        Assert.IsGreaterThan(2 * (flat.Skin + flat.Muscle + flat.Bone), arm.Skin + arm.Muscle + arm.Bone);
    }
}
