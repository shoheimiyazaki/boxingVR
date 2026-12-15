using System.Globalization;
using System.Numerics;
using Aigis.Physics;

namespace MiniRing.Tests;

/// <summary>
/// 調べ物（docs/plans/SWORD_LUNGE_PLAN.md）: 剣士の踏み込みに、脚のバネのステップ（<see cref="FighterCommand.Step"/>）のどの使い方が人の踏み込み
/// （フェンシングのランジ: 重心の最高速 1.9〜2.6 m/s・詰める距離 ≈ 脚の長さ 1.1 倍）に近いかを測る。指令の持ち方・先に前足を出す・腰を落とす。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class SwordLungeProbe
{
    private const float Dt = 1f / 240f;
    private static readonly bool Trace = Environment.GetEnvironmentVariable("LUNGE_TRACE") == "1";

    [TestMethod]
    [DataRow(0.1343f, 0f, 0f, 1f, 0f, 0f, 0f)]
    [DataRow(0.1343f, 0f, 0f, 1f, 0f, 0f, 7.5f)]
    [DataRow(0.1343f, 0f, 0f, 1f, 0f, 0f, 8.45f)]
    [DataRow(0.1343f, 0f, 0f, 0.6f, 0f, 0f, 0f)]
    [DataRow(0.1343f, 0f, 0f, -1f, 0f, 0f, 0f)]
    [DataRow(0.1343f, 0f, 0f, -0.6f, 0f, 0f, 0f)]
    public void Variant(float pulse, float preWalk, float crouch, float share, float brake, float spread, float spring)
    {
        using var world = NewWorld();
        var d = FighterTuning.Default.Footwork;
        var tuning = FighterTuning.Default with { Footwork = d with { StepBrakeAccel = brake > 0f ? brake : d.StepBrakeAccel, MaxSpread = spread > 0f ? spread : d.MaxSpread, StepSpringPerKg = spring > 0f ? spring : d.StepSpringPerKg } };
        var f = Fighter.Spawn(world, tuning, "f", Vector3.Zero, 0f);
        Run(world, f, Idle(f, 0f), 2.518f);
        
        var forward = f.Frame.Forward * MathF.Sign(share);
        var start = f.CenterOfMass;
        float peak = 0f, peakAt = 0f, along0 = float.NaN, leadLand = float.NaN;
        var leadSwung = false;
        var steps0 = f.Footwork.Steps;
        var minPelvis = f.PelvisPosition.Y;
        var pelvis0 = f.PelvisPosition.Y;
        float covered04 = float.NaN;
        for (var i = 0; i < (int)(1.5f / Dt); i++)
        {
            var t = i * Dt;
            var command = Idle(f, crouch);
            if (t < preWalk)
            {
                command = command with { MoveWorld = forward };
            }
            else if (t < preWalk + pulse)
            {
                if (float.IsNaN(along0))
                {
                    var rear = f.Footwork.Pose(Footwork.Rear).Ball;
                    var p = f.PelvisPosition;
                    var h = Vector3.Dot(new Vector3(p.X - rear.X, 0f, p.Z - rear.Y), forward);
                    along0 = h / MathF.Sqrt((h * h) + (p.Y * p.Y));
                }

                command = command with { Step = forward * MathF.Abs(share) };
            }

            f.ApplyControl(command, Dt);
            world.Step(Dt);
            var v = Vector3.Dot(f.CenterOfMassVelocity, forward);
            if (v > peak)
            {
                (peak, peakAt) = (v, t);
            }

            minPelvis = MathF.Min(minPelvis, f.PelvisPosition.Y);
            var swinging = f.Footwork.Swinging;
            leadSwung |= swinging == Footwork.Lead;
            if (leadSwung && swinging != Footwork.Lead && float.IsNaN(leadLand))
            {
                leadLand = t;
            }

            if (Trace)
            {
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  t {t:0.00} v {v:0.00} x {Vector3.Dot(f.CenterOfMass - start, forward):0.00} swing {swinging} spring {f.StepCharge:0.00} pelvisY {f.PelvisPosition.Y:0.00} acc {f.DiagLocomotionAccel:0.00} des {f.DiagLocomotionDesired:0.00} lead {Vector3.Dot(f.Footwork.Pose(0).Ball - f.PelvisPosition, forward):0.00} rear {Vector3.Dot(f.Footwork.Pose(1).Ball - f.PelvisPosition, forward):0.00} frac {f.Footwork.SwingFraction:0.00} coast {f.DiagCoast:0.00} land {(f.Footwork.Landing is {} l ? Vector2.Dot(l.Ball - new Vector2(f.PelvisPosition.X, f.PelvisPosition.Z), new Vector2(forward.X, forward.Z)) : float.NaN):0.00}"));
            }

            if (float.IsNaN(covered04) && t >= preWalk + 0.4f)
            {
                covered04 = Vector3.Dot(f.CenterOfMass - start, forward);
            }
        }

        var com = Vector3.Dot(f.CenterOfMass - start, forward);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"VARIANT spring={spring:0.0} spread={spread:0.0} brake={brake:0} share={share:0.00} pulse={pulse:0.00} pre={preWalk:0.00} crouch={crouch:0.00}: along0 {along0:0.00}, com {com:0.00} m (0.4 s after push {covered04:0.00}), peak {peak:0.00} m/s at {peakAt:0.00} s, lead lands {leadLand:0.00} s, steps {f.Footwork.Steps - steps0}, pelvis drop {(pelvis0 - minPelvis) * 100:0.0} cm, {f.State}"));
    }

    private static PhysicsWorld NewWorld()
    {
        var world = new PhysicsWorld();
        world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
        return world;
    }

    private static FighterCommand Idle(Fighter f, float crouch) => new(Vector3.Zero, f.Frame.Forward,
        new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false),
        new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false), HeadOffset: new Vector3(0f, -crouch, 0f));

    private static void Run(PhysicsWorld world, Fighter fighter, FighterCommand command, float seconds)
    {
        for (var i = 0; i < (int)MathF.Round(seconds / Dt); i++)
        {
            fighter.ApplyControl(command, Dt);
            world.Step(Dt);
        }
    }

    [TestMethod]
    public void FormStrikeTimes()
    {
        foreach (var weapon in new[] { MiniRing.Weapons.WeaponKind.Katana, MiniRing.Weapons.WeaponKind.Longsword, MiniRing.Weapons.WeaponKind.IronSword })
        {
            foreach (var t in MiniRing.Bots.FormSwordsman.Techniques(weapon, 0.6f))
            {
                var s = t.Motion.Strikes is { Count: > 0 } k ? string.Join(",", k.Select(x => (x / MiniRing.Motion.SwordStance.Rate).ToString("0.00", CultureInfo.InvariantCulture))) : "-";
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"FORM {weapon} {t.Name} range={t.Range:0.00} dur={t.Motion.Duration / MiniRing.Motion.SwordStance.Rate:0.00} strikes={s}"));
            }
        }
    }
}
