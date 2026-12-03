using System.Numerics;
using MiniRing.Locomotion;

namespace MiniRing.Tests;

/// <summary>
/// 重心と足裏の層の模型（P1、docs/plans/LOCOMOTION_LAYER_PLAN.md §3.1〜3.6）: 線形倒立振子と捕捉点の式、足の置きずれ b（進む向き・左右）、
/// 足裏の点・支えの多角形・押せる範囲の幾何、いまの体の状態の測り。物理を変えない純粋な関数と読むだけの測りなので、速い。
/// </summary>
[TestClass]
[TestCategory("L2")]
public sealed class LocomotionModelTests
{
    private const float G = 9.81f;

    /// <summary>
    /// 線形倒立振子の捕捉点を、4 次のルンゲ・クッタで数値に進める（p 一定。ξ̇ = ω(ξ − p)）。<see cref="Dcm.TouchdownCapture"/> の閉じた式とは独立な計算（式の確かめに使う）。
    /// 重心は ċ = ω(ξ − c) を同じ刻みで積分する。
    /// </summary>
    private static (Vector2 Com, Vector2 Capture) Advance(Vector2 com, Vector2 xi, Vector2 p, float omega, float dt)
    {
        const int sub = 40;
        var h = dt / sub;
        var c = com;
        var x = xi;
        Vector2 Dx(Vector2 v) => omega * (v - p);
        for (var i = 0; i < sub; i++)
        {
            var k1 = Dx(x);
            var k2 = Dx(x + (0.5f * h * k1));
            var k3 = Dx(x + (0.5f * h * k2));
            var k4 = Dx(x + (h * k3));
            var next = x + (h / 6f * (k1 + (2f * k2) + (2f * k3) + k4));
            c += omega * (0.5f * (x + next) - c) * h;
            x = next;
        }

        return (c, x);
    }

    [TestMethod]
    public void Omega_IsTheSquareRootOfGravityOverHeight()
    {
        Assert.AreEqual(MathF.Sqrt(G / 0.9f), Dcm.Omega(0.9f, G), 1e-6f);
        Assert.Throws<ArgumentOutOfRangeException>(() => Dcm.Omega(0f, G));
        Assert.Throws<ArgumentOutOfRangeException>(() => Dcm.Omega(0.9f, -1f));
        // 大きい体（高い重心）ほど ω が小さい（ゆっくり倒れる）。
        Assert.IsLessThan(Dcm.Omega(0.9f, G), Dcm.Omega(1.8f, G));
    }

    [TestMethod]
    public void CmpCommand_MakesTheCaptureErrorDecayAtTheChosenRate()
    {
        var omega = Dcm.Omega(0.9f, G);
        var xi = new Vector2(0.12f, -0.05f);
        var xiRef = new Vector2(0.02f, 0.03f);
        var xiDotRef = new Vector2(0.1f, -0.2f);
        const float k = 6f;
        var p = Dcm.CmpCommand(xi, xiDotRef, xiRef, omega, k);
        // 捕捉点の変化 ξ̇ = ω(ξ − p) が、ξ̇_ref − k(ξ − ξ_ref) に等しい。
        var xiDot = omega * (xi - p);
        var expected = xiDotRef - (k * (xi - xiRef));
        Assert.AreEqual(expected.X, xiDot.X, 1e-4f);
        Assert.AreEqual(expected.Y, xiDot.Y, 1e-4f);
    }

    [TestMethod]
    public void StandingCmp_BringsTheCapturePointBackToTheReferenceAtRateK()
    {
        var omega = Dcm.Omega(0.9f, G);
        var com = new Vector2(0.05f, 0f);
        var vel = new Vector2(0.3f, 0.1f);
        var xiRef = Vector2.Zero;
        var xi = Dcm.Capture(com, vel, omega);
        var initial = (xi - xiRef).Length();
        const float k = 5f;
        const float dt = 0.002f;
        for (var i = 0; i < (int)(0.5f / dt); i++)
        {
            var p = Dcm.CmpCommand(xi, Vector2.Zero, xiRef, omega, k);
            (com, xi) = Advance(com, xi, p, omega, dt);
        }

        // 0.5 秒で e^{−k·0.5} = e^{−2.5} ≈ 0.082 へ（CMP は 2 ms ごとに置き直す: 離散化の分だけ 2% の余裕）。
        Assert.AreEqual(initial * MathF.Exp(-k * 0.5f), (xi - xiRef).Length(), 0.02f * initial);
    }

