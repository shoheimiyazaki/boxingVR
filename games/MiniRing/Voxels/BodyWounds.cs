using Aigis.Foundation.Voxels;

namespace MiniRing.Voxels;

/// <summary>
/// 1 試合を終えた体に残った欠損（勝ち抜きの大会で、次の試合へ持ち越す: docs/KENDO.md「全日本」）。失ったセルと骨の切れ目だけを持ち、
/// 残ったセルの傷み（HP）・血の量・意識・疲れは持たない（試合の間の治療で戻る）。体の作り（名簿のファイル）が同じなら、部位の並びとセルの番号は同じ。
/// </summary>
/// <param name="Layers">体の格子（<see cref="BoxerBody.Layers"/> の並び）ごとの失ったセル。</param>
/// <param name="Cuts">骨の切れ目。同じ部位では体から遠い順。</param>
/// <param name="Hands">左手・右手の組織の失った親セル（<see cref="Weapons.BareHandState"/>）。</param>
public sealed record BodyWounds(IReadOnlyList<CellLoss> Layers, IReadOnlyList<BoneCut> Cuts, IReadOnlyList<CellLoss> Hands)
{
    /// <summary>失ったセルの数（体と手）。</summary>
    public int LostCells => Layers.Concat(Hands).Sum(l => l.Indices().Count());
}

/// <summary>1 つの格子の失ったセル（<paramref name="Cells"/> 個のうち、立っているビットが失ったセル）。</summary>
public sealed record CellLoss(int Cells, byte[] Lost)
{
    public static CellLoss Of(int cells, Func<int, bool> lost)
    {
        ArgumentNullException.ThrowIfNull(lost);
        var bits = new byte[(cells + 7) / 8];
        for (var i = 0; i < cells; i++)
        {
            if (lost(i))
            {
                bits[i / 8] |= (byte)(1 << (i % 8));
            }
        }

        return new CellLoss(cells, bits);
    }

    public IEnumerable<int> Indices()
    {
        for (var i = 0; i < Cells; i++)
        {
            if ((Lost[i / 8] & (1 << (i % 8))) != 0)
            {
                yield return i;
            }
        }
    }
}

/// <summary>骨の切れ目: 格子 <paramref name="Layer"/> の、骨の軸のスライス <paramref name="Slice"/>。</summary>
public sealed record BoneCut(int Layer, int Slice);

public sealed partial class BoxerBody
{
    /// <summary>
    /// 今の体から失ったセルと骨の切れ目を読む。セルは、体に付いている部位（<paramref name="attached"/> が真の剛体）か、骨が折れて肉でぶら下がる先に物として残っていれば
    /// 失っていない。押し込まれて別の材質になったセルも、物はあるので失っていない。
    /// </summary>
    internal (IReadOnlyList<CellLoss> Layers, IReadOnlyList<BoneCut> Cuts) Losses(Func<int, bool> attached)
    {
        ArgumentNullException.ThrowIfNull(attached);
        var layers = new List<CellLoss>();
        var cuts = new List<BoneCut>();
        for (var k = 0; k < _layers.Count; k++)
        {
            var part = _layers[k];
            var original = _originals[part].Materials;
            layers.Add(CellLoss.Of(original.Length, i => original[i] != 0 && !(attached(part.Body.BodyId) && part.Body.Grid.AtIndex(i) != 0)
                && !(MovedCellHolder(part, i) is { } piece && attached(piece.Body.BodyId))));

            var id = part.Body.BodyId;
            if (ReferenceEquals(part, _face) || !attached(id))
            {
                continue; // 顔の層は骨の梁を持たない。落ちた部位は、体に近い側の切れ目が落とす
            }

            // 体に近い側の切れ目（_cutAt）と、その先の、まだぶら下がっている破片を分けた切れ目。遠い順に並べる。
            var slices = _brokenFrom.Where(b => ReferenceEquals(b.Value.Source, part) && attached(b.Key.Body.BodyId))
                .Select(b => part.DistalHigh ? b.Value.From - 1 : SlicesOf(b.Key.Body.Grid, b.Value.Axis)).ToHashSet();
            if (_cutAt.TryGetValue(id, out var nearest))
            {
                slices.Add(nearest);
            }

            cuts.AddRange((part.DistalHigh ? slices.OrderDescending() : slices.Order()).Select(s => new BoneCut(k, s)));
        }

        return (layers, cuts);
    }

    private static int SlicesOf(VoxelGrid grid, int axis) => axis == 0 ? grid.Dimensions.X : axis == 1 ? grid.Dimensions.Y : grid.Dimensions.Z;

    /// <summary>作ったばかりの体から、持ち越す欠損 <paramref name="layers"/> のセルを取り除く（骨の切れ目は <see cref="Cut"/>）。</summary>
    internal void Lose(IReadOnlyList<CellLoss> layers)
    {
        ArgumentNullException.ThrowIfNull(layers);
        if (layers.Count != _layers.Count || layers.Where((l, k) => l.Cells != _layers[k].Body.Grid.CellCount).Any())
        {
            throw new ArgumentException("持ち越す欠損の格子が、この体の格子と合いません（別の選手か、体の作りが変わった）。", nameof(layers));
        }

        var removed = new List<RemovedVoxel>();
        for (var k = 0; k < layers.Count; k++)
        {
            var body = _layers[k].Body;
            removed.Clear();
            foreach (var i in layers[k].Indices())
            {
                body.Grid.Break(i, removed, neighbourStain: 0f); // 血はふき取ってある
            }

            if (removed.Count == 0)
            {
                continue;
            }

            body.UpdateMass();
        }
    }

    /// <summary>作ったばかりの体の骨を、持ち越す切れ目 <paramref name="cut"/> で分ける。後始末は折れたときと同じ道（<see cref="Fighter.Break"/>）。</summary>
    internal BoneBreak Cut(BoneCut cut)
    {
        ArgumentNullException.ThrowIfNull(cut);
        var part = _layers[cut.Layer];
        return BreakAt(part, part.SeverAxis ?? throw new ArgumentException("骨の軸の無い部位の切れ目です。", nameof(cut)), cut.Slice, bent: true);
    }
}
