using System.Numerics;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>
/// 調査用: 外のホバーの重力の打ち消し（<see cref="FighterTuning.HoverGravityShare"/>）を 1 → 0 へ段階的に下げたとき、体ごと
/// （二足・四足・六足・八足）に、立つ・歩く・押されるがどこまで保つか。docs/plans/GAIT_SPIKE.md §10。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class HoverRemovalProbe
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    [DataRow("biped")]
    [DataRow("quad")]
    [DataRow("hexa")]
    [DataRow("octo")]
    public void Sweep(string body)
    {
        Console.WriteLine($"=== {body}");
        foreach (var legTarget in new[] { 0f, 1f })
        {
            foreach (var share in new[] { 1f, 0.75f, 0.5f, 0.25f, 0f })
            {
                Console.WriteLine(Run(body, share, legTarget));
            }
        }
    }

    [TestMethod]
    [DataRow("quad")]
    [DataRow("hexa")]
    public void WhyLegTargetIsIgnored(string body)
    {
        using var game = Create(body, FighterTuning.Default with { HoverGravityShare = 0f, HoverLegHeightTarget = 1f });
        var f = game.Player;
        for (var i = 0; i < 240 * 3; i++)
        {
            Step(game, Guard(f));
        }

        var ground = BoxingGame.RingSurfaceHeight;
        Console.WriteLine($"{body}: pelvisY={f.PelvisPosition.Y - ground:0.000} hoverTarget={f.HoverHeight:0.000} tuningLegT={game.Tuning.HoverLegHeightTarget} share={game.Tuning.HoverGravityShare}");
        for (var l = 0; l < f.CpgLegCount || l < 4; l++)
        {
            var d = f.LegDiagnostics(l);
            Console.WriteLine($"leg {l}: hipY={d.HipY - ground:0.000} reach={d.Reach:0.00} ankle={d.AnkleAngle:0.00}");
        }
    }

    private static string Run(string body, float share, float legTarget)
    {
        using var game = Create(body, FighterTuning.Default with { HoverGravityShare = share, HoverLegHeightTarget = legTarget });
        var f = game.Player;
        for (var i = 0; i < 240 * 2; i++)
        {
            Step(game, Guard(f));
        }

        var ground = BoxingGame.RingSurfaceHeight;
        var weightImpulse = f.TotalMass * 9.81f * Dt;
        var standY = f.PelvisPosition.Y - ground;
        var standMin = float.PositiveInfinity;
        var standLift = 0f;
        for (var i = 0; i < 240 * 2; i++)
        {
            Step(game, Guard(f));
            standMin = MathF.Min(standMin, f.PelvisPosition.Y - ground);
            standLift += f.SupportLift / weightImpulse;
        }

        var standEnd = f.PelvisPosition.Y - ground;
        var standState = f.State;
        var start = f.PelvisPosition;
        var minY = float.PositiveInfinity;
        var walkLift = 0f;
        for (var i = 0; i < 240 * 3; i++)
        {
            Step(game, Guard(f) with { MoveWorld = Vector3.UnitZ });
            minY = MathF.Min(minY, f.PelvisPosition.Y - ground);
            walkLift += f.SupportLift / weightImpulse;
        }

        var moved = Vector3.Dot(f.PelvisPosition - start, Vector3.UnitZ);
        var walkState = f.State;
        return $"share={share:0.00} legT={legTarget:0} stand y={standY:0.000}->{standEnd:0.000} min={standMin:0.000} ext={standLift / 480f:0.00}W {standState} | walk moved={moved:0.00} m minY={minY:0.000} ext={walkLift / 720f:0.00}W {walkState} | gap={MaxJointGap(game):0.000}";
    }

    private static float MaxJointGap(BoxingGame game)
    {
        var worst = 0f;
        foreach (var joint in game.World.JointStates().Where(j => j.Type is Aigis.Physics.JointType.Hinge or Aigis.Physics.JointType.BallSocket))
        {
            var anchors = game.World.GetJointAnchors(joint.Id)!.Value;
            worst = MathF.Max(worst, Vector3.Distance(anchors.AnchorA, anchors.AnchorB));
        }

        return worst;
    }

    private static BoxingGame Create(string body, FighterTuning tuning)
    {
        var corners = BotCatalog.Corners("boxer") with
        {
            Ring = RingLayout.Boxing with { StartGap = 3f, FromCorners = false }, ExternalBlue = true, Referee = false,
        };
        if (body != "biped")
        {
            var c = CharacterRoster.Get("galva");
            var extra = body switch { "hexa" => 1, "octo" => 2, _ => 0 };
            corners = corners with { PlayerBody = c.Build with { ExtraLegPairs = extra }, PlayerWear = c.Wear, PlayerLook = c.Look, PlayerFaceSpec = c.Face };
        }

        return new BoxingGame(tuning, seed: 1, corners: corners);
    }

    private static FighterCommand Guard(Fighter f) => new(Vector3.Zero, Vector3.UnitZ,
        new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false),
        new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false));

    private static void Step(BoxingGame game, FighterCommand command)
    {
        game.Step(new BoxingInput(command, Blue: Guard(game.Cpu) with { FaceDirection = -Vector3.UnitZ }), Dt);
    }
}
