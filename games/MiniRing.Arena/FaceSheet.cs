using System.Numerics;
using Aigis.Foundation;
using MiniRing.Bots;
using MiniRing.Voxels;

namespace MiniRing.Arena;

/// <summary>
/// 全キャラの顔を並べた画像（1 人 1 行: 正面・横・上・斜め 40 度）。試合の体の頭（頭蓋骨の中の 14 mm の格子と、その上に重ねた顔の層の 7 mm の格子:
/// <see cref="MiniRing.Voxels.FaceLayer"/>）を正射影で描く（描画エンジンは使わない: どの機械でも同じ絵になり、試合の体のボクセルそのものを見られる）。
/// キャラの並びは標準出力に出す（上から下へ）。
/// </summary>
internal static class FaceSheet
{
    private const float PixelsPerMeter = 1420f; // 14 mm のセルが 20 px
    private const int Tile = 360;               // 1 枚の大きさ（254 mm 四方）
    private const int Background = 0x2b2f38;

    /// <summary>描く向き: 正面・横（本人の左から）・上（顔の前が下）・斜め 40 度。</summary>
    private static readonly Matrix4x4[] Views =
    [
        Matrix4x4.Identity,
        Matrix4x4.CreateRotationY(-MathF.PI / 2f),
        Matrix4x4.CreateRotationX(MathF.PI / 2f),
        Matrix4x4.CreateRotationY(40f * MathF.PI / 180f),
    ];

    /// <summary>名簿のキャラ（体格・顔の値はキャラのファイル）を 1 人 1 行で描く。</summary>
    public static int RunRoster(string path, IReadOnlyList<MiniRing.Characters.FighterCharacter> characters)
        => Draw(path, characters.Select(c => (c.Id, (Func<BoxingGame>)(() => new BoxingGame(seed: 1, corners: new BoxingCorners(c.Id, s => BotCatalog.Create("champion", s),
            CpuBody: c.Build, CpuFace: c.Look.Parts, CpuLook: c.Look, CpuFaceSpec: c.Face))))).ToList());

    /// <summary>
    /// 顔の部品の一覧: 部位 <paramref name="category"/> の部品を 1 つずつ、<paramref name="basis"/> の顔に付けて 1 行ずつ描く（部品を足す・直すときに見比べる）。
    /// </summary>
    public static int RunParts(string path, MiniRing.Characters.FighterCharacter basis, string category)
        => RunRoster(path, [.. FacePartLibrary.Default.Parts(category).Select(part => basis with
        {
            Id = part.Id,
            Face = basis.Face with { Parts = basis.Face.Parts.ToDictionary(p => p.Key, p => p.Value).Append(new(category, new Dictionary<string, float> { [part.Id] = 1f })).GroupBy(p => p.Key).ToDictionary(g => g.Key, g => g.Last().Value) },
        })]);

    /// <summary>
    /// 1 人の試合の頭を、向き <paramref name="views"/>（0 = 正面・1 = 横・2 = 上・3 = 斜め 40 度）で横に並べた RGBA（1 枚 <see cref="Tile"/> 四方）。
    /// キャラメイクの画面のプレビュー（<see cref="Maker.MakerServer"/>）が使う。
    /// </summary>
    public static (int Width, int Height, byte[] Rgba) HeadViews(MiniRing.Characters.FighterCharacter character, IReadOnlyList<int> views)
    {
        ArgumentNullException.ThrowIfNull(character);
        var width = views.Count * Tile;
        var rgba = new byte[width * Tile * 4];
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners(character.Id, s => BotCatalog.Create("champion", s),
            CpuBody: character.Build, CpuFace: character.Look.Parts, CpuLook: character.Look, CpuFaceSpec: character.Face));
        var head = game.Cpu.Voxels!.PartOf(game.Cpu.Parts.Head)!;
        var face = game.Cpu.Voxels!.Face;
        VoxelPart[] layers = face is null ? [head] : [head, face];
        for (var v = 0; v < views.Count; v++)
        {
            Render(rgba, width, v * Tile, 0, layers, Views[views[v]]);
        }

