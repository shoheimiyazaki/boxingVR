using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MiniRing.Weapons;

/// <summary>
/// 武器のファイル（ファイターのパッケージの <c>weapon/weapon.json</c>、2026-12-22、docs/FIGHTER_KIT.md「オリジナルの武器」）: 形・材質・握る所・振り方の借り先だけを書く。
/// 強さの倍率・材質の値は書けない（CLAUDE.md §1.7: 強さは見えている形と材質から物理で出る）。
/// <para>
/// 座標 [m]: X = 長い向き（握りが −X の側、打つ端が +X の側。原点はどこでもよい）、Y = 刃の幅の向き（片刃の刃は −Y の側）、Z = 厚さ。柄の芯は Y = Z = 0 を通る。
/// 部品は書いた順に重ねる（後の部品が前の部品のセルを置き換える）。形は .vox（<see cref="Vox"/>）でも書ける。
/// </para>
/// </summary>
public sealed record WeaponFile
{
    /// <summary>このビルドが読む形式の版。</summary>
    public const int CurrentFormat = 1;

    /// <summary>読む JSON の大きさの上限（壊れた・悪意のあるファイルで固まらない）。</summary>
    public const int MaxJsonLength = 256 * 1024;

    /// <summary>.vox の大きさの上限。</summary>
    public const int MaxVoxBytes = 4 * 1024 * 1024;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        RespectRequiredConstructorParameters = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public required int Format { get; init; }

    /// <summary>表示の名前（1〜24 文字）。</summary>
    public required string Name { get; init; }

    /// <summary>
    /// 振り方（型・構え・教科書）を借りる武器: <c>katana</c>・<c>longsword</c>・<c>ironSword</c>・<c>club</c>・<c>bat</c>・<c>staff</c>・<c>jo</c>。
    /// 書かなければ、作った形の量（長さ・質量・重心・幅・刃の鋭さ）がいちばん近い武器（拾った物と同じ選び方）。
    /// </summary>
    public string? Handling { get; init; }

    /// <summary>セルの大きさ [m]（<see cref="WeaponDesign.MinCell"/>〜<see cref="WeaponDesign.MaxCell"/>。既定は刀剣と同じ 3.5 mm）。</summary>
    public float? Cell { get; init; }

    /// <summary>利き手で握る所の X（両手の武器なら上の手）。</summary>
    public required float Grip { get; init; }

    /// <summary>手を置ける柄の範囲（X の最小・最大）。</summary>
    public required WeaponHandle Handle { get; init; }

    /// <summary>打つ端の X・Y（書かなければ +X の端）。間合いと振りの速さを測る点で、当たりは形の全部で起きる。</summary>
    public float[]? Tip { get; init; }

    /// <summary>
    /// 打つ端を横へ押したときの、しなりの固さ [N/m]（握りを止めて端を 1 m たわませる力の比例。竹刀のような、しなる武器だけに書く）。書かなければ、しならない棒
    /// （腕と体の重さが当たりにそのまま乗る）。書けば、当たっている短い間（<see cref="WeaponDesign.FlexContactSeconds"/>）にばねが伝える分だけが乗る。
    /// </summary>
    public float? Flex { get; init; }

    /// <summary>形の部品。</summary>
    public WeaponPart[]? Parts { get; init; }

    /// <summary>形を .vox で書くときのファイル名（weapon/ の中）。X = 0 はモデルの −X の端、Y = Z = 0 はモデルの箱の真ん中。</summary>
    public string? Vox { get; init; }

    /// <summary>.vox の形に研いだ刃があるときの、刃の断面（部品で書く形は plate の <c>bevel</c> から出る）。</summary>
    public WeaponEdge? Edge { get; init; }

    public static WeaponFile Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (json.Length > MaxJsonLength)
        {
            throw new InvalidDataException($"武器のファイルが大きすぎます（{json.Length} 文字、上限 {MaxJsonLength}）。");
        }

