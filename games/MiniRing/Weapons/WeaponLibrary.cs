using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace MiniRing.Weapons;

/// <summary>
/// 武器カタログ（docs/WEAPON_CATALOG.md）: 組み込みの <c>Weapons/catalog/&lt;id&gt;.json</c>。1 本 1 ファイルで、中身は <see cref="WeaponFile"/> と同じ形
/// （寸法・材質・握る所・借りる振り方だけ。強さの値は無い）。ファイターの <c>body.weapon</c> に <c>catalog:&lt;id&gt;</c> と書けば握る。
/// 形を作るのは初めて使うときの 1 度だけ（1 本ずつ）。
/// </summary>
public static class WeaponLibrary
{
    /// <summary>目録の <c>body.weapon</c> で、カタログの武器を指す書き出し。</summary>
    public const string Prefix = "catalog:";

    private const string ResourcePrefix = "MiniRing.Weapons.catalog.";

    private static readonly ConcurrentDictionary<string, WeaponDesign> Made = new(StringComparer.Ordinal);

    // 番号は中身のハッシュなので、形を作らずに全部引ける（記録から読んだ武器も、カタログの武器だと分かる）。
    private static readonly Lazy<IReadOnlyDictionary<WeaponKind, string>> Listed = new(() => Ids!.ToDictionary(id => WeaponDesign.KindOf(new WeaponSource(WeaponFile.Parse(Read(id)).ToJson())), id => id));

    /// <summary>全部の id（名前の順）。</summary>
    public static IReadOnlyList<string> Ids { get; } =
    [
        .. typeof(WeaponLibrary).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal))
            .Select(n => n[ResourcePrefix.Length..^".json".Length]).Order(StringComparer.Ordinal),
    ];

    /// <summary>id の武器。無ければ、どの id かを書いた <see cref="InvalidDataException"/>。</summary>
    public static WeaponDesign Get(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return Made.GetOrAdd(id, static key =>
        {
            var json = Read(key);
            try
            {
                return WeaponDesign.Load(new WeaponSource(json));
            }
            catch (InvalidDataException ex)
            {
                throw new InvalidDataException($"武器カタログの {key}: {ex.Message}", ex);
            }
        });
    }

    private static string Read(string id)
    {
        using var stream = typeof(WeaponLibrary).Assembly.GetManifestResourceStream($"{ResourcePrefix}{id}.json")
            ?? throw new InvalidDataException($"武器 '{id}' は武器カタログにありません（docs/WEAPON_CATALOG.md）。");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary><c>catalog:&lt;id&gt;</c> の形の名前ならその武器（id が無ければ例外）。違う形の名前は false。</summary>
    public static bool TryParse(string name, [NotNullWhen(true)] out WeaponDesign? design)
    {
        ArgumentNullException.ThrowIfNull(name);
        var trimmed = name.Trim();
        design = trimmed.StartsWith(Prefix, StringComparison.Ordinal) ? Get(trimmed[Prefix.Length..]) : null;
        return design is not null;
    }

    /// <summary>カタログから読んだ武器の id（カタログの武器でなければ null）。</summary>
    public static string? IdOf(WeaponKind kind) => WeaponDesign.IsMade(kind) ? Listed.Value.GetValueOrDefault(kind) : null;
}
