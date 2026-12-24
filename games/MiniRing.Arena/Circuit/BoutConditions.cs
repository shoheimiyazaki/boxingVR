using System.Collections.Concurrent;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MiniRing.Arena.Circuit;

/// <summary>
/// 試合の結果を決めるデータ（版の番号に出ない物）のハッシュ: 団体の決まりと、組み込みの教科書・型・武器・技。中断した記録の続きに、値を変える前の結果を混ぜないために使う。
/// 団体のファイルは試合に効く欄だけを見る（言葉・色を直しても、続きから回せる）。
/// </summary>
internal static class BoutConditions
{
    /// <summary>団体のファイルのうち、試合に効く欄。</summary>
    private static readonly string[] OrgFields = ["countsDowns", "match", "entry", "divisions", "divisionRules"];

    /// <summary>ゲーム本体の組み込みデータのうち、試合に効く物の置き場。</summary>
    private static readonly string[] DataPrefixes = ["MiniRing.Bots.", "MiniRing.Motion.", "MiniRing.Weapons."];

    private static readonly ConcurrentDictionary<string, string> Known = new(StringComparer.Ordinal);

    private static readonly Lazy<byte[]> GameData = new(() => Hash(typeof(BoxingGame).Assembly,
        name => DataPrefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal))));

    /// <summary>団体 <paramref name="org"/> の試合の条件。</summary>
    public static string Of(string org) => Known.GetOrAdd(org, id =>
    {
        using var stream = typeof(BoutConditions).Assembly.GetManifestResourceStream($"MiniRing.Arena.Orgs.{id}.json") ?? throw new ArgumentException($"団体 '{id}' はありません。", nameof(org));
        using var reader = new StreamReader(stream);
        return Of(reader.ReadToEnd(), GameData.Value);
    });

    /// <summary>団体のファイルの中身 <paramref name="orgJson"/> と、ほかのデータのハッシュ <paramref name="data"/> から。</summary>
    internal static string Of(string orgJson, byte[] data)
    {
        var node = JsonNode.Parse(orgJson, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })!.AsObject();
        var rules = string.Join('\n', OrgFields.Select(f => $"{f}={node[f]?.ToJsonString()}"));
        return Convert.ToHexStringLower(SHA256.HashData([.. Encoding.UTF8.GetBytes(rules), .. data]))[..16];
    }

    private static byte[] Hash(Assembly assembly, Func<string, bool> counts)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var name in assembly.GetManifestResourceNames().Where(counts).Order(StringComparer.Ordinal))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var bytes = new MemoryStream();
            stream.CopyTo(bytes);
            hash.AppendData(Encoding.UTF8.GetBytes(name));
            hash.AppendData([.. bytes.ToArray().Where(b => b != (byte)'\r')]); // 改行の形は PC ごとに違う
        }

        return hash.GetHashAndReset();
    }
}
