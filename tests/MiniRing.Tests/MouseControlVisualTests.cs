using System.Numerics;
using Aigis.Foundation;
using Aigis.Player;
using Aigis.Render;
using MiniRing.Characters;
using MiniRing.Desktop;

namespace MiniRing.Tests;

/// <summary>
/// マウスの操作（<c>run-mouse.cmd</c>）を、試合と同じ肩越しの視点で連番の PNG に描く: 武器の振りかぶり・斬り・受けと、素手の上半身・左右の拳。
/// 出力: <c>.visualcheck/mouse_&lt;場面&gt;/NNN.png</c>（15 fps）。中身を見て確かめる。
/// </summary>
[TestClass]
[TestCategory("visual")]
public sealed class MouseControlVisualTests
{
    private const int Width = 960;
    private const int Height = 540;
    private const int FramesPerSecond = 15;

    /// <summary>台本: この時刻 [s] から、この入力（操作の名前は画面の下に出す）。</summary>
    private sealed record Cue(float At, string Label, FighterIntent Intent);

    private static FighterIntent Hold(bool left = false, bool right = false, float x = 0f, float y = 0f, float walk = 0f) =>
        new(new Vector2(0f, walk), Light: right, Heavy: left, Lean: new Vector2(x, y));

    private static readonly Cue[] Blade =
    [
        new(0f, "構え", Hold()),
        new(0.8f, "左を押して上", Hold(left: true, y: 1f)), new(1.6f, "離す", Hold()),
        new(2.6f, "左を押して右上", Hold(left: true, x: 0.7f, y: 0.7f)), new(3.4f, "離す", Hold()),
        new(4.4f, "左を押して左", Hold(left: true, x: -1f)), new(5.2f, "離す", Hold()),
        new(6.2f, "右を押して上", Hold(right: true, y: 1f)),
        new(7.4f, "右を押して右", Hold(right: true, x: 1f)),
        new(8.6f, "右を押して左", Hold(right: true, x: -1f)),
    ];

    private static readonly Cue[] Fists =
    [
        new(0f, "構え", Hold()),
        new(0.8f, "マウス 下", Hold(y: -1f)), new(1.8f, "戻す", Hold()),
        new(2.4f, "マウス 右", Hold(x: 1f)), new(3.2f, "マウス 左", Hold(x: -1f)), new(4f, "戻す", Hold()),
        new(4.6f, "後ろへ歩きながら 下", Hold(y: -1f, walk: -1f)), new(5.6f, "戻す", Hold()),
        new(6.2f, "左を押す（右手）", Hold(left: true)), new(6.8f, "離す", Hold()),
        new(7.6f, "右を押す（左手）", Hold(right: true)), new(8.2f, "離す", Hold()),
    ];

    [TestMethod]
    [DataRow("blade")]
    [DataRow("fists")]
    public void OverTheShoulder_Renders(string scene)
    {
        var armed = scene == "blade";
        var script = armed ? Blade : Fists;
        var (red, blue) = armed ? ("jin", "konrad") : ("marcus", "ramon");
        var org = armed ? MiniRing.Arena.Organizations.Get("vkf") : null;
        var match = new MatchSelection(MatchMode.Single, CharacterRoster.Get(red), CharacterRoster.Get(blue), Competition: Competition.Practice(org));
        var corners = match.Corners.StartingAtCorners() with { Cpu = _ => new MiniRing.Bots.PassiveControl(), UseWeaponBots = false };
        using var game = new BoxingGame(corners: corners, rules: match.RulesOr(null), seed: 1);
        var control = new DesktopFighterControl(corners.PlayerWeapon, false, corners.PlayerStyle);
        var camera = new RoomCamera(new OrbitCamera(0.9f));
        camera.Open(game);
        var rig = new FollowCameraRig(camera);
        using var renderer = new HeadlessRenderer(Width, Height);
        var dir = Path.Combine(VisualOutput.Dir(), $"mouse_{scene}");
        if (Directory.Exists(dir)) { Directory.Delete(dir, recursive: true); }
        Directory.CreateDirectory(dir);

        // 両者のコーナーから始まるので、打ち合う間合いまで歩いてから撮り始める。
        for (var i = 0; i < 60 * 12 && Vector3.Distance(game.PlayerSense.Self.Origin, game.PlayerSense.OpponentChest) > (armed ? 1.9f : 1.2f); i++) { Step(Hold(walk: 1f)); }

        for (var i = 0; i < 60 * 10; i++)
        {
            var cue = script.Last(c => c.At <= i / 60f);
            Step(cue.Intent);
            if (i % (60 / FramesPerSecond) != 0) { continue; }
            var size = new Vector2(Width, Height);
            var view = camera.ViewProjection((float)Width / Height);
            var instances = new List<PrimitiveInstance>();
            var lines = new List<DebugLine>();
            BoxingRenderer.Fill(game, false, instances, lines);
            ScreenTextDraw[] text = [.. game.BuildOverlayText(view, size), UiFont.Text(cue.Label, new Vector2(size.X * 0.5f, size.Y - 48f), 32f, new Vector4(1f, 0.85f, 0.35f, 1f), TextAnchor.Center)];
            var pixels = renderer.RenderPrimitiveScene(ArenaLook.Background, view, instances, lines, text, shapes: game.BuildOverlayShapes(view, size),
                lighting: game.BuildLighting(), shadow: game.BuildShadow(), cameraPosition: camera.Eye, voxels: game.BuildVoxelVolumes());
            PngWriter.WriteRgba(Path.Combine(dir, $"{i * FramesPerSecond / 60:000}.png"), Width, Height, pixels);
        }

        void Step(FighterIntent intent)
        {
            game.Step(new BoxingInput(control.Read(intent, game.PlayerSense, 1f / 60f), false), 1f / 60f);
            rig.FollowShoulder(game.PlayerSense, 1f / 60f);
        }
    }

    private static class VisualOutput
    {
        public static string Dir()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MiniRing.slnx"))) { dir = dir.Parent; }
            return Path.Combine(dir?.FullName ?? AppContext.BaseDirectory, ".visualcheck");
        }
    }
}
