using System.Numerics;
using Aigis.Physics;
using MiniRing.Locomotion.Walker;

namespace MiniRing.Tests;

/// <summary>
/// 簡略の二足の、押されて踏み出す一歩（捕捉の一歩。docs/plans/WALKING_CONTROLLER_PLAN.md §6）。物理の不変量（倒れない・両足で止まる・
/// 強い押しでは足を出す）で見て、測った値の写しは持たない。走る（run の場面）は途中でテストしない（同 §7.3）。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class WalkerRecoveryTests
{
    /// <summary>倒れた: 重心が立つ高さの 8 割より下、または骨盤が 45° より傾いた（<see cref="WalkController"/> の転倒と同じ考え）。</summary>
    private static bool Fell(WalkerSim sim, float standY) => sim.Frames.Any(f => f.Com.Y < 0.8f * standY || f.PelvisTilt > MathF.PI / 4f);

    private static (bool Fell, WalkState State, int Steps) PushOnce(Vector3 direction, float level)
    {
        var (seconds, forward) = WalkerScenes.Push(direction * level);
        using var sim = new WalkerSim();
        var standY = sim.Support.Report.Com.Y;
        sim.Run(seconds, forward);
        return (Fell(sim, standY), sim.Controller.State, sim.Controller.Steps);
    }

    /// <summary>
    /// 立った所から前・後ろ・左・右へ押す（体全体の重心の速さの変化）。肩を押される程度（0.3 m/s）から強い蹴り（前は 1 m/s、後ろ・横は 0.6 m/s）まで、
    /// どの向きでも倒れずに両足で止まり、強い押しでは足を出す（捕捉点が足の外へ出る。横は体重の乗った足で蹴って跳び直す）。歩数は押しの強さに単調でない
    /// （前へ 0.3 m/s は小さく 2 歩、1 m/s は腰を落として大きく 1 歩）ので比べない。横 1 m/s は足を交差させないと倒れる（docs/DEBT.md「簡略の二足の歩行」）。
    /// </summary>
    [TestMethod]
    public void StepsAndStopsWhenPushedInEveryDirection()
    {
        foreach (var (name, direction) in WalkerScenes.PushDirections)
        {
            var strong = name == "forward" ? 1.0f : 0.6f;
            var light = PushOnce(direction, 0.3f);
            var hard = PushOnce(direction, strong);
            Console.WriteLine($"{name}: 0.3 m/s → {light.Steps} 歩 {light.State}、{strong} m/s → {hard.Steps} 歩 {hard.State}");
            Assert.IsFalse(light.Fell, $"{name} へ 0.3 m/s の押しで倒れた");
            Assert.AreEqual(WalkState.Stopped, light.State, $"{name} へ 0.3 m/s の押しの後に両足で止まらない");
            Assert.IsFalse(hard.Fell, $"{name} へ {strong} m/s の押しで倒れた");
            Assert.AreEqual(WalkState.Stopped, hard.State, $"{name} へ {strong} m/s の押しの後に両足で止まらない");
            Assert.IsTrue(hard.Steps >= 1, $"{name} へ {strong} m/s の押しで足を出さずに止まった（捕捉点は足の外のはず）");
        }
    }
}

/// <summary>
/// 接触の面全体の摩擦（<see cref="PhysicsWorld"/> の totalFriction）: Bepu 2.4 の凸の接触は摩擦の係数を接触の点の数で割って効かせ、平らに置いた箱（4 点）は
/// 係数の 1/4 の水平の力で滑り出す。totalFriction では係数のとおり（重さ × μ の手前まで滑らない）。世界の摩擦の係数は 1。
/// </summary>
[TestClass]
public sealed class TotalFrictionTests
{
    private static float Slide(bool totalFriction, float pushShare)
    {
        using var world = new PhysicsWorld(totalFriction: totalFriction);
        world.AddStaticBox(new Vector3(0f, -0.5f, 0f), new Vector3(5f, 0.5f, 5f));
        var half = new Vector3(0.05f, 0.03f, 0.1f);
        var box = world.AddDynamicBox(new Vector3(0f, half.Y, 0f), half, 10f);
        for (var i = 0; i < 240; i++)
        {
            world.Step(1f / 240f);
        }

        var start = world.GetState(box).Position;
        var force = pushShare * 10f * MathF.Abs(world.Gravity.Y);
        for (var i = 0; i < 240; i++)
        {
            world.ApplyLinearImpulse(box, new Vector3(force / 240f, 0f, 0f));
            world.Step(1f / 240f);
        }

        return world.GetState(box).Position.X - start.X;
    }

    /// <summary>重さの半分の水平の力（μ = 1 の半分）で、既定の世界では箱が滑り、totalFriction では止まったまま。</summary>
    [TestMethod]
    public void FlatBoxHoldsUntilTheFrictionCoefficient()
    {
        var split = Slide(totalFriction: false, pushShare: 0.5f);
        var total = Slide(totalFriction: true, pushShare: 0.5f);
        Console.WriteLine($"slide: split {split:0.000} m, total {total:0.000} m");
        Assert.IsTrue(split > 0.1f, $"既定の世界で箱が滑らない（{split:0.000} m）: Bepu の摩擦の割り方が変わった?");
        Assert.IsTrue(total < 0.01f, $"totalFriction で μ の半分の力に滑った（{total:0.000} m）");
    }
}
