using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Aigis.Render;
using Aigis.Render.Voxels;
using MiniRing.Characters;

#pragma warning disable CA1861 // 調査用: 条件の並びを読みやすくその場に書く

namespace MiniRing.Tests;

/// <summary>
/// 診断用（ボディ打ちの効きの見た目、2026-12-25）: 名簿の拳の試合から「意識ははっきりしているのに、腹が効いて倒れた」場面を探し、その前後を横から撮る。
/// 同じ種なら同じ試合なので、1 回目は探すだけ、2 回目に撮る。BODY_OUT に書き先のフォルダ（既定はワークツリーの外の F:/vgv-media/body-blow）。
/// </summary>
[TestClass]
[TestCategory("Probe")]
[TestCategory("visual")]
public sealed class BodyBlowVisualProbe
{
    private const float Dt = 1f / 240f;

    private static readonly (string Red, string Blue, int Seed)[] Pairs =
        [("marcus", "ramon", 601), ("yoandry", "dmitri", 605), ("marcus", "dmitri", 606), ("ramon", "joao", 602), ("dmitri", "gaston", 603), ("yoandry", "marcus", 604),
         ("joao", "albert", 607), ("vikram", "ramon", 608), ("gaston", "yoandry", 609), ("albert", "vikram", 610), ("joao", "marcus", 611), ("ramon", "gaston", 612)];

    private static BoxingGame Bout((string Red, string Blue, int Seed) pair)
        => new(seed: pair.Seed, corners: CharacterBout.For(CharacterRoster.Get(pair.Red), CharacterRoster.Get(pair.Blue), pair.Seed), rules: new MatchRules(50.35f, 2, 16.78f));

    private static float Clear(Fighter f) => f.Tone / MathF.Max(1e-3f, f.CoreTone);

    [TestMethod]
    public void BodyKnockdowns()
    {
        var found = new ConcurrentBag<((string, string, int) Pair, int Step, bool Cpu, float Core, float Clear)>();
        Parallel.ForEach(Pairs, new ParallelOptions { MaxDegreeOfParallelism = 6 }, pair =>
        {
            using var game = Bout(pair);
            var clear = new[] { 1f, 1f };
            var up = new[] { true, true };
            for (var step = 0; step < (int)(118f / Dt) && !game.MatchOver; step++)
            {
                game.Step(default, Dt);
                for (var c = 0; c < 2; c++)
                {
                    var f = c == 0 ? game.Player : game.Cpu;
                    var standing = f.State == FighterState.Standing;
                    if (up[c] && !standing && 1f - f.CoreTone > 2f * (1f - clear[c]))
                    {
                        found.Add((pair, step, c == 1, f.Core, clear[c]));
                    }

                    clear[c] = Clear(f); // 倒れる前の歩の値（倒れた体は張りの式が変わる）
                    up[c] = standing;
                }
            }
        });
        foreach (var x in found.OrderBy(x => x.Core))
        {
            Console.WriteLine(FormattableString.Invariant($"{x.Pair} {(x.Cpu ? "blue" : "red")} down at {x.Step * Dt:0.0} s, core {x.Core:0.00}, conscious share {x.Clear:0.00}"));
        }

        var folder = Environment.GetEnvironmentVariable("BODY_OUT") ?? "F:/vgv-media/body-blow";
        Directory.CreateDirectory(folder);
        var n = 0;
        foreach (var x in found.OrderBy(x => x.Core).Take(2))
        {
            Film(x.Pair, x.Step, x.Cpu, Path.Combine(folder, $"body_down_{++n}.mp4"));
        }

        Assert.IsFalse(found.IsEmpty, "腹で倒れた場面が無い");
    }

    private static void Film((string Red, string Blue, int Seed) pair, int down, bool cpu, string output)
    {
        const int Width = 960, Height = 540, Fps = 30;
        using var game = Bout(pair);
        using var renderer = new HeadlessRenderer(Width, Height);
        using var ffmpeg = Process.Start(new ProcessStartInfo("ffmpeg", $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {Width}x{Height} -r {Fps} -i - -c:v libx264 -pix_fmt yuv420p -crf 20 -preset fast \"{output}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
        })!;
        var (from, to) = (down - (int)(8f / Dt), down + (int)(5f / Dt));
        var voxels = new List<VoxelVolumeDraw>();
        var log = new List<string>();
        Vector3? smooth = null;
        var side = Vector3.UnitX;
        for (var step = 0; step <= to && !game.MatchOver; step++)
        {
            game.Step(default, Dt);
            var f = cpu ? game.Cpu : game.Player;
            foreach (var h in game.RecentHits.Where(h => h.Victim == f && h.Energy > 5f))
            {
                log.Add(FormattableString.Invariant($"{HitZones.Label(h.Zone)} {h.Energy:0} J"));
            }

            if (step < from || step % 8 != 0)
            {
                continue;
            }

            var other = cpu ? game.Player : game.Cpu;
            var middle = Vector3.Lerp(f.ChestPosition, other.ChestPosition, 0.35f);
            smooth = Vector3.Lerp(smooth ?? middle, middle, 0.08f);
            var across = Vector3.Cross(Vector3.Normalize((other.ChestPosition - f.ChestPosition) with { Y = 0f }), Vector3.UnitY);
            side = Vector3.Normalize(Vector3.Lerp(side, Vector3.Dot(across, side) < 0f ? -across : across, 0.05f));
            var target = smooth.Value - new Vector3(0f, 0.25f, 0f);
            var (vp, eye) = game.Display.Camera(target + (side * 2.4f) + new Vector3(0f, 0.3f, 0f), target, Vector3.UnitY, 55f * MathF.PI / 180f, (float)Width / Height, 0.02f, 30f);
            BoxingRenderer.FillVoxels(game, voxels);
            var lines = new List<ScreenTextDraw>
            {
                new(string.Create(CultureInfo.InvariantCulture, $"{(cpu ? "青" : "赤")}: 腹の働き {f.Core:P0}  息 {f.LungFunction:P0}  頭（脳しんとう） {f.Concussion:P0}"), new Vector2(20f, 28f), 20f, new Vector4(1f, 0.85f, 0.3f, 1f), TextAnchor.Left),
                new(string.Join("   ", log.TakeLast(4)), new Vector2(20f, 56f), 18f, Vector4.One, TextAnchor.Left),
                new((step * Dt).ToString("0.0", CultureInfo.InvariantCulture) + " s", new Vector2(20f, Height - 30f), 20f, Vector4.One, TextAnchor.Left),
            };
            ffmpeg.StandardInput.BaseStream.Write(renderer.RenderPrimitiveScene(new Vector4(0.08f, 0.1f, 0.14f, 1f), vp, [], [], [.. lines], lighting: game.BuildLighting(), cameraPosition: eye, voxels: voxels));
        }

        ffmpeg.StandardInput.Close();
        ffmpeg.WaitForExit();
        Assert.AreEqual(0, ffmpeg.ExitCode);
    }
}
