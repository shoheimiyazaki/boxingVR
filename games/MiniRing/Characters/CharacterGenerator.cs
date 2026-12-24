using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MiniRing.Bots;
using MiniRing.Voxels;

namespace MiniRing.Characters;

/// <summary>ランダムに作る範囲（足し合わせて使う）。</summary>
[Flags]
public enum GenerateScope
{
    None = 0,

    /// <summary>顔（部品の選びと混ぜ・顔の値・肌/髪/瞳の色）。</summary>
    Face = 1,

    /// <summary>名前（名・姓・読み・画面の名前・国・id）。</summary>
    Name = 2,

    /// <summary>体格（身長・体重・体型・腕・脚）と教科書。</summary>
    Body = 4,

    All = Face | Name | Body,
}

/// <summary>名前の表（<c>generator.json</c> の地域）の 1 項目: 表示・読み・id 用の英字。</summary>
public sealed record NamePiece(string Display, string Reading, string Ascii);

/// <summary>名前の地域: その国の人にふつうにある名と姓の表と、並べ方。</summary>
public sealed record NameRegion(string Id, IReadOnlyList<string> Countries, bool FamilyFirst, string Joiner, IReadOnlyList<NamePiece> Given, IReadOnlyList<NamePiece> Family);

/// <summary>ランダムに作った名前（表示名・読み・画面の名前・id の元・国）。</summary>
public sealed record GeneratedName(string Name, string Reading, string HudName, string AsciiId, string Country);

/// <summary>生成の表の色の選び（作成画面の髪・瞳の色の候補）。</summary>
public sealed record PaletteColor(string Label, Vector3 Color);

/// <summary>
/// ランダム生成（CLAUDE.md §1.7・§1.8）: 種から決定的に、顔（部品の選び・混ぜ・<see cref="FaceParts"/> の値・肌/髪/瞳の色をルーツ <see cref="CharacterMaker.Roots"/> に沿って）、
/// 名前（国に合った架空の名と姓。表は <c>generator.json</c>）、体格（身長・体型・体重）を作る。顔・名前は見た目と名札だけで、強さは体格から（能力値の倍率は作らない）。
/// 作った下書き（<see cref="CharacterDraft"/>）はブラウザのキャラメイク（<c>miniring-arena maker</c>）とゲームの作成画面が同じ式で使う（一つの現象には一つのモデル）。
/// 乱数は自前の SplitMix64（<see cref="Rng"/>）: 同じ種と同じ範囲なら、どの機械でも同じ結果。部位ごとに別の乱数を使うので、
/// 顔だけ・名前だけを作り直しても、ほかの部分の結果は変わらない。
/// </summary>
public static class CharacterGenerator
{
    private const string TableResource = "MiniRing.Characters.generator.json";

    // 部位ごとの乱数の種の混ぜ（定数の意味はなく、互いに違えばよい）。
    private const ulong FaceSalt = 0xF4CEF4CEF4CEF4CEUL;
    private const ulong NameSalt = 0x4A4E4A4E4A4E4A4EUL;
    private const ulong BodySalt = 0xB0D1B0D1B0D1B0D1UL;
    private const ulong RootSalt = 0x2007200720072007UL;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static readonly Lazy<GeneratorTable> Loaded = new(() =>
    {
        using var stream = typeof(CharacterGenerator).Assembly.GetManifestResourceStream(TableResource)
            ?? throw new InvalidOperationException($"組み込みの生成の表 {TableResource} が見つかりません（MiniRing.csproj の EmbeddedResource）。");
        using var reader = new StreamReader(stream);
        return TableFromJson(reader.ReadToEnd());
    });

    /// <summary>名前の地域の表。</summary>
    public static IReadOnlyList<NameRegion> Regions => Loaded.Value.Regions;

    /// <summary>髪の色の選び（作成画面）。</summary>
    public static IReadOnlyList<PaletteColor> HairPalette => Loaded.Value.HairPalette;

    /// <summary>瞳の色の選び（作成画面）。</summary>
    public static IReadOnlyList<PaletteColor> IrisPalette => Loaded.Value.IrisPalette;

    /// <summary>ランダムのとき選ぶ教科書。</summary>
    public static IReadOnlyList<string> Textbooks => Loaded.Value.Textbooks;

