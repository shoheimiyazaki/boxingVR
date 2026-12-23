using System.Numerics;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>解体現場の崩れの、物理を回さない速い部分: 種から引く筋書き・会場のファイルの検証・迫る物の先読み。試合は <see cref="StageCollapseTests"/>。</summary>
[TestClass]
public sealed class StageCollapsePlanTests
{
    private static VenueCollapse Collapse => VenueCatalog.Get("demolition").Collapse!;

    /// <summary>筋書きは種だけで決まり（同じ種なら同じ）、種が違えば順と時刻が変わる。どの物も 1 度ずつ、前触れの長さは範囲の中、時刻は順に並ぶ。</summary>
    [TestMethod]
    public void Plan_DependsOnlyOnTheSeed_AndEveryLoadIsWarnedOnce()
    {
        var plans = Enumerable.Range(1, 40).Select(seed => Collapse.Plan(seed)).ToArray();
        CollectionAssert.AreEqual(plans[0].ToArray(), Collapse.Plan(1).ToArray(), "同じ種なら同じ筋書き");
        foreach (var plan in plans)
        {
            CollectionAssert.AreEquivalent(Enumerable.Range(0, Collapse.Loads.Count).ToArray(), plan.Select(c => c.Load).ToArray(), "どの物も 1 度ずつ");
            Assert.IsTrue(plan.All(c => c.Warn >= Collapse.Warn[0] && c.Warn <= Collapse.Warn[1] && c.At >= 0f), "前触れは必ずあり、範囲の中");
            Assert.IsTrue(plan.Zip(plan.Skip(1)).All(p => p.First.At < p.Second.At), "時刻は順に並ぶ");
        }

        Assert.HasCount(plans.Length, plans.Select(p => string.Join(',', p.Select(c => c.Load))).Distinct().ToArray(), "種ごとに順が違う");
        Assert.HasCount(Collapse.Loads.Count, plans.Select(p => p[0].Load).Distinct().ToArray(), "どの物も、最初に落ちることがある");
    }

    [TestMethod]
    [DataRow(1f, 5f, 2f, 1f, 2f, DisplayName = "first cue before zero")]
    [DataRow(5f, 3f, 2f, 1f, 2f, DisplayName = "cues may swap order")]
    [DataRow(5f, 5f, 1f, 0f, 2f, DisplayName = "no warning")]
    [DataRow(5f, 5f, 1f, 3f, 2f, DisplayName = "warning range reversed")]
    public void Venue_RejectsBrokenCollapses(float first, float interval, float jitter, float warnMin, float warnMax)
    {
        var venue = VenueCatalog.Get("demolition") with { Collapse = Collapse with { FirstAt = first, Interval = interval, Jitter = jitter, Warn = [warnMin, warnMax] } };
        var json = System.Text.Json.JsonSerializer.Serialize(venue);
        Assert.ThrowsExactly<ArgumentException>(() => Venue.FromJson(json));
    }

    /// <summary>先読み: 前触れの見えている物の真下は危なく、離れるほど危なくない。まだ付いている物（前触れの前）と、床で止まった物は危なくない。</summary>
    [TestMethod]
    public void HazardField_WarnedLoadIsDangerousBelow_HeldAndSettledOnesAreNot()
    {
        var half = new Vector3(0.55f, 0.075f, 0.55f);
        LoadView Slab(LoadPhase phase, float height, bool supported) => new(null!, phase, new Vector3(0f, height, 0f), Quaternion.Identity, new Vector3(0f, height, 0f), Quaternion.Identity,
            Vector3.Zero, Vector3.Zero, half, 436f, supported);
        float Cost(LoadView load, float x) => HazardField.Forecast([], new Vector3(0f, -9.81f, 0f), loads: [load]).Cost(new Vector3(x, 0f, 0f), 0f);

        var warned = Slab(LoadPhase.Warned, 3.4f, supported: false);
        Assert.IsGreaterThan(0.3f, Cost(warned, 0f), "前触れの物の真下は危ない");
        Assert.IsLessThan(Cost(warned, 0f), Cost(warned, 0.9f), "外れるほど危なくない");
        Assert.IsLessThan(Cost(warned, 0.9f), Cost(warned, 2f), "離れれば、もっと危なくない");
        Assert.AreEqual(0f, Cost(Slab(LoadPhase.Held, 3.4f, supported: false), 0f), 1e-6f, "前触れの前は、読めない（見えない）");
        Assert.AreEqual(0f, Cost(Slab(LoadPhase.Released, 0.075f, supported: true), 0f), 1e-6f, "床で止まった物は迫る物ではない");
    }

    /// <summary>床に立って傾いた壁は、傾いた側へ倒れる: 倒れる側は、同じ距離の反対側より危ない。</summary>
    [TestMethod]
    public void HazardField_LeaningWallIsDangerousOnTheSideItFalls()
    {
        var half = new Vector3(0.9f, 1.2f, 0.075f);
        var lean = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -0.15f); // 上の端が −Z へ傾く
        var center = Vector3.Transform(new Vector3(0f, 1.2f, 0f), lean);
        Assert.IsLessThan(0f, center.Z, "壁は −Z へ傾いている");
        var wall = new LoadView(null!, LoadPhase.Warned, center, lean, center, lean, Vector3.Zero, Vector3.Zero, half, 1555f, Supported: true);
        var field = HazardField.Forecast([], new Vector3(0f, -9.81f, 0f), loads: [wall]);
        var falls = field.Cost(new Vector3(0f, 0f, -1.4f), 0f);
        Assert.IsGreaterThan(0.1f, falls, "倒れる側は危ない");
        Assert.IsGreaterThan(2f * field.Cost(new Vector3(0f, 0f, 1.4f), 0f), falls, "反対側より危ない");
    }
}
