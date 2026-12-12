using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace MiniRing.Venues;

/// <summary>
/// 会場（街のステージ、docs/plans/STAGES_PLAN.md）: 試合の場に置く物の 1 つのデータファイル（<c>Venues/&lt;id&gt;.json</c>）。
/// 会場の違いはすべてこのファイルの値で、コードに会場の名前での分岐を書かない（CLAUDE.md §1.8 と同じ考え）。
/// <para>
/// 段 S0（今）: 部屋（<see cref="LivingRoom"/>）とリング（<see cref="Ring"/>、大きさは <see cref="RingLayout"/>）は今まで通りに作り、その後に
/// 静的な箱の部品（<see cref="Pieces"/>）を足す。部品が無い会場（<see cref="DefaultId"/>）は、会場を指定しない試合とビット単位で同じ。
/// リング・部屋を外す（建設中のビルなど）・動く物・材質の床は、試合の決まりの側と一緒に S1 以降で足す。
/// </para>
/// </summary>
/// <param name="Id">会場の名前（小文字の英数字とハイフン、1〜32 文字）。ファイルの名前と同じ。</param>
/// <param name="Name">画面・記録に出す名前。</param>
/// <param name="Pieces">静的な箱の部品（当たりと見た目）。置く順は当たりを足す順（試合の再現がこの順に依る）。</param>
/// <param name="Props">床に置く拾える物（<see cref="VenueProp"/>、docs/GRAB.md）。無ければ置かない。置く順は物を足す順。</param>
public sealed record Venue(string Id, string Name, IReadOnlyList<VenuePiece> Pieces, IReadOnlyList<VenueProp>? Props = null)
{
    /// <summary>既定の会場（部品の無い今までの部屋とリング）の名前。</summary>
    public const string DefaultId = "living-room";

    /// <summary>1 つの会場に置ける部品の上限（壊れたファイル・記録で何千もの当たりを作らない）。</summary>
    public const int MaxPieces = 512;

    private static readonly Regex IdPattern = new("^[a-z0-9][a-z0-9-]{0,31}$", RegexOptions.CultureInvariant);

    /// <summary>ファイルを読む設定: 知らない欄は誤りにする（綴りの誤りを黙って無視しない）。</summary>
    internal static readonly JsonSerializerOptions ReadOptions = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>JSON を読んで検査する。形が壊れていれば <see cref="ArgumentException"/>。</summary>
    public static Venue FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        Venue? venue;
        try
        {
            venue = JsonSerializer.Deserialize<Venue>(json, ReadOptions);
        }
        catch (JsonException e)
        {
            throw new ArgumentException($"会場のファイルが読めません: {e.Message}", nameof(json), e);
        }

        return (venue ?? throw new ArgumentException("会場のファイルが空です。", nameof(json))).Validated();
    }

    /// <summary>検査して自分を返す（名前・部品の数・各部品の値）。</summary>
    public Venue Validated()
    {
        if (Id is null || !IdPattern.IsMatch(Id))
        {
            throw new ArgumentException($"会場の Id は小文字の英数字とハイフンで 1〜32 文字です（{Id}）。", nameof(Id));
        }

        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 64 || Name.Any(char.IsControl))
        {
            throw new ArgumentException($"会場 {Id} の Name は 1〜64 文字の制御文字なしです。", nameof(Name));
        }

        if (Pieces is null || Pieces.Count > MaxPieces)
        {
            throw new ArgumentException($"会場 {Id} の部品は 0〜{MaxPieces} 個です。", nameof(Pieces));
        }

        foreach (var piece in Pieces)
        {
            (piece ?? throw new ArgumentException($"会場 {Id} に空の部品があります。", nameof(Pieces))).Validate(Id);
        }

        VenueProp.ValidateAll(Id, Props);

        return this;
    }

    /// <summary>部品の並びまで値で比べる（記録の往復・同じ会場かの判定）。</summary>
    public bool Equals(Venue? other) =>
        other is not null && Id == other.Id && Name == other.Name && Pieces.SequenceEqual(other.Pieces)
        && (Props ?? []).SequenceEqual(other.Props ?? []);

    public override int GetHashCode() => HashCode.Combine(Id, Name, Pieces.Count);
}

