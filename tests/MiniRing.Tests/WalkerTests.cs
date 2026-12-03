using System.Numerics;
using MiniRing.Locomotion;
using MiniRing.Locomotion.Walker;

namespace MiniRing.Tests;

/// <summary>
/// 簡略の二足の歩行（docs/plans/WALKING_CONTROLLER_PLAN.md §6 の確かめ）: 立つ・片足の一歩・交互の歩行と停止・中断。どれも物理の不変量（状態の順・左右の交互・
/// 支えの足が滑らない・停止の入力で速さの指令がすぐ 0）で見て、測った値の写しは持たない。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class WalkerTests
{
    /// <summary>単独支持の間、支えの足が床の上で動いてよい距離 [m]（接触のばねのずれと足の傾きの分。滑りはこれを大きく超える）。</summary>
    private const float AnchorSlip = 0.03f;

    private static float Horizontal(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));

    private static Vector3 Sole(in WalkFrame f, int leg) => leg == 0 ? f.LeftSole : f.RightSole;

    private static Vector3 Anchor(in WalkFrame f, int leg) => leg == 0 ? f.LeftAnchor : f.RightAnchor;

    private static WalkerSim Run(string scene)
    {
        var (seconds, forward) = WalkerScenes.Get(scene);
        var sim = new WalkerSim();
        sim.Run(seconds, forward);
        return sim;
    }

    /// <summary>振り出しの始まり（状態が Swing に入った歩）ごとの振り出す足。</summary>
    private static List<int> SwingStarts(IReadOnlyList<WalkFrame> frames)
    {
        var legs = new List<int>();
        for (var i = 1; i < frames.Count; i++)
        {
            if (frames[i].State == WalkState.Swing && frames[i - 1].State != WalkState.Swing)
            {
                legs.Add(frames[i].NextSwing);
            }
        }

        return legs;
    }

    /// <summary>単独支持の間の、支えの足の足裏の中心とアンカーの水平の距離の最大。</summary>
    private static float WorstStanceSlip(IReadOnlyList<WalkFrame> frames)
    {
        var worst = 0f;
        foreach (var f in frames)
        {
            if (f.State == WalkState.Swing)
            {
                var stance = 1 - f.NextSwing;
                worst = MathF.Max(worst, Horizontal(Sole(f, stance), Anchor(f, stance)));
            }
        }

        return worst;
    }

    /// <summary>§6 の 1: 入力なしで立ち続ける。足は動かず、重心の高さは立つ高さの近くに留まり、捕捉点は両足の間にある。</summary>
    [TestMethod]
    public void StandsStillWithoutInput()
    {
        using var sim = new WalkerSim();
        var start = sim.Support.Report.Com;
        var feet = new[] { sim.Body.SoleCenter(0), sim.Body.SoleCenter(1) };
        sim.Run(2f, _ => false);

        var last = sim.Frames[^1];
        Console.WriteLine($"com {start} → {last.Com}, dcm {last.Dcm}");
        Assert.AreEqual(WalkState.Stopped, sim.Controller.State);
        Assert.AreEqual(0, sim.Controller.Steps);
        Assert.IsTrue(sim.Frames.All(f => f.State == WalkState.Stopped), "入力なしで状態が変わった");
        Assert.AreEqual(start.Y, last.Com.Y, 0.03f, "重心の高さが立つ高さから離れた");
        for (var leg = 0; leg < 2; leg++)
        {
            Assert.IsTrue(Horizontal(feet[leg], sim.Body.SoleCenter(leg)) < 0.01f, $"足 {leg} が立っている間に動いた");
        }

        Assert.IsTrue(MathF.Abs(last.Dcm.X) < MathF.Abs(feet[0].X - feet[1].X) * 0.5f, $"捕捉点が両足の間の外: {last.Dcm}");
    }

    /// <summary>§6 の 2: 前進を 1 歩だけ入れると、左（最初の振り出しの足）を前へ出し、両足で止まる。支えの右足は滑らない。</summary>
    [TestMethod]
    public void OneLeftStepThenStops()
    {
        using var sim = Run("step");
        var first = sim.Frames[0];
        var last = sim.Frames[^1];
        var swings = SwingStarts(sim.Frames);
        Console.WriteLine($"steps {sim.Controller.Steps}, swings [{string.Join(",", swings)}], left {first.LeftSole.Z:0.000} → {last.LeftSole.Z:0.000}, slip {WorstStanceSlip(sim.Frames):0.000}");

        Assert.AreEqual(0, swings[0], "1 歩目が左でない");
        Assert.IsFalse(sim.Frames.Any(f => f.State == WalkState.Aborted), "1 歩の途中で中断した");
        Assert.AreEqual(WalkState.Stopped, sim.Controller.State);
        Assert.IsTrue(last.LeftSole.Z - first.LeftSole.Z > 0.05f, "左足が前へ出ていない");
        Assert.IsTrue(WorstStanceSlip(sim.Frames) < AnchorSlip, "振り出しの間に支えの足が滑った");
        Assert.IsTrue(last.LeftContact && last.RightContact, "止まった時に両足が床に着いていない");
    }

    /// <summary>
    /// §6 の 3: 前進を入れ続けると左右を交互に 10 歩以上運び、離すと両足で止まる。前へ進み、支えの足は滑らず、停止の入力の歩から速さの指令は 0（計画書 §5）。
    /// </summary>
    [TestMethod]
    public void WalksTenAlternatingStepsAndStops()
    {
        using var sim = Run("walk");
        var frames = sim.Frames;
        var swings = SwingStarts(frames);
        var released = frames.First(f => f.Time > 1.5f && !f.Forward);
        var travel = frames[^1].Com.Z - frames[0].Com.Z;
        Console.WriteLine($"steps {sim.Controller.Steps}, swings [{string.Join(",", swings)}], travel {travel:0.000} m, slip {WorstStanceSlip(frames):0.000}, state {sim.Controller.State}");

        Assert.IsTrue(sim.Controller.Steps >= 10, $"着地が 10 歩に届かない: {sim.Controller.Steps}");
        Assert.AreEqual(0, swings[0], "最初の振り出しが左でない");
        for (var i = 1; i < swings.Count; i++)
        {
            Assert.AreNotEqual(swings[i - 1], swings[i], $"{i} 歩目で同じ足を続けて振り出した");
        }

        Assert.AreEqual(WalkState.Stopped, sim.Controller.State, "入力を離して止まらなかった");
        Assert.IsTrue(travel > 0.1f * sim.Controller.Steps, $"前へ進んでいない: {travel:0.000} m");
        Assert.IsTrue(WorstStanceSlip(frames) < AnchorSlip, $"振り出しの間に支えの足が滑った: {WorstStanceSlip(frames):0.000} m");
        Assert.AreEqual(0f, released.ForwardSpeedCommand, "停止の入力の歩で前進の速さの指令が 0 になっていない");
        Assert.IsTrue(frames.Where(f => f.Time >= released.Time).All(f => f.ForwardSpeedCommand == 0f), "停止の後に前進の速さを指令した");
    }

    /// <summary>
    /// §6 の 4: 前進と停止を 3 回（ふつうの止め・振り出しの途中で離す・着地の直後に離す: <see cref="WalkerScenes"/> の startstop）。どの回も両足で止まり（Stopped）、
    /// 止まった後に前進を入れると、また左右交互に歩き出す。
    /// </summary>
    [TestMethod]
    public void StartsAndStopsThreeTimes()
    {
        using var sim = Run("startstop");
        var frames = sim.Frames;
        var stops = 0;
        for (var i = 1; i < frames.Count; i++)
        {
            if (frames[i].State == WalkState.Stopped && frames[i - 1].State != WalkState.Stopped)
            {
                stops++;
                Assert.IsTrue(frames[i].LeftContact && frames[i].RightContact, $"{stops} 回目の停止で両足が床に着いていない");
            }
        }

        var swings = SwingStarts(frames);
        Console.WriteLine($"stops {stops}, steps {sim.Controller.Steps}, swings [{string.Join(",", swings)}], slip {WorstStanceSlip(frames):0.000}");
        Assert.AreEqual(3, stops, "3 回の停止がそろわない");
        Assert.AreEqual(WalkState.Stopped, sim.Controller.State);
        Assert.IsFalse(frames.Any(f => f.State == WalkState.Aborted), "止め・再開の途中で中断した");
        for (var i = 1; i < swings.Count; i++)
        {
            Assert.AreNotEqual(swings[i - 1], swings[i], $"{i} 歩目で同じ足を続けて振り出した（止まった後も交互が続く）");
        }

        Assert.IsTrue(WorstStanceSlip(frames) < AnchorSlip, $"振り出しの間に支えの足が滑った: {WorstStanceSlip(frames):0.000} m");
    }

    /// <summary>
    /// §6 の 5: 振り出しの途中に横から強く押されて支えを失うと、歩行を中断して前進の指令を 0 にし、同じ状態に留まらない（振り出しのまま足を探し続けない）。
    /// </summary>
    [TestMethod]
    public void AbortsWhenPushedOffSupport()
    {
        using var sim = new WalkerSim();
        var pushed = false;
        var pushedAt = float.NaN;
        sim.Run(5f, s =>
        {
            if (!pushed && s.Controller.State == WalkState.Swing && s.Controller.Steps >= 2 && s.Controller.Elapsed > 0.1f)
            {
                s.Push(new Vector3(-1.5f, 0f, 0f) * (s.Controller.NextSwing == 0 ? -1f : 1f));
                pushed = true;
                pushedAt = s.Time;
            }

            return s.Time >= 1f;
        });

        var aborted = sim.Frames.Where(f => f.State == WalkState.Aborted).ToList();
        Console.WriteLine($"pushed {pushed}, aborted at {(aborted.Count > 0 ? aborted[0].Time : -1f):0.000} ({aborted.FirstOrDefault().Event})");
        Assert.IsTrue(pushed, "押す前に歩けなかった");
        Assert.IsTrue(aborted.Count > 0, "押されて支えを失っても中断しなかった");
        Assert.IsTrue(aborted[0].Time > pushedAt, "押す前に中断していた");
        Assert.IsTrue(aborted.All(f => f.ForwardSpeedCommand == 0f), "中断の間に前進の速さを指令した");
        Assert.IsTrue(sim.Frames.All(f => float.IsFinite(f.Com.X) && float.IsFinite(f.Com.Y) && float.IsFinite(f.Com.Z)), "体の値が発散した");
    }
}

