using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>組織の働きの値は体の作りのデータ × 組織の状態から（2026-11-25、2026-12-09 に材質の名前の表から体の作りの値へ）: 人の材質は 1、エイリアンの材質は人より強い。種族で分けない。</summary>
[TestClass]
[TestCategory("L3a")]
public sealed class TissuePhysiologyTests
{
    [TestMethod]
    public void HumanTissue_IsTheIdentity()
    {
        Assert.AreEqual(TissuePhysiology.Human, TissuePhysiology.Of(BodyBuild.Standard));
        var tuning = new FighterTuning();
        Assert.AreEqual(tuning.PassiveTorqueScale, tuning.TorqueScale, "人の筋肉では関節の力の倍率は今まで通り");
    }

    [TestMethod]
    public void AlienTissue_ComesFromTheBodyPlan()
    {
        var alien = TissuePhysiology.Of(BodyBuild.Standard with { FourLegged = true });
        Assert.IsGreaterThan(1f, alien.MuscleStress);
        Assert.IsGreaterThan(1f, alien.HeartPower);
        Assert.IsGreaterThan(1f, alien.LungPower);
        Assert.IsGreaterThan(1f, alien.OxygenStore);
        var tuning = new FighterTuning() with { Tissue = alien };
        Assert.AreEqual(tuning.PassiveTorqueScale * alien.MuscleStress, tuning.TorqueScale, 1e-6f, "筋の倍率は筋の力にだけ掛かる（靭帯は掛からない）");
    }
}
