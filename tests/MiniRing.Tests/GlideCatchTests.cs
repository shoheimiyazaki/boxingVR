using System.Numerics;
using Aigis.Physics;

namespace MiniRing.Tests;

/// <summary>
/// 足が追いつかない勢い（docs/KENDO.md「場外へ流れて落ちる」、体の版 168）: 足を運んでいる最中に別の向きへ蹴り出しても、体は足を交互に前へ通して数歩で止まる。
/// 前は、着いた足がその場で踏み直され続けて受け止める足が無く、床の端まで流れた。
/// </summary>
[TestClass]
[TestCategory("L3b")]
[TestCategory("slow")]
public sealed class GlideCatchTests
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    public void ABodyKickedOffWhileItsFeetAreMoving_StopsWithinAFewSteps()
    {
        var worst = 0f;
        var stillMoving = 0;
        foreach (var walk in (float[])[0f, 90f, 180f, 270f])
        {
            foreach (var kick in (float[])[135f, 180f, 225f])
            {
                for (var phase = 0; phase < 4; phase++)
                {
                    var (drift, speed) = Drift(walk, kick, 0.6f + (phase * 0.07f));
                    Console.WriteLine($"walk {walk:0} kick {kick:0} phase {phase}: drift {drift:0.00} m, speed left {speed:0.00} m/s");
                    worst = MathF.Max(worst, drift);
                    stillMoving += speed > 0.25f ? 1 : 0;
                }
            }
        }

        Console.WriteLine($"worst drift {worst:0.00} m, still moving {stillMoving} of 48");
        Assert.AreEqual(0, stillMoving, "two seconds after the last kick the feet have caught the body");
    }

    /// <summary>歩いている最中に蹴り出し、すぐにもう一度蹴る。蹴り終えてから 2 秒の間に進んだ距離と、残った水平の速さ。</summary>
    private static (float Drift, float Speed) Drift(float walkDegrees, float kickDegrees, float walkSeconds)
    {
        using var world = new PhysicsWorld();
        world.AddStaticBox(new Vector3(0f, -1.408f, 0f), new Vector3(28f, 1.408f, 28f));
        var f = Fighter.Spawn(world, FighterTuning.Default, "f", Vector3.Zero, 0f);
        Vector3 Way(float degrees) => Vector3.Transform(Vector3.UnitZ, Quaternion.CreateFromAxisAngle(Vector3.UnitY, degrees * MathF.PI / 180f));
        void Run(FighterCommand c, float seconds)
        {
            for (var i = 0; i < (int)(seconds / Dt); i++)
            {
                f.ApplyControl(c, Dt);
                world.Step(Dt);
            }
        }

        var idle = new FighterCommand(Vector3.Zero, Vector3.UnitZ, new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false), new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false));
        Run(idle, 1.2f);
        Run(idle with { MoveWorld = Way(walkDegrees) }, walkSeconds);
        Run(idle with { MoveWorld = Way(kickDegrees), Step = Way(kickDegrees) }, 0.2f);
        var start = f.PelvisPosition;
        Run(idle, 2f);
        Assert.AreEqual(FighterState.Standing, f.State, "it stays on its feet");
        return (((f.PelvisPosition - start) with { Y = 0f }).Length(), (f.CenterOfMassVelocity with { Y = 0f }).Length());
    }

    /// <summary>
    /// 足の運びだけを見る: 体が惰性で一定の速さで流れ続けている（受け止めるまで止まらない）とき、向き・速さによらず、数歩のうちに足が体より前に着く。
    /// 遅い惰性（0.3 m/s）では、足が構えの位置（体の少し後ろ）へ戻るだけで受け止めに出ず、11 秒で 2.5 m 流れた試合があった。
    /// </summary>
    [TestMethod]
    public void AFootLandsAheadOfACoastingBody_AtAnySpeedAndDirection()
    {
        const float Leg = 0.97f;
        var tuning = FighterTuning.Default.Footwork;
        var late = new List<string>();
        foreach (var speed in (float[])[0.15f, 0.28f, 0.6f, 1.2f, 2f])
        {
            for (var degrees = 0; degrees < 360; degrees += 30)
            {
                var way = new Vector2(MathF.Sin(degrees * MathF.PI / 180f), MathF.Cos(degrees * MathF.PI / 180f));
                var feet = new Footwork(tuning);
                var body = Vector2.Zero;
                FootworkInput Input(Vector2 coast) => new(0f, body, coast, 3.813f, Vector2.Zero, 0f, 0f, Leg, Coast: coast);
                var stance = new Vector2(0.5f * tuning.StanceWidth * Leg, 0.5f * tuning.StanceLength * Leg);
                feet.Reset(stance, tuning.LeadYawDegrees * MathF.PI / 180f, -stance, tuning.RearYawDegrees * MathF.PI / 180f);
                var (caught, time, steps) = (-1f, 0f, feet.Steps);
                var swung = new bool[2];
                for (; time < 2f && caught < 0f; time += Dt)
                {
                    body += way * speed * Dt;
                    feet.Update(Input(way * speed), Dt);
                    for (var foot = 0; foot < 2; foot++)
                    {
                        var pose = feet.Pose(foot);
                        swung[foot] |= pose.Swinging;
                        if (swung[foot] && !pose.Swinging && Vector2.Dot(new Vector2(pose.Ball.X, pose.Ball.Z) - body, way) > 0f)
                        {
                            caught = time;
                        }
                    }
                }

                Console.WriteLine($"coast {speed:0.00} m/s to {degrees}: caught at {caught:0.00} s after {feet.Steps - steps} steps");
                if (caught < 0f)
                {
                    late.Add($"{speed:0.00} m/s {degrees}°");
                }
            }
        }

        Assert.IsEmpty(late, "足が体の前に着かず流れ続ける: " + string.Join(", ", late));
    }
}
