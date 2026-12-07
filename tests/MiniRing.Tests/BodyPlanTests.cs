using MiniRing.Body;

namespace MiniRing.Tests;

/// <summary>
/// 体の記述（<see cref="BodyPlan"/>、地図 V2）の確かめ。種類を名前で尋ねず、すべての記述・すべての部位を同じ検査で通す（テストの中に体の種類の if が無い）。
/// 検査は寸法の関係（体格の比に対する単調・比例）で、測った値の写しは持たない。
/// </summary>
[TestClass]
public sealed class BodyPlanTests
{
    private static readonly BodyPlan[] Plans = [BodyPlan.Humanoid, BodyPlan.Quadruped];

    public static IEnumerable<object[]> AllPlans() => Plans.Select(p => new object[] { p });

    [TestMethod]
    [DynamicData(nameof(AllPlans))]
    public void ThePlanRoundTripsThroughTheBuild(BodyPlan plan)
    {
        Assert.AreSame(plan, BodyBuild.ForPlan(plan).Plan);
    }

    /// <summary>身長の比を k 倍にすると、どの部位の箱の寸法もちょうど k 倍（体格の 3 つの比は軸ごとに掛かるだけ）。</summary>
    [TestMethod]
    [DynamicData(nameof(AllPlans))]
    public void EveryPartScalesWithHeight(BodyPlan plan)
    {
        var baseBuild = BodyBuild.ForPlan(plan);
        var taller = baseBuild with { Height = 1.25f };
        foreach (var kind in Enum.GetValues<BodyPartKind>())
        {
            var a = baseBuild.ScaleOf(kind);
            var b = taller.ScaleOf(kind);
            Assert.AreEqual(1.25f * a.X, b.X, 1e-5f, $"{plan.Name} {kind} X");
            Assert.AreEqual(1.25f * a.Y, b.Y, 1e-5f, $"{plan.Name} {kind} Y");
            Assert.AreEqual(1.25f * a.Z, b.Z, 1e-5f, $"{plan.Name} {kind} Z");
        }
    }

    /// <summary>腕・脚・筋肉の比は、その比に結びついた軸の寸法にだけ効く（比例）。結びつかない軸は動かない。</summary>
    [TestMethod]
    [DynamicData(nameof(AllPlans))]
    public void TheRatiosMoveOnlyTheirOwnAxes(BodyPlan plan)
    {
        var baseBuild = BodyBuild.ForPlan(plan);
        foreach (var kind in Enum.GetValues<BodyPartKind>())
        {
            var d = plan.DimensionOf(kind);
            var a = baseBuild.ScaleOf(kind);
            var armsUp = (baseBuild with { Arms = 1.2f }).ScaleOf(kind);
            var legsUp = (baseBuild with { Legs = 1.2f }).ScaleOf(kind);
            var muscleUp = (baseBuild with { Muscle = 1.2f }).ScaleOf(kind);
            AssertAxes(plan, kind, d, a, armsUp, DimensionBasis.Arms);
            AssertAxes(plan, kind, d, a, legsUp, DimensionBasis.Legs);
            AssertAxes(plan, kind, d, a, muscleUp, DimensionBasis.Muscle);
        }
    }

    private static void AssertAxes(BodyPlan plan, BodyPartKind kind, PartDimension d, System.Numerics.Vector3 before, System.Numerics.Vector3 after, DimensionBasis basis)
    {
        float Factor(DimensionBasis axis) => axis == basis ? 1.2f : 1f;
        Assert.AreEqual(before.X * Factor(d.X), after.X, 1e-5f, $"{plan.Name} {kind} X {basis}");
        Assert.AreEqual(before.Y * Factor(d.Y), after.Y, 1e-5f, $"{plan.Name} {kind} Y {basis}");
        Assert.AreEqual(before.Z * Factor(d.Z), after.Z, 1e-5f, $"{plan.Name} {kind} Z {basis}");
    }

    /// <summary>脚の対の数 = 記述の基本の対 + 足した対（足せる記述だけ）。足せない記述に足した対を言っても数は増えず、検証が断る。</summary>
    [TestMethod]
    [DynamicData(nameof(AllPlans))]
    public void LegPairsFollowThePlan(BodyPlan plan)
    {
        var build = BodyBuild.ForPlan(plan) with { ExtraLegPairs = 1 };
        if (plan.AcceptsExtraLegPairs)
        {
            Assert.AreEqual(plan.BaseLegPairs + 1, build.LegPairs);
            build.Validate();
        }
        else
        {
            Assert.AreEqual(plan.BaseLegPairs, build.LegPairs);
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => build.Validate());
        }
    }
}
