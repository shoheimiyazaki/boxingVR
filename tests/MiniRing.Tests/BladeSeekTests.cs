using System.Numerics;
using MiniRing.Bots;
using MiniRing.Motion;

namespace MiniRing.Tests;

/// <summary>払う打ちを相手の刀へ合わせるずれ（<see cref="BladeSeek"/>、教育の値 <see cref="FormTune.Seek"/>）の性質。</summary>
[TestClass]
public sealed class BladeSeekTests
{
    private static readonly Vector3 Grip = new(-0.1f, 0f, 0.8f);
    private static readonly Vector3 Blade = Vector3.UnitZ;

    [TestMethod]
    public void ShiftingByTheGap_BringsTheBladeOntoTheirs()
    {
        // 左へ 0.3 離れて斜めに立つ相手の刀。
        var (hilt, tip) = (new Vector3(0.2f, -0.3f, 1.6f), new Vector3(0.2f, 0.5f, 1.2f));
        var gap = BladeSeek.Gap(Grip, Blade, 1f, hilt, tip);
        var before = Distance(Grip, hilt, tip);
        var after = Distance(Grip + BladeSeek.Toward(gap), hilt, tip);
        Assert.IsTrue(before > 0.25f, $"始めから離れている（{before:0.00}）");
        Assert.IsTrue(after < 0.02f, $"寄せれば触れる（{before:0.00} → {after:0.00}）");
    }

    [TestMethod]
    public void AnUnreachableBlade_IsNotChased_AndThePullFadesWithoutAJump()
    {
        var last = 0f;
        for (var size = 0.01f; size < 1.5f; size += 0.01f)
        {
            var pull = BladeSeek.Toward(new Vector3(size, 0f, 0f)).Length();
            Assert.IsTrue(pull <= BladeSeek.MaxShift + 1e-4f, $"上限の内（{size:0.00} → {pull:0.00}）");
            Assert.IsTrue(MathF.Abs(pull - last) < 0.011f, $"飛ばない（{size:0.00}: {last:0.00} → {pull:0.00}）");
            last = pull;
        }

        Assert.AreEqual(0f, last, "届かない刀は追わない");
    }

    [TestMethod]
    public void TheShift_IsFullAtTheSweep_AndGoneBeforeTheSecondCut()
    {
        Assert.AreEqual(0f, BladeSeek.Weight(0f, 0.12f, 0.3f), 1e-6f, "始めは元の通り道");
        Assert.AreEqual(1f, BladeSeek.Weight(0.12f, 0.12f, 0.3f), 1e-6f, "払いで全部");
        Assert.AreEqual(0f, BladeSeek.Weight(0.3f, 0.12f, 0.3f), 1e-6f, "次の打ちは元の通り道");
    }

    private static float Distance(Vector3 grip, Vector3 hilt, Vector3 tip) => MiniRing.Motion.Stick.StickMath.SegmentDistance(grip, grip + Blade, hilt, tip);
}
