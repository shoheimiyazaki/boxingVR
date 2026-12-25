using System.Text.Json;
using System.Text.Json.Nodes;
using MiniRing.Arena.Circuit;
using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Arena.Ranking;

/// <summary>癖 1 つ: 名前・攻略のヒント・拳のボットへの差分・武器の教科書への差分・得意技の重みの倍率（<see cref="FighterQuirks"/>）。</summary>
internal sealed record Quirk(string Id, string Ja, string Hint, JsonObject? Style = null, JsonObject? WeaponBot = null, IReadOnlyList<string>? Textbooks = null, float? Signature = null);

/// <summary>選んだ癖と得意技（<see cref="SignatureId"/> = 技の id。武器を握らない人・得意技にできる型が無い武器は null）。</summary>
internal sealed record QuirkPick(Quirk Quirk, string? SignatureId, string? SignatureName)
{
    /// <summary>一言に足す言葉（「癖『せっかち』…・得意技『薪割り』」）。</summary>
    public string Words => $"癖「{Quirk.Ja}」{Quirk.Hint}" + (SignatureName is { } s ? $"・得意技「{s}」" : "");
}

/// <summary>
/// ランキングの選手の癖の表（組み込みの <c>Orgs/ranking/quirks.json</c>、docs/RANKING.md「選手の癖」）。癖は戦い方（教育）の値の差分だけで、体の強さは変えない（CLAUDE.md §1.8）。
/// </summary>
internal sealed record FighterQuirks(float SignatureWeight, IReadOnlyList<Quirk> Fist, IReadOnlyList<Quirk> Weapon, IReadOnlyDictionary<string, string> Forms)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
    };

    private static readonly Lazy<FighterQuirks> Table = new(() =>
    {
        using var stream = typeof(FighterQuirks).Assembly.GetManifestResourceStream("MiniRing.Arena.RankingRules.quirks.json") ?? throw new InvalidDataException("Orgs/ranking/quirks.json がありません。");
        return JsonSerializer.Deserialize<FighterQuirks>(stream, Options) ?? throw new InvalidDataException("Orgs/ranking/quirks.json が空です。");
    });

    public static FighterQuirks Default => Table.Value;

    /// <summary>1 人の癖を選ぶ（武器を握れば武器の癖と得意技、握らなければ教科書に合う拳・蹴りの癖）。<paramref name="issued"/> は、団体が武器を渡すときの、使ってよい型だけの重み（得意技はその中から）。</summary>
    public QuirkPick Pick(CircuitRandom rng, string textbook, WeaponKind? weapon, IReadOnlyDictionary<string, float>? issued = null)
    {
        ArgumentNullException.ThrowIfNull(rng);
        if (weapon is not { } armed)
        {
            return new QuirkPick(rng.Pick([.. Fist.Where(q => q.Textbooks?.Contains(textbook) ?? true)]), null, null);
        }

        var quirk = rng.Pick(Weapon);
        var weights = issued ?? WeaponCatalog.Textbook(armed).TechniqueWeights;
        var moves = issued is null && WeaponMovesets.FamilyOf(armed) is { } family ? [.. family.Moves.Keys]
            : FormSwordsman.FormNames(armed).Where(n => Forms.ContainsKey(n) && (weights?.GetValueOrDefault(n, 1f) ?? 1f) > 0f).ToList();
        var signature = moves.Count > 0 ? rng.Pick(moves) : null;
        return new QuirkPick(quirk, signature, signature is null ? null : WeaponMovesets.Names.TryGetValue(signature, out var label) ? label.Ja : Forms[signature]);
    }

    /// <summary>武器の教科書への差分（癖の差分と、得意技の重み = 教科書の重み × 倍率）。</summary>
    public JsonObject WeaponDiff(QuirkPick pick, WeaponKind weapon, IReadOnlyDictionary<string, float>? issued = null)
    {
        ArgumentNullException.ThrowIfNull(pick);
        var diff = pick.Quirk.WeaponBot?.DeepClone().AsObject() ?? [];
        if (pick.SignatureId is { } id && (pick.Quirk.Signature ?? SignatureWeight) is var times && times != 1f)
        {
            var under = (issued ?? WeaponCatalog.Textbook(weapon).TechniqueWeights)?.GetValueOrDefault(id, 1f) ?? 1f;
            diff["TechniqueWeights"] = new JsonObject { [id] = MathF.Round(under * times, 3) };
        }

        return diff;
    }
}
