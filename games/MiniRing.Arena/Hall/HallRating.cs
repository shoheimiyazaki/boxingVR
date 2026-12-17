namespace MiniRing.Arena.Hall;

/// <summary>
/// 殿堂のレーティング: 全試合の勝ち点（勝ち 1・引き分け 0.5）から Bradley–Terry の強さを一度に当てはめる（Hunter 2004 の MM 法）。
/// 試合を順に足して更新する Elo と違い、記録の順に依らない（同じ試合の集まりなら同じ値: CLAUDE.md §1.6 と同じ考え）。
/// 強さ p は、強さ 1 に固定した仮の相手（基準）と全員が 1 勝 1 敗したことにして有限に保つ（1 試合も勝てない人の強さが 0 に落ちない事前分布）。
/// 表示は Elo の尺度（基準 = 1500、強さの比 10 倍 = 400 点）。表示のための値で、王座の交代は関門（<see cref="HallGate"/>）だけで決める。
/// </summary>
internal static class HallRating
{
    /// <summary>基準の相手の Elo。</summary>
    public const double AnchorElo = 1500d;

    /// <summary>MM の反復の数（決まった数で止める: 収束の判定で回数が変わらないように）。名簿の大きさ（数十人）なら 500 回で 1e-9 まで落ちる。</summary>
    public const int Iterations = 500;

    /// <summary>1 試合の結果（<paramref name="Score"/> は A の勝ち点: 1・0.5・0）。</summary>
    public readonly record struct Result(string A, string B, double Score);

    /// <summary>名前 → Elo。<paramref name="names"/> にいて試合の無い人は基準と同じ 1500。</summary>
    public static IReadOnlyDictionary<string, double> Fit(IReadOnlyList<string> names, IEnumerable<Result> results)
    {
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(results);
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var n in names)
        {
            if (!index.TryAdd(n, index.Count))
            {
                throw new ArgumentException($"名前 {n} が 2 回あります。", nameof(names));
            }
        }

        var count = names.Count;
        var wins = new double[count];
        var games = new double[count, count];
        foreach (var r in results)
        {
            if (r.Score is < 0d or > 1d)
            {
                throw new ArgumentException($"勝ち点は 0..1 です（{r.A} 対 {r.B}: {r.Score}）。", nameof(results));
            }

            if (!index.TryGetValue(r.A, out var a) || !index.TryGetValue(r.B, out var b) || a == b)
            {
                continue; // 殿堂の外の人・自分との試合は数えない
            }

            wins[a] += r.Score;
            wins[b] += 1d - r.Score;
            games[a, b] += 1d;
            games[b, a] += 1d;
        }

        var p = Enumerable.Repeat(1d, count).ToArray();
        for (var it = 0; it < Iterations; it++)
        {
            var next = new double[count];
            for (var i = 0; i < count; i++)
            {
                // 基準との仮の 1 勝 1 敗: 勝ち +1、分母 + 2 / (p_i + 1)
                var denominator = 2d / (p[i] + 1d);
                for (var j = 0; j < count; j++)
                {
                    if (games[i, j] > 0d)
                    {
                        denominator += games[i, j] / (p[i] + p[j]);
                    }
                }

                next[i] = (wins[i] + 1d) / denominator;
            }

            p = next;
        }

        return names.ToDictionary(n => n, n => AnchorElo + (400d * Math.Log10(p[index[n]])), StringComparer.Ordinal);
    }

    /// <summary>Elo の差から見込みの勝ち点（A から見た）。</summary>
    public static double Expected(double eloA, double eloB) => 1d / (1d + Math.Pow(10d, (eloB - eloA) / 400d));
}
