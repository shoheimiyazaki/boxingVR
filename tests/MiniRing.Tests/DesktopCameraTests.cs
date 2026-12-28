using System.Numerics;
using Aigis.Foundation;
using Aigis.Player;
using Aigis.Render;
using MiniRing.Characters;
using MiniRing.Desktop;

namespace MiniRing.Tests;

/// <summary>
/// デスクトップの試合のカメラ（2026-12-28、「木刀は天井の外にカメラがあって何も見えません」）: メニューから選べる全部の場で、
/// 目が部屋の中にあり、2 人が画面に入る。試合はメニューと同じ道（<see cref="MatchSelection"/> → 両コーナー → 始めの位置）で作る。
/// </summary>
[TestClass]
[TestCategory("slow")]
public class DesktopCameraTests
{
    private const float Aspect = 16f / 9f;
    private const float Dt = 1f / 60f;

    /// <summary>メニューの全部の場: 標準の練習試合（拳・武器）、各団体の練習試合と大会。</summary>
    private static IEnumerable<(string Name, MatchSelection Match)> Matches(MatchMode mode)
    {
        var roster = CharacterRoster.All;
        foreach (var org in Competition.Organizations().Prepend(null))
        {
            var name = org is null ? "standard" : $"{org.Id}-{org.Section?.Id ?? "all"}";
            yield return ($"{name}-fist", new(mode, CharacterRoster.Get("marcus"), CharacterRoster.Get("ramon"), Competition: Competition.Practice(org)));
            yield return ($"{name}-sword", new(mode, CharacterRoster.Get("jin"), CharacterRoster.Get("konrad"), Competition: Competition.Practice(org)));
            if (org is null) { continue; }
            var cup = Competition.Event(org);
            var pair = roster.SelectMany(r => roster.Where(b => b != r && cup.Ineligible(r) is null && cup.CannotFace(r, b) is null).Select(b => (r, b))).First();
            yield return ($"{name}-event", new(mode, pair.r, pair.b, Competition: cup));
        }
    }

    private static BoxingGame Start(MatchSelection match) => new(corners: match.Corners.StartingAtCorners(), rules: match.RulesOr(null));

    private static void AssertInside(RoomCamera camera, string when) =>
        Assert.AreEqual(LivingRoom.KeepInside(camera.Eye, RoomCamera.Margin * 0.99f), camera.Eye, $"{when}: 目 {camera.Eye} が部屋の外");

    private static void AssertSeen(BoxingGame game, RoomCamera camera, string when)
    {
        AssertInside(camera, when);
        Assert.IsNull(Lost(game, camera), $"{when}: 選手が画面の外（{Lost(game, camera)}）");
    }

    /// <summary>画面の外の選手がいれば、その位置の説明。</summary>
    private static string? Lost(BoxingGame game, RoomCamera camera)
    {
        foreach (var chest in new[] { game.Player.ChestPosition, game.Cpu.ChestPosition })
        {
            var clip = Vector4.Transform(new Vector4(game.Display.Point(chest), 1f), camera.ViewProjection(Aspect));
            if (!(clip.W > 0f && MathF.Abs(clip.X) < clip.W && MathF.Abs(clip.Y) < clip.W))
            {
                return $"画面 {clip.X / clip.W:0.00}, {clip.Y / clip.W:0.00}、赤 {game.Player.ChestPosition:0.0}、青 {game.Cpu.ChestPosition:0.0}、見える幅 ±{camera.HalfWidth:0.0} m";
            }
        }

        return null;
    }

    /// <summary>観戦・2 人の対戦（1 人の後ろにつかないカメラ）でも、20 秒の試合の間、選手が画面に残る（突き飛ばされた体にカメラが追いつくまでの 1 秒未満は許す）。</summary>
    [TestMethod]
    [DataRow("standard-fist")]
    [DataRow("vfc-all-sword")]
    [DataRow("vkf-all-sword")]
    public void Spectating_KeepsBothFightersInTheFrame(string scene)
    {
        foreach (var (name, match) in Matches(MatchMode.Spectate).Where(m => m.Name == scene))
        {
            using var game = Start(match);
            var camera = new RoomCamera(new OrbitCamera());
            camera.Open(game);
            var rig = new FollowCameraRig(camera);
            var (lost, longest) = (0, 0);
            for (var i = 0; i < 1200; i++)
            {
                game.Step(default, Dt);
                rig.FollowBoth(game.PlayerSense, Dt);
                AssertInside(camera, $"{name} の {i / 60f:0.0} 秒");
                lost = Lost(game, camera) is null ? 0 : lost + 1;
                longest = Math.Max(longest, lost);
                if (lost > 0 && lost % 6 == 1) { Console.WriteLine($"{i / 60f:0.00} s {Lost(game, camera)}"); }
            }

            Assert.IsTrue(longest < 60, $"{name}: 選手が {longest / 60f:0.0} 秒続けて画面の外");
        }
    }

    /// <summary>肩越しの視点（<c>run-mouse.cmd</c>）: 目は部屋の中・選手の背中側にあり、選手が手前、相手が奥で、どちらも画面に入る。</summary>
    [TestMethod]
    public void OverTheShoulder_SeesTheOpponentPastThePlayer_InEveryScene()
    {
        foreach (var (name, match) in Matches(MatchMode.Single))
        {
            using var game = Start(match);
            var camera = new RoomCamera(new OrbitCamera(0.9f));
            camera.Open(game);
            var rig = new FollowCameraRig(camera);
            var (lost, longest) = (0, 0);
            for (var i = 0; i < 300; i++)
            {
                game.Step(default, Dt);
                rig.FollowShoulder(game.PlayerSense, Dt);
                AssertInside(camera, $"{name} の {i / 60f:0.0} 秒");
                if (i < 60) { continue; }
                var view = camera.ViewProjection(Aspect);
                float Depth(Vector3 p) => Vector4.Transform(new Vector4(game.Display.Point(p), 1f), view).W;
                var seen = Lost(game, camera) is null && Depth(game.Player.ChestPosition) < Depth(game.Cpu.ChestPosition);
                lost = seen ? 0 : lost + 1;
                if (lost == 1) { Console.WriteLine($"{name} {i / 60f:0.00} s {Lost(game, camera) ?? "選手が相手より奥"}"); }
                longest = Math.Max(longest, lost);
            }

            Assert.IsTrue(longest < 30, $"{name}: {longest / 60f:0.0} 秒続けて、選手か相手が見えない");
        }
    }

