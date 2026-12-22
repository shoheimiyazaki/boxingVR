namespace MiniRing.Gimmicks;

/// <summary>組み込みのギミックのパッケージ（<c>games/MiniRing/Gimmicks/&lt;id&gt;/</c>、アセンブリに埋め込む）。名前で引く。</summary>
public static class GimmickCatalog
{
    private const string Prefix = "MiniRing.Gimmicks.Packages/";

    private static readonly Lazy<IReadOnlyDictionary<string, GimmickPackage>> BuiltIn = new(LoadBuiltIn);

    /// <summary>組み込みのギミックの名前（名前の順）。</summary>
    public static IReadOnlyList<string> Ids => [.. BuiltIn.Value.Keys.Order(StringComparer.Ordinal)];

    /// <summary>名前で引く。無ければ <see cref="ArgumentException"/>（あるものの一覧を添える）。</summary>
    public static GimmickPackage Get(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return BuiltIn.Value.TryGetValue(id, out var package)
            ? package
            : throw new ArgumentException($"ギミック {id} はありません（{string.Join(", ", Ids)}）。", nameof(id));
    }

    /// <summary>置いた物の見た目: そのパッケージの物。印の無い物（版 26 までの記録・コードで作った会場）は、同じ部品のパッケージ（名前の順で最初）の物。</summary>
    internal static GimmickLook LookOf(PlacedGimmick placed) =>
        placed.Use is { } use && BuiltIn.Value.TryGetValue(use, out var package) ? package.Look
        : Ids.Select(Get).FirstOrDefault(p => p.Kind.Name == placed.Kind)?.Look ?? new GimmickLook();

    private static Dictionary<string, GimmickPackage> LoadBuiltIn()
    {
        var files = typeof(GimmickCatalog).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(Prefix, StringComparison.Ordinal))
            .Select(n => (Resource: n, Path: n[Prefix.Length..].Replace('\\', '/').Split('/')))
            .ToLookup(f => f.Path[0], f => (f.Resource, File: string.Join('/', f.Path[1..])));
        var packages = new Dictionary<string, GimmickPackage>(StringComparer.Ordinal);
        foreach (var folder in files)
        {
            if (folder.FirstOrDefault(f => f.File is not (GimmickPackage.ManifestName or GimmickPackage.LookName)).File is { } stray)
            {
                throw new InvalidOperationException($"ギミック {folder.Key} に知らないファイル {stray} があります。");
            }

            string? Text(string name) => folder.FirstOrDefault(f => f.File == name).Resource is { } resource ? Read(resource) : null;
            var manifest = Text(GimmickPackage.ManifestName) ?? throw new InvalidOperationException($"ギミック {folder.Key} に {GimmickPackage.ManifestName} がありません。");
            var package = GimmickPackage.Parse(manifest, Text(GimmickPackage.LookName));
            if (package.Id != folder.Key)
            {
                throw new InvalidOperationException($"ギミック {folder.Key} の Id（{package.Id}）がフォルダの名前と違います。");
            }

            packages.Add(package.Id, package);
        }

        return packages;
    }

    private static string Read(string resource)
    {
        using var stream = typeof(GimmickCatalog).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"埋め込みのギミック {resource} が開けません。");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
