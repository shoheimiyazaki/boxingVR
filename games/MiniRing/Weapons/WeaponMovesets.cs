using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Motion;

namespace MiniRing.Weapons;

/// <summary>日本語と英語の名前。</summary>
public sealed record MoveLabel(string Ja, string En);

/// <summary>
/// 武器の種類（大鎌・細剣・鉤の長柄…）: 使う技と重み <see cref="Moves"/>、残す組み込みの型の重み <see cref="Base"/>（書かない型は使わない）、
/// 武器の教科書への差分 <see cref="Style"/>（打ちの合間など、入力の側の値だけ）。
/// </summary>
public sealed record WeaponFamily
{
    public required string Ja { get; init; }

    public required string En { get; init; }

    public required IReadOnlyList<string> Weapons { get; init; }

    public required IReadOnlyDictionary<string, float> Moves { get; init; }

    public required IReadOnlyDictionary<string, float> Base { get; init; }

    public JsonObject? Style { get; init; }
}

/// <summary>
/// 武器カタログの武器の種類ごとの技（docs/WEAPON_CATALOG.md「種類ごとの技」）: 技のファイル <c>Weapons/moves/&lt;id&gt;.move.json</c>（<see cref="MoveFile"/> の flow）と、
/// どの武器がどの技を使うかの表 <c>Weapons/movesets.json</c>。どちらも <c>tools/weapon-catalog/moves.py</c> が書く。技は目標の経路だけで、威力の値は無い。
/// </summary>
public static class WeaponMovesets
{
    private const string MovesPrefix = "MiniRing.Weapons.moves.";
    private const string MovesSuffix = ".move.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
    };

    private sealed record Sheet(IReadOnlyDictionary<string, MoveLabel> Names, IReadOnlyDictionary<string, WeaponFamily> Families);

    private static readonly Lazy<Sheet> Table = new(() =>
        JsonSerializer.Deserialize<Sheet>(Read("MiniRing.Weapons.movesets.json"), Options) ?? throw new InvalidDataException("Weapons/movesets.json が空です。"));

    private static readonly Lazy<IReadOnlyDictionary<string, (string Id, WeaponFamily Family)>> ByWeapon = new(() =>
        Table.Value.Families.SelectMany(f => f.Value.Weapons.Select(w => (Weapon: w, Entry: (f.Key, f.Value)))).ToDictionary(x => x.Weapon, x => x.Entry, StringComparer.Ordinal));

    private static readonly ConcurrentDictionary<string, MoveFile> Moves = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<WeaponKind, WeaponStyle> Styles = new();

    /// <summary>武器の種類の一覧（id → 種類）。</summary>
    public static IReadOnlyDictionary<string, WeaponFamily> Families => Table.Value.Families;

    /// <summary>技の id → 名前。</summary>
    public static IReadOnlyDictionary<string, MoveLabel> Names => Table.Value.Names;

    /// <summary>カタログの武器の種類（カタログの武器でないか、種類の無い武器は null）。</summary>
    public static WeaponFamily? FamilyOf(WeaponKind kind) => WeaponLibrary.IdOf(kind) is { } id && ByWeapon.Value.TryGetValue(id, out var f) ? f.Family : null;

    /// <summary>技 <paramref name="id"/> の経路。</summary>
    public static MoveFile Move(string id) => Moves.GetOrAdd(id, static key => MoveFile.Parse(Read(MovesPrefix + key + MovesSuffix), $"Weapons/moves/{key}{MovesSuffix}"));

    /// <summary>
    /// 種類の技を入れた武器の教科書（種類の無い武器は <paramref name="textbook"/> のまま）: 種類の技を <see cref="WeaponStyle.FlowMoves"/> に足し、重みを種類の表にし、
    /// 差分 <see cref="WeaponFamily.Style"/> を重ねる。
    /// </summary>
    internal static WeaponStyle Textbook(WeaponKind kind, WeaponStyle textbook) => FamilyOf(kind) is { } family ? Styles.GetOrAdd(kind, _ => Build(kind, family, textbook)) : textbook;

    private static WeaponStyle Build(WeaponKind kind, WeaponFamily family, WeaponStyle textbook)
    {
        var style = textbook;
        if (family.Style is { } diff)
        {
            var node = JsonNode.Parse(textbook.ToJson())!.AsObject();
            EducationResolver.Merge(node, diff);
            style = WeaponStyle.FromJson(node.ToJsonString());
        }

        var builtIn = FormSwordsman.FormNames(kind);
        if (family.Base.Keys.FirstOrDefault(k => !builtIn.Contains(k)) is { } unknown)
        {
            throw new InvalidDataException($"Weapons/movesets.json: {family.Ja} の base '{unknown}' は {Weapon.NameOf(kind)} の型にありません。");
        }

        return (style with
        {
            FlowMoves = family.Moves.Keys.ToDictionary(id => id, Move, StringComparer.Ordinal),
            TechniqueWeights = builtIn.ToDictionary(n => n, n => family.Base.GetValueOrDefault(n)).Concat(family.Moves).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal),
        }).Validated();
    }

    /// <summary>
    /// 技の表（movesets.json）と経路（moves/&lt;id&gt;.move.json）を、埋め込みの代わりに読むフォルダ（調べ物の道具だけが、最初に読む前に置く: 経路の候補をビルドし直さずに
    /// 測る <c>weapons --moves yes --dir</c>）。フォルダに無い物は埋め込みから読む。試合・記録では null。
    /// </summary>
    internal static string? Folder { get; set; }

    private static string Read(string resource)
    {
        if (Folder is { } folder)
        {
            var path = Path.Combine(folder, resource.StartsWith(MovesPrefix, StringComparison.Ordinal) ? Path.Combine("moves", resource[MovesPrefix.Length..]) : "movesets.json");
            if (File.Exists(path))
            {
                return File.ReadAllText(path);
            }
        }

        using var stream = typeof(WeaponMovesets).Assembly.GetManifestResourceStream(resource) ?? throw new InvalidDataException($"武器の技 {resource} が見つかりません。");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
