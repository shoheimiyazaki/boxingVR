using System.Numerics;
using Aigis.Render;

namespace MiniRing.Tests;

/// <summary>
/// 1 つの描画器で試合を何度も作り直して撮る道具（guardlab・breakdemo の動画: 打ちごとに新しい試合）で、前の試合の体のボクセルが
/// 描画器の置き場（<c>VoxelVolumePipeline.MaxVolumes</c>）を埋め、新しい試合の体と武器が描かれなかった不具合（2026-12-18、guardlab の
/// 動画の 5 本目から 600 コマの間、ファイターと刀が消えた）の再発防止。今のコマで描かない古い体積から手放すので、何試合目でも落ちない。
/// </summary>
[TestClass]
[TestCategory("visual")]
public sealed class VoxelVolumeBudgetVisualTests
{
    [TestMethod]
    public void FreshGamesOnOneRenderer_DropNoVoxelVolumes()
    {
        using var renderer = new HeadlessRenderer(160, 90);
        var dropped = new List<int>();
        for (var trial = 0; trial < 8; trial++)
        {
            using var game = new BoxingGame(seed: 1 + trial);
            game.Step(default, 1f / 60f);
            var (instances, lines) = game.BuildRenderables();
            var mid = (game.Player.ChestPosition + game.Cpu.ChestPosition) * 0.5f;
            var (vp, eye) = game.Display.Camera(mid + new Vector3(3f, 0.5f, 0f), mid, Vector3.UnitY, 45f * MathF.PI / 180f, 16f / 9f, 0.02f, 30f);
            renderer.RenderPrimitiveScene(ArenaLook.Background, vp, instances, lines, [], cameraPosition: eye, voxels: game.BuildVoxelVolumes());
            dropped.Add(renderer.VoxelVolumesDroppedLastFrame);
        }

        Assert.IsTrue(dropped.All(d => d == 0), $"voxel volumes dropped per fresh game: {string.Join(',', dropped)}");
    }

    /// <summary>
    /// 人の多い会場（レストラン: 選手 2 人 ＋ NPC 8 人の部位とつなぎ目、机・椅子・皿・トレイ）でも、1 コマの体積が置き場に収まる
    /// （置き場が 256 だったとき、後から並ぶ物とグローブがすべて描かれなかった。2026-12-19）。
    /// </summary>
    [TestMethod]
    public void CrowdedVenue_DropsNoVoxelVolumes()
    {
        using var renderer = new HeadlessRenderer(160, 90);
        var corners = Bots.BotCatalog.Corners("champion") with { Venue = Venues.VenueCatalog.Load("restaurant") };
        using var game = new BoxingGame(seed: 1, corners: corners);
        game.Step(default, 1f / 60f);
        var (instances, lines) = game.BuildRenderables();
        var mid = (game.Player.ChestPosition + game.Cpu.ChestPosition) * 0.5f;
        var (vp, eye) = game.Display.Camera(mid + new Vector3(0f, 1.5f, -5f), mid, Vector3.UnitY, 45f * MathF.PI / 180f, 16f / 9f, 0.02f, 60f);
        var voxels = game.BuildVoxelVolumes();
        renderer.RenderPrimitiveScene(ArenaLook.Background, vp, instances, lines, [], cameraPosition: eye, voxels: voxels);
        Assert.AreEqual(0, renderer.VoxelVolumesDroppedLastFrame, $"{voxels.Count} volumes named");
    }
}