    [TestMethod]
    public void TouchdownCapture_IsTheExactSolutionOfThePendulum()
    {
        var omega = Dcm.Omega(0.85f, G);
        var xi = new Vector2(0.1f, 0.2f);
        var p = new Vector2(-0.02f, 0.01f);
        var (_, xiNext) = Advance(Vector2.Zero, xi, p, omega, 0.3f);
        var td = Dcm.TouchdownCapture(xi, p, omega, 0.3f);
        Assert.AreEqual(xiNext.X, td.X, 1e-5f);
        Assert.AreEqual(xiNext.Y, td.Y, 1e-5f);
        // p = ξ（捕捉点の真下に CMP）なら、捕捉点は動かない（ξ̇ = 0）。
        var still = Dcm.TouchdownCapture(xi, xi, omega, 1f);
        Assert.AreEqual(xi.X, still.X, 1e-6f);
    }

    [TestMethod]
    public void ForwardOffset_GivesASteadyWalkOfConstantStride()
    {
        var omega = Dcm.Omega(0.9f, G);
        const float stride = 0.4f;
        const float period = 0.45f;
        var b = Dcm.ForwardOffset(stride, omega, period);
        // 足を ξ_td − b に置く歩きを、捕捉点の厳密な解で続ける: 各歩の始めの捕捉点が足 + b になり、足が一定の歩幅で進む。
        var foot = 0f;
        var xi = foot + b; // 最初の歩の始めの捕捉点
        for (var step = 0; step < 6; step++)
        {
            var xiEnd = foot + ((xi - foot) * MathF.Exp(omega * period));
            var nextFoot = xiEnd - b;
            Assert.AreEqual(stride, nextFoot - foot, 1e-4f, $"step {step}: the stride stays constant");
            foot = nextFoot;
            xi = xiEnd;
        }
    }

    [TestMethod]
    public void LateralOffset_GivesAnAlternatingSteadyStepInPlace()
    {
        var omega = Dcm.Omega(0.9f, G);
        const float width = 0.2f; // 足が ±0.1 に交互に並ぶ
        const float period = 0.4f;
        var foot = 0.1f;
        var b = Dcm.LateralOffset(-width, omega, period); // 今の足 +0.1 → 次の足 −0.1: 差 −0.2
        var xi = foot + b;
        for (var step = 0; step < 8; step++)
        {
            var next = -foot;
            var bNow = Dcm.LateralOffset(next - foot, omega, period);
            Assert.AreEqual(bNow, xi - foot, 1e-4f, $"step {step}: the capture point sits b from the stance foot");
            var xiEnd = foot + ((xi - foot) * MathF.Exp(omega * period));
            // 次の足の始めの捕捉点 = 次の足 + 次の b（符号が逆）。
            var bNext = Dcm.LateralOffset(foot - next, omega, period);
            Assert.AreEqual(next + bNext, xiEnd, 1e-4f, $"step {step}: the walk is periodic and alternates");
            foot = next;
            xi = xiEnd;
        }
    }

    [TestMethod]
    public void HorizontalForce_IsMassTimesTheInvertedPendulumAcceleration()
    {
        var omega = Dcm.Omega(0.9f, G);
        var com = new Vector2(0.03f, 0f);
        var cmp = new Vector2(-0.06f, 0f);
        var f = Dcm.HorizontalForce(75f, com, cmp, omega);
        Assert.AreEqual(75f * omega * omega * 0.09f, f.X, 1e-3f);
        // CMP が重心の後ろなら前へ押される（加速）。
        Assert.IsGreaterThan(0f, f.X);
    }

    [TestMethod]
    public void DefaultPeriod_GrowsWithLegLength()
    {
        var small = Dcm.DefaultPeriod(0.6f, G, 0.5f);
        var large = Dcm.DefaultPeriod(1.2f, G, 0.5f);
        Assert.AreEqual(MathF.Sqrt(2f), large / small, 1e-4f);
    }

