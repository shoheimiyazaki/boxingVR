using System.Numerics;
using Aigis.Foundation.Voxels;

namespace MiniRing.Voxels;

/// <summary>
/// 頭の顔の層（F2、2026-11-19）: 頭の剛体に重ねる 2 つ目の格子（頭の箱と同じ箱を、14 mm の格子の <see cref="Subdivision"/> 倍の細かさ = 約 5 mm で分けたもの）。
/// 頭蓋骨の外（頭皮・顔の肉・目・鼻・唇・耳・髪・ひげ）は顔の層だけにあり、14 mm の頭の格子は頭蓋骨・脳・首の中（頸椎・脊髄・首の筋肉）だけを持つ
/// （同じものを 2 つの格子に持たない: CLAUDE.md §1.5）。顔の形は <see cref="FaceComposer"/> がキャラの <see cref="FaceSpec"/> から組み立てる。
/// <list type="bullet">
/// <item>14 mm の格子に残すセル: 脳・脊髄、首の段（<see cref="BoxerSpine.NeckSlices"/> の上の端まで）の筋肉と骨、頭蓋骨。ただし頭蓋骨のうち、
/// 組み立てた顔の目（白目・瞳）と重なる所（眼窩）と、脳に面していない（脳を包む殻ではない）もので組み立てた顔の外に出る所は抜く（顔の形に合わせる）。
/// 脳は 1 セルも動かさない（意識のモデルの量が変わらない）。</item>
/// <item>顔の層 = 組み立てた顔 ∪ 残したセルを 1 セル（約 5 mm）包む皮膚 − 残したセルと重なる所。組み立てた顔が頭蓋骨より狭い所でも、骨はいつも皮膚の下にある。</item>
/// <item>材質: 髪・眉 → 髪、白目 → 目、瞳 → 黒目、唇 → 唇、それ以外（皮膚・影・鼻の穴・そばかす・無精ひげ…）→ 皮膚。強さ・密度は 14 mm の同じ材質と同じ。色の違いは <see cref="FaceCellColors"/>（見た目だけ）。</item>
/// </list>
/// </summary>
public static class FaceLayer
{
    /// <summary>顔の層のセルが、14 mm の頭の格子の 1 セルを各軸で何個に分けるか（14 mm → 約 5 mm。顔の形は実寸の式なので、ここを変えても形は同じで細かさだけが変わる）。</summary>
    public const int Subdivision = 3;

    /// <summary>顔の層の 1 セルの体積の、14 mm の頭の格子の 1 セルに対する比（質量と、削る量の物差し）。</summary>
    public const float CellVolumeRatio = 1f / (Subdivision * Subdivision * Subdivision);

    /// <summary>
    /// 作った頭の格子 <paramref name="head"/>（14 mm、顔の色の表）を、頭蓋骨の中（<c>Inner</c>: 同じ箱・同じ細かさ）と、顔の層（<c>Face</c>: 同じ箱を
    /// <see cref="Subdivision"/> 倍の細かさで、<paramref name="spec"/> の顔を組み立てて頭蓋骨の外だけを置いたもの）に分ける。色の表は <paramref name="head"/> のもの。
    /// </summary>
    public static (VoxelGrid Inner, VoxelGrid Face) Split(VoxelGrid head, FaceSpec spec, FacePartLibrary? library = null)
    {
        var built = Build(head, spec, library);
        return (built.Inner, built.Face);
    }

    /// <summary>
    /// <see cref="Split"/> と、顔の層の見た目の色（<see cref="FaceCellColors"/>: 組み立てた顔の材質ごとの色 <see cref="FacePalette"/>。影・眉・唇・鼻の穴の縁・
    /// そばかす・無精ひげ・白目の色の違いは、体の材質（皮膚・髪・目…）を変えずに色だけで描く）。
    /// </summary>
    public static (VoxelGrid Inner, VoxelGrid Face, FaceCellColors Colors) Build(VoxelGrid head, FaceSpec spec, FacePartLibrary? library = null)
        => Build(head, spec, Subdivision, library);

