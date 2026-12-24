using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace MiniRing.FighterKit;

/// <summary>スキーマに合わない所 1 つ: JSON の中の場所（<c>body.build.height</c> の形）と、日本語・英語の説明。</summary>
internal sealed record SchemaError(string Path, string Message, string MessageEn);

/// <summary>
/// 目録のスキーマ（<c>schemas/fighter.schema.json</c>）で JSON を確かめる。JSON Schema 2020-12 のうち、このスキーマが使う語だけを読む:
/// <c>type・properties・required・additionalProperties・items・enum・const・minimum・maximum・minItems・maxItems・minLength・pattern・$ref（#/$defs/…）・anyOf</c>。
/// 知らない語があれば例外で止める（黙って見逃さない）。説明の語（description・title・$schema・$id）は読まない。
/// 値の最終的な判定はゲームの読み込み。ここは、どの欄が悪いかを場所つきで先に言うためのもの。
/// </summary>
internal sealed class SchemaValidator
{
    private static readonly HashSet<string> Known = ["$schema", "$id", "title", "description", "$defs", "type", "properties", "required", "additionalProperties",
        "items", "enum", "const", "minimum", "maximum", "minItems", "maxItems", "minLength", "pattern", "$ref", "anyOf"];

    private readonly JsonObject _root;

    public SchemaValidator(JsonObject root) => _root = root ?? throw new ArgumentNullException(nameof(root));

    /// <summary>組み込みの目録のスキーマ（実行ファイルに埋め込んだ物。横の schemas/ にも同じ物を置く）。</summary>
    public static SchemaValidator Fighter { get; } = new(LoadEmbedded());

    /// <summary>組み込みのスキーマの文字。</summary>
    public static string FighterSchemaText
    {
        get
        {
            using var stream = typeof(SchemaValidator).Assembly.GetManifestResourceStream("MiniRing.FighterKit.fighter.schema.json")
                ?? throw new InvalidOperationException("組み込みのスキーマ fighter.schema.json が見つかりません（MiniRing.FighterKit.csproj の EmbeddedResource）。");
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
    }

    private static JsonObject LoadEmbedded() => JsonNode.Parse(FighterSchemaText) as JsonObject ?? throw new InvalidOperationException("スキーマがオブジェクトではありません。");

    /// <summary>JSON の文字を確かめる。読めなければ 1 つの誤り（場所は空）。</summary>
    public IReadOnlyList<SchemaError> Validate(string json)
    {
        JsonNode? node;
        try
        {
            node = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        }
        catch (JsonException e)
        {
            return [new SchemaError("", $"JSON が読めません: {e.Message}", $"Invalid JSON: {e.Message}")];
        }

        var errors = new List<SchemaError>();
        Check(node, _root, "", errors);
        return errors;
    }

    private void Check(JsonNode? value, JsonNode? schemaNode, string path, List<SchemaError> errors)
    {
        if (schemaNode is not JsonObject schema)
        {
            throw new InvalidOperationException($"スキーマの {path} がオブジェクトではありません。");
        }

        foreach (var key in schema.Select(p => p.Key))
        {
            if (!Known.Contains(key))
            {
                throw new InvalidOperationException($"スキーマの語 '{key}'（{path}）はこの検証では読めません。");
            }
        }

        if (schema["$ref"] is JsonValue reference)
        {
            Check(value, Resolve(reference.GetValue<string>()), path, errors);
        }

        if (schema["anyOf"] is JsonArray alternatives)
        {
            // どれか 1 つに合えばよい。どれにも合わなければ、先頭（いちばん普通の書き方）の誤りを出す。
            List<SchemaError>? first = null;
            foreach (var alternative in alternatives)
            {
                var found = new List<SchemaError>();
                Check(value, alternative, path, found);
                if (found.Count == 0)
                {
                    first = null;
                    break;
                }

                first ??= found;
            }

            errors.AddRange(first ?? []);
        }

        var at = path.Length == 0 ? "(根)" : path;
        var atEn = path.Length == 0 ? "(root)" : path;
        if (schema["const"] is { } constant && !JsonNode.DeepEquals(value, constant))
        {
            errors.Add(new SchemaError(path, $"{at} は {constant.ToJsonString()} にしてください。", $"{atEn} must be {constant.ToJsonString()}."));
            return;
        }

        if (schema.ContainsKey("enum"))
        {
            var options = schema["enum"]!.AsArray();
            if (!options.Any(o => JsonNode.DeepEquals(o, value)))
            {
                var list = string.Join(", ", options.Select(o => o?.ToJsonString() ?? "null"));
                errors.Add(new SchemaError(path, $"{at} の値 {value?.ToJsonString() ?? "null"} は選べません（{list}）。", $"{atEn}: {value?.ToJsonString() ?? "null"} is not one of {list}."));
                return;
            }
        }

        if (schema["type"] is { } type && !TypeMatches(value, type))
        {
            var expected = type is JsonArray many ? string.Join("|", many.Select(t => t!.GetValue<string>())) : type.GetValue<string>();
            errors.Add(new SchemaError(path, $"{at} は {expected} にしてください（今は {KindOf(value)}）。", $"{atEn} must be {expected} (found {KindOf(value)})."));
            return;
        }

        switch (value)
        {
            case JsonObject obj:
                CheckObject(obj, schema, path, errors);
                break;
            case JsonArray array:
                CheckArray(array, schema, path, errors);
                break;
            case JsonValue scalar:
                CheckScalar(scalar, schema, path, errors);
                break;
        }
    }

    private void CheckObject(JsonObject obj, JsonObject schema, string path, List<SchemaError> errors)
    {
        var properties = schema["properties"] as JsonObject;
        foreach (var required in (schema["required"] as JsonArray)?.Select(r => r!.GetValue<string>()) ?? [])
        {
            if (!obj.ContainsKey(required))
            {
                var field = Join(path, required);
                errors.Add(new SchemaError(field, $"{field} がありません（必須）。", $"{field} is required."));
            }
        }

        foreach (var (name, child) in obj)
        {
            var field = Join(path, name);
            if (properties?[name] is { } propertySchema)
            {
                Check(child, propertySchema, field, errors);
            }
            else if (schema["additionalProperties"] is JsonValue allowed && !allowed.GetValue<bool>())
            {
                var known = properties is null ? "" : string.Join(", ", properties.Select(p => p.Key));
                errors.Add(new SchemaError(field, $"{field} は知らない欄です（書ける欄: {known}）。綴りと大文字・小文字を確かめてください。",
                    $"{field} is not a known field (allowed: {known}). Check spelling and case."));
            }
            else if (schema["additionalProperties"] is JsonObject additional)
            {
                Check(child, additional, field, errors);
            }
        }
    }

    private void CheckArray(JsonArray array, JsonObject schema, string path, List<SchemaError> errors)
    {
        if (schema["minItems"] is { } min && array.Count < min.GetValue<int>())
        {
            errors.Add(new SchemaError(path, $"{path} は {min} 個以上にしてください（今は {array.Count} 個）。", $"{path} needs at least {min} items (found {array.Count})."));
        }

        if (schema["maxItems"] is { } max && array.Count > max.GetValue<int>())
        {
            errors.Add(new SchemaError(path, $"{path} は {max} 個までにしてください（今は {array.Count} 個）。", $"{path} allows at most {max} items (found {array.Count})."));
        }

        if (schema["items"] is { } items)
        {
            for (var i = 0; i < array.Count; i++)
            {
                Check(array[i], items, string.Create(CultureInfo.InvariantCulture, $"{path}[{i}]"), errors);
            }
        }
    }

    private static void CheckScalar(JsonValue scalar, JsonObject schema, string path, List<SchemaError> errors)
    {
        if (scalar.TryGetValue<double>(out var number))
        {
            if (schema["minimum"] is { } min && number < min.GetValue<double>())
            {
                errors.Add(new SchemaError(path, $"{path} = {Num(number)} は {min} 以上にしてください。", $"{path} = {Num(number)} must be >= {min}."));
            }

            if (schema["maximum"] is { } max && number > max.GetValue<double>())
            {
                errors.Add(new SchemaError(path, $"{path} = {Num(number)} は {max} 以下にしてください。", $"{path} = {Num(number)} must be <= {max}."));
            }
        }

        if (scalar.TryGetValue<string>(out var text))
        {
            if (schema["minLength"] is { } minLength && text.Length < minLength.GetValue<int>())
            {
                errors.Add(new SchemaError(path, $"{path} が空です。", $"{path} must not be empty."));
            }
            else if (schema["pattern"] is { } pattern && !Regex.IsMatch(text, pattern.GetValue<string>(), RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)))
            {
                errors.Add(new SchemaError(path, $"{path} = \"{text}\" は形 {pattern} に合いません。", $"{path} = \"{text}\" does not match {pattern}."));
            }
        }
    }

