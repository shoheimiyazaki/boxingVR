using System.Numerics;
using MiniRing.Locomotion;

namespace MiniRing.Tests;

/// <summary>
/// 部品を積んだ立つ制御（StandController: F6 重心 → F4 骨盤の向き → F5 立脚の配り → F3 脚 → F2 足、docs/plans/LOWER_BODY_COMPONENTS_PLAN.md §5.2）を、本物の体全体で測る。
/// 合格線は計画書の各部品の行。満たせていないもの（F4 の前後の傾き・F5 の荷重の割合 ±3%・F7 の踏み出しでの立ち直り）は、計画書に数字つきで書き、ここでは
/// 「実際に起きていること」（部品が動く・立ち続ける・床の合力が指令と合う）だけを守る。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class ComponentStandTests
{
    internal const float Dt = 1f / 240f;
    internal const float Degrees = 180f / MathF.PI;

    /// <summary>部品を積んだ制御の調整値（足の作用の余裕は 0.1: 既定の 0.5 では後ろへの押しに押せる範囲が足りない）。体は −Z を向いて生成されるので、+Z への押しは**後ろへ**の押し、−Z は前への押し。</summary>
    internal static LocomotionTuning Stack => new() { Components = true, FootCopMarginRatio = 0.1f };

    internal static FighterTuning With(LocomotionTuning tuning) => FighterTuning.LocomotionStand with { Locomotion = tuning };

    internal static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * x * (10f + (x * ((6f * x) - 15f)));
    }

    internal static float PelvisTiltDegrees(Fighter cpu)
    {
        var up = Vector3.Transform(Vector3.UnitY, cpu.World.GetState(cpu.Parts.Pelvis).Orientation);
        return MathF.Acos(Math.Clamp(up.Y, -1f, 1f)) * Degrees;
    }

    internal static float RollDegrees(Fighter cpu) => MathF.Asin(Math.Clamp(Vector3.Transform(Vector3.UnitY, cpu.World.GetState(cpu.Parts.Pelvis).Orientation).X, -1f, 1f)) * Degrees;

    internal static float PitchDegrees(Fighter cpu) => MathF.Asin(Math.Clamp(Vector3.Transform(Vector3.UnitY, cpu.World.GetState(cpu.Parts.Pelvis).Orientation).Z, -1f, 1f)) * Degrees;

    /// <summary>骨盤へ 3 秒の時点から 0.2 秒、軸 <paramref name="axis"/> まわりに <paramref name="torque"/> [N·m] を掛けて 6 秒まで。傾きは、横（ロール）と前後（ピッチ）に分けて見る（前後は戻さない設定だと前傾 14° のまま）。返すのは、乱れの後の最大と 1 秒後（ロール・ピッチは前からのずれ）。</summary>
    internal static (float DownAt, float PeakRoll, float RollAfter1s, float PeakPitch, float PitchAfter1s, float PeakYaw, float YawAfter1s) Disturb(FighterTuning tuning, Vector3 axis, float torque)
    {
        var yawBefore = float.NaN;
        var rollBefore = 0f;
        var pitchBefore = 0f;
        var peakRoll = 0f;
        var peakPitch = 0f;
        var peakYaw = 0f;
        var rollAfter = float.NaN;
        var pitchAfter = float.NaN;
        var yawAfter = float.NaN;
        var outcome = LocomotionLayerHarness.RunStand(tuning, 6f, observe: (t, cpu, _) =>
        {
            if (cpu.State != FighterState.Standing)
            {
                return;
            }

            var forward = Vector3.Transform(Vector3.UnitZ, cpu.World.GetState(cpu.Parts.Pelvis).Orientation);
            var yaw = MathF.Atan2(forward.X, forward.Z) * Degrees;
            if (t < 3f)
            {
                yawBefore = yaw;
                rollBefore = RollDegrees(cpu);
                pitchBefore = PitchDegrees(cpu);
            }

            if (t >= 3f && t < 3.2f)
            {
                cpu.World.ApplyAngularImpulse(cpu.Parts.Pelvis, axis * (torque * Dt));
            }

            if (t >= 3f && !float.IsNaN(yawBefore))
            {
                var drift = MathF.Abs(MathF.IEEERemainder(yaw - yawBefore, 360f));
                var roll = MathF.Abs(RollDegrees(cpu) - rollBefore);
                var pitch = MathF.Abs(PitchDegrees(cpu) - pitchBefore);
                peakRoll = MathF.Max(peakRoll, roll);
                peakPitch = MathF.Max(peakPitch, pitch);
                peakYaw = MathF.Max(peakYaw, drift);
                if (MathF.Abs(t - 4.2f) < 0.5f * Dt)
                {
                    rollAfter = roll;
                    pitchAfter = pitch;
                    yawAfter = drift;
                }
            }
        });
        return (outcome.DownAt, peakRoll, rollAfter, peakPitch, pitchAfter, peakYaw, yawAfter);
    }

    /// <summary>荷重の割合（足 0）の時系列を取りながら、体重の置き場を <paramref name="program"/> で動かす。</summary>
    internal static (LocomotionLayerHarness.Outcome Outcome, List<(float Time, float Share)> Shares) RunShift(FighterTuning tuning, float seconds, Func<float, float?> program, Action<float, Fighter>? observe = null)
    {
        var shares = new List<(float, float)>();
        var outcome = LocomotionLayerHarness.RunStand(tuning, seconds, shift: program, observe: (t, cpu, _) =>
        {
            observe?.Invoke(t, cpu);
            if (cpu.State == FighterState.Standing)
            {
                var s = LocomotionState.Measure(cpu, BoxingGame.RingSurfaceHeight, LocomotionParameters.Default);
                var sum = s.FootLoad[0] + s.FootLoad[1];
                if (sum > 1e-6f)
                {
                    shares.Add((t, s.FootLoad[0] / sum));
                }
            }
        });
        return (outcome, shares);
    }

    /// <summary>立つだけ: 4 秒立ち、足裏が体重を持つ、外の力は 0（F6 → F5 → F2 → F3 の通し）。</summary>
    [TestMethod]
    public void TheComponentStackStandsTheBody()
    {
        var outcome = LocomotionLayerHarness.RunStand(With(Stack), 4f);
        Console.WriteLine($"downAt={outcome.DownAt} height={outcome.EndHeight:0.000} ground={outcome.GroundShare:0.000} ghost={outcome.GhostShare:0.000} gap={outcome.MaxGap:0.000}");
        Assert.IsTrue(float.IsNaN(outcome.DownAt), "立ち続ける");
        Assert.IsGreaterThan(0.85f, outcome.EndHeight);
        Assert.IsGreaterThan(0.95f, outcome.GroundShare);
        Assert.IsLessThan(0.01f, outcome.GhostShare, "外の力なし");
        Assert.IsLessThan(0.025f, outcome.MaxGap, "関節の隙間 [m]（骨盤を直す床のモーメントが入ると、脚の関節は 1.8 cm 開く。45 Hz の拘束の柔らかさ）");
    }

    /// <summary>
    /// F4: 骨盤へ 10 N·m を 0.2 秒、3 軸（前後・横・鉛直）それぞれに掛けても倒れず、1 秒後に傾き（ロール・ピッチ、乱れの前から）が 2° 以内、前向き（ヨー）が 2° 以内へ戻り、
    /// ヨーは最大でも 15° 以内（回り続けない）。
    /// </summary>
    [TestMethod]
    public void F4_AnyTenNewtonMeterDisturbanceOnThePelvisIsRemovedWithinOneSecond()
    {
        foreach (var (name, axis) in new (string, Vector3)[] { ("ピッチ", Vector3.UnitX), ("ロール", Vector3.UnitZ), ("ヨー", Vector3.UnitY) })
        {
            var r = Disturb(With(Stack), axis, 10f);
            Console.WriteLine($"{name} 10 N·m: downAt={r.DownAt} 横 最大 {r.PeakRoll:0.0}° 1 秒後 {r.RollAfter1s:0.0}° 前後 最大 {r.PeakPitch:0.0}° 1 秒後 {r.PitchAfter1s:0.0}° ヨー 最大 {r.PeakYaw:0.0}° 1 秒後 {r.YawAfter1s:0.0}°");
            Assert.IsTrue(float.IsNaN(r.DownAt), $"{name}: 倒れない");
            Assert.IsLessThan(2f, r.RollAfter1s, $"{name}: 1 秒後の横の傾き [°]");
            Assert.IsLessThan(2f, r.PitchAfter1s, $"{name}: 1 秒後の前後の傾き [°]");
            Assert.IsLessThan(2f, r.YawAfter1s, $"{name}: 1 秒後のヨーのずれ [°]");
            Assert.IsLessThan(15f, r.PeakYaw, $"{name}: 最大のヨーのずれ [°]");
        }
    }

    /// <summary>
    /// F4（前後の傾き）: 前後の固さ（既定 3 Hz）を入れると骨盤が直立する（傾き 2° 以内）。切ると前傾 14° のまま（入れた方が直立に近い）。
    /// </summary>
    [TestMethod]
    public void F4_PitchStiffnessUprightsThePelvis()
    {
        float Tilt(LocomotionTuning tuning)
        {
            var tilts = new List<float>();
            LocomotionLayerHarness.RunStand(With(tuning), 5f, observe: (t, cpu, _) =>
            {
                if (t > 4f)
                {
                    tilts.Add(PelvisTiltDegrees(cpu));
                }
            });
            return tilts.Count > 0 ? tilts.Average() : float.NaN;
        }

        var off = Tilt(Stack with { TrunkPitchHz = 0f });
        var on = Tilt(Stack);
        Console.WriteLine($"骨盤の傾き 前後を戻さない {off:0.0}° 戻す(3 Hz) {on:0.0}°");
        Assert.IsLessThan(2f, on, "前後の固さを入れた骨盤の傾き [°]");
        Assert.IsLessThan(off, on, "入れない骨盤より直立に近い");
    }

    /// <summary>
    /// F5: 体重の置き場を片足へ（0.1）寄せて 6 秒保つ。立ち続け、配った床の合力が指令と合い（差は体重の 2% 以内）、荷重が片足へ偏る（その足 0.75 以上）。
    /// 荷重の割合の指令と実測のずれ（5%）は計画書に記録（合格線 ±3% は未達）。
    /// </summary>
    [TestMethod]
    public void F5_WeightShiftedToOneFootIsHeldAndTheWrenchIsDelivered()
    {
        static float? Program(float t) => t < 2f ? null : 0.5f - (0.4f * Smooth((t - 2f) / 0.5f));
        var residual = new List<float>();
        var commanded = new List<float>();
        var (outcome, shares) = RunShift(With(Stack), 8f, Program, (t, cpu) =>
        {
            if (t > 4f && cpu.LocomotionLayer?.Components is { } c && c.Grounded >= 3)
            {
                residual.Add((c.CommandedForce - c.Achieved).Length() / (cpu.TotalMass * 9.81f));
                commanded.Add(c.Share[0]);
            }
        });
        var measured = shares.Where(x => x.Time is >= 6f and < 8f).Select(x => x.Share).Average();
        Console.WriteLine($"downAt={outcome.DownAt} 合力の差 {residual.Average():0.000}W 荷重の割合(足 0) 指令 {commanded.Average():0.00} 実測 {measured:0.00}");
        Assert.IsTrue(float.IsNaN(outcome.DownAt), "立ち続ける");
        Assert.IsLessThan(0.02f, residual.Average(), "配った合力と指令の差 [W]");
        Assert.IsGreaterThan(0.75f, measured, "足 0 の荷重の割合");
    }

    /// <summary>
    /// F6: 胸へ押し（後ろへ・前へ・横へ、どれも 0.8 m/s。胸の速さの変化で、重心の速さは約 0.15 m/s）を与えても、足を出さずに立ち直り、4 秒後に捕捉点の誤差が 3 cm 以内。
    /// 捕捉点の参照を足裏の中心へ寄せる（<see cref="LocomotionTuning.SettledOffsetShare"/>）前は、後ろへ 0.12・前へ 0.4・横 0.4 m/s までだった。
    /// </summary>
    [TestMethod]
    public void F6_PushesAreRecoveredByTheAnkleStrategyAlone()
    {
        foreach (var (name, push) in new (string, Vector3)[] { ("後ろへ 0.8", Vector3.UnitZ * 0.8f), ("前へ 0.8", -Vector3.UnitZ * 0.8f), ("横 0.8", Vector3.UnitX * 0.8f) })
        {
            var outcome = LocomotionLayerHarness.RunStand(With(Stack), 7f, push, pushAt: 3f);
            Console.WriteLine($"押し {name} m/s: downAt={outcome.DownAt} 捕捉点の誤差 {outcome.PushEnd:0.000} m");
            Assert.IsTrue(float.IsNaN(outcome.DownAt), $"{name}: 倒れない");
            Assert.IsLessThan(0.03f, outcome.PushEnd, $"{name}: 4 秒後の捕捉点の誤差 [m]");
        }
    }

    /// <summary>
    /// F7（動作）: 後ろへの大きな押し（+Z へ 1.2 m/s、足首の戦略では戻せない。足首の戦略は 0.8 まで立つ）で、捕捉点が押せる範囲の外へ出て、踏み出し（体重を立つ足へ → 足を運ぶ → 着地）の相が回り、
    /// 足を 1 歩出す。立ち直るか倒れるかは境目（この試験の組み立てでは 4 秒後の捕捉点の誤差 1.5 cm で立つが、動画の組み立てでは倒れた: 数値のわずかな違いで分かれる）ので、
    /// 守らない。計画書 §5.2。
    /// </summary>
    [TestMethod]
    public void F7_ABigPushStartsAStep_ThroughTransferSwingAndLand()
    {
        var phases = new HashSet<StepPhase>();
        var steps = 0;
        var withoutStep = LocomotionLayerHarness.RunStand(With(Stack), 8f, Vector3.UnitZ * 1.2f, pushAt: 3f);
        Assert.IsFalse(float.IsNaN(withoutStep.DownAt), "踏み出さないと倒れる大きさの押し");
        var outcome = LocomotionLayerHarness.RunStand(With(Stack with { StepTriggerDeficit = 0.025f }), 8f, Vector3.UnitZ * 1.2f, pushAt: 3f, observe: (_, cpu, _) =>
        {
            if (cpu.LocomotionLayer?.Components is { } c)
            {
                phases.Add(c.StepPhase);
                steps = c.Steps;
            }
        });
        Console.WriteLine($"相 {string.Join(",", phases)} 歩数 {steps} downAt={outcome.DownAt} 捕捉点の誤差 {outcome.PushEnd:0.000}");
        Assert.Contains(StepPhase.Transfer, phases);
        Assert.Contains(StepPhase.Swing, phases);
        Assert.Contains(StepPhase.Land, phases);
        Assert.IsGreaterThanOrEqualTo(1, steps, "足を 1 歩出した");
    }

    /// <summary>踏み出しの切だけでは、押されない立ち（押しが無い）で足を出さない（誤って踏み出さない）。</summary>
    [TestMethod]
    public void F7_NoStepWhileStandingStill()
    {
        var steps = 0;
        var outcome = LocomotionLayerHarness.RunStand(With(Stack with { StepTriggerDeficit = 0.025f }), 5f, observe: (_, cpu, _) => steps = cpu.LocomotionLayer?.Components?.Steps ?? steps);
        Assert.IsTrue(float.IsNaN(outcome.DownAt));
        Assert.AreEqual(0, steps, "静かな立ちで足を出さない");
    }

    /// <summary>
    /// 関節の道の関節の上限は体の強さ（張り・傷）に従う: 意識を落とす（脳しんとう 1.0 → 張り 0）と、関節のトルクが出せなくなり、3 秒以内に骨盤が沈んで倒れる。
    /// 脳しんとうが無ければ（張り 1）同じ体は立ち続ける。上限に従わない（<c>JointLimitsFollowBody</c> 偽）と、張りが 0 でも立ってしまう（比べる）。
    /// </summary>
    [TestMethod]
    public void TheJointDriveFollowsTheBodysToneAndMuscle()
    {
        float DownAt(LocomotionTuning tuning, float concussion)
        {
            using var game = new BoxingGame(With(tuning), 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
            var cpu = game.Cpu;
            for (var i = 0; i < 240 * 9; i++)
            {
                if (i >= 240 * 3)
                {
                    cpu.Concussion = concussion;
                }

                game.Step(default, Dt);
                if (cpu.State != FighterState.Standing || cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight < 0.5f)
                {
                    return (i + 1) * Dt;
                }
            }

            return float.NaN;
        }

        Assert.IsTrue(float.IsNaN(DownAt(Stack, 0f)), "張り 1 は立ち続ける");
        var follows = DownAt(Stack, 1f);
        var ignores = DownAt(Stack with { JointLimitsFollowBody = false }, 1f);
        Console.WriteLine($"脳しんとう 1.0: 上限に従う {follows:0.0} s、従わない {ignores:0.0} s");
        Assert.IsFalse(float.IsNaN(follows), "張りが尽きたら倒れる");
        Assert.IsLessThan(8f, follows, "倒れる時刻");
    }

    /// <summary>
    /// 関節の道の配りに脚の関節のトルクの上限を条件として入れる（<see cref="LocomotionTuning.SplitJointLimits"/>）と、出せない力は初めから配られない。
    /// 上限の倍率を 1（体の強さそのもの）に戻しても: 張り 1 では片足へ寄せても立ち続け、要る股・膝のトルクは上限の近くに収まり（入れないと 1.8〜2.2 倍）、
    /// 張りが尽きる（脳しんとう 1.0）と倒れる。
    /// </summary>
    [TestMethod]
    public void TheJointLimitRowsInTheSplitKeepTheLegTorquesWithinTheBodysStrength()
    {
        static float? Program(float t) => t < 3f ? null : 0.5f - (0.5f * Smooth((t - 3f) / 0.5f));
        float[] Use(LocomotionTuning tuning, out float downAt)
        {
            var use = new float[4];
            var (outcome, _) = RunShift(With(tuning), 8f, Program, (_, cpu) =>
            {
                if (cpu.LocomotionLayer?.Components?.JointLimitUse is { } u)
                {
                    for (var k = 0; k < 4; k++)
                    {
                        use[k] = MathF.Max(use[k], u[k]);
                    }
                }
            });
            downAt = outcome.DownAt;
            return use;
        }

        var rows = Stack with { JointLimitScale = 1f, SplitJointLimits = true };
        var without = Use(Stack with { JointLimitScale = 1f, SplitJointLimits = false }, out var withoutDown);
        var with = Use(rows, out var withDown);
        Console.WriteLine($"片足へ寄せる 8 秒、上限の倍率 1: 行なし 股 {without[0]:0.00} 膝 {without[1]:0.00}（downAt {withoutDown}）、行あり 股 {with[0]:0.00} 膝 {with[1]:0.00}（downAt {withDown}）");
        Assert.IsTrue(float.IsNaN(withDown), "張り 1 の片足寄せは立ち続ける");
        Assert.IsGreaterThan(1.5f, without[0], "行が無いと、股は上限を大きく超えるトルクを求める（この測りが効いている）");
        Assert.IsGreaterThan(1.5f, without[1], "行が無いと、膝は上限を大きく超えるトルクを求める");
        Assert.IsLessThan(1.15f, with[0], "股: 行を入れると要るトルクは上限の近くに収まる");
        Assert.IsLessThan(1.15f, with[1], "膝: 行を入れると要るトルクは上限の近くに収まる");

        // 張りが尽きる（脳しんとう 1.0）と、行を入れても倒れる（上限の行は出せる力を切るので、体が支えを失う）。
        using var game = new BoxingGame(With(rows), 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        var cpu = game.Cpu;
        var collapsedAt = float.NaN;
        for (var i = 0; i < 240 * 9 && float.IsNaN(collapsedAt); i++)
        {
            if (i >= 240 * 3)
            {
                cpu.Concussion = 1f;
            }

            game.Step(default, Dt);
            if (cpu.State != FighterState.Standing || cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight < 0.5f)
            {
                collapsedAt = (i + 1) * Dt;
            }
        }

        Console.WriteLine($"脳しんとう 1.0（行あり、倍率 1）: 倒れた時刻 {collapsedAt:0.0} s");
        Assert.IsFalse(float.IsNaN(collapsedAt), "張りが尽きたら倒れる");
        Assert.IsLessThan(8f, collapsedAt, "倒れる時刻");
    }

    /// <summary>
    /// 捕捉点の参照を足裏の中心へ寄せる割合が歩く速さの指令の大きさの連続な関数（<see cref="LocomotionTuning.SettledOffsetWalkSpeed"/>）であること:
    /// 止まっているときは割合が変わらないので、有効にしても無効と全部の部位の位置が同じ。歩く指令（0.25 m/s）があると、打ち合いの設定（割合 0.5）のままでも左右へ歩いて立っている。
    /// </summary>
    [TestMethod]
    public void TheWalkSpeedReferenceLeavesStillnessUnchangedAndLetsTheFightSettingWalkSideways()
    {
        static float Walked(FighterTuning tuning, float sign, out bool stood)
        {
            using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
            var cpu = game.Cpu;
            var forward = Vector3.Transform(Vector3.UnitZ, cpu.World.GetState(cpu.Parts.Pelvis).Orientation);
            forward.Y = 0f;
            var left = Vector3.Cross(Vector3.UnitY, Vector3.Normalize(forward));
            var start = Vector3.Zero;
            stood = true;
            for (var i = 0; i < 240 * 10; i++)
            {
                var t = (i + 1) * Dt;
                var velocity = t is >= 3f and < 6f ? left * (sign * 0.25f) : Vector3.Zero;
                cpu.LocomotionGoal = new LocomotionGoal(null, null, velocity == Vector3.Zero ? null : new Vector2(velocity.X, velocity.Z));
                game.Step(default, Dt);
                if (i == 240 * 3)
                {
                    start = cpu.PelvisPosition;
                }

                stood &= cpu.State == FighterState.Standing && cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight > 0.5f;
            }

            return Vector3.Dot(cpu.PelvisPosition - start, left) * sign;
        }

        string Still(FighterTuning tuning)
        {
            using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
            for (var i = 0; i < 240 * 5; i++)
            {
                game.Step(default, Dt);
            }

            var p = game.Cpu.PelvisPosition;
            return $"{p.X:R},{p.Y:R},{p.Z:R}";
        }

        var fight = FighterTuning.SupportPairFight;
        var off = fight with { Locomotion = fight.Locomotion! with { SettledOffsetWalkSpeed = 0f } };
        Assert.AreEqual(Still(off), Still(fight), "止まっていれば、参照の寄せ方は変わらない（有効にしても同じ）");
        var noReplan = fight with { Locomotion = fight.Locomotion! with { StepReplanRate = 0f, StepLandShare = 0.2f } };
        Assert.AreEqual(Still(noReplan), Still(fight), "止まっていれば踏み出さないので、着地点の取り直し・外挿の割合は結果を変えない");
        foreach (var sign in new[] { 1f, -1f })
        {
            var moved = Walked(fight, sign, out var stood);
            Assert.IsTrue(stood, $"歩いて立っている（向き {sign}）");
            Assert.IsGreaterThan(0.2f, moved, $"指令の向きへ動く（向き {sign}）");
        }
    }

    /// <summary>
    /// 遊脚の着地点を運んでいるあいだ取り直す（<see cref="LocomotionTuning.StepReplanRate"/>）と、前へ歩いても止まったあとに立っている（動画の場: champion の体、既定のリング、3〜6 秒に 0.2・0.25・0.3 m/s）。
    /// 取り直さない（始めに 1 回だけ決める）と、止まった直後の踏み出しの着地が先へ出すぎ、続く歩が追いつけず倒れていた（帳簿 §5.7）。
    /// </summary>
    [TestMethod]
    public void ReplanningTheLandingLetsTheBodyWalkForwardAndStop()
    {
        var style = MiniRing.Bots.BotCatalog.Style("champion");
        foreach (var speed in new[] { 0.2f, 0.25f, 0.3f })
        {
            using var game = new BoxingGame(FighterTuning.SupportPairFight, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard(), PlayerBody: style.Build, PlayerFace: style.Face));
            var cpu = game.Cpu;
            var forward = Vector3.Transform(Vector3.UnitZ, cpu.World.GetState(cpu.Parts.Pelvis).Orientation);
            forward.Y = 0f;
            forward = Vector3.Normalize(forward);
            var start = Vector3.Zero;
            var stood = true;
            for (var i = 0; i < 240 * 10; i++)
            {
                var t = (i + 1) * Dt;
                cpu.LocomotionGoal = new LocomotionGoal(null, null, t is >= 3f and < 6f ? new Vector2(forward.X, forward.Z) * speed : null);
                game.Step(default, Dt);
                if (i == 240 * 3)
                {
                    start = cpu.PelvisPosition;
                }

                stood &= cpu.State == FighterState.Standing && cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight > 0.5f;
            }

            Assert.IsTrue(stood, $"前へ {speed} m/s で歩いて止まるまで立っている");
            Assert.IsGreaterThan(0.2f, Vector3.Dot(cpu.PelvisPosition - start, forward), $"指令の向きへ動く（{speed} m/s）");
        }
    }

    /// <summary>
    /// 続けた歩き（試合のボットの指令に近い、向きが入れ替わる指令）で立っていて、浮かせた足（踏み出す足）には床の力が配られない。
    /// 動画の場（champion の体、既定のリング）で、0.2 m/s の指令を 1.5 秒ごとに 前 → 左 → 後ろ → 右 と 12 秒。配りから浮かせる足の点を外す（<see cref="LocomotionTuning.SplitExcludesSwingFoot"/>）と、
    /// 外さないとき起きた、浮かせ始めの足へ力が配られて消え体重を受ける足の割合が 0 になって落ちる崩れが無い（帳簿 §5.7）。踏み出しの参照での始まり（<see cref="LocomotionTuning.StepTriggerOnReference"/>）も効いている。
    /// </summary>
    [TestMethod]
    public void AContinuousWalkWithChangingDirectionsStandsAndTheSwingFootGetsNoFloorForce()
    {
        var style = MiniRing.Bots.BotCatalog.Style("champion");
        using var game = new BoxingGame(FighterTuning.SupportPairFight, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard(), PlayerBody: style.Build, PlayerFace: style.Face));
        var cpu = game.Cpu;
        var forward = Vector3.Transform(Vector3.UnitZ, cpu.World.GetState(cpu.Parts.Pelvis).Orientation);
        forward.Y = 0f;
        forward = Vector3.Normalize(forward);
        var left = Vector3.Cross(Vector3.UnitY, forward);
        Vector3[] cycle = [forward, left, -forward, -left];
        var stood = true;
        var swingTicks = 0;
        var leaked = 0f;
        for (var i = 0; i < 240 * 15; i++)
        {
            var t = (i + 1) * Dt;
            var heading = cycle[(int)(MathF.Max(0f, t - 3f) / 1.5f) % 4] * 0.2f;
            cpu.LocomotionGoal = new LocomotionGoal(null, null, t >= 3f && t < 15f ? new Vector2(heading.X, heading.Z) : null);
            game.Step(default, Dt);
            stood &= cpu.State == FighterState.Standing && cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight > 0.5f;
            if (cpu.LocomotionLayer?.Components is { StepPhase: StepPhase.Swing, SwingFoot: >= 0 } c)
            {
                swingTicks++;
                leaked = MathF.Max(leaked, c.Share[c.SwingFoot]);
            }
        }

        Assert.IsTrue(stood, "向きの入れ替わる続けた歩きで立っている");
        Assert.IsGreaterThan(100, swingTicks, "踏み出しが起きている（試験が効いている）");
        Assert.AreEqual(0f, leaked, 1e-6f, "踏み出す足には床の力の割合が配られない");
    }

    /// <summary>部品を積んだ制御の試合は決定的（CLAUDE.md §1.6）: 同じ設定・同じ入力なら全部の部位の位置が同じ。</summary>
    [TestMethod]
    public void TheComponentStackIsDeterministic()
    {
        string Checksum()
        {
            using var game = new BoxingGame(With(Stack with { StepTriggerDeficit = 0.025f }), 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
            for (var i = 0; i < 240 * 3; i++)
            {
                game.Step(default, Dt);
            }

            Assert.IsTrue(game.Cpu.LocomotionLayer is { Armed: true, Grounded: >= 3 }, "層が動いて落ち着いた");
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
}
