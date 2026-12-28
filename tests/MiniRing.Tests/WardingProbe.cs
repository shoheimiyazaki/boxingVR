using System.Numerics;

namespace MiniRing.Tests;

/// <summary>木刀の受けが、間合いと打ちの向きごとに当たりをどれだけ減らすか（調査用）。</summary>
[TestClass]
[TestCategory("Probe")]
public class WardingProbe
{
    [TestMethod]
    public void HitsByRangeAndDirection()
    {
        Vector2[] aims = [new(0f, 1f), new(0.7f, 0.7f), new(-0.7f, 0.7f), new(1f, 0f), new(-1f, 0f)];
        float[] nears = [1.7f, 1.8f, 1.9f, 2f, 2.1f];
        var jobs = (from n in nears from a in aims select (n, a)).ToArray();
        var rows = jobs.AsParallel().AsOrdered().WithDegreeOfParallelism(8).Select(j => (j.n, j.a,
            Idle: MouseControlTests.UnderCuts(j.a, default, j.n),
            Aimed: MouseControlTests.UnderCuts(j.a, new FighterIntent(Vector2.Zero, Light: true, Lean: new Vector2(-j.a.X, j.a.Y)), j.n),
            Space: MouseControlTests.UnderCuts(j.a, new FighterIntent(Vector2.Zero, Evade: true), j.n))).ToList();
        foreach (var r in rows) { Console.WriteLine($"guard {r.n:0.0} {r.a.X:0.0},{r.a.Y:0.0}  立つ {r.Idle}  向き {r.Aimed}  Space {r.Space}"); }
        foreach (var n in nears) { var k = rows.Where(r => r.n == n).ToList(); Console.WriteLine($"guard 計 {n:0.0}: 立つ {k.Sum(r => r.Idle.Hits)}/{k.Sum(r => r.Idle.Head)}  向き {k.Sum(r => r.Aimed.Hits)}/{k.Sum(r => r.Aimed.Head)}  Space {k.Sum(r => r.Space.Hits)}/{k.Sum(r => r.Space.Head)}"); }
    }
}
