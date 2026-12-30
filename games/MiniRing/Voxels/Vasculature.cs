using Aigis.Foundation.Voxels;

namespace MiniRing.Voxels;

/// <summary>
/// 血管の地図（2026-12-16、出血のモデル。docs/VOXEL_DAMAGE.md「出血と脳の酸素」）: 見えている体（ボクセル）のうち、出血と脳の血流に効くのは
/// 「切れた動脈」と「臓器の残り」だけ。ここはそれをボクセルから読む口で、血の量・血圧・意識へつなぐのは <see cref="Fighter"/>（Circulation）。
/// <list type="bullet">
/// <item>動脈の開き（<see cref="OpenFraction"/>）: 部位の動脈をつながった管に分け、管ごとに、管がいちばん長く伸びた軸で薄切りにして、いちばん多く失った薄切りの
/// 失った割合を取る（<see cref="Openings"/>）。管は直列に血を通すので、どこか 1 か所が断たれれば、そこから血が出る（脊髄の
/// <see cref="BoxerBody.CordFunction"/> と同じ形）。部位の動脈が養う流れは、管の断面^1.5（Murray の法則）の比で管に分ける: 細い枝の傷は細い出血。
/// 骨が断たれて先が破片へ移った部位は、移ったセルも失った数に入る（切り株の動脈が開いている）。</item>
/// <item>組織の血の流れ（<see cref="TissueFlow"/>）: 部位の作ったときのセルの、材質ごとの安静の灌流（<see cref="PerfusionOf"/>）× 質量の和 [m³/s]。
/// 動脈の太さ（出血の速さ）は、その動脈が養う下流の組織の流れから決まる（Murray の法則、<see cref="Fighter"/> 側）。</item>
/// </list>
/// 試合の計算に使う（決定的: セルの数と作ったときの材質だけから決まる）。
/// </summary>
public sealed class Vasculature
{
    private readonly Dictionary<VoxelPart, Artery> _arteries = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// 部位の動脈: つながった管（26 近傍でつながった動脈のセル）ごとの薄切り（作ったときに動脈だったセルの番号）と、管の重み（Murray の法則で流れ ∝ 断面^1.5。
    /// 断面はいちばん太い薄切りのセルの数）、開きの値の控え（格子の版ごと）。
    /// </summary>
    private sealed class Artery(Tube[] tubes)
    {
        public Tube[] Tubes { get; } = tubes;
        public int Version { get; set; } = -1;
        public float[] Open { get; } = new float[tubes.Length];

        /// <summary>管ごとの流れの割合と開き（<see cref="Openings"/> が渡す物。毎歩読まれるので、開きを数え直したときだけ書き直す）。</summary>
        public (float Share, float Open)[] Openings { get; } = new (float, float)[tubes.Length];

        public float TotalWeight { get; } = tubes.Sum(t => t.Weight);
    }

    private sealed record Tube(int[][] Slices, float Weight)
    {
        /// <summary>管の壁のセルの番号（薄切りをまとめて番号の順）。</summary>
        public int[] Walls { get; } = [.. Slices.SelectMany(slice => slice).Order()];

        public int Cells => Slices.Sum(slice => slice.Length);

        public int Thickest => Slices.Max(slice => slice.Length);
    }

    /// <summary>調べもの用の管の形: セルの数・薄切りの数・いちばん太い薄切りのセルの数・部位の動脈の流れに占める割合。</summary>
    public readonly record struct TubeShape(int Cells, int Slices, int Thickest, float Share);

    private Vasculature()
    {
    }

    /// <summary>
    /// 部位のセルが、骨が断たれて分かれた先（肉でぶら下がる・骨がつながった破片）へ移っても、まだ体とつながってそこにあるか（部位, 作ったときのセルの番号）。
    /// 真なら、その動脈の壁は失っていない（骨だけが折れてぶら下がる腕の動脈は、肉の中でつながっている）。null なら移ったセルはみな失ったもの。
    /// </summary>
    public Func<VoxelPart, int, bool>? HeldElsewhere { get; set; }

