using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>飛び込みで放つ脚のバネの割合（<see cref="TechniqueExecution.LungeShare"/>）: 拳の届く外へ出ている分に比例し、0..1 に収まる。</summary>
[TestClass]
public sealed class LungeShareTests
{
    [TestMethod]
    public void TheShareGrowsWithTheGap_AndStaysWithinOne()
    {
        Assert.AreEqual(0f, TechniqueExecution.LungeShare(1.0f, 1.0f, 0.5f), 1e-6f, "at the punching range nothing is released");
        Assert.AreEqual(0.5f, TechniqueExecution.LungeShare(1.25f, 1.0f, 0.5f), 1e-6f, "half the span, half the spring");
        Assert.AreEqual(1f, TechniqueExecution.LungeShare(3f, 1.0f, 0.5f), 1e-6f, "never more than the whole spring");
        Assert.AreEqual(0f, TechniqueExecution.LungeShare(0.5f, 1.0f, 0.5f), 1e-6f, "inside the range, no lunge");
        Assert.AreEqual(0f, TechniqueExecution.LungeShare(2f, 1.0f, 0f), 1e-6f, "no span, no lunge");
    }
}
