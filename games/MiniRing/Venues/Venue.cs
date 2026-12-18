using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace MiniRing.Venues;

/// <summary>
/// 会場（街のステージ、docs/plans/STAGES_PLAN.md）: 試合の場に置く物の 1 つのデータファイル（<c>Venues/&lt;id&gt;.json</c>）。
/// 会場の違いはすべてこのファイルの値で、コードに会場の名前での分岐を書かない（CLAUDE.md §1.8 と同じ考え）。
/// <para>
/// 段 S0: 部屋（<see cref="LivingRoom"/>）とリング（<see cref="Ring"/>、大きさは <see cref="RingLayout"/>）は今まで通りに作り、その後に
/// 静的な箱の部品（<see cref="Pieces"/>）を足す。部品が無い会場（<see cref="DefaultId"/>）は、会場を指定しない試合とビット単位で同じ。
/// 段 S1: リング・部屋を外せる（<see cref="Ring"/> が偽: 足場だけの会場）・部品の上面の材質・始めの立ち位置・落ちきったら場の外・横から映すカメラ。
/// 足の下の当たりの面（床の衝撃・破片・生成・ボットの地形の読み）は <see cref="Terrain"/> の 1 つのモデル。動く物は後の段。
/// </para>
/// </summary>
/// <param name="Id">会場の名前（小文字の英数字とハイフン、1〜32 文字）。ファイルの名前と同じ。</param>
/// <param name="Name">画面・記録に出す名前。</param>
/// <param name="Pieces">静的な箱の部品（当たりと見た目）。置く順は当たりを足す順（試合の再現がこの順に依る）。</param>
/// <param name="Ring">部屋とリングを作るか（既定 true）。偽なら部品だけの会場（建設中のビルの足場など。段 S1）: 足場の形が試合の場で、
/// 始めの立ち位置（<paramref name="Starts"/>）が要る。ロープも縁も無く、端の危なさはボットが地形から読む（<see cref="Terrain"/>）。</param>
/// <param name="Starts">始めの足の位置 [m]（席の順: 赤・青…。リングの面の中心から）。あればコーナー・中央の代わりにここから向き合って始め、
/// 休み・ダウンの間に下がる所もここから選ぶ。リングの無い会場では 2 つ以上が要る。高さは足の下の部品の上面へ上げる（<see cref="Terrain.SpawnHeight"/>）。</param>
/// <param name="OutBelow">場から落ちたとみなす腰の高さ [m]（リングの面の中心から）。腰がこれより下で体が止まったら（落ちきったら）、リングアウトと同じに
/// ラウンドが終わる。止まるまで待つのは、落ちた衝撃を体へ効かせ終えてから決めるため（死ぬか生き残るかは材料から出る。キルラインではない）。
/// null なら、リングの会場はリングの縁、リングの無い会場は落ちても終わらない。</param>
/// <param name="View">横から映すカメラ（2.5D）の、見る側の水平の向き（X, Z。会場から目への向き）。null なら今までのカメラ。描画だけ（試合に響かない）。</param>
/// <param name="Props">床に置く拾える物（<see cref="VenueProp"/>、docs/GRAB.md）。無ければ置かない。置く順は物を足す順。</param>
/// <param name="Presses">周期で下りる油圧プレス（<see cref="VenuePress"/>、段 S1b）。無ければ置かない。置く順は剛体を足す順（試合の再現がこの順に依る）。</param>
public sealed record Venue(string Id, string Name, IReadOnlyList<VenuePiece> Pieces, bool Ring = true, float[][]? Starts = null, float? OutBelow = null, float[]? View = null, IReadOnlyList<VenueProp>? Props = null,
    IReadOnlyList<VenuePress>? Presses = null)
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

        if (Starts is not null && (Starts.Length is < 2 or > 16
            || Starts.Any(s => s is not { Length: 3 } || !s.All(float.IsFinite) || new Vector3(s[0], s[1], s[2]).Length() > VenuePiece.MaxReach)))
        {
            throw new ArgumentException($"会場 {Id} の Starts は 2〜16 個の、有限の数 3 つ（リングの面の中心から {VenuePiece.MaxReach} m 以内）です。", nameof(Starts));
        }

        if (!Ring && Starts is null)
        {
            throw new ArgumentException($"リングの無い会場 {Id} には始めの立ち位置 Starts が要ります。", nameof(Starts));
        }

        if (OutBelow is { } outBelow && (!float.IsFinite(outBelow) || MathF.Abs(outBelow) > VenuePiece.MaxReach))
        {
            throw new ArgumentException($"会場 {Id} の OutBelow は有限で ±{VenuePiece.MaxReach} m 以内です。", nameof(OutBelow));
        }

        if (View is not null && (View.Length != 2 || !View.All(float.IsFinite) || (View[0] * View[0]) + (View[1] * View[1]) < 1e-6f))
        {
            throw new ArgumentException($"会場 {Id} の View は 0 でない水平の向き（X, Z の数 2 つ）です。", nameof(View));
        }

        VenueProp.ValidateAll(Id, Props);

        if (Presses is not null)
        {
            if (Presses.Count > VenuePress.MaxPresses)
            {
                throw new ArgumentException($"会場 {Id} のプレスは 0〜{VenuePress.MaxPresses} 台です。", nameof(Presses));
            }

            foreach (var press in Presses)
            {
                (press ?? throw new ArgumentException($"会場 {Id} に空のプレスがあります。", nameof(Presses))).Validate(Id);
            }
        }

        return this;
    }

    /// <summary>席 <paramref name="seat"/> の始めの足の位置（リングの面の中心から）。無ければ null。</summary>
    public Vector3? StartOf(int seat) =>
        Starts is { } starts && seat >= 0 && seat < starts.Length ? new Vector3(starts[seat][0], starts[seat][1], starts[seat][2]) : null;

    /// <summary>横から映すカメラの、会場から目への水平の向き（長さ 1）。無ければ null。</summary>
    [JsonIgnore]
    public Vector3? ViewDirection => View is { } v ? Vector3.Normalize(new Vector3(v[0], 0f, v[1])) : null;

    /// <summary>部品の並びまで値で比べる（記録の往復・同じ会場かの判定）。</summary>
    public bool Equals(Venue? other) =>
        other is not null && Id == other.Id && Name == other.Name && Pieces.SequenceEqual(other.Pieces)
        && Ring == other.Ring && Nullable.Equals(OutBelow, other.OutBelow)
        && (View is null ? other.View is null : other.View is not null && View.SequenceEqual(other.View))
        && (Starts is null ? other.Starts is null : other.Starts is not null && Starts.Length == other.Starts.Length && Starts.Zip(other.Starts).All(p => p.First.SequenceEqual(p.Second)))
        && (Props ?? []).SequenceEqual(other.Props ?? [])
        && (Presses ?? []).SequenceEqual(other.Presses ?? []);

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
/// <param name="Material">上面の材質（<see cref="SurfaceMaterials"/> の名前: canvas・concrete・steel・wood・net・sand）。null は木（<see cref="SurfaceMaterials.Wood"/>）。
/// 落ちた体がこの面で止まったときの潰れ方を決める（<see cref="SurfaceMaterial"/>）。</param>
/// <param name="Belt">動く床（ベルトコンベア、段 S1b）: 上面が動く速さ [m/s]（水平 X, Z。箱を回した後の世界の向き）。null は動かない面。
/// 上に乗った体の足は、ベルトと足の相対速度の向きに摩擦力を受ける（クーロンの法則: 上限は μ N。<c>BoxingGame.Machines.cs</c>）。足がベルトに逆らって歩けば運ばれにくい。</param>
public sealed record VenuePiece(string Name, float[] Center, float[] Half, float YawDegrees = 0f, float[]? Color = null, bool Solid = true, string? Material = null, float[]? Belt = null)
{
    /// <summary>ベルトの上面の水平の速さ（動かない面は <see cref="Vector2.Zero"/>）。</summary>
    [JsonIgnore]
    public Vector2 BeltVelocity => Belt is { } b ? new Vector2(b[0], b[1]) : Vector2.Zero;

