using System.Text.Json;
using System.Text.Json.Serialization;

namespace MiniRing.Attire;

/// <summary>
/// 衣装だんす（<c>Characters/wardrobe.json</c>、描画だけ）: 場（<c>occasion</c>: 駅・レストラン・現場…）ごとの服の候補と、名簿の人が自分で選んだ服。
/// 場は会場の見せ方（<see cref="Venues.VenueStaging.Attire"/>）か団体が決める。コードに人・会場の名前での分岐は無い。
/// </summary>
public sealed class Wardrobe
{
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly Lazy<Wardrobe> LoadedShipped = new(() =>
    {
        using var stream = typeof(Wardrobe).Assembly.GetManifestResourceStream("MiniRing.Characters.wardrobe.json") ?? throw new InvalidOperationException("wardrobe.json が組み込まれていません。");
        using var reader = new StreamReader(stream);
        return FromJson(reader.ReadToEnd());
    });

    private readonly IReadOnlyDictionary<string, Costume> _costumes;
    private readonly IReadOnlyDictionary<string, IReadOnlyList<string>> _occasions;
    private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> _people;

    private readonly IReadOnlyDictionary<string, IReadOnlyList<string>> _tasuki;

    private Wardrobe(File file)
    {
        _tasuki = file.Tasuki;
        _costumes = file.Costumes.ToDictionary(p => p.Key, p => (p.Value ?? throw new ArgumentException($"服 {p.Key} が空です。")).Validated($"服 {p.Key}"));
        _occasions = file.Occasions;
        _people = file.People;
        foreach (var name in _occasions.Values.SelectMany(v => v).Concat(_people.Values.SelectMany(p => p.Values)))
        {
            if (!_costumes.ContainsKey(name))
            {
                throw new ArgumentException($"衣装だんすに服 {name} がありません（{string.Join(", ", _costumes.Keys)}）。");
            }
        }

        foreach (var (occasion, names) in _occasions)
        {
            if (names.Count == 0)
            {
                throw new ArgumentException($"場 {occasion} の服の候補がありません。");
            }
        }

        foreach (var (occasion, colors) in _tasuki)
        {
            if (!_occasions.ContainsKey(occasion) || colors is not { Count: > 0 })
            {
                throw new ArgumentException($"たすきの場 {occasion} が無いか、色がありません。");
            }

            foreach (var color in colors)
            {
                _ = Voxels.Clothes.Rgb(color);
            }
        }

        foreach (var (person, choices) in _people)
        {
            if (choices.Keys.FirstOrDefault(o => !_occasions.ContainsKey(o)) is { } unknown)
            {
                throw new ArgumentException($"{person} の服の場 {unknown} がありません（{string.Join(", ", _occasions.Keys)}）。");
            }
        }
    }

    public static Wardrobe Shipped => LoadedShipped.Value;

    public IReadOnlyCollection<string> Occasions => [.. _occasions.Keys];

    public IReadOnlyDictionary<string, Costume> Costumes => _costumes;

    public IReadOnlyCollection<string> People => [.. _people.Keys];

    public static Wardrobe FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        try
        {
            var file = JsonSerializer.Deserialize<File>(json, ReadOptions);
            return file is { Costumes: not null, Occasions: not null, People: not null } ? new Wardrobe(file) : throw new ArgumentException("衣装だんすに costumes・occasions・people が要ります。", nameof(json));
        }
        catch (JsonException e)
        {
            throw new ArgumentException($"衣装だんすが読めません: {e.Message}", nameof(json), e);
        }
    }

    /// <summary>
    /// 場 <paramref name="occasion"/> の席ごとの服。自分で選んだ服のある人（<c>people</c>）はそれを、ほかの人は名前から決まる候補を着る。
    /// 候補は、前の席と同じ服にならないよう順に送る（二人が同じ服だと見分けにくい）。
    /// </summary>
    public IReadOnlyList<Costume> For(string occasion, IReadOnlyList<string> people)
    {
        ArgumentNullException.ThrowIfNull(people);
        if (!_occasions.TryGetValue(occasion, out var names))
        {
            throw new ArgumentException($"場 {occasion} の服がありません（{string.Join(", ", _occasions.Keys)}）。", nameof(occasion));
        }

        var worn = new HashSet<string>(StringComparer.Ordinal);
        var chosen = new List<Costume>();
        foreach (var person in people)
        {
            var name = _people.GetValueOrDefault(person)?.GetValueOrDefault(occasion);
            if (name is null)
            {
                var first = (int)(Hash(person) % (uint)names.Count);
                name = Enumerable.Range(0, names.Count).Select(k => names[(first + k) % names.Count]).FirstOrDefault(n => !worn.Contains(n)) ?? names[first];
            }

            worn.Add(name);
            var tasuki = _tasuki.GetValueOrDefault(occasion) is { } colors ? colors[chosen.Count % colors.Count] : null; // 席の印
            chosen.Add(_costumes[name] with { Name = name, Tasuki = tasuki ?? _costumes[name].Tasuki });
        }

        return chosen;
    }

    private static uint Hash(string text)
    {
        var h = 2166136261u;
        foreach (var c in text)
        {
            h = unchecked((h ^ c) * 16777619u);
        }

        return h ^ (h >> 15);
    }

    private sealed record File
    {
        [JsonPropertyName("costumes")]
        public Dictionary<string, Costume> Costumes { get; init; } = null!;

        [JsonPropertyName("occasions")]
        public Dictionary<string, IReadOnlyList<string>> Occasions { get; init; } = null!;

        /// <summary>場ごとの、席の順のたすきの色（赤・白で両者を見分ける場だけ）。</summary>
        [JsonPropertyName("tasuki")]
        public Dictionary<string, IReadOnlyList<string>> Tasuki { get; init; } = [];

        [JsonPropertyName("people")]
        public Dictionary<string, IReadOnlyDictionary<string, string>> People { get; init; } = null!;
    }
}
