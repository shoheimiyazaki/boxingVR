using MiniRing.Grab;

namespace MiniRing.Tests;

/// <summary>調査用: 倒れた相手を掴んで引きずる・持ち上げる（docs/GRAB.md）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class GrabDragProbe
{
    [TestMethod]
    [DataRow(1f, 1)]
    [DataRow(0.6f, 1)]
    [DataRow(1.5f, 1)]
    [DataRow(1f, 2)]
    [DataRow(0.6f, 2)]
    [DataRow(1.5f, 2)]
    [DataRow(1f, 3)]
    [DataRow(0.6f, 3)]
    [DataRow(1.5f, 3)]
    public void DragAndLift(float massRatio, int seed)
    {
        var r = GroundGrabDrill.Run(massRatio, seed, dragSeconds: 12f, log: Console.WriteLine);
        Console.WriteLine($"RESULT ratio {massRatio} seed {seed}: held {r.Held} lift {r.LiftRise:F3} drag {r.Dragged:F3} carried {r.Carried:F2} grabberUp {r.GrabberStood} reach {r.SecondsToHold:F2}");
    }
}