    private JsonNode Resolve(string reference)
    {
        const string prefix = "#/$defs/";
        if (!reference.StartsWith(prefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"スキーマの $ref '{reference}' は #/$defs/<名前> だけ読めます。");
        }

        return _root["$defs"]?[reference[prefix.Length..]] ?? throw new InvalidOperationException($"スキーマの $ref '{reference}' が見つかりません。");
    }

    private static bool TypeMatches(JsonNode? value, JsonNode type)
        => type is JsonArray many ? many.Any(t => IsKind(value, t!.GetValue<string>())) : IsKind(value, type.GetValue<string>());

    private static bool IsKind(JsonNode? value, string kind) => kind switch
    {
        "null" => value is null,
        "object" => value is JsonObject,
        "array" => value is JsonArray,
        "string" => value is JsonValue v && v.GetValueKind() == JsonValueKind.String,
        "boolean" => value is JsonValue v && v.GetValueKind() is JsonValueKind.True or JsonValueKind.False,
        "number" => value is JsonValue v && v.GetValueKind() == JsonValueKind.Number,
        "integer" => value is JsonValue v && v.GetValueKind() == JsonValueKind.Number && v.TryGetValue<double>(out var d) && Math.Floor(d) == d,
        _ => throw new InvalidOperationException($"スキーマの type '{kind}' は読めません。"),
    };

    private static string KindOf(JsonNode? value) => value switch
    {
        null => "null",
        JsonObject => "object",
        JsonArray => "array",
        JsonValue v => v.GetValueKind() switch
        {
            JsonValueKind.String => "string",
            JsonValueKind.Number => "number",
            JsonValueKind.True or JsonValueKind.False => "boolean",
            _ => "value",
        },
        _ => "value",
    };

    private static string Join(string path, string name) => path.Length == 0 ? name : $"{path}.{name}";

    private static string Num(double v) => v.ToString("0.####", CultureInfo.InvariantCulture);
}
