using System.Globalization;
using System.Text.Json;

namespace MiniRing.Arena;

/// <summary>1 つの場面（場面・会場・種）の、物理 1 フレームの上限 [ms]。隠した切り替えのフレームは数えない。</summary>
/// <param name="Scene"><c>perf --scene</c> の名前。</param>
/// <param name="Venue"><c>--venue</c> の名前（会場なしは null）。</param>
/// <param name="Seed">試合の種。</param>
/// <param name="MeanMs">平均の上限。</param>
/// <param name="P99Ms">p99 の上限。</param>
/// <param name="MaxMs">最大の上限。</param>
internal sealed record PerfLimit(string Scene, string? Venue, int Seed, double MeanMs, double P99Ms, double MaxMs);

/// <summary>測った値（<see cref="PerfLimit"/> と同じ量）。</summary>
internal readonly record struct PerfMeasure(double MeanMs, double P99Ms, double MaxMs)
{
    /// <summary>フレームの時間の並び（順は問わない）から。</summary>
    public static PerfMeasure Of(IEnumerable<double> frameMs)
    {
        var sorted = frameMs.Order().ToList();
        if (sorted.Count == 0)
        {
            throw new ArgumentException("測ったフレームがありません", nameof(frameMs));
        }

        return new PerfMeasure(sorted.Average(), sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * 0.99))], sorted[^1]);
    }
}

/// <summary>
/// 物理の速さの予算の番人（<c>perf --budget docs/perf/budget.json</c>、docs/PERFORMANCE.md §2）: 遅くなった変更に、master へ入れる前に気付く。
/// 時間は PC と裏の作業で揺れるので、テストにはせず、決めた PC（<see cref="Machine"/>）で統合の前に回す。
/// </summary>
internal sealed record PerfBudget(string Machine, IReadOnlyList<PerfLimit> Limits)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
    };

    public static PerfBudget Load(string path)
    {
        var budget = JsonSerializer.Deserialize<PerfBudget>(File.ReadAllText(path), Json);
        if (budget is not { Machine.Length: > 0, Limits.Count: > 0 })
        {
            throw new InvalidDataException($"{path}: machine と limits が要る");
        }

        foreach (var limit in budget.Limits)
        {
            if (string.IsNullOrEmpty(limit.Scene) || limit.MeanMs <= 0 || limit.P99Ms < limit.MeanMs || limit.MaxMs < limit.P99Ms)
            {
                throw new InvalidDataException($"{path}: {limit} は 0 < meanMs ≤ p99Ms ≤ maxMs と scene が要る");
            }
        }

        return budget;
    }

    /// <summary>その場面の上限（無ければ null）。</summary>
    public PerfLimit? For(string scene, string? venue, int seed) =>
        Limits.FirstOrDefault(l => l.Scene == scene && l.Seed == seed && (string.IsNullOrEmpty(l.Venue) ? null : l.Venue) == venue);

    /// <summary>超えた量の説明（予算の内なら空）。</summary>
    public static IReadOnlyList<string> Violations(PerfLimit limit, PerfMeasure measured)
    {
        var inv = CultureInfo.InvariantCulture;
        var over = new List<string>();
        void Check(string name, double value, double allowed)
        {
            if (value > allowed)
            {
                over.Add(string.Create(inv, $"{name} {value:F2} > {allowed:F2} ms"));
            }
        }

        Check("平均", measured.MeanMs, limit.MeanMs);
        Check("p99", measured.P99Ms, limit.P99Ms);
        Check("最大", measured.MaxMs, limit.MaxMs);
        return over;
    }
}
