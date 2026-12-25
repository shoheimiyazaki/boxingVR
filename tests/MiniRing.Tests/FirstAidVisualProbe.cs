using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Aigis.Physics.Voxels;
using Aigis.Render;
using Aigis.Render.Voxels;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>
/// 診断用（休みの応急処置の見た目、2026-12-25）: 名簿の 2 人の試合の 1 ラウンド目の終わりに、青の右前腕の骨を曲げで折り、左腿の動脈を断つ。休みの包帯と添え木、次のラウンドで
/// 添え木の腕のまま戦う所までを、青の前から撮る。FIRSTAID_OUT に書き先の mp4（既定はワークツリーの外の F:/vgv-media/first-aid/first_aid.mp4）。
/// </summary>
[TestClass]
[TestCategory("Probe")]
[TestCategory("visual")]
public sealed class FirstAidVisualProbe
{
    [TestMethod]
    public void BandageAndSplint_Closeup()
    {
        const int Width = 960, Height = 540, Fps = 30;
        const float Dt = 1f / 240f;
        var output = Environment.GetEnvironmentVariable("FIRSTAID_OUT") ?? "F:/vgv-media/first-aid/first_aid.mp4";
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        var corners = CharacterBout.For(CharacterRoster.Get("marcus"), CharacterRoster.Get("ramon"), 3);
        using var game = new BoxingGame(seed: 3, corners: corners, rules: MatchRules.Tv with { RoundSeconds = 6f, Rounds = 2, IntroSeconds = 0f });
        using var renderer = new HeadlessRenderer(Width, Height);
        using var ffmpeg = Process.Start(new ProcessStartInfo("ffmpeg", $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {Width}x{Height} -r {Fps} -i - -c:v libx264 -pix_fmt yuv420p -crf 20 -preset fast \"{output}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
        })!;
        var f = game.Cpu;
        var hurt = false;
        var log = new List<string>();
        var voxels = new List<VoxelVolumeDraw>();
        var time = 0f;
        var smooth = f.ChestPosition;
        var forward = f.Frame.Forward;
        while (!game.MatchOver && time < 40f)
        {
            for (var i = 0; i < 8; i++)
            {
                game.Step(default, Dt);
                time += Dt;
                foreach (var aid in game.RecentFirstAid)
                {
                    log.Add($"{time:0.0} s  {(aid.Fighter == f ? "青" : "赤")} {aid.Part}: {(aid.Splinted ? "添え木" : "包帯")}");
                }
            }

            if (!hurt && game.RoundLeft < 1f)
            {
                hurt = true;
                var forearm = f.ForearmId(Hand.Right);
                var part = f.Voxels!.PartOf(forearm)!;
                game.BreakBone(f, f.Voxels.BreakBent(forearm, new VoxelBreak(0, part.Body.Grid.Dimensions.X / 2, part.DistalHigh, 2f))!, 1f);
                BleedWound.CutArtery(f, f.Parts.LeftThigh, 1f);
            }

            smooth = Vector3.Lerp(smooth, f.ChestPosition, 0.1f);
            forward = Vector3.Normalize(Vector3.Lerp(forward, f.Frame.Forward, 0.05f));
            var side = Vector3.Cross(forward, Vector3.UnitY);
            var target = smooth - new Vector3(0f, 0.25f, 0f);
            var eye = target + (forward * 0.55f) + (side * 1.45f) + new Vector3(0f, 0.2f, 0f); // 折れた右腕の側から（相手が手前に入らない）
            var (vp, displayEye) = game.Display.Camera(eye, target, Vector3.UnitY, 55f * MathF.PI / 180f, (float)Width / Height, 0.02f, 30f);
            BoxingRenderer.FillVoxels(game, voxels);
            var lines = new List<ScreenTextDraw>
            {
                new(game.InBreak ? $"休み（残り {game.BreakLeft:0} 秒）" : $"ラウンド {game.MatchRound}", new Vector2(20f, 28f), 20f, Vector4.One, TextAnchor.Left),
                new($"青: 出血 {f.BleedRate * 1e6f:0.0} ml/s  右腕の力 {(f.ArmSevered(Hand.Right) ? 0f : f.ArmStrength(Hand.Right)):P0}  添え木 {f.Splints}", new Vector2(20f, 56f), 20f, new Vector4(1f, 0.85f, 0.3f, 1f), TextAnchor.Left),
                new(string.Join("   ", log.TakeLast(3)), new Vector2(20f, 84f), 18f, Vector4.One, TextAnchor.Left),
                new(time.ToString("0.0", CultureInfo.InvariantCulture) + " s", new Vector2(20f, Height - 30f), 20f, Vector4.One, TextAnchor.Left),
            };
            var rgba = renderer.RenderPrimitiveScene(new Vector4(0.08f, 0.1f, 0.14f, 1f), vp, [], [], [.. lines], lighting: game.BuildLighting(), cameraPosition: displayEye, voxels: voxels);
            ffmpeg.StandardInput.BaseStream.Write(rgba);
        }

        ffmpeg.StandardInput.Close();
        ffmpeg.WaitForExit();
        Assert.AreEqual(0, ffmpeg.ExitCode);
        Console.WriteLine(string.Join("\n", log));
    }
}
