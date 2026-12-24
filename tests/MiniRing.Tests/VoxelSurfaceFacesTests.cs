using Aigis.Render.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// ボクセルの描画に渡す「見える面」の番号の表（<see cref="VoxelSurfaceFaces"/>）: 頂点シェーダーが自分で捨てる面（空のセル・隣が埋まった面）
/// だけを外し、残す面は 1 つも落とさない。シェーダーの規則をここに書き写して比べる。
/// </summary>
[TestClass]
public sealed class VoxelSurfaceFacesTests
{
    private static readonly (int X, int Y, int Z)[] Directions = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];
    private static readonly int[] Corners = [0, 1, 2, 0, 2, 3]; // シェーダーの TRI

    [TestMethod]
    public void NamesExactlyTheFacesTheShaderKeeps()
    {
        var random = new Random(7);
        foreach (var fill in new[] { 0.0, 0.1, 0.5, 0.9, 1.0 })
        {
            var (w, h, d) = (7, 5, 6);
            var rgba = new byte[w * h * d * 4];
            for (var cell = 0; cell < w * h * d; cell++)
            {
                // 境目の値も混ぜる: 127 は空、128 は埋まり（texel.a >= 0.5）。
                rgba[(4 * cell) + 3] = random.NextDouble() < fill ? (random.Next(3) == 0 ? (byte)128 : (byte)255) : (random.Next(3) == 0 ? (byte)127 : (byte)0);
            }

            CollectionAssert.AreEqual(ShaderCorners(rgba, w, h, d), DrawnCorners(rgba, w, h, d), $"埋まり {fill}");
        }
    }

    [TestMethod]
    public void AStainDoesNotRewriteTheFaces_AHoleDoes()
    {
        var rgba = new byte[4 * 4 * 4 * 4];
        Array.Fill(rgba, (byte)255);
        var faces = new VoxelSurfaceFaces(4, 4, 4);
        var whole = new VoxelUploadBounds(0, 0, 0, 4, 4, 4);
        var one = new VoxelUploadBounds(1, 2, 3, 1, 1, 1);
        var at = 4 * (1 + (4 * (2 + (4 * 3))));
        Assert.IsTrue(faces.Update(rgba, whole), "初めて");
        rgba[at] = 10; // 血の色だけ
        Assert.IsFalse(faces.Update(rgba, one));
        rgba[at + 3] = 0; // 削れた
        Assert.IsTrue(faces.Update(rgba, one));
        Assert.IsFalse(faces.Update(rgba, one));
    }

    /// <summary>シェーダーの規則: 頂点の番号 → (セル, 面, 角)。捨てる面は数えない。</summary>
    private static List<int> ShaderCorners(byte[] rgba, int w, int h, int d)
    {
        bool Filled(int x, int y, int z) => rgba[(4 * (x + (w * (y + (h * z))))) + 3] / 255f >= 0.5f;
        var kept = new List<int>();
        for (var vertex = 0; vertex < w * h * d * 36; vertex++)
        {
            var cell = vertex / 36;
            var (x, y, z) = (cell % w, cell / w % h, cell / (w * h));
            var (dx, dy, dz) = Directions[vertex % 36 / 6];
            var (nx, ny, nz) = (x + dx, y + dy, z + dz);
            var inside = nx >= 0 && ny >= 0 && nz >= 0 && nx < w && ny < h && nz < d;
            if (Filled(x, y, z) && !(inside && Filled(nx, ny, nz)))
            {
                kept.Add(Corner(vertex));
            }
        }

        return kept;
    }

    private static List<int> DrawnCorners(byte[] rgba, int w, int h, int d)
    {
        var faces = new VoxelSurfaceFaces(w, h, d);
        faces.Update(rgba, new(0, 0, 0, w, h, d));
        var indices = new uint[1]; // 足りなければ伸びる
        var end = faces.Append(ref indices, 0);
        return [.. indices.Take(end).Select(i => Corner((int)i))];
    }

    private static int Corner(int vertex) => (vertex / 6 * 4) + Corners[vertex % 6];
}
