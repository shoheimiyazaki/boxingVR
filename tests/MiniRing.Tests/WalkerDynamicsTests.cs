using System.Numerics;
using MiniRing.Locomotion.Walker;

namespace MiniRing.Tests;

/// <summary>
/// 全身の逆動力学のモデル（<see cref="WalkerDynamics"/>、docs/plans/WALKER_WHOLE_BODY_DYNAMICS.md）の物理の不変量: 部位ごとの角運動量の変化の速さの和は体全体の
/// 角運動量の変化と合う・計画の Σ m a は床の力の指令と重さの和・支持の脚の閉じた鎖は股の点の加速を出す。前へ 1 m/s の押しの前後で見る。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class WalkerDynamicsTests
{
    private static (float Seconds, Func<WalkerSim, bool> Forward) PushScene() => WalkerScenes.Push(WalkerScenes.PushDirections["forward"], 1.5f, 1f);

    /// <summary>
    /// 測った加速で出した重心まわりのモーメントの和は、体全体の角運動量の歩ごとの変化と合う（慣性の行列・向心・ジャイロの項が正しい）。歩ごとの値はソルバーの細かい震えで
    /// 揺れるので、10 歩（0.04 秒）の平均で比べる。押しの後（片足・着地）の 1 秒。
    /// </summary>
    [TestMethod]
    public void MeasuredMomentRateMatchesTheChangeOfAngularMomentum()
    {
        var (seconds, forward) = PushScene();
        using var sim = new WalkerSim();
        var model = new List<float>();
        var actual = new List<float>();
        var last = sim.Body.AngularMomentum();
        var dynamics = new WalkerDynamics(sim.Body, sim.Tuning); // 自分の測り（歩ごとに、この歩の終わりの状態で読む）
        dynamics.Read(WalkerSim.Dt);
        sim.Run(seconds, forward, _ =>
        {
            var now = sim.Body.AngularMomentum();
            dynamics.Read(WalkerSim.Dt);
            if (sim.Time > 1.52f)
            {
                model.Add(dynamics.MeasuredMomentRate().X);
                actual.Add((now.X - last.X) / WalkerSim.Dt);
            }

            last = now;
        });

        const int window = 10;
        var error = 0f;
        var size = 0f;
        for (var i = 0; i + window <= model.Count; i += window)
        {
            var m = model.Skip(i).Take(window).Average();
            var a = actual.Skip(i).Take(window).Average();
            error += MathF.Abs(m - a);
            size += MathF.Abs(a);
        }

        Console.WriteLine($"平均の大きさ {size / (model.Count / window):0.0} N·m、平均の差 {error / (model.Count / window):0.0} N·m");
        Assert.IsTrue(size > 0f, "押しの後に角運動量が変わっていない");
        Assert.IsTrue(error < 0.02f * size, $"測った加速のモーメントと角運動量の変化が合わない: 差の和 {error:0} / 大きさの和 {size:0}");
    }

    /// <summary>計画の Σ m a は、床の力の指令と重さの和（M a_重心 = F + M g）に合う。支持の脚の股の点の加速は、骨盤の計画から出した値と、腿の計画から出した値が合う。</summary>
    [TestMethod]
    public void PlanMatchesTheFloorForceAndTheStanceChainReachesTheHip()
    {
        var (seconds, forward) = PushScene();
        using var sim = new WalkerSim();
        var body = sim.Body;
        var world = body.World;
        var worstForce = 0f;
        var worstHip = 0f;
        var hipScale = 0f;
        sim.Run(seconds, forward, _ =>
        {
            // Plan は物理の歩の前の状態で組まれ、この歩の後の状態とは位置・角速度がずれるので、状態に依らない量（Σ m a）だけをここで見る。
            var dyn = sim.Support.Dynamics;
            var sum = body.AllBodies.Aggregate(Vector3.Zero, (s, id) => s + (world.GetMass(id) * dyn.Planned(id).Linear));
            var wanted = dyn.PlannedForce + (body.TotalMass * world.Gravity);
            worstForce = MathF.Max(worstForce, Vector3.Distance(sum, wanted) / MathF.Max(1f, wanted.Length()));
        });

        // 閉じた鎖は、状態をそろえて 1 回組んで見る（立ち姿の両脚支持、骨盤へ前と上の加速を頼む）。
        using var still = new WalkerSim();
        var dynamics = new WalkerDynamics(still.Body, still.Tuning);
        dynamics.Read(WalkerSim.Dt);
        var force = new Vector3(60f, still.Body.Weight * 1.2f, 80f);
        dynamics.Plan(force, new Vector3(0.5f, 0f, -0.3f), default, [true, true]);
        var pelvisState = still.World.GetState(still.Body.Pelvis);
        for (var leg = 0; leg < 2; leg++)
        {
            var c = still.Body.Chain(leg);
            var thigh = still.World.GetState(still.Body.Legs[leg].Thigh);
            var fromPelvis = Point(pelvisState, dynamics.Planned(still.Body.Pelvis), c.Hip);
            var fromThigh = Point(thigh, dynamics.Planned(still.Body.Legs[leg].Thigh), c.Hip);
            worstHip = MathF.Max(worstHip, Vector3.Distance(fromPelvis, fromThigh));
            hipScale = MathF.Max(hipScale, fromPelvis.Length());
        }

        Console.WriteLine($"Σ m a と F + M g の差の最大 {worstForce:P2}、股の点の加速の差の最大 {worstHip:0.000} m/s²（股の加速 {hipScale:0.00} m/s²）");
        Assert.IsTrue(worstForce < 1e-3f, $"計画の Σ m a が床の力の指令と重さの和に合わない: {worstForce:P2}");
        Assert.IsTrue(hipScale > 0.1f, "股の点の加速の計画が 0");
        Assert.IsTrue(worstHip < 0.05f * hipScale, $"支持の脚の閉じた鎖が股の点の加速を出していない: 差 {worstHip:0.000} m/s²");
    }

    /// <summary>
    /// 世界の慣性の行列 × 角速度は、Bepu が持つ剛体の角運動量に合う（押しの後の捕捉の一歩で、腿が 60° 振れ・回っている間の全部の剛体で、回りの順と転置の向きを見る）。
    /// </summary>
    [TestMethod]
    public void WorldTensorTimesSpinIsTheBodyAngularMomentum()
    {
        var (seconds, forward) = PushScene();
        using var sim = new WalkerSim();
        var world = sim.World;
        var worst = 0f;
        var spun = 0;
        sim.Run(seconds, forward, _ =>
        {
            foreach (var id in sim.Body.AllBodies)
            {
                var s = world.GetState(id);
                var bepu = world.GetAngularMomentum(id);
                if (s.AngularVelocity.Length() < 1f)
                {
                    continue;
                }

                spun++;
                var mine = Vector3.TransformNormal(s.AngularVelocity, WalkerDynamics.WorldTensor(world.GetLocalInertiaDiagonal(id), s.Orientation));
                worst = MathF.Max(worst, Vector3.Distance(mine, bepu) / bepu.Length());
            }
        });

        Console.WriteLine($"回っている剛体の歩 {spun}、I ω と剛体の角運動量の差の最大 {worst:P3}");
        Assert.IsTrue(spun > 100, "押しの後に回っている剛体が無い");
        Assert.IsTrue(worst < 1e-3f, $"世界の慣性の行列が剛体の角運動量に合わない: {worst:P3}");
    }

    private static Vector3 Point(in Aigis.Physics.BodyState body, in BodyAcceleration acc, Vector3 point)
    {
        var r = point - body.Position;
        return acc.Linear + Vector3.Cross(acc.Angular, r) + Vector3.Cross(body.AngularVelocity, Vector3.Cross(body.AngularVelocity, r));
    }
}
