using System.Globalization;
using System.Numerics;
using Aigis.Physics;
using MiniRing.Arena;
using MiniRing.Bots;
using MiniRing.LowPoly;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 腕を部品に分けて、サーボを最大の力で回したときの開く速さを測る（胸は固定・重力なし）: 肘だけ（上腕を固定して前腕を曲げた所から伸ばす）、
/// 肩だけ（肘を伸ばしたまま上腕ごと前へ振る）。2 つの測りから肩から先だけで出せる拳の速さの理論値を出し、実際のパンチの値と比べる。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class ArmSegmentProbe
{
    private const float Dt = 1f / 240f;
    private static readonly float ElbowForShoulderTest = float.Parse(Environment.GetEnvironmentVariable("ARM_ELBOW") ?? "2", CultureInfo.InvariantCulture);

    private static (PhysicsWorld World, Fighter Fighter, int Shoulder, int Elbow, int Upper, int Fore) Build(FighterTuning tuning, bool kinematicChest)
    {
        var world = new PhysicsWorld(Vector3.Zero, 1f, conserveAngularMomentum: tuning.JointDrive, totalFriction: tuning.TotalFriction);
        var fighter = Fighter.Spawn(world, tuning, "rig", Vector3.Zero, 0f);
        var model = BoxerModel.Build(tuning.HalfExtents, tuning.ModelSubdivisions);
        fighter.Voxels = new BoxerBody(fighter, world, tuning, model, Outfit.RedCorner, BoxerVoxelOverrides.Shipped);
        fighter.RefreshVoxelMass();
        foreach (var hand in new[] { Hand.Left, Hand.Right })
        {
            var kind = HandWear.Glove.Kind();
            var mirrored = Weapon.MirroredOn(kind, hand);
            var glove = Weapon.CreateWorn(world, kind, BoxerAnatomy.RedGlove, fighter.GloveCenter(hand), Quaternion.Identity, mirrored);
            fighter.Wield(hand, glove.Body.BodyId, Weapon.GripOf(kind, mirrored), glove: true);
            fighter.SetStrikeReach(hand, glove.HandState is null ? null : glove.StrikeOffset);
        }

        if (kinematicChest)
        {
            world.MakeKinematic(fighter.Parts.Chest);
        }

        var (s, e, u, f) = fighter.ArmServos(Hand.Right);
        return (world, fighter, s, e, u, f);
    }

    [TestMethod]
    public void IsolatedJoints()
    {
        var tuning = FighterTuning.Default;
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"ARM servo limits: ShoulderMaxTorque={tuning.ShoulderMaxTorque * tuning.TorqueScale:F1} ElbowMaxTorque={tuning.ElbowMaxTorque * tuning.TorqueScale:F1} MaxSpeed={tuning.ArmMuscleSpeed:F1} rad/s Hz={tuning.ArmServoHz}"));

        // --- 肘だけ: 上腕を水平前方に固定し、前腕を曲げた所（目標 = 肘の曲げ 100°）から伸ばしきり（0°）へ ---
        {
            var (world, fighter, shoulder, elbow, upper, fore) = Build(tuning, true);
            var forward = fighter.Frame.Forward;
            var chest = world.GetState(fighter.Parts.Chest);
            // 肩のサーボを「上腕が前を向く」目標に固定（胸が動かないのでワールドで前向きの上腕の向きを胸に対して表す）
            var upperState = world.GetState(upper);
            world.SetTwistServoTarget(elbow, 100f * MathF.PI / 180f);
            for (var i = 0; i < 240; i++)
            {
                world.Step(Dt);
            }

            world.SetTwistServoTarget(elbow, 0f);
            var peakOmega = 0f;
            var peakGlove = 0f;
            var peakGloveRel = 0f;
            for (var i = 0; i < 120; i++)
            {
                world.Step(Dt);
                var u = world.GetState(upper);
                var f = world.GetState(fore);
                var omega = Vector3.Distance(f.AngularVelocity, u.AngularVelocity);
                var glove = fighter.GloveVelocity(Hand.Right);
                var gloveRel = glove - u.LinearVelocity;
                peakOmega = MathF.Max(peakOmega, omega);
                peakGlove = MathF.Max(peakGlove, glove.Length());
                peakGloveRel = MathF.Max(peakGloveRel, gloveRel.Length());
            }

            var (ul, ll) = fighter.ArmLengths(Hand.Right);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"ARM elbow-only: peak elbow angular speed {peakOmega:F1} rad/s, peak glove speed {peakGlove:F2} m/s (forearm length {ll:F3} m, upper {ul:F3} m; ω×L = {peakOmega * ll:F2} m/s) bend at end {world.GetTwistAngle(elbow) * 180f / MathF.PI:F0}°"));
            _ = forward; _ = chest; _ = upperState; _ = peakGloveRel;
            world.Dispose();
        }

        // --- 肩だけ: 肘を伸ばしたまま、肩を胸の X まわりに ±90°（前へ上げる側を選ぶ）---
        foreach (var sign in new[] { 1f, -1f })
        {
            var (world, fighter, shoulder, elbow, upper, fore) = Build(tuning, true);
            world.SetTwistServoTarget(elbow, ElbowForShoulderTest * MathF.PI / 180f);
            var chestQ = world.GetState(fighter.Parts.Chest).Orientation;
            for (var i = 0; i < 240; i++)
            {
                world.Step(Dt);
            }

            var rest = world.GetState(upper).Orientation;
            var rotation = Quaternion.CreateFromAxisAngle(Vector3.Transform(Vector3.UnitY, chestQ), sign * MathF.PI / 2f);
            world.SetAngularServoTarget(shoulder, Quaternion.Concatenate(Quaternion.Concatenate(rest, rotation), Quaternion.Conjugate(chestQ)));
            var start = fighter.GloveCenter(Hand.Right);
            var peakOmega = 0f;
            var peakGlove = 0f;
            var peakForward = 0f;
            var forward = fighter.Frame.Forward;
            for (var i = 0; i < 120; i++)
            {
                world.Step(Dt);
                var u = world.GetState(upper);
                peakOmega = MathF.Max(peakOmega, Vector3.Distance(u.AngularVelocity, Vector3.Zero));
                if (sign > 0f && i % 10 == 0)
                {
                    var rel = Quaternion.Concatenate(u.Orientation, Quaternion.Conjugate(chestQ));
                    var tgt = Quaternion.Concatenate(Quaternion.Concatenate(rest, rotation), Quaternion.Conjugate(chestQ));
                    var err = Quaternion.Concatenate(Quaternion.Conjugate(rel), tgt);
                    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"ARMDBG i={i} omega={u.AngularVelocity.Length():F2} err={2f * MathF.Acos(Math.Clamp(MathF.Abs(err.W), 0f, 1f)) * 57.3f:F1}deg glove={fighter.GloveCenter(Hand.Right)}"));
                }

                var gv = fighter.GloveVelocity(Hand.Right);
                peakGlove = MathF.Max(peakGlove, gv.Length());
                peakForward = MathF.Max(peakForward, Vector3.Dot(gv, forward));
            }

            var moved = Vector3.Distance(fighter.GloveCenter(Hand.Right), start);
            var (ul, ll) = fighter.ArmLengths(Hand.Right);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"ARM shoulder-only sign {sign:+0;-0}: peak shoulder angular speed {peakOmega:F1} rad/s, peak glove speed {peakGlove:F2} m/s (forward {peakForward:F2}), glove moved {moved:F2} m (arm {ul + ll:F3} m; ω×R = {peakOmega * (ul + ll):F2} m/s)"));
            world.Dispose();
        }
    }

    /// <summary>実際のパンチ（相手なし・空中）で、拳の速さが最大の瞬間の肩・肘の角速度と、肩に対する拳の速さを測る。</summary>
    [TestMethod]
    public void ActualPunchJoints()
    {
        var tuning = FighterTuning.Default;
        foreach (var load in new[] { 0.1343f, 0.3357f })
        {
            using var world = new PhysicsWorld(new Vector3(0f, -9.80665f, 0f), 1f, conserveAngularMomentum: tuning.JointDrive, totalFriction: tuning.TotalFriction);
            world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
            var fighter = Fighter.Spawn(world, tuning, "solo", Vector3.Zero, 0f);
            var model = BoxerModel.Build(tuning.HalfExtents, tuning.ModelSubdivisions);
            fighter.Voxels = new BoxerBody(fighter, world, tuning, model, Outfit.RedCorner, BoxerVoxelOverrides.Shipped);
            fighter.RefreshVoxelMass();
            foreach (var hand in new[] { Hand.Left, Hand.Right })
            {
                var kind = HandWear.Glove.Kind();
                var mirrored = Weapon.MirroredOn(kind, hand);
                var glove = Weapon.CreateWorn(world, kind, BoxerAnatomy.RedGlove, fighter.GloveCenter(hand), Quaternion.Identity, mirrored);
                fighter.Wield(hand, glove.Body.BodyId, Weapon.GripOf(kind, mirrored), glove: true);
                fighter.SetStrikeReach(hand, glove.HandState is null ? null : glove.StrikeOffset);
            }

            var (_, elbow, upper, fore) = fighter.ArmServos(Hand.Right);
            var forward = fighter.Frame.Forward;
            var aim = fighter.HeadPosition + (forward * (fighter.ArmReach * 1.3f));
            FighterSense Sense() => new(fighter.Frame, fighter.ArmReach, aim, aim, false, SelfHead: fighter.HeadPosition);
            var punch = new PunchLab.Puncher(PunchLabPath.Standard, load, AimGoal.Chin);
            void Step()
            {
                fighter.ApplyControl(punch.Command(Sense(), forward * punch.StepIn, Dt), Dt);
                world.Step(Dt);
            }

            for (var i = 0; i < (int)MathF.Round(2.518f / Dt); i++)
            {
                Step();
            }

            aim = fighter.HeadPosition + (forward * (fighter.ArmReach * 1.3f));
            punch.Start(Sense(), fighter.ShoulderPosition(Hand.Right));
            float peak = 0, wS = 0, wE = 0, rel = 0, relSh = 0, ext = 0, wSpeak = 0, wEpeak = 0, radius = 0, lever = 0;
            var outbound = punch.Action.Duration * PunchSpec.OutboundShare;
            while (punch.Elapsed < outbound)
            {
                var chest = world.GetState(fighter.Parts.Chest);
                var u = world.GetState(upper);
                var f = world.GetState(fore);
                var shoulderPos = fighter.ShoulderPosition(Hand.Right);
                var glove = fighter.GloveVelocity(Hand.Right);
                var gloveCenter = fighter.GloveCenter(Hand.Right);
                var shoulderVel = chest.LinearVelocity + Vector3.Cross(chest.AngularVelocity, shoulderPos - chest.Position);
                var ws = (u.AngularVelocity - chest.AngularVelocity).Length();
                var we = (f.AngularVelocity - u.AngularVelocity).Length();
                wSpeak = MathF.Max(wSpeak, ws);
                wEpeak = MathF.Max(wEpeak, we);
                if (punch.Elapsed >= 0f && glove.Length() > peak)
                {
                    peak = glove.Length();
                    wS = ws;
                    wE = we;
                    rel = (glove - shoulderVel).Length();
                    relSh = shoulderVel.Length();
                    ext = Vector3.Distance(gloveCenter, shoulderPos) / fighter.ArmReach;
                    radius = Vector3.Distance(gloveCenter, shoulderPos);
                    var elbowPos = f.Position + Vector3.Transform(fighter.ElbowOnForearmProbe(Hand.Right), f.Orientation);
                    lever = Vector3.Distance(gloveCenter, elbowPos);
                }

                Step();
            }

            var (ul, ll) = fighter.ArmLengths(Hand.Right);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"ARMPUNCH load={load:F4}: glove peak {peak:F2} m/s (ext {ext:F2}); at that moment shoulder ω {wS:F1} rad/s, elbow ω {wE:F1} rad/s; glove relative to shoulder {rel:F2} m/s, shoulder point speed {relSh:F2} m/s; joint ω peaks over the punch: shoulder {wSpeak:F1}, elbow {wEpeak:F1} rad/s; reach shoulder→glove {radius:F2} m, elbow→glove {lever:F2} m; ω×r sum = {(wS * radius) + (wE * lever):F2} m/s"));
            _ = elbow;
        }
    }
}
