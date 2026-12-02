using System.Numerics;
using Aigis.Physics;
using MiniRing.Diagnostics;

namespace MiniRing.Tests;

/// <summary>
/// 重心と足裏の層の、体の前提（P0、docs/plans/LOCOMOTION_LAYER_PLAN.md §4）: 関節トルクの入口（体の中の力・疲れの倍率なし）・脚の鎖の読み出し・関節ごとの筋の上限の表・
/// 脚の関節の固さ・脛を床から外す口。既定の体は変えない（設定の既定値は今まで通り）。
/// </summary>
[TestClass]
[TestCategory("L2")]
[TestCategory("slow")]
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
        var childBefore = world.GetAngularMomentum(chain.Thigh);
        var parentBefore = world.GetAngularMomentum(chain.Pelvis);
        var vBefore = world.GetState(chain.Thigh).LinearVelocity + world.GetState(chain.Pelvis).LinearVelocity;
        var torque = new Vector3(30f, 10f, -20f);
        cpu.ApplyJointTorque(chain.Pelvis, chain.Thigh, torque, 0.01f);
        // 子の角運動量は トルク × 時間 だけ増え、親は同じだけ減る（関節の内力: 角運動量 = 慣性 × 角速度の変化が、等しく逆向き）。
        var childChange = world.GetAngularMomentum(chain.Thigh) - childBefore;
        var parentChange = world.GetAngularMomentum(chain.Pelvis) - parentBefore;
        Assert.AreEqual(0.3f, childChange.X, 5e-3f);
        Assert.AreEqual(0.1f, childChange.Y, 5e-3f);
        Assert.AreEqual(-0.2f, childChange.Z, 5e-3f);
        Assert.AreEqual(-childChange.X, parentChange.X, 5e-3f);
        Assert.AreEqual(-childChange.Y, parentChange.Y, 5e-3f);
        Assert.AreEqual(-childChange.Z, parentChange.Z, 5e-3f);
        Assert.AreEqual(vBefore, world.GetState(chain.Thigh).LinearVelocity + world.GetState(chain.Pelvis).LinearVelocity, "no linear impulse");
        Assert.Throws<ArgumentException>(() => cpu.ApplyJointTorque(chain.Pelvis, chain.Thigh, new Vector3(float.NaN, 0f, 0f), 0.01f));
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
        Assert.IsGreaterThan(0f, limits.Hip);
        Assert.AreEqual(FighterTuning.HybridPunch.AnkleRollTorqueRatio * limits.Ankle, limits.AnkleRoll, 1e-3f);
        Assert.IsLessThan(limits.Ankle, limits.AnkleRoll);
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
        Assert.IsGreaterThan(0f, withShin, "without the switch the shins do take load (so the zero above means something)");
    }

    /// <summary>
    /// P0b（計画 §7）: 外の補助を全部 0 にした体が、足裏の点へ配った床の力を脚の関節トルク（ヤコビアン転置）で出すだけで立てる。
    /// 立てる条件は「脚の内蔵サーボ（床の力のトルクとは別に足される内蔵のバネ）が床の力のトルクと喧嘩しない」ことで、既定の 22 Hz では 4 秒以内に崩れる（3・8・12・16 Hz も 20 秒以内に崩れ、立つ幅は 5〜6 Hz だけと狭い）
    /// （サーボの目標と姿勢のずれが、体重を支えるトルクにそのまま足される）。5 Hz なら 4 秒立つ（20 秒でも確かめた: LocomotionP0bProbe）。
    /// </summary>
    [TestMethod]
    public void P0b_LegsStandOnTheFloorForceAloneWhenTheBuiltInServoDoesNotFightIt()
    {
        var (downAt, endHeight, groundShare, ghostShare, maxGap) = RunBench(LocomotionP0bProbe.Bare(legHz: 45f, servoHz: 5f), 4f);
        Assert.IsTrue(float.IsNaN(downAt), "stays up for 4 s");
        Assert.IsGreaterThan(0.8f, endHeight, "pelvis stays high (not sitting on its heels)");
        Assert.IsGreaterThan(0.95f, groundShare, "the floor carries the body's weight (through the soles)");
        Assert.IsLessThan(0.01f, ghostShare, "no outside force or hover holds the body");
        Assert.IsLessThan(0.015f, maxGap, "joints stay together (the legs' constraints are stiff enough)");

        var (fallAt, fallHeight, _, _, _) = RunBench(LocomotionP0bProbe.Bare(legHz: 45f, servoHz: FighterTuning.HybridPunch.LegServoHz), 4f);
        Assert.IsTrue(!float.IsNaN(fallAt) || fallHeight < 0.8f, "with the default built-in leg servo (22 Hz) fighting the floor-force torques, the body gives way within 4 s");
    }

    /// <summary>
    /// P3a: 重心と足裏の層（<see cref="FighterTuning.LocomotionStand"/>）そのものが、外の補助 0 で 4 秒立つ（検査台でなく、設定の層）。内蔵サーボは立っている間切れ、
    /// 層が足裏の点へ配った床の力と姿勢の PD だけが脚を駆動する。足裏が着いている・外の力が 0・関節がつながっている・骨盤が高い。
    /// 層を切った同じ設定（<c>Locomotion = null</c>）は、外の補助 0 では立てない（層が体重を持っている確かめ）。
    /// </summary>
    [TestMethod]
    public void P3a_TheLayerStandsTheBodyOnTheSolesAlone()
    {
        var withLayer = LocomotionLayerHarness.RunStand(FighterTuning.LocomotionStand, 4f);
        Assert.IsTrue(float.IsNaN(withLayer.DownAt), "the layer keeps the body up for 4 s");
        Assert.IsGreaterThan(0.85f, withLayer.EndHeight);
        Assert.IsGreaterThan(0.95f, withLayer.GroundShare);
        Assert.IsLessThan(0.01f, withLayer.GhostShare, "no outside force");
        Assert.IsLessThan(0.015f, withLayer.MaxGap);

        var without = LocomotionLayerHarness.RunStand(FighterTuning.LocomotionStand with { Locomotion = null }, 4f);
        Assert.IsFalse(float.IsNaN(without.DownAt), "without the layer, an outside-aid-free body does not stand");
    }

    /// <summary>
    /// P3b: 層が配った床の力と、実際に床から受けた力が合う。ずれの 2 つの原因（P3b の 2 回目）を直した結果:
    /// (1) 姿勢の PD のトルクのうち、足先の力として出る成分を除く（<c>PostureNullSpace</c>）、(2) 脚が伸び切った先は出せない縦の力の上積みを指令に含めない（<c>HeightForceLimit</c>）。
    /// 比べるのは同じビルドの中（直す前の設定: 射影なし・上限なし）。体重移動（0.5 秒で前足へ 75%）を含む 4 秒で、配った合計と床の合計の差の平均（体重の割合）。
    /// </summary>
    [TestMethod]
    public void P3b_DistributedFloorForceMatchesTheFloor()
    {
        static float? Shift(float t) => t < 2f ? null : 0.5f - (0.25f * Smooth(Math.Clamp((t - 2f) / 0.5f, 0f, 1f)));
        var fixedTuning = FighterTuning.LocomotionStand with { Locomotion = FighterTuning.LocomotionStand.Locomotion! with { AnkleRollStiffness = 2f } };
        var before = FighterTuning.LocomotionStand with { Locomotion = fixedTuning.Locomotion! with { PostureNullSpace = false, HeightForceLimit = 0f } };
        var after = LocomotionLayerHarness.RunStand(fixedTuning, 4f, shift: Shift);
        var baseline = LocomotionLayerHarness.RunStand(before, 4f, shift: Shift);
        Assert.IsTrue(float.IsNaN(after.DownAt), "the body holds the shifted weight for 4 s");
        Assert.IsLessThan(0.06f, after.DiffMean, "distributed force matches the floor force within 6% of body weight");
        Assert.IsLessThan(baseline.DiffMean * 0.5f, after.DiffMean, "at least twice as close as without the projection and the force limit");
    }

    /// <summary>
    /// P3b: 体重を前足へ移して保ち、後ろ足へ移して保ち、前足へ戻す（置き場 0.25 ↔ 0.75、移る 0.5 秒・保つ 1.5 秒）。足ごとの荷重の割合が目標へ向かい、
    /// 前足から後ろ足への移りまで立っている。足首のロール・前後の剛さ（P3b の 1・3 回目）と、力のずれの修正（2 回目）の合わせ。測りは「荷重の割合」（物理量）。
    /// 最後の前足へ戻る区間は、姿勢の固さの隣（3 Hz・8 Hz）で 7〜8 秒に倒れるので、見ない。
    /// </summary>
    [TestMethod]
    public void P3b_WeightMovesFromOneFootToTheOtherAndTheBodyKeepsStanding()
    {
        static float? Program(float t)
        {
            if (t < 2f)
            {
                return null;
            }

            float Between(float a, float b, float start) => a + ((b - a) * Smooth(Math.Clamp((t - start) / 0.5f, 0f, 1f)));
            return t < 4f ? Between(0.5f, 0.25f, 2f) : t < 6f ? Between(0.25f, 0.75f, 4f) : Between(0.75f, 0.25f, 6f);
        }

        var samples = new List<(float Time, float Share)>();
        var outcome = LocomotionLayerHarness.RunStand(FighterTuning.LocomotionStand, 6.4f, shift: Program, observe: (t, cpu, _) =>
        {
            if (t > 2f && cpu.State == FighterState.Standing)
            {
                var s = MiniRing.Locomotion.LocomotionState.Measure(cpu, BoxingGame.RingSurfaceHeight, MiniRing.Locomotion.LocomotionParameters.Default);
                var sum = s.FootLoad[0] + s.FootLoad[1];
                if (sum > 1e-6f)
                {
                    samples.Add((t, s.FootLoad[0] / sum));
                }
            }
        });
        Assert.IsTrue(float.IsNaN(outcome.DownAt), "the body keeps standing through the move to the rear foot");
        double Mean(float from, float to) => samples.Where(x => x.Time >= from && x.Time < to).Average(x => (double)x.Share);
        Assert.IsGreaterThan(0.65, Mean(3f, 4f), "weight on the front foot while it is the target (0.75)");
        Assert.IsLessThan(0.45, Mean(5.2f, 6f), "weight on the rear foot while it is the target (foot 0 share 0.25)");
    }

    /// <summary>
    /// P3b の 6 回目: 体重を片足へほぼ乗せ切る（置き場 0.1）間、体が立っている足を軸にヨー（鉛直まわり）で回り出さない。ヨーの保持が無いと、床のモーメントの目標にヨーの項がなく、
    /// 骨盤が 1 秒で約 70° 回る（測り: 3.7 秒の 176° が 5.0 秒に 105°）。測りは骨盤の前向きの、落ち着いた時の向きからの水平の角度のずれ（物理量）。
    /// </summary>
    [TestMethod]
    public void P3b_YawHoldKeepsTheBodyFromSpinningAboutTheStanceFoot()
    {
        static float? Program(float t) => t < 2f ? null : 0.5f - (0.4f * Smooth(Math.Clamp((t - 2f) / 0.5f, 0f, 1f)));

        static float MaxYawDriftDegrees(FighterTuning tuning)
        {
            var reference = float.NaN;
            var maxDrift = 0f;
            LocomotionLayerHarness.RunStand(tuning, 5f, shift: Program, observe: (t, cpu, _) =>
            {
                if (cpu.State != FighterState.Standing)
                {
                    return;
                }

                var forward = Vector3.Transform(Vector3.UnitZ, cpu.World.GetState(cpu.Parts.Pelvis).Orientation);
                var yaw = MathF.Atan2(forward.X, forward.Z);
                if (t < 1.9f)
                {
                    reference = yaw;
                }
                else if (!float.IsNaN(reference))
                {
                    var drift = MathF.Abs(MathF.IEEERemainder(yaw - reference, 2f * MathF.PI));
                    maxDrift = MathF.Max(maxDrift, drift * 180f / MathF.PI);
                }
            });
            return maxDrift;
        }

        var held = MaxYawDriftDegrees(FighterTuning.LocomotionStand);
        var free = MaxYawDriftDegrees(FighterTuning.LocomotionStand with { Locomotion = FighterTuning.LocomotionStand.Locomotion! with { YawHoldHz = 0f } });
        Assert.IsLessThan(15f, held, "with the yaw hold the pelvis stays facing the same way");
        Assert.IsGreaterThan(3f * held, free, "without the hold the body spins about the stance foot");
    }

    private static float Smooth(float x) => x * x * x * (10f + (x * ((6f * x) - 15f)));

    /// <summary>
    /// P3a: 層の試合は決定的（CLAUDE.md §1.6）。層の設定は <c>FighterTuning</c>（記録の頭に入る）にあり、同じ設定・同じ入力なら全部の部位の位置が同じ。
    /// </summary>
    [TestMethod]
    public void P3a_LayerRunIsDeterministic()
    {
        string Checksum()
        {
            using var game = new BoxingGame(FighterTuning.LocomotionStand, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
            for (var i = 0; i < 240 * 3; i++)
            {
                game.Step(default, Dt);
            }

            Assert.IsTrue(game.Cpu.LocomotionLayer is { Armed: true, Grounded: >= 3 }, "the layer ran and settled (so the checksum covers its torques)");
            Assert.AreEqual(0, game.Cpu.LocomotionLayer!.NonFiniteSkips);
            var hash = new System.HashCode();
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

    /// <summary>
    /// 層が脚の内蔵サーボを切るのは立っている間だけ。倒れた（死んだ・ダウンした）ら、層の旗が残らず、サーボが戻る
    /// （<c>TickDown</c> の早期 return は <c>DriveBody</c> を通らないので、旗でなく状態で見る）。
    /// </summary>
    [TestMethod]
    public void P3a_LegServosComeBackWhenTheBodyIsNoLongerStanding()
    {
        using var game = new BoxingGame(FighterTuning.LocomotionStand, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        for (var i = 0; i < 480; i++)
        {
            game.Step(default, Dt);
        }

        Assert.IsTrue(game.Cpu.LocomotionSilencesLegs, "standing under the layer: the built-in servos are silent");
        game.Cpu.Die("test");
        for (var i = 0; i < 60; i++)
        {
            game.Step(default, Dt);
        }

        Assert.IsFalse(game.Cpu.LocomotionSilencesLegs, "no longer standing: the servos are back");
    }

    private static (float DownAt, float EndHeight, float GroundShare, float GhostShare, float MaxGap) RunBench(FighterTuning tuning, float seconds)
    {
        using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        var cpu = game.Cpu;
        var bench = new LocomotionP0bProbe.StandBench(cpu.TotalMass * 9.81f, 4f, 400f, 2f * MathF.Sqrt(400f) * 0.7f);
        cpu.ControlHook = bench.Run;
        using var ledger = new BalanceLedger(game, g => g.Cpu);
        var downAt = float.NaN;
        var ground = 0.0;
        var ghost = 0.0;
        var n = 0;
        var maxGap = 0f;
        var joints = new[]
        {
            HumanoidRagdoll.RagdollJoint.LeftHip, HumanoidRagdoll.RagdollJoint.RightHip, HumanoidRagdoll.RagdollJoint.LeftKnee,
            HumanoidRagdoll.RagdollJoint.RightKnee, HumanoidRagdoll.RagdollJoint.LeftAnkle, HumanoidRagdoll.RagdollJoint.RightAnkle,
        };
        for (var i = 0; i < (int)(seconds / Dt); i++)
        {
            var t = (i + 1) * Dt;
            game.Step(default, Dt);
            if (float.IsNaN(downAt) && (cpu.State != FighterState.Standing || cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight < 0.5f))
            {
                downAt = t;
            }

            if (t > 1f && ledger.Record(t, Dt) is { } frame)
            {
                ground += frame.Ground.Y / frame.Weight;
                ghost += (Math.Abs(frame.GhostForce.Y) + new Vector2(frame.GhostForce.X, frame.GhostForce.Z).Length()) / frame.Weight;
                n++;
                foreach (var kind in joints)
                {
                    maxGap = MathF.Max(maxGap, cpu.JointGap(kind) ?? 0f);
                }
            }
        }

        return (downAt, cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight, (float)(ground / Math.Max(1, n)), (float)(ghost / Math.Max(1, n)), maxGap);
    }
}
