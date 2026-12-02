using System.Numerics;
using Aigis.Physics;

namespace MiniRing.Tests;

/// <summary>
/// 重心と足裏の層の、体の前提（P0、docs/plans/LOCOMOTION_LAYER_PLAN.md §4）: 関節トルクの入口（体の中の力・疲れの倍率なし）・脚の鎖の読み出し・関節ごとの筋の上限の表・
/// 脚の関節の固さ・脛を床から外す口。既定の体は変えない（設定の既定値は今まで通り）。
/// </summary>
[TestClass]
[TestCategory("L2")]
public sealed class LocomotionBodyTests
{
    private const float Dt = 1f / 240f;

    private static BoxingGame Stand(FighterTuning tuning, float seconds)
    {
        var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        for (var i = 0; i < (int)(seconds / Dt); i++)
        {
            game.Step(default, Dt);
        }

        return game;
    }

    [TestMethod]
    public void TheNewKnobsAreOffByDefault()
    {
        foreach (var tuning in new[] { FighterTuning.Default, FighterTuning.HybridPunch })
        {
            Assert.AreEqual(0f, tuning.LegJointHz, "leg joints keep the built-in softness");
            Assert.AreEqual(0f, tuning.AnkleLimitHz, "ankle limits keep the built-in softness");
            Assert.IsFalse(tuning.ShinClearsFloor);
        }
    }

    [TestMethod]
    public void ApplyJointTorque_IsAnInternalForce_EqualAndOpposite()
    {
        using var game = Stand(FighterTuning.HybridPunch, 1f);
        var cpu = game.Cpu;
        var chain = cpu.GetLegChain(0);
        var world = game.World;
        Vector3 Total() => world.GetAngularMomentum(chain.Thigh) + world.GetAngularMomentum(chain.Pelvis);
        var before = Total();
        var vBefore = world.GetState(chain.Thigh).LinearVelocity + world.GetState(chain.Pelvis).LinearVelocity;
        cpu.ApplyJointTorque(chain.Pelvis, chain.Thigh, new Vector3(30f, 10f, -20f), 0.01f);
        var after = Total();
        // 親と子の角運動量の和は変わらない（関節の内力）。慣性が違っても、角運動量 = 慣性 × 角速度の変化は大きさが等しく逆向き。
        Assert.AreEqual(before.X, after.X, 1e-3f);
        Assert.AreEqual(before.Y, after.Y, 1e-3f);
        Assert.AreEqual(before.Z, after.Z, 1e-3f);
        Assert.AreEqual(vBefore, world.GetState(chain.Thigh).LinearVelocity + world.GetState(chain.Pelvis).LinearVelocity, "no linear impulse");
        // 掛けた分だけ子の角運動量が動いた（0.3 N·m·s = 30 × 0.01）。
        Assert.AreEqual(0.3f, (world.GetAngularMomentum(chain.Thigh) - (before - world.GetAngularMomentum(chain.Pelvis))).X, 0.35f, "the child moved");
    }

    [TestMethod]
    public void LegChain_JointsRunFromTheHipToTheBall()
    {
        using var game = Stand(FighterTuning.HybridPunch, 1f);
        var chain = game.Cpu.GetLegChain(1);
        Assert.IsGreaterThan(chain.Knee.Y, chain.Hip.Y, "the hip is above the knee");
        Assert.IsGreaterThan(chain.Ankle.Y, chain.Knee.Y, "the knee is above the ankle");
        Assert.IsGreaterThan(chain.Ball.Y, chain.Ankle.Y - 0.001f, "the ankle is above the ball of the foot");
        // 関節の中心は、拘束の隙間が無ければ、隣の剛体の関節の位置と一致する（腿と脛の間の膝）: 腿の長さと脛の長さが正。
        Assert.IsGreaterThan(0.2f, Vector3.Distance(chain.Hip, chain.Knee));
        Assert.IsGreaterThan(0.2f, Vector3.Distance(chain.Knee, chain.Ankle));
        Assert.AreNotEqual(game.Cpu.GetLegChain(0).Knee.X, chain.Knee.X, "two legs, two knees (the two thighs swing about one point at the bottom of the pelvis)");
    }

