using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MiniRing.Arena.Hall;

/// <summary>
/// 脳の数（目録の <c>mind.params</c>、docs/plans/LUAU_BRAIN_PLAN.md）を殿堂の練習で磨く遺伝子。教育（入力の側）の値だけ。
/// 仕様のファイル（<c>hall train --brain spec.json</c>）: <c>{ "script": "brain.luau", "params": [ { "name": "attack.bias", "low": -2, "high": 2, "start": 0.5 } ] }</c>。
/// script は仕様のファイルからの相対パス。start が無ければ親の mind.params の値、それも無ければ範囲の中央。CMA-ES の空間は範囲で [0, 1] に正規化。
/// </summary>
internal sealed class BrainGenome
{
    internal sealed record Param(string Name, double Low, double High, double? Start);

    private sealed record SpecDto(string? Script, List<ParamDto>? Params);

    private sealed record ParamDto(string? Name, double? Low, double? High, double? Start);

    private static readonly JsonSerializerOptions Read = new() { PropertyNameCaseInsensitive = true };

    public BrainGenome(string specPath)
    {
        var spec = JsonSerializer.Deserialize<SpecDto>(File.ReadAllText(specPath), Read) ?? throw new InvalidDataException($"{specPath} が読めません。");
        var script = spec.Script ?? throw new InvalidDataException($"{specPath}: script（脳のスクリプトのパス）が要る。");
        Script = File.ReadAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(specPath))!, script));
        Params = [.. (spec.Params ?? throw new InvalidDataException($"{specPath}: params が要る。")).Select(p =>
        {
            var name = p.Name ?? throw new InvalidDataException($"{specPath}: params の name が要る。");
            var (low, high) = (p.Low ?? throw new InvalidDataException($"{name}: low が要る。"), p.High ?? throw new InvalidDataException($"{name}: high が要る。"));
            return !(low < high) || (p.Start is { } s && (s < low || s > high))
                ? throw new InvalidDataException($"{name}: low < high、start はその間に。")
                : new Param(name, low, high, p.Start);
        })];
        if (Params.Count is 0 or > 30)
        {
            throw new InvalidDataException($"{specPath}: params は 1〜30 個（CMA-ES の次元の上限）。");
        }
    }

    /// <summary>脳のスクリプトの中身（候補のパッケージの mind/brain.luau に書く）。</summary>
    public string Script { get; }

    public IReadOnlyList<Param> Params { get; }

    public int Dimension => Params.Count;

    /// <summary>親の mind.params（無ければ start か中央）を正規化の空間へ。</summary>
    public double[] Encode(IReadOnlyDictionary<string, double>? parent)
        => [.. Params.Select(p => Math.Clamp(((parent is not null && parent.TryGetValue(p.Name, out var v) ? v : p.Start ?? ((p.Low + p.High) / 2)) - p.Low) / (p.High - p.Low), 0d, 1d))];

    /// <summary>正規化の空間の点を mind.params へ（親の params に重ねる: 磨かない鍵は親のまま）。</summary>
    public JsonObject Decode(IReadOnlyList<double> x, IReadOnlyDictionary<string, double>? parent)
    {
        var result = new JsonObject();
        foreach (var (k, v) in parent ?? new Dictionary<string, double>())
        {
            result[k] = v;
        }

        for (var i = 0; i < Dimension; i++)
        {
            var p = Params[i];
            result[p.Name] = Math.Round(p.Low + (Math.Clamp(x[i], 0d, 1d) * (p.High - p.Low)), 4, MidpointRounding.ToEven);
        }

        return result;
    }

    public string Describe(IReadOnlyList<double> x)
        => string.Join(", ", Params.Select((p, i) => string.Create(CultureInfo.InvariantCulture, $"{p.Name} {Math.Round(p.Low + (Math.Clamp(x[i], 0d, 1d) * (p.High - p.Low)), 3)}")));

    /// <summary>
    /// 候補をパッケージのフォルダ（<c>&lt;dir&gt;/&lt;id&gt;/fighter.json</c> と <c>mind/brain.luau</c>）として書き、フォルダのパスを返す。
    /// </summary>
    public string WritePackage(string dir, string id, JsonObject parentNode, JsonObject parameters, JsonObject? record = null)
    {
        var folder = Path.Combine(dir, id);
        Directory.CreateDirectory(Path.Combine(folder, "mind"));
        var node = parentNode.DeepClone().AsObject();
        node["id"] = id;
        node["mind"] = new JsonObject { ["scripts"] = new JsonArray("mind/brain.luau"), ["params"] = parameters };
        if (record is not null)
        {
            var records = node["record"] as JsonArray ?? [];
            node["record"] = records;
            records.Add(record);
        }

        File.WriteAllText(Path.Combine(folder, "fighter.json"), node.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        File.WriteAllText(Path.Combine(folder, "mind", "brain.luau"), Script);
        return folder;
    }
}
