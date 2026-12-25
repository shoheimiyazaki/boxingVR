using Aigis.Player;

namespace MiniRing.Tests;

/// <summary>試合のスレッドの計測（<see cref="SimulationProfile"/>）: 遅れた分だけを「捨てた時間」に数え、間に合っていれば 0。</summary>
[TestClass]
public class SimulationProfileTests
{
    private sealed record State(long Step);

    private static SimulationProfile Run(TimeSpan work, float stepSeconds, int steps)
    {
        var profile = new SimulationProfile();
        using (var simulation = new FixedSimulation<int, State>(new(-1), 0, (_, next) => next, x => x, (step, _, _) =>
        {
            Thread.Sleep(work);
            return new(step);
        }, stepSeconds, profile))
        {
            simulation.Submit(0);
            Assert.IsTrue(SpinWait.SpinUntil(() => simulation.CompletedSteps >= steps, TimeSpan.FromSeconds(30)));
        }

        return profile;
    }

    [TestMethod]
    public void LostTime_GrowsOnlyWhenStepsAreSlowerThanRealTime()
    {
        // 1 歩 10 ms の試合で 40 ms の仕事: 1 歩ごとに 30 ms 以上遅れる。眠りは指定より短くならないので、下限は PC の混みに依らない。
        var slow = Run(TimeSpan.FromMilliseconds(40), 0.010f, 8);
        Assert.IsGreaterThanOrEqualTo(8 * 28d, slow.LostMilliseconds);
        StringAssert.Contains(slow.Report(0.010f), "dropped behind real time");
    }

    [TestMethod]
    public void Report_GroupsStepsIntoFrames_AndSeparatesCopies()
    {
        var profile = new SimulationProfile();
        for (var i = 0; i < 8; i++)
        {
            if (i % 4 == 0) { profile.AddCapture(1.5); }
            profile.AddStep(i < 4 ? 2d : 3d, i == 7 ? 5d : 0d);
        }

        var report = profile.Report();
        StringAssert.Contains(report, "mean=10.00"); // 4 歩で 8 ms と 12 ms
        StringAssert.Contains(report, "max=12.00");
        StringAssert.Contains(report, "one scene copy: mean=1.50");
        Assert.AreEqual(5d, profile.LostMilliseconds);
    }

    [TestMethod]
    public void Report_WithoutAFullFrame_SaysSo()
        => StringAssert.Contains(new SimulationProfile().Report(), "no full frame");
}