        WeaponFile file;
        try
        {
            file = JsonSerializer.Deserialize<WeaponFile>(json, Options) ?? throw new InvalidDataException("武器のファイルが空です。");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"武器のファイルを読めません: {e.Message}", e);
        }

        return file.Format == CurrentFormat ? file
            : throw new InvalidDataException($"武器のファイルの format {file.Format} は読めません（このビルドは {CurrentFormat}）。");
    }

    /// <summary>決まった書き方の JSON（同じ中身なら同じ文字: 武器の番号のハッシュと記録に使う）。</summary>
    public string ToJson() => JsonSerializer.Serialize(this, Options).ReplaceLineEndings("\n");
}

/// <summary>柄の範囲（X）[m]。</summary>
public sealed record WeaponHandle(float From, float To);

/// <summary>研いだ刃の断面: 刃の厚さ [m] と、刃先からその厚さになるまでの距離 [m]。</summary>
public sealed record WeaponEdge(float Thickness, float Bevel);

/// <summary>
/// 武器の部品 1 つ。<see cref="Shape"/> ごとに使う欄が違う（余計な欄・足りない欄は断る）:
/// <list type="bullet">
/// <item><c>rod</c>: 丸い棒。<c>from</c>・<c>to</c>（芯の両端 [x,y,z]）・<c>radius</c>・<c>endRadius</c>（省けば同じ太さ）・<c>hollow</c>（肉厚。省けば中まで詰まる）。</item>
/// <item><c>box</c>: 箱。<c>center</c>・<c>size</c>（[x,y,z]）。</item>
/// <item><c>ball</c>: 球。<c>center</c>・<c>radius</c>。</item>
/// <item><c>plate</c>: XY 平面の多角形の板（刃・斧の頭・鎌）。<c>points</c>（[[x,y],…]）・<c>thickness</c>・<c>z</c>（板の中心、省けば 0）・
/// <c>bevel</c>（縁を研ぐ幅: 縁からこの距離で厚さいっぱいになる楔。省けば研がない板）。</item>
/// </list>
/// 材質（<see cref="Material"/>）は <see cref="WeaponDesign.Materials"/> の名前。<c>none</c> は前の部品を削る。
/// </summary>
public sealed record WeaponPart
{
    public required string Shape { get; init; }

    public required string Material { get; init; }

    public float[]? From { get; init; }

    public float[]? To { get; init; }

    public float? Radius { get; init; }

    public float? EndRadius { get; init; }

    public float? Hollow { get; init; }

    public float[]? Center { get; init; }

    public float[]? Size { get; init; }

    public float[][]? Points { get; init; }

    public float? Thickness { get; init; }

    public float? Z { get; init; }

    public float? Bevel { get; init; }
}

/// <summary>検査済みの部品: 点が中にあるか（<see cref="Contains"/>）と、囲む箱。</summary>
internal abstract record WeaponSolid(byte Material, Vector3 Min, Vector3 Max)
{
    /// <summary>点 <paramref name="p"/>（セルの中心）が部品の中か。<paramref name="half"/> はセルの半分（薄い板が 1 セルを下回らないための最低の厚さ）。</summary>
    public abstract bool Contains(Vector3 p, float half);

    public static WeaponSolid From(WeaponPart? part, int index)
    {
        var at = $"parts[{index}]";
        if (part is null)
        {
            throw new InvalidDataException($"{at}: 空の部品です。");
        }

        if (!WeaponDesign.Materials.TryGetValue(part.Material ?? "", out var material))
        {
            throw new InvalidDataException($"{at}.material: '{part.Material}' は知らない材質です（{string.Join("・", WeaponDesign.Materials.Keys)}）。");
        }

        return part.Shape switch
        {
            "rod" => RodFrom(part, material, at),
            "box" => BoxFrom(part, material, at),
            "ball" => BallFrom(part, material, at),
            "plate" => PlateFrom(part, material, at),
            _ => throw new InvalidDataException($"{at}.shape: '{part.Shape}' は知らない形です（rod・box・ball・plate）。"),
        };
    }