    [TestMethod]
    public void ConvexHull_DropsInteriorAndCollinearPoints_AndIsCounterClockwise()
    {
        Vector2[] pts = [new(0f, 0f), new(2f, 0f), new(2f, 1f), new(0f, 1f), new(1f, 0.5f), new(1f, 0f), new(0f, 0.5f)];
        var hull = SoleGeometry.ConvexHull(pts);
        Assert.HasCount(4, hull);
        Assert.AreEqual(2f, SoleGeometry.Area(hull), 1e-6f, "counter-clockwise gives a positive area");
        Vector2[] line = [new(0f, 0f), new(1f, 1f), new(2f, 2f)];
        var segment = SoleGeometry.ConvexHull(line);
        Assert.HasCount(2, segment);
        Assert.HasCount(1, SoleGeometry.ConvexHull([new Vector2(1f, 1f), new Vector2(1f, 1f)]));
        // 同じ入力（順序違い）で同じ出力（決定的）。
        var shuffled = SoleGeometry.ConvexHull([pts[3], pts[6], pts[0], pts[2], pts[5], pts[1], pts[4]]);
        CollectionAssert.AreEqual(hull, shuffled);
    }

    [TestMethod]
    public void Inset_ShrinksFromEveryEdge_AndCollapsesWhenTheMarginIsTooLarge()
    {
        Vector2[] square = [new(0f, 0f), new(2f, 0f), new(2f, 2f), new(0f, 2f)];
        var inner = SoleGeometry.Inset(square, 0.5f);
        Assert.AreEqual(1f, SoleGeometry.Area(inner), 1e-5f);
        Assert.AreEqual(1f, SoleGeometry.Centroid(inner).X, 1e-5f);
        var gone = SoleGeometry.Inset(square, 1.2f);
        Assert.AreEqual(1f, gone[0].X, 1e-4f, "too large a margin leaves the middle point");
        Vector2[] segment = [new(0f, 0f), new(1f, 0f)];
        var shorter = SoleGeometry.Inset(segment, 0.2f);
        Assert.AreEqual(0.2f, shorter[0].X, 1e-6f);
        Assert.AreEqual(0.8f, shorter[1].X, 1e-6f);
        Assert.HasCount(1, SoleGeometry.Inset(segment, 0.6f));
    }

    [TestMethod]
    public void NearestInside_ProjectsToThePolygonEdge()
    {
        Vector2[] square = [new(0f, 0f), new(2f, 0f), new(2f, 2f), new(0f, 2f)];
        Assert.AreEqual(new Vector2(1f, 1f), SoleGeometry.NearestInside(new Vector2(1f, 1f), square));
        Assert.AreEqual(new Vector2(2f, 1f), SoleGeometry.NearestInside(new Vector2(3f, 1f), square));
        Assert.AreEqual(new Vector2(2f, 2f), SoleGeometry.NearestInside(new Vector2(3f, 3f), square));
        Vector2[] segment = [new(0f, 0f), new(2f, 0f)];
        Assert.AreEqual(new Vector2(1f, 0f), SoleGeometry.NearestInside(new Vector2(1f, 5f), segment));
        Assert.AreEqual(new Vector2(2f, 0f), SoleGeometry.NearestInside(new Vector2(9f, 1f), segment));
    }

    [TestMethod]
    public void Geometry_ScalesWithTheBody()
    {
        // 寸法を k 倍にすれば、凸包・縮めた範囲・射影も k 倍（体の寸法から出す 1 つの関数）。
        Vector2[] pts = [new(0f, 0f), new(0.3f, 0.02f), new(0.28f, 0.1f), new(0.01f, 0.09f)];
        const float k = 1.7f;
        var scaled = pts.Select(p => p * k).ToArray();
        var hull = SoleGeometry.ConvexHull(pts);
        var hullScaled = SoleGeometry.ConvexHull(scaled);
        Assert.HasCount(hull.Length, hullScaled);
        var inset = SoleGeometry.Inset(hull, 0.01f);
        var insetScaled = SoleGeometry.Inset(hullScaled, 0.01f * k);
        Assert.HasCount(inset.Length, insetScaled);
        for (var i = 0; i < inset.Length; i++)
        {
            Assert.AreEqual(inset[i].X * k, insetScaled[i].X, 1e-5f);
            Assert.AreEqual(inset[i].Y * k, insetScaled[i].Y, 1e-5f);
        }

        var q = new Vector2(0.5f, 0.3f);
        var proj = SoleGeometry.NearestInside(q, hull);
        var projScaled = SoleGeometry.NearestInside(q * k, hullScaled);
        Assert.AreEqual(proj.X * k, projScaled.X, 1e-5f);
        Assert.AreEqual(proj.Y * k, projScaled.Y, 1e-5f);
    }

