using System.Diagnostics;
using System.Numerics;
using MiniRing.Locomotion;

namespace MiniRing.Tests;

/// <summary>
/// 床反力の配り（<see cref="WrenchDistribution"/>）と、その解き方（<see cref="NonNegativeLeastSquares"/>）の性質:
/// 解ける目標は出る・床を引かない・摩擦の錐を守る・解けない目標では最も近い答え・関節の上限を守る・同じ入力で同じビット・寸法の相似・速さ。
/// </summary>
[TestClass]
[TestCategory("L2")]
public sealed class WrenchDistributionTests
{
    private const float Weight = 700f;
    private const float Length = 0.25f;
    private const float Mu = 0.6f;

    public TestContext TestContext { get; set; } = null!;

    // ---- NNLS ----

    [TestMethod]
    public void Nnls_UnconstrainedOptimumIsPositive_ReturnsTheLeastSquaresSolution()
    {
        // A = [[1,0],[0,1],[1,1]], b = [1,2,3.5] の最小二乗は x = (1.1666.., 2.1666..) で正。
        double[] a = [1, 0, 0, 1, 1, 1];
        double[] b = [1, 2, 3.5];
        var x = NonNegativeLeastSquares.Solve(a, b, 3, 2);

        Assert.AreEqual(7.0 / 6.0, x[0], 1e-12);
        Assert.AreEqual(13.0 / 6.0, x[1], 1e-12);
    }

    [TestMethod]
    public void Nnls_NegativeOptimum_ClampsTheVariableToZero()
    {
        // 最小化は x = (2, -1) だが x1 ≥ 0 の下では x1 = 0、x0 = 2。
        double[] a = [1, 0, 0, 1];
        double[] b = [2, -1];
        var x = NonNegativeLeastSquares.Solve(a, b, 2, 2);

        Assert.AreEqual(2.0, x[0], 1e-12);
        Assert.AreEqual(0.0, x[1], 0.0);
    }

    [TestMethod]
    public void Nnls_DependentColumns_StaysFiniteAndNonNegative()
    {
        // 2 列が同じ: 解は一意でないが、残差は最小（x0 + x1 = 2）で x ≥ 0。
        double[] a = [1, 1, 1, 1];
        double[] b = [2, 2];
        var x = NonNegativeLeastSquares.Solve(a, b, 2, 2);

        Assert.IsGreaterThanOrEqualTo(0.0, x[0]);
        Assert.IsGreaterThanOrEqualTo(0.0, x[1]);
        Assert.AreEqual(2.0, x[0] + x[1], 1e-9);
    }

    [TestMethod]
    public void Nnls_RandomSmallProblems_MatchesBruteForceOverAllPassiveSets()
    {
        var rng = new Random(12345);
        for (var trial = 0; trial < 200; trial++)
        {
            var n = 2 + rng.Next(4);
            var m = n + rng.Next(4);
            var a = new double[m * n];
            var b = new double[m];
            for (var i = 0; i < a.Length; i++)
            {
                a[i] = (rng.NextDouble() * 2) - 1;
            }

            for (var i = 0; i < m; i++)
            {
                b[i] = (rng.NextDouble() * 4) - 2;
            }

            var x = NonNegativeLeastSquares.Solve(a, b, m, n);
            var (bruteX, bruteCost) = BruteForce(a, b, m, n);
            var cost = Cost(a, b, m, n, x);

            foreach (var v in x)
            {
                Assert.IsGreaterThanOrEqualTo(0.0, v);
            }

            Assert.AreEqual(bruteCost, cost, 1e-9 * (1 + bruteCost), $"trial {trial}: cost");
            for (var j = 0; j < n; j++)
            {
                Assert.AreEqual(bruteX[j], x[j], 1e-6, $"trial {trial}: x[{j}]");
            }
        }
    }

    [TestMethod]
    public void Nnls_ThirtyTwoVariables_SatisfiesTheOptimalityConditionsAndTerminates()
    {
        // 床反力の配りと同じ形（行が少なく列が多い、小さな正則化つき）。KKT: x ≥ 0、x > 0 の変数の勾配は 0、x = 0 の変数の勾配は 0 以下。
        var rng = new Random(12345);
        const int N = 32;
        const int M = 8;
        for (var trial = 0; trial < 20; trial++)
        {
            var a = new double[(M + N) * N];
            var b = new double[M + N];
            for (var r = 0; r < M; r++)
            {
                for (var j = 0; j < N; j++)
                {
                    a[(r * N) + j] = (rng.NextDouble() * 2) - 1;
                }

                b[r] = (rng.NextDouble() * 4) - 1;
            }

            for (var j = 0; j < N; j++)
            {
                a[((M + j) * N) + j] = 1e-4; // √ε の行（ε = 1e-8）
            }

            var ws = new NonNegativeLeastSquares.Workspace(N);
            var x = new double[N];
            var outcome = NonNegativeLeastSquares.Solve(a, b, M + N, N, x, ws);

            Assert.IsTrue(outcome.Converged, $"trial {trial}");
            Assert.IsLessThanOrEqualTo(NonNegativeLeastSquares.IterationFactor * N, outcome.Iterations);
            for (var j = 0; j < N; j++)
            {
                var grad = 0.0;
                for (var r = 0; r < M + N; r++)
                {
                    var res = b[r];
                    for (var k = 0; k < N; k++)
                    {
                        res -= a[(r * N) + k] * x[k];
                    }

                    grad += a[(r * N) + j] * res;
                }

                Assert.IsGreaterThanOrEqualTo(0.0, x[j]);
                Assert.IsLessThanOrEqualTo(1e-7, grad, $"trial {trial} var {j}: gradient {grad}");
                if (x[j] > 0.0)
                {
                    Assert.IsGreaterThanOrEqualTo(-1e-7, grad, $"trial {trial} var {j}: positive variable with gradient {grad}");
                }
            }
        }
    }

