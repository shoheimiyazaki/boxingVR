using System.Numerics;
using System.Runtime.CompilerServices;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels;
using Aigis.Render.Voxels;

namespace MiniRing.Voxels;

/// <summary>
/// 体の中を見せる描き方（描画だけ）: 計算に使っているボクセルをそのまま、皮膚・筋肉を外した層や、面で切った断面で描く。
/// 色は見分けやすい解剖図の色。形・傷は試合の中の値で、描き足した物は無い。
/// </summary>
public sealed class AnatomyView
{
    /// <summary>描くいちばん外の層: 0 = 皮膚まで全部、1 = 皮膚と服を外す、2 = 筋肉も外す（骨・臓器・動脈）。</summary>
    public int Depth { get; init; }

    /// <summary>この席の人だけ（-1 なら全員）。</summary>
    public int Seat { get; init; } = -1;

    /// <summary>切る面（物理の空間）: 点 <c>Point</c> から <c>Normal</c> の側を取り除く。</summary>
    public (Vector3 Point, Vector3 Normal)? Cut { get; set; }

    /// <summary>外した皮膚・筋肉を薄く重ねる濃さ（0 = 描かない）。</summary>
    public float Ghost { get; init; }

    private readonly ConditionalWeakTable<VoxelBody, VoxelVolume> _volumes = [];

    private static bool Skinlike(byte m) => m is BoxerAnatomy.Skin or BoxerAnatomy.JointSkin or BoxerAnatomy.HandSkin or BoxerAnatomy.Hair or BoxerAnatomy.Lip or BoxerAnatomy.RedTrunks or BoxerAnatomy.BlueTrunks or BoxerAnatomy.Waistband or BoxerAnatomy.Boot;

    private static bool Muscular(byte m) => m is BoxerAnatomy.Muscle or BoxerAnatomy.HandMuscle;

    public VoxelVolumeDraw Draw(VoxelBody body)
    {
        var grid = body.Grid;
        var volume = _volumes.GetValue(body, b => new VoxelVolume(b.Grid.Dimensions.X, b.Grid.Dimensions.Y, b.Grid.Dimensions.Z));
        if (volume.CellCount != grid.CellCount)
        {
            volume = new VoxelVolume(grid.Dimensions.X, grid.Dimensions.Y, grid.Dimensions.Z);
            _volumes.AddOrUpdate(body, volume);
        }

        var toWorld = body.GridToWorld();
        var texels = new byte[4 * grid.CellCount];
        for (var i = 0; i < grid.CellCount; i++)
        {
            var m = grid.AtIndex(i);
            if (m == 0 || (Depth >= 1 && Skinlike(m)) || (Depth >= 2 && Muscular(m)))
            {
                continue;
            }

            var (x, y, z) = grid.Coordinates(i);
            if (Cut is { } cut && Vector3.Dot(Vector3.Transform(grid.CellCenter(x, y, z), toWorld) - cut.Point, cut.Normal) > 0f)
            {
                continue;
            }

            var c = Color(m, grid);
            var stain = grid.Stain(x, y, z);
            c = Vector3.Lerp(c, new Vector3(0.36f, 0.01f, 0.02f), 0.55f * Math.Clamp(stain, 0f, 1f));
            c *= 0.94f + (0.12f * (((x * 7) + (y * 13) + (z * 5)) % 8 / 8f));
            (texels[4 * i], texels[(4 * i) + 1], texels[(4 * i) + 2], texels[(4 * i) + 3]) = (Byte(c.X), Byte(c.Y), Byte(c.Z), 255);
        }

        volume.SetTexels(texels);
        return new VoxelVolumeDraw(volume, VoxelVolume.CellToWorld(grid, toWorld));
    }

    private static byte Byte(float v) => (byte)(255f * Math.Clamp(v, 0f, 1f));

    private static Vector3 Color(byte m, VoxelGrid grid) => m switch
    {
        BoxerAnatomy.Bone or BoxerAnatomy.HandBone => new(0.93f, 0.89f, 0.76f),
        BoxerAnatomy.Muscle or BoxerAnatomy.HandMuscle => new(0.62f, 0.16f, 0.14f),
        BoxerAnatomy.Artery => new(1f, 0.10f, 0.12f),
        BoxerAnatomy.Heart => new(0.85f, 0.05f, 0.18f),
        BoxerAnatomy.Lung => new(0.95f, 0.55f, 0.62f),
        BoxerAnatomy.Liver => new(0.50f, 0.18f, 0.10f),
        BoxerAnatomy.Gut => new(0.88f, 0.62f, 0.36f),
        BoxerAnatomy.Brain => new(0.93f, 0.68f, 0.70f),
        BoxerAnatomy.Cord => new(1f, 0.85f, 0.25f),
        _ => new(grid.Palette[m].Color.X, grid.Palette[m].Color.Y, grid.Palette[m].Color.Z),
    };
}