    /// <summary>ルーツから、その見た目の人がふつうにいる国の id。</summary>
    public static IReadOnlyList<string> CountriesOf(string rootId)
        => Loaded.Value.RootCountries.TryGetValue(rootId, out var list) ? list : throw new ArgumentException($"ルーツ '{rootId}' の国の表がありません。", nameof(rootId));

    /// <summary>部品の日本語名（作成画面の選び）。表に無ければ id。</summary>
    public static string PartLabel(string partId) => Loaded.Value.PartLabels.TryGetValue(partId, out var label) ? label : partId;

    /// <summary>人の選手を作るときに選べる国（名前の表がある国。国の表の順。異星人の出身は入らない）。</summary>
    public static IReadOnlyList<string> CountryIds => [.. CharacterRoster.Countries.Keys.Where(id => Regions.Any(r => r.Countries.Contains(id)))];

    /// <summary>国から名前の地域（その国の名前の表）。</summary>
    public static NameRegion RegionOf(string countryId)
        => Regions.FirstOrDefault(r => r.Countries.Contains(countryId)) ?? throw new ArgumentException($"国 '{countryId}' の名前の表がありません。", nameof(countryId));

    // ───────── 公開の入口

    /// <summary>
    /// 種 <paramref name="seed"/> から <paramref name="scope"/> の範囲を作り直した下書き（範囲の外は <paramref name="basis"/> のまま。null なら新しい標準の下書き）。
    /// <paramref name="rootId"/> は顔の元にするルーツ（null なら種から選ぶ）。名前は顔のルーツの国から選ぶ（顔を作り直さないときは <paramref name="rootId"/>、それも null なら全部の国から）。
    /// <paramref name="takenIds"/> は使えない id（名簿・ユーザーのフォルダ）。同じ種・同じ引数なら同じ下書き。
    /// </summary>
    public static CharacterDraft Generate(ulong seed, GenerateScope scope, CharacterDraft? basis = null, string? rootId = null, IReadOnlyCollection<string>? takenIds = null)
    {
        var draft = basis ?? CharacterMaker.NewDraft();
        var root = rootId ?? RootFor(seed).Id;
        if (scope.HasFlag(GenerateScope.Face))
        {
            draft = draft with { Face = Face(seed, root) };
        }

        if (scope.HasFlag(GenerateScope.Body))
        {
            draft = Body(seed, draft);
        }

        if (scope.HasFlag(GenerateScope.Name))
        {
            var name = Name(seed, rootId: rootId ?? (scope.HasFlag(GenerateScope.Face) ? root : null));
            draft = draft with
            {
                Name = name.Name,
                Reading = name.Reading,
                HudName = name.HudName,
                Country = name.Country,
                Origin = "",
                Id = IdFor(name.AsciiId, takenIds ?? []),
            };
        }

        return draft;
    }

    /// <summary>種から選ぶルーツ（顔の元）。</summary>
    public static FaceRoot RootFor(ulong seed)
    {
        var rng = new Rng(seed ^ RootSalt);
        return CharacterMaker.Roots[rng.Index(CharacterMaker.Roots.Count)];
    }

    /// <summary>名前から id を作る: 英字・数字・-・_ の小文字だけにして、<paramref name="taken"/> と重ならない物（重なれば -2・-3…）。</summary>
    public static string IdFor(string text, IReadOnlyCollection<string> taken)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(taken);
        var builder = new StringBuilder();
        foreach (var c in text.Trim().ToLowerInvariant())
        {
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_')
            {
                builder.Append(c);
            }
            else if (builder.Length > 0 && builder[^1] != '-' && (c is '-' or ' ' or '・' or '.' or '\''))
            {
                builder.Append('-');
            }
        }

        var baseId = builder.ToString().Trim('-');
        if (baseId.Length == 0)
        {
            baseId = "fighter";
        }

        if (baseId.Length > 40)
        {
            baseId = baseId[..40].TrimEnd('-');
        }

        var id = baseId;
        for (var n = 2; taken.Contains(id, StringComparer.Ordinal); n++)
        {
            id = $"{baseId}-{n}";
        }

