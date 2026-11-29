using System.Globalization;
using System.Numerics;
using MiniRing.Arena;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>調査（2026-11-29、段 2a）: 右ストレート 1 本の間の骨盤・腹・胸の鉛直軸まわりの角速度・角運動量を時系列で並べる。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class HipChainProbe
{
    [TestMethod]
    public void Trace()
    {
        foreach (var k in new[] { 0.4f, 1.6f })
        {
            var tuning = FighterTuning.Default with { PelvisRotatorTorque = FighterTuning.Default.PelvisRotatorTorque * k };
            using var bout = new PunchLab.Bout(new(PunchLabPath.Standard, "still", "chin", 0f, false), 1, 0.09f, tuning);
            while (bout.PunchTime is null)
            {
                bout.Step();
            }

            var f = bout.Game.Player;
            var w = bout.Game.World;
            var ids = new[] { f.Parts.Pelvis, f.Parts.Abdomen ?? f.Parts.Pelvis, f.Parts.Chest };
            var hit = false;
            var n = 0;
            while (bout.PunchTime is { } t && t < 0.4f && !hit)
            {
                bout.Step();
                hit = bout.Game.RecentHits.Any(h => h.Attacker == f && h.Hand == Hand.Right);
                if (n++ % 6 == 0 || hit)
                {
                    var com = f.CenterOfMass;
                    var body = f.AllParts.Sum(id => YawAboutCom(w, id, com));
                    Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                        $"k{k:0.0} t {t:0.000} yaw P {Yaw(w, ids[0]):0.0} A {Yaw(w, ids[1]):0.0} C {Yaw(w, ids[2]):0.0} | w P {w.GetState(ids[0]).AngularVelocity.Y:0.00} A {w.GetState(ids[1]).AngularVelocity.Y:0.00} C {w.GetState(ids[2]).AngularVelocity.Y:0.00} | L P {Spin(w, ids[0]):0.000} A {Spin(w, ids[1]):0.000} C {Spin(w, ids[2]):0.000} body {body:0.00}{(hit ? " HIT" : "")}"));
                }
            }
        }
    }

    private static float Yaw(Aigis.Physics.PhysicsWorld w, int id)
    {
        var fwd = Vector3.Transform(Vector3.UnitZ, w.GetState(id).Orientation);
        return MathF.Atan2(fwd.X, fwd.Z) * 180f / MathF.PI;
    }

    internal static float Spin(Aigis.Physics.PhysicsWorld w, int id)
    {
        var s = w.GetState(id);
        var local = Vector3.Transform(s.AngularVelocity, Quaternion.Conjugate(s.Orientation));
        return Vector3.Transform(local * w.GetLocalInertiaDiagonal(id), s.Orientation).Y;
    }

    internal static float YawAboutCom(Aigis.Physics.PhysicsWorld w, int id, Vector3 com)
    {
        var s = w.GetState(id);
        var r = s.Position - com;
        return Spin(w, id) + (w.GetMass(id) * Vector3.Cross(r, s.LinearVelocity).Y);
    }
}

[TestClass]
[TestCategory("Probe")]
public sealed class HipVariantProbe
{
    private static readonly Dictionary<string, FighterTuning> Variants = new()
    {
        ["base"] = FighterTuning.Default,
        ["soft"] = FighterTuning.Default with { SpineJointHz = 8.937f, ShoulderJointHz = 8.937f }, // 体の版 109 までの既定
        ["spine45"] = FighterTuning.Default with { ShoulderJointHz = 8.937f },
        ["sh45"] = FighterTuning.Default with { SpineJointHz = 8.937f },
        ["spine60sh60"] = FighterTuning.Default with { SpineJointHz = 60f, ShoulderJointHz = 60f },
        ["spine20"] = FighterTuning.Default with { SpineJointHz = 20f },
        ["neck20"] = FighterTuning.Default with { NeckJointHz = 20f },
        ["neckz1"] = FighterTuning.Default with { NeckDampingRatio = 1f },
        ["elbow45"] = FighterTuning.Default with { ElbowHingeHz = 45f },
        ["sh9"] = FighterTuning.Default with { ShoulderJointHz = 8.937f },
        ["master"] = FighterTuning.Default with { ElbowHingeHz = 45f, ShoulderJointHz = 8.937f, SpineJointHz = 8.937f, NeckDampingRatio = 0.7f },
        ["neckz0.85"] = FighterTuning.Default with { NeckDampingRatio = 0.85f },
        ["neck45"] = FighterTuning.Default with { NeckJointHz = 45f },
        ["spine15"] = FighterTuning.Default with { SpineJointHz = 15f },
        ["elbow60"] = FighterTuning.Default with { ElbowHingeHz = 60f },
        ["elbow90"] = FighterTuning.Default with { ElbowHingeHz = 90f },
    };

