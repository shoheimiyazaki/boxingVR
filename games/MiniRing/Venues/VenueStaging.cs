using System.Text.Json;
using System.Text.Json.Serialization;
using Aigis.Render.Cinematic;
using MiniRing.Weapons;

namespace MiniRing.Venues;

/// <summary>
/// 会場の見せ方（描画だけ。docs/STAGE_LOOK.md）: 空・太陽・空気・雨・灯り・色調と、当たりを持たない飾り。<c>Venues/Looks/&lt;id&gt;.json</c>。
/// 会場の本体（<see cref="Venue"/>。当たりと記録に入る）とは別のファイルなので、変えても試合・リプレイは変わらない。
/// 位置は会場と同じ: 基準点（リングの面の中心）から [m]、Y は上。色は表示の色（sRGB）0〜1。
/// </summary>
public sealed record VenueStaging
{
    /// <summary>この見せ方を使う会場の id。</summary>
    public IReadOnlyList<string> Venues { get; init; } = [];

    /// <summary>空の絵（<see cref="StageAssets.Sky(string)"/>）。null なら <see cref="SkyColor"/> の一色。</summary>
    public string? Sky { get; init; }

    public float[] SkyColor { get; init; } = [0.02f, 0.02f, 0.03f];

    /// <summary>空を水平に回す角 [°]。</summary>
    public float SkyTurn { get; init; }

    public float SkyIntensity { get; init; } = 1f;

    /// <summary>空の彩度・締まり（1 = 絵のまま）と、掛ける色。空から来る光・反射にも同じ物が効く。</summary>
    public float SkySaturation { get; init; } = 1f;

    public float SkyContrast { get; init; } = 1f;

    public float[] SkyTint { get; init; } = [1f, 1f, 1f];

    /// <summary>空のマスの大きさ [°]（0 = なめらか）。</summary>
    public float SkyCell { get; init; }

    /// <summary>空の光が物へ届く割合（屋内は小さく）。</summary>
    public float SkyAmbient { get; init; } = 1f;

    /// <summary>画面の外の反射に空が映る割合（屋内は小さく）。</summary>
    public float SkyReflection { get; init; } = 1f;

    /// <summary>どこにも等しく足す光（部屋の跳ね返り）。</summary>
    public float[] Ambient { get; init; } = [0f, 0f, 0f];

    public StageSun Sun { get; init; } = new();

    /// <summary>箱のマスの大きさ [m]（0 = マス無し）。</summary>
    public float Voxel { get; init; } = 0.05f;

    public StageFog Fog { get; init; } = new();

    public WeatherSettings Weather { get; init; } = new();

    public StageGrade Grade { get; init; } = new();

    /// <summary>会場の部品（<see cref="VenuePiece.Name"/>。末尾の <c>*</c> で前方一致）の見た目の差し替え。上から順に、書いてある値だけを重ねる。</summary>
    public IReadOnlyDictionary<string, StageSurface> Surfaces { get; init; } = new Dictionary<string, StageSurface>();

    /// <summary>会場に置いたボクセルの物の明るさ（種類 → 色に掛ける 0〜1）: 鉄球の煤・壁の汚れ。書かなければ材料の色のまま。</summary>
    public IReadOnlyDictionary<WeaponKind, float> Solids { get; init; } = new Dictionary<WeaponKind, float>();

    /// <summary>会場の本体の景色（<see cref="Venue.Scenery"/>）を描くか。</summary>
    public bool Scenery { get; init; } = true;

    public IReadOnlyList<StageBox> Boxes { get; init; } = [];

    public IReadOnlyList<StageModel> Models { get; init; } = [];

    /// <summary>動く物（プレス・電車・鉄球。会場の物の名前）の見た目。位置は物の真ん中から、向きは物と一緒に動く。書かなければ今までの形のまま。</summary>
    public IReadOnlyDictionary<string, StageMover> Movers { get; init; } = new Dictionary<string, StageMover>();

    public IReadOnlyList<StageLight> Lights { get; init; } = [];

    public IReadOnlyList<StageCity> Cities { get; init; } = [];

    public IReadOnlyList<StageScatter> Scatters { get; init; } = [];

    public IReadOnlyList<StageEmitter> Emitters { get; init; } = [];