    private static Rod RodFrom(WeaponPart part, byte material, string at)
    {
        Only(part, at, "from", "to", "radius", "endRadius", "hollow");
        var (a, b) = (Point(part.From, $"{at}.from"), Point(part.To, $"{at}.to"));
        var r0 = Length(part.Radius, $"{at}.radius", 0.002f, 0.3f);
        var r1 = part.EndRadius is null ? r0 : Length(part.EndRadius, $"{at}.endRadius", 0f, 0.3f);
        var wall = part.Hollow is null ? (float?)null : Length(part.Hollow, $"{at}.hollow", 0.002f, 0.3f);
        if (Vector3.Distance(a, b) < 1e-3f)
        {
            throw new InvalidDataException($"{at}: from と to が同じ点です。");
        }

        // 囲む箱は丸い端面の実際の広がり（芯に直角の向きだけ）: 軸に沿う棒が半径のぶん長くならないように。
        var axis = Vector3.Normalize(b - a);
        var across = new Vector3(Across(axis.X), Across(axis.Y), Across(axis.Z));
        return new Rod(material, a, b, r0, r1, wall, Vector3.Min(a - (r0 * across), b - (r1 * across)), Vector3.Max(a + (r0 * across), b + (r1 * across)));

        static float Across(float along) => MathF.Sqrt(MathF.Max(0f, 1f - (along * along)));
    }

    private static Box BoxFrom(WeaponPart part, byte material, string at)
    {
        Only(part, at, "center", "size");
        var center = Point(part.Center, $"{at}.center");
        var size = Point(part.Size, $"{at}.size");
        return size.X > 0f && size.Y > 0f && size.Z > 0f
            ? new Box(material, center, 0.5f * size, center - (0.5f * size), center + (0.5f * size))
            : throw new InvalidDataException($"{at}.size: 正の大きさにしてください。");
    }

    private static Ball BallFrom(WeaponPart part, byte material, string at)
    {
        Only(part, at, "center", "radius");
        var center = Point(part.Center, $"{at}.center");
        var radius = Length(part.Radius, $"{at}.radius", 0.002f, 0.3f);
        return new Ball(material, center, radius, center - new Vector3(radius), center + new Vector3(radius));
    }

    private static Plate PlateFrom(WeaponPart part, byte material, string at)
    {
        Only(part, at, "points", "thickness", "z", "bevel");
        if (part.Points is not { Length: >= 3 and <= 64 })
        {
            throw new InvalidDataException($"{at}.points: 3〜64 個の点 [x, y] にしてください。");
        }

        var points = part.Points.Select((p, i) => p is { Length: 2 } && Fits(p[0]) && Fits(p[1]) ? new Vector2(p[0], p[1])
            : throw new InvalidDataException($"{at}.points[{i}]: ±{WeaponDesign.MaxCoordinate} m の中の [x, y] にしてください。")).ToArray();
        var thickness = Length(part.Thickness, $"{at}.thickness", WeaponDesign.MinBladeThickness, 0.3f);
        var z = part.Z ?? 0f;
        if (!Fits(z))
        {
            throw new InvalidDataException($"{at}.z: ±{WeaponDesign.MaxCoordinate} m の中にしてください。");
        }

        var edge = part.Bevel is null ? null : WeaponDesign.CheckEdge(new WeaponEdge(thickness, Length(part.Bevel, $"{at}.bevel", 0.001f, 0.1f)), at);
        return new Plate(material, points, thickness, z, edge,
            new Vector3(points.Min(p => p.X), points.Min(p => p.Y), z - (0.5f * thickness)),
            new Vector3(points.Max(p => p.X), points.Max(p => p.Y), z + (0.5f * thickness)));
    }

