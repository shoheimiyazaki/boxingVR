using System.Text.Json;
using System.Text.Json.Serialization;

namespace MiniRing.Bots;

/// <summary>Reads move names or the original numeric Technique values in a combo.</summary>
public sealed class ComboStepsJsonConverter : JsonConverter<IReadOnlyList<Technique>>
{
    public override IReadOnlyList<Technique> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException("Combo steps must be an array.");
        }
        var steps = new List<Technique>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (reader.TokenType == JsonTokenType.String && PunchBook.Names.TryGetValue(reader.GetString()!, out var named))
            {
                steps.Add(named);
            }
            else if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out var number) && Enum.IsDefined(typeof(Technique), number))
            {
                steps.Add((Technique)number);
            }
            else
            {
                throw new JsonException("Unknown combo move name or technique value.");
            }
        }
        if (reader.TokenType != JsonTokenType.EndArray)
        {
            throw new JsonException("Incomplete combo steps.");
        }
        return steps.ToArray();
    }

    public override void Write(Utf8JsonWriter writer, IReadOnlyList<Technique> value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var step in value)
        {
            writer.WriteNumberValue((int)step);
        }
        writer.WriteEndArray();
    }
}
