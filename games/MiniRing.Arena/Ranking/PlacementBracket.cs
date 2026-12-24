using System.Numerics;

namespace MiniRing.Arena.Ranking;

/// <summary>
/// 全順位を決めるトーナメント（2 の冪の人数）: 勝った側は上半分、負けた側は下半分の順位をまた争い、最後は全員に 1 つずつ順位が付く。
/// 1 回戦から最後まで全員が同じ数（log2 人数）の試合をする。組は上位のシードどうしが最後に当たる並び。
/// </summary>
internal sealed class PlacementBracket
{
    private List<List<string>> _groups;

    public PlacementBracket(IReadOnlyList<string> seeds)
    {
        ArgumentNullException.ThrowIfNull(seeds);
        if (seeds.Count < 2 || !BitOperations.IsPow2(seeds.Count))
        {
            throw new ArgumentException($"トーナメントの人数は 2 の冪にしてください（{seeds.Count} 人）。", nameof(seeds));
        }

        var order = new List<int> { 0 };
        while (order.Count < seeds.Count)
        {
            var n = order.Count * 2;
            order = [.. order.SelectMany(s => new[] { s, n - 1 - s })];
        }

        _groups = [[.. order.Select(i => seeds[i])]];
    }

    /// <summary>順位が全員決まったか。</summary>
    public bool Done => _groups.All(g => g.Count == 1);

    /// <summary>次の回の組（赤 = 並びの前）。</summary>
    public IReadOnlyList<(string A, string B)> Pairs => Done ? [] : [.. _groups.SelectMany(g => g.Chunk(2)).Select(p => (p[0], p[1]))];

    /// <summary>今の回の勝者（<see cref="Pairs"/> の順）を入れて、次の回へ進む。</summary>
    public void Advance(IReadOnlyList<string> winners)
    {
        ArgumentNullException.ThrowIfNull(winners);
        var pairs = Pairs;
        if (winners.Count != pairs.Count || winners.Where((w, i) => w != pairs[i].A && w != pairs[i].B).Any())
        {
            throw new ArgumentException("勝者が今の回の組と合いません。", nameof(winners));
        }

        var next = new List<List<string>>();
        var at = 0;
        foreach (var g in _groups)
        {
            var half = Enumerable.Range(at, g.Count / 2).ToList();
            next.Add([.. half.Select(i => winners[i])]);
            next.Add([.. half.Select(i => winners[i] == pairs[i].A ? pairs[i].B : pairs[i].A)]);
            at += half.Count;
        }

        _groups = next;
    }

    /// <summary>1 位からの順位（<see cref="Done"/> の後）。</summary>
    public IReadOnlyList<string> Placement => Done ? [.. _groups.Select(g => g[0])] : throw new InvalidOperationException("まだ順位が決まっていません。");
}
