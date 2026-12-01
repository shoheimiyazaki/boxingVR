using System.Numerics;
using Aigis.Physics;

namespace MiniRing.Tests;

/// <summary>
/// 調べ（docs/plans/PHYSICS_FOUNDATION_PLAN.md §10.6、通常の実行から外す）: 関節駆動の体（<see cref="FighterTuning.HybridPunch"/>）の
/// 立たせる補助（<see cref="FighterTuning.JointSupportAssist"/>、0〜1）をどこまで小さくできるか。補助ごとに、静かに立つ 10 秒・胴を押す外乱・歩きを測る。
/// 補助が小さいほど外から掛ける力（ホバー・起こすねじり・運ぶ力）が小さい。M1 = 補助が出した上向きの力積が体重 × 時間のどれだけか（SupportLift）と、骨盤へのねじり。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class AssistSweepProbe
{
    private const float Dt = 1f / 240f;
    private static readonly float[] Assists = [0f, 0.05f, 0.1f, 0.2f, 0.3f, 0.5f, 0.75f, 1f];

    private readonly record struct Outcome(float DownAt, float MeanY, float MinUp, float LiftShare, float RootTorque, float Drift, float KneeDeg = 0f, float HipDeg = 0f);

    private static Outcome Run(float assist, float seconds, Func<float, Vector3> push, Func<float, Vector3> move, float pushAt, float share = 1f, float legScale = 1f, float? legHz = null, float legTarget = 0f, Func<FighterTuning, FighterTuning>? edit = null)
    {
        using var world = new PhysicsWorld(conserveAngularMomentum: true);
        world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
        var f = Fighter.Spawn(world, edit is null ? Tune(assist, share, legScale, legHz, legTarget) : edit(Tune(assist, share, legScale, legHz, legTarget)), "f", Vector3.Zero, 0f);
        var guardL = new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false);
        var guardR = new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false);
        var steps = (int)(seconds / Dt);
        var pushStep = (int)(pushAt / Dt);
        float downAt = -1f, minUp = 1f, lift = 0f, torque = 0f, ySum = 0f, kneeSum = 0f, hipSum = 0f;
        var yCount = 0;
        var start = f.PelvisPosition;
        for (var i = 0; i < steps; i++)
        {
            var t = i * Dt;
            f.ApplyControl(new FighterCommand(move(t), Vector3.UnitZ, guardL, guardR), Dt);
            if (i == pushStep)
            {
                world.ApplyLinearImpulse(f.Parts.Chest, push(t) * f.TotalMass);
            }

            world.Step(Dt);
            if (t >= 1f)
            {
                ySum += f.PelvisPosition.Y;
                yCount++;
                // 膝の曲がり = 腿と脛の長い軸（ローカル Y）のなす角、股の曲がり = 腿の軸と鉛直のなす角（左右の平均）。
                var (kneeL, hipL) = LegAngles(world, f.Parts.LeftThigh, f.Parts.LeftShin);
                var (kneeR, hipR) = LegAngles(world, f.Parts.RightThigh, f.Parts.RightShin);
                kneeSum += 0.5f * (kneeL + kneeR);
                hipSum += 0.5f * (hipL + hipR);
            }

            minUp = MathF.Min(minUp, f.Uprightness);
            lift += f.SupportLift;
            torque += f.OutsideTorqueOnRoot.Length();
            if (downAt < 0f && (f.State != FighterState.Standing || f.Uprightness < 0.5f))
            {
                downAt = t;
            }
        }

        var moved = f.PelvisPosition - start;
        return new Outcome(downAt, yCount > 0 ? ySum / yCount : 0f, minUp, lift / (f.TotalMass * 9.81f * seconds), torque / seconds, new Vector2(moved.X, moved.Z).Length(),
            yCount > 0 ? kneeSum / yCount : 0f, yCount > 0 ? hipSum / yCount : 0f);
    }

    private static FighterTuning Tune(float assist, float share, float legScale, float? legHz = null, float legTarget = 0f)
    {
        var d = FighterTuning.HybridPunch;
        return d with
        {
            JointSupportAssist = assist,
            HoverGravityShare = share,
            HoverLegHeightTarget = legTarget,
            HipMaxTorque = d.HipMaxTorque * legScale,
            KneeMaxTorque = d.KneeMaxTorque * legScale,
            AnkleMaxTorque = d.AnkleMaxTorque * legScale,
            LegServoHz = legHz ?? d.LegServoHz,
        };
    }

    private static (float Knee, float Hip) LegAngles(PhysicsWorld world, int thigh, int shin)
    {
        var a = Vector3.Transform(Vector3.UnitY, world.GetState(thigh).Orientation);
        var b = Vector3.Transform(Vector3.UnitY, world.GetState(shin).Orientation);
        var knee = MathF.Acos(Math.Clamp(Vector3.Dot(a, b), -1f, 1f)) * 180f / MathF.PI;
        var hip = MathF.Acos(Math.Clamp(MathF.Abs(a.Y), 0f, 1f)) * 180f / MathF.PI;
        return (knee, hip);
    }

    private static string Fmt(Outcome o, float seconds)
        => $"{(o.DownAt < 0f ? $"立った{seconds:0}s" : $"倒れ{o.DownAt:0.00}s"),-10} y={o.MeanY:0.000} up={o.MinUp:0.00} 補助の上向き={o.LiftShare * 100f,5:0.0}% 根ねじり={o.RootTorque,6:0.0}N·m ずれ={o.Drift * 100f,5:0.0}cm";

    [TestMethod]
    public void Quiet_Stand_10s()
    {
        Console.WriteLine("== 静かに立つ 10 秒（空の指令）==");
        foreach (var a in Assists)
        {
            Console.WriteLine($"補助 {a,4:0.00} | {Fmt(Run(a, 10f, _ => Vector3.Zero, _ => Vector3.Zero, 99f), 10f)}");
        }
    }

    [TestMethod]
    public void UpperBodyShare_VersusLiftShare()
    {
        // 仮説: 補助を絞ってもホバーの重力の打ち消し（FighterMath.HoverAccel の ff）は満額で、上向きの補助の力積は上体（脚以外）の重さに近い。
        using var world = new PhysicsWorld(conserveAngularMomentum: true);
        world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
        var f = Fighter.Spawn(world, FighterTuning.HybridPunch, "f", Vector3.Zero, 0f);
        var legMass = (float)typeof(Fighter).GetField("_legMass", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(f)!;
        Console.WriteLine($"全体の質量 {f.TotalMass:0.0} kg、脚の質量 {legMass:0.0} kg、上体の割合 {(1f - (legMass / f.TotalMass)) * 100f:0.0}%（脚の割合 {legMass / f.TotalMass * 100f:0.0}%）");
    }

    [TestMethod]
    public void NoGravityCancel_AssistAndLegStrength_Sweep()
    {
        // 重力の打ち消し 0%: 高さの PD（補助）と脚の筋の上限 s の組。立ち高さ・外から上向きの割合・膝と股の曲がり。
        foreach (var (name, seconds, push, move, pushAt) in new (string, float, Func<float, Vector3>, Func<float, Vector3>, float)[]
        {
            ("静かに 10 秒", 10f, _ => Vector3.Zero, _ => Vector3.Zero, 99f),
            ("3 秒で後へ 0.6 m/s", 8f, _ => -Vector3.UnitZ * 0.6f, _ => Vector3.Zero, 3f),
            ("2 秒立って前へ歩く 6 秒", 8f, _ => Vector3.Zero, t => t < 2f ? Vector3.Zero : Vector3.UnitZ * 0.6f, 99f),
        })
        {
            Console.WriteLine($"== 打ち消し 0%、{name} ==");
            foreach (var s in new[] { 1f, 2f, 4f })
            {
                foreach (var a in new[] { 0f, 0.05f, 0.1f, 0.2f, 0.3f, 0.5f })
                {
                    var o = Run(a, seconds, push, move, pushAt, 0f, s);
                    Console.WriteLine($"s={s:0} 補助 {a,4:0.00} | {Fmt(o, seconds)} 膝={o.KneeDeg,4:0}° 股={o.HipDeg,4:0}°");
                }
            }
        }
    }

    [TestMethod]
    public void AssistChannels_Split()
    {
        // 打ち消し 0%・脚の目標 1。補助の 4 つの力（ホバーの高さの PD・体を足へ運ぶ力・傾きを起こす力・足の駆動）を 1 つずつ振る（他は 0.5）。
        static FighterTuning Set(FighterTuning t, float hover, float carry, float upright, float foot)
            => t with { JointAssistHover = hover, JointAssistCarry = carry, JointAssistUpright = upright, JointAssistFoot = foot };
        var configs = new List<(string Name, float Hover, float Carry, float Upright, float Foot)> { ("全部 0.5（基準）", 0.5f, 0.5f, 0.5f, 0.5f) };
        foreach (var v in new[] { 0f, 0.25f, 1f })
        {
            configs.Add(($"ホバーの PD {v:0.00}", v, 0.5f, 0.5f, 0.5f));
            configs.Add(($"運ぶ力 {v:0.00}", 0.5f, v, 0.5f, 0.5f));
            configs.Add(($"傾きを起こす {v:0.00}", 0.5f, 0.5f, v, 0.5f));
            configs.Add(($"足の駆動 {v:0.00}", 0.5f, 0.5f, 0.5f, v));
        }

        foreach (var (name, seconds, push, move, pushAt) in new (string, float, Func<float, Vector3>, Func<float, Vector3>, float)[]
        {
            ("静かに 10 秒", 10f, _ => Vector3.Zero, _ => Vector3.Zero, 99f),
            ("3 秒で後へ 0.6 m/s", 8f, _ => -Vector3.UnitZ * 0.6f, _ => Vector3.Zero, 3f),
            ("2 秒立って前へ歩く 6 秒", 8f, _ => Vector3.Zero, t => t < 2f ? Vector3.Zero : Vector3.UnitZ * 0.6f, 99f),
        })
        {
            Console.WriteLine($"== 分解: {name} ==");
            foreach (var c in configs)
            {
                var o = Run(1f, seconds, push, move, pushAt, 0f, 1f, null, 1f, t => Set(t, c.Hover, c.Carry, c.Upright, c.Foot));
                Console.WriteLine($"{c.Name,-16} | {Fmt(o, seconds)} 膝={o.KneeDeg,4:0}° 股={o.HipDeg,4:0}°");
            }
        }
    }

    [TestMethod]
    public void AssistChannels_Combined()
    {
        // 分解の結果から組み合わせる: ホバーの PD を小さく、傾きを起こす力も小さく、運ぶ力と足の駆動は大きく。
        var configs = new (string Name, float H, float C, float U, float F)[]
        {
            ("H.25 C1 U.25 F1", 0.25f, 1f, 0.25f, 1f),
            ("H.10 C1 U.25 F1", 0.10f, 1f, 0.25f, 1f),
            ("H0   C1 U.25 F1", 0f, 1f, 0.25f, 1f),
            ("H.25 C1 U0   F1", 0.25f, 1f, 0f, 1f),
            ("H.25 C.5 U.25 F.5", 0.25f, 0.5f, 0.25f, 0.5f),
            ("H1 C1 U1 F1", 1f, 1f, 1f, 1f),
        };
        foreach (var (name, seconds, push, move, pushAt) in new (string, float, Func<float, Vector3>, Func<float, Vector3>, float)[]
        {
            ("静かに 10 秒", 10f, _ => Vector3.Zero, _ => Vector3.Zero, 99f),
            ("3 秒で後へ 0.6 m/s", 8f, _ => -Vector3.UnitZ * 0.6f, _ => Vector3.Zero, 3f),
            ("3 秒で前へ 0.6 m/s", 8f, _ => Vector3.UnitZ * 0.6f, _ => Vector3.Zero, 3f),
            ("3 秒で横へ 0.6 m/s", 8f, _ => Vector3.UnitX * 0.6f, _ => Vector3.Zero, 3f),
            ("2 秒立って前へ歩く 6 秒", 8f, _ => Vector3.Zero, t => t < 2f ? Vector3.Zero : Vector3.UnitZ * 0.6f, 99f),
        })
        {
            Console.WriteLine($"== 組み合わせ: {name} ==");
            foreach (var c in configs)
            {
                var o = Run(1f, seconds, push, move, pushAt, 0f, 1f, null, 1f,
                    t => t with { JointAssistHover = c.H, JointAssistCarry = c.C, JointAssistUpright = c.U, JointAssistFoot = c.F });
                Console.WriteLine($"{c.Name,-18} | {Fmt(o, seconds)} 膝={o.KneeDeg,4:0}° 股={o.HipDeg,4:0}°");
            }
        }
    }

    [TestMethod]
    public void LegHeightTarget_Sweep()
    {
        // 検証: 脚の IK に立つ高さの骨盤目標を渡すと（HoverLegHeightTarget）、打ち消し 0% でも立ち高さ・膝が戻るか。
        var cal = Run(1f, 6f, _ => Vector3.Zero, _ => Vector3.Zero, 99f, 1f, 1f, null, 1f);
        Console.WriteLine($"目標 1・打ち消し 100%・補助 1: y={cal.MeanY:0.000} 膝={cal.KneeDeg:0}° 股={cal.HipDeg:0}° 外={cal.LiftShare * 100f:0.0}%");
        foreach (var (name, seconds, push, move, pushAt) in new (string, float, Func<float, Vector3>, Func<float, Vector3>, float)[]
        {
            ("静かに 10 秒", 10f, _ => Vector3.Zero, _ => Vector3.Zero, 99f),
            ("3 秒で後へ 0.6 m/s", 8f, _ => -Vector3.UnitZ * 0.6f, _ => Vector3.Zero, 3f),
            ("2 秒立って前へ歩く 6 秒", 8f, _ => Vector3.Zero, t => t < 2f ? Vector3.Zero : Vector3.UnitZ * 0.6f, 99f),
        })
        {
            Console.WriteLine($"== 打ち消し 0%、{name} ==");
            foreach (var target in new[] { 0f, 0.5f, 1f })
            {
                foreach (var a in new[] { 0.05f, 0.1f, 0.2f, 0.3f, 0.5f, 1f })
                {
                    var o = Run(a, seconds, push, move, pushAt, 0f, 1f, null, target);
                    Console.WriteLine($"目標 {target:0.0} 補助 {a,4:0.00} | {Fmt(o, seconds)} 膝={o.KneeDeg,4:0}° 股={o.HipDeg,4:0}°");
                }
            }
        }
    }

    [TestMethod]
    public void KneeAngle_Calibration_And_ServoHz()
    {
        // 較正: 標準（補助 1・打ち消し 100%）で立った姿の膝・股の角度。膝の軸の向きの取り方で 0° が真っすぐか 180° が真っすぐかが決まる。
        var cal = Run(1f, 6f, _ => Vector3.Zero, _ => Vector3.Zero, 99f);
        Console.WriteLine($"較正（補助 1・打ち消し 100%）: y={cal.MeanY:0.000} 膝={cal.KneeDeg:0}° 股={cal.HipDeg:0}°");
        foreach (var a in new[] { 0.3f, 0.5f })
        {
            Console.WriteLine($"== 打ち消し 0%、補助 {a}、静かに 10 秒、脚サーボの帯域 ==");
            foreach (var hz in new[] { 22f, 44f, 88f })
            {
                var o = Run(a, 10f, _ => Vector3.Zero, _ => Vector3.Zero, 99f, 0f, 1f, hz);
                Console.WriteLine($"帯域 {hz,3:0} Hz | {Fmt(o, 10f)} 膝={o.KneeDeg,4:0}° 股={o.HipDeg,4:0}°");
            }
        }
    }

    [TestMethod]
    public void GravityShare_Sweep()
    {
        // 重力の打ち消し（HoverGravityShare）を 100 → 0% へ 10% 刻み。補助は 0.5（今の HybridPunch）と 1。
        foreach (var assist in new[] { 0.5f, 1f })
        {
            foreach (var (name, seconds, push, move, pushAt) in new (string, float, Func<float, Vector3>, Func<float, Vector3>, float)[]
            {
                ("静かに 10 秒", 10f, _ => Vector3.Zero, _ => Vector3.Zero, 99f),
                ("3 秒で前へ 0.3 m/s", 8f, _ => Vector3.UnitZ * 0.3f, _ => Vector3.Zero, 3f),
                ("3 秒で後へ 0.6 m/s", 8f, _ => -Vector3.UnitZ * 0.6f, _ => Vector3.Zero, 3f),
                ("2 秒立って前へ歩く 6 秒", 8f, _ => Vector3.Zero, t => t < 2f ? Vector3.Zero : Vector3.UnitZ * 0.6f, 99f),
            })
            {
                Console.WriteLine($"== 補助 {assist:0.0}、{name} ==");
                for (var share = 1f; share >= -0.001f; share -= 0.1f)
                {
                    Console.WriteLine($"打ち消し {share * 100f,4:0}% | {Fmt(Run(assist, seconds, push, move, pushAt, MathF.Max(0f, share)), seconds)}");
                }
            }
        }
    }

    [TestMethod]
    public void Pushed_Stand()
    {
        foreach (var (name, dir) in new[] { ("前", Vector3.UnitZ), ("後", -Vector3.UnitZ), ("横", Vector3.UnitX) })
        {
            foreach (var speed in new[] { 0.3f, 0.6f })
            {
                Console.WriteLine($"== 3 秒で胴を{name}へ {speed:0.0} m/s 押す、8 秒 ==");
                foreach (var a in Assists)
                {
                    Console.WriteLine($"補助 {a,4:0.00} | {Fmt(Run(a, 8f, _ => dir * speed, _ => Vector3.Zero, 3f), 8f)}");
                }
            }
        }
    }

    [TestMethod]
    public void Walk_Forward()
    {
        Console.WriteLine("== 2 秒立って、前へ 0.6 の歩き 6 秒 ==");
        foreach (var a in Assists)
        {
            Console.WriteLine($"補助 {a,4:0.00} | {Fmt(Run(a, 8f, _ => Vector3.Zero, t => t < 2f ? Vector3.Zero : Vector3.UnitZ * 0.6f, 99f), 8f)}");
        }
    }
}
