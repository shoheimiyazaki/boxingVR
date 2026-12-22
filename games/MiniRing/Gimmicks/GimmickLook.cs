using System.Numerics;

namespace MiniRing.Gimmicks;

/// <summary>
/// ギミックの見た目（<c>look.json</c>）。描画だけで、試合にも記録にも入らない。形・灯りは、様子（<see cref="GimmickView"/>）の部品の名前に付ける: 位置は部品の広がりの割合
/// <c>At</c>（−1〜1）＋ 部品の座標のずれ <c>Offset</c> [m]。部品が見えていない間は描かない。何も書かなければ、ボクセルの物としてだけ描かれる。
/// </summary>
public sealed record GimmickLook
{
    /// <summary>会場の見せ方の動く物（<see cref="Venues.VenueStaging.Movers"/>、置いた物の名前で引く）を付ける部品。そこに見た目があれば、<c>Always</c> でない形は描かない。</summary>
    public string? Mover { get; init; }

    /// <summary>カメラと選手の間に入って隠しうる部品（カメラが避ける）。</summary>
    public string? Occludes { get; init; }

    /// <summary>横のカメラの枠への入れ方。書かなければ、カメラは追わない。</summary>
    public LookFrame? Frame { get; init; }

    public IReadOnlyList<LookBox> Boxes { get; init; } = [];

    public IReadOnlyList<LookRod> Rods { get; init; } = [];

    public IReadOnlyList<LookCars> Cars { get; init; } = [];

    public IReadOnlyList<LookLight> Lights { get; init; } = [];

    /// <summary>この見た目が使う部品の名前。</summary>
    internal IEnumerable<string> PartNames => new[] { Mover, Occludes, Frame?.On }.OfType<string>()
        .Concat(Boxes.Select(b => b.On)).Concat(Rods.SelectMany(r => new[] { r.From, r.To })).Concat(Cars.Select(c => c.On)).Concat(Lights.Select(l => l.On));

    internal static GimmickLook FromJson(string? json, string id)
    {
        if (json is null)
        {
            return new GimmickLook();
        }

        var where = $"ギミック {id} の見た目";
        var look = GimmickValues.Read<GimmickLook>(GimmickValues.ParseObject(json, where), where);
        var triples = look.Boxes.SelectMany(b => new[] { b.At, b.Offset, b.Fill, b.Half, b.Color, b.Lit })
            .Concat(look.Rods.Select(r => r.Color)).Concat(look.Lights.SelectMany(l => new[] { l.At, l.Offset, l.Color, l.Direction })).OfType<float[]>();
        if (!triples.All(t => t.Length == 3 && t.All(float.IsFinite)))
        {
            throw new ArgumentException($"{where}: 位置・大きさ・色は有限の数 3 つです。");
        }

        return look;
    }

    internal static Vector3 V(float[]? v) => v is null ? Vector3.Zero : new Vector3(v[0], v[1], v[2]);
}

/// <summary>箱: 半分の大きさ = 部品の半分の大きさ × <paramref name="Fill"/> ＋ <paramref name="Half"/>。<paramref name="Signal"/> の信号が点いている間は色 <paramref name="Lit"/> で光る。
/// <paramref name="Always"/> なら、会場の見せ方の動く物に置き換わっても描く。</summary>
public sealed record LookBox(string On, float[] Color, float[]? At = null, float[]? Offset = null, float[]? Fill = null, float[]? Half = null, string? Signal = null, float[]? Lit = null, bool Always = false);

/// <summary>2 つの部品の中心を結ぶ棒（ワイヤー・クレーンの腕）。太さ <paramref name="Thick"/> [m]。<paramref name="Trim"/> なら行き先の部品の半分の大きさ（X）だけ手前で止め、
/// <paramref name="Lift"/> [m] だけ行き先の中心の上を通し、<paramref name="Level"/> なら水平に渡す（元の部品の高さを使わない）。</summary>
public sealed record LookRod(string From, string To, float Thick, float[] Color, bool Trim = false, float Lift = 0f, bool Level = false, bool Always = false);

/// <summary>車両のモデルを、部品の長さ（X）いっぱいに並べる。前と後ろが <paramref name="End"/>、間が <paramref name="Middle"/>。高さは部品に合わせる。</summary>
public sealed record LookCars(string On, string End, string Middle);

/// <summary>灯り。<paramref name="Signal"/> を書けばその信号が点いている間だけ。<paramref name="Every"/> [m] を書けば、部品の長さ（X）に沿ってこの間隔で並べる（2 つ以上）。</summary>
public sealed record LookLight(string On, float[] Color, float Intensity, float Range, float[]? At = null, float[]? Offset = null, string? Signal = null, float[]? Direction = null,
    float Inner = 0.9f, float Outer = 0.7f, float Radius = 0f, float Scatter = 1f, float? Every = null);

/// <summary>横のカメラの枠への入れ方。</summary>
/// <param name="On">枠に入れる部品。</param>
/// <param name="Always">いつも、2 人にいちばん近い縁を入れる（どこへ運ばれるかを見せる）。偽なら、前触れの間と危ない動きの間だけ、近くにあれば中心を入れる。</param>
/// <param name="Headroom">中心の上に残す余り [m]。</param>
public sealed record LookFrame(string On, bool Always = false, float Headroom = 0f);