    /// <summary>部位の格子の外（分かれた破片）を見る必要があるか（真なら、開きの控えを使わずに毎回数える: 破片やつながりは部位の格子の版を変えない）。</summary>
    public Func<VoxelPart, bool>? LooksElsewhere { get; set; }

    /// <summary>体 <paramref name="body"/> の動脈を、作ったときの材質から読む（作った直後、削れる前に 1 度）。動脈の無い体なら空の地図。</summary>
    public static Vasculature Of(BoxerBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var map = new Vasculature();
        foreach (var part in body.Parts)
        {
            var original = body.OriginalMaterials(part).Span;
            var carotids = part.Kind == BodyPartKind.Head ? BoxerSpine.CarotidCells(part.Body.Grid, original) : [];
            if (ReadArtery(part.Body.Grid, original, carotids) is { } artery)
            {
                map._arteries[part] = artery;
            }
        }

        return map;
    }

    /// <summary>部位 <paramref name="part"/> に動脈があるか。</summary>
    public bool HasArtery(VoxelPart part) => _arteries.ContainsKey(part);

    /// <summary>部位 <paramref name="part"/> の作ったときのセル <paramref name="index"/> が、今は失われているか（格子に無く、肉でつながった破片にも残っていない）。</summary>
    public bool Lost(VoxelPart part, int index)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.Body.Grid.AtIndex(index) == 0 && !(HeldElsewhere is { } held && LooksElsewhere?.Invoke(part) == true && held(part, index));
    }

    /// <summary>部位 <paramref name="part"/> の動脈の壁のセルの番号（作ったときの位置。調べもの・傷を入れるテスト用）。</summary>
    public IEnumerable<int> CellsOf(VoxelPart part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return _arteries.TryGetValue(part, out var artery) ? artery.Tubes.SelectMany(t => t.Slices.SelectMany(slice => slice)).Order() : [];
    }

    /// <summary>部位 <paramref name="part"/> の動脈の管の形（調べもの用）。</summary>
    public IEnumerable<TubeShape> TubesOf(VoxelPart part)
    {
        ArgumentNullException.ThrowIfNull(part);
        if (!_arteries.TryGetValue(part, out var artery))
        {
            yield break;
        }

        var total = artery.Tubes.Sum(t => t.Weight);
        foreach (var tube in artery.Tubes)
        {
            yield return new TubeShape(tube.Cells, tube.Slices.Length, tube.Thickest, tube.Weight / total);
        }
    }

    /// <summary>
    /// 部位 <paramref name="part"/> の動脈の管ごとの、流れに占める割合（Murray の法則: 断面^1.5 の比）と開き（0..1: いちばん多く失った薄切りの、失った割合）。
    /// 動脈の無い部位は空。格子が変わったときだけ数え直す。
    /// </summary>
    public ReadOnlySpan<(float Share, float Open)> Openings(VoxelPart part)
    {
        ArgumentNullException.ThrowIfNull(part);
        if (!_arteries.TryGetValue(part, out var artery))
        {
            return [];
        }

        Refresh(part, artery);
        return artery.Openings;
    }

    /// <summary>部位 <paramref name="part"/> の動脈の管の数（動脈の無い部位は 0）。</summary>
    public int TubeCount(VoxelPart part) => _arteries.TryGetValue(part, out var artery) ? artery.Tubes.Length : 0;

    /// <summary>部位 <paramref name="part"/> の <paramref name="tube"/> 番目の管の、流れに占める割合と開き（<see cref="Openings"/> の 1 本分）。</summary>
    public (float Share, float Open) Opening(VoxelPart part, int tube)
    {
        ArgumentNullException.ThrowIfNull(part);
        var artery = _arteries[part];
        Refresh(part, artery);
        return (artery.Tubes[tube].Weight / artery.Tubes.Sum(t => t.Weight), artery.Open[tube]);
    }

    /// <summary>部位 <paramref name="part"/> の <paramref name="tube"/> 番目の管の壁のセルの番号（作ったときの位置）。</summary>
    public IReadOnlyList<int> CellsOf(VoxelPart part, int tube)
    {
        ArgumentNullException.ThrowIfNull(part);
        return _arteries[part].Tubes[tube].Walls;
    }

    /// <summary>
    /// 部位 <paramref name="part"/> の動脈の開き（0..1）: 管ごとの開きを、管の流れの割合で重み付けした和。左右の頸動脈の片方が断たれれば 0.5。動脈の無い部位は 0。
    /// </summary>
    public float OpenFraction(VoxelPart part)
    {
        var open = 0f;
        foreach (var (share, tubeOpen) in Openings(part))
        {
            open += share * tubeOpen;
        }

        return open;
    }

    private void Refresh(VoxelPart part, Artery artery)
    {
        var grid = part.Body.Grid;
        var elsewhere = HeldElsewhere is not null && LooksElsewhere?.Invoke(part) == true;
        if (artery.Version == grid.Version && !elsewhere)
        {
            return;
        }

        for (var i = 0; i < artery.Tubes.Length; i++)
        {
            var worst = 0f;
            foreach (var slice in artery.Tubes[i].Slices)
            {
                var left = 0;
                foreach (var index in slice)
                {
                    // 削れて空いたセル（破片へ移ったセルを含む）が失った壁。肉でつながった破片へ移って残っているセルは、まだ壁。
                    left += grid.AtIndex(index) != 0 || (elsewhere && HeldElsewhere!(part, index)) ? 1 : 0;
                }

                worst = MathF.Max(worst, 1f - ((float)left / slice.Length));
            }

            artery.Open[i] = worst;
            artery.Openings[i] = (artery.Tubes[i].Weight / artery.TotalWeight, worst);
        }

        artery.Version = grid.Version;
    }

    /// <summary>
    /// 作ったときの材質 <paramref name="original"/> の格子 <paramref name="grid"/> の、組織の安静の血の流れ [m³/s]: セルごとに 材質の密度 × セルの体積 × 灌流（<see cref="PerfusionOf"/>）の和。
    /// <paramref name="only"/> を渡すと、その材質のセルだけを数える（臓器の流れ）。
    /// </summary>
    public static float TissueFlow(VoxelGrid grid, ReadOnlySpan<byte> original, byte? only = null)
    {
        ArgumentNullException.ThrowIfNull(grid);
        var volume = grid.CellSize.X * grid.CellSize.Y * grid.CellSize.Z;
        var palette = grid.Palette;
        var flow = 0.0;
        for (var i = 0; i < original.Length; i++)
        {
            var m = original[i];
            if (m == 0 || (only is { } o && m != o))
            {
                continue;
            }

            var density = palette[m].Mechanics?.Density ?? 0f;
            flow += density * volume * PerfusionOf(m);
        }

        return (float)flow;
    }

    /// <summary>
    /// 材質 <paramref name="material"/> の組織の、安静の灌流 [m³/(kg·s)]（組織 1 kg に流れ込む血の速さ）。教科書の値（Guyton と Hall の臓器の血流の表、
    /// ml/(100 g·分)）: 脳 55・心筋 80・肝臓 25（肝動脈だけ。門脈の流れは腸から出た血で、二重に数えない。門脈の低い圧の出血は数えない）・