    /// <summary>細かさを変えて作る（見た目・速さを比べる道具用。試合は <see cref="Subdivision"/>）。</summary>
    internal static (VoxelGrid Inner, VoxelGrid Face, FaceCellColors Colors) Build(VoxelGrid head, FaceSpec spec, int subdivision, FacePartLibrary? library = null)
    {
        ArgumentNullException.ThrowIfNull(head);
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentOutOfRangeException.ThrowIfLessThan(subdivision, 1);
        var (hx, hy, hz) = head.Dimensions;
        var (nx, ny, nz) = (hx * subdivision, hy * subdivision, hz * subdivision);
        var composed = FaceComposer.Compose(spec, nx, ny, nz, library);
        int HeadIndex(int x, int y, int z) => x + (hx * (y + (hy * z)));
        int Index(int x, int y, int z) => x + (nx * (y + (ny * z)));

        // 1. 14 mm の格子に残すセル。
        var keep = new bool[hx * hy * hz];
        for (var z = 0; z < hz; z++)
        {
            for (var y = 0; y < hy; y++)
            {
                for (var x = 0; x < hx; x++)
                {
                    keep[HeadIndex(x, y, z)] = Keeps(head, composed, subdivision, x, y, z);
                }
            }
        }

        var inner = new VoxelGrid(head.Palette, head.HalfExtents, head.Dimensions, (p, _) =>
        {
            var (x, y, z) = CellOf(p, head.HalfExtents, head.CellSize, hx, hy, hz);
            return keep[HeadIndex(x, y, z)] ? head.At(x, y, z) : (byte)0;
        });

        // 2. 顔の層: 組み立てた顔と、残したセルを包む 1 層の皮膚から、残したセルの所を除く。
        bool Kept(int x, int y, int z) => keep[HeadIndex(x / subdivision, y / subdivision, z / subdivision)];
        bool TouchesKept(int x, int y, int z)
        {
            for (var dz = -1; dz <= 1; dz++)
            {
                for (var dy = -1; dy <= 1; dy++)
                {
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        var (ax, ay, az) = (x + dx, y + dy, z + dz);
                        if (ax >= 0 && ay >= 0 && az >= 0 && ax < nx && ay < ny && az < nz && Kept(ax, ay, az))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        var cells = new byte[nx * ny * nz];
        var shaped = new FaceMaterial[cells.Length];
        for (var z = 0; z < nz; z++)
        {
            for (var y = 0; y < ny; y++)
            {
                for (var x = 0; x < nx; x++)
                {
                    if (Kept(x, y, z))
                    {
                        continue; // 頭蓋骨・脳・首の中は 14 mm の格子だけが持つ
                    }

                    var i = Index(x, y, z);
                    shaped[i] = composed.Cells[i];
                    if (shaped[i] == FaceMaterial.Empty && TouchesKept(x, y, z))
                    {
                        // 組み立てた顔の外に出た中身を包む 1 層: いちばん近い顔の面と同じ物（髪の下なら髪、肌の所なら肌。肌に決め打ちすると、髪の中に地肌が出た）。
                        shaped[i] = NearestSurface(composed, x, y, z);
                    }

                    cells[i] = MaterialOf(shaped[i]);
                }
            }
        }

        // 3. 皮膚の下は肉: 顔の層の皮膚のうち、辺まで含めた 18 方向のどれも空でない（顔の層か頭蓋骨の中のセルに囲まれた）ものは筋肉（外の 1 層だけが皮膚。
        //    面の 6 方向だけで見ると、斜めの段の角から下の肉がのぞく）。
        bool Filled(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < nx && y < ny && z < nz && (cells[Index(x, y, z)] != 0 || Kept(x, y, z));
        var flesh = new List<int>();
        for (var z = 0; z < nz; z++)
        {
            for (var y = 0; y < ny; y++)
            {
                for (var x = 0; x < nx; x++)
                {
                    if (cells[Index(x, y, z)] == BoxerAnatomy.Skin && Neighbours.All(n => Filled(x + n.X, y + n.Y, z + n.Z)))
                    {
                        flesh.Add(Index(x, y, z));
                    }
                }
            }
        }

        foreach (var i in flesh)
        {
            cells[i] = BoxerAnatomy.Muscle;
        }

        var faceCell = 2f * head.HalfExtents / new Vector3(nx, ny, nz);
        var face = new VoxelGrid(head.Palette, head.HalfExtents, (nx, ny, nz), (p, _) =>
        {
            var (x, y, z) = CellOf(p, head.HalfExtents, faceCell, nx, ny, nz);
            return cells[Index(x, y, z)];
        });

        // 4. 見た目の色: 表に見えるセル（筋肉でない）の色を、組み立てた顔の材質の色（FacePalette）にする。包む皮膚（組み立てた顔の外）は肌の色。
        var colorsOf = FacePalette.Resolve(spec);
        var colors = new Vector4[cells.Length];
        for (var i = 0; i < cells.Length; i++)
        {
            if (cells[i] is 0 or BoxerAnatomy.Muscle)
            {
                continue;
            }

            colors[i] = new Vector4(colorsOf.TryGetValue(shaped[i], out var c) ? c : colorsOf[FaceMaterial.Skin], 1f);
        }

        return (inner, face, new FaceCellColors(colors, (byte[])cells.Clone()));
    }

    /// <summary>
    /// 顔 <paramref name="spec"/> の肌・髪・瞳の色（あれば）で、体の見た目 <paramref name="look"/> の色を置き換える（顔と首・体の肌の色をそろえる。見た目だけ）。
    /// </summary>
    public static FaceLook LookWith(FaceLook look, FaceSpec spec)
    {
        ArgumentNullException.ThrowIfNull(look);
        ArgumentNullException.ThrowIfNull(spec);
        return look with { Skin = spec.Skin ?? look.Skin, Hair = spec.Hair ?? look.Hair, Pupil = spec.Iris ?? look.Pupil };
    }

    /// <summary>
    /// 14 mm の頭の格子のセル (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) を、その格子に残すか（頭蓋骨・首の中か）。
    /// 脳・脊髄はいつも残す。首の段（<see cref="BoxerSpine.NeckSlices"/> まで）の組織と、頭の骨は、組み立てた顔の<b>中にすっかり入っている</b>セルだけを残す:
    /// 外の形はすべて顔の層の細かいセルが持つ。一部でも外へ出た粗いセルを残すと、それを包む皮膚があご・首の段差（ボコボコ）になった（2026-12-25）。
    /// 目の入る所（眼窩）の骨も抜く（作った頭と同じく、目の奥はすぐ脳）。
    /// </summary>
    private static bool Keeps(VoxelGrid head, FaceVolume composed, int subdivision, int x, int y, int z)
    {
        var material = head.At(x, y, z);
        if (material is BoxerAnatomy.Brain or BoxerAnatomy.Cord)
        {
            return true;
        }

        var neck = y <= BoxerSpine.NeckSlices.High && material is (BoxerAnatomy.Bone or BoxerAnatomy.Muscle or BoxerAnatomy.Skin);
        if (!neck && material != BoxerAnatomy.Bone)
        {
            return false; // 頭の皮膚・顔の筋肉・目・髪・唇は顔の層へ
        }

        // 首の組織は、外にもう 1 セルの皮膚が要る（面にちょうど触れる粗いセルを残すと、それを包む皮膚が 1 セル浮いて見える）。頭蓋骨は薄い頭皮の下まで残す。
        var margin = neck ? 1 : 0;
        for (var dz = -margin; dz < subdivision + margin; dz++)
        {
            for (var dy = -margin; dy < subdivision + margin; dy++)
            {
                for (var dx = -margin; dx < subdivision + margin; dx++)
                {
                    var (ax, ay, az) = ((x * subdivision) + dx, (y * subdivision) + dy, (z * subdivision) + dz);
                    if (ax < 0 || ay < 0 || az < 0 || ax >= composed.Nx || ay >= composed.Ny || az >= composed.Nz
                        || (((ay + 0.5f) * 2f / composed.Ny) - 1f) * FaceDesign.HalfHeight < HeadShape.NeckBottom)
                    {
                        continue; // 首の下の端: 体の首とつながる所（ここの空は首の外ではない。捨てると首の下の段の肉が無くなり、首が折れただけで頭が落ちる）
                    }

                    if (composed.At(ax, ay, az)
                        is FaceMaterial.Empty or FaceMaterial.Nostril or FaceMaterial.White or FaceMaterial.Iris or FaceMaterial.Pupil)
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    /// <summary>組み立てた顔の、(x, y, z) にいちばん近い詰まったセルの材質（同じ近さなら番号の小さい方。無ければ皮膚）。</summary>
    private static FaceMaterial NearestSurface(FaceVolume composed, int x, int y, int z)
    {
        var best = (Distance: int.MaxValue, Material: FaceMaterial.Skin);
        for (var reach = 1; reach <= 4 && best.Distance == int.MaxValue; reach++)
        {
            for (var dz = -reach; dz <= reach; dz++)
            {
                for (var dy = -reach; dy <= reach; dy++)
                {
                    for (var dx = -reach; dx <= reach; dx++)
                    {
                        var (ax, ay, az) = (x + dx, y + dy, z + dz);
                        var distance = (dx * dx) + (dy * dy) + (dz * dz);
                        if (ax < 0 || ay < 0 || az < 0 || ax >= composed.Nx || ay >= composed.Ny || az >= composed.Nz || distance >= best.Distance)
                        {
                            continue;
                        }

                        if (composed.At(ax, ay, az) is not FaceMaterial.Empty and var material)
                        {
                            best = (distance, material);
                        }
                    }
                }
            }
        }

        return best.Material;
    }

    /// <summary>面と辺で隣り合う 18 方向。</summary>
    private static readonly (int X, int Y, int Z)[] Neighbours =
    [
        (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1),
        (1, 1, 0), (1, -1, 0), (-1, 1, 0), (-1, -1, 0), (1, 0, 1), (1, 0, -1), (-1, 0, 1), (-1, 0, -1), (0, 1, 1), (0, 1, -1), (0, -1, 1), (0, -1, -1),
    ];

    /// <summary>
    /// 組み立てた顔の材質 → 体の材質（<see cref="BoxerAnatomy"/>）。空は空気。鼻の穴は皮膚（暗い色だけ: 1 セルの穴にすると奥の鼻の骨が見えた）。ここに無い材質（影・そばかす・無精ひげなど、皮膚の上の
    /// 色の違いだけの物。部品の表に後から足した物を含む）は皮膚（強さ・密度は皮膚、色の違いは今は描かない: docs/DEBT.md「顔の層」）。
    /// </summary>
    public static byte MaterialOf(FaceMaterial material) => material switch
    {
        FaceMaterial.Empty => 0,
        FaceMaterial.Hair or FaceMaterial.HairDark or FaceMaterial.HairLight or FaceMaterial.Brow => BoxerAnatomy.Hair,
        FaceMaterial.White => BoxerAnatomy.Eye,
        FaceMaterial.Iris or FaceMaterial.Pupil => BoxerAnatomy.Pupil,
        FaceMaterial.Lip or FaceMaterial.MouthLine => BoxerAnatomy.Lip,
        _ => BoxerAnatomy.Skin,
    };

    private static (int X, int Y, int Z) CellOf(Vector3 p, Vector3 half, Vector3 cell, int nx, int ny, int nz)
    {
        var c = (p + half) / cell;
        return (Math.Clamp((int)c.X, 0, nx - 1), Math.Clamp((int)c.Y, 0, ny - 1), Math.Clamp((int)c.Z, 0, nz - 1));
    }
}

/// <summary>
/// 顔の層のセルごとの見た目の色（見た目だけ。試合の計算・チェックサムには使わない）。<see cref="Color"/> の W が 0 のセルは材質の色のまま。
/// 作ったときの材質（<see cref="Material"/>）と今の材質が違うセル（削れて押し込まれた所）も材質の色。
/// </summary>
public sealed record FaceCellColors(Vector4[] Color, byte[] Material)
{
    /// <summary>色の W（0.5〜1 未満 = 明るい面）をそのまま使う（多足の体色の発光）。偽なら材質の W。</summary>
    public bool OwnBrightness { get; init; }

    /// <summary>体 <paramref name="from"/> から分かれた破片 <paramref name="piece"/> の格子へ、同じ場所のセルの色を写す（分かれた直後に呼ぶ: 2 つの格子はまだ重なっている）。</summary>
    internal FaceCellColors Carry(Aigis.Physics.Voxels.VoxelBody from, Aigis.Physics.Voxels.VoxelBody piece)
    {
        var (source, target) = (from.Grid, piece.Grid);
        Matrix4x4.Invert(from.GridToWorld(), out var toSource);
        var transform = piece.GridToWorld() * toSource;
        var colors = new Vector4[target.CellCount];
        var materials = new byte[target.CellCount];
        for (var i = 0; i < target.CellCount; i++)
        {
            var (x, y, z) = target.Coordinates(i);
            if (target.AtIndex(i) != 0 && source.CellAt(Vector3.Transform(target.CellCenter(x, y, z), transform)) is var j and >= 0)
            {
                (colors[i], materials[i]) = (Color[j], Material[j]);
            }
        }

        return new FaceCellColors(colors, materials) { OwnBrightness = OwnBrightness };
    }

    /// <summary>セル <paramref name="index"/>（材質 <paramref name="material"/>）の色。決まった色が無ければ null。</summary>
    public Vector4? At(int index, byte material) => index >= 0 && index < Color.Length && Color[index].W > 0f && Material[index] == material ? Color[index] : null;
}