    /// <summary>上面の材質。</summary>
    [JsonIgnore]
    public SurfaceMaterial SurfaceMaterial => Material is { } name ? SurfaceMaterials.Get(name) : SurfaceMaterials.Wood;

    /// <summary>部品の中心の、リングの面の中心からの距離の上限 [m]（壊れた値で遠くへ当たりを作らない）。</summary>
    public const float MaxReach = 200f;

    /// <summary>部品の半分の大きさの上限 [m]。</summary>
    public const float MaxHalf = 100f;

    /// <summary>ベルトの速さの上限 [m/s]（壊れた値で体を撃ち出さない。実物の工場のコンベアは 0.1〜3 m/s）。</summary>
    public const float MaxBeltSpeed = 10f;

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

        if (Belt is not null && (Belt.Length != 2 || !Belt.All(v => float.IsFinite(v) && MathF.Abs(v) <= MaxBeltSpeed) || !Solid))
        {
            throw new ArgumentException($"{Where()}: Belt は ±{MaxBeltSpeed} m/s 以内の数 2 つ（X, Z）で、当たりを持つ部品だけに付けます。");
        }

        if (Material is not null && !SurfaceMaterials.Names.Contains(Material))
        {
            throw new ArgumentException($"{Where()}: Material は {string.Join("・", SurfaceMaterials.Names)} のどれかです（{Material}）。");
        }
    }

    /// <summary>配列の中身まで値で比べる。</summary>
    public bool Equals(VenuePiece? other) =>
        other is not null && Name == other.Name && Center.SequenceEqual(other.Center) && Half.SequenceEqual(other.Half)
        && YawDegrees.Equals(other.YawDegrees) && Solid == other.Solid && Material == other.Material
        && (Belt is null ? other.Belt is null : other.Belt is not null && Belt.SequenceEqual(other.Belt))
        && (Color is null ? other.Color is null : other.Color is not null && Color.SequenceEqual(other.Color));

    public override int GetHashCode() => HashCode.Combine(Name, YawDegrees, Solid);
}
