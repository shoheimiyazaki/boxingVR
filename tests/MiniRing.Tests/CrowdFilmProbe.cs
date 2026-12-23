using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Aigis.Render;

namespace MiniRing.Tests;

/// <summary>
/// 調べもの（通常の実行から外す）: 会場の NPC を近くから撮る（試合の横のカメラは選手を追うので、歩き方・席・顔が小さくて見えない）。
/// 場所は環境変数 FILM_OUT（フォルダ）。FILM_SECONDS、FILM_PUSH = 押す時刻 [s] と速さ（"6:1.5"）。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class CrowdFilmProbe
{
    private const int Fps = 30;

    /// <summary>平らな床を歩く店員を真横から追う。</summary>
    [TestMethod]
    public void Walk()
    {
        using var game = CrowdGaitProbe.Game();
        var push = Env("FILM_PUSH", "").Split(':');
        var (at, speed) = push.Length == 2 ? (F(push[0]), F(push[1])) : (float.PositiveInfinity, 0f);
        var npc = game.Crowd[0];
        var pushed = false;
        Film(game, "walk", F(Env("FILM_SECONDS", "10")), 480, 480, t =>
        {
            if (t >= at && !pushed)
            {
                pushed = true;
                foreach (var part in npc.AllParts)
                {
                    game.World.SetLinearVelocity(part, game.World.GetState(part).LinearVelocity + new Vector3(0f, 0f, speed));
                }
            }

            var mid = npc.CenterOfMass with { Y = game.Ring.SurfaceHeight + 0.9f };
            return (mid + new Vector3(0f, 0.25f, -3f), mid);
        });
    }

    /// <summary>レストランの NPC（FILM_WHO = 並びの番号、既定は全部）を、目の高さの少し上から近くで撮る。選手は構えたまま動かない。</summary>
    [TestMethod]
    public void Portraits()
    {
        var venue = MiniRing.Venues.VenueCatalog.Get("restaurant");
        var count = venue.Crowd!.Count;
        var who = Env("FILM_WHO", "all") is var w && w == "all" ? Enumerable.Range(0, count) : w.Split(',').Select(int.Parse);
        foreach (var k in who)
        {
            using var game = new BoxingGame(corners: new BoxingCorners("a", _ => new StandGuard(), _ => new StandGuard(), Venue: venue));
            var side = F(Env("FILM_SIDE", "0.6"));
            Film(game, $"npc{k}", F(Env("FILM_SECONDS", "4")), 480, 480, _ =>
            {
                var npc = game.Crowd[k];
                var mid = npc.CenterOfMass + new Vector3(0f, 0.1f, 0f);
                return (mid + (Vector3.Transform(Vector3.Normalize(new Vector3(side, 0.25f, 1f)), Quaternion.CreateFromAxisAngle(Vector3.UnitY, npc.Frame.YawRadians)) * F(Env("FILM_AWAY", "2.4"))), mid);
            });
        }
    }

    internal static void Film(BoxingGame game, string name, float seconds, uint width, uint height, Func<float, (Vector3 Eye, Vector3 Target)> camera)
    {
        var folder = Env("FILM_OUT", Path.Combine(Path.GetTempPath(), "crowd-film"));
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, name + ".mp4");
        using var renderer = new HeadlessRenderer(width, height);
        var info = new ProcessStartInfo("ffmpeg", string.Create(CultureInfo.InvariantCulture, $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {width}x{height} -r {Fps} -i - -vcodec libx264 -crf 20 -pix_fmt yuv420p \"{path}\""))
        {
            RedirectStandardInput = true, UseShellExecute = false,
        };
        using var ffmpeg = Process.Start(info)!;
        for (var i = 0; i < seconds * Fps; i++)
        {
            game.Step(default, 1f / Fps);
            var (eye, target) = camera(i / (float)Fps);
            var (vp, displayEye) = game.Display.Camera(eye, target, Vector3.UnitY, 40f * MathF.PI / 180f, (float)width / height, 0.05f, 60f);
            var (instances, lines) = game.BuildRenderables();
            var rgba = renderer.RenderPrimitiveScene(ArenaLook.Background, vp, instances, lines, [], lighting: game.BuildLighting(), shadow: game.BuildShadow(), cameraPosition: displayEye, voxels: game.BuildVoxelVolumes());
            ffmpeg.StandardInput.BaseStream.Write(rgba);
        }

        ffmpeg.StandardInput.Close();
        ffmpeg.WaitForExit();
        Assert.AreEqual(0, ffmpeg.ExitCode, "ffmpeg が失敗しました。");
        Console.WriteLine(path);
    }

    internal static string Env(string key, string fallback) => Environment.GetEnvironmentVariable(key) is { Length: > 0 } v ? v : fallback;

    internal static float F(string text) => float.Parse(text, CultureInfo.InvariantCulture);
}
