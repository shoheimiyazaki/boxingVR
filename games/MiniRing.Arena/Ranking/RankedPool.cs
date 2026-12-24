using System.Collections.Concurrent;
using MiniRing.Characters;

namespace MiniRing.Arena.Ranking;

/// <summary>
/// 団体のランキングの選手（組み込みの <c>Ranking/fighters/&lt;id&gt;.json</c>、1 人 1 ファイル、docs/RANKING.md）。名簿（<see cref="CharacterRoster.All"/>）には入れない
/// （キャラの選択・総当たり・テストを 500 人に広げない）。id は資源の名前から引き、体・顔は要るときに 1 人ずつ読む。
/// </summary>
internal static class RankedPool
{
    private const string Prefix = "MiniRing.Arena.Ranked.";

    private static readonly Lazy<IReadOnlyList<string>> IdList = new(() => [.. typeof(RankedPool).Assembly.GetManifestResourceNames()
        .Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)).Select(n => n[Prefix.Length..^".json".Length]).Order(StringComparer.Ordinal)]);

    private static readonly Lazy<IReadOnlySet<string>> Known = new(() => CharacterRoster.All.Select(c => c.Id).Concat(IdList.Value).ToHashSet(StringComparer.Ordinal));

    private static readonly ConcurrentDictionary<string, FighterCharacter> Loaded = new(StringComparer.Ordinal);

    /// <summary>ランキングの選手の id（名簿の選手を除く）。</summary>
    public static IReadOnlyList<string> Ids => IdList.Value;

    /// <summary>順位に入れる id: 名簿 ∪ ランキングの選手。</summary>
    public static IReadOnlySet<string> KnownIds => Known.Value;

    /// <summary>名簿かランキングの選手。どちらにもいなければ null。</summary>
    public static FighterCharacter? Find(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (CharacterRoster.All.FirstOrDefault(c => c.Id == id) is { } regular)
        {
            return regular;
        }

        return Known.Value.Contains(id) ? Loaded.GetOrAdd(id, static key => CharacterRoster.FromFiles([($"{key}.json", Json(key))], [.. CharacterRoster.All.Select(c => c.Id)]).Single()) : null;
    }

    private static string Json(string id)
    {
        using var stream = typeof(RankedPool).Assembly.GetManifestResourceStream($"{Prefix}{id}.json")
            ?? throw new InvalidOperationException($"ランキングの選手 {id} のファイルが組み込まれていません。");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