    /// <summary>その形で使わない欄が書いてあれば断る（書いたのに効かない値を黙って捨てない）。</summary>
    private static void Only(WeaponPart part, string at, params string[] used)
    {
        var present = new (string Name, bool Present)[]
        {
            ("from", part.From is not null), ("to", part.To is not null), ("radius", part.Radius is not null), ("endRadius", part.EndRadius is not null),
            ("hollow", part.Hollow is not null), ("center", part.Center is not null), ("size", part.Size is not null), ("points", part.Points is not null),
            ("thickness", part.Thickness is not null), ("z", part.Z is not null), ("bevel", part.Bevel is not null),
        };
        if (present.FirstOrDefault(p => p.Present && !used.Contains(p.Name)).Name is { } extra)
        {
            throw new InvalidDataException($"{at}.{extra}: {part.Shape} では使いません（{string.Join("・", used)}）。");
        }
    }

    private static bool Fits(float v) => float.IsFinite(v) && MathF.Abs(v) <= WeaponDesign.MaxCoordinate;

    private static Vector3 Point(float[]? p, string field) => p is { Length: 3 } && p.All(Fits) ? new Vector3(p[0], p[1], p[2])
        : throw new InvalidDataException($"{field}: ±{WeaponDesign.MaxCoordinate} m の中の [x, y, z] にしてください。");

    private static float Length(float? v, string field, float min, float max) => v is { } value && float.IsFinite(value) && value >= min && value <= max ? value
        : throw new InvalidDataException($"{field}: {min}〜{max} m にしてください。");

    internal sealed record Rod(byte Material, Vector3 A, Vector3 B, float R0, float R1, float? Wall, Vector3 Min, Vector3 Max) : WeaponSolid(Material, Min, Max)
    {
        public override bool Contains(Vector3 p, float half)
        {
            var axis = B - A;
            var t = Vector3.Dot(p - A, axis) / axis.LengthSquared();
            if (t is < 0f or > 1f)
            {
                return false;
            }

            var radius = R0 + ((R1 - R0) * t);
            var r = Vector3.Distance(p, A + (axis * t));
            return r <= radius && (Wall is not { } wall || r >= radius - wall);
        }
    }

    internal sealed record Box(byte Material, Vector3 Center, Vector3 Half, Vector3 Min, Vector3 Max) : WeaponSolid(Material, Min, Max)
    {
        public override bool Contains(Vector3 p, float half)
        {
            var d = Vector3.Abs(p - Center);
            return d.X <= Half.X && d.Y <= Half.Y && d.Z <= Half.Z;
        }
    }

    internal sealed record Ball(byte Material, Vector3 Center, float Radius, Vector3 Min, Vector3 Max) : WeaponSolid(Material, Min, Max)
    {
        public override bool Contains(Vector3 p, float half) => Vector3.Distance(p, Center) <= Radius;
    }

    internal sealed record Plate(byte Material, Vector2[] Points, float Thickness, float Z, WeaponEdge? Edge, Vector3 Min, Vector3 Max) : WeaponSolid(Material, Min, Max)
    {
        public override bool Contains(Vector3 p, float half)
        {
            var q = new Vector2(p.X, p.Y);
            var inside = false;
            var nearest = float.PositiveInfinity;
            for (int i = 0, j = Points.Length - 1; i < Points.Length; j = i++)
            {
                var (a, b) = (Points[i], Points[j]);
                if ((a.Y > q.Y) != (b.Y > q.Y) && q.X < ((b.X - a.X) * (q.Y - a.Y) / (b.Y - a.Y)) + a.X)
                {
                    inside = !inside;
                }

                var ab = b - a;
                var t = ab.LengthSquared() > 0f ? Math.Clamp(Vector2.Dot(q - a, ab) / ab.LengthSquared(), 0f, 1f) : 0f;
                nearest = MathF.Min(nearest, Vector2.Distance(q, a + (ab * t)));
            }

            if (!inside)
            {
                return false;
            }

            // 研いだ縁は楔: 縁から bevel の所で厚さいっぱい。セルより薄い所は 1 セル（刃のセルが触れる割合は EdgeSection が楔から出す）。
            var thickness = Edge is { } edge ? Thickness * MathF.Min(1f, nearest / edge.Bevel) : Thickness;
            return MathF.Abs(p.Z - Z) <= MathF.Max(0.5f * thickness, half * 0.999f);
        }
    }
}
