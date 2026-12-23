using System.Numerics;

namespace MiniRing.Tests;

/// <summary>
/// 結合した位相振動子の足の運び（<see cref="CpgGait"/>）の性質。物理ワールドは使わず、体は「行きたい速さのとおりに動く」点で足す
/// （足の置き方だけの性質を、体の力学と切り離して見る）。
/// </summary>
[TestClass]
public sealed class CpgGaitTests
{
    private const float Dt = 1f / 240f;
    private const float LegLength = 0.45f;
    private const float Omega = 4.4f;

    /// <summary>前から対ごとに（右・左）。前後の間隔 <paramref name="spacing"/>、左右 ±0.4 m（<c>Fighter</c> の脚の並びと同じ）。</summary>
    private static Vector2[] Homes(int pairs, float spacing = 0.3f)
    {
        var home = new List<Vector2>();
        for (var p = 0; p < pairs; p++)
        {
            var z = ((pairs - 1) * 0.5f * spacing) - (p * spacing);
            home.Add(new Vector2(0.4f, z));
            home.Add(new Vector2(-0.4f, z));
        }

        return [.. home];
    }

    private sealed class Walker(CpgGait gait)
    {
        public CpgGait Gait { get; } = gait;
        public Vector2 Body { get; set; }
        public float Yaw { get; set; }
        public Vector2 Velocity { get; private set; }

        public void Step(Vector2 intent, float dt = Dt)
        {
            Velocity = intent;
            Body += intent * dt;
            Gait.Update(new CpgInput(Yaw, Body, Velocity, intent, Omega, LegLength), dt);
        }
    }

    private static Walker NewWalker(int pairs, CpgGaitKind kind, float coupling = 6f)
    {
        var home = Homes(pairs);
        var gait = new CpgGait(new CpgGaitTuning { Kind = kind, Coupling = coupling }, home);
        var walker = new Walker(gait);
        gait.Reset(home);
        return walker;
    }

    [TestMethod]
    [DataRow(3)]
    [DataRow(4)]
    public void Alternating_NeighboursOnASideAndThePairMatesAreHalfACycleApart(int pairs)
    {
        var home = Homes(pairs);
        var offsets = CpgGait.PhaseOffsets(CpgGaitKind.Alternating, home);
        for (var p = 0; p < pairs; p++)
        {
            Assert.AreEqual(0.5f, MathF.Abs(offsets[2 * p] - offsets[(2 * p) + 1]), 1e-4f, "左右の対は半周期ずれる");
            if (p > 0)
            {
                Assert.AreEqual(0.5f, MathF.Abs(offsets[2 * p] - offsets[2 * (p - 1)]), 1e-4f, "同じ側の隣は半周期ずれる");
            }
        }
    }

    [TestMethod]
    [DataRow(3)]
    [DataRow(4)]
    public void Wave_LiftsEachSideFromTheRearToTheFront(int pairs)
    {
        var walker = NewWalker(pairs, CpgGaitKind.Wave);
        var starts = Enumerable.Range(0, pairs * 2).Select(_ => new List<float>()).ToArray();
        var was = new bool[pairs * 2];
        for (var i = 0; i < 240 * 6; i++)
        {
            walker.Step(new Vector2(0f, 0.5f));
            for (var l = 0; l < starts.Length; l++)
            {
                var now = walker.Gait.IsSwinging(l);
                if (now && !was[l])
                {
                    starts[l].Add(i * Dt);
                }

                was[l] = now;
            }
        }

        // 同じ側で隣り合う脚は、後ろの脚が前の脚より 1 / (2 × 対の数) 周期だけ先に宙へ出る（後ろから前へ波が走る）。
        var cycle = new CpgGaitTuning().CycleSeconds;
        for (var side = 0; side < 2; side++)
        {
            for (var p = 1; p < pairs; p++)
            {
                var rear = starts[(2 * p) + side];
                var front = starts[(2 * (p - 1)) + side];
                var gaps = rear.Skip(1).Where(t => front.Any(f => f > t - 1e-4f)).Select(t => front.First(f => f > t - 1e-4f) - t).ToArray();
                Assert.IsNotEmpty(gaps);
                foreach (var gap in gaps)
                {
                    Assert.AreEqual(cycle / (2f * pairs), gap, 2f * Dt, $"side {side} pair {p}");
                }
            }
        }
    }