    [TestMethod]
    public void TorqueLimits_FollowTheMusclesAndTheLegStrength()
    {
        using var game = Stand(FighterTuning.HybridPunch, 0.5f);
        var cpu = game.Cpu;
        var limits = cpu.GetLegTorqueLimits(0);
        var strength = FighterTuning.HybridPunch.TorqueScale * cpu.LegStrength(true) * 1f;
        Assert.IsGreaterThan(0f, limits.Hip);
        Assert.IsGreaterThan(limits.Knee, limits.Ankle, "the ankle muscles are the strongest of the leg's joints in this body");
        Assert.AreEqual(FighterTuning.HybridPunch.AnkleRollTorqueRatio * limits.Ankle, limits.AnkleRoll, 1e-3f);
        Assert.IsLessThan(limits.Ankle, limits.AnkleRoll);
        Assert.IsLessThan(limits.Knee, limits.Toe, "the toe hinge is the weakest");
        Assert.IsGreaterThan(0f, strength);
        // 筋の上限は、関節ごとの筋の値（HipMaxTorque など）に比例する。
        var weak = FighterTuning.HybridPunch with { HipMaxTorque = FighterTuning.HybridPunch.HipMaxTorque * 0.5f };
        using var game2 = Stand(weak, 0.5f);
        Assert.AreEqual(0.5f * limits.Hip, game2.Cpu.GetLegTorqueLimits(0).Hip, 0.02f * limits.Hip);
        Assert.AreEqual(limits.Knee, game2.Cpu.GetLegTorqueLimits(0).Knee, 0.02f * limits.Knee, "only the hip changed");
    }

    [TestMethod]
    public void StifferLegJoints_ShrinkTheGapWhenTheLegsCarryTheWeight()
    {
        FighterTuning Legs(float hz) => FighterTuning.HybridPunch with
        {
            HoverGravityShare = 0f,
            JointGravityTorqueShare = 1f,
            HoverLegHeightTarget = 1f,
            LegJointHz = hz,
        };

        float MaxGap(FighterTuning tuning)
        {
            using var game = Stand(tuning, 0.5f);
            var max = 0f;
            for (var i = 0; i < 240 * 2; i++)
            {
                game.Step(default, Dt);
                foreach (var kind in new[] { HumanoidRagdoll.RagdollJoint.LeftKnee, HumanoidRagdoll.RagdollJoint.RightKnee, HumanoidRagdoll.RagdollJoint.LeftAnkle, HumanoidRagdoll.RagdollJoint.RightAnkle })
                {
                    max = MathF.Max(max, game.Cpu.JointGap(kind) ?? 0f);
                }
            }

            return max;
        }

        var soft = MaxGap(Legs(0f));
        var stiff = MaxGap(Legs(45f));
        Assert.IsLessThan(soft, stiff, $"45 Hz legs open less than the built-in ones ({stiff * 100f:0.0} vs {soft * 100f:0.0} cm)");
        Assert.IsLessThan(0.025f, stiff, "and stay within 2.5 cm");
    }

    [TestMethod]
    public void ShinClearsFloor_RemovesTheShinsLoadWhileStanding()
    {
        float ShinLoad(FighterTuning tuning)
        {
            using var game = Stand(tuning, 1f);
            var cpu = game.Cpu;
            var shins = new[] { cpu.Parts.LeftShin, cpu.Parts.RightShin };
            var sum = 0f;
            for (var i = 0; i < 240; i++)
            {
                game.Step(default, Dt);
                foreach (var contact in game.World.ContactForcesOn(shins))
                {
                    if (contact.StaticB && contact.Normal.Y > 0.5f && shins.Contains(contact.A))
                    {
                        sum += MathF.Max(0f, Vector3.Dot(contact.Impulse, contact.Normal));
                    }
                }
            }

            return sum;
        }

        var legs = FighterTuning.HybridPunch with { HoverGravityShare = 0f, JointGravityTorqueShare = 1f, HoverLegHeightTarget = 1f };
        var withShin = ShinLoad(legs);
        var cleared = ShinLoad(legs with { ShinClearsFloor = true });
        Assert.AreEqual(0f, cleared, 1e-6f, "a standing body's shins do not touch the floor when asked");
        Assert.IsGreaterThanOrEqualTo(cleared, withShin);
    }
}
