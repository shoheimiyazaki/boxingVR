using System.Text.Json.Nodes;
using MiniRing.Venues;

namespace MiniRing.Gimmicks;

/// <summary>
/// 会場のファイルの <c>Gimmicks</c>（置いた物の並び）と <c>Cues</c>（筋書き）を、試合が使う <see cref="Venue"/> の欄へ解決する。
/// 読んだ後の会場はパッケージを見ない: 解決済みの値だけで試合が決まり、記録にもそれが入る。
/// </summary>
internal static class GimmickResolver
{
    private const string GimmicksField = "Gimmicks";
    private const string CuesField = "Cues";

    /// <summary>1 つの会場に置けるギミックの上限（壊れたファイルで何千もの物を作らない）。</summary>
    public const int MaxGimmicks = 128;

    /// <summary>会場の JSON から 2 つの欄を取り出して解決し、残りを <paramref name="read"/> で読んだ会場へ入れる。</summary>
    public static Venue Resolve(JsonObject file, Func<JsonObject, Venue> read)
    {
        var placements = Take<GimmickPlacement[]>(file, GimmicksField) ?? [];
        var cues = Take<Dictionary<string, CueSheet>>(file, CuesField) ?? [];
        var venue = read(file);
        if (placements.Length == 0 && cues.Count == 0)
        {
            return venue;
        }

        if (placements.Length > MaxGimmicks)
        {
            throw new ArgumentException($"会場 {venue.Id} に置けるギミックは {MaxGimmicks} 個までです。");
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        var parts = new List<object>();
        foreach (var at in placements)
        {
            Check(venue, at, cues, names);
            parts.Add(GimmickCatalog.Get(at.Use).Place(at));
        }

        if (cues.Keys.FirstOrDefault(c => placements.All(p => p.Cue != c)) is { } unused)
        {
            throw new ArgumentException($"会場 {venue.Id} の筋書き {unused} を受ける物がありません。");
        }

        if (cues.Count > 1)
        {
            throw new ArgumentException($"会場 {venue.Id} の筋書きは 1 つまでです。");
        }

        IReadOnlyList<T>? Of<T>(IReadOnlyList<T>? written) => parts.OfType<T>().ToArray() is { Length: > 0 } placed ? [.. written ?? [], .. placed] : written;
        var collapse = venue.Collapse;
        if (cues.Values.SingleOrDefault() is { } sheet)
        {
            collapse = collapse is null
                ? new VenueCollapse([.. parts.OfType<VenueLoad>()], sheet.FirstAt, sheet.Interval, sheet.Jitter, sheet.Warn)
                : throw new ArgumentException($"会場 {venue.Id} に Collapse と Cues の両方は書けません。");
        }

        return venue with
        {
            Presses = Of(venue.Presses),
            Trains = Of(venue.Trains),
            Walls = Of(venue.Walls),
            Swings = Of(venue.Swings),
            Collapse = collapse,
        };
    }

    private static T? Take<T>(JsonObject file, string field)
        where T : class
    {
        if (!file.TryGetPropertyValue(field, out var node) || node is null)
        {
            return null;
        }

        file.Remove(field);
        return GimmickValues.Read<T>(node, $"会場の {field}");
    }

    private static void Check(Venue venue, GimmickPlacement at, Dictionary<string, CueSheet> cues, HashSet<string> names)
    {
        if (at is null || string.IsNullOrWhiteSpace(at.Name))
        {
            throw new ArgumentException($"会場 {venue.Id} の {GimmicksField} に名前の無い物があります。");
        }

        if (!names.Add(at.Name))
        {
            throw new ArgumentException($"会場 {venue.Id} に {at.Name} が 2 つあります（置いた物の名前は重ならない）。");
        }

        if (at.At is not { Length: 3 } || !at.At.All(float.IsFinite) || !float.IsFinite(at.Yaw) || MathF.Abs(at.Yaw) > 360f)
        {
            throw new ArgumentException($"会場 {venue.Id} の{at.Where}: At は有限の数 3 つ、Yaw は −360〜360 度です。");
        }

        var takes = GimmickCatalog.Get(at.Use).Kind.TakesCue;
        if (takes != at.Cue is not null)
        {
            throw new ArgumentException(takes
                ? $"会場 {venue.Id} の{at.Where}: 前触れの合図を受ける物なので Cue が要ります。"
                : $"会場 {venue.Id} の{at.Where}: 自分の時計で動く物なので Cue は書けません。");
        }

        if (at.Cue is { } cue && !cues.ContainsKey(cue))
        {
            throw new ArgumentException($"会場 {venue.Id} の{at.Where}: 筋書き {cue} が {CuesField} にありません。");
        }
    }
}
