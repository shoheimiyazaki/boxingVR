using MiniRing.Arena.Circuit;

namespace MiniRing.Arena.Ranking;

/// <summary>
/// 全部の試合の勝ち負けから強さの順を出す（Bradley–Terry の強さ、docs/RANKING.md「順位の決め方」）: a が b に勝つ見込み = 強さ a ÷（強さ a + 強さ b）が、記録にいちばん合う強さ。
/// 誰に勝って誰に負けたかを全部数えるので、トーナメントの早い回の 1 敗だけで下へ落ちない。試合の少ない人が極端にならないよう、平均の相手との 1 勝 1 敗を全員に足しておく。
/// </summary>
internal static class StrengthOrder
{
    private const double Prior = 1.0;
    private const int Iterations = 200;

    /// <summary>強い順の id。同じ強さなら <paramref name="ids"/> の並びのまま。</summary>
    public static IReadOnlyList<string> Of(IReadOnlyList<string> ids, IEnumerable<BoutRecord> bouts)
    {
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(bouts);
        var index = ids.Select((id, i) => (id, i)).ToDictionary(p => p.id, p => p.i, StringComparer.Ordinal);
        var points = new double[ids.Count];
        var met = ids.Select(_ => new List<int>()).ToArray();
        foreach (var b in bouts)
        {
            if (!index.TryGetValue(b.Red, out var red) || !index.TryGetValue(b.Blue, out var blue))
            {
                continue;
            }

            var share = b.WinnerId is not { } winner ? 0.5 : winner == b.Red ? 1.0 : 0.0; // 引き分けは半分ずつ
            points[red] += share;
            points[blue] += 1.0 - share;
            met[red].Add(blue);
            met[blue].Add(red);
        }

        var strength = Enumerable.Repeat(1.0, ids.Count).ToArray();
        for (var k = 0; k < Iterations; k++)
        {
            var now = strength;
            strength = [.. ids.Select((_, i) => (points[i] + Prior) / (met[i].Sum(j => 1.0 / (now[i] + now[j])) + (2.0 * Prior / (now[i] + 1.0))))];
        }

        return [.. ids.Select((id, i) => (id, i)).OrderByDescending(p => strength[p.i]).ThenBy(p => p.i).Select(p => p.id)];
    }

    /// <summary>
    /// 順位決定戦の組: 上から順に、まだ当たっていない一番近い下の人と（いなければすぐ下の人と）。奇数なら最後の 1 人は休み。赤の側は <paramref name="flip"/> で入れ替える。
    /// </summary>
    public static IReadOnlyList<(string A, string B)> Neighbours(IReadOnlyList<string> order, IEnumerable<BoutRecord> bouts, bool flip)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(bouts);
        var met = bouts.SelectMany(b => new[] { (b.Red, b.Blue), (b.Blue, b.Red) }).ToHashSet();
        var pool = order.ToList();
        var pairs = new List<(string, string)>();
        while (pool.Count > 1)
        {
            var a = pool[0];
            pool.RemoveAt(0);
            var at = Math.Max(0, pool.FindIndex(b => !met.Contains((a, b))));
            pairs.Add(flip ? (pool[at], a) : (a, pool[at]));
            pool.RemoveAt(at);
        }

        return pairs;
    }
}
