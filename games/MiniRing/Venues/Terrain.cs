using System.Numerics;

namespace MiniRing.Venues;

/// <summary>
/// 足の下の当たりの面（docs/plans/STAGES_PLAN.md 段 S1、CLAUDE.md §1.5「一つの現象には一つのモデル」）: 床に落ちた衝撃の床の高さと材質
/// （<c>BoxingGame.DetectCanvasImpacts</c>）・飛び散った破片の止まる高さ・選手を生む高さ・ボットの地形の読み（<see cref="Danger"/>）が、
/// どれもここから同じ面を引く。面は、部屋とリングがあればその床（<see cref="LivingRoom.GroundAt"/>: キャンバス・台座・天板・床）と、
/// 会場の当たりを持つ部品の上面（回した箱。<see cref="VenuePiece.SurfaceMaterial"/> の材質）。
/// <para>
/// 物理の当たりは物理のワールドの静的な箱（同じ部品）で、ここはその上面を読むだけ（形は同じ値から作るので一致する）。不変で、試合の計算から読むだけ。
/// </para>
/// </summary>
public sealed class Terrain
{
    /// <summary>上面を見る部品 1 つ（物理の空間）。</summary>
    private readonly record struct Top(Vector3 Center, Vector3 Half, Quaternion Inverse, float Y, SurfaceMaterial Material);

    /// <summary>
    /// 壊れる面（会場の壁・床の板: 削れてつながりの切れた塊は離れて落ちる、<c>BoxingGame.Site.cs</c>）の源。数は試合の間変わらず、i 番目が今は面を持たなければ
    /// （削り切れた・離れた）false。面は物理の当たりの箱（その板の今の剛体と当たりの箱）の上面で、静的な部品と同じ読み方（§1.5: 足の下の面は 1 つのモデル）。
    /// </summary>
    public interface ISurfaceSource
    {
        /// <summary>面の数。</summary>
        public int Count { get; }

        /// <summary>i 番目の面の今の箱（物理の空間の中心・半分の大きさ・向きの逆・上面の高さ・材質）。面が無ければ false。</summary>
        public bool TryGet(int i, out (Vector3 Center, Vector3 Half, Quaternion Inverse, float Y, SurfaceMaterial Material) box);
    }

    /// <summary>壊れる面の源（<see cref="ISurfaceSource"/>）。無ければ静的な部品だけ。ラウンドの世界を作ったあとに据える。</summary>
    public ISurfaceSource? Breakable { get; set; }

    private readonly Top[] _tops;
    private readonly RingLayout? _ring;
    private readonly float _canvas;

    /// <summary>リングの面の中心（会場の部品の位置の基準）。</summary>
    public Vector3 Origin { get; }

    /// <summary>部屋とリングの床を持つか（偽なら部品だけ: 部品の外は何も無い）。</summary>
    public bool HasRing => _ring is not null;

    /// <summary>いちばん低い面の高さ [m]（何も無い所へ落ちた破片を止める高さ）。</summary>
    public float LowestY { get; }

    /// <summary>場の外の高さ [m]（物理の空間。<see cref="Venue.OutBelow"/>: 腰がここより下で止まったらラウンドが終わる）。決まりが無ければ null。</summary>
    public float? OutLevel { get; }

    private Terrain(Top[] tops, RingLayout? ring, Vector3 origin, float? outLevel)
    {
        _tops = tops;
        OutLevel = outLevel;
        _ring = ring;
        _canvas = origin.Y;
        Origin = origin;
        LowestY = ring is not null ? 0f : tops.Length == 0 ? origin.Y : tops.Min(t => t.Y);
    }

