using System.Diagnostics;
using System.Numerics;
using Aigis.Physics;

namespace MiniRing.Tests;

/// <summary>
/// スパイク（docs/plans/PHYSICS_FOUNDATION_PLAN.md §5、通常の実行から外す）: 外から体を支える力（ホバー・起こすねじり・運ぶ力、
/// <see cref="FighterTuning.JointSupportAssist"/> = 0）を全部切って、脚の関節のサーボだけで人型が立てるか。
/// 脚の筋の上限の倍率 s ∈ {1, 2, 4, 8} と、脚のサーボの帯域 f ∈ {5, 10, 20, 40} Hz の 16 通りを、5 秒立たせる（空の指令）。
/// もう 1 本は、2 秒の所で胴を前へ 0.2 m/s 押す外乱（踏み出しなしで戻れるか）。
/// 読み方は計画 §5。表は <c>Console</c> へ書く。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class TorqueOnlyStandProbe
{
    private const float Dt = 1f / 240f;
    private const int Steps = 240 * 5;

    private static FighterTuning Tuning(float strength, float hz, bool fatigue)
    {
        var d = FighterTuning.MomentumPunch;
        return d with
        {
            JointDrive = true,
            JointSupportAssist = 0f,
            UseCaptureForVerticalSupport = true,
            JointStanceHipShare = 0.50f,
            JointStanceAnkleGain = 1f,
            LegServoHz = hz,
            StaminaFatigue = fatigue,
            HipMaxTorque = d.HipMaxTorque * strength,
            KneeMaxTorque = d.KneeMaxTorque * strength,
            AnkleMaxTorque = d.AnkleMaxTorque * strength,
            Footwork = d.Footwork with { HeelRaiseDegrees = 0f, PivotHeelRaiseDegrees = 0f, CapturePlacementShare = 1f },
        };
    }

    private readonly record struct Result(float DownAt, float MeanPelvisY, float StdPelvisY, float MinUpright, float MaxGap, float OutsideRoot, float OutsideAbove, float MsPerStep, float Drift);

    private static Result Run(float strength, float hz, float pushSpeed, bool fatigue)
    {
        using var world = new PhysicsWorld(conserveAngularMomentum: true);
        world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
        var f = Fighter.Spawn(world, Tuning(strength, hz, fatigue), "f", Vector3.Zero, 0f);
        var idle = new FighterCommand(Vector3.Zero, Vector3.UnitZ,
            new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false),
            new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false));
        var start = f.PelvisPosition;
        var ys = new List<float>(Steps);
        float downAt = -1f, minUp = 1f, maxGap = 0f, outRoot = 0f, outAbove = 0f;
        var timer = Stopwatch.StartNew();
        for (var i = 0; i < Steps; i++)
        {
            f.ApplyControl(idle, Dt);
            if (pushSpeed > 0f && i == 240 * 2)
            {
                // 胴を前（相手の向き = +Z）へ押す: 運動量 m·v を胸へ 1 度だけ。
                world.ApplyLinearImpulse(f.Parts.Chest, Vector3.UnitZ * (pushSpeed * f.TotalMass));
            }

            world.Step(Dt);
            ys.Add(f.PelvisPosition.Y);
            minUp = MathF.Min(minUp, f.Uprightness);
            if (downAt < 0f && (f.State != FighterState.Standing || f.Uprightness < 0.5f))
            {
                downAt = i * Dt;
            }

            foreach (var (_, gap) in f.JointGaps())
            {
                maxGap = MathF.Max(maxGap, gap);
            }

            outRoot += f.OutsideTorqueOnRoot.Length();
            outAbove += f.OutsideTorqueAboveRoot.Length();
        }

        timer.Stop();
        var mean = ys.Average();
        var std = MathF.Sqrt(ys.Sum(y => (y - mean) * (y - mean)) / ys.Count);
        var moved = f.PelvisPosition - start;
        return new Result(downAt, mean, std, minUp, maxGap, outRoot, outAbove, (float)timer.Elapsed.TotalMilliseconds / Steps, new Vector2(moved.X, moved.Z).Length());
    }

    private static void Sweep(string title, float pushSpeed, bool fatigue)
    {
        Console.WriteLine($"== {title}（s = 脚の筋の上限の倍率、f = 脚サーボ帯域）==");
        Console.WriteLine("  s    f[Hz] | 倒れた[s] 骨盤y平均[m] 骨盤y揺れ[cm] 最小upright 関節の開き[mm] 外のねじり 根/上 [N·m·s] | ms/歩 ずれ[cm]");
        foreach (var s in new[] { 1f, 8f })
        {
            foreach (var hz in new[] { 5f, 20f, 40f, 80f, 160f })
            {
                var r = Run(s, hz, pushSpeed, fatigue);
                var down = r.DownAt < 0f ? "立った" : $"{r.DownAt:0.00}";
                Console.WriteLine($"  {s,3:0}  {hz,5:0}  | {down,7} {r.MeanPelvisY,10:0.000} {r.StdPelvisY * 100f,12:0.00} {r.MinUpright,11:0.00} {r.MaxGap * 1000f,14:0.0} {r.OutsideRoot,9:0.0}/{r.OutsideAbove,-8:0.0} | {r.MsPerStep,6:0.00} {r.Drift * 100f,7:0.0}");
            }
        }
    }

    [TestMethod]
    public void Trace_s1_f20()
    {
        // 崩れ方を見る: 座り込むのか（骨盤 y が下がる）、倒れるのか（upright が下がる）。
        using var world = new PhysicsWorld(conserveAngularMomentum: true);
        world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
        var f = Fighter.Spawn(world, Tuning(1f, 20f, false), "f", Vector3.Zero, 0f);
        var idle = new FighterCommand(Vector3.Zero, Vector3.UnitZ,
            new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false),
            new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false));
        for (var i = 0; i < 240 * 2; i++)
        {
            f.ApplyControl(idle, Dt);
            world.Step(Dt);
            if (i % 24 == 0)
            {
                var footContacts = world.Contacts().Count(c => c.StaticB && c.Normal.Y >= 0.5f);
                Console.WriteLine(FormattableString.Invariant(
                    $"t={i * Dt:F2} pelvisY={f.PelvisPosition.Y:F3} comY={f.CenterOfMass.Y:F3} comZ={f.CenterOfMass.Z:F3} upright={f.Uprightness:F2} contacts={footContacts} state={f.State}"));
            }
        }
    }

    [TestMethod]
    public void Stand_NoOutsideSupport_Sweep() => Sweep("外の支えを全部切って 5 秒立つ（空の指令・疲れあり）", 0f, true);

    [TestMethod]
    public void Stand_NoOutsideSupport_NoFatigue_Sweep() => Sweep("外の支えを全部切って 5 秒立つ（空の指令・疲れなし = 酸素の予算が頭打ちにしない）", 0f, false);

    [TestMethod]
    public void Stand_NoOutsideSupport_NoFatigue_PushedForward() => Sweep("疲れなしで 2 秒の所に胴を前へ 0.2 m/s 押す", 0.2f, false);

    [TestMethod]
    public void Stand_WithAssist_Reference()
    {
        // 参考: 今の標準（支えの補助つき）の同じ測り。
        using var world = new PhysicsWorld(conserveAngularMomentum: true);
        world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
        var f = Fighter.Spawn(world, FighterTuning.Default, "f", Vector3.Zero, 0f);
        var idle = new FighterCommand(Vector3.Zero, Vector3.UnitZ,
            new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false),
            new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false));
        float outRoot = 0f, outAbove = 0f, lift = 0f;
        for (var i = 0; i < Steps; i++)
        {
            f.ApplyControl(idle, Dt);
            world.Step(Dt);
            outRoot += f.OutsideTorqueOnRoot.Length();
            outAbove += f.OutsideTorqueAboveRoot.Length();
            lift += f.SupportLift;
        }

        Console.WriteLine($"参考（標準の体・補助つき）: 5 秒の骨盤 y {f.PelvisPosition.Y:0.000} m、upright {f.Uprightness:0.00}、外のねじり 根 {outRoot:0.0}・上 {outAbove:0.0} N·m·s、上向きの補助の力積 {lift:0.0} N·s（体重 × 5 秒 = {f.TotalMass * 9.81f * 5f:0.0} N·s）");
    }
}
