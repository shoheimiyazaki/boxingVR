using System.Text.Json;
using System.Text.Json.Serialization;

namespace MiniRing.Arena.Circuit;

/// <summary>
/// 新人リーグの決まり（組み込みの <c>Orgs/circuit/&lt;org&gt;.json</c>、docs/plans/IVF_PROSPECTS_PLAN.md）: 人数・体の引き方・国の割合と名前の表・興行・引退・登録。
/// 強さの値は持たない（体格・教科書・教育の小さな揺らぎだけ。CLAUDE.md §1.7）。
/// </summary>
internal sealed record CircuitConfig
{
    private const string Prefix = "MiniRing.Arena.Circuit.";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public required string Org { get; init; }
    public required ulong Seed { get; init; }
    public required int GeneratorVersion { get; init; }
    public required IReadOnlyList<CircuitDivision> Divisions { get; init; }
    public required BodyRange Body { get; init; }
    public required IntRange Age { get; init; }
    public required IReadOnlyDictionary<string, float> Textbooks { get; init; }
    public required EducationJitter Education { get; init; }
    public required FaceJitter Face { get; init; }
    public required IReadOnlyDictionary<string, CountryNames> Countries { get; init; }
    public IReadOnlyList<string> DenyNames { get; init; } = [];
    public required SeasonRules Season { get; init; }
    public required RetireRules Retire { get; init; }
    public required RegisterRules Register { get; init; }

    /// <summary>装備の組（ランキングの選手。空なら全員がグローブで、<see cref="Textbooks"/> の重みから教科書を引く）。</summary>
    public IReadOnlyList<Loadout> Loadouts { get; init; } = [];

    /// <summary>武器の教科書の揺らぎの鍵（<see cref="EducationJitter.Sd"/> と同じ幅）。武器を握る組だけ。</summary>
    public IReadOnlyList<JitterKey> WeaponEducation { get; init; } = [];

    /// <summary>
    /// 使わない id（名簿・ほかの団体の選手のほかに避ける名前）。作り直して消えた団体の選手と名前が重なって引き直していた選手を、同じファイルのまま保つための表
    /// （docs/RANKING.md「選手を作り直すとき」）。
    /// </summary>
    public IReadOnlyList<string> AvoidIds { get; init; } = [];

    /// <summary>ランキング戦の決まり（<see cref="Ranking.RankingRun"/>）。新人リーグには無い。</summary>
    public RankingRules? Ranking { get; init; }

    /// <summary>教科書ごとの戦い方の一言（登録した新人のプロフィールの「戦い方」の書き出し）。</summary>
    public IReadOnlyDictionary<string, string> StyleText { get; init; } = new Dictionary<string, string>();

    /// <summary>全体の人数。</summary>
    public int Total => Divisions.Sum(d => d.Count);

    /// <summary>組み込みの決まり。</summary>
    public static CircuitConfig Of(string org)
    {
        using var stream = typeof(CircuitConfig).Assembly.GetManifestResourceStream($"{Prefix}{org}.json")
            ?? throw new ArgumentException($"団体 '{org}' の新人リーグの決まり（Orgs/circuit/{org}.json）がありません。", nameof(org));
        using var reader = new StreamReader(stream);
        return FromJson(reader.ReadToEnd());
    }

    /// <summary>JSON から読んで確かめる（壊れていればどこかを書いた <see cref="InvalidDataException"/>）。</summary>
    public static CircuitConfig FromJson(string json)
    {
        CircuitConfig config;
        try
        {
            config = JsonSerializer.Deserialize<CircuitConfig>(json, Options) ?? throw new InvalidDataException("新人リーグの決まりが空です。");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"新人リーグの決まりが読めません: {ex.Message}", ex);
        }