/// <summary>前後を諦めて左右を保つ切り取り（<see cref="SoleGeometry.ClampAlong"/>）の幾何。</summary>
[TestClass]
public sealed class SoleGeometryClampAlongTests
{
    // 反時計回りの正方形 [-1, 1] × [-1, 1]（x = 右、y = 前）。
    private static readonly Vector2[] Square = [new(-1f, -1f), new(1f, -1f), new(1f, 1f), new(-1f, 1f)];

    [TestMethod]
    public void InsidePointIsKept()
    {
        var p = new Vector2(0.3f, -0.2f);
        Assert.AreEqual(p, SoleGeometry.ClampAlong(p, Vector2.UnitY, Square));
    }

    /// <summary>前へ出た点は、前後の向きに沿って縁まで戻し、左右はそのまま。</summary>
    [TestMethod]
    public void ClampsAlongDirectionKeepingLateral()
    {
        var clamped = SoleGeometry.ClampAlong(new Vector2(0.7f, 3f), Vector2.UnitY, Square);
        Assert.AreEqual(0.7f, clamped.X, 1e-5f);
        Assert.AreEqual(1f, clamped.Y, 1e-5f);

        var behind = SoleGeometry.ClampAlong(new Vector2(-0.4f, -5f), Vector2.UnitY, Square);
        Assert.AreEqual(-0.4f, behind.X, 1e-5f);
        Assert.AreEqual(-1f, behind.Y, 1e-5f);
    }

