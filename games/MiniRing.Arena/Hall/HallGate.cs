namespace MiniRing.Arena.Hall;

/// <summary>
/// 殿堂に入る関門（docs/plans/LADDER_PLAN.md §3-3）: 挑戦者は、今の上位 K 人のそれぞれに、使っていない種で対にして有意に上回る。
/// 種ごとの標本 = その種で両コーナーを入れ替えた 2 試合の、挑戦者と相手それぞれの重みつきの点の平均（同じ試合の点なので対になる）。
/// K 人を同時に見るので、有意水準は Bonferroni で α / K（どれか 1 人に運で勝つだけで通らないように）。
/// 判定は純粋な関数（試合は呼び出し側が回す）。
/// </summary>
internal static class HallGate
{
    /// <summary>1 人の相手に対する比べ（<paramref name="Result"/> の A = 挑戦者、B = 相手）と勝ち点の平均。</summary>
    public sealed record Versus(string Opponent, PairedResult Result, double WinPoints);

    /// <summary>関門の結果。<see cref="Passed"/> は全員に区間の下限 &gt; 0。</summary>
    public sealed record Verdict(IReadOnlyList<Versus> Rows, double Alpha)
    {
        public bool Passed => Rows.Count > 0 && Rows.All(r => r.Result.CiLow > 0d);
    }

    /// <summary>
    /// 相手ごとの種ごとの点（挑戦者・相手）と勝ち点から判定する。<paramref name="alpha"/> は全体の有意水準（相手の数で割る）。
    /// </summary>
    public static Verdict Judge(IReadOnlyList<(string Opponent, double[] Mine, double[] Theirs, double[] WinPoints)> samples, double alpha = 0.05)
    {
        ArgumentNullException.ThrowIfNull(samples);
        if (samples.Count == 0)
        {
            throw new ArgumentException("関門の相手がいません（殿堂が空）。", nameof(samples));
        }

        var each = alpha / samples.Count;
        var rows = samples.Select(s => new Versus(s.Opponent, PairedEvaluation.Compute(s.Mine, s.Theirs, each), s.WinPoints.Average())).ToList();
        return new Verdict(rows, each);
    }
}
