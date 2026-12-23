using System.Numerics;
using Aigis.Foundation;
using Aigis.Render;

namespace MiniRing.Tests;

/// <summary>ゲームの試合の画面に出る審判の宣告（面あり）を PNG に描く。出力: <c>.visualcheck/kendo_call.png</c>。PNG があること ≠ 正しい。中身を見て確かめる。</summary>
[TestClass]
[TestCategory("visual")]
public sealed class KendoHudVisualTests
{
    [TestMethod]
    public void TheCall_IsShownInTheGame()
    {
        const int Width = 1280, Height = 720;
        using var renderer = new HeadlessRenderer(Width, Height);
        using var game = KendoPointsTests.Bout();
        for (var i = 0; i < 90; i++) { game.Step(default, 1f / 60f); }
        KendoPointsTests.Judge(game, KendoPointsTests.Men(game, game.Player));
        for (var i = 0; i < 30; i++) { game.Step(default, 1f / 60f); }

        var size = new Vector2(Width, Height);
        var mid = (game.Player.ChestPosition + game.Cpu.ChestPosition) * 0.5f;
        var (vp, eye) = game.Display.Camera(mid + new Vector3(0f, 0.9f, 4.5f), mid, Vector3.UnitY, 50f * MathF.PI / 180f, (float)Width / Height, 0.05f, 60f);
        var instances = new List<PrimitiveInstance>();
        var lines = new List<DebugLine>();
        BoxingRenderer.Fill(game, false, instances, lines);
        var text = game.BuildOverlayText(vp, size);
        Assert.IsTrue(text.Any(t => t.Text.Contains("面あり", StringComparison.Ordinal)));
        Assert.AreNotEqual(game.RedLabel, game.BlueLabel, "同じ呼び名の 2 人");
        var pixels = renderer.RenderPrimitiveScene(ArenaLook.Background, vp, instances, lines, [.. text], shapes: game.BuildOverlayShapes(vp, size),
            lighting: game.BuildLighting(), shadow: game.BuildShadow(), cameraPosition: eye, voxels: game.BuildVoxelVolumes());
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MiniRing.slnx"))) { dir = dir.Parent; }
        var path = Path.Combine(dir?.FullName ?? AppContext.BaseDirectory, ".visualcheck");
        Directory.CreateDirectory(path);
        PngWriter.WriteRgba(Path.Combine(path, "kendo_call.png"), Width, Height, pixels);
    }
}
