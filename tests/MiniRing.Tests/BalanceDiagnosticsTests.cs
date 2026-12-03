using System.Numerics;
using Aigis.Physics;

namespace MiniRing.Tests;

/// <summary>
/// 釣り合いの帳簿の「沈み込み」の読み（<see cref="PhysicsWorld.LowestPoint"/>）: 当たり形の角を回して、一番低い点を読む。
/// 既知の深さだけ床より下へ置いた箱で、読みが深さと合うこと（帳簿の MaxPenetration = 床の高さ − 一番低い点）。
/// </summary>
[TestClass]
[TestCategory("L1")]
public sealed class BalanceDiagnosticsTests
{
    private const float Depth = 0.037f;

    [TestMethod]
    public void LowestPoint_ReadsTheBoxBelowTheFloorPlane()
    {
        using var world = new PhysicsWorld();
        var half = new Vector3(0.1f, 0.05f, 0.2f);
        var id = world.AddDynamicBox(new Vector3(0f, -Depth + half.Y, 0f), half, 1f);
        Assert.AreEqual(-Depth, world.LowestPoint(id), 1e-5f, "the box bottom is Depth below the floor plane y = 0");
    }

    [TestMethod]
    public void LowestPoint_UsesTheRotatedCorners()
    {
        using var world = new PhysicsWorld();
        var half = new Vector3(0.1f, 0.05f, 0.2f);
        // 前へ 30° 傾けた箱の一番低い点は、角: 中心の高さ − (|R の Y 行|・half)。
        var q = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 6f);
        var lowOffset = (MathF.Abs(MathF.Cos(MathF.PI / 6f)) * half.Y) + (MathF.Abs(MathF.Sin(MathF.PI / 6f)) * half.Z);
        var id = world.AddDynamicBox(new Vector3(0f, -Depth + lowOffset, 0f), q, half, 1f);
        Assert.AreEqual(-Depth, world.LowestPoint(id), 1e-5f);
    }

    [TestMethod]
    public void LowestPoint_ReadsTheRealBoxOfAnOffCentreCollider()
    {
        // 削れた部位は、原点から外れた 1 つの箱の複合形になる: 記録してある寸法（原点まわりの大きい箱）でなく実際の箱の角を読む。
        using var world = new PhysicsWorld();
        var id = world.AddDynamicBox(new Vector3(0f, 1f, 0f), new Vector3(0.1f, 0.1f, 0.1f), 1f);
        world.ReshapeDynamicBox(id, new Vector3(0f, 0.3f, 0f), new Vector3(0.1f, 0.05f, 0.1f), 1f);
        // 原点の 1 m 上に、箱の中心が 0.3 m 上、半分の高さ 0.05 m: 下面は 1.25 m。
        Assert.AreEqual(1.25f, world.LowestPoint(id), 1e-5f);
    }
}