    /// <summary>斜めの縁（菱形）と斜めの向き: 向きに沿った線と縁の交点まで戻り、線の上に留まる。</summary>
    [TestMethod]
    public void ClampsAgainstSlantedEdges()
    {
        Vector2[] diamond = [new(0f, -1f), new(1f, 0f), new(0f, 1f), new(-1f, 0f)];
        var direction = Vector2.Normalize(new Vector2(0.3f, 1f)); // どの縁とも平行でない
        var p = new Vector2(0.2f, 2f);
        var clamped = SoleGeometry.ClampAlong(p, direction, diamond);

        var cross = ((clamped - p).X * direction.Y) - ((clamped - p).Y * direction.X);
        Assert.AreEqual(0f, cross, 1e-5f, "向きの線から外れた");
        Assert.IsTrue(MathF.Abs(clamped.X) + MathF.Abs(clamped.Y) <= 1f + 1e-5f, "菱形の外");
        Assert.AreEqual(1f, MathF.Abs(clamped.X) + MathF.Abs(clamped.Y), 1e-5f, "縁まで戻っていない（動かしすぎ）");
    }

    /// <summary>線が多角形と交わらない（交わる範囲が空: low &gt; high）ときは、最も近い内の点。</summary>
    [TestMethod]
    public void FallsBackToNearestWhenSlantedLineMisses()
    {
        Vector2[] diamond = [new(0f, -1f), new(1f, 0f), new(0f, 1f), new(-1f, 0f)];
        var p = new Vector2(0f, 3f);
        var clamped = SoleGeometry.ClampAlong(p, Vector2.UnitX, diamond); // 横の線 y = 3 は菱形と交わらず、どの縁とも平行でない
        Assert.AreEqual(SoleGeometry.NearestInside(p, diamond), clamped);
    }

    /// <summary>向きに沿った線が多角形に当たらない（左右が外）ときは、最も近い内の点。</summary>
    [TestMethod]
    public void FallsBackToNearestWhenLineMisses()
    {
        var p = new Vector2(2f, 3f);
        var clamped = SoleGeometry.ClampAlong(p, Vector2.UnitY, Square);
        Assert.AreEqual(SoleGeometry.NearestInside(p, Square), clamped);
    }
}
