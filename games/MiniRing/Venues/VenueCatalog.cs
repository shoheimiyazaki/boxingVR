namespace MiniRing.Venues;

/// <summary>
/// 組み込みの会場（<c>games/MiniRing/Venues/*.json</c>、アセンブリに埋め込む）。名前で引く。外のファイルは <see cref="Load"/>。
/// </summary>
public static class VenueCatalog
{
    private const string Prefix = "MiniRing.Venues.";
    private const string Suffix = ".json";

    private static readonly Lazy<IReadOnlyDictionary<string, Venue>> BuiltIn = new(LoadBuiltIn);

    /// <summary>組み込みの会場の名前（並びは名前の順）。</summary>
    public static IReadOnlyList<string> Ids => [.. BuiltIn.Value.Keys.Order(StringComparer.Ordinal)];

    /// <summary>組み込みの会場を名前で引く。無ければ <see cref="ArgumentException"/>（あるものの一覧を添える）。</summary>
    public static Venue Get(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return BuiltIn.Value.TryGetValue(id, out var venue)
            ? venue
            : throw new ArgumentException($"会場 {id} はありません（{string.Join(", ", Ids)}）。", nameof(id));
    }

    /// <summary>
    /// 名前か、<c>.json</c> で終わるファイルの道（<paramref name="idOrPath"/>）から会場を読む。ファイルの会場の Id はファイルの名前と同じであること。
    /// </summary>
    public static Venue Load(string idOrPath)
    {
        ArgumentNullException.ThrowIfNull(idOrPath);
        if (!idOrPath.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase))
        {
            return Get(idOrPath);
        }

        var venue = Venue.FromJson(File.ReadAllText(idOrPath));
        var expected = Path.GetFileNameWithoutExtension(idOrPath);
        return venue.Id == expected
            ? venue
            : throw new ArgumentException($"会場のファイル {idOrPath} の Id（{venue.Id}）がファイルの名前（{expected}）と違います。", nameof(idOrPath));
    }

    private static Dictionary<string, Venue> LoadBuiltIn()
    {
        var assembly = typeof(VenueCatalog).Assembly;
        var venues = new Dictionary<string, Venue>(StringComparer.Ordinal);
        foreach (var resource in assembly.GetManifestResourceNames().Where(n => n.StartsWith(Prefix, StringComparison.Ordinal) && n.EndsWith(Suffix, StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(resource)
                ?? throw new InvalidOperationException($"埋め込みの会場 {resource} が開けません。");
            using var reader = new StreamReader(stream);
            var venue = Venue.FromJson(reader.ReadToEnd());
            var id = resource[Prefix.Length..^Suffix.Length];
            if (venue.Id != id)
            {
                throw new InvalidOperationException($"埋め込みの会場 {resource} の Id（{venue.Id}）がファイルの名前と違います。");
            }

            venues.Add(id, venue);
        }

        return venues.ContainsKey(Venue.DefaultId)
            ? venues
            : throw new InvalidOperationException($"既定の会場 {Venue.DefaultId} が埋め込まれていません。");
    }
}
