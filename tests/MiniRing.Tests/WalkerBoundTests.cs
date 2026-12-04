using MiniRing.Locomotion.Walker;

namespace MiniRing.Tests;

/// <summary>
/// 簡略の二足の、跳ぶ・跳び直す（docs/plans/WALKING_CONTROLLER_PLAN.md §7）と、横へ押されたときに足を交差させないこと。物理の不変量（両足が床から
/// 離れている時間・左右の足の順・倒れない・両足で止まる）で見て、測った値の写しは持たない。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class WalkerBoundTests
{
    /// <summary>両足が床から離れている: どちらの足にも体重の 1% より大きい荷重が無い。</summary>
    private static bool Airborne(in WalkFrame f, float weight) => f.LeftLoad < 0.01f * weight && f.RightLoad < 0.01f * weight;

    private static bool Fell(WalkerSim sim, float standY) => sim.Frames.Any(f => f.Com.Y < 0.8f * standY || f.PelvisTilt > MathF.PI / 4f);

    /// <summary>
    /// その場の跳び: 反動で沈んでから跳び、両足が 0.15 秒以上（JumpSpeed 1.7 m/s の放物線は 0.35 秒、脚を伸ばし切る前に離れる分だけ短い）床から離れ、
    /// 両足で着いて（片足の着地から踏み出さない）、倒れずに止まる。
    /// </summary>
    [TestMethod]
    public void JumpsLandsOnBothFeetAndStops()
    {
        var (seconds, forward) = WalkerScenes.Get("jump");
        using var sim = new WalkerSim();
        var standY = sim.Support.Report.Com.Y;
        var weight = sim.Body.Weight;
        sim.Run(seconds, forward);

        var frames = sim.Frames;
        var longest = 0f;
        var run = 0f;
        foreach (var f in frames)
        {
            run = Airborne(f, weight) ? run + WalkerSim.Dt : 0f;
            longest = MathF.Max(longest, run);
        }

        Console.WriteLine($"両足が床から離れていた時間の最長 {longest:0.000} 秒、終わりの状態 {sim.Controller.State}");
        Assert.IsTrue(longest >= 0.15f, $"両足が床から離れていた時間が短い: {longest:0.000} 秒");
        Assert.IsFalse(Fell(sim, standY), "跳んで倒れた");
        Assert.AreEqual(WalkState.Stopped, sim.Controller.State, "跳んだ後に両足で止まらない");
        Assert.IsFalse(frames.Any(f => f.State == WalkState.Swing), "着地の後に足を踏み出した（両足で着いていない）");
    }

    /// <summary>
    /// 横へ押す（弱い押しから倒れる強さまで）: 倒れるまでの間、左の足はいつも右の足より左にある（足を交差させない）。体は +Z を向いて立ち、左は +X。
    /// </summary>
    [TestMethod]
    public void SidePushesNeverCrossTheFeet()
    {
        foreach (var name in new[] { "left", "right" })
        {
            foreach (var level in new[] { 0.3f, 0.6f, 1.0f, 1.5f, 2.0f })
            {
                var (seconds, forward) = WalkerScenes.Push(WalkerScenes.PushDirections[name] * level);
                using var sim = new WalkerSim();
                sim.Run(seconds, forward);
                var worst = sim.Frames.TakeWhile(f => f.State != WalkState.Aborted).Min(f => f.LeftSole.X - f.RightSole.X);
                Console.WriteLine($"{name} {level} m/s: 左の足 − 右の足（横）の最小 {worst:0.000} m、{sim.Controller.State}");
                Assert.IsTrue(worst > 0f, $"{name} へ {level} m/s の押しで足が交差した（左の足が右の足より {-worst:0.000} m 右）");
            }
        }
    }

    /// <summary>
    /// 横へ 0.6 m/s の押し: 押された側の足に体重が乗り、もう一方の足は交差できないので、その足で蹴って跳び直す（両足が床から離れる時がある）。倒れずに止まる。
    /// </summary>
    [TestMethod]
    public void HardSidePushHopsOffTheLoadedFootAndStops()
    {
        foreach (var name in new[] { "left", "right" })
        {
            var (seconds, forward) = WalkerScenes.Push(WalkerScenes.PushDirections[name] * 0.6f);
            using var sim = new WalkerSim();
            var standY = sim.Support.Report.Com.Y;
            var weight = sim.Body.Weight;
            sim.Run(seconds, forward);
            var flights = sim.Frames.Count(f => f.State == WalkState.Flight && Airborne(f, weight));
            Console.WriteLine($"{name}: 両足が浮いた空中のコマ {flights}、着地 {sim.Controller.Steps} 歩、{sim.Controller.State}");
            Assert.IsTrue(flights > 0, $"{name} へ 0.6 m/s の押しで跳び直さなかった");
            Assert.IsFalse(Fell(sim, standY), $"{name} へ 0.6 m/s の押しで倒れた");
            Assert.AreEqual(WalkState.Stopped, sim.Controller.State, $"{name} へ 0.6 m/s の押しの後に両足で止まらない");
        }
    }
}