    private static readonly float[] Telegraphs = int.TryParse(Environment.GetEnvironmentVariable("HIPFINE"), out var fine) && fine > 0
        ? [.. Enumerable.Range(0, 10 * fine).Select(i => 0.03f + (0.015f * i / fine))]
        : [0.03f, 0.06f, 0.09f, 0.12f, 0.15f];

    private static readonly int[] Seeds =(Environment.GetEnvironmentVariable("HIPSEEDS") ?? "1").Split(',').Select(int.Parse).ToArray();

    [TestMethod]
    public void Sweep()
    {
        var names = (Environment.GetEnvironmentVariable("HIPVARIANTS") ?? "base").Split(',');
        foreach (var name in names)
        {
            foreach (var line in HipSweepRows(Variants[name]))
            {
                Console.WriteLine($"{name} {line}");
            }
        }
    }

    /// <summary>右ストレート 1 本（あごの間合い・溜め 5 通り）の間の、胴と腕の関節の 2 点の最大の開き [mm]。</summary>
    [TestMethod]
    public void Gaps()
    {
        var kinds = new[]
        {
            Aigis.Physics.HumanoidRagdoll.RagdollJoint.Spine, Aigis.Physics.HumanoidRagdoll.RagdollJoint.Thoracolumbar, Aigis.Physics.HumanoidRagdoll.RagdollJoint.Neck,
            Aigis.Physics.HumanoidRagdoll.RagdollJoint.RightShoulder, Aigis.Physics.HumanoidRagdoll.RagdollJoint.LeftShoulder, Aigis.Physics.HumanoidRagdoll.RagdollJoint.RightElbow,
            Aigis.Physics.HumanoidRagdoll.RagdollJoint.RightHip, Aigis.Physics.HumanoidRagdoll.RagdollJoint.LeftHip,
        };
        foreach (var name in (Environment.GetEnvironmentVariable("HIPVARIANTS") ?? "base").Split(','))
        {
            var before = new float[kinds.Length];
            var after = new float[kinds.Length];
            foreach (var telegraph in Telegraphs)
            {
                using var bout = new PunchLab.Bout(new(PunchLabPath.Standard, "still", "chin", 0f, false), 1, telegraph, Variants[name]);
                while (bout.PunchTime is null)
                {
                    bout.Step();
                }

                var f = bout.Game.Player;
                var hit = false;
                while (bout.PunchTime is { } t && t < 0.5f)
                {
                    bout.Step();
                    hit |= bout.Game.RecentHits.Any(h => h.Attacker == f);
                    for (var i = 0; i < kinds.Length; i++)
                    {
                        var gap = f.JointGap(kinds[i]) ?? 0f;
                        if (hit) { after[i] = MathF.Max(after[i], gap); } else { before[i] = MathF.Max(before[i], gap); }
                    }
                }
            }

            Console.WriteLine($"GAP {name}: " + string.Join("  ", kinds.Select((k, i) => string.Create(CultureInfo.InvariantCulture, $"{k} {before[i] * 1000f:0.0}/{after[i] * 1000f:0.0}"))));
        }
    }

    /// <summary>M1（構えて立つだけの体の外の力・ねじり、BodySanityTests と同じ測り方）と、肘の隙間（ElbowGapTests と同じ測り方）を変種ごとに。</summary>
    [TestMethod]
    public void M1AndElbow()
    {
        foreach (var name in (Environment.GetEnvironmentVariable("HIPVARIANTS") ?? "base").Split(','))
        {
            var tuning = Variants[name];
            using var world = new Aigis.Physics.PhysicsWorld();
            world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
            var f = Fighter.Spawn(world, tuning, "f", Vector3.Zero, 0f);
            var cmd = new FighterCommand(Vector3.Zero, Vector3.UnitZ, new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false),
                new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false));
            var (lift, torque, steps) = (0f, 0f, 0);
            for (var i = 0; i < 240 * 3; i++)
            {
                f.ApplyControl(cmd, 1f / 240f);
                world.Step(1f / 240f);
                if (i >= 240)
                {
                    lift += f.SupportLift;
                    torque += f.SupportTorqueWanted.Length();
                    steps++;
                }
            }

