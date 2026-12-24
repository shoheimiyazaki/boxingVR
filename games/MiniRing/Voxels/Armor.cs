using System.Numerics;
using Aigis.Foundation.Voxels;

namespace MiniRing.Voxels;

/// <summary>試合で着ける防具の種類（<see cref="BoxingCorners.Armor"/>）。</summary>
public enum ArmorKind
{
    /// <summary>着けない（トランクスと靴）。</summary>
    None,

    /// <summary>剣道の面・小手・胴・垂れと、道着・袴（素足）。</summary>
    Kendo,
}

/// <summary>
/// 防具と道着（docs/KENDO.md）: 裸の体の外側の 1 層（皮膚）の材質を、面・小手・胴・垂れ・道着の材質に替える。中身と形は裸と同じで、
/// 防ぐ力は材質の値（強さ・たわみ・密度）だけから出る。厚みを足さない近道は docs/DEBT.md「剣道の防具」。
/// </summary>
public sealed class Armor
{
    private readonly bool _red;

    private Armor(bool red) => _red = red;

    /// <summary>種類とコーナーの色から（着けなければ null）。</summary>
    public static Armor? Of(ArmorKind kind, bool red) => kind == ArmorKind.None ? null : new Armor(red);

    /// <summary>
    /// 作ったばかりの部位の格子に着せる。<paramref name="distalHigh"/> は体から遠い端が、腕の長さ方向（X）の大きい側か。
    /// 頭は外側の顔の層 <paramref name="face"/> に面を着ける（<paramref name="grid"/> は頭蓋骨と首の中だけなので、顔の層に覆われていない首の表だけ）。
    /// </summary>
    public void Wear(BodyPartKind kind, VoxelGrid grid, bool distalHigh, VoxelGrid? face)
    {
        ArgumentNullException.ThrowIfNull(grid);
        if (face is not null)
        {
            WearMen(face, grid);
            return;
        }

        var (nx, ny, nz) = grid.Dimensions;
        grid.Remap((c, material, surface) =>
        {
            if (!surface || material != BoxerAnatomy.Skin)
            {
                return material;
            }

            var n = new Vector3(Along(c.X, nx), Along(c.Y, ny), Along(c.Z, nz));
            return MaterialAt(kind, n, distalHigh);
        });
    }

    /// <summary>セルの中心の、箱の半径で割った位置（−1..1）。</summary>
    private static float Along(int index, int count) => (((index + 0.5f) / count) * 2f) - 1f;

    private byte MaterialAt(BodyPartKind kind, Vector3 n, bool distalHigh)
    {
        var shell = _red ? BoxerAnatomy.ArmorShellRed : BoxerAnatomy.ArmorShell;
        return kind switch
        {
            // 胸: 肩は面垂れ、前と脇は胴、背中は道着に目印のたすき（赤・白）。
            BodyPartKind.Chest when n.Y > 0.72f => BoxerAnatomy.ArmorPad,
            BodyPartKind.Chest when n.Z < -0.25f => MathF.Abs(MathF.Abs(n.X) - MathF.Abs(n.Y - 0.1f)) < 0.14f && MathF.Abs(n.X) < 0.6f
                ? _red ? BoxerAnatomy.RedTrunks : BoxerAnatomy.Waistband
                : BoxerAnatomy.Keikogi,
            BodyPartKind.Chest => shell,
            BodyPartKind.Abdomen => n.Z < -0.25f ? BoxerAnatomy.Keikogi : shell,
            // 腰: 前と脇は垂れ、後ろは袴。
            BodyPartKind.Pelvis => n.Z < -0.25f ? BoxerAnatomy.Keikogi : BoxerAnatomy.ArmorPad,
            // 前腕: 手首の側の 6 割は小手、肘の側は道着の袖。
            BodyPartKind.Forearm => (distalHigh ? n.X : -n.X) > -0.2f ? BoxerAnatomy.ArmorPad : BoxerAnatomy.Keikogi,
            BodyPartKind.UpperArm or BodyPartKind.Thigh => BoxerAnatomy.Keikogi,
            BodyPartKind.Shin => n.Y > -0.8f ? BoxerAnatomy.Keikogi : BoxerAnatomy.Skin, // 袴の裾から先は素足
            _ => BoxerAnatomy.Skin,
        };
    }

    /// <summary>面: 顔の層の外側の 1 層を面布団に、顔の前は面金（横の格子と真ん中の縦の金）に。目は面金の間から見えたまま（見えの量は目のセルが持つ）。</summary>
    private static void WearMen(VoxelGrid face, VoxelGrid head)
    {
        var (nx, ny, nz) = face.Dimensions;
        var (hx, hy, hz) = head.Dimensions;
        var (sx, sy, sz) = (nx / hx, ny / hy, nz / hz);
        bool Outside(int x, int y, int z) => x < 0 || y < 0 || z < 0 || x >= nx || y >= ny || z >= nz || (face.At(x, y, z) == 0 && head.At(x / sx, y / sy, z / sz) == 0);
        bool Outer(int x, int y, int z) => Outside(x - 1, y, z) || Outside(x + 1, y, z) || Outside(x, y - 1, z) || Outside(x, y + 1, z) || Outside(x, y, z - 1) || Outside(x, y, z + 1);
        face.Remap((c, material, _) =>
        {
            if (material is BoxerAnatomy.Eye or BoxerAnatomy.Pupil || !Outer(c.X, c.Y, c.Z))
            {
                return material;
            }

            var n = new Vector3(Along(c.X, nx), Along(c.Y, ny), Along(c.Z, nz));
            var front = n.Z > 0.3f && MathF.Abs(n.X) < 0.72f && n.Y is > -0.62f and < 0.6f;
            return front && (c.Y % 2 == 0 || Math.Abs((2 * c.X) + 1 - nx) <= 2) ? BoxerAnatomy.MenGrill : BoxerAnatomy.MenPad;
        });
    }
}