    [TestMethod]
    public void BottomCorners_AreTheBottomFaceOfTheBox()
    {
        Span<Vector3> corners = stackalloc Vector3[4];
        SoleGeometry.BottomCorners(new Vector3(1f, 2f, 3f), Quaternion.Identity, new Vector3(0.05f, 0.03f, 0.12f), corners);
        foreach (var c in corners)
        {
            Assert.AreEqual(2f - 0.03f, c.Y, 1e-6f);
            Assert.AreEqual(0.05f, MathF.Abs(c.X - 1f), 1e-6f);
            Assert.AreEqual(0.12f, MathF.Abs(c.Z - 3f), 1e-6f);
        }
    }

    /// <summary>尖った足先（四足・六足）の足裏の点は、尖端の柱（<see cref="FootGeometry.ToeHalf"/> の尖った寸法）の底の 4 隅。平らな足の寸法で作ると 7 mm 低い所に点ができ、接地の判定が実際の接触とずれる。</summary>
    [TestMethod]
    public void FootPoints_OfAPointedToe_UseThePillarsBottom()
    {
        var heel = new Vector3(0.03f, 0.05f, 0.027f);
        var toeCenter = new Vector3(0f, 0.0275f, 0f);
        var flat = SoleGeometry.FootPoints(0, 1, new Vector3(0f, 0.11f, 0f), Quaternion.Identity, heel, 2, toeCenter, Quaternion.Identity);
        var pointed = SoleGeometry.FootPoints(0, 1, new Vector3(0f, 0.11f, 0f), Quaternion.Identity, heel, 2, toeCenter, Quaternion.Identity, pointedToe: true);
        var pillar = FootGeometry.ToeHalf(heel, true);
        var flatToe = FootGeometry.ToeHalf(heel);
        foreach (var p in pointed.Where(p => p.Body == 2))
        {
            Assert.AreEqual(toeCenter.Y - pillar.Y, p.Position.Y, 1e-6f);
            Assert.AreEqual(pillar.X, MathF.Abs(p.Position.X), 1e-6f);
            Assert.AreEqual(pillar.Z, MathF.Abs(p.Position.Z), 1e-6f);
        }

        Assert.IsLessThan(pointed.Where(p => p.Body == 2).Min(p => p.Position.Y), flat.Where(p => p.Body == 2).Min(p => p.Position.Y), "平らな足の寸法の底は尖端の柱の底より低い（取り違えると点が床の中にできる）");
        Assert.IsGreaterThan(pillar.Y, flatToe.Y);
    }

    /// <summary>いまの体（構えて静かに立つ）の状態の測り: 質量・重心・足裏の点・着いている点・支えの多角形・押せる範囲・ω・捕捉点。</summary>
    [TestMethod]
    public void Measure_ReadsTheStandingBody()
    {
        using var game = new BoxingGame(FighterTuning.HybridPunch, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        for (var i = 0; i < 240 * 2; i++)
        {
            game.Step(default, 1f / 240f);
        }

        var cpu = game.Cpu;
        var floor = BoxingGame.RingSurfaceHeight;
        var s = LocomotionState.Measure(cpu, floor, LocomotionParameters.Default);
        Assert.AreEqual(cpu.TotalMass, s.Mass, 0.01f * cpu.TotalMass, "the whole body's mass");
        Assert.HasCount(16, s.Points, "8 sole points per foot");
        Assert.IsGreaterThanOrEqualTo(4, s.GroundedCount, "both feet touch the floor");
        Assert.IsGreaterThan(0f, s.FootLoad[0] + s.FootLoad[1], "the soles carry some of the weight");
        Assert.IsGreaterThan(2, s.Support.Length, "two feet make a polygon");
        // 立っているとき、重心の真下は支えの多角形の中（または縁のすぐそば）で、捕捉点は重心のほぼ真下。
        var inside = SoleGeometry.NearestInside(s.ComXZ, s.Support);
        Assert.IsLessThan(0.08f, Vector2.Distance(inside, s.ComXZ), "the centre of mass is over the support");
        Assert.IsLessThan(0.05f, Vector2.Distance(s.Capture, s.ComXZ), "a still body: the capture point is at the centre of mass");
        // 押せる範囲は支えの多角形より小さい（余裕の分）。
        Assert.IsLessThan(SoleGeometry.Area(s.Support), SoleGeometry.Area(s.Pushable) + 1e-9f);
        Assert.IsGreaterThan(0f, s.Omega);
        Assert.IsGreaterThan(0.3f, s.NominalHeight);
        // 床から受けた垂直抗力は、足の体に出る。
        Assert.IsTrue(s.BodyLoad.Keys.All(id => id == cpu.HeelId(0) || id == cpu.HeelId(1) || id == cpu.ToeId(0) || id == cpu.ToeId(1)));
    }
}
