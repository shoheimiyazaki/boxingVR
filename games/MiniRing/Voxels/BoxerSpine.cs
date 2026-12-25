using Aigis.Foundation.Voxels;

namespace MiniRing.Voxels;

/// <summary>脊髄が通る高さ（神経が体のどこまでを動かすか）。上から順に、下の高さはその上の高さが生きていてはじめて働く。</summary>
public enum CordLevel
{
    /// <summary>頸（首）。腕・息・首の筋を動かす。頭の下の端の、頸椎の中。</summary>
    Cervical,

    /// <summary>胸。胴の筋を動かす。胸の背骨の中。</summary>
    Thoracic,

    /// <summary>腰。腰・脚を動かす。腰の背骨の中。</summary>
    Lumbar,
}

/// <summary>
/// 首の骨（頸椎）と背骨の中の脊髄を、組み立てた部位の格子へ足す（<see cref="BoxerBody.BuildPartGrid"/> の最後。編集した頭・直した中身の
/// 外見のセルには触れず、中の肉・骨のセルの材質だけを置き換える。だから数も形も質量も変わらない）。
/// <list type="bullet">
/// <item>頭: 首（頭の箱の下の端、<see cref="NeckFirstRow"/> から <see cref="NeckRows"/> 段）に、頸椎（骨 <see cref="BoxerAnatomy.Bone"/>）を前後 2 本、
/// その間に脊髄（<see cref="BoxerAnatomy.Cord"/>）を 2 × 2 セル。</item>
/// <item>胸・腰: 背骨の柱（背中側の骨の柱）の真ん中を脊髄に置き換える（外の骨の柱は残る）。表面のセルは置き換えない（脊髄は皮膚の下）。</item>
/// </list>
/// </summary>
public static class BoxerSpine
{
    /// <summary>首の骨が始まる、頭の格子の下から数えた段（0 が箱の底。底の段は空、次の段は皮膚だけなので、骨は 2 段目から）。</summary>
    public const int NeckFirstRow = 2;

    /// <summary>首の骨・脊髄の段数。</summary>
    public const int NeckRows = 2;

    /// <summary>頭の中で、首が折れうる段（含む）。頭の骨は頭蓋の殻で、折れるのは首の細い所だけ。</summary>
    public static (int Low, int High) NeckSlices => (NeckFirstRow, NeckFirstRow + NeckRows - 1);

    /// <summary>その部位の脊髄の高さ（脊髄が無い部位は null）。</summary>
    public static CordLevel? LevelOf(BodyPartKind kind) => kind switch
    {
        BodyPartKind.Head => CordLevel.Cervical,
        BodyPartKind.Chest => CordLevel.Thoracic,
        BodyPartKind.Pelvis => CordLevel.Lumbar,
        _ => null,
    };

    /// <summary>
    /// 部位 <paramref name="kind"/> の格子に、頸椎・脊髄を置く（作った直後、削れる前に 1 度だけ）。胸・腰は、中身にもう脊髄がある格子（CT から作った体:
    /// 脊髄は CT の位置にある）には置かない（2 本目の脊髄を重ねて塗らない）。頭の首の段は頭の箱の下の端に置くゲームの作りで（CT の頭の部位は頭蓋の底より上
    /// なので、本物の頸椎はそこに写っていない）、いつも置く。
    /// </summary>
    public static void Place(BodyPartKind kind, VoxelGrid grid)
    {
        ArgumentNullException.ThrowIfNull(grid);
        switch (kind)
        {
            case BodyPartKind.Head:
                PlaceNeck(grid);
                break;
            case BodyPartKind.Chest or BodyPartKind.Pelvis when !HasCord(grid):
                PlaceCord(grid);
                break;
        }
    }

    private static bool HasCord(VoxelGrid grid)
    {
        for (var i = 0; i < grid.CellCount; i++)
        {
            if (grid.AtIndex(i) == BoxerAnatomy.Cord)
            {
                return true;
            }
        }

        return false;
    }

