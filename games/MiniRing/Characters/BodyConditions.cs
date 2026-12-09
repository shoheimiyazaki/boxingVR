using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using MiniRing.Materials;

namespace MiniRing.Characters;

/// <summary>
/// 体の状態の束（2026-12-09、docs/plans/BODY_CONDITION_PLAN.md）: 骨粗鬆症・心不全・鍛えた心臓のような、名前の付いた組織の係数の組（<see cref="TissueCondition"/>）。
/// 1 つ 1 ファイル（<c>games/MiniRing/Characters/conditions/&lt;id&gt;.json</c>）のデータで、コードに状態の名前の分岐は無い（CLAUDE.md §1.3）。
/// キャラクターファイルの <c>body.conditions</c>（id の並び）と <c>body.tissues</c>（そのキャラだけの係数）を掛け合わせて、体（<see cref="BodyBuild.Condition"/>）に乗せる。
/// </summary>
public static class BodyConditions
{
    private const string Prefix = "MiniRing.Characters.conditions.";

    private static readonly Lazy<IReadOnlyDictionary<string, BodyConditionEntry>> All = new(LoadAll);

    /// <summary>持っている状態の束（id の順）。</summary>
    public static IReadOnlyList<BodyConditionEntry> Entries => [.. All.Value.Values.OrderBy(e => e.Id, StringComparer.Ordinal)];

    /// <summary>id の状態の束。無ければ、ある id を書いた例外。</summary>
    public static BodyConditionEntry Get(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return All.Value.TryGetValue(id, out var entry) ? entry
            : throw new InvalidDataException($"体の状態 '{id}' はありません（{string.Join(", ", All.Value.Keys.Order(StringComparer.Ordinal))}）。");
    }