    /// <summary>
    /// 受動集合の推定から始めても、空から始めたのと同じ最適値・同じ合力に着く（床反力の問題は行が少なく列が多く、正則化 ε の効く向きは平らなので、
    /// 変数ごとの値は許容（勾配 1e-11）の範囲でわずかに違ってよい。合わせるのは目的の値と A x）。
    /// 少しずらした問題を前の解の受動集合から始めると反復が減る。でたらめな推定（実行可能でない集合）は捨てて、同じ値に着く。
    /// </summary>
    [TestMethod]
    public void Nnls_WarmStart_ReachesTheSameSolutionWithFewerIterations_AndDropsABadHint()
    {
        const int N = 32;
        const int M = 6;
        var rng = new Random(2468);
        var a = new double[M * N];
        for (var i = 0; i < a.Length; i++)
        {
            a[i] = (rng.NextDouble() * 2) - 1;
        }

        var b = new double[M];
        for (var r = 0; r < M; r++)
        {
            b[r] = (rng.NextDouble() * 4) - 1;
        }

        double[] Normal(double[] rhs, out double[] atb)
        {
            var ata = new double[N * N];
            atb = new double[N];
            for (var i = 0; i < N; i++)
            {
                for (var j = 0; j < N; j++)
                {
                    var sum = i == j ? 1e-8 : 0.0;
                    for (var r = 0; r < M; r++)
                    {
                        sum += a[(r * N) + i] * a[(r * N) + j];
                    }

                    ata[(i * N) + j] = sum;
                }

                for (var r = 0; r < M; r++)
                {
                    atb[i] += a[(r * N) + i] * rhs[r];
                }
            }

            return ata;
        }

        double Objective(double[] x, double[] rhs, out double[] ax)
        {
            ax = new double[M];
            var sum = 0.0;
            for (var r = 0; r < M; r++)
            {
                for (var j = 0; j < N; j++)
                {
                    ax[r] += a[(r * N) + j] * x[j];
                }

                sum += (ax[r] - rhs[r]) * (ax[r] - rhs[r]);
            }

            foreach (var v in x)
            {
                sum += 1e-8 * v * v;
            }

            return sum;
        }

        var ws = new NonNegativeLeastSquares.Workspace(N);
        var ata0 = Normal(b, out var atb0);
        var x0 = new double[N];
        var first = NonNegativeLeastSquares.SolveNormal(ata0, atb0, N, x0, ws);
        var hint = new int[N];
        var hintCount = NonNegativeLeastSquares.CopyPassiveSet(ws, N, hint);
        Assert.IsGreaterThan(0, hintCount);

        // 少しずらした問題（毎歩ほぼ同じ配りを解く場面）。
        var b1 = new double[M];
        for (var r = 0; r < M; r++)
        {
            b1[r] = b[r] * (1.0 + (0.01 * (r + 1)));
        }

        var ata1 = Normal(b1, out var atb1);
        var cold = new double[N];
        var coldOutcome = NonNegativeLeastSquares.SolveNormal(ata1, atb1, N, cold, new NonNegativeLeastSquares.Workspace(N));
        var warm = new double[N];
        var warmOutcome = NonNegativeLeastSquares.SolveNormal(ata1, atb1, N, warm, new NonNegativeLeastSquares.Workspace(N), hint.AsSpan(0, hintCount));
        Assert.IsTrue(warmOutcome.Converged);
        Assert.IsLessThan(coldOutcome.Iterations, warmOutcome.Iterations, $"cold {coldOutcome.Iterations}, warm {warmOutcome.Iterations}, first {first.Iterations}");
        var coldValue = Objective(cold, b1, out var coldAx);
        var warmValue = Objective(warm, b1, out var warmAx);
        Assert.AreEqual(coldValue, warmValue, 1e-9);
        for (var r = 0; r < M; r++)
        {
            Assert.AreEqual(coldAx[r], warmAx[r], 1e-5, $"row {r}");
        }

        // 実行可能でない推定（全部の変数）は捨てられて、空から解いたのと同じになる。
        var all = Enumerable.Range(0, N).ToArray();
        var bad = new double[N];
        var badOutcome = NonNegativeLeastSquares.SolveNormal(ata1, atb1, N, bad, new NonNegativeLeastSquares.Workspace(N), all);
        Assert.IsTrue(badOutcome.Converged);
        for (var j = 0; j < N; j++)
        {
            Assert.AreEqual(cold[j], bad[j], 0.0, $"variable {j} (bad hint: same path as cold)");
        }
    }