    /// <summary>会場の物の音の響き（<see cref="Audio.SceneAcoustics"/>）。書かなければ返る面の無い野外。</summary>
    public Audio.StageAcoustics? Acoustics { get; init; }

    /// <summary>選手の服の場（<see cref="Attire.Wardrobe"/> の occasions の名前。描画だけ）。書かなければトランクス。</summary>
    public string? Attire { get; init; }

    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>読んで確かめる。</summary>
    public static VenueStaging FromJson(string json, string name)
    {
        ArgumentNullException.ThrowIfNull(json);
        try
        {
            var staging = JsonSerializer.Deserialize<VenueStaging>(json, ReadOptions) ?? throw new ArgumentException($"会場の見せ方 {name} が空です。", nameof(json));
            staging.Validate(name);
            return staging;
        }
        catch (JsonException e)
        {
            throw new ArgumentException($"会場の見せ方 {name} が読めません: {e.Message}", nameof(json), e);
        }
    }

    /// <summary>1 つの <c>Repeat</c> が作る物の上限。1 個ずつ描く部品になるので、書き間違いの桁をここで止める。</summary>
    private const int MostRepeats = 2048;

    private void Validate(string name)
    {
        void Need(bool ok, string what)
        {
            if (!ok)
            {
                throw new ArgumentException($"会場の見せ方 {name}: {what}");
            }
        }

        static bool Triple(float[]? v) => v is { Length: 3 } && v.All(float.IsFinite);
        static bool Repeats(float[][]? r) => r is null || (r.Length <= 3 && r.All(s => s is { Length: 4 } && s.All(float.IsFinite) && s[0] is >= 1f and <= 512f) && r.Aggregate(1f, (n, s) => n * s[0]) <= MostRepeats);
        static bool Palette(float[][]? c) => c is { Length: > 0 } && c.All(Triple);

        // JSON の null は型の注釈をすり抜けて入るので、名前つきの誤りにしてから中を見る。
        static bool Written(params IEnumerable<object?> parts) => parts.All(p => p is not null);
        Need(Written(Venues, Surfaces, Solids, Boxes, Models, Movers, Lights, Cities, Scatters, Emitters, Sun, Fog, Weather, Grade), "節と一覧に null は書けません（要らない欄は消します）。");
        Need(Written([.. Surfaces.Values, .. Boxes, .. Models, .. Movers.Values, .. Lights, .. Cities, .. Scatters, .. Emitters]) && Movers.Values.All(m => Written(m.Boxes, m.Models)), "一覧の中身に null は書けません。");
        Need(Venues.Count > 0, "Venues（使う会場の id）が要ります。");
        Need(Triple(SkyColor) && Triple(SkyTint) && Triple(Ambient) && Triple(Sun.Color) && Triple(Fog.Tint) && Triple(Grade.Shadows) && Triple(Grade.Highlights), "色は有限の数 3 つです。");
        Need(Acoustics is null || Acoustics.IsValid, "Acoustics は Center と Size（1〜200 m）が数 3 つ、Absorption が 0.02〜1 です。");
        Need(Attire is null || MiniRing.Attire.Wardrobe.Shipped.Occasions.Contains(Attire), $"Attire の場 {Attire} が wardrobe.json にありません。");
        Need(float.IsFinite(Voxel) && Voxel is >= 0f and <= 10f, "Voxel は 0〜10 m です。");
        Need(Solids.Values.All(v => float.IsFinite(v) && v is >= 0f and <= 1f), "Solids の明るさは 0〜1 です。");
        foreach (var (piece, surface) in Surfaces)
        {
            surface.Validate(name, piece);
        }

        foreach (var box in Boxes.Concat(Movers.Values.SelectMany(m => m.Boxes)))
        {
            box.Validate(name, box.Name ?? "Boxes");
            Need(Triple(box.Center) && Triple(box.Half) && box.Half.All(h => h > 0f) && Repeats(box.Repeat), $"Boxes の {box.Name}: Center・Half（正）は数 3 つ、Repeat は [個数, dx, dy, dz] を 3 つまで（個数の積は {MostRepeats} まで）です。");
        }

        foreach (var model in Models.Concat(Movers.Values.SelectMany(m => m.Models)))
        {
            Need(!string.IsNullOrWhiteSpace(model.Model) && Triple(model.Position) && (model.Tint is null || Triple(model.Tint)) && Repeats(model.Repeat) && model.Scale > 0f, $"Models の {model.Model}: Position は数 3 つ、Scale は正です。");
        }

        foreach (var light in Lights)
        {
            Need(Triple(light.Position) && Triple(light.Color) && (light.Direction is null || Triple(light.Direction)) && Repeats(light.Repeat) && light.Range > 0f && light.Cone is > 0f and < 175f, "Lights: Position・Color・Direction は数 3 つ、Range は正、Cone は 0〜175° です。");
        }

        foreach (var city in Cities)
        {
            Need(city.Count is >= 0 and <= 400 && city.Near > 0f && city.Far > city.Near && city.Height is { Length: 2 } && city.Width is { Length: 2 } && Palette(city.Colors), "Cities: Colors は 1 色以上、Count は 0〜400、0 < Near < Far、Height・Width は [最小, 最大] です。");
        }

        foreach (var scatter in Scatters)
        {
            scatter.Validate(name, "Scatters");
            Need(scatter.Count is >= 0 and <= 4000 && Triple(scatter.Center) && Triple(scatter.Half) && scatter.Size is { Length: 2 } && scatter.Size[0] > 0f && Palette(scatter.Colors), "Scatters: Colors は 1 色以上、Count は 0〜4000、Size は [最小, 最大]（正）です。");
        }

        foreach (var e in Emitters)
        {
            Need(Triple(e.Position) && Triple(e.Box) && Triple(e.Velocity) && Triple(e.Color) && e.Count is >= 0 and <= 600 && e.Life > 0f && e.Size is { Length: 2 }, "Emitters: Count は 0〜600、Life は正、Size は [始め, 終わり] です。");
        }
    }
}

