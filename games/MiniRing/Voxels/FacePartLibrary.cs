using System.Text.Json;
using System.Text.Json.Serialization;

namespace MiniRing.Voxels;

/// <summary>顔の格子のセルの材質（組み立ての出力。ゲームの材質の表への写しは顔の層 <see cref="FaceLayer.MaterialOf"/> が決め、色は <see cref="FacePalette"/>）。</summary>
public enum FaceMaterial : byte
{
    Empty = 0,
    Skin,
    Hair,
    Brow,
    White,
    Iris,
    Lip,

    /// <summary>影になった皮膚（耳の内側・まぶたの折れ目）。</summary>
    Shadow,
    Nostril,

    /// <summary>そばかす（皮膚の上の小さな点）。</summary>
    Freckle,

    /// <summary>短く刈った毛（無精ひげ・刈り上げ・坊主）。皮膚の色が髪の色へ寄った、一様な色。</summary>
    Stubble,

    /// <summary>刈り上げの途中の、地肌が少し透ける毛。</summary>
    Clipped,

    /// <summary>瞳孔（虹彩の真ん中の暗い所）。</summary>
    Pupil,

    /// <summary>上のまぶたの縁（まつげの線）。</summary>
    Lash,

    /// <summary>唇の合わせ目。</summary>
    MouthLine,

    /// <summary>髪の束の暗い側・明るい側（形は同じ髪。色だけ）。</summary>
    HairDark,
    HairLight,
}

/// <summary>部品の値の 1 つ: 名前・基準の値・許す幅・意味。長さは [cm]（基準の体格の頭の実寸）、角度は [rad]。</summary>
public sealed record FacePartValue(string Key, float Default, float Min, float Max, string Meaning);

/// <summary>部品 1 つ: 部位の形を決める値の束（<see cref="FacePartLibrary.Schema"/> のうち、書かれていない値は基準）。絵は持たない。</summary>
public sealed class FacePart(string id, string name, IReadOnlyDictionary<string, float> values)
{
    public string Id { get; } = id;

    public string Name { get; } = name;

    /// <summary>部位のすべての値（書かれていない値は基準で埋めてある）。</summary>
    public IReadOnlyDictionary<string, float> Values { get; } = values;
}

/// <summary>
/// 顔の部品の表（<c>Voxels/FaceParts/*.json</c>、部位ごと）。部品は<b>値の束</b>で、混ぜる = 値の重み付きの平均（<see cref="FaceDesign"/>）。
/// 形は値から <see cref="HeadShape"/>・<see cref="HairShape"/>・<see cref="FaceComposer"/> が実寸で作るので、解像度に依らず、どの組み合わせ・どの混ぜ方でも
/// 途切れた形・穴・段差にならない（2026-12-25 までは 7 mm の文字の絵を閾値で切って混ぜていた: docs/CHARACTERS.md §2.0）。
/// 読み込みは検証し、知らない値・幅の外の値があれば止まる。
/// </summary>
public sealed class FacePartLibrary
{
    /// <summary>必須の部位の表（並びは名前から顔を決めるときの引く順: 変えると同じ名前の顔が変わる）。</summary>
    public static readonly IReadOnlyList<string> Categories = ["jaw", "hair", "beard", "eyes", "brows", "mouth", "nose", "ears"];

    /// <summary>無くてもよい部位の表。</summary>
    public static readonly IReadOnlyList<string> Extra = ["browridge"];