    [TestMethod]
    public void Nnls_ZeroRightHandSide_ReturnsZeroWithoutIterating()
    {
        var ws = new NonNegativeLeastSquares.Workspace(2);
        var x = new double[2];
        var outcome = NonNegativeLeastSquares.Solve([1, 0, 0, 1], [0, 0], 2, 2, x, ws);

        Assert.AreEqual(0, outcome.Iterations);
        Assert.IsTrue(outcome.Converged);
        Assert.AreEqual(0.0, x[0]);
        Assert.AreEqual(0.0, x[1]);
    }

    [TestMethod]
    public void Nnls_NonFiniteInput_Throws()
    {
        Assert.ThrowsExactly<ArgumentException>(() => NonNegativeLeastSquares.Solve([1, double.NaN], [1], 1, 2));
    }

    // ---- 床反力の配り ----

    [TestMethod]
    public void Distribute_WeightAtTheCentroid_IsReproducedWithinTheFrictionCones()
    {
        var points = Sole(0f, 0f, 0.15f, 0.1f);
        var about = new Vector3(0f, 0.9f, 0f);
        var target = new Wrench(new Vector3(0f, Weight, 0f), Vector3.Zero);
        var r = Distributor().Solve(points, about, target);

        TestContext.WriteLine($"achieved F={r.Achieved.Force} M={r.Achieved.Torque} residual F={r.Residual.Force}");
        Assert.AreEqual(Weight, r.Achieved.Force.Y, Weight * 1e-6f);
        Assert.IsLessThan(Weight * 1e-6f, r.Residual.Force.Length());
        Assert.IsLessThan(Weight * Length * 1e-6f, r.Residual.Torque.Length());
        AssertCones(points, r.Forces);
        var sumY = r.Forces.Sum(f => f.Y);
        Assert.AreEqual(Weight, sumY, Weight * 1e-6f);
    }

    [TestMethod]
    public void Distribute_HorizontalForceWithinFriction_IsReproducedWhenThePointsAreWide()
    {
        // 2 つの足（x = ±0.4）。0.3W の水平力を重心の高さ 0.9 m へ掛けると CoP は x = −0.27 m に要る（足の間の中）。
        var points = TwoFeet(0.4f);
        var about = new Vector3(0f, 0.9f, 0f);
        var target = new Wrench(new Vector3(0.3f * Weight, Weight, 0f), Vector3.Zero);
        var r = Distributor().Solve(points, about, target);

        TestContext.WriteLine($"achieved F={r.Achieved.Force} M={r.Achieved.Torque} residual F={r.Residual.Force} M={r.Residual.Torque}");
        Assert.IsLessThan(Weight * 1e-5f, r.Residual.Force.Length());
        Assert.IsLessThan(Weight * Length * 1e-5f, r.Residual.Torque.Length());
        AssertCones(points, r.Forces);
    }

    [TestMethod]
    public void Distribute_HorizontalForceBeyondFriction_IsCappedByMuTimesVertical()
    {
        // モーメントの基準を床の高さに置いて、水平方向の不足だけを見る。0.9W は μ = 0.6 を超える。
        var points = Sole(0f, 0f, 0.15f, 0.1f);
        var about = Vector3.Zero;
        var target = new Wrench(new Vector3(0.9f * Weight, Weight, 0f), Vector3.Zero);
        var r = Distributor().Solve(points, about, target);

        var horizontal = MathF.Abs(r.Achieved.Force.X);
        var vertical = r.Achieved.Force.Y;
        TestContext.WriteLine($"achieved Fx={r.Achieved.Force.X:0.0} Fy={vertical:0.0} residual Fx={r.Residual.Force.X:0.0} Fy={r.Residual.Force.Y:0.0}");
        Assert.IsLessThanOrEqualTo((Mu * vertical) + (Weight * 1e-4f), horizontal);
        Assert.AreEqual(Mu * vertical, horizontal, Weight * 1e-3f);
        Assert.IsGreaterThan(0.1f * Weight, r.Residual.Force.X);
        AssertCones(points, r.Forces);
    }