/// <summary>太陽（または月）。<see cref="Azimuth"/> は +Z から +X へ [°]。</summary>
public sealed record StageSun
{
    public float Azimuth { get; init; }

    public float Elevation { get; init; } = 45f;

    public float[] Color { get; init; } = [1f, 1f, 1f];

    /// <summary>太陽を向いた白い面の明るさ。</summary>
    public float Intensity { get; init; }

    public float Softness { get; init; } = 1.5f;

    /// <summary>影の地図が覆う箱の半分の幅 [m]（基準点の周り）。</summary>
    public float ShadowReach { get; init; } = 14f;

    /// <summary>その箱の外でも、光の側へこの長さ [m] までの物は影を落とし、雨を遮る（高い屋根のある会場で使う）。</summary>
    public float CasterReach { get; init; }
}

/// <summary>空気。<see cref="FogSettings"/> と同じ（高さは基準点から [m]、消える割合は 1 m あたり）。</summary>
public sealed record StageFog
{
    public float Density { get; init; }

    public float HeightFalloff { get; init; }

    public float BaseHeight { get; init; }

    public float MaxOpacity { get; init; } = 1f;

    public float[] Tint { get; init; } = [1f, 1f, 1f];

    public float SunScatter { get; init; } = 1f;

    public float LightScatter { get; init; } = 1f;

    public float Anisotropy { get; init; } = 0.6f;

    public float MaxDistance { get; init; } = 40f;
}

/// <summary>露出と色調（<see cref="GradeSettings"/>）。</summary>
public sealed record StageGrade
{
    public float Exposure { get; init; } = 1f;

    public float Contrast { get; init; } = 1f;

    public float Saturation { get; init; } = 1f;

    public float Temperature { get; init; }

    public float[] Shadows { get; init; } = [1f, 1f, 1f];

    public float[] Highlights { get; init; } = [1f, 1f, 1f];

    public float Bloom { get; init; } = 0.08f;

    public float Vignette { get; init; } = 0.3f;
}

/// <summary>面の見た目。書いてある値だけを使う（書かなければ元のまま）。</summary>
public record StageSurface
{
    public float[]? Color { get; init; }

    /// <summary>面の絵（<see cref="RoomAssets.SurfaceNames"/>。<c>none</c> = 絵なし）。</summary>
    public string? Look { get; init; }

    /// <summary>絵 1 枚の大きさ [m]。</summary>
    public float? Tile { get; init; }

