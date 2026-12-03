using System.Numerics;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>調査用: 立っている多足（と四足）の、脚ごとの股の高さ・足の高さ・届き具合。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class MultiLegStandProbe
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    [DataRow(1, 0.65f)]
    [DataRow(2, 0.65f)]
    public void LegHeights(int extra, float middleKnee)
    {
        var galva = CharacterRoster.Get("galva");
        Console.WriteLine($"--- middle knee forward {middleKnee}");
        using var game = new BoxingGame(FighterTuning.Default with { Cpg = new CpgGaitTuning { KneeForward = middleKnee } }, seed: 1, corners: BotCatalog.Corners("boxer") with
        {
            PlayerBody = galva.Build with { ExtraLegPairs = extra }, PlayerWear = galva.Wear, PlayerLook = galva.Look, PlayerFaceSpec = galva.Face,
            Ring = RingLayout.Boxing with { StartGap = 3f, FromCorners = false }, ExternalBlue = true, Referee = false,
        });
        var f = game.Player;
        for (var i = 0; i < 240 * 3; i++)
        {
            game.Step(new BoxingInput(Guard(f), Blue: Guard(game.Cpu) with { FaceDirection = -Vector3.UnitZ }), Dt);
        }

        var ground = BoxingGame.RingSurfaceHeight;
        var pelvis = game.World.GetState(f.Parts.Pelvis);
        var euler = f.Frame.WorldToLocal(pelvis.Position);
        Console.WriteLine($"extra={extra} pelvisY={pelvis.Position.Y - ground:0.000} pitch={MathF.Asin(Vector3.Transform(Vector3.UnitZ, pelvis.Orientation).Y):0.000} ({euler})");
        var count = 4 + (2 * extra);
        for (var l = 0; l < count; l++)
        {
            var toe = game.World.GetState(f.LegToeBody(l)).Position;
            var local = Vector3.Transform(toe - pelvis.Position, Quaternion.Conjugate(pelvis.Orientation));
            if (f.Cpg is { } cpg && l < cpg.Count)
            {
                var d = f.LegDiagnostics(l);
                Console.WriteLine($"leg {l}: hipY={d.HipY - ground:0.000} toeCenterY={toe.Y - ground:0.000} toeLocal=({local.X:0.00},{local.Z:0.00}) reach={d.Reach:0.00} swing={d.Swinging} heelY={d.HeelY - ground:0.000} err=({d.Error.X:0.000},{d.Error.Y:0.000},{d.Error.Z:0.000}) ankle={d.AnkleAngle:0.00} driveY={d.Drive:0.0}");
            }
            else
            {
                Console.WriteLine($"leg {l}: toeCenterY={toe.Y - ground:0.000} toeLocal=({local.X:0.00},{local.Z:0.00})");
            }
        }
    }

    private static FighterCommand Guard(Fighter f) => new(Vector3.Zero, Vector3.UnitZ,
        new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false),
        new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false));
}