    [TestMethod]
    public void Distribute_CopOutsideTheHull_PutsTheCopOnTheHullEdgeWithoutPullingTheFloor()
    {
        var points = Sole(0f, 0f, 0.1f, 0.05f);
        var about = new Vector3(0f, 0.9f, 0f);

        // 力を CoP x = 0.5 m（足の端 0.1 m の外）に掛けたときのモーメント: M_z = 0.5 W。
        var target = new Wrench(new Vector3(0f, Weight, 0f), new Vector3(0f, 0f, 0.5f * Weight));
        var r = Distributor().Solve(points, about, target);

        var sumY = r.Forces.Sum(f => f.Y);
        var cop = r.Forces.Select((f, i) => points[i].Position.X * f.Y).Sum() / sumY;
        TestContext.WriteLine($"CoP x = {cop:0.0000} (hull edge 0.1), Fy = {sumY:0.0}");
        Assert.AreEqual(0.1f, cop, 1e-3f);
        foreach (var f in r.Forces)
        {
            Assert.IsGreaterThanOrEqualTo(-1e-3f, f.Y);
        }

        Assert.IsGreaterThan(0.1f * Weight * Length, r.Residual.Torque.Length());
        AssertCones(points, r.Forces);
    }

    [TestMethod]
    public void Distribute_TargetPullingTheFloor_ReturnsFiniteNonNegativeNormalForces()
    {
        var points = Sole(0f, 0f, 0.15f, 0.1f);
        var target = new Wrench(new Vector3(0f, -Weight, 0f), Vector3.Zero);
        var r = Distributor().Solve(points, new Vector3(0f, 0.9f, 0f), target);

        foreach (var f in r.Forces)
        {
            Assert.IsTrue(float.IsFinite(f.X) && float.IsFinite(f.Y) && float.IsFinite(f.Z));
            Assert.IsGreaterThanOrEqualTo(-1e-3f, f.Y);
        }

        Assert.IsGreaterThan(0.9f * Weight, r.Residual.Force.Y * -1f);
    }

    [TestMethod]
    public void Distribute_PointsInALine_StillReturnsTheClosestAnswer()
    {
        // 点が x 軸上の 1 直線: 体重は支えられるが、ロール方向のモーメントは出せない。
        Span<ContactPoint> points =
        [
            new(new Vector3(-0.1f, 0f, 0f), Vector3.UnitY, Mu),
            new(new Vector3(0.1f, 0f, 0f), Vector3.UnitY, Mu),
        ];
        var target = new Wrench(new Vector3(0f, Weight, 0f), new Vector3(1f, 0f, 20f));
        var r = Distributor().Solve(points, new Vector3(0f, 0.9f, 0f), target);

        Assert.AreEqual(Weight, r.Achieved.Force.Y, Weight * 1e-3f);
        Assert.IsTrue(float.IsFinite(r.Residual.Torque.X));
        foreach (var f in r.Forces)
        {
            Assert.IsGreaterThanOrEqualTo(-1e-3f, f.Y);
        }
    }

    [TestMethod]
    public void Distribute_NoContactPoints_ResidualEqualsTheTarget()
    {
        var target = new Wrench(new Vector3(1f, 2f, 3f), new Vector3(4f, 5f, 6f));
        var r = Distributor().Solve(ReadOnlySpan<ContactPoint>.Empty, Vector3.Zero, target);

        Assert.AreEqual(target, r.Residual);
        Assert.AreEqual(0, r.Forces.Length);
    }

    [TestMethod]
    public void Distribute_VerticalTorqueWithinFrictionCapacity_IsProduced()
    {
        var points = Sole(0f, 0f, 0.15f, 0.1f);
        var about = new Vector3(0f, 0.9f, 0f);
        var yaw = 0.04f * Weight; // 摩擦の最大 ≈ 0.6 · W · 0.18 = 0.1 W の 4 割
        var target = new Wrench(new Vector3(0f, Weight, 0f), new Vector3(0f, yaw, 0f));
        var r = Distributor().Solve(points, about, target);

        TestContext.WriteLine($"yaw target {yaw:0.00} achieved {r.Achieved.Torque.Y:0.00}, F={r.Achieved.Force}");
        Assert.AreEqual(yaw, r.Achieved.Torque.Y, yaw * 1e-4f);
        Assert.AreEqual(Weight, r.Achieved.Force.Y, Weight * 1e-4f);
        Assert.IsLessThan(Weight * 1e-4f, MathF.Abs(r.Achieved.Force.X) + MathF.Abs(r.Achieved.Force.Z));
        AssertCones(points, r.Forces);
    }