        return (width, Tile, rgba);
    }

    public static int Run(string path, IReadOnlyList<Contender> contenders, int columns)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        return Draw(path, contenders.Select(c => (c.Name, (Func<BoxingGame>)(() => new BoxingGame(seed: 1, corners: new BoxingCorners(c.Name, s => c.Create(s), CpuBody: c.Build, CpuFace: c.Face))))).ToList());
    }

    private static int Draw(string path, IReadOnlyList<(string Name, Func<BoxingGame> Create)> contenders)
    {
        var width = Views.Length * Tile;
        var height = contenders.Count * Tile;
        var rgba = new byte[width * height * 4];
        for (var o = 0; o < rgba.Length; o += 4)
        {
            (rgba[o], rgba[o + 1], rgba[o + 2], rgba[o + 3]) = ((byte)((Background >> 16) & 255), (byte)((Background >> 8) & 255), (byte)(Background & 255), (byte)255);
        }

        for (var i = 0; i < contenders.Count; i++)
        {
            var c = contenders[i];
            using var game = c.Create();
            var head = game.Cpu.Voxels!.PartOf(game.Cpu.Parts.Head)!;
            var face = game.Cpu.Voxels!.Face;
            VoxelPart[] layers = face is null ? [head] : [head, face];
            for (var v = 0; v < Views.Length; v++)
            {
                Render(rgba, width, v * Tile, i * Tile, layers, Views[v]);
            }

            Console.WriteLine($"{i + 1}: {c.Name} (head cells {head.Body.Grid.Dimensions}, face layer {face?.Body.Grid.Dimensions.ToString() ?? "none"})");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        PngWriter.WriteRgba(path, width, height, rgba);
        Console.WriteLine($"wrote {path} ({width}x{height}; columns: front, side, top, 3/4)");
        return 0;
    }

    /// <summary>格子（同じ箱の中心に置いた、細かさの違う格子）を、向き <paramref name="view"/> で正射影に描く（奥行きの近い方が勝つ）。</summary>
    private static void Render(byte[] rgba, int imageWidth, int originX, int originY, IReadOnlyList<VoxelPart> layers, Matrix4x4 view)
    {
        var depth = new float[Tile * Tile];
        Array.Fill(depth, float.NegativeInfinity);
        var light = Vector3.Normalize(new Vector3(-0.4f, 0.7f, 0.9f));

        // 箱の中の割合の位置（0〜1）が、どれかの格子で埋まっているか。
        bool Solid(Vector3 at) => at.X >= 0f && at.Y >= 0f && at.Z >= 0f && at.X < 1f && at.Y < 1f && at.Z < 1f && layers.Any(l =>
        {
            var (cx, cy, cz) = l.Body.Grid.Dimensions;
            return l.Body.Grid.At((int)(at.X * cx), (int)(at.Y * cy), (int)(at.Z * cz)) != 0;
        });

        foreach (var layer in layers)
        {
            var grid = layer.Body.Grid;
            var (nx, ny, nz) = grid.Dimensions;
            var size = (int)MathF.Ceiling(grid.CellSize.X * PixelsPerMeter * 1.45f);
            for (var z = 0; z < nz; z++)
            {
                for (var y = 0; y < ny; y++)
                {
                    for (var x = 0; x < nx; x++)
                    {
                        var material = grid.At(x, y, z);
                        if (material == 0 || !grid.IsExposed(x, y, z))
                        {
                            continue;
                        }

                        // 表面の向き: まわり 2 セルの、どの格子も埋めていない所の向きの和（すぐ隣だけだと、緩い面の階段が段ごとの点々の影になる）。
                        var normal = Vector3.Zero;
                        for (var dz = -2; dz <= 2; dz++)
                        {
                            for (var dy = -2; dy <= 2; dy++)
                            {
                                for (var dx = -2; dx <= 2; dx++)
                                {
                                    var d = new Vector3(dx, dy, dz);
                                    if (d != Vector3.Zero && !Solid((new Vector3(x, y, z) + d + new Vector3(0.5f)) / new Vector3(nx, ny, nz)))
                                    {
                                        normal += d / d.LengthSquared();
                                    }
                                }
                            }
                        }

                        normal = normal == Vector3.Zero ? Vector3.UnitZ : Vector3.Normalize(Vector3.TransformNormal(normal, view));
                        var p = Vector3.Transform(grid.CellCenter(x, y, z), view) * PixelsPerMeter;
                        var color = layer.CellColors?.At(grid.Index(x, y, z), material) is { } own ? own : grid.IsOriginalSurface(x, y, z) ? grid.Palette[material].SurfaceColor : grid.Palette[material].Color;
                        var shade = 0.45f + (0.6f * MathF.Max(0f, Vector3.Dot(normal, light)));
                        var rgb = new Vector3(color.X, color.Y, color.Z) * shade;
                        var (px, py) = ((int)((Tile / 2f) + p.X) - (size / 2), (int)((Tile / 2f) - p.Y) - (size / 2));
                        for (var oy = 0; oy < size; oy++)
                        {
                            for (var ox = 0; ox < size; ox++)
                            {
                                var (sx, sy) = (px + ox, py + oy);
                                if (sx < 0 || sy < 0 || sx >= Tile || sy >= Tile || depth[sx + (Tile * sy)] >= p.Z)
                                {
                                    continue;
                                }

                                depth[sx + (Tile * sy)] = p.Z;
                                var o = (((originY + sy) * imageWidth) + originX + sx) * 4;
                                rgba[o] = (byte)Math.Clamp(rgb.X * 255f, 0f, 255f);
                                rgba[o + 1] = (byte)Math.Clamp(rgb.Y * 255f, 0f, 255f);
                                rgba[o + 2] = (byte)Math.Clamp(rgb.Z * 255f, 0f, 255f);
                                rgba[o + 3] = 255;
                            }
                        }
                    }
                }
            }
        }
    }
}