    public float? Rough { get; init; }

    public float? Metal { get; init; }

    /// <summary>マスの大きさ [m]（0 = マス無し）。</summary>
    public float? Voxel { get; init; }

    /// <summary>光る強さ（表の色 × この値）。</summary>
    public float? Emission { get; init; }

    public SurfacePattern? Pattern { get; init; }

    /// <summary>模様の量: <see cref="SurfacePattern.Facade"/> は灯った窓の割合、縞・網・窓は幅 [m]。</summary>
    public float? Amount { get; init; }

    /// <summary>雨に濡れる割合（屋根の下は 0）。</summary>
    public float? Wet { get; init; }

    public bool? Turned { get; init; }

    /// <summary>描かない（代わりの飾りを置くとき）。当たりは残る。</summary>
    public bool? Hide { get; init; }

    internal StageSurface Over(StageSurface under) => new()
    {
        Color = Color ?? under.Color,
        Look = Look ?? under.Look,
        Tile = Tile ?? under.Tile,
        Rough = Rough ?? under.Rough,
        Metal = Metal ?? under.Metal,
        Voxel = Voxel ?? under.Voxel,
        Emission = Emission ?? under.Emission,
        Pattern = Pattern ?? under.Pattern,
        Amount = Amount ?? under.Amount,
        Wet = Wet ?? under.Wet,
        Turned = Turned ?? under.Turned,
        Hide = Hide ?? under.Hide,
    };

    internal void Validate(string staging, string where)
    {
        if (Color is not null && (Color.Length != 3 || !Color.All(c => float.IsFinite(c) && c is >= 0f and <= 1f)))
        {
            throw new ArgumentException($"会場の見せ方 {staging} の {where}: Color は 0〜1 の数 3 つです。");
        }

        if (Look is not null && Look != VenuePiece.NoLook && !RoomAssets.SurfaceNames.Contains(Look))
        {
            throw new ArgumentException($"会場の見せ方 {staging} の {where}: Look は {VenuePiece.NoLook}・{string.Join("・", RoomAssets.SurfaceNames)} のどれかです（{Look}）。");
        }

        if (new[] { Tile, Rough, Metal, Voxel, Emission, Amount, Wet }.Any(v => v is { } x && (!float.IsFinite(x) || x < 0f)) || Tile is 0f)
        {
            throw new ArgumentException($"会場の見せ方 {staging} の {where}: Tile・Rough・Metal・Voxel・Emission・Amount・Wet は 0 以上の有限の数です（Tile は正）。");
        }
    }
}

public enum StageShape
{
    Box,
    Cylinder,
    Sphere,
}

/// <summary>飾りの箱（円柱・球）。<see cref="Repeat"/> は [個数, dx, dy, dz] の並び（格子は 2 つ書く）。</summary>
public sealed record StageBox : StageSurface
{
    public string? Name { get; init; }

    public StageShape Shape { get; init; }

    public float[] Center { get; init; } = [0f, 0f, 0f];

    public float[] Half { get; init; } = [0.5f, 0.5f, 0.5f];

    /// <summary>回す角 [°]: 前後の傾き（X）・左右の傾き（Z）・水平（Y）の順に回す。</summary>
    public float Pitch { get; init; }

    public float Roll { get; init; }

    public float Yaw { get; init; }

    public float[][]? Repeat { get; init; }
}

/// <summary>飾りのモデル（<see cref="StageAssets.Model"/>、マスの立体）。<see cref="Position"/> は底の真ん中。</summary>
public sealed record StageModel
{
    public string Model { get; init; } = "";

    public float[] Position { get; init; } = [0f, 0f, 0f];

    public float Yaw { get; init; }

    public float Pitch { get; init; }

    public float Roll { get; init; }

    /// <summary>実物大に掛ける倍率。</summary>
    public float Scale { get; init; } = 1f;

    /// <summary>色に掛ける色。</summary>
    public float[]? Tint { get; init; }

    /// <summary>光る色の部分の強さ。</summary>
    public float Glow { get; init; } = 4f;

    public float Wet { get; init; } = 1f;

    public float[][]? Repeat { get; init; }
}

