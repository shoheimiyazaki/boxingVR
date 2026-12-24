using System.Text.Json;
using System.Text.Json.Nodes;
using MiniRing.Arena.Circuit;

namespace MiniRing.Arena.Ranking;

/// <summary>
/// ランキングの選手の作り方と、ランキング戦の決まり（組み込みの <c>Orgs/ranking/&lt;org&gt;.json</c>、docs/RANKING.md）。新人リーグの決まり（<c>Orgs/circuit/ivf.json</c>）を
/// 土台に、書いてある最上位の欄だけを置き換え、名前の表（<c>Orgs/ranking/names.json</c>）を足した <see cref="CircuitConfig"/> になる（生成・記録・試合の仕組みは同じ）。
/// </summary>
internal static class RankingConfig
{
    private const string Prefix = "MiniRing.Arena.RankingRules.";
    private const string Base = "MiniRing.Arena.Circuit.ivf.json";

    private static readonly JsonDocumentOptions Loose = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>ランキング戦のある団体（生成の順。id の重なりを避ける順でもある）。</summary>
    public static IReadOnlyList<string> Orgs { get; } = ["vfc", "ivf", "wvc", "vkf"];

    public static CircuitConfig Of(string org)
    {
        var node = Read(Base);
        foreach (var (country, more) in Read(Prefix + "names.json"))
        {
            var target = node["countries"]?[country]?.AsObject() ?? throw new InvalidDataException($"names.json: 国 '{country}' は新人リーグの表にありません。");
            foreach (var (list, names) in more!.AsObject())
            {
                var into = target[list]?.AsArray() ?? throw new InvalidDataException($"names.json: {country}.{list} は given か family にしてください。");
                foreach (var name in names!.AsArray())
                {
                    into.Add(name!.DeepClone());
                }
            }
        }

        foreach (var (key, value) in Read($"{Prefix}{org}.json"))
        {
            if (key == "countryWeights")
            {
                // 国の表（名前・顔の根）はそのまま、人数の割合だけを替える（剣道は日本と韓国が多い）。
                foreach (var (country, weight) in value!.AsObject())
                {
                    (node["countries"]?[country]?.AsObject() ?? throw new InvalidDataException($"{org}.json の countryWeights: 国 '{country}' は新人リーグの表にありません。"))["weight"] = weight!.DeepClone();
                }

                continue;
            }

            node[key] = value?.DeepClone();
        }

        var config = CircuitConfig.FromJson(node.ToJsonString());
        return config.Ranking is not null && config.Org == org ? config : throw new InvalidDataException($"Orgs/ranking/{org}.json: org と ranking を書いてください。");
    }

    private static JsonObject Read(string resource)
    {
        using var stream = typeof(RankingConfig).Assembly.GetManifestResourceStream(resource)
            ?? throw new ArgumentException($"ランキングの決まり {resource["MiniRing.Arena.".Length..]} がありません（{string.Join("・", Orgs)}）。");
        return JsonNode.Parse(stream, documentOptions: Loose)?.AsObject() ?? throw new InvalidDataException($"{resource} が空です。");
    }
}
