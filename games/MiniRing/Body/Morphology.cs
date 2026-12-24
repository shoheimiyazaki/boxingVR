using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MiniRing.Body;

/// <summary>
/// 多足の体の形と体色（キャラクターのファイルの <c>"body"."form"</c>）。種の違いは全部ここの値で、彫る式（<see cref="Voxels.AlienAnatomy"/>）は 1 つ。
/// 形の値（箱の比・殻の膨らみ・ひれ・牙・目）は当たりの形と質量に出る（見えている体 = 試合の体、CLAUDE.md §1.7）。色・帯・発光は描画だけ。
/// なぜその形なのか（母星・代謝・感覚）は docs/XENOBIOLOGY.md。
/// </summary>
public sealed record Morphology
{
    public static Morphology Default { get; } = new();

    // ── 箱の比（体の記述 BodyPlan の寸法に掛ける）
    public float TrunkWidth { get; init; } = 1f;
    public float TrunkHeight { get; init; } = 1f;
    public float ThoraxWidth { get; init; } = 1f;
    public float ThoraxDepth { get; init; } = 1f;
    public float HeadWidth { get; init; } = 1f;
    public float HeadHeight { get; init; } = 1f;
    public float HeadLength { get; init; } = 1f;

    // ── 胴（長い腹）
    /// <summary>胸の後ろのくびれ（0..0.45、箱の半分に対する割合）。</summary>
    public float Waist { get; init; } = 0.1f;

    /// <summary>尾の側の細り（0..0.6）。</summary>
    public float TailTaper { get; init; } = 0.2f;

    /// <summary>背の丸み（0 = 平ら、1 = 甲羅）。</summary>
    public float Dome { get; init; } = 0.3f;

    /// <summary>背の放熱のひれの高さ（箱の高さの半分に対する割合。0..0.6）と、歯の数。</summary>
    public float DorsalFin { get; init; }
    public int FinRays { get; init; } = 7;

    /// <summary>甲羅の縁の棘（0..0.3）。</summary>
    public float RimSpines { get; init; }

    /// <summary>殻の板の数（胴）。</summary>
    public int Plates { get; init; } = 6;

    /// <summary>板の継ぎ目（薄い膜が見える）の幅（板 1 枚の長さに対する割合 0..0.6）。</summary>
    public float Seam { get; init; } = 0.22f;

    // ── 胸・手足
    /// <summary>胸の中ほどの細り（0..0.4）。</summary>
    public float ThoraxTaper { get; init; } = 0.15f;

    /// <summary>腿の付け根の膨らみと、先の細りの差（0..0.45）。</summary>
    public float LimbTaper { get; init; } = 0.2f;

    /// <summary>脛・前腕の後ろの縁の棘（0..0.3）。</summary>
    public float LimbSpines { get; init; }

    // ── 頭
    /// <summary>頭の後ろに広がる盾（0..1）。</summary>
    public float Frill { get; init; }

    /// <summary>頭頂のひれ（0..0.5）。</summary>
    public float Crest { get; init; }

    /// <summary>鼻先の細り（0..0.7）。</summary>
    public float Snout { get; init; } = 0.4f;

    /// <summary>大あごの牙の長さ（0..1）。</summary>
    public float Tusks { get; init; } = 0.4f;

    /// <summary>主眼（左右 1 つずつ）の位置と半径（頭の箱の半分に対する割合）。</summary>
    public float EyeX { get; init; } = 0.4f;
    public float EyeY { get; init; } = 0.12f;
    public float EyeSize { get; init; } = 0.16f;

    /// <summary>片側の副眼の数（0..3。主眼の上から後ろへ並ぶ）。</summary>
    public int MinorEyes { get; init; } = 3;

    /// <summary>瞳の幅と高さ（目の半径に対する割合。縦長 = 追う目、横長 = 見張る目、大きい円 = 暗い所の目）。</summary>
    public float PupilWidth { get; init; } = 0.5f;
    public float PupilHeight { get; init; } = 0.5f;

    // ── 色（描画だけ）
    [JsonConverter(typeof(RgbConverter))] public Vector3 Shell { get; init; } = new(0.52f, 0.49f, 0.47f);
    [JsonConverter(typeof(RgbConverter))] public Vector3 Band { get; init; } = new(0.2f, 0.17f, 0.16f);
    [JsonConverter(typeof(RgbConverter))] public Vector3 Rim { get; init; } = new(0.66f, 0.62f, 0.56f);
    [JsonConverter(typeof(RgbConverter))] public Vector3 Membrane { get; init; } = new(0.32f, 0.13f, 0.11f);
    [JsonConverter(typeof(RgbConverter))] public Vector3 Belly { get; init; } = new(0.4f, 0.34f, 0.3f);
    [JsonConverter(typeof(RgbConverter))] public Vector3 Flesh { get; init; } = new(0.62f, 0.14f, 0.13f);
    [JsonConverter(typeof(RgbConverter))] public Vector3 Eye { get; init; } = new(0.95f, 0.95f, 0.95f);
    [JsonConverter(typeof(RgbConverter))] public Vector3 Pupil { get; init; } = new(0.02f, 0.02f, 0.03f);
    [JsonConverter(typeof(RgbConverter))] public Vector3 Glow { get; init; } = new(0.2f, 0.95f, 0.8f);
    [JsonConverter(typeof(RgbConverter))] public Vector3 Claw { get; init; } = new(0.59f, 0.48f, 0.39f);

