using System.Numerics;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// 構えのリズム（ラボの見本 rhythm、2026-12-08。<see cref="TechniqueExecution.RhythmHead"/>）の経路の性質: 既定では動かない・連続・片方の向きだけなら
/// 揺れの両端（重心が片足に乗る所）で最も沈み、真ん中では沈まない・振れ幅は値を超えない。
/// </summary>
[TestClass]
public sealed class RhythmHeadTests
{
    private const float Reach = 0.65f;

    [TestMethod]
    public void DefaultStyle_HasNoRhythm()
    {
        var style = new BotStyle().Validated();
        for (var i = 0; i < 64; i++)
        {
            var phase = i * 0.1f;
            Assert.AreEqual(Vector3.Zero, TechniqueExecution.RhythmHead(phase, style.RhythmSide, style.RhythmFrontBack, style.RhythmBob, style.RhythmLag, Reach));
        }
    }

    [TestMethod]
    public void SideToSide_SinksAtTheEnds_AndNotInTheMiddle()
    {
        const float side = 0.15f;
        const float bob = 0.03f;
        var middle = TechniqueExecution.RhythmHead(0f, side, 0f, bob, 0.25f, Reach);
        var end = TechniqueExecution.RhythmHead(MathF.PI / 2f, side, 0f, bob, 0.25f, Reach);
        var other = TechniqueExecution.RhythmHead(3f * MathF.PI / 2f, side, 0f, bob, 0.25f, Reach);
        Assert.AreEqual(0f, middle.X, 1e-6f);
        Assert.AreEqual(0f, middle.Y, 1e-6f);
        Assert.AreEqual(side * Reach, end.X, 1e-5f, "片方の端で横へ振れ幅いっぱい");
        Assert.AreEqual(-side * Reach, other.X, 1e-5f, "反対の端");
        Assert.AreEqual(-bob * Reach, end.Y, 1e-5f, "端で沈みが最も深い");
        Assert.AreEqual(end.Y, other.Y, 1e-6f, "両端で同じだけ沈む（1 往復で 2 回）");
        Assert.AreEqual(0f, end.Z, 1e-6f, "横だけなら前後へ動かない");
    }

    [TestMethod]
    public void Ellipse_StaysWithinTheAmplitudes_AndIsContinuous()
    {
        const float side = 0.2f;
        const float front = 0.1f;
        const float bob = 0.04f;
        var previous = TechniqueExecution.RhythmHead(0f, side, front, bob, 0.25f, Reach);
        var phase = 0f;
        var dt = 1f / 240f;
        for (var i = 0; i < 2000; i++)
        {
            phase = TechniqueExecution.RhythmAdvance(phase, 1.5f, 1f, dt);
            Assert.IsTrue(phase >= 0f && phase < 2f * MathF.PI, $"位相は 0..2π に折り返す: {phase}");
            var head = TechniqueExecution.RhythmHead(phase, side, front, bob, 0.25f, Reach);
            Assert.IsLessThanOrEqualTo(side * Reach + 1e-5f, MathF.Abs(head.X));
            Assert.IsLessThanOrEqualTo(front * Reach + 1e-5f, MathF.Abs(head.Z));
            Assert.IsTrue(head.Y <= 0f && head.Y >= -bob * Reach - 1e-5f, $"沈みは 0..bob: {head.Y}");
            // 1 ステップの動きは、振れ幅 × 角速度 × dt を超えない（跳ばない）。
            var limit = (side + front + bob) * Reach * 2f * MathF.PI * 1.5f * dt * 2f;
            Assert.IsLessThanOrEqualTo(limit, Vector3.Distance(previous, head), $"位相 {phase}");
            previous = head;
        }
    }

    [TestMethod]
    public void DangerScale_DoesNotPushTheSwayPastTheCap()
    {
        var end = TechniqueExecution.RhythmHead(MathF.PI / 2f, BotStyle.MaxRhythm, 0f, 0f, 0.25f, Reach, scale: 2f);
        Assert.AreEqual(BotStyle.MaxRhythm * Reach, end.X, 1e-5f, "危険度で大きくしても上限まで");
        var small = TechniqueExecution.RhythmHead(MathF.PI / 2f, 0.1f, 0f, 0f, 0.25f, Reach, scale: 1.5f);
        Assert.AreEqual(0.15f * Reach, small.X, 1e-5f, "上限の内なら倍率どおり");
    }

    [TestMethod]
    public void Validated_ClampsTheRhythmToItsRange()
    {
        var style = (new BotStyle() with { RhythmSide = 2f, RhythmFrontBack = float.NaN, RhythmBob = -1f, RhythmHz = 50f, RhythmLag = 3f }).Validated();
        Assert.AreEqual(BotStyle.MaxRhythm, style.RhythmSide);
        Assert.AreEqual(0f, style.RhythmFrontBack);
        Assert.AreEqual(0f, style.RhythmBob);
        Assert.AreEqual(3f, style.RhythmHz);
        Assert.AreEqual(1f, style.RhythmLag);
    }
}