    [TestMethod]
    public void Distribute_JointLimitTheUnconstrainedSolutionViolates_EndsAtTheLimitAndReportsSaturation()
    {
        var points = Sole(0f, 0f, 0.1f, 0.05f);
        var about = new Vector3(0f, 0.9f, 0f);

        // CoP を x = 0.05 m に置く目標。x = 0 の関節（軸 z）のトルクは 0.05 W = 35 N·m。上限は 20 N·m。
        var target = new Wrench(new Vector3(0f, Weight, 0f), new Vector3(0f, 0f, 0.05f * Weight));
        JointLimit[] limits = [new(new Vector3(0f, 0.1f, 0f), Vector3.UnitZ, 20f, 0f)];
        var free = Distributor().Solve(points, about, target);
        var r = Distributor().Solve(points, about, target, limits);

        var freeTau = TauAbout(points, free.Forces, limits[0]);
        var tau = TauAbout(points, r.Forces, limits[0]);
        TestContext.WriteLine($"free tau {freeTau:0.00}, limited tau {tau:0.00} (max 20), passes {r.Summary.OuterPasses}, Fy {r.Achieved.Force.Y:0.0}, reported tau {r.JointTorques[0]:0.00}");
        Assert.IsGreaterThan(20f * 1.5f, MathF.Abs(freeTau));
        Assert.IsLessThanOrEqualTo(20f * (1f + 1e-3f), MathF.Abs(tau));
        Assert.AreEqual(tau, r.JointTorques[0], 1e-2f);
        Assert.IsTrue(r.Saturated[0]);
        Assert.AreEqual(1, r.Summary.SaturatedCount);
        Assert.IsTrue(r.Summary.LimitsSatisfied);
        Assert.IsGreaterThan(1, r.Summary.OuterPasses);
        Assert.IsGreaterThan(0f, r.Residual.Torque.Length());
        AssertCones(points, r.Forces);
    }

    [TestMethod]
    public void Distribute_JointLimitWithBias_CountsTheBiasInTheTorque()
    {
        var points = Sole(0f, 0f, 0.1f, 0.05f);
        var about = new Vector3(0f, 0.9f, 0f);
        var target = new Wrench(new Vector3(0f, Weight, 0f), new Vector3(0f, 0f, 0.05f * Weight));

        // 床の力のトルクは +35 N·m、Bias −30 を足すと合計 +5 で上限 20 の内側 → 何も変わらない。
        JointLimit[] inside = [new(new Vector3(0f, 0.1f, 0f), Vector3.UnitZ, 20f, -30f)];
        var free = Distributor().Solve(points, about, target);
        var r = Distributor().Solve(points, about, target, inside);
        Assert.IsFalse(r.Saturated[0]);
        AssertBitIdentical(free.Forces, r.Forces);

        // Bias +10 だと合計 +45 で超える。
        JointLimit[] outside = [new(new Vector3(0f, 0.1f, 0f), Vector3.UnitZ, 20f, 10f)];
        var r2 = Distributor().Solve(points, about, target, outside);
        Assert.IsTrue(r2.Saturated[0]);
        Assert.IsLessThanOrEqualTo(20f * (1f + 1e-3f), MathF.Abs(r2.JointTorques[0]));
    }

    [TestMethod]
    public void Distribute_JointLimitNotViolated_ChangesNothing()
    {
        var points = TwoFeet(0.4f);
        var about = new Vector3(0f, 0.9f, 0f);
        var target = new Wrench(new Vector3(0.1f * Weight, Weight, 0f), Vector3.Zero);
        JointLimit[] loose = [new(new Vector3(0.2f, 0.5f, 0f), Vector3.UnitZ, 1e5f, 0f), new(new Vector3(-0.2f, 0.5f, 0f), Vector3.UnitX, 1e5f, 3f)];
        var free = Distributor().Solve(points, about, target);
        var r = Distributor().Solve(points, about, target, loose);

        Assert.AreEqual(1, r.Summary.OuterPasses);
        Assert.AreEqual(0, r.Summary.SaturatedCount);
        AssertBitIdentical(free.Forces, r.Forces);
        Assert.AreEqual(free.Residual, r.Residual);
    }

    [TestMethod]
    public void Distribute_SameInputTwice_IsBitIdentical_AlsoAcrossInstances()
    {
        var points = TwoFeet(0.3f);
        var about = new Vector3(0.02f, 0.95f, -0.01f);
        var target = new Wrench(new Vector3(120f, Weight, -40f), new Vector3(15f, 9f, -22f));
        JointLimit[] limits = [new(new Vector3(0.1f, 0.4f, 0f), Vector3.UnitZ, 30f, 5f), new(new Vector3(-0.1f, 0.4f, 0f), Vector3.UnitX, 25f, -4f)];

        var d = Distributor();
        var a = d.Solve(points, about, target, limits);
        _ = d.Solve(TwoFeet(0.5f), about, target); // 違う大きさの問題を挟んでも、作業領域の中身が結果に残らない
        var b = d.Solve(points, about, target, limits);
        var c = Distributor().Solve(points, about, target, limits);

        AssertBitIdentical(a.Forces, b.Forces);
        AssertBitIdentical(a.Forces, c.Forces);
        Assert.AreEqual(BitConverter.SingleToInt32Bits(a.Residual.Torque.Z), BitConverter.SingleToInt32Bits(c.Residual.Torque.Z));
        CollectionAssert.AreEqual(a.Saturated, c.Saturated);
    }