    /// <summary>状態の束 <paramref name="ids"/> と、キャラだけの係数 <paramref name="own"/> を掛け合わせた組織の状態（検証済み）。</summary>
    public static TissueCondition Combine(IReadOnlyList<string> ids, TissueCondition own)
    {
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(own);
        if (ids.Any(string.IsNullOrEmpty))
        {
            throw new InvalidDataException("body.conditions に空の id があります。");
        }

        if (ids.Distinct(StringComparer.Ordinal).Count() != ids.Count)
        {
            throw new InvalidDataException($"body.conditions に同じ状態が 2 回あります（{string.Join(", ", ids)}）。");
        }

        var condition = ids.Aggregate(own, (c, id) => c.Times(Get(id).Tissues));
        try
        {
            return condition.Validate();
        }
        catch (ArgumentOutOfRangeException ex)
        {
            throw new InvalidDataException($"体の状態を掛け合わせた値が範囲の外です: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// 組織の係数の JSON（<c>{"bone": {"density": 0.75}, "heart": {"power": 0.45}}</c>）を読む。組織は skin・muscle・bone・organ・nerve（機械の値: density・strength・give・tensile・
    /// stiffness・friction）、muscle は働きの値（force・speed・oxygen・vessel）も、heart は power、lung は power・store。知らない名前・範囲の外の値は理由付きで拒む（入力の境界）。
    /// </summary>
    public static TissueCondition ParseTissues(JsonNode? node, string where)
    {
        ArgumentNullException.ThrowIfNull(where);
        if (node is null)
        {
            return TissueCondition.None;
        }

        if (node is not JsonObject tissues)
        {
            throw new InvalidDataException($"{where} は組織ごとの係数のオブジェクトにしてください。");
        }

        var c = TissueCondition.None;
        foreach (var (tissue, value) in tissues)
        {
            if (value is not JsonObject values)
            {
                throw new InvalidDataException($"{where}.{tissue} は係数のオブジェクトにしてください。");
            }

            float Read(string name)
            {
                var raw = values[name];
                if (raw is null)
                {
                    return 1f;
                }

                var v = raw.GetValueKind() == JsonValueKind.Number ? raw.GetValue<float>()
                    : throw new InvalidDataException($"{where}.{tissue}.{name} は数にしてください。");
                return v;
            }

            string[] allowed = tissue switch
            {
                "skin" or "bone" or "organ" or "nerve" => Mechanical,
                "muscle" => [.. Mechanical, "force", "speed", "oxygen", "vessel"],
                "heart" => ["power"],
                "lung" => ["power", "store"],
                _ => throw new InvalidDataException($"{where} の組織 '{tissue}' は知りません（skin・muscle・bone・organ・nerve・heart・lung）。"),
            };
            if (values.Select(p => p.Key).FirstOrDefault(k => !allowed.Contains(k, StringComparer.Ordinal)) is { } unknown)
            {
                throw new InvalidDataException($"{where}.{tissue} の係数 '{unknown}' は知りません（{string.Join("・", allowed)}）。");
            }

            MaterialFactors Factors() => new(Read("density"), Read("strength"), Read("give"), Read("tensile"), Read("stiffness"), Read("friction"));
            c = tissue switch
            {
                "skin" => c with { Skin = Factors() },
                "bone" => c with { Bone = Factors() },
                "organ" => c with { Organ = Factors() },
                "nerve" => c with { Nerve = Factors() },
                "muscle" => c with { Muscle = Factors(), MuscleForce = Read("force"), MuscleSpeed = Read("speed"), MuscleOxygen = Read("oxygen"), MuscleVessel = Read("vessel") },
                "heart" => c with { HeartPower = Read("power") },
                _ => c with { LungPower = Read("power"), LungStore = Read("store") },
            };
        }

        try
        {
            return c.Validate();
        }
        catch (ArgumentOutOfRangeException ex)
        {
            throw new InvalidDataException($"{where}: {ex.Message}", ex);
        }
    }

    /// <summary>組織の係数を JSON に書く（1 でない係数だけ。<see cref="ParseTissues"/> の逆）。全部 1 なら null。</summary>
    public static JsonObject? TissuesNode(TissueCondition condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        if (condition.IsNone)
        {
            return null;
        }

        var root = new JsonObject();
        foreach (var (name, value) in condition.Values().Where(v => v.Value != 1f))
        {
            var dot = name.IndexOf('.', StringComparison.Ordinal);
            var (tissue, key) = (name[..dot], name[(dot + 1)..]);
            if (root[tissue] is not JsonObject node)
            {
                node = [];
                root[tissue] = node;
            }

            node[key] = value;
        }

        return root;
    }

    private static readonly string[] Mechanical = ["density", "strength", "give", "tensile", "stiffness", "friction"];

    private static Dictionary<string, BodyConditionEntry> LoadAll()
    {
        var assembly = typeof(BodyConditions).Assembly;
        var entries = new Dictionary<string, BodyConditionEntry>(StringComparer.Ordinal);
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(Prefix, StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            var id = name[Prefix.Length..^".json".Length];
            entries[id] = Parse(id, Read(assembly, name));
        }

        return entries;
    }

    private static string Read(Assembly assembly, string name)
    {
        using var stream = assembly.GetManifestResourceStream(name) ?? throw new InvalidDataException($"体の状態のファイル {name} が読めません。");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>状態の束のファイル 1 つを読む（id はファイル名。<c>name</c>・<c>summary</c>・<c>sources</c>・<c>tissues</c>）。</summary>
    public static BodyConditionEntry Parse(string id, string json)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(json);
        var where = $"体の状態 {id}";
        var root = JsonNode.Parse(json) as JsonObject ?? throw new InvalidDataException($"{where} のファイルはオブジェクトにしてください。");
        string Text(string key) => root[key] is JsonValue v && v.GetValueKind() == JsonValueKind.String && v.GetValue<string>() is { Length: > 0 } text ? text
            : throw new InvalidDataException($"{where} の {key} は空でない文字列にしてください。");
        var sources = root["sources"] as JsonArray ?? throw new InvalidDataException($"{where} に sources（係数の出典）がありません。");
        if (sources.Count == 0 || sources.Any(s => s is not JsonValue v || v.GetValueKind() != JsonValueKind.String))
        {
            throw new InvalidDataException($"{where} の sources は係数の根拠の文字列の並びにしてください。");
        }

        var tissues = ParseTissues(root["tissues"], $"{where}.tissues");
        if (tissues.IsNone)
        {
            throw new InvalidDataException($"{where} の tissues に係数がありません。");
        }

        return new BodyConditionEntry(id, Text("name"), Text("summary"), [.. sources.Select(s => s!.GetValue<string>())], tissues);
    }
}

/// <summary>状態の束の 1 つ（<see cref="BodyConditions"/>）。</summary>
/// <param name="Id">ファイル名の id（<c>osteoporosis</c>）。</param>
/// <param name="Name">表示名。</param>
/// <param name="Summary">物理として何が変わるか（1〜2 文）。</param>
/// <param name="Sources">係数の出典。</param>
/// <param name="Tissues">組織の係数。</param>
public sealed record BodyConditionEntry(string Id, string Name, string Summary, IReadOnlyList<string> Sources, TissueCondition Tissues);
