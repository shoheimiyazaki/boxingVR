using System.Numerics;

namespace MiniRing.Tests;

/// <summary>横から映すカメラが、手前の柱・梁に隠されないよう目を上げる（<see cref="CameraFollow.OcclusionLift"/>、見た目だけ）。</summary>
[TestClass]
public sealed class CameraOcclusionTests
{
    private static (Vector3 Center, Vector3 Half, Quaternion Inverse) Box(Vector3 center, Vector3 half) => (center, half, Quaternion.Identity);

    [TestMethod]
    public void SegmentHits_ThroughABox_ButNotPast_AndRespectsYaw()
    {
        Assert.IsTrue(CameraFollow.SegmentHits(new Vector3(0f, 1f, -5f), new Vector3(0f, 1f, 0f), new Vector3(0f, 1f, -2f), new Vector3(0.3f, 1f, 0.3f), Quaternion.Identity));
        Assert.IsFalse(CameraFollow.SegmentHits(new Vector3(0f, 1f, -5f), new Vector3(0f, 1f, -3f), new Vector3(0f, 1f, -2f), new Vector3(0.3f, 1f, 0.3f), Quaternion.Identity), "線分が箱の手前で終わる");
        Assert.IsFalse(CameraFollow.SegmentHits(new Vector3(2f, 1f, -5f), new Vector3(2f, 1f, 0f), new Vector3(0f, 1f, -2f), new Vector3(0.3f, 1f, 0.3f), Quaternion.Identity), "横を通る");
        var yawed = Quaternion.Conjugate(Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 4f));
        Assert.IsTrue(CameraFollow.SegmentHits(new Vector3(0.6f, 1f, -5f), new Vector3(0.6f, 1f, 0f), new Vector3(0f, 1f, -2f), new Vector3(1f, 1f, 0.1f), yawed), "45° 回した細長い箱は横にずれた線も遮る");
    }

    [TestMethod]
    public void OcclusionLift_RisesOverAWallInFront_AndStaysZeroWhenClear()
    {
        var eye = new Vector3(0f, 1.2f, -5f);
        Vector3[] targets = [new(0f, 1.3f, 0f)];
        Assert.AreEqual(0f, CameraFollow.OcclusionLift(eye, targets, [], 0.25f, 3f), "遮る物が無ければ上げない");
        var wall = Box(new Vector3(0f, 0.8f, -2f), new Vector3(3f, 0.8f, 0.1f)); // 高さ 1.6 m の手前の壁
        var lift = CameraFollow.OcclusionLift(eye, targets, [wall], 0.25f, 3f);
        Assert.IsGreaterThan(0.2f, lift, "手前の壁越しに見えるまで目を上げる");
        Assert.IsFalse(CameraFollow.SegmentHits(eye + new Vector3(0f, lift, 0f), targets[0], wall.Center, wall.Half - new Vector3(0.05f), wall.Inverse), "上げた先では遮られない");
        var tall = Box(new Vector3(0f, 5f, -2f), new Vector3(3f, 5f, 0.1f));
        Assert.AreEqual(1f, CameraFollow.OcclusionLift(eye, targets, [tall], 0.25f, 1f), "上げる上限で止まる");
    }
}