    [TestMethod]
    public void ShareToSeeBoth_KeepsTheCloseViewAndMovesToTheMiddleWhenApart()
    {
        Assert.AreEqual(CameraFollow.OpponentShare, CameraFollow.ShareToSeeBoth(1f, 2f), 1e-5f);
        Assert.AreEqual(0.5f, CameraFollow.ShareToSeeBoth(4f, 2f), 1e-5f);
        Assert.IsTrue(CameraFollow.ShareToSeeBoth(4f, 0.8f) <= 0.2f + 1e-5f, "zoomed in: the player stays in the frame");
    }

    [TestMethod]
    public void EveryMatchFromTheMenu_ShowsBothFighters_FromInsideTheRoom()
    {
        foreach (var (name, match) in Matches(MatchMode.Single))
        {
            using var game = Start(match);
            var orbit = new OrbitCamera();
            var camera = new RoomCamera(orbit);
            camera.Open(game);
            AssertSeen(game, camera, $"{name} の始め");
            if (game.Layout.Court is { } court)
            {
                Assert.IsTrue(MathF.Abs(game.Player.ChestPosition.X) < court / 2 && MathF.Abs(game.Player.ChestPosition.Z - game.Layout.Center.Z) < court / 2, $"{name}: 白線の外から始まる");
            }

            var rig = new FollowCameraRig(camera);
            for (var i = 0; i < 90; i++)
            {
                game.Step(default, Dt);
                rig.Follow(null, game.PlayerSense, Dt);
            }

            AssertSeen(game, camera, $"{name} の 1.5 秒後");
            camera.ApplyScroll(-40f); // いっぱいに引く
            AssertSeen(game, camera, $"{name} の引き");
            camera.ApplyDrag(new Vector2(300f, -600f)); // 真上へ回す
            AssertInside(camera, $"{name} の真上");
        }
    }

    /// <summary>会場（デスクトップでは <c>--profile fist --venue</c> の観戦）の始めと 3 秒後を撮る。目で見る。</summary>
    [TestMethod]
    [TestCategory("visual")]
    public void EveryVenue_Renders()
    {
        using var renderer = new HeadlessRenderer(W, H);
        foreach (var id in new[] { "building", "crates", "demolition", "hatchery", "living-room", "press-factory", "restaurant", "station", "station-ramp", "station-track" })
        {
            using var game = MiniRing.Arena.PerfCommand.CreateScene("fist", 1, MiniRing.Venues.VenueCatalog.Load(id));
            var camera = new RoomCamera(new OrbitCamera());
            camera.Open(game);
            var rig = new FollowCameraRig(camera);
            Shoot(renderer, game, camera, $"venue_{id}_0");
            for (var i = 0; i < 180; i++)
            {
                game.Step(default, Dt);
                rig.FollowBoth(game.PlayerSense, Dt);
            }

            Shoot(renderer, game, camera, $"venue_{id}_1");
        }
    }

    private const int W = 640, H = 360;

    private static void Shoot(HeadlessRenderer renderer, BoxingGame game, RoomCamera camera, string name)
    {
        var instances = new List<PrimitiveInstance>();
        var lines = new List<DebugLine>();
        BoxingRenderer.Fill(game, false, instances, lines);
        var view = camera.ViewProjection(Aspect);
        var pixels = renderer.RenderPrimitiveScene(ArenaLook.Background, view, instances, lines, game.BuildOverlayText(view, new Vector2(W, H)), shapes: game.BuildOverlayShapes(view, new Vector2(W, H)),
            lighting: game.BuildLighting(), shadow: game.BuildShadow(), cameraPosition: camera.Eye, voxels: game.BuildVoxelVolumes());
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MiniRing.slnx"))) { dir = dir.Parent; }
        var output = Path.Combine(dir!.FullName, ".visualcheck");
        Directory.CreateDirectory(output);
        PngWriter.WriteRgba(Path.Combine(output, $"camera_{name}.png"), W, H, pixels);
    }

    /// <summary>同じ場の始めと 4 秒後を撮る（<c>.visualcheck/camera_*.png</c>。目で見る）。</summary>
    [TestMethod]
    [TestCategory("visual")]
    public void EveryMatchFromTheMenu_Renders()
    {
        using var renderer = new HeadlessRenderer(W, H);
        foreach (var (name, match) in Matches(MatchMode.Spectate).Where(m => !m.Name.EndsWith("-fist", StringComparison.Ordinal) || m.Name.StartsWith("standard", StringComparison.Ordinal)))
        {
            using var game = Start(match);
            var orbit = new OrbitCamera();
            var camera = new RoomCamera(orbit);
            camera.Open(game);
            var rig = new FollowCameraRig(camera);
            for (var shot = 0; shot < 2; shot++)
            {
                for (var i = 0; i < 240 * shot; i++)
                {
                    game.Step(default, Dt);
                    rig.Follow(null, game.PlayerSense, Dt);
                }

                Shoot(renderer, game, camera, $"{name}_{shot}");
            }
        }
    }
}