    /// <summary>部位ごとの値の定義（名前・基準・幅の出どころはここ 1 か所）。</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<FacePartValue>> Schema { get; } = new Dictionary<string, IReadOnlyList<FacePartValue>>
    {
        ["jaw"] =
        [
            new("cranium", 7.5f, 6f, 7.9f, "頭の半分の幅（こめかみの上）"),
            new("cheek", 7.05f, 5.4f, 7.7f, "頬骨の高さの半分の幅"),
            new("jawWidth", 5.7f, 4f, 7f, "あごの角の半分の幅"),
            new("jawRow", -6.1f, -7.4f, -5f, "あごの角の高さ（頭の箱の中心から）"),
            new("chinWidth", 2.7f, 1.4f, 4.4f, "あご先の半分の幅"),
            new("chinRow", -10.1f, -10.45f, -9.2f, "あご先の下の端の高さ"),
            new("chinForward", 0f, -0.9f, 1.1f, "あご先の前後"),
            new("lowerFace", 0f, -0.5f, 1f, "口から下の前後（下顎の出）"),
            new("hollow", 0f, 0f, 0.8f, "頬のこけ"),
            new("fullness", 0f, 0f, 0.8f, "頬の肉づき"),
        ],
        ["hair"] =
        [
            new("top", 0.5f, 0f, 1.6f, "頭頂の髪の厚み"),
            new("side", 0.35f, 0f, 1.6f, "横の髪の厚み"),
            new("back", 0.45f, 0f, 1.6f, "後ろの髪の厚み"),
            new("front", 0.4f, 0f, 1.6f, "生え際の上の髪の厚み"),
            new("quiff", 0f, 0f, 1.4f, "前髪の立ち上がり（額の上だけ厚くする分）"),
            new("hairline", 6.6f, 4.8f, 9.5f, "額の生え際の高さ"),
            new("recess", 0.7f, 0f, 3f, "生え際の角（そり込み）の後退"),
            new("fringe", 0f, 0f, 4.4f, "額へ下ろす前髪の長さ"),
            new("sideburn", -0.8f, -4f, 3f, "もみあげの下の端の高さ"),
            new("nape", -5.6f, -8f, 2f, "襟足の高さ"),
            new("fade", 0f, 0f, 1f, "刈り上げ（下ほど薄くする割合）"),
            new("fadeRow", 3.4f, -4f, 8f, "刈り上げが終わる高さ（これより下は短い毛の色）"),
            new("length", 3f, -11.5f, 3f, "後ろへ垂らす髪の下の端の高さ（3 = 垂らさない）"),
            new("tail", 0f, 0f, 1.9f, "後ろで結んだ髪の束の太さ（0 = 無し）"),
            new("bun", 0f, 0f, 2.4f, "頭の後ろの団子の半径（0 = 無し）"),
            new("strip", 9f, 1.2f, 9f, "髪を残す真ん中の帯の半分の幅（9 = 全体、小さいほどモヒカン）"),
            new("flat", 0f, 0f, 1f, "頭頂を平らに切りそろえる割合"),
            new("curl", 0f, 0f, 1f, "縮れ（表面のうねりの大きさ）"),
            new("density", 1f, 0f, 1f, "毛の量（0.5 未満は地肌の見える短い毛、0.1 未満は無し）"),
        ],
        ["beard"] =
        [
            new("mustache", 0f, 0f, 3.6f, "口ひげの半分の幅（0 = 無し）"),
            new("mustacheThick", 0.35f, 0f, 1f, "口ひげの厚み"),
            new("droop", 0f, -1.2f, 3f, "口ひげの端の下がり（負 = 上がる）"),
            new("chin", 0f, 0f, 4.4f, "あごひげの半分の幅（0 = 無し）"),
            new("around", 0f, 0f, 1f, "口の横のつながり"),
            new("strap", 0f, 0f, 3f, "あごの線に沿う帯の高さ（0 = 無し）"),
            new("cheek", 0f, 0f, 1f, "頬まで覆う割合"),
            new("thickness", 0.3f, 0f, 1.4f, "あごひげの厚み"),
            new("drop", 0f, 0f, 1.6f, "あご先より下へ伸ばす長さ"),
            new("density", 1f, 0f, 1f, "毛の量（0.5 未満は無精ひげの色）"),
        ],
        ["eyes"] =
        [
            new("width", 1.62f, 1.2f, 2.1f, "目の半分の幅"),
            new("open", 0.85f, 0.3f, 1.3f, "上のまぶたの高さ（目の中心から）"),
            new("lower", 0.5f, 0.2f, 0.9f, "下のまぶたの深さ（目の中心から）"),
            new("tilt", 0.05f, -0.3f, 0.4f, "目尻の上がり"),
            new("fold", 0f, 0f, 1f, "目頭を覆うひだ（蒙古ひだ）"),
            new("crease", 0.6f, 0f, 1f, "まぶたの折れ目（二重）の濃さ"),
            new("socket", 0.35f, 0f, 1.1f, "目のくぼみの深さ"),
        ],
        ["brows"] =
        [
            new("length", 1.85f, 1.2f, 2.5f, "眉の半分の長さ"),
            new("thick", 0.8f, 0.4f, 1.6f, "眉の太さ"),
            new("arch", 0.25f, -0.4f, 1f, "眉山の高さ"),
            new("tilt", 0.05f, -0.35f, 0.4f, "眉尻の上がり"),
            new("taper", 0.5f, 0f, 1f, "眉尻の細り"),
            new("drop", 0f, -0.5f, 0.8f, "眉の下がり（目との近さ）"),
        ],
        ["mouth"] =
        [
            new("width", 2.4f, 1.5f, 3.3f, "口の半分の幅"),
            new("upper", 0.5f, 0.1f, 1.2f, "上唇の厚さ"),
            new("lower", 0.75f, 0.2f, 1.5f, "下唇の厚さ"),
            new("corner", 0f, -0.6f, 0.6f, "口角の上がり"),
            new("philtrum", 0f, -0.6f, 0.6f, "人中の長さ（口の下がり）"),
        ],
        ["nose"] =
        [
            new("wing", 1.75f, 1.1f, 2.7f, "小鼻の半分の幅"),
            new("tip", 0.95f, 0.6f, 1.6f, "鼻先の半分の幅"),
            new("bridge", 0.6f, 0.4f, 1.2f, "鼻筋の半分の幅"),
            new("height", 1.9f, 1f, 2.5f, "鼻先の高さ"),
            new("length", 0f, -1f, 1f, "鼻の長さ（下の端のずれ）"),
            new("hump", 0f, -0.4f, 0.7f, "鼻筋の盛り上がり（鷲鼻、負はへこみ）"),
            new("crook", 0f, -0.8f, 0.8f, "鼻筋の横への曲がり"),
            new("tipDrop", 0f, -0.5f, 0.7f, "鼻先の下がり"),
        ],
        ["ears"] =
        [
            new("height", 2.7f, 1.8f, 3.6f, "耳の半分の高さ"),
            new("depth", 1.6f, 1.1f, 2.2f, "耳の半分の前後の幅"),
            new("out", 0.9f, 0.5f, 1.7f, "頭の横からの出っ張り"),
            new("lobe", 0.3f, 0f, 1f, "耳たぶの大きさ"),
            new("point", 0f, 0f, 1f, "耳の上のとがり"),
            new("swell", 0f, 0f, 1f, "つぶれて腫れた耳（中のくぼみが埋まる）"),
        ],
        ["browridge"] =
        [
            new("ridge", 0.3f, 0f, 1.1f, "眉の骨の張り出し"),
            new("root", 0.45f, 0f, 1.2f, "鼻の付け根の高さ"),
        ],
    };