    /// <summary>
    /// 前の解の受動集合から始める配り（<see cref="WrenchDistribution.WarmStart"/>）: 毎歩少しずつ動く目標に対し、空から解いたのと同じ合力・同じモーメント（点ごとの力は ε の平らな向きでわずかに違ってよい）で、
    /// 摩擦の錐を守り、非負最小二乗の反復が減る。同じ順に呼べば、ビット単位で同じ。
    /// </summary>
    [TestMethod]
    public void Distribute_WarmStart_FollowsASlowlyMovingTargetWithTheSameForcesAndFewerIterations_Deterministically()
    {
        var points = TwoFeet(0.3f);
        var about = new Vector3(0.02f, 0.95f, -0.01f);
        JointLimit[] limits = [new(new Vector3(0.1f, 0.4f, 0f), Vector3.UnitZ, 30f, 5f)];
        var cold = Distributor();
        var warm = new WrenchDistribution(Weight, Length, 1e-8f) { WarmStart = true };
        var again = new WrenchDistribution(Weight, Length, 1e-8f) { WarmStart = true };
        var coldIterations = 0;
        var warmIterations = 0;
        var forcesCold = new Vector3[points.Length];
        var forcesWarm = new Vector3[points.Length];
        var forcesAgain = new Vector3[points.Length];
        for (var step = 0; step < 60; step++)
        {
            var t = step * 0.02f;
            var target = new Wrench(new Vector3(60f * MathF.Sin(t), Weight, -30f * MathF.Cos(t)), new Vector3(8f * MathF.Sin(t * 1.3f), 3f, -10f * MathF.Cos(t)));
            var c = cold.Solve(points, about, target, limits, forcesCold, [], []);
            var w = warm.Solve(points, about, target, limits, forcesWarm, [], []);
            _ = again.Solve(points, about, target, limits, forcesAgain, [], []);
            coldIterations += c.NnlsIterations;
            warmIterations += w.NnlsIterations;
            Assert.IsTrue(w.NnlsConverged, $"step {step}");
            Assert.AreEqual(c.Achieved.Force.X, w.Achieved.Force.X, Weight * 1e-4f, $"step {step}");
            Assert.AreEqual(c.Achieved.Force.Y, w.Achieved.Force.Y, Weight * 1e-4f, $"step {step}");
            Assert.AreEqual(c.Achieved.Force.Z, w.Achieved.Force.Z, Weight * 1e-4f, $"step {step}");
            Assert.AreEqual(c.Achieved.Torque.X, w.Achieved.Torque.X, Weight * Length * 1e-4f, $"step {step}");
            Assert.AreEqual(c.Achieved.Torque.Y, w.Achieved.Torque.Y, Weight * Length * 1e-4f, $"step {step}");
            Assert.AreEqual(c.Achieved.Torque.Z, w.Achieved.Torque.Z, Weight * Length * 1e-4f, $"step {step}");
            AssertCones(points, forcesWarm);

            AssertBitIdentical(forcesWarm, forcesAgain);
        }

        Assert.IsLessThan(coldIterations / 2, warmIterations, $"cold {coldIterations}, warm {warmIterations}");
    }

    [TestMethod]
    public void Distribute_ScalingSizeAndWeight_ScalesForcesAndTorquesAsExpected()
    {
        const float k = 1.7f;  // 寸法の倍率
        const float s = 1.3f;  // 体重の倍率
        var points = TwoFeet(0.3f);
        var about = new Vector3(0.02f, 0.9f, 0.01f);
        var target = new Wrench(new Vector3(100f, Weight, -30f), new Vector3(12f, 8f, -15f));
        var baseResult = Distributor().Solve(points, about, target);

        var scaledPoints = points.Select(p => new ContactPoint(p.Position * k, p.Normal, p.Mu)).ToArray();
        var scaledTarget = new Wrench(target.Force * s, target.Torque * (s * k));
        var scaled = new WrenchDistribution(Weight * s, Length * k, 1e-8f).Solve(scaledPoints, about * k, scaledTarget);

        for (var i = 0; i < points.Length; i++)
        {
            var expected = baseResult.Forces[i] * s;
            Assert.IsLessThan(Weight * s * 1e-4f, (scaled.Forces[i] - expected).Length(), $"force {i}");
        }

        Assert.IsLessThan(Weight * s * k * 1e-4f, (scaled.Achieved.Torque - (baseResult.Achieved.Torque * (s * k))).Length());
    }

