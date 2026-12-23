using MiniRing.Venues;

namespace MiniRing.Gimmicks;

/// <summary>
/// 会場の筋書き（会場のファイルの <c>Cues</c>）: いつ・どれに前触れを出すかの、複数のギミックにまたがる決まり。受ける物の順と時刻を試合の種から引く。
/// 前触れの長さも種から引くので、いつ始まるかは分かっても、いつ終わるかは見えない。
/// </summary>
/// <param name="FirstAt">1 つ目の前触れの時刻の真ん中 [s]（ラウンドの始めから）。</param>
/// <param name="Interval">前触れの間隔の真ん中 [s]。</param>
/// <param name="Jitter">前触れの時刻のずれの幅 [s]（± これ。種から引く）。</param>
/// <param name="Warn">前触れの長さ [s] の範囲（最小・最大。種から引く）。</param>
public sealed record CueSheet(float FirstAt, float Interval, float Jitter, float[] Warn)
{
    /// <summary>種 <paramref name="seed"/> のラウンドの筋書き: 前触れの出る順に、受ける物の番号（0〜<paramref name="count"/> − 1）・始まる時刻 [s]・長さ [s]。どれも 1 度ずつ。種だけで決まる。</summary>
    public IReadOnlyList<CueEntry> Plan(int count, int seed)
    {
        // 並べ替え（Fisher–Yates）: 乱数は種と番号だけから引く。
        var order = Enumerable.Range(0, count).ToArray();
        for (var i = order.Length - 1; i > 0; i--)
        {
            var j = (int)(SeededUnit.At(seed, 1000 + i) * (i + 1));
            (order[i], order[j]) = (order[j], order[i]);
        }

        return [.. order.Select((target, k) => new CueEntry(target,
            FirstAt + (k * Interval) + (Jitter * ((2f * SeededUnit.At(seed, 2000 + k)) - 1f)),
            Warn[0] + ((Warn[1] - Warn[0]) * SeededUnit.At(seed, 3000 + k))))];
    }

    internal void Validate(string venue, string name)
    {
        if (!float.IsFinite(FirstAt) || !float.IsFinite(Interval) || !float.IsFinite(Jitter) || Jitter < 0f || FirstAt < Jitter || Interval < 2f * Jitter)
        {
            throw new ArgumentException($"会場 {venue} の筋書き {name}: Jitter は 0 以上、FirstAt は Jitter 以上、Interval は Jitter の 2 倍以上です（時刻が負にならず、順が入れ替わらない）。");
        }

        if (Warn is not { Length: 2 } || !Warn.All(float.IsFinite) || Warn[0] < 0.1f || Warn[1] < Warn[0] || Warn[1] > 30f)
        {
            throw new ArgumentException($"会場 {venue} の筋書き {name}: Warn は [最小, 最大] で、0.1〜30 s です。");
        }
    }

    /// <summary>配列の中身まで値で比べる。</summary>
    public bool Equals(CueSheet? other) =>
        other is not null && FirstAt.Equals(other.FirstAt) && Interval.Equals(other.Interval) && Jitter.Equals(other.Jitter) && Warn.SequenceEqual(other.Warn);

    public override int GetHashCode() => HashCode.Combine(FirstAt, Interval, Jitter);
}

/// <summary>筋書きの 1 つ: 何番目の物の前触れが、いつ始まり、何秒続くか。</summary>
public readonly record struct CueEntry(int Target, float At, float Warn);
