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

    private static FighterTuning LegsCarry => FighterTuning.HybridPunch with { HoverLegHeightTarget = 1f, HoverGravityShare = 0f, JointGravityTorqueShare = 1f };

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
