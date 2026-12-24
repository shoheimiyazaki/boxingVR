using System.Numerics;
using Aigis.Physics;

namespace MiniRing.Tests;

/// <summary>
/// 足が追いつかない勢い（docs/KENDO.md「場外へ流れて落ちる」、体の版 167）: 足を運んでいる最中に別の向きへ蹴り出しても、体は足を交互に前へ通して数歩で止まる。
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
                    stillMoving += speed > 0.6f ? 1 : 0;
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
}
