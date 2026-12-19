using System.Numerics;
using Aigis.Foundation.Voxels;
using MiniRing.Voxels;

namespace MiniRing.Weapons;

/// <summary>
/// 解体現場の備え付け（docs/plans/STAGES_PLAN.md 段 S1c）の形: クレーンの鉄球と、コンクリート・れんがの壁。大きさは会場のファイルの値から作る
/// （<see cref="MiniRing.Venues.VenueSwing"/>・<see cref="MiniRing.Venues.VenueWall"/>）。材料は武器・拾える物と同じボクセルの材料のモデル。
/// </summary>
public static class SiteShapes
{
    /// <summary>れんが 1 段の高さ [セル]: れんが 2 セル ＋ 横目地 1 セル（5 cm のセルで 15 cm。実物の 1 段 7.5 cm の 2 倍: セルを細かくすると壁のセルが 8 倍になる近道）。</summary>
    public const int CourseCells = 3;

    /// <summary>れんが 1 個の長さ [セル]（縦目地を含む）: 5 セル（5 cm のセルで 25 cm。実物の長手 21 cm ＋ 目地 1 cm ほど）。</summary>
    public const int BrickCells = 5;

    /// <summary>鉄の球（半径 <paramref name="radius"/> [m]、セル <paramref name="cell"/> [m]）。中まで鉄（実物の鉄球は鋳鉄の塊）。</summary>
    public static VoxelGrid Ball(float radius, float cell)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(radius, 0f);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(cell, 0f);
        return new VoxelGrid(BoxerAnatomy.Palette, new Vector3(radius), cell, (p, _) => p.Length() <= radius ? BoxerAnatomy.Iron : (byte)0);
    }

    /// <summary>
    /// 壁の板（半分の大きさ <paramref name="half"/>: X が長さ・Y が高さ・Z が厚さ）。<paramref name="material"/> がれんが（<see cref="BoxerAnatomy.Brick"/>）なら
    /// 長手積み（段ごとに半分ずらす）の目地（<see cref="BoxerAnatomy.Mortar"/>）を入れる。それ以外は 1 つの材質で埋める。
    /// </summary>
    public static VoxelGrid Wall(Vector3 half, float cell, byte material)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(cell, 0f);
        return new VoxelGrid(BoxerAnatomy.Palette, half, cell, (p, _) =>
        {
            if (material != BoxerAnatomy.Brick)
            {
                return material;
            }

            var x = (int)MathF.Floor((p.X + half.X) / cell);
            var y = (int)MathF.Floor((p.Y + half.Y) / cell);
            var course = y / CourseCells;
            if (y % CourseCells == CourseCells - 1)
            {
                return BoxerAnatomy.Mortar; // 横目地
            }

            var shift = course % 2 == 0 ? 0 : BrickCells / 2;
            return (x + shift) % BrickCells == BrickCells - 1 ? BoxerAnatomy.Mortar : BoxerAnatomy.Brick; // 縦目地（段ごとに半分ずらす）
        });
    }
}
