using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MiniRing.Bots;

// Flow trajectories contain Vector3 fields; other style types keep normal property-only serialization.
internal sealed class Vector3JsonConverter : JsonConverter<Vector3>
{
    public override Vector3 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var doc = JsonDocument.ParseValue(ref reader);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) { throw new JsonException("Vector3 must be an object"); }
        float x = 0, y = 0, z = 0;
        foreach (var field in root.EnumerateObject())
        {
            switch (field.Name)
            {
                case "X": x = field.Value.GetSingle(); break;
                case "Y": y = field.Value.GetSingle(); break;
                case "Z": z = field.Value.GetSingle(); break;
                default: throw new JsonException($"Unknown Vector3 field {field.Name}");
            }
        }
        return new Vector3(x, y, z);
    }
    public override void Write(Utf8JsonWriter writer, Vector3 value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteNumber("X", value.X); writer.WriteNumber("Y", value.Y); writer.WriteNumber("Z", value.Z);
        writer.WriteEndObject();
    }
}
