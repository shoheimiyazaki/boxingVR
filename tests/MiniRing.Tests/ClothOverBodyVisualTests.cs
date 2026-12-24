using System.Numerics;
using Aigis.Render;
using Aigis.Render.Cinematic;
using Aigis.Render.Voxels;
using MiniRing.LowPoly;

namespace MiniRing.Tests;

/// <summary>
/// 布の服を着た体の描き方（<see cref="VoxelVolumeDraw.Under"/>）: 荒い布が体に食い込んだ所では布が見え、傷口・腕の後ろの上着・裏返った布では体が見える。
/// ふつうの描画と会場の描画（cinematic）の両方で。
/// </summary>
[TestClass]
[TestCategory("visual")]
public sealed class ClothOverBodyVisualTests
{
    private const int Mine = 9;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void 布が体に食い込んでも布が見え_傷口と他の布では体が見える(bool cinematic)
    {
        using var renderer = new HeadlessRenderer(160, 90);
        Assert.IsFalse(Seen(under: 0f), "沈める深さが 0 なら、体が前");
        Assert.IsTrue(Seen(), "2 cm 食い込んだ布が、体の前に見える");
        Assert.IsFalse(Seen(sheltered: false), "布が破れた所の肉は、本当の奥行きのまま見える");
        Assert.IsFalse(Seen(covers: Mine + 1), "腕のすぐ後ろの上着は、腕に勝たない");
        Assert.IsFalse(Seen(depth: 0.1f), "沈める深さより奥の布は、体に隠れる");
        Assert.IsFalse(Seen(facing: false), "破れ目から見える布の裏は、傷口に勝たない");

        bool Seen(float under = 0.05f, bool sheltered = true, int covers = Mine, float depth = 0.02f, bool facing = true)
        {
            var body = new VoxelVolume(10, 10, 10);
            var texels = new byte[body.CellCount * 4];
            for (var i = 0; i < texels.Length; i += 4)
            {
                (texels[i], texels[i + 3]) = (220, sheltered ? (byte)(VoxelVolume.Sheltered * 255f) : (byte)255);
            }

            body.SetTexels(texels);
            var (u, v) = (new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, 0f));
            var normal = facing ? Vector3.UnitZ : -Vector3.UnitZ;
            var cloth = new Matrix4x4(u.X, u.Y, u.Z, 0f, v.X, v.Y, v.Z, 0f, normal.X, normal.Y, normal.Z, 0f, 0.2f, 0.2f, 1f - depth, 1f);
            var eye = new Vector3(0.4f, 0.4f, 3f);
            var pixels = renderer.RenderPrimitiveScene(
                new Vector4(0f, 0f, 0f, 1f),
                Camera.ViewProjection(eye, eye - Vector3.UnitZ, Vector3.UnitY, 0.6f, 160f / 90f, 0.05f, 50f),
                [new PrimitiveInstance(PrimitiveKind.Cube, cloth, Vector3.Zero, new Vector4(0.05f, 0.9f, 0.05f, 1f), Mesh: RightTriangles.UnitMesh) { Covers = covers }],
                [], [],
                lighting: cinematic ? SceneLighting.Default with { Environment = new SceneEnvironment { Ambient = Vector3.One, SunDirection = Vector3.UnitZ } } : null,
                cameraPosition: eye,
                postProcess: cinematic ? ArenaLook.ScreenFinish : null,
                voxels: [new VoxelVolumeDraw(body, Matrix4x4.CreateScale(0.1f), Under: under, Wearer: Mine)]);
            var at = ((45 * 160) + 80) * 4;
            Assert.AreNotEqual(0, pixels[at] + pixels[at + 1] + pixels[at + 2], "何も描かれていない");
            return pixels[at + 1] > pixels[at] && pixels[at + 1] > pixels[at + 2];
        }
    }
}
