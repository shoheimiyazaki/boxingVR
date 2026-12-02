using System.Numerics;
using MiniRing.Locomotion;

namespace MiniRing.Tests;

/// <summary>
/// 支えの対（docs/plans/SUPPORT_PAIR_PLAN.md）: 骨盤と足裏の点の対の力は体の運動量・角運動量を変えない、肢の上限は自分の肢の点だけに掛かる（弱い肢の分を他の肢が持つ）、
/// 支えの対で外の力 0 のまま足裏で立つ、決定的。
/// </summary>
[TestClass]
[TestCategory("L2")]
[TestCategory("slow")]
public sealed class SupportPairTests
{
    private const float Dt = 1f / 240f;

    /// <summary>対の力は同じ作用線の上で等しく逆向き: 体全体の運動量と、重心まわりの角運動量を変えない（体の中の力）。根元と足は動かされる。</summary>
    [TestMethod]
    public void ThePairIsAnInternalForce_MomentumAndAngularMomentumAreUnchanged()
    {
        using var game = new BoxingGame(FighterTuning.SupportPairStand, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        game.Step(default, Dt);
        var f = game.Cpu;
        var before = LocomotionState.Measure(f, BoxingGame.RingSurfaceHeight, LocomotionParameters.Default);
        var chain = f.GetLegChain(0);
        var heel0 = game.World.GetState(chain.Heel).LinearVelocity;
        // 足裏の前寄りの点に、斜めの大きな力（体重級）を掛ける: 骨盤の重心から大きく外れた作用線なので、骨盤へ大きなモーメントも入る。
        var point = chain.Ball + new Vector3(0.03f, -0.02f, 0f);
        f.ApplySupportPair(f.Parts.Pelvis, chain.Heel, point, new Vector3(120f, 700f, -80f), Dt);
        var after = LocomotionState.Measure(f, BoxingGame.RingSurfaceHeight, LocomotionParameters.Default);

        var momentum = (after.ComVelocity - before.ComVelocity) * after.Mass;
        Assert.IsLessThan(1e-3f, momentum.Length(), $"linear momentum change {momentum}");
        var spin = after.AngularMomentum - before.AngularMomentum;
        Assert.IsLessThan(1e-3f, spin.Length(), $"angular momentum change about the center of mass {spin}");
        Assert.IsGreaterThan(0.1f, (game.World.GetState(chain.Heel).LinearVelocity - heel0).Length(), "the foot is pushed (the pair acted)");
    }

    /// <summary>
    /// 肢の上限の群（<see cref="JointLimit.Group"/>）: 弱い膝（脚 0）の上限は脚 0 の点だけに掛かり、脚 0 が持てない分を脚 1 が持つ。群を持たない（−1）上限は今まで通りすべての点に掛かる。
    /// </summary>
    [TestMethod]
    public void ALimbLimitBindsOnlyItsOwnPoints_TheOtherLimbTakesTheLoad()
    {
        const float weight = 700f;
        ContactPoint[] points =
        [
            new(new Vector3(-0.15f, 0f, 0.05f), Vector3.UnitY, 0f, 0),
            new(new Vector3(-0.15f, 0f, -0.05f), Vector3.UnitY, 0f, 0),
            new(new Vector3(0.15f, 0f, 0.05f), Vector3.UnitY, 0f, 1),
            new(new Vector3(0.15f, 0f, -0.05f), Vector3.UnitY, 0f, 1),
        ];
        var com = new Vector3(0f, 0.9f, 0f);
        var target = new Wrench(new Vector3(0f, weight, 0f), Vector3.Zero);
        var distribution = new WrenchDistribution(weight, 0.25f);
        float Share(WrenchDistributionResult r, int group) => r.Forces.Where((_, i) => points[i].Group == group).Sum(v => v.Y) / weight;

        var free = distribution.Solve(points, com, target);
        Assert.AreEqual(0.5f, Share(free, 0), 0.02f, "without limits the two legs share the weight");

        // 脚 0 の「膝」: 足裏の横 0.2 m の所の軸 Z。縦の力 F は τ = 0.2 F 程度。上限 30 N·m なら脚 0 は 150 N ほどしか持てない。
        var knee = new Vector3(-0.35f, 0.45f, 0f);
        JointLimit[] weak = [new(knee, Vector3.UnitZ, 30f, 0f, 0)];
        var limited = distribution.Solve(points, com, target, weak);
        Assert.IsTrue(limited.Summary.LimitsSatisfied);
        Assert.IsLessThan(0.3f, Share(limited, 0), "the weak leg carries less");
        // 目標のモーメント 0（重心は 2 つの足の真ん中の上）は、荷重を片脚へ寄せると守れないので、配りは「脚 1 へ寄せる」と「モーメント 0」の間で妥協する。
        // 確かめるのは、脚 1 が脚 0 よりはっきり多く持つこと（弱い脚の分が他の脚へ回る向き）。
        Assert.IsGreaterThan(Share(limited, 0) + 0.2f, Share(limited, 1), "the other leg takes more of the load");

        // 同じ位置・同じ強さの上限を脚 1 の群に付けると、脚 1 の点だけで数える: 今度は脚 1 が弱く、脚 0 が多く持つ（群で、どちらの脚の上限かが入れ替わる）。
        JointLimit[] onOther = [new(knee, Vector3.UnitZ, 30f, 0f, 1)];
        var other = distribution.Solve(points, com, target, onOther);
        Assert.IsTrue(other.Summary.LimitsSatisfied);
        Assert.IsGreaterThan(Share(other, 1) + 0.2f, Share(other, 0), "a weak limit on leg 1 shifts the load to leg 0");
    }

    /// <summary>S1: 支えの対で、外の力 0（ホバー・直立・足を引く力なし）のまま足裏で 20 秒立つ（計画の合格の線）。床が体重を持ち、対の力が体重を運ぶ。</summary>
    [TestMethod]
    public void S1_ThePairStandsTheBodyOnTheSoles()
    {
        var carried = 0f;
        var samples = 0;
        var outcome = LocomotionLayerHarness.RunStand(FighterTuning.SupportPairStand, 20f, observe: (t, f, _) =>
        {
            if (t > 2f && f.LocomotionLayer is { } layer)
            {
                carried += layer.PairCarried / (f.TotalMass * 9.81f);
                samples++;
            }
        });
        Assert.IsTrue(float.IsNaN(outcome.DownAt), $"stands 20 s (down at {outcome.DownAt})");
        Assert.IsGreaterThan(0.85f, outcome.EndHeight);
        Assert.IsGreaterThan(0.95f, outcome.GroundShare, "the floor carries the weight");
        Assert.IsLessThan(0.01f, outcome.GhostShare, "no outside force (the pair is internal)");
        Assert.IsLessThan(0.015f, outcome.MaxGap);
        Assert.IsGreaterThan(0.8f, carried / Math.Max(1, samples), "the pair carries the weight");
    }

    [TestMethod]
    public void S1_PairRunIsDeterministic()
    {
        string Checksum()
        {
            using var game = new BoxingGame(FighterTuning.SupportPairStand, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
            for (var i = 0; i < 240 * 3; i++)
            {
                game.Step(default, Dt);
            }

            Assert.IsTrue(game.Cpu.LocomotionLayer is { Armed: true, Grounded: >= 3 }, "the layer ran and settled");
            var hash = new HashCode();
            foreach (var id in game.Cpu.AllParts)
            {
                var s = game.World.GetState(id);
                hash.Add(s.Position);
                hash.Add(s.Orientation);
            }

            return hash.ToHashCode().ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        Assert.AreEqual(Checksum(), Checksum());
    }
}
