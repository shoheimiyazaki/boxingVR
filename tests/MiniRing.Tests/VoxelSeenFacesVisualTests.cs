using System.Numerics;
using Aigis.Render;

namespace MiniRing.Tests;

/// <summary>
/// 見える面だけを描く道（<c>VoxelVolumePipeline.DrawsSeenFacesOnly</c>）は、全部のセルをシェーダーに渡して捨てさせる道と 1 画素も違わない
/// （docs/PERFORMANCE.md §17）。同じ描画器が、削れて面が増えていく体を描き続ける間も。
/// </summary>
[TestClass]
[TestCategory("visual")]
public sealed class VoxelSeenFacesVisualTests
{
    [TestMethod]
    [DataRow(null, false, 1f, DisplayName = "リング・刀")]
    [DataRow(null, false, 0.4f, DisplayName = "半透明の体")]
    [DataRow("restaurant", false, 1f, DisplayName = "レストラン（VR の絵）")]
    [DataRow("restaurant", true, 1f, DisplayName = "レストラン（会場専用の見せ方・影）")]
    public void DrawsTheSamePictureAsEveryCell(string? venue, bool cinematic, float opacity)
    {
        var corners = Bots.BotCatalog.Corners("champion") with
        {
            Venue = venue is null ? null : Venues.VenueCatalog.Load(venue),
            PlayerWeapon = Weapons.WeaponKind.Katana,
            CpuWeapon = Weapons.WeaponKind.Katana,
            PlayerTwoHanded = true,
            CpuTwoHanded = true,
            UseWeaponBots = true,
        };
        using var game = new BoxingGame(seed: 2, corners: corners) { CinematicStage = cinematic, PlayerBodyOpacity = opacity };
        using var seen = new HeadlessRenderer(640, 360);
        using var every = new HeadlessRenderer(640, 360) { DrawsSeenVoxelFacesOnly = false };
        for (var shot = 0; shot < 5; shot++)
        {
            for (var step = 0; step < (shot == 0 ? 1 : 120); step++)
            {
                game.Step(default, 1f / 60f);
            }

            var (instances, lines) = game.BuildRenderables();
            var voxels = game.BuildVoxelVolumes();
            var mid = (game.Player.ChestPosition + game.Cpu.ChestPosition) * 0.5f;
            var (vp, eye) = game.Display.Camera(mid + new Vector3(2.5f, 0.8f, 0.6f), mid, Vector3.UnitY, 45f * MathF.PI / 180f, 16f / 9f, 0.02f, 60f);
            byte[] Draw(HeadlessRenderer renderer) => renderer.RenderPrimitiveScene(ArenaLook.BackgroundOf(game), vp, instances, lines, [], lighting: game.BuildLighting(),
                shadow: game.BuildShadow(), cameraPosition: eye, postProcess: ArenaLook.Finish(vignette: 0f), voxels: voxels);
            var (a, b) = (Draw(seen), Draw(every));
            Assert.AreEqual(0, a.Zip(b).Count(p => p.First != p.Second), $"{shot} 枚目");
            Assert.IsTrue(a.Chunk(4).Select(p => (p[0], p[1], p[2])).Distinct().Count() > 500, "何か描けている");
        }

    }
}