/// <summary>
/// 会場の静的な箱の部品（物理の空間の m。位置はリングの面の中心から測る: リングの大きさに依らず置ける）。
/// </summary>
/// <param name="Name">部品の名前（ファイルを読む人のため。試合には響かない）。</param>
/// <param name="Center">箱の中心 [m]（X, Y, Z。リングの面の中心から。Y は上）。</param>
/// <param name="Half">箱の半分の大きさ [m]（X, Y, Z。回す前）。</param>
/// <param name="YawDegrees">Y 軸まわりの回転 [度]（右手の向き = 上から見下ろして反時計回りが正。<see cref="Quaternion.CreateFromAxisAngle"/> と同じ）。</param>
/// <param name="Color">色（R, G, B、0〜1）。無ければ灰色。描画だけ。</param>
/// <param name="Solid">当たりを持つか（偽なら見た目だけの飾り）。</param>
public sealed record VenuePiece(string Name, float[] Center, float[] Half, float YawDegrees = 0f, float[]? Color = null, bool Solid = true)
{
    /// <summary>部品の中心の、リングの面の中心からの距離の上限 [m]（壊れた値で遠くへ当たりを作らない）。</summary>
    public const float MaxReach = 200f;

    /// <summary>部品の半分の大きさの上限 [m]。</summary>
    public const float MaxHalf = 100f;

    /// <summary>部品の半分の大きさの下限 [m]（5 mm: これより薄い箱は物理の当たりをすり抜ける）。</summary>
    public const float MinHalf = 0.005f;

    private static readonly Vector4 DefaultColor = new(0.55f, 0.55f, 0.56f, 1f);

    /// <summary>箱の中心（リングの面の中心から）。</summary>
    [JsonIgnore]
    public Vector3 CenterVector => new(Center[0], Center[1], Center[2]);

    /// <summary>箱の半分の大きさ。</summary>
    [JsonIgnore]
    public Vector3 HalfVector => new(Half[0], Half[1], Half[2]);

    /// <summary>箱の向き（Y 軸まわり）。</summary>
    [JsonIgnore]
    public Quaternion Orientation => Quaternion.CreateFromAxisAngle(Vector3.UnitY, YawDegrees * (MathF.PI / 180f));

    /// <summary>描画の色（不透明）。</summary>
    [JsonIgnore]
    public Vector4 ColorVector => Color is { } c ? new Vector4(c[0], c[1], c[2], 1f) : DefaultColor;

    internal void Validate(string venue)
    {
        string Where() => $"会場 {venue} の部品 {Name}";
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 64 || Name.Any(char.IsControl))
        {
            throw new ArgumentException($"会場 {venue} の部品の Name は 1〜64 文字の制御文字なしです。");
        }

        if (Center is not { Length: 3 } || !Center.All(float.IsFinite) || CenterVector.Length() > MaxReach)
        {
            throw new ArgumentException($"{Where()}: Center は有限の数 3 つで、リングの面の中心から {MaxReach} m 以内です。");
        }

        if (Half is not { Length: 3 } || !Half.All(h => float.IsFinite(h) && h >= MinHalf && h <= MaxHalf))
        {
            throw new ArgumentException($"{Where()}: Half は {MinHalf}〜{MaxHalf} m の数 3 つです。");
        }

        if (!float.IsFinite(YawDegrees) || MathF.Abs(YawDegrees) > 360f)
        {
            throw new ArgumentException($"{Where()}: YawDegrees は −360〜360 です。");
        }

        if (Color is not null && (Color.Length != 3 || !Color.All(c => float.IsFinite(c) && c is >= 0f and <= 1f)))
        {
            throw new ArgumentException($"{Where()}: Color は 0〜1 の数 3 つです。");
        }
    }

    /// <summary>配列の中身まで値で比べる。</summary>
    public bool Equals(VenuePiece? other) =>
        other is not null && Name == other.Name && Center.SequenceEqual(other.Center) && Half.SequenceEqual(other.Half)
        && YawDegrees.Equals(other.YawDegrees) && Solid == other.Solid
        && (Color is null ? other.Color is null : other.Color is not null && Color.SequenceEqual(other.Color));

    public override int GetHashCode() => HashCode.Combine(Name, YawDegrees, Solid);
}