/// 腸（CT の体では腎臓・脾臓・胃も腸の材質。腹の臓器への流れは心拍出の 4 割ほどで、腸の材質の 3.5 kg に配ると）60・肺の気管支の動脈 5
    /// （肺の血の大半は肺の循環で、体の動脈から流れない）・骨格筋 4（安静）・皮膚 10・骨 3・脊髄 20・目 50・動脈の壁 4。体の組織でない物（服・グローブ・武器・髪）は 0。
    /// 手の組織（物性だけ木の値）は皮膚・筋・骨の値。
    /// </summary>
    public static float PerfusionOf(byte material) => material switch
    {
        BoxerAnatomy.Brain => PerMinute(55f),
        BoxerAnatomy.Heart => PerMinute(80f),
        BoxerAnatomy.Liver => PerMinute(25f),
        BoxerAnatomy.Gut => PerMinute(60f),
        BoxerAnatomy.Lung => PerMinute(5f),
        BoxerAnatomy.Muscle or BoxerAnatomy.HandMuscle or BoxerAnatomy.Artery => PerMinute(4f),
        BoxerAnatomy.Skin or BoxerAnatomy.JointSkin or BoxerAnatomy.HandSkin or BoxerAnatomy.Lip => PerMinute(10f),
        BoxerAnatomy.Bone or BoxerAnatomy.HandBone => PerMinute(3f),
        BoxerAnatomy.Cord => PerMinute(20f),
        BoxerAnatomy.Eye or BoxerAnatomy.Pupil => PerMinute(50f),
        _ => 0f,
    };

    /// <summary>ml/(100 g·分) → m³/(kg·s)。</summary>
    private static float PerMinute(float mlPer100gPerMinute) => mlPer100gPerMinute * 1e-6f * 10f / 60f;

    private static Artery? ReadArtery(VoxelGrid grid, ReadOnlySpan<byte> original, IReadOnlyList<int> extra)
    {
        var cells = new List<(int Index, int X, int Y, int Z)>();
        var marked = new HashSet<int>(extra);
        for (var i = 0; i < original.Length; i++)
        {
            if (original[i] == BoxerAnatomy.Artery || marked.Contains(i))
            {
                var (x, y, z) = grid.Coordinates(i);
                cells.Add((i, x, y, z));
            }
        }

        if (cells.Count == 0)
        {
            return null;
        }

        // つながった管に分ける（26 近傍。左右の頸動脈・腰の左右の腸骨動脈は別の管）。
        var at = cells.ToDictionary(c => (c.X, c.Y, c.Z));
        var seen = new HashSet<(int, int, int)>();
        var tubes = new List<Tube>();
        foreach (var start in cells)
        {
            if (!seen.Add((start.X, start.Y, start.Z)))
            {
                continue;
            }

            var tube = new List<(int Index, int X, int Y, int Z)> { start };
            for (var k = 0; k < tube.Count; k++)
            {
                var (_, x, y, z) = tube[k];
                for (var dz = -1; dz <= 1; dz++)
                {
                    for (var dy = -1; dy <= 1; dy++)
                    {
                        for (var dx = -1; dx <= 1; dx++)
                        {
                            var key = (x + dx, y + dy, z + dz);
                            if (at.TryGetValue(key, out var next) && seen.Add(key))
                            {
                                tube.Add(next);
                            }
                        }
                    }
                }
            }

            tubes.Add(TubeOf(tube));
        }

        return new Artery([.. tubes]);
    }

    /// <summary>1 本の管を、管がいちばん長く伸びた格子の軸（腕・脚は長さ、胴の大動脈と首の頸動脈は縦）で薄切りにする。</summary>
    private static Tube TubeOf(List<(int Index, int X, int Y, int Z)> cells)
    {
        var extent = new[]
        {
            cells.Max(c => c.X) - cells.Min(c => c.X),
            cells.Max(c => c.Y) - cells.Min(c => c.Y),
            cells.Max(c => c.Z) - cells.Min(c => c.Z),
        };
        var axis = extent[0] >= extent[1] && extent[0] >= extent[2] ? 0 : extent[1] >= extent[2] ? 1 : 2;
        var slices = cells
            .GroupBy(c => axis == 0 ? c.X : axis == 1 ? c.Y : c.Z)
            .OrderBy(g => g.Key)
            .Select(g => g.OrderBy(c => c.Index).Select(c => c.Index).ToArray())
            .ToArray();
        var thickest = slices.Max(slice => slice.Length);
        return new Tube(slices, MathF.Pow(thickest, 1.5f));
    }
}