            var g = ElbowGapTests.MaxGap(tuning, 1);
            var blows = Telegraphs.Select(t => HipMomentumTests.RightStraight(tuning, t)).ToList();
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"PUNCH {name}: outside yaw on pelvis until the hit {blows.Average(b => b.OutsideOnRoot):0.000} N·m·s, above the pelvis {blows.Average(b => b.OutsideAboveRoot):0.0000}"));
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"M1 {name}: lift {lift / (steps / 240f) / (f.TotalMass * 9.81f):P1} torque {torque / steps:0.0} N·m | elbow gap before hit {g.BeforeHit * 1000f:0.0} mm, max {g.Max * 1000f:0.0} mm"));
        }
    }

    /// <summary>細い体（太さ 0.6）が構えて立つだけの胸の傾き・骨盤と胸と腹の回る速さ（UprightBalanceTests と同じ測り方）を、背骨・肩の固さごとに。</summary>
    [TestMethod]
    public void ThinStand()
    {
        foreach (var (spine, shoulder) in new[] { (8.937f, 8.937f), (8.937f, 45f), (20f, 45f), (30f, 45f), (45f, 8.937f), (45f, 45f), (60f, 60f) })
        {
            foreach (var muscle in ThinMuscles)
            {
                using var world = new Aigis.Physics.PhysicsWorld();
                world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
                var f = Fighter.Spawn(world, FighterTuning.Default with { Build = new BodyBuild(1f, 1f, 1f, muscle), SpineJointHz = spine, ShoulderJointHz = shoulder }, "f", Vector3.Zero, 0f);
                var cmd = new FighterCommand(Vector3.Zero, Vector3.UnitZ, new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false),
                    new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false));
                var (tilt, pelvis, chest, abdomen, n) = (0f, 0f, 0f, 0f, 0);
                for (var i = 0; i < 240 * 4; i++)
                {
                    f.ApplyControl(cmd, 1f / 240f);
                    world.Step(1f / 240f);
                    if (i >= 480)
                    {
                        var up = Vector3.Transform(Vector3.UnitY, world.GetState(f.Parts.Chest).Orientation);
                        tilt += MathF.Acos(Math.Clamp(up.Y, -1f, 1f)) * 180f / MathF.PI;
                        pelvis += world.GetState(f.Parts.Pelvis).AngularVelocity.LengthSquared();
                        chest += world.GetState(f.Parts.Chest).AngularVelocity.LengthSquared();
                        abdomen += world.GetState(f.Parts.Abdomen!.Value).AngularVelocity.LengthSquared();
                        n++;
                    }
                }

                Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"THIN spine {spine:0} shoulder {shoulder:0} muscle {muscle}: tilt {tilt / n:0.0} deg, spin pelvis {MathF.Sqrt(pelvis / n):0.00} abdomen {MathF.Sqrt(abdomen / n):0.00} chest {MathF.Sqrt(chest / n):0.00} rad/s, state {f.State}"));
            }
        }
    }

    private static readonly float[] ThinMuscles = [1f, 0.75f, 0.6f];

    /// <summary>SlideGripTests.AHandSlidesToANewPlace と同じ動き: 左手の拳と棒の軸の距離・左手の目標との距離を時刻ごとに。</summary>
    [TestMethod]
    public void SlideRegrip()
    {
        foreach (var name in (Environment.GetEnvironmentVariable("HIPVARIANTS") ?? "base").Split(','))
        {
            var tuning = Variants[name] with { SupportGripReach = 0.0845f };
            var step = 0;
            (Vector3 C, Vector3 A)? pin = null;
            BoxingGame? game = null;
            Vector3 On(float x)
            {
                var staff = game!.WeaponOf(game.Cpu)!;
                var s = game.World.GetState(staff.Body.BodyId);
                pin ??= (s.Position, Vector3.Transform(Vector3.UnitX, s.Orientation));
                return game.Cpu.Frame.WorldToLocal(pin.Value.C + (pin.Value.A * x));
            }

            var rightX = 0.5f * Weapon.StaffHandSpacing;
            game = new BoxingGame(tuning, seed: 1, corners: new BoxingCorners("slide",
                _ => new ScriptedProbe(s =>
                {
                    var g = Bots.FormSwordsman.GuardCommand(WeaponKind.Staff, s, Vector3.UnitZ, 1.007f, 0.5f);
                    if (step < 252) { return g; }
                    var left = g.Left with { TargetLocal = On(-rightX - 0.338f), Slide = step < 386 };
                    return g with { Left = left, Right = g.Right with { TargetLocal = On(rightX) } };
                }),
                _ => new StandGuard(), CpuWeapon: WeaponKind.Staff, CpuTwoHanded: true));
            using (game)
            {
                var line = new List<string>();
                for (; step < 620; step++)
                {
                    game.Step(default, 1f / 240f);
                    if (step >= 380 && step % 20 == 0)
                    {
                        var staff = game.WeaponOf(game.Cpu)!;
                        var s = game.World.GetState(staff.Body.BodyId);
                        var axis = Vector3.Transform(Vector3.UnitX, s.Orientation);
                        var fist = game.Cpu.GloveCenter(Hand.Left);
                        var x = Vector3.Dot(fist - s.Position, axis);
                        var d = Vector3.Distance(fist, s.Position + (axis * x));
                        var target = game.Cpu.Frame.LocalToWorld(On(-rightX - 0.338f));
                        line.Add(string.Create(CultureInfo.InvariantCulture, $"{step}:{d * 100f:0.0}/{Vector3.Distance(fist, target) * 100f:0.0}{(game.Cpu.GripX(Hand.Left) is null ? "" : "G")}"));
                    }
                }

                Console.WriteLine($"SLIDE {name}: step:axis-cm/target-cm " + string.Join(" ", line));
            }
        }
    }

    [TestMethod]
    public void ElbowSpeeds()
    {
        foreach (var scale in new[] { 0.7f, 0.75f, 0.8f, 0.85f, 0.9f, 1.3f, 1.35f, 1.4f, 1.45f, 1.5f })
        {
            var r = ElbowContactTests.Run(Bots.ElbowTechnique.Horizontal, durationScale: scale, distanceScale: ElbowContactTests.CloseIn);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"ELBOW x{scale}: zones {r.Zones} hits {r.Hits} speed {r.MaxSpeed:0.00} mass {r.MaxMass:0.00} J/kg {r.MaxSpecificEnergy:0.00} elbow {r.MaxElbowSpeed:0.00}"));
        }
    }

    [TestMethod]
    public void HeelFalls()
    {
        foreach (var name in (Environment.GetEnvironmentVariable("HIPVARIANTS") ?? "base").Split(','))
        {
            var runs = Enumerable.Range(10, 18).Select(s => HeelStompTests.Drill(heel: true, s, tuning: Variants[name])).ToList();
            Console.WriteLine($"HEEL {name}: falls " + string.Join(" ", runs.Select(r => r.AttackerFalls)) + " | peak " + string.Join(" ", runs.Select(r => r.PeakSpeed.ToString("0.0", CultureInfo.InvariantCulture))));
        }
    }

    [TestMethod]
    public void Rush()
    {
        foreach (var name in (Environment.GetEnvironmentVariable("HIPVARIANTS") ?? "base").Split(','))
        {
            foreach (var seed in new[] { 3, 4, 5 })
            {
                var w = StaminaRushTests.RushWindows(20f, tuning: Variants[name], seed: seed);
                Console.WriteLine($"RUSH {name} seed {seed}: " + string.Join(" ", w.Select(x => x.ToString("0.00", CultureInfo.InvariantCulture))));
            }
        }
    }

    [TestMethod]
    public void BladePlan()
    {
        foreach (var name in (Environment.GetEnvironmentVariable("HIPVARIANTS") ?? "base").Split(','))
        {
            foreach (var (kind, gap) in new[] { (WeaponKind.IronSword, 0.81f), (WeaponKind.SickleClaw, 0.88f) })
            {
                var line = new List<string>();
                var n = 0;
                var min = BladeCutPlanTests.Play(kind, gap, Variants[name], (t, d, lag) => { if (n++ % 8 == 0) { line.Add(string.Create(CultureInfo.InvariantCulture, $"{t:0.00}:{d:0.00}/{lag:0.00}")); } });
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"BLADE {name} {kind}: min {min:0.000} | {string.Join(" ", line)}"));
            }
        }
    }

    private sealed class ScriptedProbe(Func<FighterSense, FighterCommand> read) : IFighterControl
    {
        public FighterCommand Read(in FighterSense sense, float dt) => read(sense);
    }

    [TestMethod]
    public void FistSpikes()
    {
        foreach (var name in (Environment.GetEnvironmentVariable("HIPVARIANTS") ?? "base").Split(','))
        {
            foreach (var range in PunchPathTests.Ranges)
            {
                using var bout = new PunchLab.Bout(new(PunchLabPath.Standard, "still", "reach", range, false), 1, 0.13f, Variants[name]);
                while (bout.PunchTime is null)
                {
                    bout.Step();
                }

                var f = bout.Game.Player;
                var (peak, peakT, prev) = (0f, 0f, Vector3.Zero);
                var hitT = float.NaN;
                while (bout.PunchTime is { } t && t < 0.34f)
                {
                    bout.Step();
                    var fore = bout.Game.World.GetState(f.Parts.RightForearm);
                    var speed = fore.LinearVelocity.Length();
                    if (float.IsNaN(hitT) && bout.Game.RecentHits.Any(h => h.Attacker == f)) { hitT = t; }
                    if (speed > peak) { (peak, peakT) = (speed, t); }
                }

                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"SPIKE {name} r{range}: forearm peak {peak:0.00} m/s at {peakT:0.000} (hit {hitT:0.000})"));
            }
        }
    }

    [TestMethod]
    public void CrossPath()
    {
        foreach (var name in (Environment.GetEnvironmentVariable("HIPVARIANTS") ?? "base").Split(','))
        {
            foreach (var legacy in new[] { true, false })
            {
                var speeds = PunchPathTests.Ranges.Select(r => PunchPathTests.PeakFistSpeed(legacy, r, Variants[name])).ToArray();
                Console.WriteLine($"CROSS {name} legacy={legacy}: " + string.Join(" ", speeds.Select(s => s.ToString("0.00", CultureInfo.InvariantCulture))));
            }

            var line = new List<string>();
            PunchPathTests.PeakFistSpeed(false, 1.03f, Variants[name], (t, g) =>
            {
                var me = g.Player;
                var glove = me.GloveVelocity(Hand.Right);
                var fore = g.World.GetState(me.Parts.RightForearm);
                var worn = me.WieldedBody(Hand.Right) is { } b ? g.World.GetState(b).AngularVelocity.Length() : -1f;
                if (glove.Length() > 8f || line.Count < 3)
                {
                    line.Add(string.Create(CultureInfo.InvariantCulture, $"t{t:0.000} glove {glove.Length():0.0} fore v {fore.LinearVelocity.Length():0.0} w {fore.AngularVelocity.Length():0.0} wornW {worn:0.0} hits {g.RecentHits.Count}"));
                }
            });
            Console.WriteLine($"TRACE {name}: " + string.Join(" | ", line.Take(12)));
        }
    }

    /// <summary>FighterInjuryPhysicsTests.HitHead と同じ打ち方で、頭の胸に対する横の傾きの山と谷を変種ごとに。</summary>
    [TestMethod]
    public void HeadSnap()
    {
        foreach (var name in (Environment.GetEnvironmentVariable("HIPVARIANTS") ?? "base").Split(','))
        {
            var tuning = Variants[name];
            using var world = new Aigis.Physics.PhysicsWorld();
            world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
            var f = Fighter.Spawn(world, tuning, "f", Vector3.Zero, 0f);
            var cmd = new FighterCommand(Vector3.Zero, Vector3.UnitZ, new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false),
                new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false));
            for (var i = 0; i < 240 * 2.5f; i++)
            {
                f.ApplyControl(cmd, 1f / 240f);
                world.Step(1f / 240f);
            }

            var impulse = new Vector3(1f, 0f, 0f) * (1.007f * tuning.Masses.Head);
            world.ApplyLinearImpulse(f.Parts.Head, impulse);
            world.ApplyAngularImpulse(f.Parts.Head, Vector3.Cross(new Vector3(0f, 0.5f * tuning.HalfExtents.Head.Y, 0f), impulse));
            var line = new List<string>();
            float Tilt(int part)
            {
                var rel = Quaternion.Concatenate(world.GetState(f.Parts.Head).Orientation, Quaternion.Inverse(world.GetState(part).Orientation));
                var up = Vector3.Transform(Vector3.UnitY, rel);
                return MathF.Atan2(up.X, up.Y);
            }

            for (var i = 0; i < 240 * 1.2f; i++)
            {
                f.ApplyControl(cmd, 1f / 240f);
                world.Step(1f / 240f);
                if (i % 10 == 0)
                {
                    var chestUp = Vector3.Transform(Vector3.UnitY, world.GetState(f.Parts.Chest).Orientation);
                    line.Add(string.Create(CultureInfo.InvariantCulture, $"{Tilt(f.Parts.Chest):0.00}/{MathF.Atan2(chestUp.X, chestUp.Y):0.00}"));
                }
            }

            Console.WriteLine($"HEAD {name}: head-chest/chest-world every 42 ms: " + string.Join(" ", line));
        }
    }

    [TestMethod]
    public void ThinKnobs()
    {
        var d = FighterTuning.Default;
        var knobs = new (string Name, FighterTuning Tuning)[]
        {
            ("now", d),
            ("kd1.5", d with { UprightKd = d.UprightKd * 1.5f }),
            ("kd2", d with { UprightKd = d.UprightKd * 2f }),
            ("kp0.7", d with { UprightKp = d.UprightKp * 0.7f }),
            ("trunk0.5", d with { TrunkRotatorTorque = d.TrunkRotatorTorque * 0.5f }),
            ("accel0.5", d with { MaxUprightAccel = d.MaxUprightAccel * 0.5f }),
        };
        foreach (var (name, tuning) in knobs)
        {
            using var world = new Aigis.Physics.PhysicsWorld();
            world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
            var f = Fighter.Spawn(world, tuning with { Build = new BodyBuild(1f, 1f, 1f, 0.6f) }, "f", Vector3.Zero, 0f);
            var cmd = new FighterCommand(Vector3.Zero, Vector3.UnitZ, new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false),
                new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false));
            var (tilt, pelvis, n) = (0f, 0f, 0);
            for (var i = 0; i < 240 * 4; i++)
            {
                f.ApplyControl(cmd, 1f / 240f);
                world.Step(1f / 240f);
                if (i >= 480)
                {
                    var up = Vector3.Transform(Vector3.UnitY, world.GetState(f.Parts.Chest).Orientation);
                    tilt += MathF.Acos(Math.Clamp(up.Y, -1f, 1f)) * 180f / MathF.PI;
                    pelvis += world.GetState(f.Parts.Pelvis).AngularVelocity.LengthSquared();
                    n++;
                }
            }

            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"KNOB {name}: tilt {tilt / n:0.0} pelvis spin {MathF.Sqrt(pelvis / n):0.00}"));
        }
    }

    [TestMethod]
    public void ThinTrace()
    {
        using var world = new Aigis.Physics.PhysicsWorld();
        world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
        var f = Fighter.Spawn(world, FighterTuning.Default with { Build = new BodyBuild(1f, 1f, 1f, 0.6f) }, "f", Vector3.Zero, 0f);
        var cmd = new FighterCommand(Vector3.Zero, Vector3.UnitZ, new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false),
            new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false));
        Console.WriteLine($"inertia pelvis {world.GetLocalInertiaDiagonal(f.Parts.Pelvis)} abdomen {world.GetLocalInertiaDiagonal(f.Parts.Abdomen!.Value)} chest {world.GetLocalInertiaDiagonal(f.Parts.Chest)} masses {world.GetMass(f.Parts.Pelvis):0.00} {world.GetMass(f.Parts.Abdomen!.Value):0.00} {world.GetMass(f.Parts.Chest):0.00}");
        for (var i = 0; i < 240 * 3; i++)
        {
            f.ApplyControl(cmd, 1f / 240f);
            world.Step(1f / 240f);
            if (i is (>= 60 and < 140) or (>= 700))
            {
                var p = world.GetState(f.Parts.Pelvis).AngularVelocity;
                var a = world.GetState(f.Parts.Abdomen!.Value).AngularVelocity;
                var c = world.GetState(f.Parts.Chest).AngularVelocity;
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"TR {i} P ({p.X:0.00},{p.Y:0.00},{p.Z:0.00}) A ({a.X:0.00},{a.Y:0.00},{a.Z:0.00}) C ({c.X:0.00},{c.Y:0.00},{c.Z:0.00}) rootT {f.OutsideTorqueOnRoot.X * 240:0.0},{f.OutsideTorqueOnRoot.Y * 240:0.0},{f.OutsideTorqueOnRoot.Z * 240:0.0}"));
            }
        }
    }

    internal static IEnumerable<string> HipSweepRows(FighterTuning baseTuning)
    {
        foreach (var k in new[] { 0.4f, 0.7f, 1.0f, 1.3f, 1.6f })
        {
            var tuning = baseTuning with { PelvisRotatorTorque = baseTuning.PelvisRotatorTorque * k };
            var rows = new List<(float Pelvis, float Trunk, float Speed, float Mass, float Energy, float Given, float Body)>();
            foreach (var (telegraph, seed) in Telegraphs.SelectMany(t => Seeds.Select(s => (t, s))))
            {
                using var bout = new PunchLab.Bout(new(PunchLabPath.Standard, "still", "chin", 0f, false), seed, telegraph, tuning);
                while (bout.PunchTime is null)
                {
                    bout.Step();
                }

                var f = bout.Game.Player;
                var v = bout.Game.Cpu;
                var world = bout.Game.World;
                var pelvisMax = 0f;
                HitEvent? hit = null;
                var trunk = 0f;
                var body = 0f;
                var direction = Vector3.Zero;
                var before = Vector3.Zero;
                var after = Vector3.Zero;
                var since = 0;
                Vector3 Momentum() => v.AllParts.Aggregate(Vector3.Zero, (sum, id) => sum + (world.GetMass(id) * world.GetState(id).LinearVelocity));
                var previous = Momentum();
                while (bout.PunchTime is { } t && t < 0.5f && since < 12)
                {
                    bout.Step();
                    pelvisMax = MathF.Max(pelvisMax, MathF.Abs(world.GetState(f.Parts.Pelvis).AngularVelocity.Y));
                    if (hit is null)
                    {
                        foreach (var h in bout.Game.RecentHits.Where(h => h.Attacker == f && h.Hand == Hand.Right && !h.Kick && !h.Elbow))
                        {
                            hit = h;
                            trunk = new[] { f.Parts.Pelvis, f.Parts.Chest }.Sum(id => HipChainProbe.Spin(world, id));
                            body = new[] { f.Parts.Pelvis, f.Parts.Abdomen ?? f.Parts.Pelvis, f.Parts.Chest }.Distinct().Sum(id => HipChainProbe.Spin(world, id));
                            direction = Vector3.Normalize((v.HeadPosition - f.GloveCenter(Hand.Right)) with { Y = 0f });
                            before = previous;
                            break;
                        }
                    }
                    else
                    {
                        since++;
                        after = Momentum();
                    }

                    previous = Momentum();
                }

                if (hit is { } got)
                {
                    rows.Add((pelvisMax, trunk, got.Speed, got.ImpactMass, got.Energy, Vector3.Dot(after - before, direction), body));
                }
            }

            float Se(Func<(float Pelvis, float Trunk, float Speed, float Mass, float Energy, float Given, float Body), float> pick)
            {
                var mean = rows.Average(pick);
                return MathF.Sqrt(rows.Sum(r => (pick(r) - mean) * (pick(r) - mean)) / (rows.Count - 1) / rows.Count);
            }

            yield return string.Create(CultureInfo.InvariantCulture,
                $"HIP x{k:0.0}: n {rows.Count} pelvisMax {rows.Average(r => r.Pelvis):0.00} trunkL(P+C) {rows.Average(r => r.Trunk):0.00}±{Se(r => r.Trunk):0.00} trunkL(P+A+C) {rows.Average(r => r.Body):0.00}±{Se(r => r.Body):0.00} v {rows.Average(r => r.Speed):0.00} m {rows.Average(r => r.Mass):0.00} E {rows.Average(r => r.Energy):0.0} given {rows.Average(r => r.Given):0.00}±{Se(r => r.Given):0.00}");
        }
    }
}