        return id;
    }

    // ───────── 顔

    /// <summary>
    /// 種とルーツから顔を作る。ルーツのテンプレート（部品の重み・値・色の候補）を出発点に、部位ごとに「テンプレートのまま」か「部品を選び直す（1〜2 個混ぜる）」を種で決め、
    /// 値は表の幅（<see cref="FaceParts.Fields"/>）に対する割合のばらつきで動かし、色は候補の 2 色を混ぜて少しずらす。目と眉は 1 部品（名簿の決まり）。
    /// 結果は <see cref="FaceSpec.Validate"/> を通る範囲に収まる。
    /// </summary>
    public static FaceDraft Face(ulong seed, string rootId)
    {
        var table = Loaded.Value;
        var root = CharacterMaker.RootOf(rootId);
        var rng = new Rng(seed ^ FaceSalt);
        var library = FacePartLibrary.Default;

        var parts = new Dictionary<string, Dictionary<string, float>>();
        foreach (var category in library.AllCategories.Order(StringComparer.Ordinal))
        {
            var pool = library.Parts(category).Select(p => p.Id).ToList();
            var optional = FaceSpec.Optional.Contains(category);
            var present = !optional || rng.Chance(table.PresentChance.GetValueOrDefault(category, 1f));
            // 乱数の消費を、部位が「ある」かどうかに依らず同じにする（部位を足しても他の部位の結果が動かないように、部位ごとに引く数を固定）。
            var keep = rng.Chance(table.KeepRootPartChance);
            var pickA = pool[rng.Index(pool.Count)];
            var pickB = pool[rng.Index(pool.Count)];
            var blend = rng.Chance(table.BlendPartChance) && category is not ("eyes" or "brows") && pickA != pickB;
            var mix = 0.3f + (0.4f * rng.Next());
            if (!present)
            {
                parts[category] = [];
                continue;
            }

            if (keep && root.Parts.TryGetValue(category, out var template) && template.Count > 0)
            {
                parts[category] = template.ToDictionary(p => p.Key, p => p.Value);
            }
            else
            {
                parts[category] = blend
                    ? new Dictionary<string, float> { [pickA] = 1f - mix, [pickB] = mix }
                    : new Dictionary<string, float> { [pickA] = 1f };
            }
        }

        var values = root.Values;
        foreach (var field in FaceParts.Fields)
        {
            var bell = rng.Bell(); // 引く数は値ごとに固定（-2..2 の釣り鐘）
            if (field.Inert || field.Key == "freckles")
            {
                continue;
            }

            var span = field.Max - field.Min;
            var moved = field.Get(values) + (bell * table.FaceSpread * span);
            values = field.With(values, Math.Clamp(moved, field.Min, field.Max));
        }

        var freckle = rng.Chance(table.FrecklesChance);
        var freckleAmount = 0.2f + (0.6f * rng.Next());
        if (freckle)
        {
            values = values with { Freckles = freckleAmount };
        }

        var skin = Mix(root.Skins, ref rng, 0f);
        var hair = Mix(root.Hairs, ref rng, table.ColorJitter);
        var iris = Mix(root.Irises, ref rng, table.ColorJitter);
        var face = new FaceSpec(
            parts.ToDictionary(p => p.Key, p => (IReadOnlyDictionary<string, float>)p.Value),
            values.Validate())
        {
            Skin = skin,
            Hair = hair,
            Iris = iris,
        }.Validate();
        return FaceDraft.From(face, CharacterMaker.LookOf(face));

        static Vector3 Mix(IReadOnlyList<Vector3> colors, ref Rng rng, float jitter)
        {
            var a = colors[rng.Index(colors.Count)];
            var b = colors[rng.Index(colors.Count)];
            var t = rng.Next();
            var shift = new Vector3(rng.Bell(), rng.Bell(), rng.Bell()) * 0.5f * jitter;
            var c = Vector3.Lerp(a, b, t) + shift;
            return Vector3.Clamp(c, Vector3.Zero, Vector3.One);
        }
    }

    // ───────── 名前

    /// <summary>
    /// 種から国に合った名前を作る（実在の有名人の名前は表に入れていない）。<paramref name="countryId"/> があればその国の表、
    /// 無ければ <paramref name="rootId"/> のルーツの国から、それも無ければ全部の国から種で選ぶ。
    /// </summary>
    public static GeneratedName Name(ulong seed, string? countryId = null, string? rootId = null)
    {
        var rng = new Rng(seed ^ NameSalt);
        var countries = countryId is not null ? [countryId]
            : rootId is not null ? CountriesOf(rootId)
            : [.. Regions.SelectMany(r => r.Countries).Distinct().Order(StringComparer.Ordinal)];
        var country = countries[rng.Index(countries.Count)];
        var region = RegionOf(country);
        var given = region.Given[rng.Index(region.Given.Count)];
        var family = region.Family[rng.Index(region.Family.Count)];
        var (first, second) = region.FamilyFirst ? (family, given) : (given, family);
        return new GeneratedName(
            Name: first.Display + region.Joiner + second.Display,
            Reading: first.Reading + " " + second.Reading,
            HudName: given.Reading,
            AsciiId: given.Ascii + "-" + family.Ascii,
            Country: country);
    }

    // ───────── 体

    /// <summary>
    /// 体格と教科書: 身長は正規分布（作れる範囲で切る）、体型は表からランダム、太さ・腕・脚は体型の値のまわりでばらつかせる。
    /// 能力値は作らない（強さは体格の寸法から物理で出る。§1.7）。体重は名簿の式（<see cref="BodySizing.WeightFor"/>）で太さから出す。
    /// </summary>
    public static CharacterDraft Body(ulong seed, CharacterDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var table = Loaded.Value;
        var rng = new Rng(seed ^ BodySalt);
        var type = CharacterMaker.BodyTypes[rng.Index(CharacterMaker.BodyTypes.Count)];
        var heightRaw = table.HeightMean + (rng.Bell() * 0.5f * table.HeightSd);
        var range = CharacterMaker.Range;
        var muscle = Math.Clamp(type.Muscle + (rng.Bell() * 0.5f * table.MuscleSd), range.MinMuscle, range.MaxMuscle);
        var arms = Math.Clamp(type.Arms + (rng.Bell() * 0.5f * table.LimbSd), 0.9f, 1.15f);
        var legs = Math.Clamp(type.Legs + (rng.Bell() * 0.5f * table.LimbSd), 0.9f, 1.15f);
        var textbook = table.Textbooks[rng.Index(table.Textbooks.Count)];
        arms = MathF.Round(arms, 3);
        legs = MathF.Round(legs, 3);
        var (lo, hi) = CharacterMaker.HeightRange(legs);
        var height = Math.Clamp((int)MathF.Round(heightRaw), lo, hi);
        var weight = BodySizing.WeightFor(height, muscle, arms, legs);
        var (minWeight, maxWeight) = BodySizing.WeightRange(height, arms, legs);
        return draft with
        {
            HeightCm = height,
            WeightKg = Math.Clamp(weight, minWeight, maxWeight),
            Arms = arms,
            Legs = legs,
            HeightRatio = null,
            MuscleRatio = null,
            Textbook = textbook,
        };
    }

    // ───────── 表の読み込み

    /// <summary>生成の表を読んで検証する（国・ルーツ・教科書・色・部品の名前・並べ方）。壊れていれば <see cref="InvalidDataException"/>。</summary>
    internal static GeneratorTable TableFromJson(string json)
    {
        TableDto dto;
        try
        {
            dto = JsonSerializer.Deserialize<TableDto>(json, Options) ?? throw new InvalidDataException("生成の表が空です。");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"生成の表が読めません: {ex.Message}", ex);
        }

        static float Chance(float? value, string field) => value is { } v && float.IsFinite(v) && v is >= 0f and <= 1f ? v
            : throw new InvalidDataException($"{field} は 0〜1 にしてください。");
        static float Positive(float? value, string field) => value is { } v && float.IsFinite(v) && v > 0f ? v
            : throw new InvalidDataException($"{field} は正の値にしてください。");

        var presents = new Dictionary<string, float>();
        foreach (var (category, chance) in dto.PresentChance ?? throw new InvalidDataException("presentChance がありません。"))
        {
            presents[category] = FaceSpec.Optional.Contains(category) ? Chance(chance, $"presentChance.{category}")
                : throw new InvalidDataException($"presentChance.{category}: 空にできない部位です（{string.Join(", ", FaceSpec.Optional)}）。");
        }

        var textbooks = dto.Textbooks is { Length: > 0 } t ? t : throw new InvalidDataException("textbooks がありません。");
        foreach (var textbook in textbooks)
        {
            if (BotCatalog.Styles.All(s => s.Name != textbook))
            {
                throw new InvalidDataException($"textbooks: '{textbook}' は教科書にありません。");
            }
        }

        var countries = CharacterRoster.Countries;
        var regions = (dto.Regions ?? throw new InvalidDataException("regions がありません。")).Select(r =>
        {
            var id = r.Id ?? throw new InvalidDataException("地域に id がありません。");
            foreach (var country in r.Countries ?? throw new InvalidDataException($"地域 '{id}' に countries がありません。"))
            {
                if (!countries.ContainsKey(country))
                {
                    throw new InvalidDataException($"地域 '{id}': 国 '{country}' は国の表にありません。");
                }
            }

            var order = r.Order switch
            {
                "given-family" => false,
                "family-given" => true,
                _ => throw new InvalidDataException($"地域 '{id}': order は given-family か family-given にしてください。"),
            };
            return new NameRegion(id, r.Countries, order, r.Joiner ?? throw new InvalidDataException($"地域 '{id}' に joiner がありません。"),
                Pieces(r.Given, id, "given"), Pieces(r.Family, id, "family"));
        }).ToList();
        var seen = new HashSet<string>();
        foreach (var region in regions)
        {
            foreach (var country in region.Countries)
            {
                if (!seen.Add(country))
                {
                    throw new InvalidDataException($"国 '{country}' の名前の表が 2 つあります。");
                }
            }
        }

        var rootCountries = new Dictionary<string, IReadOnlyList<string>>();
        foreach (var (rootId, list) in dto.Roots ?? throw new InvalidDataException("roots がありません。"))
        {
            foreach (var country in list)
            {
                if (!seen.Contains(country))
                {
                    throw new InvalidDataException($"roots.{rootId}: 国 '{country}' の名前の表がありません。");
                }
            }

            rootCountries[rootId] = list.Length > 0 ? list : throw new InvalidDataException($"roots.{rootId} が空です。");
        }

        foreach (var root in CharacterMaker.Roots)
        {
            if (!rootCountries.ContainsKey(root.Id))
            {
                throw new InvalidDataException($"ルーツ '{root.Id}' の国が roots にありません。");
            }
        }

        var labels = dto.PartLabels ?? throw new InvalidDataException("partLabels がありません。");
        var library = FacePartLibrary.Default;
        foreach (var category in library.AllCategories)
        {
            foreach (var part in library.Parts(category))
            {
                if (!labels.ContainsKey(part.Id))
                {
                    throw new InvalidDataException($"partLabels: 部品 '{part.Id}' の日本語名がありません。");
                }
            }
        }

        return new GeneratorTable(
            textbooks, Chance(dto.KeepRootPartChance, "keepRootPartChance"), Chance(dto.BlendPartChance, "blendPartChance"), presents,
            Positive(dto.FaceSpread, "faceSpread"), Chance(dto.FrecklesChance, "frecklesChance"), Positive(dto.ColorJitter, "colorJitter"),
            Positive(dto.HeightCm?.Mean, "heightCm.mean"), Positive(dto.HeightCm?.Sd, "heightCm.sd"), Positive(dto.MuscleSd, "muscleSd"), Positive(dto.LimbSd, "limbSd"),
            regions, rootCountries, Palette(dto.HairPalette, "hairPalette"), Palette(dto.IrisPalette, "irisPalette"), labels);

        static IReadOnlyList<NamePiece> Pieces(string[][]? entries, string region, string field)
        {
            if (entries is not { Length: > 0 })
            {
                throw new InvalidDataException($"地域 '{region}' に {field} がありません。");
            }

            return [.. entries.Select(e => e switch
            {
                [var display, var reading, var ascii] => Piece(display, reading, ascii),
                [var display, var ascii] => Piece(display, display, ascii),
                _ => throw new InvalidDataException($"地域 '{region}'.{field}: 項目は [表示, 読み, 英字] か [カタカナ, 英字] にしてください。"),
            })];

            NamePiece Piece(string display, string reading, string ascii)
            {
                if (string.IsNullOrWhiteSpace(display) || string.IsNullOrWhiteSpace(reading) || ascii.Length == 0
                    || ascii.Any(c => c is not (>= 'a' and <= 'z' or >= '0' and <= '9' or '-')))
                {
                    throw new InvalidDataException($"地域 '{region}'.{field}: '{display}' の表示・読み・英字（小文字・数字・-）が正しくありません。");
                }

                return new NamePiece(display, reading, ascii);
            }
        }

        static IReadOnlyList<PaletteColor> Palette(List<PaletteDto>? list, string field) => list is { Count: > 0 }
            ? [.. list.Select(p => p is { Label: { Length: > 0 } label, Color: { Length: 3 } c } && c.All(v => float.IsFinite(v) && v is >= 0f and <= 1f)
                ? new PaletteColor(label, new Vector3(c[0], c[1], c[2])) : throw new InvalidDataException($"{field}: label と 0〜1 の color [r, g, b] が要ります。"))]
            : throw new InvalidDataException($"{field} がありません。");
    }

    internal sealed record GeneratorTable(
        IReadOnlyList<string> Textbooks, float KeepRootPartChance, float BlendPartChance, IReadOnlyDictionary<string, float> PresentChance,
        float FaceSpread, float FrecklesChance, float ColorJitter, float HeightMean, float HeightSd, float MuscleSd, float LimbSd,
        IReadOnlyList<NameRegion> Regions, IReadOnlyDictionary<string, IReadOnlyList<string>> RootCountries,
        IReadOnlyList<PaletteColor> HairPalette, IReadOnlyList<PaletteColor> IrisPalette, IReadOnlyDictionary<string, string> PartLabels);

    private sealed class TableDto
    {
        public string[]? Textbooks { get; init; }
        public float? KeepRootPartChance { get; init; }
        public float? BlendPartChance { get; init; }
        public Dictionary<string, float>? PresentChance { get; init; }
        public float? FaceSpread { get; init; }
        public float? FrecklesChance { get; init; }
        public float? ColorJitter { get; init; }
        public NormalDto? HeightCm { get; init; }
        public float? MuscleSd { get; init; }
        public float? LimbSd { get; init; }
        public Dictionary<string, string[]>? Roots { get; init; }
        public List<PaletteDto>? HairPalette { get; init; }
        public List<PaletteDto>? IrisPalette { get; init; }
        public Dictionary<string, string>? PartLabels { get; init; }
        public List<RegionDto>? Regions { get; init; }
    }

    private sealed class NormalDto
    {
        public float? Mean { get; init; }
        public float? Sd { get; init; }
    }

    private sealed class PaletteDto
    {
        public string? Label { get; init; }
        public float[]? Color { get; init; }
    }

    private sealed class RegionDto
    {
        public string? Id { get; init; }
        public string[]? Countries { get; init; }
        public string? Order { get; init; }
        public string? Joiner { get; init; }
        public string[][]? Given { get; init; }
        public string[][]? Family { get; init; }
    }

    /// <summary>
    /// SplitMix64（どの機械でも同じ列を出す小さな乱数）。生成だけに使う（試合の計算には入らない）。
    /// </summary>
    private struct Rng(ulong seed)
    {
        private ulong _state = seed;

        private ulong NextBits()
        {
            _state += 0x9E3779B97F4A7C15UL;
            var z = _state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        /// <summary>0 以上 1 未満。</summary>
        public float Next() => (NextBits() >> 40) / (float)(1UL << 24);

        public int Index(int count) => (int)(NextBits() % (ulong)count);

        public bool Chance(float probability) => Next() < probability;

        /// <summary>釣り鐘（一様乱数 4 つの和を中心 0・およそ ±2 に直した値。±2 で切れる）。</summary>
        public float Bell()
        {
            var sum = Next() + Next() + Next() + Next();
            return Math.Clamp((sum - 2f) * 1.7320508f, -2f, 2f); // 4 つの和の標準偏差は sqrt(4/12) = 0.577 → 標準偏差 1 へ直し、±2 で切る
        }
    }
}
