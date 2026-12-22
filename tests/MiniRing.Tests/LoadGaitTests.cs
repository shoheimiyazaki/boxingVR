using System.Numerics;
using MiniRing.Diagnostics;

namespace MiniRing.Tests;

/// <summary>
/// 足の荷重を感じて運ぶ低い層（<see cref="FighterTuning.LoadGait"/>、docs/plans/PHYSICS_FOUNDATION_PLAN.md §11）: 体を運ぶ水平の力が、骨盤への外力でなく、
/// 床に着いた足への床反力として出ること。脚が体重を持つ設定（外のホバーの重力の打ち消し 0・脚の関節トルクの先出し 1）で、外力で運んだときより進むこと。
/// 値そのもの（何 cm 進むか）は固定しない: 体の力学を変える作業が測る量なので、同じビルドの中の比べだけを見る。
/// </summary>
[TestClass]
[TestCategory("L2")]
[TestCategory("slow")]
public sealed class LoadGaitTests
{
    private const float Dt = 1f / 240f;

    private sealed class Approach : IFighterControl
    {
        public float Time { get; set; }

        public FighterCommand Read(in FighterSense s, float dt)
        {
            var face = s.OpponentChest - s.Self.Origin;
            face.Y = 0f;
            face = face.LengthSquared() > 1e-6f ? Vector3.Normalize(face) : Vector3.UnitZ;
            var left = new HandCommand(AiControl.Guard(Hand.Left, s.ArmReach), false);
            var right = new HandCommand(AiControl.Guard(Hand.Right, s.ArmReach), false);
            return new FighterCommand(Time is >= 1f and < 5f ? face * 0.6f : Vector3.Zero, face, left, right);
        }
    }

    // 凍結した研究（脚が体重を持つ足の運び、2026-12-08 凍結）の設定は、測ったときの脚のまま（体の版 157 の速い脚・股の筋で引く宙の足を入れない: FootworkTuning.SwingFootForce）。
    private static FighterTuning LegsCarry => FighterTuning.HybridPunch with
    {
        HoverLegHeightTarget = 1f, HoverGravityShare = 0f, JointGravityTorqueShare = 1f,
        Footwork = FighterTuning.HybridPunch.Footwork with { LegServoSpeed = 5.958f, SwingFootForce = FighterTuning.HybridPunch.Footwork.MaxFootForce },
    };

