using System.Numerics;
using System.Text;
using System.Text.Json;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>
/// 調査用（通常の実行から外す）: 多足の体が歩く様子を、棒人間の連続写真（tools/gait-spike/strip.py）と、脚ごとの宙・着地の図（文字）にする。
/// <c>dotnet test --filter "FullyQualifiedName~MultiLegTraceProbe"</c> → media_tmp/gait/&lt;名前&gt;.json。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class MultiLegTraceProbe
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    [DataRow(1, CpgGaitKind.Alternating, "hexa_alt")]
    [DataRow(1, CpgGaitKind.Wave, "hexa_wave")]
    [DataRow(2, CpgGaitKind.Alternating, "octo_alt")]
    [DataRow(2, CpgGaitKind.Wave, "octo_wave")]
    public void WalkTrace(int extra, CpgGaitKind kind, string name)
    {
        var tuning = FighterTuning.Default with { Cpg = new CpgGaitTuning { Kind = kind } };
        var galva = CharacterRoster.Get("galva");
        using var game = new BoxingGame(tuning, seed: 1, corners: BotCatalog.Corners("boxer") with
        {
            PlayerBody = galva.Build with { ExtraLegPairs = extra }, PlayerWear = galva.Wear, PlayerLook = galva.Look, PlayerFaceSpec = galva.Face,
            Ring = RingLayout.Boxing with { StartGap = 4f, FromCorners = false }, ExternalBlue = true, Referee = false,
        });
        var f = game.Player;
        var bodies = new List<int> { f.Parts.Pelvis };
        bodies.AddRange(f.AllParts.Where(id => id != f.Parts.Pelvis));
        var frames = new List<float[]>();
        var chart = Enumerable.Range(0, f.Cpg!.Count).Select(_ => new StringBuilder()).ToArray();
        var contact = Enumerable.Range(0, f.Cpg.Count).Select(_ => new StringBuilder()).ToArray();
        var toes = Enumerable.Range(0, f.Cpg.Count).Select(l => f.LegToeBody(l)).ToArray();
        for (var i = 0; i < 240 * 7; i++)
        {
            // 3 秒歩いて 1.5 秒止まり、また歩く（止まる・歩き出す形を見る）。
            var walking = i < 240 * 3 || i >= (int)(240 * 4.5f);
            game.Step(new BoxingInput(Guard(f) with { MoveWorld = walking ? Vector3.UnitZ : Vector3.Zero }, Blue: Guard(game.Cpu) with { FaceDirection = -Vector3.UnitZ }), Dt);
            if (i % 8 == 0)
            {
                var frame = new float[1 + (bodies.Count * 7)];
                frame[0] = i * Dt;
                for (var b = 0; b < bodies.Count; b++)
                {
                    var s = game.World.GetState(bodies[b]);
                    var o = 1 + (b * 7);
                    (frame[o], frame[o + 1], frame[o + 2]) = (s.Position.X, s.Position.Y - BoxingGame.RingSurfaceHeight, s.Position.Z);
                    (frame[o + 3], frame[o + 4], frame[o + 5], frame[o + 6]) = (s.Orientation.X, s.Orientation.Y, s.Orientation.Z, s.Orientation.W);
                }

                frames.Add(frame);
            }

            if (i % 12 == 0)
            {
                for (var l = 0; l < f.Cpg.Count; l++)
                {
                    chart[l].Append(f.Cpg.IsSwinging(l) ? '^' : '_');
                    var tip = game.World.GetState(toes[l]).Position.Y - BoxingGame.RingSurfaceHeight;
                    contact[l].Append(tip < 0.05f ? '_' : '^');
                }
            }
        }

        Console.WriteLine($"{name}: distance z={f.PelvisPosition.Z:0.00} steps={f.Cpg.Steps}");
        Console.WriteLine("leg  planned (^ = swing)");
        for (var l = 0; l < chart.Length; l++)
        {
            Console.WriteLine($"{l,2}   {chart[l]}");
        }

        Console.WriteLine("leg  actual toe height (^ = off the floor)");
        for (var l = 0; l < contact.Length; l++)
        {
            Console.WriteLine($"{l,2}   {contact[l]}");
        }

        var doc = new
        {
            title = name,
            bodies = bodies.Select(id => new
            {
                name = (f.OnPlusXSide(id) ? "r_" : "l_") + f.KindOf(id),
                half = new[] { f.HalfExtentsOf(id).X, f.HalfExtentsOf(id).Y, f.HalfExtentsOf(id).Z },
            }).ToArray(),
            frames = frames.Select(fr => fr.Select(v => MathF.Round(v, 4)).ToArray()).ToArray(),
        };
        var directory = Path.Combine(RepositoryRoot(), "media_tmp", "gait");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, name + ".json"), JsonSerializer.Serialize(doc));
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CLAUDE.md")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("リポジトリの根（CLAUDE.md）が見つかりません。");
    }

    private static FighterCommand Guard(Fighter f) => new(Vector3.Zero, Vector3.UnitZ,
        new HandCommand(AiControl.Guard(Hand.Left, f.ArmReach), false),
        new HandCommand(AiControl.Guard(Hand.Right, f.ArmReach), false));
}