    private static void PlaceNeck(VoxelGrid grid)
    {
        var (nx, ny, nz) = grid.Dimensions;
        if (ny < NeckFirstRow + NeckRows + 4)
        {
            return;
        }

        var cx = nx / 2;
        var cz = nz * 4 / 10; // 首は頭の前後の真ん中より少し後ろ
        grid.Remap((c, material, surface) =>
        {
            if (surface || c.Y < NeckFirstRow || c.Y >= NeckFirstRow + NeckRows || c.X < cx - 1 || c.X > cx || c.Z < cz - 1 || c.Z > cz + 2
                || material is not (BoxerAnatomy.Bone or BoxerAnatomy.Muscle))
            {
                return material;
            }

            return c.Z == cz - 1 || c.Z == cz + 2 ? BoxerAnatomy.Bone : BoxerAnatomy.Cord;
        });
    }

    /// <summary>
    /// 頭の格子 <paramref name="grid"/>（作ったときの材質 <paramref name="original"/>）の頸動脈の位置（2026-12-16、出血のモデル。2026-12-25 に前へ移した）: 首の段ごとに、左右 1 つずつ、
    /// 頸椎の前の筋の前（体の前 = +Z）で気管の脇（真ん中の列の外）の肉のセル。首の段の肉ではいちばん前で、その先はあご。体の外までは正面から約 3.5〜4 cm、
    /// 斜め前から約 2〜4 cm（`NeckSectionProbe.DepthByDirection`。人の総頸動脈は約 2 cm、セルは 1.4 cm）。段は縦につながって 1 本の管になる。
    /// 前は頸椎の真横（首の芯。正面から 6〜9 cm）に 1 セルずつで、喉を斬られてもほとんど届かなかった。CT の頭の部位は頭蓋の底より上で首の動脈が写っていないので、
    /// 頸椎と同じくゲームの作りで決める。材質は肉のまま（動脈の材質で塗ると、当たりの形の分け方が変わり、傷の無い試合まで変わった）:
    /// 出血のモデル（<see cref="Vasculature"/>）だけが、ここの肉を頸動脈の壁として数える。首の段の無い格子なら空。
    /// </summary>
    public static IReadOnlyList<int> CarotidCells(VoxelGrid grid, ReadOnlySpan<byte> original)
    {
        ArgumentNullException.ThrowIfNull(grid);
        var (nx, ny, nz) = grid.Dimensions;
        if (ny < NeckFirstRow + NeckRows + 4)
        {
            return [];
        }

        var cz = nz * 4 / 10;
        var ahead = cz + 4; // 頸椎の前の面（PlaceNeck の cz + 2）から、椎骨の前の筋の 1 セルをはさんだ前。首の段の肉ではいちばん前（その先はあご）
        var chosen = new SortedDictionary<(int Y, bool Right), (int Off, int Aside, int Index)>();
        for (var i = 0; i < original.Length; i++)
        {
            var (x, y, z) = grid.Coordinates(i);
            var aside = Math.Abs((2 * x) - (nx - 1)); // 真ん中の面からの離れ（半セルの数）
            if (original[i] != BoxerAnatomy.Muscle || y < NeckFirstRow || y >= NeckFirstRow + NeckRows || z <= cz || aside < 2)
            {
                continue; // 真ん中の列は気管（左右の管がつながらない）
            }

            // その奥行きにいちばん近いセル、同じ奥行きなら気管からいちばん外のセル（上の段ほど外へ開く。外の皮膚は顔の層が持つ）。
            var candidate = (Off: Math.Abs(z - ahead), Aside: -aside, Index: i);
            var key = (y, (2 * x) > nx - 1);
            if (!chosen.TryGetValue(key, out var best) || candidate.CompareTo(best) < 0)
            {
                chosen[key] = candidate;
            }
        }

        return [.. chosen.Values.Select(c => c.Index)];
    }

    private static void PlaceCord(VoxelGrid grid)
    {
        var (nx, _, nz) = grid.Dimensions;
        var cx = nx / 2;
        var back = nz / 7; // 背骨の柱は背中側（体の奥行きの 1/7 のあたりから 2 セル）
        // 柱の幅が奇数なら真ん中の 1 列、偶数なら真ん中の 2 列。
        var wide = nx % 2 == 0;
        grid.Remap((c, material, surface) =>
            material == BoxerAnatomy.Bone && !surface && c.Z >= back && c.Z <= back + 1 && (c.X == cx || (wide && c.X == cx - 1))
                ? BoxerAnatomy.Cord
                : material);
    }
}
