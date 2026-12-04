using MiniRing.Locomotion.Walker;

namespace MiniRing.Tests;

/// <summary>
/// 簡略の二足の走り（docs/plans/WALKING_CONTROLLER_PLAN.md §9）: 空中の相・速さの指令を傾きで追う・止めるときは後ろへ傾けて落とす・膝を畳んで高く振り上げる。
/// 物理の不変量（両足が床から離れる、床の力の線の傾きの符号、速さの指令との差、膝の曲がりと足の高さ）で見て、測った値の写しは持たない。体は +Z を向いて走る。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class WalkerRunTests
{
    /// <summary>既定の走りの場面（1 秒から 8 秒まで前進の入力、12 秒まで）。</summary>
    private static readonly Lazy<WalkerSim> RunScene = new(() =>
    {
        var (seconds, forward) = WalkerScenes.Get("run");
        var sim = new WalkerSim();
        sim.Run(seconds, forward);
        return sim;
    });

    [ClassCleanup]
    public static void DisposeScene()
    {
        if (RunScene.IsValueCreated)
        {
            RunScene.Value.Dispose();
        }
    }

    private static float ForwardSpeed(in WalkFrame f) => f.ComVelocity.Z;

    /// <summary>
    /// 区間の床の力の線の前への傾き（床が体へ渡した力積の前後 ÷ 縦）。外から体に掛かるのは重力と床だけなので、床の力積は重心の速さの変化から測れる:
    /// 前後 = m Δv_z、縦 = m (Δv_y + g T)。指令した力ではなく、体が実際に受けた力（空中の間は 0）。
    /// </summary>
    private static float ForceLine(WalkerSim sim, List<WalkFrame> frames)
    {
        var g = MathF.Abs(sim.World.Gravity.Y);
        var a = frames[0];
        var b = frames[^1];
        var along = b.ComVelocity.Z - a.ComVelocity.Z;
        var vertical = b.ComVelocity.Y - a.ComVelocity.Y + (g * (b.Time - a.Time));
        return along / vertical;
    }

    private static bool Fell(WalkerSim sim, float standY) => sim.Frames.Any(f => f.State == WalkState.Aborted || f.Com.Y < 0.6f * standY || f.PelvisTilt > MathF.PI / 4f);

    /// <summary>入力を離した後、走りから捕捉の一歩へ移るまで（走りの状態 = 空中か、空中から着いて蹴っている片足）。</summary>
    private static List<WalkFrame> Slowing(WalkerSim sim)
    {
        var frames = sim.Frames.Where(f => f.Time >= 8f).ToList();
        var end = frames.FindIndex(f => f.Event is { } e && (e.Contains("止める", StringComparison.Ordinal) || e.EndsWith("で着地", StringComparison.Ordinal)));
        return end < 0 ? frames : frames.Take(end).ToList();
    }

    /// <summary>
    /// 既定の走りで、両足が床から離れる相（Flight の状態で両足の荷重が体重の 1% 未満）が 10 回以上あり、歩ごとに空中の相が挟まる（跳ぶ相の数 ≥ 空中から片足で着いた数 − 1）。
    /// </summary>
    [TestMethod]
    public void RunHasAFlightPhaseEveryStride()
    {
        var sim = RunScene.Value;
        var weight = sim.Body.Weight;
        var flights = 0;
        var stances = 0;
        var inFlight = false;
        var airborne = false;
        var previous = WalkState.Stopped;
        foreach (var f in sim.Frames)
        {
            if (f.State == WalkState.Aborted)
            {
                break;
            }

            if (f.State == WalkState.Flight)
            {
                inFlight = true;
                airborne |= f.LeftLoad < 0.01f * weight && f.RightLoad < 0.01f * weight;
            }
            else if (inFlight)
            {
                flights += airborne ? 1 : 0;
                inFlight = false;
                airborne = false;
            }

            if (f.State == WalkState.Swing && previous == WalkState.Flight)
            {
                stances++;
            }

            previous = f.State;
        }

        Console.WriteLine($"空中の相 {flights} 回、空中から片足で着いた {stances} 回、終わりの状態 {sim.Controller.State}");
        Assert.IsTrue(flights >= 10, $"空中の相が少ない: {flights} 回");
        Assert.IsTrue(flights >= stances - 1, $"空中の相の無い歩がある: 空中 {flights} 回、着地 {stances} 回");
    }

    /// <summary>
    /// 速さの指令を追う: 入力の 4〜7 秒の前への平均の速さが指令の ±15% の内で、横へ流れた量は前へ進んだ量の 1 割未満。入力を離すと減速して両足で止まり、倒れない。
    /// </summary>
    [TestMethod]
    [DataRow(1.0f)]
    [DataRow(1.5f)]
    public void RunFollowsTheSpeedCommandAndStops(float speed)
    {
        var (seconds, forward) = WalkerScenes.Get("run");
        using var sim = new WalkerSim(new WalkerTuning { RunSpeed = speed });
        var standY = sim.Support.Report.Com.Y;
        sim.Run(seconds, forward);

        var a = sim.Frames.First(f => f.Time >= 4f);
        var b = sim.Frames.First(f => f.Time >= 7f);
        var travel = b.Com.Z - a.Com.Z;
        var along = travel / (b.Time - a.Time);
        var across = MathF.Abs(b.Com.X - a.Com.X);
        var fell = Fell(sim, standY);
        Console.WriteLine($"指令 {speed:0.00} m/s: 平均の速さ {along:0.00} m/s、横へ {across:0.00} m（前へ {travel:0.00} m）、終わりの状態 {sim.Controller.State}");
        Assert.IsFalse(fell, "走りの途中で倒れた");
        Assert.IsTrue(MathF.Abs(along - speed) <= 0.15f * speed, $"速さが指令から離れた: {along:0.00} m/s（指令 {speed:0.00}）");
        Assert.IsTrue(across < 0.1f * travel, $"横へ流れた: {across:0.00} m");
        Assert.AreEqual(WalkState.Stopped, sim.Controller.State, "入力を離した後に両足で止まらない");
    }

    /// <summary>
    /// 速さは傾きで変える: 走り出し（入力から速さが指令の 8 割に着くまで）は傾きの指令が前へ倒れ、床が体へ渡した力の線も前へ倒れる。入力を離してから
    /// 止まりの一歩までは後ろへ倒れて速さが落ちる。一定の速さ（4〜7 秒）の力の線の傾きは、走り出し・止めのどちらよりも小さい（速さを保つのに水平の力は
    /// 要らない）。骨盤も止めでは走っている間より起きる。場面の全体で倒れない。
    /// </summary>
    [TestMethod]
    public void RunLeansIntoTheSpeedChange()
    {
        var sim = RunScene.Value;
        var speed = sim.Tuning.RunSpeed;
        var start = sim.Frames.Where(f => f.Time >= 1f).TakeWhile(f => ForwardSpeed(f) < 0.8f * speed).ToList();
        var steady = sim.Frames.Where(f => f.Time >= 4f && f.Time < 7f).ToList();
        var slowing = Slowing(sim);
        Assert.IsFalse(Fell(sim, sim.Frames[0].Com.Y), "走りの場面で倒れた");
        Assert.IsTrue(start.Count >= 2 && slowing.Count >= 2, $"走り出し（{start.Count} コマ）か止め（{slowing.Count} コマ）の区間が無い");

        var startLine = ForceLine(sim, start);
        var steadyLine = ForceLine(sim, steady);
        var slowingLine = ForceLine(sim, slowing);
        var startLean = start.Average(f => f.Lean);
        var slowingLean = slowing.Average(f => f.Lean);
        var steadyPitch = steady.Average(f => f.PelvisPitch);
        var slowingPitch = slowing.Average(f => f.PelvisPitch);
        Console.WriteLine($"床の力の線の傾き（力積の前後 ÷ 縦）: 走り出し {startLine:+0.000;-0.000}、一定 {steadyLine:+0.000;-0.000}、止め {slowingLine:+0.000;-0.000}");
        Console.WriteLine($"傾きの指令の平均: 走り出し {startLean:+0.000;-0.000} rad、止め {slowingLean:+0.000;-0.000} rad");
        Console.WriteLine($"骨盤の前への傾き: 一定 {steadyPitch * 180f / MathF.PI:+0.0;-0.0}°、止め {slowingPitch * 180f / MathF.PI:+0.0;-0.0}°、止めの速さ {ForwardSpeed(slowing[0]):0.00} → {ForwardSpeed(slowing[^1]):0.00} m/s");

        Assert.IsTrue(startLean > 0f && startLine > 0f, "走り出しで前へ傾かない");
        Assert.IsTrue(slowingLean < 0f && slowingLine < 0f, "止めで後ろへ傾かない");
        Assert.IsTrue(MathF.Abs(steadyLine) < startLine && MathF.Abs(steadyLine) < -slowingLine, "一定の速さの力の線が走り出し・止めより傾いている");
        Assert.IsTrue(ForwardSpeed(slowing[^1]) < ForwardSpeed(slowing[0]), "止めで速さが落ちない");
        Assert.IsTrue(slowingPitch < steadyPitch, "止めで骨盤が起きない");
    }

    /// <summary>
    /// 膝を高く振り上げる: 一定の速さの間（4〜7 秒）、どちらの足も床から振り戻しの高さ <see cref="WalkerTuning.RunKneeLift"/> の 8 割より高く上がり、膝は直角より深く
    /// 畳まれる（かかとを尻へ引き寄せる）。畳んだ脚は、重心より前まで振られる（股まわりの慣性を小さくしたまま前へ振る）。
    /// </summary>
    [TestMethod]
    public void RunDrivesTheKneeHigh()
    {
        var sim = RunScene.Value;
        var steady = sim.Frames.Where(f => f.Time >= 4f && f.Time < 7f).ToList();
        for (var leg = 0; leg < 2; leg++)
        {
            var name = leg == 0 ? "左" : "右";
            var high = steady.Max(f => (leg == 0 ? f.LeftSole : f.RightSole).Y) - sim.Support.FloorY;
            var deepest = steady.Max(f => leg == 0 ? f.LeftKnee : f.RightKnee);
            var folded = steady.Where(f => (leg == 0 ? f.LeftKnee : f.RightKnee) > MathF.PI / 2f).ToList();
            var foldedAhead = folded.Count(f => (leg == 0 ? f.LeftSole : f.RightSole).Z > f.Com.Z);
            Console.WriteLine($"{name}の足: 床からの高さの最大 {high:0.000} m、膝の曲がりの最大 {deepest * 180f / MathF.PI:0}°、膝を直角より畳んだコマ {folded.Count}（うち足が重心より前 {foldedAhead}）");
            Assert.IsTrue(high > 0.8f * sim.Tuning.RunKneeLift, $"{name}の足が上がらない: {high:0.000} m");
            Assert.IsTrue(deepest > MathF.PI / 2f, $"{name}の膝が畳まれない: {deepest * 180f / MathF.PI:0}°");
            Assert.IsTrue(foldedAhead > 0, $"{name}の脚を畳んだまま重心より前へ振っていない");
        }
    }
}
