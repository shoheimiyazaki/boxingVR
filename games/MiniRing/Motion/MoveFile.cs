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
    };

    public required string Id { get; init; }
    public required string Kind { get; init; }
    public PunchMove? Punch { get; init; }
    public FlowForms.Cut[]? Cuts { get; init; }
    public float[]? Gaps { get; init; }
    public Dictionary<string, MoveRange>? Tunable { get; init; }

    public static MoveFile Load(string path) => Parse(File.ReadAllText(path), path);

    public static MoveFile Parse(string text, string path)
    {
        try
        {
            var move = JsonSerializer.Deserialize<MoveFile>(text, Json)
                ?? throw new InvalidDataException("empty document");
            move.Validate();
            return move;
        }
        catch (Exception e) when (e is JsonException or InvalidDataException or ArgumentException)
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

        if (Kind == "punch")
        {
            if (Punch is null || Cuts is not null || Gaps is not null)
            {
                throw new InvalidDataException("punch: expected punch only");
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
                CheckFinite("cuts", JsonSerializer.SerializeToElement(cut, Json));
                if (cut.Hand[0].Time <= 0 || cut.Torso[^1].Time > cut.Hand[^1].Time || cut.Hip[^1].Time > cut.Hand[^1].Time || cut.Legs[^1].Time > cut.Hand[^1].Time)
                {
                    throw new InvalidDataException("cuts: key times must fit within hand trajectory");
                }
            }
        }
        else
        {
            throw new InvalidDataException("kind: expected punch or flow");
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

