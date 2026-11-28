using System.Numerics;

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
    /// 体格・速さの目安の 1 発（物理の当たりと同じ力積 J = (1 + 反発) × 速さ × 乗った質量、頭は首で胴とつながる）:
    /// 手打ちのジャブ（5 m/s・1.5 kg）を顔の正面に受けても意識ははっきりしたまま（張りが抜け始める 0.75 より上）。
    /// オリンピックの選手の平均の 1 発（Walilko ほか 2005: 拳 9.14 m/s・乗った質量 2.9 kg）をあごの横へ振り抜かれると、1 発で意識の途切れる線（0.3）の下へ落ちる。
    /// </summary>
    [TestMethod]
    public void AJabToTheFaceLeavesHimClear_AFullOlympicPunchToTheJawDropsHim()
    {
        using var game = new BoxingGame(seed: 1);
        var f = game.Cpu;
        var tuning = FighterTuning.Default;
        var head = game.World.GetState(f.Parts.Head);
        var half = f.HalfExtents.Head;
        var face = f.HeadPosition + (f.Frame.Forward * half.Z);
        var jaw = f.HeadPosition + (f.Frame.Forward * (0.6f * half.Z)) + (f.Frame.Right * half.X) - (Vector3.UnitY * (0.8f * half.Y));
        var jab = HeadBlow.At(head.Position, face, -f.Frame.Forward * ((1f + Aigis.Physics.Voxels.VoxelContact.Restitution) * 5f * 1.5f), 5f);
        var hook = HeadBlow.At(head.Position, jaw, -f.Frame.Right * ((1f + Aigis.Physics.Voxels.VoxelContact.Restitution) * 9.14f * 2.9f), 9.14f);
        var jabSpin = f.HeadSpinOf(jab).Length();
        var hookSpin = f.HeadSpinOf(hook).Length();
        var jabConcussion = Fighter.ConcussionOf(jabSpin, tuning.ConcussionSpin);
        var hookConcussion = Fighter.ConcussionOf(hookSpin, tuning.ConcussionSpin);
        Console.WriteLine($"jab {jabSpin:0.0} rad/s → {jabConcussion:0.00}, hook {hookSpin:0.0} rad/s → {hookConcussion:0.00}");
        Assert.IsLessThan(1f - tuning.FullToneConsciousness, jabConcussion, "a jab to the face does not daze him");
        Assert.IsGreaterThan(1f - tuning.KnockoutConsciousness, hookConcussion, "a full punch through the jaw puts him out");
    }
}