/// <summary>動く物の見た目（当たりは変わらない）。</summary>
public sealed record StageMover
{
    public IReadOnlyList<StageBox> Boxes { get; init; } = [];

    public IReadOnlyList<StageModel> Models { get; init; } = [];
}

/// <summary>灯り。<see cref="Direction"/> があれば円錐（<see cref="Cone"/> は全体の開き [°]）。</summary>
public sealed record StageLight
{
    public float[] Position { get; init; } = [0f, 0f, 0f];

    public float[] Color { get; init; } = [1f, 1f, 1f];

    /// <summary>1 m 離れた白い面の明るさ。</summary>
    public float Intensity { get; init; } = 1f;

    public float Range { get; init; } = 6f;

    public float[]? Direction { get; init; }

    public float Cone { get; init; } = 80f;

    public bool Shadow { get; init; }

    /// <summary>光源の大きさ [m]（面に近いときの明るさの頭打ち）。</summary>
    public float Radius { get; init; } = 0.08f;

    /// <summary>空気に見える筋の強さ。</summary>
    public float Scatter { get; init; } = 1f;

    /// <summary>揺らぎの深さ（炎・切れかけの管）0〜1。</summary>
    public float Flicker { get; init; }

    /// <summary>点滅の周期 [s]（0 = 点きっぱなし）。</summary>
    public float Blink { get; init; }

    public float[][]? Repeat { get; init; }
}

/// <summary>遠くの街: 基準点の周りの扇に、種から並べたビル（窓の灯りつき）。</summary>
public sealed record StageCity
{
    public int Count { get; init; } = 60;

    public int Seed { get; init; } = 1;

    /// <summary>扇の始めと終わりの向き [°]（+Z から +X へ）。</summary>
    public float From { get; init; } = -60f;

    public float To { get; init; } = 60f;

    public float Near { get; init; } = 60f;

    public float Far { get; init; } = 220f;

    /// <summary>足元の高さ [m]。</summary>
    public float Base { get; init; }

    public float[] Height { get; init; } = [15f, 60f];

    public float[] Width { get; init; } = [8f, 20f];

    /// <summary>灯った窓の割合と明るさ。</summary>
    public float Lit { get; init; } = 0.3f;

    public float Emission { get; init; } = 2f;

    public float[][] Colors { get; init; } = [[0.3f, 0.3f, 0.33f]];
}

/// <summary>散らばった物: 箱の範囲に、種から並べた小さな箱（瓦礫・砂利・紙くず）。</summary>
public sealed record StageScatter : StageSurface
{
    public int Count { get; init; } = 40;

    public int Seed { get; init; } = 1;

    public float[] Center { get; init; } = [0f, 0f, 0f];

    public float[] Half { get; init; } = [1f, 0f, 1f];

    public float[] Size { get; init; } = [0.05f, 0.2f];

    /// <summary>高さ / 幅。</summary>
    public float Flat { get; init; } = 0.6f;

    /// <summary>山の高さ [m]: 真ん中ほど高く積む。</summary>
    public float Heap { get; init; }

    public float[][] Colors { get; init; } = [[0.5f, 0.5f, 0.5f]];
}

/// <summary>空中の粒（蒸気・火花・土ぼこり）。時刻だけの関数で、試合に響かない。</summary>
public sealed record StageEmitter
{
    public float[] Position { get; init; } = [0f, 0f, 0f];

    /// <summary>生まれる範囲の半分 [m]。</summary>
    public float[] Box { get; init; } = [0f, 0f, 0f];

    public int Count { get; init; } = 24;

    public float Life { get; init; } = 2f;

    public float[] Velocity { get; init; } = [0f, 0.5f, 0f];

    /// <summary>速さのばらつき [m/s]。</summary>
    public float Spread { get; init; } = 0.2f;

    /// <summary>下向きの加速 [m/s²]。</summary>
    public float Gravity { get; init; }

    /// <summary>大きさ [m]: 始めと終わり。</summary>
    public float[] Size { get; init; } = [0.1f, 0.4f];

    public float[] Color { get; init; } = [1f, 1f, 1f];

    public float Opacity { get; init; } = 0.2f;

    public bool Additive { get; init; }

    /// <summary>まとめて出る周期 [s]（0 = 出続ける）。</summary>
    public float Burst { get; init; }
}
