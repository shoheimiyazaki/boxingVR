using System.Numerics;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// 脳しんとうは 1 つの頭のモデル（2026-11-19、PhysicsVersion 60、docs/plans/EXCHANGE_REGRESSION_2026-11-19.md）: 頭が得た回転の速さ ω で (ω ÷ <see cref="FighterTuning.ConcussionSpin"/>)²。
/// 前は拳が ω² × 0.0035、床に頭を打つ衝撃が ω² × 0.000035 と 100 倍違う係数で、拳の側の 100 倍（77be881）は体の乗った当たりの意識を飛ばしすぎた
/// （1 発の脳しんとうの最大 3.9 → 10〜20、意識を飛ばした 1 発のダメージ 29 → 11）。
/// </summary>
[TestClass]
[TestCategory("L3a")]
public sealed class ConcussionScaleTests
{
    private const float Dt = 1f / 240f;

    /// <summary>
    /// 脳しんとう = (頭が得た回転の速さ ÷ ConcussionSpin)²（どの軸まわりでも、拳でも床でも同じ式）。頭の回りは撃力に比例するので、半分の撃力は 4 分の 1 の脳しんとう。
    /// </summary>
    [TestMethod]
    public void ConcussionIsTheSquareOfTheHeadSpinOverConcussionSpin()
    {
        foreach (var axis in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
        {
            using var game = new BoxingGame(seed: 1);
            var f = game.Cpu;
            var head = game.World.GetState(f.Parts.Head);
            var side = Vector3.Normalize(Vector3.Cross(axis, Vector3.UnitY) + (0.3f * Vector3.UnitZ));
            var blow = HeadBlow.At(head.Position, head.Position + (0.08f * side), 2f * Vector3.Normalize(Vector3.Cross(side, axis) + (0.1f * Vector3.UnitY)), 6f);
            var spin = f.HeadSpinOf(blow).Length();
            var before = f.Concussion;
            f.TwistHead(blow);
            Assert.AreEqual(spin, f.LastHeadTwist, 1e-4f * spin, $"axis {axis}");
            var whole = f.Concussion - before;
            Assert.AreEqual(Fighter.ConcussionOf(spin, FighterTuning.Default.ConcussionSpin), whole, 1e-4f, $"axis {axis}");
            f.TwistHead(blow with { Twist = blow.Twist * 0.5f, Impulse = blow.Impulse * 0.5f });
            Assert.AreEqual(1.25f * whole, f.Concussion - before, 1e-3f * whole, "half the blow is a quarter of the concussion");
        }
    }

    /// <summary>
    /// 首は頭の回りを受け止める（体の版 109）: 頭は首の関節で胴とつながり、首の筋が接触の間に固めた分も胴へ逃げるので、同じあごへの撃力でも
    /// 自由な頭（首を断たれた頭・前の式 ω = I⁻¹ (r × J)）より回りが小さい。速い打撃ほど首の筋は固めきれず（筋の力積の上限）、受け止めは減る。
    /// </summary>
    [TestMethod]
    public void TheNeckTakesPartOfTheSpin_LessSoForAFasterBlow()
    {
        using var game = new BoxingGame(seed: 1);
        var f = game.Cpu;
        var head = game.World.GetState(f.Parts.Head);
        var chin = f.HeadPosition + (f.Frame.Forward * f.HalfExtents.Head.Z) - new Vector3(0f, 0.8f * f.HalfExtents.Head.Y, 0f);
        var impulse = (-f.Frame.Forward + (0.6f * f.Frame.Right)) * 8f;
        var slow = HeadBlow.At(head.Position, chin, impulse, 1f);
        var fast = slow with { Speed = 8f };
        var local = Vector3.Transform(slow.Twist, Quaternion.Conjugate(head.Orientation)) / game.World.GetLocalInertiaDiagonal(f.Parts.Head);
        var free = local.Length();
        var neckSlow = f.HeadSpinOf(slow).Length();
        var neckFast = f.HeadSpinOf(fast).Length();
        Console.WriteLine($"free head {free:0.0} rad/s, on the neck: slow blow {neckSlow:0.0}, fast blow {neckFast:0.0}");
        Assert.IsLessThan(free, neckFast, "the neck joint carries part of the blow to the body");
        Assert.IsLessThan(neckFast, neckSlow, "the neck muscles brace a slow blow better than a fast one");
    }

    /// <summary>
    /// 試合のボットの強めの 1 発（7 kg × 3.36 m/s。ボットの拳に乗る質量の p90 は 12 kg、当たる速さの平均 2.85 m/s。人形の単位で測った値を換算）はあごに当たっても意識を全部は飛ばさない（測った値 0.13）。体を乗せて速くあごを振り抜く 1 発（15 kg × 5.04 m/s）は 1 発で飛ばす（4.5）。
    /// </summary>
    [TestMethod]
    [TestCategory("slow")]
    public void AnOrdinaryHitStaysBelowAKnockout_AFastBodyLoadedShotToTheChinIsOne()
    {
        var ordinary = ChinConcussion(mass: 7f, speed: 3.357f);
        var big = ChinConcussion(mass: 15f, speed: 5.035f);
        Console.WriteLine($"ordinary {ordinary:0.00}, big {big:0.00}");
        Assert.IsLessThan(1f, ordinary, "an ordinary hit leaves him partly conscious");
        Assert.IsGreaterThanOrEqualTo(1f, big, "a fast, body-loaded shot through the chin is a one-punch knockout");
    }

    private static float ChinConcussion(float mass, float speed)
    {
        var still = BotCatalog.Boxer with { Attacks = false, DefenseRate = 0f, Prediction = 0f, Aggression = 0f };
        var corners = new BoxingCorners("still", s => new BoxerBot(still, s), s => new BoxerBot(still, s));
        using var game = new BoxingGame(seed: 1, corners: corners);
        for (var t = 0f; t < 2.518f; t += Dt)
        {
            game.Step(default, Dt);
        }

        var victim = game.Cpu;
        var chin = victim.HeadPosition + (victim.Frame.Forward * victim.HalfExtents.Head.Z) - new Vector3(0f, 0.8f * victim.HalfExtents.Head.Y, 0f);
        var damage = PunchMechanics.Damage(mass * speed) * PunchMechanics.Sharpness(speed);
        var before = victim.Concussion;
        game.ApplyHit(new HitEvent(game.Player, Hand.Right, victim, HitZone.Chin, chin, speed, mass, 0.5f, damage), victim.Parts.Head, -victim.Frame.Forward * speed);
        return victim.Concussion - before;
    }
}