    /// <summary>
    /// 会場 <paramref name="venue"/>（null は部品の無い今までの部屋とリング）の面を作る。<paramref name="origin"/> はリングの面の中心（物理の空間）。
    /// </summary>
    public static Terrain For(Venue? venue, RingLayout layout, Vector3 origin)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var tops = (venue?.Pieces ?? []).Where(p => p.Solid).Select(p =>
        {
            var center = origin + p.CenterVector;
            return new Top(center, p.HalfVector, Quaternion.Conjugate(p.Orientation), center.Y + p.HalfVector.Y, p.SurfaceMaterial);
        }).ToArray();
        return new Terrain(tops, venue?.Ring == false ? null : layout, origin, venue?.OutBelow is { } below ? origin.Y + below : null);
    }

    /// <summary>
    /// 点 <paramref name="p"/> の真下（<paramref name="p"/>.Y ＋ <paramref name="above"/> より下）でいちばん高い面の高さと材質。何も無ければ高さ −∞（材質はキャンバス）。
    /// リングの会場の部屋とリングの床は高さに依らず真下の床（台座・天板の下へ潜った点は考えない: 今までの <see cref="LivingRoom.GroundAt"/> と同じ）。
    /// </summary>
    public (float Y, SurfaceMaterial Material) Below(Vector3 p, float above = 0f)
    {
        var (y, material) = _ring is { } ring ? RoomFloor(p, ring) : (float.NegativeInfinity, SurfaceMaterials.Canvas);
        var limit = p.Y + above;
        foreach (var top in _tops)
        {
            if (top.Y > y && top.Y <= limit && Covers(top, p, 0f))
            {
                (y, material) = (top.Y, top.Material);
            }
        }

        // 壊れる面は、点の高さ（＋ 段差まで）より下だけ見る: 壁の上面を、その脇を落ちる破片の「床」と読まない。
        var breakableLimit = MathF.Min(limit, p.Y + StepDrop);
        if (Breakable is { } source)
        {
            for (var i = 0; i < source.Count; i++)
            {
                if (source.TryGet(i, out var b) && b.Y > y && b.Y <= breakableLimit && Covers(new Top(b.Center, b.Half, b.Inverse, b.Y, b.Material), p, 0f))
                {
                    (y, material) = (b.Y, b.Material);
                }
            }
        }

        return (y, material);
    }

    /// <summary>破片が止まる高さ: 真下の面（高さに依らず、いちばん高い面。無ければ <see cref="LowestY"/>）。リングの会場で部品が無ければ <see cref="LivingRoom.GroundAt"/> と同じ値。</summary>
    public float GroundAt(Vector3 p)
    {
        var y = Below(p, float.PositiveInfinity).Y;
        return float.IsNegativeInfinity(y) ? LowestY : y;
    }

    /// <summary>
    /// 選手を生む高さ: 点 <paramref name="feet"/>（水平の位置）から <see cref="VenueBuilder.SpawnFootprintRadius"/> 以内に水平の断面が掛かる部品のうち、上面がいちばん高いものの上面。
    /// 部品が無ければ <paramref name="floor"/>（リングの面、リングの無い会場では始めの立ち位置の高さ）。生成の位置を決めるだけ（CLAUDE.md §1.1）。
    /// </summary>
    public float SpawnHeight(Vector3 feet, float floor)
    {
        var height = floor;
        foreach (var top in _tops)
        {
            if (Covers(top, feet, VenueBuilder.SpawnFootprintRadius))
            {
                height = MathF.Max(height, top.Y);
            }
        }

        return height;
    }

    // ── 地形の読み（docs/plans/STAGES_PLAN.md §1.2）: 足の下の支えと、落ちた先の危なさを、場合分けしない連続の値で ──

    /// <summary>
    /// 落ちた先の危なさの尺度 [m]: 体が受け持つ割合 × 落差 がこれくらいで、危なさが 1 − e⁻¹ ≈ 0.63。キャンバスで 2 m（立った高さから倒れる 1 m の 2 倍）、
    /// 木の足場で 1.3 m の落差、コンクリートで 0.6 m。落ちた衝撃が体を壊し始める大きさ（腰の高さから倒れる 1 回が 0.3 程度）の目安。
    /// </summary>
    public const float DangerScale = 0.6f;

    /// <summary>何も無い所（真下に面が無い）の落差 [m]: 落ちた先が見えないので、十分に高いとみなす。</summary>
    public const float VoidDrop = 50f;

    /// <summary>立っている面から、この高さ [m] より低い面までが「落ちる」（これより小さい段差は踏み越える: 足を上げられる高さの目安）。</summary>
    public const float StepDrop = 0.25f;

    /// <summary>
    /// 点 <paramref name="p"/>（水平の位置）で足を踏み外したときに体が傷む見込み（0..1）: 立っている高さ <paramref name="standY"/> から真下の面までの落差のうち
    /// 段差（<see cref="StepDrop"/>）を越える分 × その面の材質で体が受け持つ割合（<see cref="SurfaceMaterials.BodyShare"/>）を、<see cref="DangerScale"/> で 1 − e^(−x) に。
    /// 支えのある所は 0、ネットの上の小さな落差は小さく、地上までの落差は 1 に近い。
    /// </summary>
    public float Harm(Vector3 p, float standY) => HarmOf(Below(p with { Y = standY }, StepDrop), standY);

    private static float HarmOf((float Y, SurfaceMaterial Material) below, float standY)
    {
        var drop = float.IsNegativeInfinity(below.Y) ? VoidDrop : standY - below.Y;
        var expected = MathF.Max(0f, drop - StepDrop) * SurfaceMaterials.BodyShare(below.Material);
        return 1f - MathF.Exp(-expected / DangerScale);
    }

    /// <summary>
    /// 点 <paramref name="p"/> で足を踏み外したときの危なさ（0..1）: 体が傷む見込み（<see cref="Harm"/>）と、落ちた先が場の外（<see cref="OutLevel"/> より下）で
    /// ラウンドを失う見込みの、どちらか（独立とみなして 1 − (1 − 傷む)(1 − 場の外)）。場の外の見込みは、落ちた先の面が場の外の高さより下にある深さを
    /// 段差（<see cref="StepDrop"/>）で 1 − e^(−x) に（場の外の決まりが無ければ 0）。ネットは体を傷めないが、落ちれば負ける（段 S1 の venuebout: ネットの側の縁からよく落ちた）。
    /// </summary>
    public float Danger(Vector3 p, float standY)
    {
        var below = Below(p with { Y = standY }, StepDrop);
        var harm = HarmOf(below, standY);
        var leave = OutLevel is { } outY ? 1f - MathF.Exp(-MathF.Max(0f, outY - below.Y) / StepDrop) : 0f; // 面が無ければ −∞ で 1
        return 1f - ((1f - harm) * (1f - leave));
    }

    /// <summary>足の周りの円の、中心・内側・外側で見る点の数（内側・外側とも 8 方向）。</summary>
    private const int Ring = 8;

    /// <summary>足の周りの内側の円の半径 [m]（構えの足の幅の半分 ≈ 足の踏み場）と、外側の円の半径 [m]（一歩で踏み出す長さ）。</summary>
    private const float InnerRadius = 0.25f;

    private const float OuterRadius = 0.6f;

    /// <summary>
    /// 立ち位置 <paramref name="p"/> の危なさ（0..1）: 足の下（中心）・踏み場（内側の円）・一歩の先（外側の円）の <see cref="Danger"/> の重み付きの平均
    /// （重みは中心 1・内側 0.6・外側 0.3、各円は 8 方向）。端に近づくほど、足場が狭いほど、落ちた先が危ないほど連続に大きくなる。
    /// </summary>
    public float Cost(Vector3 p, float standY)
    {
        var sum = Danger(p, standY);
        var weights = 1f;
        for (var k = 0; k < Ring; k++)
        {
            var a = k * (2f * MathF.PI / Ring);
            var d = new Vector3(MathF.Cos(a), 0f, MathF.Sin(a));
            sum += (0.6f * Danger(p + (d * InnerRadius), standY)) + (0.3f * Danger(p + (d * OuterRadius), standY));
            weights += (0.6f + 0.3f);
        }

        return sum / weights;
    }

    /// <summary>
    /// 立ち位置の危なさ <see cref="Cost"/> の水平の勾配 [1/m]（中心差分、幅 <paramref name="h"/>）。危なさの増える向きを指す。
    /// </summary>
    public Vector3 CostGradient(Vector3 p, float standY, float h = 0.15f)
    {
        var dx = Cost(p + new Vector3(h, 0f, 0f), standY) - Cost(p - new Vector3(h, 0f, 0f), standY);
        var dz = Cost(p + new Vector3(0f, 0f, h), standY) - Cost(p - new Vector3(0f, 0f, h), standY);
        return new Vector3(dx, 0f, dz) / (2f * h);
    }

    /// <summary>
    /// 立っている面の高さ: 点 <paramref name="p"/>（胴の水平の位置）から足の届く <see cref="VenueBuilder.SpawnFootprintRadius"/> 以内に掛かる面のうち、
    /// <see cref="StepDrop"/> 上までで一番高い面（生む高さと同じ足の広がり）。胴の真下だけで見ると、縁から胴が乗り出した瞬間に下の階を「立っている面」と読み、
    /// 縁の危なさが消えた（段 S1 の venuebout: 縁を越えかけた体が危なさ 0 と読んで外へ歩いた）。無ければ <paramref name="p"/>.Y − 1 m（宙にいる）。
    /// </summary>
    public float StandHeight(Vector3 p)
    {
        var y = Below(p, StepDrop).Y;
        foreach (var top in _tops)
        {
            if (top.Y <= p.Y + StepDrop && top.Y > y && Covers(top, p, VenueBuilder.SpawnFootprintRadius))
            {
                y = top.Y;
            }
        }

        if (Breakable is { } source)
        {
            for (var i = 0; i < source.Count; i++)
            {
                if (source.TryGet(i, out var b) && b.Y <= p.Y + StepDrop && b.Y > y
                    && Covers(new Top(b.Center, b.Half, b.Inverse, b.Y, b.Material), p, VenueBuilder.SpawnFootprintRadius))
                {
                    y = b.Y;
                }
            }
        }

        return float.IsNegativeInfinity(y) ? p.Y - 1f : y;
    }

    private static bool Covers(in Top top, Vector3 p, float radius)
    {
        var local = Vector3.Transform(new Vector3(p.X - top.Center.X, 0f, p.Z - top.Center.Z), top.Inverse);
        if (radius <= 0f)
        {
            return MathF.Abs(local.X) <= top.Half.X && MathF.Abs(local.Z) <= top.Half.Z;
        }

        var nearest = new Vector2(Math.Clamp(local.X, -top.Half.X, top.Half.X), Math.Clamp(local.Z, -top.Half.Z, top.Half.Z));
        return Vector2.Distance(nearest, new Vector2(local.X, local.Z)) <= radius;
    }

    /// <summary>部屋とリングの床（<see cref="LivingRoom.GroundAt"/>）と、その材質（キャンバスの上はキャンバス、外は木: 台座・天板・部屋の床）。</summary>
    private (float Y, SurfaceMaterial Material) RoomFloor(Vector3 p, RingLayout ring)
    {
        var y = LivingRoom.GroundAt(p, ring, _canvas);
        return (y, y == _canvas ? SurfaceMaterials.Canvas : SurfaceMaterials.Wood);
    }
}