    /// <summary>暗い帯の数（胴 1 本あたり。0 = 帯なし）と濃さ 0..1。</summary>
    public int Bands { get; init; }
    public float BandStrength { get; init; } = 0.7f;

    /// <summary>光る斑点の量（0 = 光らない、1 = 板ごとに並ぶ）。</summary>
    public float GlowSpots { get; init; }

    /// <summary>血の銅の割合（0 = 鉄の赤い血、1 = 銅の青い血）。描画だけ。</summary>
    public float CopperBlood { get; init; }

    public Morphology Validate()
    {
        Range(TrunkWidth, 0.6f, 1.8f, nameof(TrunkWidth));
        Range(TrunkHeight, 0.6f, 2f, nameof(TrunkHeight));
        Range(ThoraxWidth, 0.6f, 1.8f, nameof(ThoraxWidth));
        Range(ThoraxDepth, 0.6f, 1.8f, nameof(ThoraxDepth));
        Range(HeadWidth, 0.6f, 1.8f, nameof(HeadWidth));
        Range(HeadHeight, 0.6f, 1.8f, nameof(HeadHeight));
        Range(HeadLength, 0.6f, 1.8f, nameof(HeadLength));
        Range(Waist, 0f, 0.45f, nameof(Waist));
        Range(TailTaper, 0f, 0.6f, nameof(TailTaper));
        Range(Dome, 0f, 1f, nameof(Dome));
        Range(DorsalFin, 0f, 0.6f, nameof(DorsalFin));
        Range(FinRays, 1, 24, nameof(FinRays));
        Range(RimSpines, 0f, 0.3f, nameof(RimSpines));
        Range(Plates, 1, 16, nameof(Plates));
        Range(Seam, 0f, 0.6f, nameof(Seam));
        Range(ThoraxTaper, 0f, 0.4f, nameof(ThoraxTaper));
        Range(LimbTaper, 0f, 0.45f, nameof(LimbTaper));
        Range(LimbSpines, 0f, 0.3f, nameof(LimbSpines));
        Range(Frill, 0f, 1f, nameof(Frill));
        Range(Crest, 0f, 0.5f, nameof(Crest));
        Range(Snout, 0f, 0.7f, nameof(Snout));
        Range(Tusks, 0f, 1f, nameof(Tusks));
        Range(EyeX, 0.1f, 0.8f, nameof(EyeX));
        Range(EyeY, -0.2f, 0.6f, nameof(EyeY));
        Range(EyeSize, 0.06f, 0.4f, nameof(EyeSize));
        Range(MinorEyes, 0, 3, nameof(MinorEyes));
        Range(PupilWidth, 0.1f, 1f, nameof(PupilWidth));
        Range(PupilHeight, 0.1f, 1f, nameof(PupilHeight));
        Range(Bands, 0, 16, nameof(Bands));
        Range(BandStrength, 0f, 1f, nameof(BandStrength));
        Range(GlowSpots, 0f, 1f, nameof(GlowSpots));
        Range(CopperBlood, 0f, 1f, nameof(CopperBlood));
        foreach (var c in new[] { Shell, Band, Rim, Membrane, Belly, Flesh, Eye, Pupil, Glow, Claw })
        {
            Range(c.X, 0f, 1f, "color");
            Range(c.Y, 0f, 1f, "color");
            Range(c.Z, 0f, 1f, "color");
        }

        return this;
    }

    private static void Range(float value, float low, float high, string name)
    {
        if (!float.IsFinite(value) || value < low || value > high)
        {
            throw new ArgumentOutOfRangeException(name, value, $"体の形 {name} は {low}〜{high} の有限値で指定してください。");
        }
    }

    /// <summary>キャラクターのファイルの <c>form</c>（無ければ null）。知らない欄・形の違う値は <see cref="JsonException"/>。</summary>
    public static Morphology? Read(System.Text.Json.Nodes.JsonObject? node) => node?.Deserialize<Morphology>(FileOptions);

    /// <summary>キャラクターのファイルの読み書きの決まり（知らない欄は断る: 綴りの間違いを黙って既定値にしない）。</summary>
    internal static JsonSerializerOptions FileOptions { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    /// <summary>色を [r, g, b] で書く。</summary>
    internal sealed class RgbConverter : JsonConverter<Vector3>
    {
        public override Vector3 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var v = JsonSerializer.Deserialize<float[]>(ref reader);
            return v is { Length: 3 } ? new Vector3(v[0], v[1], v[2]) : throw new JsonException("色は [r, g, b] の 3 つの数です。");
        }

        public override void Write(Utf8JsonWriter writer, Vector3 value, JsonSerializerOptions options)
        {
            writer.WriteStartArray();
            writer.WriteNumberValue(value.X);
            writer.WriteNumberValue(value.Y);
            writer.WriteNumberValue(value.Z);
            writer.WriteEndArray();
        }
    }
}
