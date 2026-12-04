using System.Numerics;
using Aigis.Physics;

namespace MiniRing.Tests;

/// <summary>
/// 凸の接触の摩擦はクーロンの法則（係数 × 垂直の力の合計）であること（BodyVersion 116）。Bepu 2.4 の既定は係数 × 接点の垂直の力積の「平均」で、
/// 平らに着いた箱（4 点）は重さ × μ の 1/4 で滑り出す。<c>PhysicsWorld(totalFriction: true)</c> はこれを戻す。係数は 1。
/// </summary>
[TestClass]
[TestCategory("L1")]
public sealed class TotalFrictionTests
{
    private const float Dt = 1f / 240f;

    /// <summary>平らに置いた箱を、重さの <paramref name="loadShare"/> 倍の水平の力で 1 秒押したときの動いた距離 [m]。</summary>
    private static float PushedDistance(bool totalFriction, float loadShare)
    {
        using var world = new PhysicsWorld(totalFriction: totalFriction);
        world.AddStaticBox(new Vector3(0f, -0.5f, 0f), new Vector3(20f, 0.5f, 20f)); // 床（上面が y = 0）
        var half = new Vector3(0.1f, 0.05f, 0.2f);
        const float mass = 10f;
        var id = world.AddDynamicBox(new Vector3(0f, half.Y, 0f), half, mass);
        for (var i = 0; i < 240; i++)
        {
            world.Step(Dt); // 床に落ち着かせる
        }

        var start = world.GetState(id).Position;
        var force = loadShare * mass * MathF.Abs(world.Gravity.Y);
        for (var i = 0; i < 240; i++)
        {
            world.ApplyLinearImpulse(id, new Vector3(force * Dt, 0f, 0f));
            world.Step(Dt);
        }

        return Vector3.Distance(world.GetState(id).Position, start);
    }

    [TestMethod]
    public void FlatBox_PushedBelowMuTimesWeight_DoesNotSlide_WithTotalFriction()
    {
        // μ = 1 なので、重さの 0.5 倍の力では滑らない。
        Assert.IsTrue(PushedDistance(true, 0.5f) < 0.02f, "with Coulomb friction a flat box holds at half its weight");
    }

    [TestMethod]
    public void FlatBox_PushedBelowMuTimesWeight_SlidesWithoutTotalFriction()
    {
        // Bepu の既定（比べ用の既定）: 4 点の接触は平均で、μ/4 = 0.25 倍を超えると滑り出す（同じ力でも滑る）。
        Assert.IsTrue(PushedDistance(false, 0.5f) > 0.5f, "without it the same box slides at a quarter of the coefficient");
    }

    [TestMethod]
    public void FlatBox_PushedAboveMuTimesWeight_SlidesWithTotalFriction()
    {
        // 係数 × 重さを超えれば滑る（摩擦が無限になっていない）。
        Assert.IsTrue(PushedDistance(true, 1.5f) > 0.5f, "above mu times the weight the box still slides");
    }
}
