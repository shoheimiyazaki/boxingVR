using System.Numerics;
using MiniRing.Bots;
using MiniRing.Motion;

namespace MiniRing.Tests;

[TestClass]
public sealed class PunchHandlesTests
{
    [TestMethod]
    public void ThroughMatchesEvaluatedPathWithSweep()
    {
        var aim = new Vector3(.1f, .2f, .6f);
        foreach (var hand in Enum.GetValues<Hand>())
        {
        foreach (var extend in new[] { .2f, .6f, 1f })
        {
            var move = PunchBook.Default.Jab with { Sweep = .4f, Extend = extend };
            var expected = move.ToSpec().Evaluate(hand, PunchSpec.ArrivalShare * move.Duration, move.Duration, Vector3.Zero, aim, .55f);
            var actual = PunchHandles.Through(move, hand, Vector3.Zero, aim, .55f);
            Assert.IsLessThan(1e-5f, Vector3.Distance(expected, actual));
        }
        }
    }

    [TestMethod]
    public void HandlePositionsRoundTripBothHands()
    {
        var aim = new Vector3(.1f, .2f, .6f);
        foreach (var hand in Enum.GetValues<Hand>())
        {
        foreach (var extend in new[] { .2f, .6f, 1f })
        {
        foreach (var lateral in new[] { PunchRanges.Lateral.Min, 0.35f, PunchRanges.Lateral.Max })
        {
        foreach (var low in new[] { PunchRanges.Low.Min, 0.25f, PunchRanges.Low.Max })
        {
        foreach (var overshoot in new[] { PunchRanges.Overshoot.Min, 0.3f, PunchRanges.Overshoot.Max })
        {
            var move = PunchBook.Default.Jab with { Lateral = lateral, Low = low, Overshoot = overshoot, Sweep = .4f, Extend = extend };
            var windup = PunchHandles.WithWindup(move, hand, .55f, PunchHandles.Windup(move, hand, .55f));
            var through = PunchHandles.WithThrough(move, hand, Vector3.Zero, aim, .55f, PunchHandles.Through(move, hand, Vector3.Zero, aim, .55f));
            Assert.AreEqual(lateral, windup.Lateral, 1e-5f);
            Assert.AreEqual(low, windup.Low, 1e-5f);
            Assert.AreEqual(overshoot, through.Overshoot, 1e-5f);
        }
        }
        }
        }
        }
    }
}
