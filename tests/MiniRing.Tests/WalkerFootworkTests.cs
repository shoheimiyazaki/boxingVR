using System.Numerics;
using MiniRing.Locomotion.Walker;

namespace MiniRing.Tests;

/// <summary>
/// 簡略の二足の、ボクシングの足運び（構え・重心の踏みかえのリズム・送り足、<see cref="WalkController.Footwork"/>）と、空中の相のある走り
/// （docs/plans/WALKING_CONTROLLER_PLAN.md §7）。物理の不変量（足の前後・左右の並び、荷重の入れ替わり、体の進んだ向き、倒れない、両足が床から離れる相）で見て、
/// 測った値の写しは持たない。体は +Z を向いて立ち、左は +X。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class WalkerFootworkTests
{
    private static readonly Lazy<(WalkerSim Sim, float StandY)> FootworkScene = new(() =>
    {
        var (seconds, forward) = WalkerScenes.Get("footwork");
        var sim = new WalkerSim();
        var standY = sim.Support.Report.Com.Y;
        sim.Run(seconds, forward);
        return (sim, standY);
    });

    [ClassCleanup]
    public static void DisposeScene()
    {
        if (FootworkScene.IsValueCreated)
        {
            FootworkScene.Value.Sim.Dispose();
        }
    }

    private static bool Fell(WalkerSim sim, float standY) => sim.Frames.Any(f => f.Com.Y < 0.8f * standY || f.PelvisTilt > MathF.PI / 4f);

    private static WalkFrame At(WalkerSim sim, float time) => sim.Frames.First(f => f.Time >= time);

    private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);

    private static Vector2 Middle(in WalkFrame f) => 0.5f * (Flat(f.LeftSole) + Flat(f.RightSole));

    /// <summary>左の足が担う荷重の割合（両足の荷重の和に対して）。</summary>
    private static float LeftShare(in WalkFrame f) => f.LeftLoad / MathF.Max(1e-3f, f.LeftLoad + f.RightLoad);

    /// <summary>
    /// 場面の全体: 構え・リズム・4 方向の送り足・構えを解くまで、倒れず、中断せず、最後は両足で止まる。
    /// </summary>
    [TestMethod]
    public void FootworkSceneNeverFallsAndEndsStopped()
    {
        var (sim, standY) = FootworkScene.Value;
        var aborts = sim.Frames.Where(f => f.State == WalkState.Aborted).Select(f => f.Time).FirstOrDefault(-1f);
        Console.WriteLine($"着地 {sim.Controller.Steps} 歩、終わりの状態 {sim.Controller.State}、最初の中断 {aborts:0.000} 秒");
        Assert.IsFalse(Fell(sim, standY), "足運びの途中で倒れた");
        Assert.AreEqual(-1f, aborts, "足運びの途中で中断した");
        Assert.AreEqual(WalkState.Stopped, sim.Controller.State, "構えを解いたあと両足で止まらない");
    }

    /// <summary>
    /// 構え（オーソドックス）: 左の足が右の足より前（+Z）に、構えの前後の開きの 3/4 より大きく出て（着地は一歩の長さの 1/4 の内で受ける）、左右にも足をそろえた立ち方より広く開く。
    /// </summary>
    [TestMethod]
    public void GuardTakesAStaggeredStanceWithTheLeftFootForward()
    {
        var (sim, _) = FootworkScene.Value;
        var tuning = sim.Tuning;
        var f = At(sim, 4.5f); // 構えの 2 歩（2.2 秒・3.5 秒ごろ）を運び終えた後、リズムで足は動かない。
        var depth = f.LeftSole.Z - f.RightSole.Z;
        var width = f.LeftSole.X - f.RightSole.X;
        Console.WriteLine($"構えの前後の開き {depth:0.000} m、左右の開き {width:0.000} m");
        Assert.IsTrue(depth > 0.75f * tuning.FootworkStance, $"左の足が構えの開きまで前に出ていない: 前後の開き {depth:0.000} m");
        Assert.IsTrue(width > sim.Controller.StanceWidth, $"左右の開きが足をそろえた立ち方より狭い: {width:0.000} m");
    }

    /// <summary>
    /// 前後・左右のリズム: 揺らしている間、体重が左右の足の間を行き来する（左の足の荷重の割合が 1/2 を何度も横切り、揺れの幅が体重の 1/4 より大きい）。
    /// 1 Hz の揺らしの 2 秒（振幅が育った後）を見る。
    /// </summary>
    [TestMethod]
    [DataRow(4.5f, 6.5f, "前後")]
    [DataRow(7.5f, 9.5f, "左右")]
    public void RhythmShiftsTheWeightBetweenTheFeet(float from, float to, string name)
    {
        var (sim, _) = FootworkScene.Value;
        var shares = sim.Frames.Where(f => f.Time >= from && f.Time < to).Select(f => LeftShare(f)).ToList();
        var crossings = 0;
        for (var i = 1; i < shares.Count; i++)
        {
            if ((shares[i - 1] - 0.5f) * (shares[i] - 0.5f) < 0f)
            {
                crossings++;
            }
        }

        var range = shares.Max() - shares.Min();
        Console.WriteLine($"{name}のリズム: 左の足の荷重の割合 {shares.Min():0.00}〜{shares.Max():0.00}、1/2 を横切った回数 {crossings}");
        Assert.IsTrue(range > 0.25f, $"{name}のリズムで体重が移らない: 揺れの幅 {range:0.00}");
        Assert.IsTrue(crossings >= 3, $"{name}のリズムで体重が行き来しない: 1/2 を横切った回数 {crossings}");
    }

    /// <summary>
    /// 送り足: 押した向き（前 = +Z、後ろ = -Z、左 = +X、右 = -X）へ、両足の中点が歩幅の半分より大きく進み、横へのずれは進んだ量より小さい。両足が運ばれ、
    /// 着いた後も構えの形（左の足が前）が残る。
    /// </summary>
    [TestMethod]
    [DataRow(9.5f, 0f, 1f, "前")]
    [DataRow(13.5f, 0f, -1f, "後ろ")]
    [DataRow(17.5f, 1f, 0f, "左")]
    [DataRow(21.5f, -1f, 0f, "右")]
    public void StepDragMovesTheStanceInTheCommandedDirection(float at, float x, float z, string name)
    {
        var (sim, _) = FootworkScene.Value;
        var tuning = sim.Tuning;
        var before = At(sim, at);
        var after = At(sim, at + 3.9f);
        var direction = new Vector2(x, z);
        var moved = Middle(after) - Middle(before);
        var along = Vector2.Dot(moved, direction);
        var across = MathF.Abs((moved.X * direction.Y) - (moved.Y * direction.X));
        var leftMoved = Vector2.Dot(Flat(after.LeftSole) - Flat(before.LeftSole), direction);
        var rightMoved = Vector2.Dot(Flat(after.RightSole) - Flat(before.RightSole), direction);
        Console.WriteLine($"{name}への送り足: 中点が向きへ {along:0.000} m、横へ {across:0.000} m、左の足 {leftMoved:0.000} m、右の足 {rightMoved:0.000} m");
        Assert.IsTrue(along > 0.5f * tuning.FootworkStepLength, $"{name}へ進まない: {along:0.000} m");
        Assert.IsTrue(across < along, $"{name}への送り足が横へ流れた: 横 {across:0.000} m、向き {along:0.000} m");
        Assert.IsTrue(leftMoved > 0.25f * tuning.FootworkStepLength && rightMoved > 0.25f * tuning.FootworkStepLength, $"{name}への送り足で片方の足が運ばれていない");
        Assert.IsTrue(after.LeftSole.Z - after.RightSole.Z > 0.25f * tuning.FootworkStance, $"{name}への送り足の後に構えの形が崩れた");
    }

    /// <summary>
    /// 動的な送り足: 押してから両足が着き終わるまで 2 秒以内（重心を残す足の上へ移し終えてから上げると約 3 秒かかった）。先の足を上げる時、捕捉点は
    /// まだ残す足の外にある（移し終えるのを待たない）。
    /// </summary>
    [TestMethod]
    [DataRow(9.5f, "前")]
    [DataRow(13.5f, "後ろ")]
    [DataRow(17.5f, "左")]
    [DataRow(21.5f, "右")]
    public void StepDragIsDynamic(float at, string name)
    {
        var (sim, _) = FootworkScene.Value;
        var frames = sim.Frames.Where(f => f.Time >= at && f.Time < at + 3.9f).ToList();
        var landings = new List<float>();
        for (var i = 1; i < frames.Count; i++)
        {
            if (frames[i - 1].State == WalkState.Swing && frames[i].State == WalkState.DoubleSupport)
            {
                landings.Add(frames[i].Time);
            }
        }

        var lift = frames.Skip(1).Zip(frames).First(p => p.First.State == WalkState.Swing && p.Second.State != WalkState.Swing).First;
        var stance = 1 - lift.NextSwing;
        var stanceSole = stance == 0 ? lift.LeftSole : lift.RightSole;
        var dcmToStance = Vector2.Distance(lift.Dcm, Flat(stanceSole));
        Console.WriteLine($"{name}への送り足: 両足が着き終わるまで {(landings.Count >= 2 ? landings[1] - at : float.NaN):0.00} 秒、上げた時の捕捉点から残す足の中心まで {dcmToStance:0.000} m");
        Assert.IsTrue(landings.Count >= 2, $"{name}への送り足で両足が着かない");
        Assert.IsTrue(landings[1] - at <= 2f, $"{name}への送り足が遅い: {landings[1] - at:0.00} 秒");
        Assert.IsTrue(dcmToStance > sim.Body.HeelHalf.X, $"{name}への送り足で、捕捉点を残す足の上へ移し終えてから上げた（動的でない）: {dcmToStance:0.000} m");
    }

    /// <summary>
    /// 走り: 既定の走りで、両足が床から離れる相（Flight の状態で両足の荷重が体重の 1% 未満）が 10 回以上ある。倒れるまでの歩ごとに空中の相が挟まる
    /// （跳ぶ相の数 ≥ 片足で着いて蹴った数 − 1）。
    /// </summary>
    [TestMethod]
    public void RunHasAFlightPhaseEveryStride()
    {
        var (seconds, forward) = WalkerScenes.Get("run");
        using var sim = new WalkerSim();
        var weight = sim.Body.Weight;
        sim.Run(seconds, forward);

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
}