    private readonly Dictionary<string, IReadOnlyList<FacePart>> _byCategory;
    private readonly Dictionary<string, FacePart> _byId;

    private FacePartLibrary(Dictionary<string, IReadOnlyList<FacePart>> byCategory)
    {
        _byCategory = byCategory;
        _byId = byCategory.Values.SelectMany(p => p).ToDictionary(p => p.Id);
    }

    private static readonly Lazy<FacePartLibrary> Shipped = new(LoadEmbedded);

    /// <summary>組み込みの表（1 度だけ読む）。</summary>
    public static FacePartLibrary Default => Shipped.Value;

    /// <summary>この表にある部位（必須の部位 ＋ あれば <see cref="Extra"/>）。</summary>
    public IEnumerable<string> AllCategories => _byCategory.Keys;

    /// <summary>部位の部品（ファイルの並び）。</summary>
    public IReadOnlyList<FacePart> Parts(string category)
        => _byCategory.TryGetValue(category, out var parts) ? parts : throw new KeyNotFoundException($"顔の部位 '{category}' はありません（{string.Join(", ", AllCategories)}）。");

    public FacePart Get(string id) => _byId.TryGetValue(id, out var part) ? part : throw new KeyNotFoundException($"顔の部品 '{id}' はありません。");

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };

    /// <summary>組み込みの JSON（<c>MiniRing.Voxels.FaceParts.&lt;部位&gt;.json</c>）から読む。</summary>
    public static FacePartLibrary LoadEmbedded()
    {
        var assembly = typeof(FacePartLibrary).Assembly;
        var names = assembly.GetManifestResourceNames();
        string Read(string category)
        {
            using var stream = assembly.GetManifestResourceStream(ResourceOf(category)) ?? throw new InvalidDataException($"組み込みの顔の部品 {category}.json がありません。");
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        return Load(Categories.Concat(Extra.Where(c => names.Contains(ResourceOf(c)))).ToDictionary(c => c, Read));
    }

    private static string ResourceOf(string category) => $"MiniRing.Voxels.FaceParts.{category}.json";

    /// <summary>部位ごとの JSON から読む。壊れていれば <see cref="InvalidDataException"/>。</summary>
    public static FacePartLibrary Load(IReadOnlyDictionary<string, string> categoryJson)
    {
        ArgumentNullException.ThrowIfNull(categoryJson);
        var result = new Dictionary<string, IReadOnlyList<FacePart>>();
        foreach (var category in Categories.Concat(Extra.Where(categoryJson.ContainsKey)))
        {
            if (!categoryJson.TryGetValue(category, out var json))
            {
                throw new InvalidDataException($"顔の部位 '{category}' のファイルがありません。");
            }

            result[category] = ReadCategory(category, json);
        }

        return new FacePartLibrary(result);
    }

    private static List<FacePart> ReadCategory(string category, string json)
    {
        CategoryDto dto;
        try
        {
            dto = JsonSerializer.Deserialize<CategoryDto>(json, JsonOptions) ?? throw new InvalidDataException($"{category}.json が null です。");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{category}.json が読めません: {ex.Message}", ex);
        }

        if (dto.Category != category)
        {
            throw new InvalidDataException($"{category}.json の category が '{dto.Category}' です。");
        }

        if (dto.Parts is not { Count: > 0 } parts)
        {
            throw new InvalidDataException($"{category}.json に部品がありません。");
        }

        var schema = Schema[category];
        var seen = new HashSet<string>();
        var result = new List<FacePart>();
        foreach (var part in parts)
        {
            if (part.Id is null || !part.Id.StartsWith(category + ".", StringComparison.Ordinal) || !seen.Add(part.Id))
            {
                throw new InvalidDataException($"{category}.json: 部品の id '{part.Id}' は '{category}.' で始まる、重ならない名前にしてください。");
            }

            var given = part.Values ?? [];
            if (given.Keys.FirstOrDefault(k => schema.All(s => s.Key != k)) is { } unknown)
            {
                throw new InvalidDataException($"{part.Id}: 値 '{unknown}' は知りません（{string.Join(", ", schema.Select(s => s.Key))}）。");
            }

            var values = new Dictionary<string, float>();
            foreach (var s in schema)
            {
                var v = given.TryGetValue(s.Key, out var g) ? g : s.Default;
                if (!float.IsFinite(v) || v < s.Min || v > s.Max)
                {
                    throw new InvalidDataException($"{part.Id}.{s.Key}: {v} は {s.Min}〜{s.Max} にしてください（{s.Meaning}）。");
                }

                values[s.Key] = v;
            }

            result.Add(new FacePart(part.Id, part.Name ?? part.Id, values));
        }

        return result;
    }

    private sealed class PartDto
    {
        public string? Id { get; init; }
        public string? Name { get; init; }
        public Dictionary<string, float>? Values { get; init; }
    }

    private sealed class CategoryDto
    {
        public string? Category { get; init; }
        public List<PartDto>? Parts { get; init; }
    }
}
