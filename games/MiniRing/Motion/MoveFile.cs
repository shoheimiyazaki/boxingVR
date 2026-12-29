using System.Text.Json;
using System.Text.Json.Serialization;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.Motion;

/// <summary>A portable, validated description of a technique; execution remains separate.</summary>
public sealed record MoveFile
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        IncludeFields = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public required string Id { get; init; }
    public required string Kind { get; init; }
    public PunchMove? Punch { get; init; }
    public FlowForms.Cut[]? Cuts { get; init; }
    public float[]? Gaps { get; init; }

    /// <summary><c>kind: "combo"</c>: 拳の連打の手順（技の名前。組み込みの拳か、同じパッケージの新しい拳）。</summary>
    public string[]? Steps { get; init; }

    /// <summary><c>kind: "combo"</c>: 次の拳までの間（前の拳の時間に対する割合。省けば 0.55）。</summary>
    public float? Gap { get; init; }

    /// <summary>
    /// 新しい拳・連打を選ぶ重み（教科書の型の重みと同じ物差し。省けば 1。0 なら自分からは選ばず、打ち返し・教育・脳から名前で呼ぶ）。
    /// 教育（<c>education.style.ComboWeights</c>）に同じ名前があればそちら。武器の型の重みは <c>education.weaponBot.TechniqueWeights</c> に書く。
    /// </summary>
    public float? Weight { get; init; }
    public Dictionary<string, MoveRange>? Tunable { get; init; }

    /// <summary>重みの上限（教科書の重みは 0〜5 ほど）。</summary>
    public const float MaxWeight = 100f;

    public static MoveFile Load(string path) => Parse(File.ReadAllText(path), path);

    public static MoveFile Parse(string text, string path)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            CheckShape(document.RootElement);
            var move = JsonSerializer.Deserialize<MoveFile>(text, Json)
                ?? throw new InvalidDataException("empty document");
            move.Validate();
            return move;
        }
        catch (Exception e) when (e is JsonException or InvalidDataException or ArgumentException or InvalidOperationException)
        {
            throw new InvalidDataException($"{path}: {e.Message}", e);
        }
    }

    public void Save(string path)
    {
        Validate();
        File.WriteAllText(path, JsonSerializer.Serialize(this, Json) + "\n");
    }

    public void Validate()
    {
        if (!FighterPackage.IsValidId(Id))
        {
            throw new InvalidDataException("id: expected lowercase identifier");
        }

        if (Weight is { } weight)
        {
            CheckRange("weight", weight, 0f, MaxWeight);
            if (Kind == "flow" || (Kind == "punch" && PunchBook.Names.ContainsKey(Id)))
            {
                throw new InvalidDataException("weight: only for new punches and combos (write weapon form weights in education.weaponBot.TechniqueWeights, built-in combo weights in education.style.ComboWeights)");
            }
        }

        if (Kind != "combo" && (Steps is not null || Gap is not null))
        {
            throw new InvalidDataException("steps/gap: only for kind combo");
        }

        if (Kind == "combo")
        {
            if (Punch is not null || Cuts is not null || Gaps is not null || Steps is not { Length: > 0 and <= CustomCombo.MaxSteps } || Steps.Any(string.IsNullOrEmpty))
            {
                throw new InvalidDataException($"steps: expected 1..{CustomCombo.MaxSteps} punch names only");
            }

            CheckRange("gap", Gap ?? new CustomCombo(Steps).Gap, CustomCombo.GapRange.Min, CustomCombo.GapRange.Max);
        }
        else if (Kind == "punch")
        {
            if (Punch is null || Cuts is not null || Gaps is not null)
            {
                throw new InvalidDataException("punch: expected punch only");
            }

            if (PunchBook.Names.TryGetValue(Id, out var technique))
            {
                var original = PunchBook.Default.MoveOf(technique);
                if (Punch.Lead != original.Lead) { throw new InvalidDataException($"lead: expected {original.Lead}, got {Punch.Lead}"); }
                if (Punch.ToBody != original.ToBody) { throw new InvalidDataException($"toBody: expected {original.ToBody}, got {Punch.ToBody}"); }
                if (technique != Technique.Feint && Punch.Extend != 1f) { throw new InvalidDataException($"extend: expected 1, got {Punch.Extend}"); }
            }

            foreach (var range in PunchRanges.Tunable)
            {
                var value = (float)typeof(PunchMove).GetProperty(range.Name)!.GetValue(Punch)!;
                CheckRange(range.Name, value, range.Min, range.Max);
            }
            if (Punch.Extend != 1f)
            {
                CheckRange("extend", Punch.Extend, PunchRanges.FeintExtend.Min, PunchRanges.FeintExtend.Max);
            }
        }
        else if (Kind == "flow")
        {
            if (Punch is not null || Cuts is null || Cuts.Length == 0 || Gaps is null || Gaps.Length != Cuts.Length - 1)
            {
                throw new InvalidDataException("cuts/gaps: expected nonempty cuts and one fewer gaps");
            }

            foreach (var gap in Gaps)
            {
                CheckRange("gaps", gap, 0f, float.MaxValue);
            }

            foreach (var cut in Cuts)
            {
                if (cut is null)
                {
                    throw new InvalidDataException("cuts: null cut");
                }

                CheckKeys("hand", cut.Hand, k => k.Time);
                CheckKeys("torso", cut.Torso, k => k.Time);
                CheckKeys("hip", cut.Hip, k => k.Time);
                CheckKeys("legs", cut.Legs, k => k.Time);
                CheckKeys("strikes", cut.Strikes, k => k);
                if (cut.Left is not null)
                {
                    CheckKeys("left", cut.Left, k => k.Time);
                    if (cut.Left[^1].Time > cut.Hand[^1].Time)
                    {
                        throw new InvalidDataException("cuts: left key times must fit within hand trajectory");
                    }
                }

                CheckFinite("cuts", JsonSerializer.SerializeToElement(cut, Json));
                if (cut.Hand[0].Time <= 0 || cut.Torso[^1].Time > cut.Hand[^1].Time || cut.Hip[^1].Time > cut.Hand[^1].Time || cut.Legs[^1].Time > cut.Hand[^1].Time)
                {
                    throw new InvalidDataException("cuts: key times must fit within hand trajectory");
                }
            }
        }
        else
        {
            throw new InvalidDataException("kind: expected punch, combo or flow");
        }

        if (Tunable is not null)
        {
            foreach (var (name, range) in Tunable)
            {
                var allowed = PunchRanges.Tunable.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
                if (Kind != "punch" || allowed.Name is null || range is null)
                {
                    throw new InvalidDataException($"tunable.{name}: unknown field");
                }

                CheckRange($"tunable.{name}.min", range.Min, allowed.Min, allowed.Max);
                CheckRange($"tunable.{name}.max", range.Max, range.Min, allowed.Max);
            }
        }
    }

    private static void CheckShape(JsonElement root)
    {
        CheckDuplicates(root, "$");
        Require(root, "id", "kind");
        if (root.TryGetProperty("tunable", out var tunable) && tunable.ValueKind == JsonValueKind.Object)
        {
            foreach (var entry in tunable.EnumerateObject())
            {
                Require(entry.Value, "min", "max");
            }
        }        if (root.TryGetProperty("kind", out var kind) && kind.ValueKind == JsonValueKind.String && kind.GetString() == "punch")
        {
            Require(root, "punch");
            Require(root.GetProperty("punch"), "lead", "lateral", "low", "overshoot", "duration", "toBody", "headShiftX", "headShiftY", "headShiftZ", "stepIn", "extend", "sweep");
        }
        if (root.TryGetProperty("kind", out kind) && kind.ValueKind == JsonValueKind.String && kind.GetString() == "flow")
        {
            Require(root, "cuts", "gaps");
            foreach (var cut in root.GetProperty("cuts").EnumerateArray())
            {
                Require(cut, "hand", "torso", "hip", "legs", "strikes");
                foreach (var key in cut.GetProperty("hand").EnumerateArray().Concat(cut.TryGetProperty("left", out var second) && second.ValueKind == JsonValueKind.Array ? second.EnumerateArray() : Enumerable.Empty<JsonElement>()))
                {
                    Require(key, "time", "fist", "axis", "side");
                    foreach (var vector in new[] { "fist", "axis", "side" })
                    {
                        Require(key.GetProperty(vector), "x", "y", "z");
                    }
                }
                foreach (var key in cut.GetProperty("torso").EnumerateArray()) { Require(key, "time", "lean", "twist"); }
                foreach (var key in cut.GetProperty("hip").EnumerateArray()) { Require(key, "time", "hip"); }
                foreach (var key in cut.GetProperty("legs").EnumerateArray()) { Require(key, "time", "drop", "shift"); }
            }
        }
    }

    private static void Require(JsonElement element, params string[] names)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException($"{string.Join('/', names)}: expected object");
        }
        foreach (var name in names)
        {
            if (!element.TryGetProperty(name, out _))
            {
                throw new InvalidDataException($"{name}: missing field");
            }
        }
    }

    private static void CheckDuplicates(JsonElement element, string path)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                if (!names.Add(property.Name))
                {
                    throw new InvalidDataException($"{path}.{property.Name}: duplicate field");
                }
                CheckDuplicates(property.Value, path + "." + property.Name);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in element.EnumerateArray()) { CheckDuplicates(child, path); }
        }
    }
    private static void CheckRange(string field, float value, float min, float max)
    {
        if (!float.IsFinite(value) || value < min || value > max)
        {
            throw new InvalidDataException($"{field}: expected {min}..{max}, got {value}");
        }
    }

    private static void CheckKeys<T>(string field, T[]? keys, Func<T, float> time)
    {
        if (keys is null || keys.Length == 0)
        {
            throw new InvalidDataException($"{field}: empty keys");
        }

        var previous = 0f;
        foreach (var key in keys)
        {
            var current = time(key);
            if (!float.IsFinite(current) || current <= previous)
            {
                throw new InvalidDataException($"{field}.time: times must increase from zero");
            }

            previous = current;
        }
    }

    private static void CheckFinite(string field, JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Number && (!element.TryGetSingle(out var n) || !float.IsFinite(n)))
        {
            throw new InvalidDataException($"{field}: non-finite number");
        }

        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in element.EnumerateObject())
            {
                CheckFinite($"{field}.{p.Name}", p.Value);
            }
        }

        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var value in element.EnumerateArray())
            {
                CheckFinite(field, value);
            }
        }
    }
}

public sealed record MoveRange(float Min, float Max);
