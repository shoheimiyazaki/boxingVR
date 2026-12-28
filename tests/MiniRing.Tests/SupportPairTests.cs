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

    /// <summary>
    /// S2: 体重を片足へ乗せ切っても倒れない（足の向きを保つ PD が無いと、足が縁で転がって約 4.5 秒に倒れた）。荷重がその足へ寄る（捕捉点の帰還が圧力中心を動かす）。
    /// </summary>
    [TestMethod]
    public void S2_ShiftingAllWeightToOneFootDoesNotTopple()
    {
        var best = 0f;
        var outcome = LocomotionLayerHarness.RunStand(FighterTuning.SupportPairStand, 9f, shift: t => t > 2f ? 0f : null, observe: (t, f, frame) =>
        {
            if (t > 3f && frame is not null)
            {
                best = MathF.Max(best, MathF.Max(frame.FootForce[0].Y, frame.FootForce[1].Y) / (f.TotalMass * 9.81f));
            }
        });
        Assert.IsTrue(float.IsNaN(outcome.DownAt), $"stands 9 s after shifting (down at {outcome.DownAt})");
        Assert.IsGreaterThan(0.75f, best, "most of the weight reaches the one foot");
        Assert.IsLessThan(0.01f, outcome.GhostShare, "no outside force");
    }

    /// <summary>
    /// S2 の続き: 脚の重さを骨盤が持つ（<c>LegSelfWeight</c>）と、荷重が抜けた足が立っている足の方へ滑らない。持たないと（対照）、脚の重さを内蔵サーボが関節で受け止め、
    /// その上向きの力が傾いた脚の分だけ足を横へ押す。その横の力で足が滑るかは床の摩擦の限界（係数 × 垂直の力）との比べで決まる。
    /// 2026-12-04（体の版 116、クーロンの摩擦）: 平らに着いた足の摩擦の上限が Bepu 2.4 の「接点の垂直の力積の平均」（本当の 1/4）から係数 × 垂直の力の合計に戻り、
    /// 荷重の抜けた足でも横の力が上限の内に収まって、持たない対照も 0.65 cm しか滑らなくなった（持つ 0.52 cm。前の世界は 9.3 cm 対 1.1 cm）。
    /// 「持たないと数倍滑る」は摩擦が足りない床での関係なので、本当の摩擦では「持っても悪くならない・どちらも小さい」を見て、
    /// 数倍の差は前の摩擦の世界（<c>TotalFriction = false</c>、滑りやすい床の代わり）で見る。
    /// </summary>
    [TestMethod]
    public void S2_CarryingTheLegWeightKeepsTheUnloadedFootFromSliding()
    {
        float Slide(float legWeight, bool totalFriction = true)
        {
            var tuning = FighterTuning.SupportPairStand with { TotalFriction = totalFriction, Locomotion = FighterTuning.SupportPairStand.Locomotion! with { LegSelfWeight = legWeight } };
            var origin = new System.Numerics.Vector3[2];
            var captured = false;
            var most = 0f;
            var outcome = LocomotionLayerHarness.RunStand(tuning, 6f, shift: t => t > 2f ? 0f : null, observe: (t, f, _) =>
            {
                if (t < 2f)
                {
                    return;
                }

                for (var foot = 0; foot < 2; foot++)
                {
                    var heel = f.World.GetState(f.GetLegChain(foot).Heel).Position;
                    if (!captured && foot == 0)
                    {
                        origin[0] = heel;
                        origin[1] = f.World.GetState(f.GetLegChain(1).Heel).Position;
                        captured = true;
                    }

                    most = MathF.Max(most, (heel - origin[foot]).Length());
                }
            });
            Assert.IsTrue(float.IsNaN(outcome.DownAt), $"stands (leg weight {legWeight}, down at {outcome.DownAt})");
            return most;
        }

        var carried = Slide(FighterTuning.SupportPairStand.Locomotion!.LegSelfWeight);
        var control = Slide(0f);
        Assert.IsLessThan(0.05f, carried, "the unloaded foot stays (travel in m)");
        // 本当の摩擦では、持たない対照もほとんど滑らない（上限の内）。持つ方が悪くならないこと（2 mm は測りの揺れ）。
        Assert.IsLessThan(control + 0.002f, carried, $"carrying the leg weight does not make the foot slide more ({carried * 100f:0.00} cm vs {control * 100f:0.00} cm without)");

        // 摩擦が足りない床（前の世界）では、持たないと足が数倍滑る。
        var slipperyCarried = Slide(FighterTuning.SupportPairStand.Locomotion!.LegSelfWeight, totalFriction: false);
        var slipperyControl = Slide(0f, totalFriction: false);
        Assert.IsGreaterThan(3f * slipperyCarried, slipperyControl, "on a floor with too little friction, without it the foot slides toward the standing foot (several times the carried slide)");
    }

    /// <summary>S2: 向きの目標（ヨー）を渡すと、骨盤の向きがその向きへ回る（足裏の摩擦が出せるヨーのモーメントの範囲）。立ったまま。</summary>
    [TestMethod]
    public void S2_TheHeadingGoalTurnsThePelvis()
    {
        const float turn = 0.5f;
        // 目標のヨー = 落ち着いたときの向き + delta（delta = null なら目標なし = 対照）。向きは delta の符号の側へ回り、目標なしでは回らない。
        float Turned(float? delta)
        {
            var yaw0 = float.NaN;
            var yawEnd = 0f;
            var outcome = LocomotionLayerHarness.RunStand(FighterTuning.SupportPairStand, 9f, yaw: t => t > 2f && delta is { } d && !float.IsNaN(yaw0) ? yaw0 + d : null, observe: (t, f, _) =>
            {
                var heading = Heading(f);
                if (float.IsNaN(yaw0) && t > 1.5f)
                {
                    yaw0 = heading;
                }

                yawEnd = heading;
            });
            Assert.IsTrue(float.IsNaN(outcome.DownAt), $"stands while turning (delta {delta}, down at {outcome.DownAt})");
            return MathF.IEEERemainder(yawEnd - yaw0, 2f * MathF.PI);
        }

        var toward = Turned(turn);
        var away = Turned(-turn);
        var control = Turned(null);
        Assert.IsGreaterThan(0.7f * turn, toward, $"the pelvis turned {toward:F2} rad toward the goal {turn} rad");
        Assert.IsLessThan(-0.7f * turn, away, $"the pelvis turned {away:F2} rad toward the goal {-turn} rad");
        Assert.IsLessThan(0.25f * turn, MathF.Abs(control), $"without a goal the heading stays ({control:F2} rad)");

        static float Heading(Fighter f)
        {
            var forward = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitZ, f.World.GetState(f.Parts.Pelvis).Orientation);
            return MathF.Atan2(forward.X, forward.Z);
        }
    }

    /// <summary>仮想の足裏: 足の向きの前後・左右へ中心から外向きにマージンだけ広がる（軸ごと。中心線の上の軸はずらさない）。足を回せば広げた点も同じだけ回る。</summary>
    [TestMethod]
    public void TheVirtualSoleGrowsAlongTheFootAxes_AndFollowsTheFootYaw()
    {
        var center = new Vector2(0.3f, -0.2f);
        var corner = center + new Vector2(0.04f, 0.09f); // 足のローカルで右前の角（向き 0: x = 横、z = 前）
        var grown = LocomotionLayer.ExpandedPoint(corner, center, 0f, 0.02f);
        Assert.AreEqual(0.06f, grown.X - center.X, 1e-5f, "sideways by the margin");
        Assert.AreEqual(0.11f, grown.Y - center.Y, 1e-5f, "forward by the margin");

        // 中心線の上の点（横のずれ 0）は横へはずらさない。近い点（横 2.5 mm）は連続に小さく（傾き 0.25）ずらす。
        var near = LocomotionLayer.ExpandedPoint(center + new Vector2(0.0025f, 0.09f), center, 0f, 0.02f);
        Assert.AreEqual(0.0025f + (0.02f * 0.25f), near.X - center.X, 1e-5f);
        var onAxis = LocomotionLayer.ExpandedPoint(center + new Vector2(0f, 0.09f), center, 0f, 0.02f);
        Assert.AreEqual(0f, onAxis.X - center.X, 1e-5f);
        Assert.AreEqual(0.11f, onAxis.Y - center.Y, 1e-5f);

        // 足を 0.7 rad 回す: 中心まわりに点も回せば、広げた点も同じに回る。
        const float yaw = 0.7f;
        var (sin, cos) = MathF.SinCos(yaw);
        Vector2 Rotate(Vector2 v) => new((v.X * cos) + (v.Y * sin), (-v.X * sin) + (v.Y * cos));
        var turnedCorner = center + Rotate(corner - center);
        var turnedGrown = LocomotionLayer.ExpandedPoint(turnedCorner, center, yaw, 0.02f);
        var expected = center + Rotate(grown - center);
        Assert.AreEqual(expected.X, turnedGrown.X, 1e-5f);
        Assert.AreEqual(expected.Y, turnedGrown.Y, 1e-5f);

        Assert.AreEqual(corner, LocomotionLayer.ExpandedPoint(corner, center, 0f, 0f), "margin 0 leaves the point");
    }

    /// <summary>仮想の足裏（広げ量 2 cm）を通る道（<c>ExpandSole</c>）: 外の力 0 のまま、体重を片足へ寄せても立つ。配りの作用点は足ごとに外へずれる（足の点より外）。</summary>
    [TestMethod]
    public void S2_AVirtualSoleStillStandsAndMovesTheApplicationPoints()
    {
        var tuning = FighterTuning.SupportPairStand with { Locomotion = FighterTuning.SupportPairStand.Locomotion! with { SoleMargin = 0.02f } };
        var spread = 0f;
        var outcome = LocomotionLayerHarness.RunStand(tuning, 7f, shift: t => t > 2f ? 0.15f : null, observe: (t, f, _) =>
        {
            if (t > 1.5f && f.LocomotionLayer is { Armed: true } layer)
            {
                var chain = f.GetLegChain(0);
                spread = MathF.Max(spread, MathF.Abs(layer.DistributedCops.Foot0.X - f.World.GetState(chain.Heel).Position.X));
            }
        });
        Assert.IsTrue(float.IsNaN(outcome.DownAt), $"stands with a virtual sole (down at {outcome.DownAt})");
        Assert.IsLessThan(0.01f, outcome.GhostShare, "no outside force");
        Assert.IsGreaterThan(0f, spread, "the distribution's application points are computed (finite, nonzero spread)");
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

    /// <summary>
    /// S2 の続き 2: 重心の基準を足裏の中心を結ぶ線の上に置く（<c>SettledOffsetShare</c> 0）と、脚の重さを全部骨盤が持っても（LegSelfWeight 1）後ろの押しが立つ。
    /// 落ち着いた位置のままだと（対照）、重心が足裏の中心の後ろ 5 cm に落ち着き、後ろの余裕が足りず同じ押しで倒れる。押しは重心の速さ（全質量 × 速さ）。
    /// 測った限界（足の箱 40 Hz、LegSelfWeight 1）: 基準 足裏の中心 → 0.25 m/s まで立つ、落ち着いた位置 → 0.16 立つ・0.2 倒れる。押し 0.2 は両者の間。
    /// </summary>
    [TestMethod]
    public void S2_ReferenceOverTheSolesKeepsTheBackPushWithFullLegWeight()
    {
        bool Stands(float offsetShare)
        {
            var tuning = FighterTuning.SupportPairStand with { Locomotion = FighterTuning.SupportPairStand.Locomotion! with { LegSelfWeight = 1f, SettledOffsetShare = offsetShare } };
            var outcome = LocomotionLayerHarness.RunStand(tuning, 8f, bodyPush: new System.Numerics.Vector2(-0.2f, 0f), pushByTotalMass: true);
            return float.IsNaN(outcome.DownAt);
        }

        Assert.IsTrue(Stands(FighterTuning.SupportPairStand.Locomotion!.SettledOffsetShare), "reference over the sole centres: stands the back push");
        Assert.IsFalse(Stands(1f), "reference where it settled (control): the back margin is gone and the push topples it");
    }

    /// <summary>
    /// 部品の積み重ね（StandController）の足の駆動を対の道（FootDriveKind.Pair）にすると、胸だけへの押し（総質量 × 速さの力積を胸へ。体幹が先に振られる）に、関節の道より強い（止まった立ちの 10 秒、踏み出し無し）:
    /// 対 0.30 / 0.30 / 0.35 / 0.40（前・後・左・右）、関節 0.20 / 0.20 / 0.25 / 0.25。全身へ同じ Δv を足す standbench では前後だけが対の道の勝ちで左右は関節の道が強い（docs/plans/SUPPORT_PAIR_PLAN.md B2）ので、この試験が守るのは「胸への押しで対が立つ」ことだけ。
    /// 限界の際は結果が割れるので、対は限界より下（0.30）、関節は限界より十分上（0.40）で比べる。
    /// </summary>
    [TestMethod]
    public void Stack_PairDriveHoldsChestPushes()
    {
        bool Stands(FootDriveKind kind, Vector2 push)
        {
            var pair = kind == FootDriveKind.Pair;
            var layer = new LocomotionTuning
            {
                Components = true,
                FootDrive = kind,
                SilenceLegServos = !pair,
                LegSelfWeight = pair ? 1f : 0f,
                FootFlatStiffness = 0.1f,
                FootCopMarginRatio = pair ? 0f : 0.1f,
                CaptureRate = pair ? 8f : 4f,
                SettledOffsetShare = pair ? 0f : 0.5f,
            };
            var tuning = pair ? FighterTuning.SupportPairStand with { Locomotion = layer } : FighterTuning.LocomotionStand with { Locomotion = layer };
            var outcome = LocomotionLayerHarness.RunStand(tuning, 8f, bodyPush: push, pushByTotalMass: true);
            return float.IsNaN(outcome.DownAt);
        }

        foreach (var (name, push) in new[] { ("front", new Vector2(0.3f, 0f)), ("back", new Vector2(-0.3f, 0f)), ("left", new Vector2(0f, 0.3f)) })
        {
            Assert.IsTrue(Stands(FootDriveKind.Pair, push), $"pair drive stands a {name} push of 0.3 m/s (centre of mass)");
        }

        Assert.IsFalse(Stands(FootDriveKind.Joint, new Vector2(0f, 0.4f)), "joint drive (control) cannot hold 0.4 m/s sideways without stepping");
    }

    /// <summary>
    /// 対の道の積み重ねで、足の箱（かかと・つま先）が自分の重さを床へ掛けると（<see cref="LocomotionTuning.FootSelfWeight"/> 0、既定）、全身へ同じ Δv を足す横の押し（standbench と同じ）に耐える。
    /// 足の箱の重さまで骨盤が持つ（1）と、荷重の抜けた足は垂直抗力が 0 で摩擦が効かず、押された速さのまま横へ滑って（0.45 m/s で 20 cm）支えを失う。
    /// 測った限界（左 / 右）: 既定 0.46 / 0.45、足の箱の重さも骨盤が持つ場合 0.37 / 0.36。限界の際は割れるので、既定の限界より下（0.42）で比べる。
    /// </summary>
    [TestMethod]
    public void Stack_PairDriveFootKeepsItsOwnWeightOnTheFloor_SoTheUnloadedFootDoesNotSlideAway()
    {
        bool Stands(float footSelfWeight, Vector2 direction)
        {
            var layer = FighterTuning.SupportPairStand.Locomotion! with
            {
                Components = true,
                FootDrive = FootDriveKind.Pair,
                FootCopMarginRatio = 0f,
                CaptureRate = 8f,
                SettledOffsetShare = 0f,
                FootSelfWeight = footSelfWeight,
            };
            using var game = new BoxingGame(FighterTuning.SupportPairStand with { Locomotion = layer }, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
            var cpu = game.Cpu;
            var forward = Vector3.Transform(Vector3.UnitZ, game.World.GetState(cpu.Parts.Pelvis).Orientation);
            forward.Y = 0f;
            forward = Vector3.Normalize(forward);
            var velocity = ((forward * direction.X) + (Vector3.Cross(Vector3.UnitY, forward) * direction.Y)) * 0.42f;
            for (var i = 0; i < 240 * 7; i++)
            {
                if (i == 240 * 3)
                {
                    foreach (var id in cpu.AllParts)
                    {
                        if (cpu.Owns(id))
                        {
                            game.World.ApplyLinearImpulse(id, velocity * game.World.GetMass(id));
                        }
                    }
                }

                game.Step(default, 1f / 240f);
                if (cpu.State != FighterState.Standing || cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight < 0.5f)
                {
                    return false;
                }
            }

            return true;
        }

        Assert.IsTrue(Stands(0f, new Vector2(0f, 1f)), "left push 0.42 (centre of mass): the foot keeps its own weight on the floor");
        Assert.IsTrue(Stands(0f, new Vector2(0f, -1f)), "right push 0.42");
        Assert.IsFalse(Stands(1f, new Vector2(0f, 1f)), "control: the pelvis carries the foot's weight too, so the unloaded foot has no friction and slides away");
    }

    /// <summary>
    /// 対の道の上限は体の強さから出る（固定の値ではない）: 脚の関節トルクの上限 = 関節の最大トルク × 体格 × 脚の筋肉の残り × 活力 × 張り（<see cref="Fighter.ControlScale"/>）。
    /// 張りを下げれば張りに比例し、脚の肉を削れば脚の強さに比例して、連続に下がる。無傷・張り 1 では今までの値と同じ（ControlScale 1 の掛け算は何も変えない）。
    /// </summary>
    [TestMethod]
    public void TheLimbLimitsOfThePairFollowToneAndTheMuscleLeft()
    {
        using var game = new BoxingGame(FighterTuning.SupportPairStand, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        var cpu = game.Cpu;
        for (var i = 0; i < 240; i++)
        {
            game.Step(default, 1f / 240f);
        }

        var full = cpu.GetLegTorqueLimits(0);
        Assert.AreEqual(1f, cpu.ControlScale, 1e-6f, "an unhurt, fully toned body drives at scale 1");
        Assert.IsGreaterThan(0f, full.Knee);

        // 張り: 意識を連続に下げると、上限が ControlScale に比例して連続に下がる（段が無い）。
        var previous = full.Knee;
        foreach (var concussion in new[] { 0.45f, 0.55f, 0.65f, 0.75f })
        {
            cpu.Concussion = concussion;
            game.Step(default, 1f / 240f);
            var limits = cpu.GetLegTorqueLimits(0);
            Assert.AreEqual(full.Knee * cpu.ControlScale, limits.Knee, 1e-3f * full.Knee, $"knee limit follows the tone at concussion {concussion}");
            Assert.AreEqual(full.Hip * cpu.ControlScale, limits.Hip, 1e-3f * full.Hip, "hip limit follows the tone");
            Assert.IsLessThan(previous, limits.Knee, "a lower tone gives a lower limit");
            previous = limits.Knee;
        }

        // 脚の肉: 削った量に応じて、その脚の上限だけが下がる（もう一方の脚は変わらない）。
        cpu.Concussion = 0f;
        for (var i = 0; i < 240; i++)
        {
            game.Step(default, 1f / 240f);
        }

        var other = cpu.GetLegTorqueLimits(1);
        var chain = cpu.GetLegChain(0);
        var before = cpu.GetLegTorqueLimits(0).Knee;
        var last = before;
        foreach (var fraction in new[] { 0.2f, 0.4f })
        {
            SupportPairProbe.ErodeFlesh(cpu, chain.Thigh, fraction);
            SupportPairProbe.ErodeFlesh(cpu, chain.Shin, fraction);
            game.Step(default, 1f / 240f);
            var knee = cpu.GetLegTorqueLimits(0).Knee;
            Assert.IsLessThan(last, knee, $"eroding {fraction:P0} of the leg muscle lowers the limit");
            last = knee;
        }

        Assert.IsLessThan(0.7f * before, last, "a 40% erosion takes a clear share of the leg's torque");
        Assert.AreEqual(other.Knee, cpu.GetLegTorqueLimits(1).Knee, 1e-3f * other.Knee, "the other leg keeps its strength");
    }

    /// <summary>足を動かさない操作元は、歩く向きと踏み出しの目標だけを 0 にし、手・顔・頭・ひねりはそのまま通す（入力は目標のまま。体の物理は変えない）。</summary>
    [TestMethod]
    public void TheStationaryControlOnlyZeroesTheWalkAndTheStep()
    {
        var hand = new HandCommand(new Vector3(0.1f, 0.2f, 0.4f), false);
        var inner = new ExternalControl
        {
            Command = new FighterCommand(new Vector3(0.7f, 0f, 0.3f), Vector3.UnitZ, hand, hand, new Vector3(0f, -0.1f, 0.05f), 0.4f, Step: new Vector3(0.2f, 0f, 0.1f)),
        };
        var read = new StationaryControl(inner).Read(default(FighterSense), Dt);
        Assert.AreEqual(Vector3.Zero, read.MoveWorld);
        Assert.AreEqual(Vector3.Zero, read.Step);
        Assert.AreEqual(inner.Command.FaceDirection, read.FaceDirection);
        Assert.AreEqual(inner.Command.Left, read.Left);
        Assert.AreEqual(inner.Command.HeadOffset, read.HeadOffset);
        Assert.AreEqual(inner.Command.TwistBias, read.TwistBias);
    }

    /// <summary>
    /// 効く打撃（あごを振り抜いて頭をねじる撃力: 意識を全部飛ばす回転の速さの <c>ratio</c> 倍）が入ると、対の道の体は、意識 → 張り → 肢の上限の順に連続に弱り、最後に崩れる。
    /// 弱い撃力では張りは変わらず立ち、撃力を上げるほど張りの最低が単調に下がる（段差の切り替えでなく、意識に連続につながる）。回転の速さ ω の 2 乗の脳しんとうが全部になる撃力で、立っていられず倒れる。
    /// 頭への運動量は入れない（意識だけを落とす。実際の拳の運動量は別に体を押す）。
    /// </summary>
    [TestMethod]
    public void AnEffectiveBlowToTheChinLowersTheToneContinuouslyAndTheFightingPairBodyCollapses()
    {
        var tones = new List<float>();
        var collapsed = new List<bool>();
        foreach (var ratio in new[] { 0.3f, 0.6f, 0.8f, 1.0f })
        {
            var corners = new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()) with { Ring = RingLayout.BalanceStage with { StartGap = 1.1f } };
            using var game = new BoxingGame(FighterTuning.SupportPairFight, 1, corners);
            var minTone = 1f;
            var down = false;
            for (var i = 0; i < 240 * 6; i++)
            {
                if (i == 240 * 3)
                {
                    MiniRing.Arena.StandDemo.HeadStrike(game, ratio, FighterTuning.SupportPairFight.ConcussionSpin, momentum: false);
                }

                game.Step(default, Dt);
                minTone = MathF.Min(minTone, game.Cpu.Tone);
                down |= game.Cpu.State != FighterState.Standing || game.Cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight < 0.5f;
            }

            tones.Add(minTone);
            collapsed.Add(down);
        }

        Assert.IsGreaterThan(0.95f, tones[0], "a light blow leaves the tone");
        for (var k = 1; k < tones.Count; k++)
        {
            Assert.IsLessThan(tones[k - 1], tones[k], $"the stronger the blow, the lower the lowest tone ({string.Join(", ", tones)})");
        }

        Assert.IsFalse(collapsed[0] || collapsed[1], "a blow that leaves some tone does not drop the fighter");
        Assert.IsTrue(collapsed[3], "a blow that takes all of the consciousness drops the fighter: the pair body follows the tone");
    }

    /// <summary>
    /// 張りが落ちると、対の道の脚は関節の上限が足りなくなった分だけ折れて沈む（ダウンの規則より先に、体の力から連続に）: 張り 0.5 → 0 を 3 秒で下げる間、
    /// 張りが半分でもまだ深く沈まず（骨盤 0.85 m 以上）、張りが尽きると膝が曲がっていって（脚の向きの開きが増える）、立っている状態のまま骨盤が 0.6 m を切る。
    /// 脚の重さを骨盤が持てる割合（<c>CarryCapacity</c>）と床の力の行が、同じ上限で 2 つの不足として効く。関節の道は張りを無視して立ち続ける（DEBT）ので、ここでは対の道だけを見る。
    /// </summary>
    [TestMethod]
    public void AsTheToneRunsOutTheLegsFoldAndTheHipsSinkFromTheLimbLimits()
    {
        var tuning = FighterTuning.SupportPairFight with { Locomotion = FighterTuning.SupportPairFight.Locomotion! with { StepTriggerDeficit = 0f } };
        // 片膝から落ちる・尻から落ちるは揺れ方で決まり、骨盤が 0.6 m を切る歩の膝の角は種で 67〜117° と散る（体の版 178・179 とも）。8 種の平均を、同じ体の立つ膝と比べる。
        var folds = Enumerable.Range(1, 8).AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(seed =>
        {
            using var game = new BoxingGame(tuning, seed, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard(), PlayerFaceSpec: Voxels.FaceSpec.For($"red{seed}"), CpuFaceSpec: Voxels.FaceSpec.For($"blue{seed}")));
            var cpu = game.Cpu;
            float Bend(int leg)
            {
                var chain = cpu.GetLegChain(leg);
                var up = Vector3.Normalize(Vector3.Transform(-Vector3.UnitY, game.World.GetState(chain.Thigh).Orientation));
                var low = Vector3.Normalize(Vector3.Transform(-Vector3.UnitY, game.World.GetState(chain.Shin).Orientation));
                return MathF.Acos(Math.Clamp(Vector3.Dot(up, low), -1f, 1f)) * 180f / MathF.PI;
            }

            float halfToneHeight = float.NaN, standing = 0f, atSink = float.NaN;
            for (var i = 0; i < 240 * 7 && float.IsNaN(atSink); i++)
            {
                var t = (i + 1) / 240f;
                cpu.Concussion = t < 3f ? 0f : 0.7f + (0.3f * Math.Clamp((t - 3f) / 3f, 0f, 1f));
                game.Step(default, Dt);
                standing = t < 3f ? MathF.Max(Bend(0), Bend(1)) : standing;
                var height = cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight;
                halfToneHeight = float.IsNaN(halfToneHeight) && cpu.Tone <= 0.5f ? height : halfToneHeight;
                atSink = height < 0.6f && cpu.State == FighterState.Standing ? MathF.Max(Bend(0), Bend(1)) : atSink;
            }

            return (Half: halfToneHeight, Standing: standing, AtSink: atSink);
        }).ToArray();

        Console.WriteLine(string.Join(" / ", folds.Select(f => $"{f.Half:F2} m {f.Standing:F0}>{f.AtSink:F0}")));
        Assert.IsGreaterThan(0.85f, folds.Min(f => f.Half), "at half the tone the fighter still stands tall");
        Assert.IsFalse(folds.Any(f => float.IsNaN(f.AtSink)), "the hips sink below 0.6 m while the state is still Standing: the legs gave out from the limits, the Down rule did not take the body");
        Assert.IsGreaterThan(folds.Average(f => f.Standing) + 30f, folds.Average(f => f.AtSink), "the knee is folded well past the standing stance when the hips are down");
    }

    /// <summary>
    /// 対の道の戦う体のダウンは、体の着き方から決まる（足の裏以外が体重の <c>DownBearingShare</c> 以上を床から受けたら）。
    /// 静かに立つ・押されて踏み出す間は足の裏以外が体重を持たず倒れない。張りが尽きて座り込んだとき、撃力で倒れたとき、押しが限界を超えて倒れたときは、
    /// 足の裏以外（腿・すね）が体重を持った歩で倒れ、時間の規則（意識が 0.3 を切って 4 秒）を待たない。既定の体（<c>DownBearingShare</c> 0）は測りも判定もしない。
    /// </summary>
    [TestMethod]
    public void DownComesFromWhatCarriesTheWeight_NotFromTheClock()
    {
        Assert.AreEqual(0f, FighterTuning.HybridPunch.DownBearingShare, "the default fight keeps the old Down rule");
        using (var normal = new BoxingGame(FighterTuning.HybridPunch, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard())))
        {
            for (var i = 0; i < 240; i++)
            {
                normal.Step(default, Dt);
            }

            Assert.AreEqual(0f, normal.Cpu.NonFootBearing, "the default fight does not even measure it");
        }

        (float MaxStanding, float DownAt, FighterState State, string? Cause, float Height) Run(Action<BoxingGame, float> act)
        {
            var corners = new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()) with { Ring = RingLayout.BalanceStage with { StartGap = 1.1f } };
            using var game = new BoxingGame(FighterTuning.SupportPairFight, 1, corners);
            var max = 0f;
            var downAt = float.NaN;
            for (var i = 0; i < 240 * 7; i++)
            {
                var t = (i + 1) / 240f;
                act(game, t);
                game.Step(default, Dt);
                if (game.Cpu.State == FighterState.Standing)
                {
                    max = MathF.Max(max, game.Cpu.NonFootBearing);
                }
                else if (float.IsNaN(downAt))
                {
                    downAt = t;
                }
            }

            return (max, downAt, game.Cpu.State, game.Cpu.LastFallCause, game.Cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight);
        }

        var share = FighterTuning.SupportPairFight.DownBearingShare;
        var quiet = Run((_, _) => { });
        Assert.IsTrue(float.IsNaN(quiet.DownAt) && quiet.MaxStanding == 0f, "quiet standing: nothing but the soles carries the weight");

        var pushed = Run((g, t) =>
        {
            if (t >= 3f && t < 3f + Dt)
            {
                var cpu = g.Cpu;
                var forward = Vector3.Transform(Vector3.UnitZ, g.World.GetState(cpu.Parts.Pelvis).Orientation);
                forward.Y = 0f;
                forward = Vector3.Normalize(forward);
                foreach (var id in cpu.AllParts)
                {
                    if (cpu.Owns(id))
                    {
                        // 全身 Δv 0.4 m/s（-forward は世界の -Z 向き = 体の向き）: 踏み出して立ち直る大きさ。戦う体の捕捉点の参照を 0.5（SettledOffsetShare）にしたら、以前の 0.6 では倒れた（0 のときは限界内。この場の押しの限界は standbench の表より低い）。
                        g.World.ApplyLinearImpulse(id, -0.4f * forward * g.World.GetMass(id));
                    }
                }
            }
        });
        Assert.IsTrue(float.IsNaN(pushed.DownAt), "a push the fighter steps out of is not a knockdown");
        Assert.IsLessThan(share, pushed.MaxStanding, "while stepping nothing but the feet carries the weight");

        var tone = Run((g, t) =>
        {
            if (t >= 3f)
            {
                g.Cpu.Concussion = 0.7f + (0.3f * Math.Clamp((t - 3f) / 3f, 0f, 1f));
            }
        });
        var blow = Run((g, t) =>
        {
            if (t >= 3f && t < 3f + Dt)
            {
                // 2026-12-04（体の版 116、クーロンの摩擦）: 撃力の大きさを ConcussionSpin の 0.5 倍から 1 倍（意識が 0 になる大きさ）へ。0.5 倍は意識 0.75 の軽い脳しんとうで、
                // 頭へ入る運動量で押された体が足を滑らせて倒れていた（前の世界: 4.2 秒に倒れ、意識は 0.8 のまま）。本当の摩擦では踏ん張れて、立ったままでいる（意識が戻っていく）。
                // 倒れないのが物理として正しいので、「あごを打たれて倒れる」は、意識を落とす大きさの撃力（頭の運動量つき）で見る。
                MiniRing.Arena.StandDemo.HeadStrike(g, 1f, FighterTuning.SupportPairFight.ConcussionSpin, momentum: true);
            }
        });
        foreach (var (name, run) in new[] { ("tone ran out", tone), ("hit on the chin", blow) })
        {
            Assert.IsFalse(float.IsNaN(run.DownAt), $"{name}: the fighter is down");
            Assert.AreEqual("足の裏以外が体重を持った", run.Cause, $"{name}: the cause is the body's contact, not the clock");
            Assert.IsLessThan(0.5f, run.Height, $"{name}: the hips are on the floor");
            Assert.IsLessThan(3f + 3f, run.DownAt, $"{name}: down within a couple of seconds of the collapse, far before the 4 s faint rule could act");
            Assert.IsLessThan(share, run.MaxStanding, $"{name}: before the fall nothing but the feet carried the weight");
        }
    }

    /// <summary>相手の方へ一定の量の移動の指令を出すだけの入力（構えは <see cref="StandGuard"/>）。</summary>
    private sealed class Advance(float amount) : IFighterControl
    {
        private readonly StandGuard _guard = new();

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            var command = _guard.Read(sense, dt);
            return command with { MoveWorld = command.FaceDirection * amount };
        }
    }

    /// <summary>
    /// 入力元の移動の指令は、重心の速さの目標（<see cref="LocomotionTuning.CommandVelocityMax"/> × 指令の量）として層に渡り、体は足を運んでそれを追う。
    /// 量が 0 なら動かず、量が増えるほど速く（連続に）、速さは上限（0.3 m/s）を超えない。位置を書き換えない（倒れず、足が運ぶ）。
    /// </summary>
    [TestMethod]
    public void TheMoveCommandBecomesAVelocityGoal_ProportionalAndCapped()
    {
        float Speed(float amount, out bool fell)
        {
            var corners = new BoxingCorners("side", _ => new Advance(amount), _ => new StandGuard()) with { Ring = RingLayout.BalanceStage with { StartGap = 3f } };
            using var game = new BoxingGame(FighterTuning.SupportPairFight, 1, corners);
            var start = Vector3.Zero;
            fell = false;
            for (var i = 0; i < 240 * 6; i++)
            {
                game.Step(default, Dt);
                if (i == 240 * 2)
                {
                    start = game.Cpu.CenterOfMass;
                }

                fell |= game.Cpu.State != FighterState.Standing || game.Cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight < 0.5f;
            }

            var moved = game.Cpu.CenterOfMass - start;
            moved.Y = 0f;
            return moved.Length() / 4f;
        }

        var still = Speed(0f, out var fellStill);
        var half = Speed(0.3f, out var fellHalf);
        var full = Speed(0.6f, out var fellFull);
        Console.WriteLine($"倒れた: 0 → {fellStill}, 0.3 → {fellHalf}, 0.6 → {fellFull}"); Console.WriteLine($"平均の速さ [m/s]: 指令 0 → {still:0.000}、0.3 → {half:0.000}、0.6 → {full:0.000}（上限 {FighterTuning.SupportPairFight.Locomotion!.CommandVelocityMax}）");
        Assert.IsFalse(fellStill || fellHalf || fellFull, "歩く指令でも倒れない");
        Assert.IsLessThan(0.02f, still, "指令 0 なら動かない");
        Assert.IsGreaterThan(still + 0.04f, half, "量が増えると速くなる");
        Assert.IsGreaterThan(half + 0.005f, full, "量が増えると速い（足は 1 歩ずつ出るので、増え方は階段状）");
        Assert.IsGreaterThan(0.6f * FighterTuning.SupportPairFight.Locomotion!.CommandVelocityMax * 0.6f, full, "速さは指令の量 × 上限に近い");
        Assert.IsLessThan(0.6f * FighterTuning.SupportPairFight.Locomotion!.CommandVelocityMax * 1.15f, full, "速さは指令の量 × 上限を超えない（追いつく遅れの分だけ）");
    }
}