        return config.Validate();
    }

    private CircuitConfig Validate()
    {
        static void Need(bool ok, string message)
        {
            if (!ok)
            {
                throw new InvalidDataException(message);
            }
        }

        Need(Divisions.Count > 0 && Divisions.All(d => d.Count > 0 && d.MinKg <= d.MaxKg), "divisions: 人数は 1 以上・minKg ≤ maxKg にしてください。");
        Need(Divisions.Select(d => d.Id).Distinct().Count() == Divisions.Count, "divisions: 階級が重なっています。");
        Need(Body.MinCm < Body.MaxCm && Body.LimbSd >= 0f && Body.MinMuscle < Body.MaxMuscle, "body の幅が逆です。");
        Need(Age.Min <= Age.Max, "age の幅が逆です。");
        Need(Textbooks.Count > 0 && Textbooks.Values.All(w => w > 0f), "textbooks: 重みは正にしてください。");
        Need(Countries.Count > 0, "countries がありません。");
        foreach (var (id, c) in Countries)
        {
            Need(c.Weight > 0f && c.Roots.Count > 0 && c.Roots.Values.All(w => w > 0f), $"countries.{id}: weight・roots の重みは正にしてください。");
            Need(c.Given.Count > 0 && c.Family.Count > 0, $"countries.{id}: given・family がありません。");
            Need(c.Order is "given" or "family", $"countries.{id}: order は given か family にしてください。");
            foreach (var name in c.Given.Concat(c.Family))
            {
                _ = NamePart.Parse(name, id);
            }
        }

        Need(Loadouts.Count == 0 || Loadouts.Sum(l => l.Count) == Total, "loadouts: 人数の合計を divisions の合計と同じにしてください。");
        Need(Loadouts.All(l => l.Count > 0 && l.Textbooks.Count > 0 && l.Textbooks.Values.All(w => w > 0f)), "loadouts: 人数と教科書の重みは正にしてください。");
        Need(Loadouts.All(l => l.Division is null) || Divisions.All(d => Loadouts.Where(l => l.Division == d.Id).Sum(l => l.Count) == d.Count),
            "loadouts: division を書くなら、部門ごとの人数の合計を divisions の count と同じにしてください。");
        Need(Ranking is null or { Seats: > 0, RoundRobin: > 1, BracketRounds: > 0, RoundRobinRounds: > 0, TitleRounds: > 0, OrderBase: > 0, PlacementRounds: >= 0 }, "ranking の値は正にしてください（roundRobin は 2 以上）。");
        Need(Season.Events > 0 && Season.ProspectRounds > 0 && Season.ChallengeRounds > 0 && Season.BreakSeconds > 0f, "season の値は正にしてください。");
        Need(Retire.NetLosses > 0 && Retire.LosingStreak > 0 && Retire.KoLosses > 0, "retire の値は正にしてください。");
        Need(Register.PerDivision > 0 && Register.MinBouts > 0 && Register.MaxChallenges > 0, "register の値は正にしてください。");
        return this;
    }
}

internal sealed record CircuitDivision(string Id, int Count, int MinKg, int MaxKg);

internal sealed record BodyRange(int MinCm, int MaxCm, float LimbSd, float MinMuscle, float MaxMuscle);

internal sealed record IntRange(int Min, int Max);

internal sealed record JitterKey(string Key, float Min, float Max);

internal sealed record EducationJitter(float Sd, IReadOnlyList<JitterKey> Keys, float Southpaw);

internal sealed record FaceJitter(IReadOnlyList<string> Hairs, IReadOnlyList<string> Beards, float BeardChance, float ValueSd, IReadOnlyList<string> Values);

internal sealed record CountryNames(float Weight, IReadOnlyDictionary<string, float> Roots, string Order, IReadOnlyList<string> Given, IReadOnlyList<string> Family, string? Sep = null, string? English = null);

/// <summary>装備の組: 紹介の言葉・人数・教科書の重み・はめる物・武器の候補（<c>catalog:*</c> は武器カタログの全部）・片手の武器のときの空いた手の物・部門（書けばその部門の席だけに配る。全部の組に書くか、どれにも書かない）。</summary>
internal sealed record Loadout(string Label, int Count, IReadOnlyDictionary<string, float> Textbooks, string Wear, string? OneHandWear = null, IReadOnlyList<string>? Weapons = null, string? Division = null);

/// <summary>ランキング戦の決まり: 選手の並びの番号の始め・階級ごとの順位の席・総当たりの人数（王者を含む）・各段のラウンド数・順位決定戦の回数（全員が 1 回ずつ戦うのを 1 回と数える）。</summary>
internal sealed record RankingRules(int OrderBase, int Seats, int RoundRobin, int BracketRounds, int RoundRobinRounds, int TitleRounds, int PlacementRounds = 0, UpdateRules? Update = null,
    IReadOnlyList<string>? SignatureForms = null);

/// <summary>
/// ランキングの軽い更新（<c>rankleague run --update yes</c>）: トーナメントをせず、前の記録の成績を下敷きに順位決定戦を <paramref name="PlacementRounds"/> 回だけ足す。
/// 前の試合の重みは、版が 1 つ古いごとに <paramref name="OldWeight"/> 倍（体・判断が変わったので、今の試合より当てにならない）。総当たりは王者を含む <paramref name="RoundRobin"/> 人。
/// </summary>
internal sealed record UpdateRules(double OldWeight, int PlacementRounds, int RoundRobin);

internal sealed record SeasonRules(int Events, int ProspectRounds, int ChallengeRounds, float BreakSeconds);

/// <summary>引退の規則（戦績だけから。どれか 1 つで引退）。</summary>
internal sealed record RetireRules(int NetLosses, int LosingStreak, int KoLosses);

internal sealed record RegisterRules(int PerDivision, int MinBouts, int MaxChallenges);

/// <summary>名前の部品（「綴り|表記|読み」）。</summary>
internal sealed record NamePart(string Latin, string Display, string Reading)
{
    public static NamePart Parse(string text, string country)
    {
        var parts = text.Split('|');
        if (parts.Length is < 2 or > 3 || parts.Any(string.IsNullOrWhiteSpace) || !parts[0].All(ch => ch is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or ' ' or '-'))
        {
            throw new InvalidDataException($"countries.{country}: 名前 '{text}' は「綴り（ASCII）|表記|読み」にしてください。");
        }

        return new NamePart(parts[0], parts[1], parts.Length == 3 ? parts[2] : parts[1]);
    }
}
