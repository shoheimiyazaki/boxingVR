using Aigis.Foundation.Voxels;

namespace MiniRing.Voxels;

/// <summary>
/// 血管の地図（2026-12-16、出血のモデル。docs/VOXEL_DAMAGE.md「出血と脳の酸素」）: 見えている体（ボクセル）のうち、出血と脳の血流に効くのは
/// 「切れた動脈」と「臓器の残り」だけ。ここはそれをボクセルから読む口で、血の量・血圧・意識へつなぐのは <see cref="Fighter"/>（Circulation）。
/// <list type="bullet">
/// <item>動脈の開き（<see cref="OpenFraction"/>）: 部位の動脈をつながった管に分け、管ごとに、管がいちばん長く伸びた軸で薄切りにして、いちばん多く失った薄切りの
/// 失った割合を取り、管の流れ（断面^1.5）で重み付けして平均する。管は直列に血を通すので、どこか 1 か所が断たれれば、そこから血が出る（脊髄の
/// <see cref="BoxerBody.CordFunction"/> と同じ形）。左右の頸動脈の片方が断たれれば 0.5。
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
        public float Open { get; set; }
    }

    private sealed record Tube(int[][] Slices, float Weight);

    private Vasculature()
    {
    }

    /// <summary>体 <paramref name="body"/> の動脈を、作ったときの材質から読む（作った直後、削れる前に 1 度）。動脈の無い体なら空の地図。</summary>
    public static Vasculature Of(BoxerBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var map = new Vasculature();
        foreach (var part in body.Parts)
        {
            if (ReadArtery(part.Body.Grid, body.OriginalMaterials(part).Span) is { } artery)
            {
                map._arteries[part] = artery;
            }
        }

        return map;
    }

    /// <summary>部位 <paramref name="part"/> に動脈があるか。</summary>
    public bool HasArtery(VoxelPart part) => _arteries.ContainsKey(part);

    /// <summary>
    /// 部位 <paramref name="part"/> の動脈の開き（0..1）: いちばん多く失った薄切りの、失った割合。無傷で 0、どこかの薄切りの動脈が全部失われていれば 1。
    /// 動脈の無い部位は 0。格子が変わったときだけ数え直す。
    /// </summary>
    public float OpenFraction(VoxelPart part)
    {
        ArgumentNullException.ThrowIfNull(part);
        if (!_arteries.TryGetValue(part, out var artery))
        {
            return 0f;
        }

        var grid = part.Body.Grid;
        if (artery.Version == grid.Version)
        {
            return artery.Open;
        }

        var open = 0f;
        var weight = 0f;
        foreach (var tube in artery.Tubes)
        {
            var worst = 0f;
            foreach (var slice in tube.Slices)
            {
                var left = 0;
                foreach (var index in slice)
                {
                    left += grid.AtIndex(index) == BoxerAnatomy.Artery ? 1 : 0;
                }

                worst = MathF.Max(worst, 1f - ((float)left / slice.Length));
            }

            open += tube.Weight * worst;
            weight += tube.Weight;
        }

        var worstOpen = weight > 0f ? open / weight : 0f;
        artery.Version = grid.Version;
        artery.Open = worstOpen;
        return worstOpen;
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
        BoxerAnatomy.Skin or BoxerAnatomy.HandSkin or BoxerAnatomy.Lip => PerMinute(10f),
        BoxerAnatomy.Bone or BoxerAnatomy.HandBone => PerMinute(3f),
        BoxerAnatomy.Cord => PerMinute(20f),
        BoxerAnatomy.Eye or BoxerAnatomy.Pupil => PerMinute(50f),
        _ => 0f,
    };

    /// <summary>ml/(100 g·分) → m³/(kg·s)。</summary>
    private static float PerMinute(float mlPer100gPerMinute) => mlPer100gPerMinute * 1e-6f * 10f / 60f;

    private static Artery? ReadArtery(VoxelGrid grid, ReadOnlySpan<byte> original)
    {
        var cells = new List<(int Index, int X, int Y, int Z)>();
        for (var i = 0; i < original.Length; i++)
        {
            if (original[i] == BoxerAnatomy.Artery)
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
