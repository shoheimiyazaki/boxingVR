using System.Numerics;
using MiniRing.Motion;

namespace MiniRing.Tests;

/// <summary>
/// 技の時計（<see cref="SwingPacing"/>）: 経路から外れた遅れでは時計を待たせ、経路の上で遅れて追う体（バネが伸びて貯めている）では待たせない。
/// </summary>
[TestClass]
public sealed class SwingPacingTests
{
    /// <summary>握りが 1 秒で x を 0 → 1 へ等速で進み、剣は +Z を向いたままの経路。</summary>
    private static MotionFrame Path(float t) =>
        new(new Vector3(MathF.Min(1f, MathF.Max(0f, t)), 0f, 0.5f), Vector3.Zero, Vector3.UnitZ, Vector3.UnitY, Vector3.Zero, 0f, Vector3.Zero);

    [TestMethod]
    public void BodyBehindOnThePath_DoesNotSlowTheClock_WhenWithinTheLagWindow()
    {
        var pacing = new SwingPacing(GripSlack: 0.25f, AngleSlack: 0.6f, Floor: 0.15f, Lag: 0.2f);
        var behind = Path(0.4f).Right; // 目標（t = 0.5）より 0.1 秒ぶん後ろの経路の上
        var gate = pacing.Gate(Path, 0.5f, behind, Vector3.UnitZ);
        var without = new SwingPacing(0.25f, 0.6f, 0.15f).Gate(Path, 0.5f, behind, Vector3.UnitZ);

        Assert.AreEqual(1f, gate, 1e-4f, "経路の上の遅れはバネが伸びている分で、待たない");
        Assert.IsTrue(without < 0.9f, $"遅れの窓が 0 なら前と同じく待つ（{without:F3}）");
    }

    [TestMethod]
    public void BodyOffThePath_SlowsTheClock_EvenWithTheLagWindow()
    {
        var pacing = new SwingPacing(0.25f, 0.6f, 0.15f, Lag: 0.2f);
        var off = Path(0.5f).Right + new Vector3(0f, 0.25f, 0f); // 経路から横へ GripSlack ぶん外れた

        var gate = pacing.Gate(Path, 0.5f, off, Vector3.UnitZ);

        Assert.AreEqual(0.5f, gate, 1e-3f, "経路から横へ外れた遅れは前と同じく待つ（GripSlack で 1/2）");
    }

    [TestMethod]
    public void LagBeyondTheWindow_StillSlowsTheClock()
    {
        var pacing = new SwingPacing(0.25f, 0.6f, 0.15f, Lag: 0.1f);
        var farBehind = Path(0.1f).Right; // 0.4 秒ぶん後ろ: 窓（0.1 秒）の外

        var gate = pacing.Gate(Path, 0.5f, farBehind, Vector3.UnitZ);

        Assert.IsTrue(gate < 0.5f, $"窓より大きい遅れは追いつきを待つ（{gate:F3}）");
    }

    [TestMethod]
    public void BladeAngleOffThePath_SlowsTheClock()
    {
        var pacing = new SwingPacing(0.25f, 0.6f, 0.15f, Lag: 0.2f);
        var tilted = Vector3.Normalize(new Vector3(0f, MathF.Sin(0.6f), MathF.Cos(0.6f)));

        var gate = pacing.Gate(Path, 0.5f, Path(0.5f).Right, tilted);

        Assert.AreEqual(0.5f, gate, 1e-3f, "剣の向きが AngleSlack ずれれば 1/2");
    }
}
