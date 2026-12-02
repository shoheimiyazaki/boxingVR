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

    private static Fighter Spawn(PhysicsWorld world, FighterTuning tuning)
    {
        world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
        return Fighter.Spawn(world, tuning, "f", Vector3.Zero, 0f);
    }

    private static readonly System.Reflection.FieldInfo HoverIntegralField = typeof(Fighter).GetField("_hoverIntegral", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

    private static readonly (string Name, FighterTuning Tuning)[] ReviewConfigs =
    [
        ("標準の関節駆動（補助 0.5・打ち消し 100%・目標 0）", FighterTuning.HybridPunch),
        ("目標 1・補助 0.5・打ち消し 0%", Tune(0.5f, 0f, 1f, null, 1f)),
        ("目標 1・補助 1・打ち消し 0%", Tune(1f, 0f, 1f, null, 1f)),
        ("H0 C1 U.25 F1・目標 1・打ち消し 0%", Tune(1f, 0f, 1f, null, 1f) with { JointAssistHover = 0f, JointAssistCarry = 1f, JointAssistUpright = 0.25f, JointAssistFoot = 1f }),
    ];

    [TestMethod]
    public void Review_HoverIntegral_And_HeightGap()
    {
        // レビュー（中 1・中 2）: 外の上向きの力のうち、ホバーの積分項（_hoverIntegral、上限 ±0.3 g × hoverScale）が上限に張り付いていないか。
        // 脚へ渡す高さ（HoverHeight）と実際の骨盤の高さ・関節の開き・膝の曲がりの食い違い。静かに立つ 3〜10 秒の平均。
        const float g = 9.81f;
        foreach (var (name, tuning) in ReviewConfigs)
        {
            using var world = new PhysicsWorld(conserveAngularMomentum: true);
            var f = Spawn(world, tuning);
            var guardL = new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false);
            var guardR = new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false);
            float integralSum = 0f, integralMax = 0f, hoverSum = 0f, ySum = 0f, gapMax = 0f, kneeSum = 0f;
            var n = 0;
            for (var i = 0; i < 240 * 10; i++)
            {
                f.ApplyControl(new FighterCommand(Vector3.Zero, Vector3.UnitZ, guardL, guardR), Dt);
                world.Step(Dt);
                if (i < 240 * 3)
                {
                    continue;
                }

                var integral = (float)HoverIntegralField.GetValue(f)!;
                integralSum += integral;
                integralMax = MathF.Max(integralMax, MathF.Abs(integral));
                hoverSum += f.HoverHeight;
                ySum += f.PelvisPosition.Y;
                foreach (var (_, gap) in f.JointGaps())
                {
                    gapMax = MathF.Max(gapMax, gap);
                }

                var (kneeL, _) = LegAngles(world, f.Parts.LeftThigh, f.Parts.LeftShin);
                var (kneeR, _) = LegAngles(world, f.Parts.RightThigh, f.Parts.RightShin);
                kneeSum += 0.5f * (kneeL + kneeR);
                n++;
            }

            Console.WriteLine($"{name}: 積分の平均 {integralSum / n / g:0.000} g（上限 0.3 g に対し最大 {integralMax / g:0.000} g）、ホバーの目標の高さ {hoverSum / n:0.000} m、骨盤 y {ySum / n:0.000} m、差 {(ySum - hoverSum) / n * 1000f:0.0} mm、関節の開き最大 {gapMax * 1000f:0.0} mm、膝 {kneeSum / n:0}°");
        }
    }

    [TestMethod]
    public void Review_FaintChain()
    {
        // レビュー（中 3、有効にする前に必須）: 意識が抜けたら（Concussion を足して Consciousness を 0 へ）張りが抜け、腰が落ちて倒れるか。
        // 3 秒立たせてから Concussion = 1。以降 6 秒の骨盤 y・張り・状態。
        foreach (var (name, tuning) in ReviewConfigs)
        {
            using var world = new PhysicsWorld(conserveAngularMomentum: true);
            var f = Spawn(world, tuning);
            var guardL = new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false);
            var guardR = new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false);
            var line = new System.Text.StringBuilder($"{name}: ");
            float downAt = -1f;
            for (var i = 0; i < 240 * 9; i++)
            {
                var t = i * Dt;
                if (i == 240 * 3)
                {
                    f.Concussion = 1f;
                }

                f.ApplyControl(new FighterCommand(Vector3.Zero, Vector3.UnitZ, guardL, guardR), Dt);
                world.Step(Dt);
                if (downAt < 0f && t > 3f && f.State != FighterState.Standing)
                {
                    downAt = t - 3f;
                }

                if (i > 240 * 3 && (i - (240 * 3)) % 240 == 0)
                {
                    line.Append(FormattableString.Invariant($"+{(i - (240 * 3)) / 240}s y={f.PelvisPosition.Y:0.00} 張り={f.Tone:0.00} {f.State}; "));
                }
            }

            Console.WriteLine($"{line}→ 立位でなくなるまで {(downAt < 0f ? "なし" : $"{downAt:0.00} s")}");
        }
    }

    /// <summary>試合と同じ手順でボクセルの体を付ける（<c>BoxingGame</c> の生成: BoxerBody ＋ RefreshVoxelMass）。</summary>
    private static Fighter SpawnVoxel(PhysicsWorld world, FighterTuning tuning, string name, Vector3 feet, float yaw, bool red)
    {
        var f = Fighter.Spawn(world, tuning, name, feet, yaw);
        var model = MiniRing.LowPoly.BoxerModel.Build(tuning.HalfExtents, tuning.ModelSubdivisions);
        var look = MiniRing.Voxels.FaceLook.For(MiniRing.Bots.BotNames.RingNameOf(name)) with { Parts = MiniRing.Voxels.FaceParts.For(name) };
        f.Voxels = new MiniRing.Voxels.BoxerBody(f, world, tuning, model, red ? MiniRing.Voxels.Outfit.RedCorner : MiniRing.Voxels.Outfit.BlueCorner,
            MiniRing.Voxels.BoxerVoxelOverrides.Shipped, look, MiniRing.Voxels.FaceSpec.FromLook(look, name), 1f);
        f.RefreshVoxelMass();
        return f;
    }

    [TestMethod]
    public void Bisect_GameConditions()
    {
        // 単独の体を試合の条件へ 1 つずつ近づける（脚が高さを保つ設定と標準の設定、3 秒後と 8 秒後の骨盤の高さ・膝・全質量）。
        var legsHold = Tune(1f, 0f, 1f, null, 1f) with { JointAssistHover = 0f, JointAssistCarry = 1f, JointAssistUpright = 0.25f, JointAssistFoot = 1f };
        foreach (var (cfgName, tuning) in new[] { ("標準", FighterTuning.HybridPunch), ("脚が高さを保つ", legsHold) })
        {
            foreach (var (variant, voxel, opponent) in new[] { ("A 単独・箱の体", false, false), ("B 単独・ボクセルの体", true, false), ("C ボクセルの体 ＋ 相手", true, true) })
            {
                using var world = new PhysicsWorld(conserveAngularMomentum: true);
                world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
                var f = voxel ? SpawnVoxel(world, tuning, "cpu", new Vector3(0f, 0f, 1.5f), MathF.PI, false) : Fighter.Spawn(world, tuning, "cpu", new Vector3(0f, 0f, 1.5f), MathF.PI);
                var other = opponent ? SpawnVoxel(world, tuning, "player", new Vector3(0f, 0f, -1.5f), 0f, true) : null;
                var line = new System.Text.StringBuilder(FormattableString.Invariant($"{cfgName} / {variant}: 質量 {f.TotalMass:0.0} kg  "));
                for (var i = 1; i <= 240 * 8; i++)
                {
                    var towards = other is null ? new Vector3(0f, 0f, -1f) : Vector3.Normalize(other.PelvisPosition - f.PelvisPosition with { Y = other.PelvisPosition.Y });
                    var cmd = new FighterCommand(Vector3.Zero, towards, new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false), new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false));
                    f.ApplyControl(cmd, Dt);
                    if (other is not null)
                    {
                        var back = new FighterCommand(Vector3.Zero, Vector3.UnitZ, new HandCommand(AiControl.Guard(Hand.Left, other.ArmReach), false), new HandCommand(AiControl.Guard(Hand.Right, other.ArmReach), false));
                        other.ApplyControl(back, Dt);
                    }

                    world.Step(Dt);
                    if (i == 240 * 3 || i == 240 * 8)
                    {
                        var (knee, _) = LegAngles(world, f.Parts.LeftThigh, f.Parts.LeftShin);
                        line.Append(FormattableString.Invariant($"{i / 240}s 骨盤 {f.PelvisPosition.Y:0.00} 目標 {f.HoverHeight:0.00} 膝 {knee:0}° {f.State}; "));
                    }
                }

                Console.WriteLine(line.ToString());
            }
        }
    }

    [TestMethod]
    public void Bisect_VoxelBody_LegStrength()
    {
        // ボクセルの体を付けると崩れる原因: 脚の力（LegStrength、残った筋の断面から）か、質量・慣性の置き直しか。
        // 脚の筋の上限 s を上げて立ち高さが戻るか。LegStrength の値を箱の体と並べる。
        foreach (var s in new[] { 1f, 2f, 4f, 8f })
        {
            var tuning = Tune(1f, 0f, s, null, 1f) with { JointAssistHover = 0f, JointAssistCarry = 1f, JointAssistUpright = 0.25f, JointAssistFoot = 1f };
            foreach (var (variant, voxel) in new[] { ("箱の体", false), ("ボクセルの体", true) })
            {
                using var world = new PhysicsWorld(conserveAngularMomentum: true);
                world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
                var f = voxel ? SpawnVoxel(world, tuning, "cpu", new Vector3(0f, 0f, 1.5f), MathF.PI, false) : Fighter.Spawn(world, tuning, "cpu", new Vector3(0f, 0f, 1.5f), MathF.PI);
                var guardL = new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false);
                var guardR = new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false);
                for (var i = 0; i < 240 * 4; i++)
                {
                    f.ApplyControl(new FighterCommand(Vector3.Zero, new Vector3(0f, 0f, -1f), guardL, guardR), Dt);
                    world.Step(Dt);
                }

                var (knee, _) = LegAngles(world, f.Parts.LeftThigh, f.Parts.LeftShin);
                Console.WriteLine(FormattableString.Invariant(
                    $"s={s:0} {variant}: 骨盤 {f.PelvisPosition.Y:0.00} 膝 {knee:0}° LegStrength 左 {f.LegStrength(true):0.00} 右 {f.LegStrength(false):0.00} {f.State}"));
            }
        }
    }

    [TestMethod]
    public void Bisect_VoxelBody_InertiaAndHz()
    {
        // 仮説: ボクセルの体の脚の部位は慣性が小さく（質量・慣性の置き直し）、サーボのバネ（慣性 × 帯域²）が柔らかくなる。
        // 脚の部位の質量と慣性（箱 / ボクセル）と、脚サーボの帯域 f を上げたときの立ち高さ。
        foreach (var voxel in new[] { false, true })
        {
            using var world = new PhysicsWorld(conserveAngularMomentum: true);
            world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
            var tuning = Tune(1f, 0f, 1f, null, 1f);
            var f = voxel ? SpawnVoxel(world, tuning, "cpu", new Vector3(0f, 0f, 1.5f), MathF.PI, false) : Fighter.Spawn(world, tuning, "cpu", new Vector3(0f, 0f, 1.5f), MathF.PI);
            string Part(string n, int id) => FormattableString.Invariant($"{n} {world.GetMass(id):0.00} kg 慣性 {world.GetLocalInertiaDiagonal(id).X:0.000}/{world.GetLocalInertiaDiagonal(id).Y:0.000}/{world.GetLocalInertiaDiagonal(id).Z:0.000}");
            Console.WriteLine($"{(voxel ? "ボクセル" : "箱")}: {Part("骨盤", f.Parts.Pelvis)} | {Part("腿", f.Parts.LeftThigh)} | {Part("すね", f.Parts.LeftShin)} | {Part("足", f.Parts.LeftFoot)}");
        }

        foreach (var hz in new[] { 22f, 44f, 88f, 176f })
        {
            var tuning = Tune(1f, 0f, 1f, hz, 1f) with { JointAssistHover = 0f, JointAssistCarry = 1f, JointAssistUpright = 0.25f, JointAssistFoot = 1f };
            foreach (var (variant, voxel) in new[] { ("箱の体", false), ("ボクセルの体", true) })
            {
                using var world = new PhysicsWorld(conserveAngularMomentum: true);
                world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
                var f = voxel ? SpawnVoxel(world, tuning, "cpu", new Vector3(0f, 0f, 1.5f), MathF.PI, false) : Fighter.Spawn(world, tuning, "cpu", new Vector3(0f, 0f, 1.5f), MathF.PI);
                var guardL = new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false);
                var guardR = new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false);
                for (var i = 0; i < 240 * 4; i++)
                {
                    f.ApplyControl(new FighterCommand(Vector3.Zero, new Vector3(0f, 0f, -1f), guardL, guardR), Dt);
                    world.Step(Dt);
                }

                var (knee, _) = LegAngles(world, f.Parts.LeftThigh, f.Parts.LeftShin);
                Console.WriteLine(FormattableString.Invariant($"帯域 {hz:0} Hz {variant}: 骨盤 {f.PelvisPosition.Y:0.00} 膝 {knee:0}° {f.State}"));
            }
        }
    }

    private sealed class GameScript : IFighterControl
    {
        public float Time { get; set; }

        public FighterCommand Read(in FighterSense s, float dt)
        {
            var face = s.OpponentChest - s.Self.Origin;
            face.Y = 0f;
            face = Vector3.Normalize(face);
            // 横へ歩く（相手と組み合わない向き）。
            var side = Vector3.Cross(Vector3.UnitY, face);
            return new FighterCommand(Time >= 6f ? side * 0.6f : Vector3.Zero, face,
                new HandCommand(AiControl.Guard(Hand.Left, s.ArmReach), false), new HandCommand(AiControl.Guard(Hand.Right, s.ArmReach), false));
        }
    }

    [TestMethod]
    public void Game_LegsHold_ServoHz()
    {
        // 試合の中（BoxingGame）で、脚が高さを保つ設定の脚サーボの帯域を振る。静かに（1〜2.4 秒）・後ろへ 0.6 m/s 押す（2.5 秒）・横へ歩く（6 秒から）。
        FighterTuning Hold(float hz) => Tune(1f, 0f, 1f, hz, 1f) with { JointAssistHover = 0f, JointAssistCarry = 1f, JointAssistUpright = 0.25f, JointAssistFoot = 1f };
        foreach (var (name, tuning) in new[] { ("標準 22 Hz", FighterTuning.HybridPunch), ("脚が高さを保つ 22 Hz", Hold(22f)), ("脚が高さを保つ 33 Hz", Hold(33f)), ("脚が高さを保つ 44 Hz", Hold(44f)), ("脚が高さを保つ 66 Hz", Hold(66f)) })
        {
            var script = new GameScript();
            using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => script, _ => new StandGuard()));
            float quietSum = 0f, minY = 9f, lift = 0f, torque = 0f, downAt = -1f;
            var quietN = 0;
            var start = Vector3.Zero;
            for (var i = 0; i < 60 * 10; i++)
            {
                var t = i / 60f;
                script.Time = t;
                if (i == 150)
                {
                    var away = game.Cpu.PelvisPosition - game.Player.PelvisPosition;
                    away.Y = 0f;
                    game.World.ApplyLinearImpulse(game.Cpu.Parts.Chest, Vector3.Normalize(away) * (0.6f * game.Cpu.TotalMass));
                }

                if (i == 60 * 6)
                {
                    start = game.Cpu.PelvisPosition;
                }

                game.Step(default, 1f / 60f);
                var rel = game.Cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight;
                if (t >= 1f && t < 2.4f)
                {
                    quietSum += rel;
                    quietN++;
                }

                if (t >= 1f)
                {
                    minY = MathF.Min(minY, rel);
                }

                lift += game.Cpu.SupportLift;
                torque += game.Cpu.OutsideTorqueOnRoot.Length();
                if (downAt < 0f && game.Cpu.State != FighterState.Standing)
                {
                    downAt = t;
                }
            }

            var moved = game.Cpu.PelvisPosition - start;
            Console.WriteLine(FormattableString.Invariant(
                $"{name,-22} | 静かに 骨盤 {quietSum / quietN:0.00} m  最小 {minY:0.00} m  外の上向き {lift / 600f / (game.Cpu.TotalMass * 9.81f / 240f) * 100f:0.0}%  歩き {new Vector2(moved.X, moved.Z).Length() * 100f:0}cm  {(downAt < 0f ? "倒れず" : $"倒れ {downAt:0.0}s")}  根ねじり {torque / 600f * 240f:0.0}N·m"));
        }
    }

    private static FighterTuning HoldFf(float hz, float ff) =>
        Tune(1f, 0f, 1f, hz, 1f) with { JointAssistHover = 0f, JointAssistCarry = 1f, JointAssistUpright = 0.25f, JointAssistFoot = 1f, JointGravityTorqueShare = ff };

    [TestMethod]
    public void GravityTorque_Standalone()
    {
        // 重力の関節トルクの先出し（JointGravityTorqueShare）を 0 / 0.5 / 1 に。脚サーボは 22 Hz のまま。箱の体とボクセルの体、静かに 4 秒。
        foreach (var ff in new[] { 0f, 0.5f, 1f })
        {
            foreach (var (variant, voxel) in new[] { ("箱の体", false), ("ボクセルの体", true) })
            {
                using var world = new PhysicsWorld(conserveAngularMomentum: true);
                world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
                var tuning = HoldFf(22f, ff);
                var f = voxel ? SpawnVoxel(world, tuning, "cpu", new Vector3(0f, 0f, 1.5f), MathF.PI, false) : Fighter.Spawn(world, tuning, "cpu", new Vector3(0f, 0f, 1.5f), MathF.PI);
                var guardL = new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false);
                var guardR = new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false);
                float lift = 0f;
                for (var i = 0; i < 240 * 4; i++)
                {
                    f.ApplyControl(new FighterCommand(Vector3.Zero, new Vector3(0f, 0f, -1f), guardL, guardR), Dt);
                    world.Step(Dt);
                    lift += f.SupportLift;
                }

                var (knee, _) = LegAngles(world, f.Parts.LeftThigh, f.Parts.LeftShin);
                Console.WriteLine(FormattableString.Invariant($"先出し {ff:0.0} 22 Hz {variant}: 骨盤 {f.PelvisPosition.Y:0.00} 膝 {knee:0}° 外の上向き {lift / (240f * 4f) / (f.TotalMass * 9.81f / 240f) * 100f:0.0}% {f.State}"));
            }
        }
    }

    [TestMethod]
    public void GravityTorque_InGame()
    {
        // 試合の中（BoxingGame）で、22 Hz のまま先出しを振る（§10.13 の表と同じ測り）。
        foreach (var (name, tuning) in new[] { ("標準 22 Hz", FighterTuning.HybridPunch), ("高さ保持 22 Hz 先出し 0", HoldFf(22f, 0f)), ("高さ保持 22 Hz 先出し 0.5", HoldFf(22f, 0.5f)), ("高さ保持 22 Hz 先出し 1", HoldFf(22f, 1f)), ("高さ保持 44 Hz 先出し 1", HoldFf(44f, 1f)) })
        {
            var script = new GameScript();
            using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => script, _ => new StandGuard()));
            float quietSum = 0f, minY = 9f, lift = 0f, torque = 0f, downAt = -1f;
            var quietN = 0;
            var start = Vector3.Zero;
            for (var i = 0; i < 60 * 10; i++)
            {
                var t = i / 60f;
                script.Time = t;
                if (i == 150)
                {
                    var away = game.Cpu.PelvisPosition - game.Player.PelvisPosition;
                    away.Y = 0f;
                    game.World.ApplyLinearImpulse(game.Cpu.Parts.Chest, Vector3.Normalize(away) * (0.6f * game.Cpu.TotalMass));
                }

                if (i == 60 * 6)
                {
                    start = game.Cpu.PelvisPosition;
                }

                game.Step(default, 1f / 60f);
                var rel = game.Cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight;
                if (t >= 1f && t < 2.4f)
                {
                    quietSum += rel;
                    quietN++;
                }

                if (t >= 1f)
                {
                    minY = MathF.Min(minY, rel);
                }

                lift += game.Cpu.SupportLift;
                torque += game.Cpu.OutsideTorqueOnRoot.Length();
                if (downAt < 0f && game.Cpu.State != FighterState.Standing)
                {
                    downAt = t;
                }
            }

            var moved = game.Cpu.PelvisPosition - start;
            Console.WriteLine(FormattableString.Invariant(
                $"{name,-26} | 静かに 骨盤 {quietSum / quietN:0.00} m  最小 {minY:0.00} m  外の上向き {lift / 600f / (game.Cpu.TotalMass * 9.81f / 240f) * 100f:0.0}%  歩き {new Vector2(moved.X, moved.Z).Length() * 100f:0}cm  {(downAt < 0f ? "倒れず" : $"倒れ {downAt:0.0}s")}  根ねじり {torque / 600f * 240f:0.0}N·m"));
        }
    }

    private static (string Name, FighterTuning Tuning)[]? _boutConfigs;

    [TestMethod]
    public void Bout_ExternalToInternalMix()
    {
        // 重さを支える役を、外のホバーの重力の打ち消し（1 − s）から、脚の関節トルクの先出し（s）へ段階的に移す（脚の高さ目標 1、補助は標準 0.5、22 Hz）。
        var b = FighterTuning.HybridPunch with { HoverLegHeightTarget = 1f };
        _boutConfigs =
        [
            ("標準", FighterTuning.HybridPunch),
            ("s = 0（外 100% ＋ 目標 1）", b),
            ("s = 0.25", b with { HoverGravityShare = 0.75f, JointGravityTorqueShare = 0.25f }),
            ("s = 0.5", b with { HoverGravityShare = 0.5f, JointGravityTorqueShare = 0.5f }),
            ("s = 0.75", b with { HoverGravityShare = 0.25f, JointGravityTorqueShare = 0.75f }),
            ("s = 1（外 0%）", b with { HoverGravityShare = 0f, JointGravityTorqueShare = 1f }),
        ];
        try
        {
            Bout_Compare();
        }
        finally
        {
            _boutConfigs = null;
        }
    }

    [TestMethod]
    public void Bout_OneKnobAtATime()
    {
        // 標準の関節駆動（HybridPunch）から、新しいつまみを 1 つずつ足す。試合の当て数・立位の骨盤がどこで崩れるか。
        var s = FighterTuning.HybridPunch;
        _boutConfigs =
        [
            ("標準", s),
            ("＋脚の高さ目標 1", s with { HoverLegHeightTarget = 1f }),
            ("＋重力の打ち消し 0%", s with { HoverGravityShare = 0f }),
            ("＋先出し 1", s with { JointGravityTorqueShare = 1f }),
            ("＋目標 1 ＋打ち消し 0% ＋先出し 1（補助は標準 0.5）", s with { HoverLegHeightTarget = 1f, HoverGravityShare = 0f, JointGravityTorqueShare = 1f }),
            ("＋先出し 1 ＋目標 1（打ち消しは満額）", s with { HoverLegHeightTarget = 1f, JointGravityTorqueShare = 1f }),
        ];
        try
        {
            Bout_Compare();
        }
        finally
        {
            _boutConfigs = null;
        }
    }

    [TestMethod]
    public void Bout_Channels()
    {
        // 22 Hz・先出し 1・脚の目標 1・打ち消し 0%。補助の 4 つの力（ホバー H・運ぶ C・傾き U・足 F）を 1 つずつ標準の 0.5 へ戻して、試合の当て数がどこで戻るか。
        FighterTuning Ch(float h, float c, float u, float f) => HoldFf(22f, 1f) with { JointAssistHover = h, JointAssistCarry = c, JointAssistUpright = u, JointAssistFoot = f };
        _boutConfigs =
        [
            ("標準 22 Hz", FighterTuning.HybridPunch),
            ("H0 C1 U.25 F1（基準）", Ch(0f, 1f, 0.25f, 1f)),
            ("H.5 C1 U.25 F1", Ch(0.5f, 1f, 0.25f, 1f)),
            ("H0 C.5 U.25 F.5", Ch(0f, 0.5f, 0.25f, 0.5f)),
            ("H0 C1 U.5 F1", Ch(0f, 1f, 0.5f, 1f)),
            ("H.5 C.5 U.5 F.5", Ch(0.5f, 0.5f, 0.5f, 0.5f)),
        ];
        try
        {
            Bout_Compare();
        }
        finally
        {
            _boutConfigs = null;
        }
    }

    [TestMethod]
    public void Bout_Compare()
    {
        // ボット同士の試合（swarmer 対 champion、ボクセルのグローブ、コーナー始まり）を、設定ごとに同じ種 8 通りで 45 秒ずつ。
        // 見るもの: 当てた数・最初に当たるまで・倒れた回数（立位でなくなった瞬間の数、両者）・立っている間の骨盤の高さ・1 歩の時間。
        var configs = _boutConfigs ?? new[]
        {
            ("標準 22 Hz", FighterTuning.HybridPunch),
            ("高さ保持 22 Hz 先出し 0.5", HoldFf(22f, 0.5f)),
            ("高さ保持 22 Hz 先出し 1", HoldFf(22f, 1f)),
            ("高さ保持 44 Hz 先出し 1", HoldFf(44f, 1f)),
            ("高さ保持 22 Hz 先出し 1・疲れなし", HoldFf(22f, 1f) with { StaminaFatigue = false, PlayerFatigue = false }),
        };
        foreach (var (name, tuning) in configs)
        {
            int hitsTotal = 0, fallsTotal = 0, boutsWithFall = 0, firstHitN = 0;
            float firstHitSum = 0f, standY = 0f, ms = 0f;
            var sliceY = new float[3];
            var sliceN = new long[3];
            long standN = 0;
            var perSeed = new System.Text.StringBuilder();
            foreach (var seed in Enumerable.Range(1, 8))
            {
                var corners = new BoxingCorners("bout", s => MiniRing.Bots.BotCatalog.Create("swarmer", s), s => MiniRing.Bots.BotCatalog.Create("champion", s), VoxelGloves: true).StartingAtCorners();
                using var game = new BoxingGame(tuning, seed, corners);
                var wasUp = new[] { true, true };
                var hits = 0;
                var falls = 0;
                var first = float.NaN;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (var i = 1; i <= 60 * 45; i++)
                {
                    game.Step(default, 1f / 60f);
                    hits += game.RecentHits.Count;
                    if (float.IsNaN(first) && hits > 0)
                    {
                        first = i / 60f;
                    }

                    var fighters = new[] { game.Player, game.Cpu };
                    for (var k = 0; k < 2; k++)
                    {
                        var up = fighters[k].State == FighterState.Standing;
                        if (wasUp[k] && !up)
                        {
                            falls++;
                        }

                        wasUp[k] = up;
                        if (up)
                        {
                            var rel = fighters[k].PelvisPosition.Y - BoxingGame.RingSurfaceHeight;
                            var slice = i < 60 * 10 ? 0 : i < 60 * 25 ? 1 : 2;
                            sliceY[slice] += rel;
                            sliceN[slice]++;
                            standY += rel;
                            standN++;
                        }
                    }
                }

                watch.Stop();
                ms += (float)watch.Elapsed.TotalMilliseconds / (60 * 45);
                hitsTotal += hits;
                fallsTotal += falls;
                if (falls > 0)
                {
                    boutsWithFall++;
                }

                if (!float.IsNaN(first))
                {
                    firstHitSum += first;
                    firstHitN++;
                }

                perSeed.Append(FormattableString.Invariant($"{seed}:{hits}/{falls} "));
            }

            Console.WriteLine(FormattableString.Invariant(
                $"{name,-22} | 当て {hitsTotal / 8f:0.0}/試合  最初に当たる {(firstHitN > 0 ? firstHitSum / firstHitN : float.NaN):0.0}s ({firstHitN}/8)  倒れ {fallsTotal / 8f:0.0}回/試合 (倒れた試合 {boutsWithFall}/8)  立位の骨盤 {standY / standN:0.00} m（0〜10 秒 {sliceY[0] / Math.Max(1L, sliceN[0]):0.00}・10〜25 秒 {sliceY[1] / Math.Max(1L, sliceN[1]):0.00}・25〜45 秒 {sliceY[2] / Math.Max(1L, sliceN[2]):0.00}）  {ms / 8f:0.00} ms/Step  [種:当て/倒れ {perSeed}]"));
        }
    }

    [TestMethod]
    public void Ledger_StandAndBout_Configs()
    {
        // 釣り合いの帳簿（docs/BALANCE_LEDGER.md）を、標準・s = 0・0.5・1 で、立つ場面と試合（種 4・12 秒）で取って、要約を media_tmp/balance/ へ書く。
        var b = FighterTuning.HybridPunch with { HoverLegHeightTarget = 1f };
        var configs = new (string Name, FighterTuning Tuning)[]
        {
            ("std", FighterTuning.HybridPunch),
            ("s0", b),
            ("s05", b with { HoverGravityShare = 0.5f, JointGravityTorqueShare = 0.5f }),
            ("s1", b with { HoverGravityShare = 0f, JointGravityTorqueShare = 1f }),
        };
        Directory.CreateDirectory("media_tmp/balance");
        foreach (var scene in new[] { "stand", "bout" })
        {
            foreach (var (name, tuning) in configs)
            {
                var corners = scene == "stand"
                    ? new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard())
                    : new BoxingCorners("bout", s => MiniRing.Bots.BotCatalog.Create("swarmer", s), s => MiniRing.Bots.BotCatalog.Create("champion", s), VoxelGloves: true).StartingAtCorners();
                using var game = new BoxingGame(tuning, scene == "stand" ? 1 : 4, corners);
                using var ledger = new MiniRing.Diagnostics.BalanceLedger(game, g => g.Player);
                var frames = new List<MiniRing.Diagnostics.BalanceFrame>();
                var steps = scene == "stand" ? 240 * 4 : 240 * 12;
                for (var i = 0; i < steps; i++)
                {
                    game.Step(default, 1f / 240f);
                    if (ledger.Record((i + 1) / 240f, 1f / 240f) is { } frame)
                    {
                        frames.Add(frame);
                    }
                }

                var summary = MiniRing.Diagnostics.BalanceSummary.Format(frames, 0.5f, float.PositiveInfinity, $"ledger {scene} {name}");
                File.WriteAllText($"media_tmp/balance/cfg_{scene}_{name}.balance.txt", summary);
                Console.WriteLine($"=== {scene} {name} ({frames.Count} frames) ===");
            }
        }
    }

    private static (string Name, FighterTuning Tuning)[]? _approachConfigs;

    [TestMethod]
    public void Bout_Approach_Ablation()
    {
        // s = 1（外の打ち消し 0%・先出し 1）を土台に、前へ進めない原因の候補を 1 つずつ変える（計画 §10.16）。
        var s1 = FighterTuning.HybridPunch with { HoverLegHeightTarget = 1f, HoverGravityShare = 0f, JointGravityTorqueShare = 1f };
        _approachConfigs =
        [
            ("標準", FighterTuning.HybridPunch),
            ("s=1 土台", s1),
            ("s=1 ホバー PD 0", s1 with { JointAssistHover = 0f }),
            ("s=1 足の外力 1", s1 with { JointAssistFoot = 1f }),
            ("s=1 44Hz", s1 with { LegServoHz = 44f }),
        ];
        try
        {
            Bout_Approach_Diagnostics();
        }
        finally
        {
            _approachConfigs = null;
        }
    }

    [TestMethod]
    public void Bout_Approach_Diagnostics()
    {
        // 脚が重さを持つと前へ進めない原因（計画 §10.16）。ボット同士の試合で、間合いが 1.5 m より離れている間（接近の局面）に、
        // (a) ボットが前へ歩く指令を出しているか（指令の大きさ・割合）、(b) 出した指令に体が付いているか（指令の向きの骨盤の速さ ÷ 指令の速さ）、
        // (c) 床の支えの残り Balance / VerticalBalance（体を運ぶ水平の力は 1 − Balance の割合で切られる）、(d) 足の運びの歩数、
        // (e) 重力の関節トルクの先出しが脚の関節の上限を使う割合、を s ごとに並べる。
        var b = FighterTuning.HybridPunch with { HoverLegHeightTarget = 1f };
        var configs = _approachConfigs ?? new (string Name, FighterTuning Tuning)[]
        {
            ("標準", FighterTuning.HybridPunch),
            ("s = 0", b),
            ("s = 0.5", b with { HoverGravityShare = 0.5f, JointGravityTorqueShare = 0.5f }),
            ("s = 1", b with { HoverGravityShare = 0f, JointGravityTorqueShare = 1f }),
        };
        foreach (var (name, tuning) in configs)
        {
            double closeSum = 0, cmdSum = 0, followSum = 0, balSum = 0, vbalSum = 0, marginSum = 0, ffSum = 0, speedSum = 0;
            double tDistSum = 0, tCutSum = 0, accelSum = 0, desiredSum = 0, heelSum = 0;
            long tetherOn = 0, accelMax = 0, swingTicks = 0;
            double lagStanceSum = 0, lagSwingSum = 0, lagStanceMax = 0;
            long farTicks = 0, cmdTicks = 0, balLow = 0, ffClamp = 0, ffTicks = 0, pairTicks = 0;
            var stepsTotal = 0;
            foreach (var seed in Enumerable.Range(1, 8))
            {
                var corners = new BoxingCorners("bout", s => MiniRing.Bots.BotCatalog.Create("swarmer", s), s => MiniRing.Bots.BotCatalog.Create("champion", s), VoxelGloves: true).StartingAtCorners();
                using var game = new BoxingGame(tuning, seed, corners);
                var fighters = new[] { game.Player, game.Cpu };
                var stepsAtStart = fighters.Sum(f => f.FootworkSteps);
                var lastDistance = float.NaN;
                for (var i = 1; i <= 60 * 30; i++)
                {
                    game.Step(default, 1f / 60f);
                    var a = game.World.GetState(game.Player.Parts.Chest).Position;
                    var c = game.World.GetState(game.Cpu.Parts.Chest).Position;
                    var distance = new Vector2(a.X - c.X, a.Z - c.Z).Length();
                    var closing = float.IsNaN(lastDistance) ? 0f : (lastDistance - distance) * 60f;
                    lastDistance = distance;
                    if (distance < 1.5f)
                    {
                        continue;
                    }

                    pairTicks++;
                    closeSum += closing;
                    foreach (var f in fighters)
                    {
                        if (f.State != FighterState.Standing)
                        {
                            continue;
                        }

                        farTicks++;
                        var cmd = f.LastCommand.ClampedMove;
                        cmd.Y = 0f;
                        var cmdLen = cmd.Length();
                        cmdSum += cmdLen;
                        balSum += f.Balance;
                        vbalSum += f.VerticalBalance;
                        marginSum += float.IsFinite(f.SupportMargin) ? f.SupportMargin : 0f;
                        if (f.Balance < 0.9f)
                        {
                            balLow++;
                        }

                        var v = game.World.GetState(f.Parts.Pelvis).LinearVelocity;
                        speedSum += new Vector2(v.X, v.Z).Length();
                        if (cmdLen > 0.3f)
                        {
                            cmdTicks++;
                            tDistSum += f.DiagTetherDistance;
                            tCutSum += f.DiagTetherCut;
                            if (f.DiagTetherCut > 0.5f)
                            {
                                tetherOn++;
                            }

                            accelSum += f.DiagLocomotionAccel;
                            if (f.DiagLocomotionAccel >= 0.95f * tuning.MaxMoveAccel)
                            {
                                accelMax++;
                            }

                            desiredSum += f.DiagLocomotionDesired;
                            heelSum += 0.5 * (f.DiagHeelSpeed(0) + f.DiagHeelSpeed(1));
                            var swinging = f.DiagSwingingFoot;
                            for (var leg = 0; leg < 2; leg++)
                            {
                                var lag = f.DiagFootLag(leg);
                                if (leg == swinging)
                                {
                                    lagSwingSum += lag;
                                    swingTicks++;
                                }
                                else
                                {
                                    lagStanceSum += lag;
                                    lagStanceMax = Math.Max(lagStanceMax, lag);
                                }
                            }
                            followSum += Vector3.Dot(new Vector3(v.X, 0f, v.Z), cmd / cmdLen) / (cmdLen * tuning.WalkSpeed);
                        }

                        if (tuning.JointGravityTorqueShare > 0f)
                        {
                            ffTicks++;
                            ffSum += f.LegFeedForwardUse;
                            if (f.LegFeedForwardUse >= 1f)
                            {
                                ffClamp++;
                            }
                        }
                    }
                }

                stepsTotal += fighters.Sum(f => f.FootworkSteps) - stepsAtStart;
            }

            Console.WriteLine(FormattableString.Invariant(
                $"{name,-8} | 離れている {pairTicks / 60.0 / 8:0.0}s/試合  間合いの縮む速さ {closeSum / Math.Max(1L, pairTicks):0.00} m/s  指令の大きさ {cmdSum / Math.Max(1L, farTicks):0.00}  指令あり {100.0 * cmdTicks / Math.Max(1L, farTicks):0}%  追従 {followSum / Math.Max(1L, cmdTicks):0.00}  骨盤の水平の速さ {speedSum / Math.Max(1L, farTicks):0.00} m/s  Balance {balSum / Math.Max(1L, farTicks):0.00}（<0.9 が {100.0 * balLow / Math.Max(1L, farTicks):0}%）  VBalance {vbalSum / Math.Max(1L, farTicks):0.00}  支えの余白 {marginSum / Math.Max(1L, farTicks):0.000} m  歩数 {stepsTotal / 8.0 / 2.0 / 30.0:0.00}/秒/人（30 秒全体）  先出しの上限使用 {(ffTicks > 0 ? ffSum / ffTicks : double.NaN):0.00}（上限で切れた {(ffTicks > 0 ? 100.0 * ffClamp / ffTicks : double.NaN):0}%）"));
            Console.WriteLine(FormattableString.Invariant(
                $"{"",-8} |   指令あり中: 足からの距離/たるみ {tDistSum / Math.Max(1L, cmdTicks):0.00}  つなぎ止めで切った割合 {100.0 * tCutSum / Math.Max(1L, cmdTicks):0}%（半分超切った {100.0 * tetherOn / Math.Max(1L, cmdTicks):0}%）  求めた水平の速さ {desiredSum / Math.Max(1L, cmdTicks):0.00} m/s  加速 {accelSum / Math.Max(1L, cmdTicks):0.00} m/s²（上限 {tuning.MaxMoveAccel:0.0} の 95% 以上 {100.0 * accelMax / Math.Max(1L, cmdTicks):0}%）  かかとの水平の速さ {heelSum / Math.Max(1L, cmdTicks):0.00} m/s  計画との遅れ: 踏み出す足 {100.0 * lagSwingSum / Math.Max(1L, swingTicks):0.0} cm・支える足 {100.0 * lagStanceSum / Math.Max(1L, 2 * cmdTicks - swingTicks):0.0} cm（最大 {100.0 * lagStanceMax:0} cm）  踏み出している時間 {100.0 * swingTicks / Math.Max(1L, cmdTicks):0}%"));
        }
    }

    [TestMethod]
    public void Game_Versus_Standalone_StandHeight()
    {
        // 動画（試合の中）と probe（単独の体）で、脚が高さを保つ設定の立ち高さが合うか。試合のリング面は BoxingGame.RingSurfaceHeight。
        var legsHold = Tune(1f, 0f, 1f, null, 1f) with { JointAssistHover = 0f, JointAssistCarry = 1f, JointAssistUpright = 0.25f, JointAssistFoot = 1f };
        foreach (var (name, tuning) in new[] { ("標準", FighterTuning.HybridPunch), ("脚が高さを保つ", legsHold) })
        {
            using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
            var line = new System.Text.StringBuilder($"試合 {name}: ");
            for (var i = 0; i <= 60 * 8; i++)
            {
                if (i % 60 == 0 && i > 0)
                {
                    line.Append(FormattableString.Invariant($"{i / 60}s 青 {game.Cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:0.00} 赤 {game.Player.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:0.00} {game.Cpu.State}; "));
                }

                game.Step(default, 1f / 60f);
            }

            Console.WriteLine(line.ToString());
            using var world = new PhysicsWorld(conserveAngularMomentum: true);
            var f = Spawn(world, tuning);
            var alone = new System.Text.StringBuilder($"単独 {name}: ");
            var guardL = new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false);
            var guardR = new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false);
            for (var i = 0; i <= 240 * 8; i++)
            {
                if (i % 240 == 0 && i > 0)
                {
                    alone.Append(FormattableString.Invariant($"{i / 240}s {f.PelvisPosition.Y:0.00} {f.State}; "));
                }

                f.ApplyControl(new FighterCommand(Vector3.Zero, Vector3.UnitZ, guardL, guardR), Dt);
                world.Step(Dt);
            }

            Console.WriteLine(alone.ToString());
        }
    }

    [TestMethod]
    public void Game_Versus_Standalone_Details()
    {
        // 試合と単独で、脚が高さを保つ設定の 3 秒後の内訳: ホバーの目標・骨盤の高さ・膝・脚の酸素の予算・張り・積分。
        var legsHold = Tune(1f, 0f, 1f, null, 1f) with { JointAssistHover = 0f, JointAssistCarry = 1f, JointAssistUpright = 0.25f, JointAssistFoot = 1f };
        static string Detail(Fighter f, PhysicsWorld w, float ground)
        {
            var (kneeL, _) = LegAngles(w, f.Parts.LeftThigh, f.Parts.LeftShin);
            var (cap, budget) = f.OxygenBudgetOf(MuscleRegion.LeftLeg);
            return FormattableString.Invariant($"骨盤 {f.PelvisPosition.Y - ground:0.000} 目標 {f.HoverHeight:0.000} 膝 {kneeL:0}° 脚の酸素 {budget:0.0}/{cap:0.0} 張り {f.Tone:0.00} {f.State}");
        }

        using var game = new BoxingGame(legsHold, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        for (var i = 0; i < 60 * 3; i++)
        {
            game.Step(default, 1f / 60f);
        }

        Console.WriteLine("試合・青: " + Detail(game.Cpu, game.World, BoxingGame.RingSurfaceHeight));
        using var world = new PhysicsWorld(conserveAngularMomentum: true);
        var f = Spawn(world, legsHold);
        var guardL = new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false);
        var guardR = new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false);
        for (var i = 0; i < 240 * 3; i++)
        {
            f.ApplyControl(new FighterCommand(Vector3.Zero, Vector3.UnitZ, guardL, guardR), Dt);
            world.Step(Dt);
        }

        Console.WriteLine("単独    : " + Detail(f, world, 0f));

        // 床の高さだけを試合のリング面（2.113 m）に上げた単独の体: 絶対の高さへの依存があるか。
        const float top = BoxingGame.RingSurfaceHeight;
        using var highWorld = new PhysicsWorld(conserveAngularMomentum: true);
        highWorld.AddStaticBox(new Vector3(0f, top - 1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
        var high = Fighter.Spawn(highWorld, legsHold, "f", new Vector3(0f, top, 0f), 0f);
        var highL = new HandCommand(AiControl.Guard(Hand.Left, high.ArmReach), false);
        var highR = new HandCommand(AiControl.Guard(Hand.Right, high.ArmReach), false);
        for (var i = 0; i < 240 * 3; i++)
        {
            high.ApplyControl(new FighterCommand(Vector3.Zero, Vector3.UnitZ, highL, highR), Dt);
            highWorld.Step(Dt);
        }

        Console.WriteLine("単独（床 2.113 m）: " + Detail(high, highWorld, top));
    }

    [TestMethod]
    public void Review_PartialFaint_Sag()
    {
        // 張りが部分的に抜ける意識（FaintSag の域）: Concussion を {0.3, 0.5, 0.6, 0.7} にして 3 秒立たせた後の 3 秒間の骨盤 y と張りと状態。
        foreach (var concussion in new[] { 0.3f, 0.5f, 0.6f, 0.7f })
        {
            foreach (var (name, tuning) in ReviewConfigs)
            {
                using var world = new PhysicsWorld(conserveAngularMomentum: true);
                var f = Spawn(world, tuning);
                var guardL = new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false);
                var guardR = new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false);
                float yBefore = 0f, yMin = 9f, toneAtEnd = 0f;
                var state = FighterState.Standing;
                for (var i = 0; i < 240 * 6; i++)
                {
                    if (i == 240 * 3)
                    {
                        yBefore = f.PelvisPosition.Y;
                        f.Concussion = concussion;
                    }

                    f.ApplyControl(new FighterCommand(Vector3.Zero, Vector3.UnitZ, guardL, guardR), Dt);
                    world.Step(Dt);
                    if (i >= 240 * 3)
                    {
                        yMin = MathF.Min(yMin, f.PelvisPosition.Y);
                    }

                    toneAtEnd = f.Tone;
                    state = f.State;
                }

                Console.WriteLine(FormattableString.Invariant(
                    $"脳しんとう {concussion:0.0} | {name,-40} 直前 y={yBefore:0.00} 最小 y={yMin:0.00} 張り={toneAtEnd:0.00} 意識={f.Consciousness:0.00} {state}"));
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