    [TestMethod]
    [DataRow(3, CpgGaitKind.Alternating)]
    [DataRow(3, CpgGaitKind.Wave)]
    [DataRow(4, CpgGaitKind.Alternating)]
    [DataRow(4, CpgGaitKind.Wave)]
    public void CouplingPullsScatteredPhasesIntoTheGaitTable(int pairs, CpgGaitKind kind)
    {
        var rng = new Random(7);
        var scattered = Enumerable.Range(0, pairs * 2).Select(_ => (float)rng.NextDouble()).ToArray();
        var coupled = NewWalker(pairs, kind);
        coupled.Gait.SetPhases(scattered);
        var uncoupled = NewWalker(pairs, kind, coupling: 0f);
        uncoupled.Gait.SetPhases(scattered);
        var before = coupled.Gait.SyncOrder;
        for (var i = 0; i < 240 * 2; i++)
        {
            coupled.Step(new Vector2(0f, 0.5f));
            uncoupled.Step(new Vector2(0f, 0.5f));
        }

        // 結合なしの振動子は同じ速さで回るだけなので、最初のばらつきがそのまま残る。結合があれば表の位相差に揃う。
        Console.WriteLine($"{pairs} pairs {kind}: before {before:0.00} coupled {coupled.Gait.SyncOrder:0.00} uncoupled {uncoupled.Gait.SyncOrder:0.00}");
        Assert.IsGreaterThan(0.97f, coupled.Gait.SyncOrder);
        Assert.AreEqual(before, uncoupled.Gait.SyncOrder, 0.02f);
    }

    [TestMethod]
    [DataRow(3, CpgGaitKind.Alternating, 3)]
    [DataRow(3, CpgGaitKind.Wave, 2)]
    [DataRow(4, CpgGaitKind.Alternating, 4)]
    [DataRow(4, CpgGaitKind.Wave, 2)]
    public void SwingingLegsStayFewEnoughForTheRestToCarryTheBody(int pairs, CpgGaitKind kind, int allowedSwinging)
    {
        var walker = NewWalker(pairs, kind);
        var swingSteps = new int[pairs * 2];
        var steps = (int)MathF.Round(5f * new CpgGaitTuning().CycleSeconds / Dt); // 周期の整数倍で数える
        var most = 0;
        for (var i = 0; i < steps; i++)
        {
            walker.Step(new Vector2(0.3f, 0.4f));
            var swinging = 0;
            for (var l = 0; l < swingSteps.Length; l++)
            {
                if (walker.Gait.IsSwinging(l))
                {
                    swingSteps[l]++;
                    swinging++;
                }
            }

            most = Math.Max(most, swinging);
        }

        Assert.IsLessThanOrEqualTo(allowedSwinging, most);
        // 宙にいる時間の割合は、宙に出す周期の割合どおり（足が着いている間と宙にいる間の割合は脚ごとに同じ）。
        foreach (var count in swingSteps)
        {
            Assert.AreEqual(walker.Gait.SwingFraction, count / (float)steps, 0.03f);
        }
    }

    [TestMethod]
    public void PlantedFeetStayWhereTheyLandWhileTheBodyMovesOver()
    {
        var walker = NewWalker(3, CpgGaitKind.Alternating);
        var intent = new Vector2(0.5f, 0.2f);
        var last = new Vector2?[6];
        var slid = 0f;
        for (var i = 0; i < 240 * 4; i++)
        {
            walker.Step(intent);
            for (var l = 0; l < 6; l++)
            {
                var pose = walker.Gait.Pose(l);
                var foot = new Vector2(pose.Ball.X, pose.Ball.Z);
                if (!pose.Swinging && last[l] is { } before)
                {
                    slid = MathF.Max(slid, Vector2.Distance(foot, before));
                }

                last[l] = pose.Swinging ? null : foot;
            }
        }

        Assert.AreEqual(0f, slid, 1e-5f, "着地中の足は動かない（体が足に付いていく）");
        Assert.IsGreaterThan(20, walker.Gait.Steps);
    }

    [TestMethod]
    public void LandingStaysWithinReachOfTheHip()
    {
        var walker = NewWalker(3, CpgGaitKind.Alternating);
        var tuning = new CpgGaitTuning();
        var worst = 0f;
        var last = new Vector2?[6];
        for (var i = 0; i < 240 * 4; i++)
        {
            // 大きすぎる速さ・押された体（捕捉点が遠い）でも、足は脚が届く所へ置く。
            walker.Step(new Vector2(0f, 3f));
            for (var l = 0; l < 6; l++)
            {
                // 着いた歩で見る: 宙にいる間の着地点は、着く時の股の位置（体が進んだ先）を先読みしている。
                var landing = walker.Gait.Landing(l);
                if (landing is null && last[l] is { } landed)
                {
                    worst = MathF.Max(worst, Vector2.Distance(landed, walker.Gait.HomeOf(l, walker.Body, walker.Yaw)));
                }

                last[l] = landing;
            }
        }

        Assert.IsLessThanOrEqualTo((tuning.MaxShiftFraction * LegLength) + 0.02f, worst);
        Assert.IsGreaterThan(0.5f * tuning.MaxShiftFraction * LegLength, worst, "速すぎる指令では、置ける最も遠い所まで出す");
    }