    /// <summary>相手の方へ 4 秒歩かせ（コーナー始まり）、動いた距離 [m]・外から足した水平の力（出どころが ApplyBodyOverFeet）の平均（体重に対する割合）・立ったままか。</summary>
    private static (float Moved, float PushedFromOutside, float MinFeetShare, bool Stayed) Walk(FighterTuning tuning)
    {
        var script = new Approach();
        using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => script, _ => new StandGuard()).StartingAtCorners());
        using var ledger = new BalanceLedger(game, g => g.Cpu);
        var start = game.Cpu.PelvisPosition;
        var pushed = 0.0;
        var n = 0;
        var min = 1f;
        var stayed = true;
        for (var i = 0; i < 240 * 6; i++)
        {
            var t = (i + 1) * Dt;
            script.Time = t;
            game.Step(default, Dt);
            if (ledger.Record(t, Dt) is { } frame && t > 1.5f)
            {
                pushed += frame.Sources.Where(s => s.Source.Contains("ApplyBodyOverFeet", StringComparison.Ordinal)).Sum(s => new Vector2(s.Force.X, s.Force.Z).Length()) / frame.Weight;
                n++;
            }

            if (game.Cpu.FootLoadShares is { } loads)
            {
                min = MathF.Min(min, MathF.Min(loads.Lead, loads.Rear));
            }

            stayed &= game.Cpu.State == FighterState.Standing;
        }

        var moved = game.Cpu.PelvisPosition - start;
        return (new Vector2(moved.X, moved.Z).Length(), (float)(pushed / Math.Max(1, n)), min, stayed);
    }

    [TestMethod]
    public void BodyIsCarriedByTheFeet_NotPushedFromOutside()
    {
        var outside = Walk(LegsCarry);
        var feet = Walk(LegsCarry with { LoadGait = true });
        Assert.IsTrue(feet.Stayed, "the body stays standing while walking through its feet");
        Assert.IsLessThan(0.01f, feet.PushedFromOutside, "no horizontal push is added to the pelvis from outside");
        Assert.IsGreaterThan(0.03f, outside.PushedFromOutside, "(control) the old path does add an outside horizontal push");
        Assert.IsGreaterThan(outside.Moved * 1.5f, feet.Moved, $"carrying through the feet moves the body further than pushing it (feet {feet.Moved:0.00} m, outside {outside.Moved:0.00} m)");
    }

    /// <summary>相手の方へ 6 秒歩かせ、踏み出しごとのかかとの最高点（立っているときのかかとの高さから）の平均 [m]・動いた距離 [m]・立ったままか。</summary>
    private static (float Apex, float Moved, bool Stayed) Lift(FighterTuning tuning)
    {
        var script = new Approach();
        using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => script, _ => new StandGuard()).StartingAtCorners());
        var cpu = game.Cpu;
        var baseline = new float[2];
        var apex = new float[2];
        var previous = new[] { -1, -1 };
        var apexes = new List<float>();
        var stayed = true;
        var start = cpu.PelvisPosition;
        for (var i = 0; i < 240 * 6; i++)
        {
            var t = (i + 1) * Dt;
            script.Time = t;
            game.Step(default, Dt);
            if (i == 240 - 1)
            {
                baseline[0] = cpu.DiagHeelHeight(0);
                baseline[1] = cpu.DiagHeelHeight(1);
            }

            if (t < 1.1f)
            {
                continue;
            }

            for (var f = 0; f < 2; f++)
            {
                var swinging = cpu.DiagSwingingFoot == f;
                if (swinging)
                {
                    apex[f] = previous[f] != f ? 0f : apex[f];
                    apex[f] = MathF.Max(apex[f], cpu.DiagHeelHeight(f) - baseline[f]);
                }
                else if (previous[f] == f)
                {
                    apexes.Add(apex[f]);
                }

                previous[f] = swinging ? f : -1;
            }

            stayed &= cpu.State == FighterState.Standing;
        }

        var moved = cpu.PelvisPosition - start;
        return (apexes.Count > 0 ? apexes.Average() : 0f, new Vector2(moved.X, moved.Z).Length(), stayed);
    }

    [TestMethod]
    public void LoadGaitStep_RaisesTheSwingFoot_WhileStillWalking()
    {
        var shuffle = Lift(LegsCarry with { LoadGait = true });
        var step = Lift(FighterTuning.LoadGaitStep);
        Assert.IsTrue(step.Stayed, "the body stays standing");
        Assert.IsGreaterThan(0.05f, step.Apex, $"the swing foot rises clearly (mean apex {step.Apex * 100f:0.0} cm)");
        Assert.IsGreaterThan(shuffle.Apex * 3f, step.Apex, $"much higher than the low shuffle ({shuffle.Apex * 100f:0.0} cm)");
        Assert.IsGreaterThan(2.5f, step.Moved, $"it still walks toward the opponent ({step.Moved:0.00} m in 6 s)");
    }

    [TestMethod]
    public void FootLoads_AreMeasuredFromTheContacts_AndAddUpToOne()
    {
        var tuning = LegsCarry with { LoadGait = true };
        using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        for (var i = 0; i < 240 * 3; i++)
        {
            game.Step(default, Dt);
        }

        var loads = game.Cpu.FootLoadShares;
        Assert.IsNotNull(loads, "both feet touch the floor, so the loads are measured");
        Assert.AreEqual(1f, loads.Value.Lead + loads.Value.Rear, 1e-4f, "the shares are fractions of the total vertical load on the two feet");
        Assert.IsGreaterThan(0.1f, MathF.Min(loads.Value.Lead, loads.Value.Rear), "standing in a stance, both feet carry weight");
    }

    /// <summary>
    /// ボクシングのフットワーク（<see cref="FighterTuning.BoxingFootwork"/>、計画 §13・§14）: 前進・後退・横のどの向きにも、母指球に乗った短く速い踏み出しを、
    /// 拍（<see cref="FootworkTuning.StepPeriod"/>）に合わせて刻み、構え（胴が起きたまま、骨盤の上下が小さい、脚の関節が開かない）を保って指令（0.6 m/s）に近い速さで動く。
    /// 足の運びの速さ・脚の関節の開きは、同じビルドの中で <see cref="FighterTuning.LoadGaitStep"/>（ゆっくり大きく上げる歩き）と比べる。しきい値は測った値（前進・後退・横の順）に余裕を持たせた:
    /// 1 歩 162〜169 ms、足の最高点 平均 7.0〜7.6 cm、歩数 4.9〜5.2/秒、追従 1.12 / 0.63 / 1.03、胴の前傾 2〜5°、骨盤の上下 σ 0.8〜2.2 cm、脚の関節の隙間の最大 1.9〜2.4 cm
    /// （LoadGaitStep は 17〜23 cm）。
    /// </summary>
    [TestMethod]
    public void BoxingFootwork_KeepsTheBeat_AndFollowsEveryDirection()
    {
        var slow = LoadGaitProbe.MeasureFootworkMetrics(FighterTuning.LoadGaitStep, 0, 0.6f);
        var period = FighterTuning.BoxingFootwork.Footwork.StepPeriod;
        Assert.IsGreaterThan(0f, period, "the preset keeps a step beat");
        foreach (var (direction, label) in new[] { (0, "forward"), (1, "backward"), (2, "sideways") })
        {
            var m = LoadGaitProbe.MeasureFootworkMetrics(FighterTuning.BoxingFootwork, direction, 0.6f);
            Assert.IsFalse(m.Fell, $"{label}: the body stays up (fell at {m.FellAt:0.0} s)");
            Assert.IsLessThan(0.22f, m.StepSeconds, $"{label}: one step takes {m.StepSeconds * 1000f:0} ms; boxing footwork is quick");
            Assert.IsLessThan(0.75f * slow.StepSeconds, m.StepSeconds, $"{label}: steps are clearly faster than the slow, high walk ({slow.StepSeconds * 1000f:0} ms)");
            Assert.IsLessThan(1.15f / period, m.StepsPerSecond, $"{label}: the beat ({period:0.00} s) bounds the cadence ({m.StepsPerSecond:0.0}/s), no fidgeting of the feet");
            Assert.IsGreaterThan(3f, m.StepsPerSecond, $"{label}: and the feet really keep stepping ({m.StepsPerSecond:0.0}/s)");
            Assert.IsGreaterThan(0.03f, m.ApexMean, $"{label}: the foot really leaves the floor (mean apex {m.ApexMean * 100f:0.0} cm), not a shuffle");
            Assert.IsGreaterThan(0.5f, m.Follow, $"{label}: the body follows the command ({m.Follow:0.00})");
            Assert.IsLessThan(1.5f, m.Follow, $"{label}: the body does not run away from the command ({m.Follow:0.00})");
            Assert.IsLessThan(12f, m.LeanMean, $"{label}: the trunk stays upright ({m.LeanMean:0}° mean lean)");
            Assert.IsLessThan(0.04f, m.HeightSigma, $"{label}: the pelvis does not bob or sag ({m.HeightSigma * 100f:0.0} cm)");
            Assert.IsLessThan(0.035f, m.MaxLegGap, $"{label}: no leg joint shears apart (max gap {m.MaxLegGap * 100f:0.0} cm; the slow walk opens {slow.MaxLegGap * 100f:0} cm)");
        }
    }

    /// <summary>
    /// 周波数解析（<see cref="LoadGaitProbe.AnalyzeGait"/>）: 足の上げ下げの周波数が、拍（歩数の半分: 左右の交代）にそろい、足の高さのパワーのほとんどが 6 Hz 以下
    /// （足先だけの細かい動きが無い）。拍を入れる前の設定（時間 0.6 倍、拍なし）は歩数 9/秒（足の交代 4.5 Hz）だった。
    /// </summary>
    [TestMethod]
    public void BoxingFootwork_FootRhythmSitsOnTheBeat()
    {
        var s = LoadGaitProbe.AnalyzeGait(FighterTuning.BoxingFootwork, 0, 0.6f);
        Assert.AreEqual(s.StepsPerSecond * 0.5f, s.FootHeightPeakHz, 0.5f, "the feet alternate at half the step rate");
        Assert.IsLessThan(3.5f, s.FootHeightPeakHz, $"the feet alternate at {s.FootHeightPeakHz:0.00} Hz (no 4.5 Hz fidget; humans step-alternate at 1.3 to 1.7 Hz)");
        Assert.IsLessThan(0.1f, s.FootHeightAbove6Hz, "almost no power of the foot height lies above 6 Hz");
        Assert.IsLessThan(0.03f, s.PelvisHeightSigma, "the pelvis stays at one height");
    }

    /// <summary>床反力の作用点を足の中へ収める凸包の最近点（<see cref="Fighter.NearestInHull"/>）: 内側はそのまま、外側は最も近い縁、一直線なら線分。</summary>
    [TestMethod]
    public void NearestInHull_ClampsToTheFootprint()
    {
        System.Numerics.Vector2[] square = [new(0f, 0f), new(2f, 0f), new(2f, 1f), new(0f, 1f)];
        Assert.AreEqual(new System.Numerics.Vector2(1f, 0.5f), Fighter.NearestInHull(new System.Numerics.Vector2(1f, 0.5f), square), "inside stays");
        Assert.AreEqual(new System.Numerics.Vector2(2f, 0.5f), Fighter.NearestInHull(new System.Numerics.Vector2(3f, 0.5f), square), "outside goes to the nearest edge");
        Assert.AreEqual(new System.Numerics.Vector2(2f, 1f), Fighter.NearestInHull(new System.Numerics.Vector2(3f, 2f), square), "outside a corner goes to the corner");
        System.Numerics.Vector2[] segment = [new(0f, 0f), new(1f, 0f)];
        Assert.AreEqual(new System.Numerics.Vector2(0.5f, 0f), Fighter.NearestInHull(new System.Numerics.Vector2(0.5f, 3f), segment), "a foot (heel and ball only) is a segment");
        Assert.AreEqual(new System.Numerics.Vector2(1f, 0f), Fighter.NearestInHull(new System.Numerics.Vector2(4f, 0f), segment), "beyond the end of the segment");
        System.Numerics.Vector2[] four = [new(0f, 0f), new(1f, 0f), new(3f, 0f), new(3f, 1f), new(0f, 1f)];
        Assert.AreEqual(new System.Numerics.Vector2(2f, 0.5f), Fighter.NearestInHull(new System.Numerics.Vector2(2f, 0.5f), four), "a point on a non-hull vertex line is still inside");
    }

    [TestMethod]
    public void TheLoadGaitIsOffByDefault_AndMeasuresNothing()
    {
        Assert.IsFalse(FighterTuning.HybridPunch.LoadGait);
        using var game = new BoxingGame(FighterTuning.HybridPunch, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        for (var i = 0; i < 240; i++)
        {
            game.Step(default, Dt);
        }

        Assert.IsNull(game.Cpu.FootLoadShares, "nothing is measured unless LoadGait is on");
    }
}
