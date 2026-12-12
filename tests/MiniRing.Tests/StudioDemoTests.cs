using MiniRing.Studio;

namespace MiniRing.Tests;

[TestClass]
public sealed class StudioDemoTests
{
    [TestMethod]
    public void CtDemoCyclesPlanesAndPositionsDeterministically()
    {
        Assert.AreEqual((CtAxis.Axial, 60), StudioDemo.CtAt(0));
        Assert.AreEqual((CtAxis.Coronal, 30), StudioDemo.CtAt(3));
        Assert.AreEqual((CtAxis.Sagittal, 90), StudioDemo.CtAt(6));
    }
}