    [TestMethod]
    public void Distribute_InvalidInput_Throws()
    {
        var d = Distributor();
        var good = Sole(0f, 0f, 0.1f, 0.1f);
        var target = new Wrench(new Vector3(0f, Weight, 0f), Vector3.Zero);

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new WrenchDistribution(0f, 1f));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new WrenchDistribution(1f, float.NaN));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new WrenchDistribution(1f, 1f, 0f));
        Assert.ThrowsExactly<ArgumentException>(() => d.Solve(good, new Vector3(float.NaN, 0f, 0f), target));
        Assert.ThrowsExactly<ArgumentException>(() => d.Solve(good, Vector3.Zero, new Wrench(new Vector3(0f, float.PositiveInfinity, 0f), Vector3.Zero)));
        Assert.ThrowsExactly<ArgumentException>(() => d.Solve(new[] { new ContactPoint(Vector3.Zero, Vector3.Zero, Mu) }, Vector3.Zero, target));
        Assert.ThrowsExactly<ArgumentException>(() => d.Solve(new[] { new ContactPoint(Vector3.Zero, Vector3.UnitY, -0.1f) }, Vector3.Zero, target));
        Assert.ThrowsExactly<ArgumentException>(() => d.Solve(good, Vector3.Zero, target, new[] { new JointLimit(Vector3.Zero, Vector3.Zero, 1f, 0f) }));
        Assert.ThrowsExactly<ArgumentException>(() => d.Solve(good, Vector3.Zero, target, new[] { new JointLimit(Vector3.Zero, Vector3.UnitZ, -1f, 0f) }));
    }

    [TestMethod]
    public void Distribute_EightPointsWithSixJointRows_SolvesWithinTheTimeBudget()
    {
        var points = new List<ContactPoint>();
        points.AddRange(Sole(-0.15f, 0f, 0.07f, 0.04f));
        points.AddRange(Sole(0.15f, 0.02f, 0.07f, 0.04f));
        var about = new Vector3(0f, 0.9f, 0f);
        var target = new Wrench(new Vector3(60f, Weight, 20f), new Vector3(8f, 5f, 12f));
        var limits = new List<JointLimit>();
        foreach (var side in new[] { -0.15f, 0.15f })
        {
            limits.Add(new JointLimit(new Vector3(side, 0.08f, 0f), Vector3.UnitZ, 18f, 0f));
            limits.Add(new JointLimit(new Vector3(side, 0.45f, 0f), Vector3.UnitZ, 60f, 3f));
            limits.Add(new JointLimit(new Vector3(side, 0.85f, 0f), Vector3.UnitX, 90f, -5f));
        }

        var d = Distributor();
        var pointArray = points.ToArray();
        var limitArray = limits.ToArray();
        var forces = new Vector3[pointArray.Length];
        var saturated = new bool[limitArray.Length];
        var taus = new float[limitArray.Length];
        var warm = d.Solve(pointArray, about, target, limitArray, forces, saturated, taus);

        const int Calls = 1000;
        var sw = Stopwatch.StartNew();
        var passes = 0;
        for (var i = 0; i < Calls; i++)
        {
            passes += d.Solve(pointArray, about, target, limitArray, forces, saturated, taus).OuterPasses;
        }

        sw.Stop();
        var micros = sw.Elapsed.TotalMilliseconds * 1000.0 / Calls;
        Console.WriteLine($"WrenchDistribution 8 points (32 variables) + 6 joint rows: {micros:0.0} us per solve (mean of {Calls}), {passes / (double)Calls:0.0} solves per call, saturated {warm.SaturatedCount}, NNLS iterations {warm.NnlsIterations}");
        TestContext.WriteLine($"{micros:0.0} us per solve, {passes / (double)Calls:0.0} NNLS solves per call, saturated {warm.SaturatedCount}, NNLS iterations {warm.NnlsIterations}");
#if DEBUG
        const double BoundMicros = 5000.0; // Debug ビルドは遅いので桁だけ見る。
#else
        const double BoundMicros = 1000.0; // 12 並びの全テストで揺れるので桁だけ（目標は 10 µs 未満、実測は出力: 約 20〜30 µs。perf の場面で測り直す）。
#endif
        Assert.IsLessThan(BoundMicros, micros);
    }

    // ---- 道具 ----

    private static WrenchDistribution Distributor() => new(Weight, Length, 1e-8f);

    /// <summary>床の上（y = 0）に置いた長方形の足裏の 4 隅。中心 (cx, cz)、半幅 hx・半奥行 hz。</summary>
    private static ContactPoint[] Sole(float cx, float cz, float hx, float hz) =>
    [
        new(new Vector3(cx - hx, 0f, cz - hz), Vector3.UnitY, Mu),
        new(new Vector3(cx + hx, 0f, cz - hz), Vector3.UnitY, Mu),
        new(new Vector3(cx - hx, 0f, cz + hz), Vector3.UnitY, Mu),
        new(new Vector3(cx + hx, 0f, cz + hz), Vector3.UnitY, Mu),
    ];

    /// <summary>x = ±<paramref name="offset"/> に並んだ 2 つの足（各 4 隅、半幅 0.1・半奥行 0.05）。</summary>
    private static ContactPoint[] TwoFeet(float offset) => [.. Sole(-offset, 0f, 0.1f, 0.05f), .. Sole(offset, 0f, 0.1f, 0.05f)];

    private static void AssertCones(ContactPoint[] points, Vector3[] forces)
    {
        for (var i = 0; i < points.Length; i++)
        {
            var f = forces[i];
            var n = Vector3.Normalize(points[i].Normal);
            var normal = Vector3.Dot(f, n);
            var tangent = (f - (normal * n)).Length();
            Assert.IsGreaterThanOrEqualTo(-1e-3f, normal, $"point {i} pulls the floor");
            Assert.IsLessThanOrEqualTo((points[i].Mu * MathF.Max(0f, normal)) + (Weight * 1e-5f), tangent, $"point {i} outside the friction cone");
        }
    }

    private static float TauAbout(ContactPoint[] points, Vector3[] forces, JointLimit joint)
    {
        var tau = joint.Bias;
        for (var i = 0; i < points.Length; i++)
        {
            tau += Vector3.Dot(Vector3.Normalize(joint.Axis), Vector3.Cross(points[i].Position - joint.Position, forces[i]));
        }

        return tau;
    }

    private static void AssertBitIdentical(Vector3[] a, Vector3[] b)
    {
        Assert.AreEqual(a.Length, b.Length);
        for (var i = 0; i < a.Length; i++)
        {
            Assert.AreEqual(BitConverter.SingleToInt32Bits(a[i].X), BitConverter.SingleToInt32Bits(b[i].X), $"x[{i}]");
            Assert.AreEqual(BitConverter.SingleToInt32Bits(a[i].Y), BitConverter.SingleToInt32Bits(b[i].Y), $"y[{i}]");
            Assert.AreEqual(BitConverter.SingleToInt32Bits(a[i].Z), BitConverter.SingleToInt32Bits(b[i].Z), $"z[{i}]");
        }
    }

    private static double Cost(double[] a, double[] b, int m, int n, double[] x)
    {
        var cost = 0.0;
        for (var r = 0; r < m; r++)
        {
            var e = -b[r];
            for (var j = 0; j < n; j++)
            {
                e += a[(r * n) + j] * x[j];
            }

            cost += e * e;
        }

        return cost;
    }

    /// <summary>全部の受動集合（2^n 通り）で部分問題を解き、x ≥ 0 になるものの中で残差が最小のもの。</summary>
    private static (double[] X, double Cost) BruteForce(double[] a, double[] b, int m, int n)
    {
        var best = new double[n];
        var bestCost = Cost(a, b, m, n, best);
        for (var mask = 1; mask < (1 << n); mask++)
        {
            var idx = Enumerable.Range(0, n).Where(j => (mask & (1 << j)) != 0).ToArray();
            var p = idx.Length;
            var g = new double[p, p + 1];
            for (var i = 0; i < p; i++)
            {
                for (var j = 0; j < p; j++)
                {
                    var s = 0.0;
                    for (var r = 0; r < m; r++)
                    {
                        s += a[(r * n) + idx[i]] * a[(r * n) + idx[j]];
                    }

                    g[i, j] = s;
                }

                var rhs = 0.0;
                for (var r = 0; r < m; r++)
                {
                    rhs += a[(r * n) + idx[i]] * b[r];
                }

                g[i, p] = rhs;
            }

            var sol = GaussSolve(g, p);
            if (sol is null || sol.Any(v => v < 0.0))
            {
                continue;
            }

            var x = new double[n];
            for (var i = 0; i < p; i++)
            {
                x[idx[i]] = sol[i];
            }

            var c = Cost(a, b, m, n, x);
            if (c < bestCost)
            {
                bestCost = c;
                best = x;
            }
        }

        return (best, bestCost);
    }

    private static double[]? GaussSolve(double[,] g, int p)
    {
        for (var col = 0; col < p; col++)
        {
            var pivot = col;
            for (var r = col + 1; r < p; r++)
            {
                if (Math.Abs(g[r, col]) > Math.Abs(g[pivot, col]))
                {
                    pivot = r;
                }
            }

            if (Math.Abs(g[pivot, col]) < 1e-12)
            {
                return null;
            }

            if (pivot != col)
            {
                for (var c = 0; c <= p; c++)
                {
                    (g[col, c], g[pivot, c]) = (g[pivot, c], g[col, c]);
                }
            }

            for (var r = col + 1; r < p; r++)
            {
                var f = g[r, col] / g[col, col];
                for (var c = col; c <= p; c++)
                {
                    g[r, c] -= f * g[col, c];
                }
            }
        }

        var x = new double[p];
        for (var i = p - 1; i >= 0; i--)
        {
            var s = g[i, p];
            for (var j = i + 1; j < p; j++)
            {
                s -= g[i, j] * x[j];
            }

            x[i] = s / g[i, i];
        }

        return x;
    }
}
