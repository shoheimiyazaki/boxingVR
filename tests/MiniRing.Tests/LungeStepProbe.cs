using System.Globalization;
using System.Numerics;
using Aigis.Physics;

namespace MiniRing.Tests;

/// <summary>
/// 調べ物（LAB_BOXER_MOVES_PLAN §8）: 本体のステップ（脚のバネ、<see cref="FighterCommand.Step"/>）を、ラボの飛び込み（lab/lunge-step、
/// docs/notes/2026-12-08-lunge-step.md §3）と同じ物差しで測る: 詰めた距離・頼んでから前の足が着くまで・重心の速さの最大・止まった構えの前後と左右・
/// 捕捉の一歩（前の足と後ろの足の 2 歩より多い歩）・止まるまで。続けて 5 回飛び込んだときの構えの開き。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class LungeStepProbe
{
    private const float Dt = 1f / 240f;
    private const float Pulse = 0.1343f; // IntentControl.StepPulseSeconds

    [TestMethod]
    [DataRow(false, 0f)]
    [DataRow(true, 0f)]
    [DataRow(true, 0.3f)]
    [DataRow(true, 0.5f)]
    public void OneLunge(bool step, float holdMove)
    {
        using var world = NewWorld();
        var f = Fighter.Spawn(world, FighterTuning.Default, "f", Vector3.Zero, 0f);
        Run(world, f, Idle(f), 2.518f);
        var r = Lunge(world, f, step, holdMove, 1.5f);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"LUNGE step={step} hold={holdMove:0.0}s: {r}"));
    }

    [TestMethod]
    [DataRow(0f)]
    [DataRow(0.3f)]
    public void FiveLunges(float holdMove)
    {
        using var world = NewWorld();
        var f = Fighter.Spawn(world, FighterTuning.Default, "f", Vector3.Zero, 0f);
        Run(world, f, Idle(f), 2.518f);
        for (var n = 0; n < 5; n++)
        {
            var r = Lunge(world, f, true, holdMove, 1.5f);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"SET hold={holdMove:0.0}s #{n + 1}: {r}"));
        }
    }

    private readonly record struct Result(float Com, float LeadLand, float RearLand, float Settle, float PeakSpeed, int Steps, float Depth0, float Depth, float Width, float Pelvis, string State)
    {
        public override string ToString() => string.Create(CultureInfo.InvariantCulture,
            $"com {Com:0.000} m, lead lands {LeadLand:0.00} s, rear lands {RearLand:0.00} s, settled {Settle:0.00} s, peak com {PeakSpeed:0.00} m/s, steps {Steps}, stance depth {Depth0:0.00}->{Depth:0.00} m width {Width:0.00} m, pelvis drop {Pelvis * 100:0.0} cm, {State}");
    }

    private static Result Lunge(PhysicsWorld world, Fighter f, bool step, float holdMove, float seconds)
    {
        var forward = f.Frame.Forward;
        var start = f.CenterOfMass;
        var pelvisY = f.PelvisPosition.Y;
        var steps0 = f.Footwork.Steps;
        var depth0 = Depth(f, forward);
        float leadLand = float.NaN, rearLand = float.NaN, settle = float.NaN, peak = 0f, minPelvis = pelvisY;
        var leadSwung = false;
        var rearSwung = false;
        var lastMove = 0f;
        for (var i = 0; i < (int)(seconds / Dt); i++)
        {
            var t = i * Dt;
            var command = Idle(f);
            if (step && t < Pulse)
            {
                command = command with { Step = forward };
            }

            if (t < holdMove)
            {
                command = command with { MoveWorld = forward };
            }

            f.ApplyControl(command, Dt);
            world.Step(Dt);
            var v = f.CenterOfMassVelocity;
            var along = Vector3.Dot(v, forward);
            peak = MathF.Max(peak, along);
            minPelvis = MathF.Min(minPelvis, f.PelvisPosition.Y);
            var swinging = f.Footwork.Swinging;
            leadSwung |= swinging == Footwork.Lead;
            rearSwung |= swinging == Footwork.Rear;
            if (leadSwung && swinging != Footwork.Lead && float.IsNaN(leadLand))
            {
                leadLand = t;
            }

            if (rearSwung && swinging != Footwork.Rear && float.IsNaN(rearLand))
            {
                rearLand = t;
            }

            if (new Vector2(v.X, v.Z).Length() > 0.05f || swinging >= 0)
            {
                lastMove = t;
            }
        }

        settle = lastMove;
        var end = f.CenterOfMass;
        var (depth, width) = (Depth(f, forward), Width(f, forward));
        return new Result(Vector3.Dot(end - start, forward), leadLand, rearLand, settle, peak, f.Footwork.Steps - steps0, depth0, depth, width, pelvisY - minPelvis, f.State.ToString());
    }

    private static float Depth(Fighter f, Vector3 forward)
    {
        var d = f.Footwork.Pose(Footwork.Lead).Ball - f.Footwork.Pose(Footwork.Rear).Ball;
        return Vector3.Dot(d, forward);
    }

    private static float Width(Fighter f, Vector3 forward)
    {
        var d = f.Footwork.Pose(Footwork.Lead).Ball - f.Footwork.Pose(Footwork.Rear).Ball;
        return MathF.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.UnitY, forward)));
    }

    private static PhysicsWorld NewWorld()
    {
        var world = new PhysicsWorld();
        world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(14.08f, 1.408f, 14.08f));
        return world;
    }

    private static FighterCommand Idle(Fighter f) => new(Vector3.Zero, f.Frame.Forward,
        new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false),
        new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false));

    private static void Run(PhysicsWorld world, Fighter fighter, FighterCommand command, float seconds)
    {
        for (var i = 0; i < (int)MathF.Round(seconds / Dt); i++)
        {
            fighter.ApplyControl(command, Dt);
            world.Step(Dt);
        }
    }
}