    [TestMethod]
    public void WithoutACommandItStopsAndHoldsEveryLegOnTheGround()
    {
        var walker = NewWalker(3, CpgGaitKind.Alternating);
        for (var i = 0; i < 240 * 3; i++)
        {
            walker.Step(new Vector2(0f, 0.5f));
        }

        // 歩く指令が止まる: 宙の足は着地まで運び、その後は止まる（足が股の下から外れていなければ置き直しもしない）。
        for (var i = 0; i < 240 * 3; i++)
        {
            walker.Step(Vector2.Zero);
        }

        Assert.IsFalse(walker.Gait.Active, "止まる");
        for (var l = 0; l < 6; l++)
        {
            Assert.IsFalse(walker.Gait.IsSwinging(l));
        }

        var held = Enumerable.Range(0, 6).Select(l => walker.Gait.Pose(l).Ball).ToArray();
        for (var i = 0; i < 240; i++)
        {
            walker.Step(Vector2.Zero);
        }

        for (var l = 0; l < 6; l++)
        {
            Assert.AreEqual(held[l], walker.Gait.Pose(l).Ball, "止まっている間、足は動かない");
        }
    }

    [TestMethod]
    public void WhenTheBodyHasMovedAwayItReplantsTheFeetUnderIt()
    {
        var walker = NewWalker(3, CpgGaitKind.Alternating);
        walker.Step(Vector2.Zero);
        Assert.IsFalse(walker.Gait.Active);
        // 体が運ばれた（押された・投げられた）: 足が股の下から外れたので、指令が無くても踏み直す。
        walker.Body += new Vector2(0f, 0.4f);
        var stepsBefore = walker.Gait.Steps;
        for (var i = 0; i < 240 * 4; i++)
        {
            walker.Step(Vector2.Zero);
        }

        Assert.IsGreaterThanOrEqualTo(6, walker.Gait.Steps - stepsBefore, "6 本とも踏み直す");
        Assert.IsFalse(walker.Gait.Active, "踏み直したら止まる");
        for (var l = 0; l < 6; l++)
        {
            var pose = walker.Gait.Pose(l);
            Assert.IsLessThan(0.1f * LegLength, Vector2.Distance(new Vector2(pose.Ball.X, pose.Ball.Z), walker.Gait.HomeOf(l, walker.Body, walker.Yaw)));
        }
    }

    [TestMethod]
    public void ALegThatCannotStepStaysPlantedAndTheOthersKeepWalking()
    {
        var walker = NewWalker(3, CpgGaitKind.Alternating);
        walker.Gait.SetAvailable(2, false);
        var swung = new bool[6];
        for (var i = 0; i < 240 * 4; i++)
        {
            walker.Step(new Vector2(0f, 0.5f));
            for (var l = 0; l < 6; l++)
            {
                swung[l] |= walker.Gait.IsSwinging(l);
            }
        }

        Assert.IsFalse(swung[2], "使えない脚は宙に出ない");
        Assert.AreEqual(5, swung.Count(s => s), "残りは歩く");
        Assert.IsGreaterThan(0.95f, walker.Gait.SyncOrder, "残りの脚は表のとおり");
    }

    [TestMethod]
    public void SameInputGivesTheSameFootsteps()
    {
        float[] Run()
        {
            var walker = NewWalker(4, CpgGaitKind.Wave);
            var trace = new List<float>();
            for (var i = 0; i < 240 * 3; i++)
            {
                walker.Step(new Vector2(MathF.Sin(i * 0.01f), 0.5f));
                trace.AddRange(Enumerable.Range(0, 8).Select(l => walker.Gait.Pose(l).Ball.X + walker.Gait.Pose(l).Ball.Y));
            }

            return [.. trace];
        }

        CollectionAssert.AreEqual(Run(), Run());
    }

    [TestMethod]
    public void RejectsAnOddOrEmptyLegList()
    {
        Assert.Throws<ArgumentException>(() => new CpgGait(new CpgGaitTuning(), [Vector2.Zero, Vector2.UnitX, Vector2.UnitY]));
        Assert.Throws<ArgumentException>(() => new CpgGait(new CpgGaitTuning(), []));
    }
}
