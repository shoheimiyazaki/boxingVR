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

    /// <summary>
    /// 番号の表を送る途中で失敗しても（メモリ不足など。ホストは次のコマを描き続ける）、次のコマで送り直して同じ絵に戻る。
    /// </summary>
    [TestMethod]
    public void AFailedUploadIsSentAgainNextFrame()
    {
        using var seen = new HeadlessRenderer(320, 180);
        using var every = new HeadlessRenderer(320, 180) { DrawsSeenVoxelFacesOnly = false };
        var camera = new Vector3(8f, 9f, 14f);
        var vp = Camera.ViewProjection(camera, new Vector3(3f, 3f, 3f), Vector3.UnitY, 0.9f, 16f / 9f, 0.05f, 100f);
        var (first, second) = (Block(6), Block(7));
        byte[] Draw(HeadlessRenderer renderer, params Aigis.Render.Voxels.VoxelVolume[] volumes) => renderer.RenderPrimitiveScene(new Vector4(0f, 0f, 0f, 1f), vp, [], [], cameraPosition: camera,
            voxels: [.. volumes.Select((v, i) => new Aigis.Render.Voxels.VoxelVolumeDraw(v, Matrix4x4.CreateTranslation(-7f * i, 0f, 0f)))]);
        Draw(seen, first);
        var texels = (byte[])first.Rgba.Clone();
        for (var cell = 0; cell < first.CellCount; cell += 2)
        {
            texels[(4 * cell) + 3] = 0; // 半分を削る: 面が増えて、置き場も作り直しになる
        }

        first.SetTexels(texels);
        seen.FailNextVoxelFaceUpload();
        Assert.ThrowsExactly<InvalidOperationException>(() => Draw(seen, first, second));
        var after = Draw(seen, first, second);
        CollectionAssert.AreEqual(Draw(every, first, second), after);
        Assert.IsTrue(after.Chunk(4).Count(p => p[0] > 40) > 500, "何か描けている");
    }

    private static Aigis.Render.Voxels.VoxelVolume Block(int size)
    {
        var volume = new Aigis.Render.Voxels.VoxelVolume(size, size, size);
        volume.SetTexels([.. Enumerable.Range(0, volume.CellCount).SelectMany(i => new byte[] { 200, (byte)(i % 200), 90, 255 })]);
        return volume;
    }
}
