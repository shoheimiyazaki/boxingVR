using System.Numerics;
using MiniRing.Bots;
using MiniRing.Motion;

namespace MiniRing.Tests;

[TestClass]
public sealed class PunchHandlesTests
{
    [TestMethod]
    public void HandlePositionsRoundTripBothHands()
    {
        var aim = new Vector3(.1f, .2f, .6f);
        foreach (var hand in Enum.GetValues<Hand>())
        {
        foreach (var lateral in new[] { PunchRanges.Lateral.Min, 0.35f, PunchRanges.Lateral.Max })
        {
        foreach (var low in new[] { PunchRanges.Low.Min, 0.25f, PunchRanges.Low.Max })
        {
        foreach (var overshoot in new[] { PunchRanges.Overshoot.Min, 0.3f, PunchRanges.Overshoot.Max })
        {
            var move = PunchBook.Default.Jab with { Lateral = lateral, Low = low, Overshoot = overshoot };
            var windup = PunchHandles.WithWindup(move, hand, .55f, PunchHandles.Windup(move, hand, .55f));
            var through = PunchHandles.WithThrough(move, aim, .55f, PunchHandles.Through(move, aim, .55f));
            Assert.AreEqual(lateral, windup.Lateral, 1e-5f);
            Assert.AreEqual(low, windup.Low, 1e-5f);
            Assert.AreEqual(overshoot, through.Overshoot, 1e-5f);
        }
        }
        }
        }
    }
}
