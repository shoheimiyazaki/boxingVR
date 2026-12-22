using System.Numerics;
using System.Text.Json.Serialization;
using MiniRing.Voxels;

namespace MiniRing.Venues;

/// <summary>
/// 崩れ（解体現場、docs/plans/STAGES_PLAN.md §11）: 支えに付いた重い物（天井の床版の欠片・鋼の梁・背の高い壁）が、種から引いた順と時刻に、前触れの後で支えを離れる。
/// 会場のファイルの値だけで決まり、コードに会場や物の種類での分岐は無い。離れた後は重力と物理だけで落ち（倒れ）、体へは武器・鉄球と同じボクセルの当たり
/// （運動量と応力、材質の強さ）で効く。質量は見える大きさ × 材質の密度。
/// <para>
/// <b>前触れ</b>: 支えの点が <see cref="Warn"/> の間に少しずつ下がり・傾く（<see cref="VenueLoad.Sag"/>・<see cref="VenueLoad.Lean"/>）。粉と小石がこぼれる（見た目と音）。
/// 前触れの長さも種から引くので、いつ離れるかは分からない。見えた物から離れれば避けられる。
/// </para>
/// </summary>
/// <param name="Loads">支えに付いた物。どれも 1 ラウンドに 1 度だけ離れる。並びの順で置く（試合の再現がこの順に依る）。</param>
/// <param name="FirstAt">1 つ目の前触れの時刻の真ん中 [s]（ラウンドの始めから）。</param>
/// <param name="Interval">前触れの間隔の真ん中 [s]。</param>
/// <param name="Jitter">前触れの時刻のずれの幅 [s]（± これ。種から引く）。</param>
/// <param name="Warn">前触れの長さ [s] の範囲（最小・最大。種から引く）。</param>
public sealed record VenueCollapse(IReadOnlyList<VenueLoad> Loads, float FirstAt, float Interval, float Jitter, float[] Warn)
{
    /// <summary>1 つの会場に置ける物の上限（崩れた物どうしの接触が毎歩の時間に効く）。</summary>
    public const int MaxLoads = 24;

    /// <summary>種 <paramref name="seed"/> のラウンドの筋書き: 離れる順に、物の番号・前触れの始まる時刻 [s]・前触れの長さ [s]。種だけで決まる。</summary>
    public IReadOnlyList<CollapseCue> Plan(int seed)
    {
        // 並べ替え（Fisher–Yates）: 乱数は種と番号だけから引く。
        var order = Enumerable.Range(0, Loads.Count).ToArray();
        for (var i = order.Length - 1; i > 0; i--)
        {
            var j = (int)(SeededUnit.At(seed, 1000 + i) * (i + 1));
            (order[i], order[j]) = (order[j], order[i]);
        }

        return [.. order.Select((load, k) => new CollapseCue(load,
            FirstAt + (k * Interval) + (Jitter * ((2f * SeededUnit.At(seed, 2000 + k)) - 1f)),
            Warn[0] + ((Warn[1] - Warn[0]) * SeededUnit.At(seed, 3000 + k))))];
    }

    internal void Validate(string venue)
    {
        if (Loads is null || Loads.Count is 0 or > MaxLoads)
        {
            throw new ArgumentException($"会場 {venue} の崩れる物は 1〜{MaxLoads} 個です。");
        }

        if (!float.IsFinite(FirstAt) || !float.IsFinite(Interval) || !float.IsFinite(Jitter) || Jitter < 0f || FirstAt < Jitter || Interval < 2f * Jitter)
        {
            throw new ArgumentException($"会場 {venue} の崩れ: Jitter は 0 以上、FirstAt は Jitter 以上、Interval は Jitter の 2 倍以上です（時刻が負にならず、順が入れ替わらない）。");
        }

        if (Warn is not { Length: 2 } || !Warn.All(float.IsFinite) || Warn[0] < 0.1f || Warn[1] < Warn[0] || Warn[1] > 30f)
        {
            throw new ArgumentException($"会場 {venue} の崩れ: Warn は [最小, 最大] で、0.1〜30 s です。");
        }

        foreach (var load in Loads)
        {
            (load ?? throw new ArgumentException($"会場 {venue} に空の崩れる物があります。")).Validate(venue);
        }
    }

    /// <summary>配列の中身まで値で比べる。</summary>
    public bool Equals(VenueCollapse? other) =>
        other is not null && Loads.SequenceEqual(other.Loads) && FirstAt.Equals(other.FirstAt) && Interval.Equals(other.Interval) && Jitter.Equals(other.Jitter) && Warn.SequenceEqual(other.Warn);

    public override int GetHashCode() => HashCode.Combine(Loads.Count, FirstAt, Interval, Jitter);
}

/// <summary>崩れの筋書きの 1 つ: どの物（<see cref="VenueCollapse.Loads"/> の番号）の前触れが、いつ始まり、何秒続くか。</summary>
public readonly record struct CollapseCue(int Load, float At, float Warn);

/// <summary>支えに付いた、崩れて落ちる・倒れる物 1 つ（<see cref="VenueCollapse"/>）: 1 つの材質の板か棒。</summary>
/// <param name="Name">名前（試合には響かない）。</param>
/// <param name="Center">中心 [m]（X, Y, Z。リングの面の中心から）。</param>
/// <param name="Half">半分の大きさ [m]（回す前）。</param>
/// <param name="Material">材質: <c>concrete</c>・<c>brick</c>・<c>steel</c>。</param>
/// <param name="YawDegrees">Y 軸まわりの回転 [度]。</param>
/// <param name="Cell">ボクセルのセルの大きさ [m]。</param>
/// <param name="Sag">前触れの間に支えが下がる深さ [m]（曲がった鉄筋が伸びて垂れる分）。</param>
/// <param name="Lean">前触れの間に傾く角（物の座標の X 軸・Z 軸まわり [度]）。</param>
/// <param name="Hinge">支えの点（物の座標 [m]）。傾きはこの点のまわり。立てた壁なら倒れる側の足元の角。無ければ中心。</param>
public sealed record VenueLoad(string Name, float[] Center, float[] Half, string Material = "concrete", float YawDegrees = 0f, float Cell = 0.075f, float Sag = 0f, float[]? Lean = null, float[]? Hinge = null)
{
    [JsonIgnore]
    public Vector3 CenterVector => new(Center[0], Center[1], Center[2]);

    [JsonIgnore]
    public Vector3 HalfVector => new(Half[0], Half[1], Half[2]);

    [JsonIgnore]
    public Vector3 HingeVector => Hinge is null ? Vector3.Zero : new(Hinge[0], Hinge[1], Hinge[2]);

    [JsonIgnore]
    public Quaternion Orientation => Quaternion.CreateFromAxisAngle(Vector3.UnitY, YawDegrees * (MathF.PI / 180f));

    /// <summary>格子の材質（パレットの番号）。</summary>
    [JsonIgnore]
    public byte MaterialIndex => Material switch
    {
        "concrete" => BoxerAnatomy.Concrete,
        "brick" => BoxerAnatomy.Brick,
        "steel" => BoxerAnatomy.Iron,
        _ => throw new ArgumentException($"崩れる物の材質 {Material} はありません（concrete・brick・steel）。"),
    };

    /// <summary>
    /// 前触れが <paramref name="share"/>（0..1）まで進んだときの、支えの点の位置（リングの面の中心から）と物の向き: 支えは <see cref="Sag"/> × 割合だけ下がり、
    /// 物は支えの点のまわりに <see cref="Lean"/> × 割合だけ傾く。
    /// </summary>
    public (Vector3 Hinge, Quaternion Orientation) PoseAt(float share)
    {
        var hinge = CenterVector + Vector3.Transform(HingeVector, Orientation) - new Vector3(0f, Sag * share, 0f);
        var lean = Lean is null ? Vector3.Zero : new Vector3(Lean[0], 0f, Lean[1]) * (share * (MathF.PI / 180f));
        var angle = lean.Length();
        return (hinge, angle < 1e-6f ? Orientation : Quaternion.Normalize(Orientation * Quaternion.CreateFromAxisAngle(lean / angle, angle)));
    }

    internal void Validate(string venue)
    {
        string Where() => $"会場 {venue} の崩れる物 {Name}";
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 64 || Name.Any(char.IsControl))
        {
            throw new ArgumentException($"会場 {venue} の崩れる物の Name は 1〜64 文字の制御文字なしです。");
        }

        if (Center is not { Length: 3 } || !Center.All(float.IsFinite) || CenterVector.Length() > VenuePiece.MaxReach)
        {
            throw new ArgumentException($"{Where()}: Center は有限の数 3 つで、リングの面の中心から {VenuePiece.MaxReach} m 以内です。");
        }

        if (!float.IsFinite(Cell) || Cell is < 0.02f or > 0.2f || Half is not { Length: 3 } || !Half.All(h => float.IsFinite(h) && 2f * h >= Cell && h <= 5f))
        {
            throw new ArgumentException($"{Where()}: Cell は 0.02〜0.2 m、Half はセルの半分〜5 m の数 3 つです。");
        }

        var cells = (long)MathF.Ceiling(2f * Half[0] / Cell) * (long)MathF.Ceiling(2f * Half[1] / Cell) * (long)MathF.Ceiling(2f * Half[2] / Cell);
        if (cells > VenueWall.MaxCells)
        {
            throw new ArgumentException($"{Where()}: セルが {cells} 個です（{VenueWall.MaxCells} 個まで）。");
        }

        if (!float.IsFinite(YawDegrees) || MathF.Abs(YawDegrees) > 360f || !float.IsFinite(Sag) || Sag is < 0f or > 2f)
        {
            throw new ArgumentException($"{Where()}: YawDegrees は −360〜360、Sag は 0〜2 m です。");
        }

        if (Lean is not null && (Lean.Length != 2 || !Lean.All(d => float.IsFinite(d) && MathF.Abs(d) <= 45f)))
        {
            throw new ArgumentException($"{Where()}: Lean は X 軸・Z 軸まわりの角 2 つ（−45〜45 度）です。");
        }

        if (Hinge is not null && (Hinge.Length != 3 || !Hinge.All(h => float.IsFinite(h) && MathF.Abs(h) <= 10f)))
        {
            throw new ArgumentException($"{Where()}: Hinge は有限の数 3 つ（10 m 以内）です。");
        }

        if (Material is not ("concrete" or "brick" or "steel"))
        {
            throw new ArgumentException($"{Where()}: Material は concrete・brick・steel のどれかです（{Material}）。");
        }
    }

    /// <summary>配列の中身まで値で比べる。</summary>
    public bool Equals(VenueLoad? other)
    {
        static bool Same(float[]? a, float[]? b) => a is null ? b is null : b is not null && a.SequenceEqual(b);
        return other is not null && Name == other.Name && Center.SequenceEqual(other.Center) && Half.SequenceEqual(other.Half) && Material == other.Material
            && YawDegrees.Equals(other.YawDegrees) && Cell.Equals(other.Cell) && Sag.Equals(other.Sag) && Same(Lean, other.Lean) && Same(Hinge, other.Hinge);
    }

    public override int GetHashCode() => HashCode.Combine(Name, Material, YawDegrees, Sag);
}

/// <summary>
/// クレーンの旋回: 吊り点を、軸 <see cref="Center"/> のまわりに回す（振る向きも一緒に回る）。向かう角は種から引き、着いたら種から引いた長さだけ止まる。
/// 鉄球がどこを通るかが、ラウンドごと・時刻ごとに変わる。
/// </summary>
/// <param name="Center">旋回の軸（水平の X, Z [m]、リングの面の中心から）。</param>
/// <param name="Range">旋回の角の範囲 [度]（最小・最大。0 が会場のファイルの吊り点。上から見て反時計回りが正）。</param>
/// <param name="Speed">旋回の速さ [度/s]。</param>
/// <param name="Dwell">着いてから次に回り出すまでの長さ [s] の範囲（最小・最大）。</param>
public sealed record VenueSlew(float[] Center, float[] Range, float Speed, float[] Dwell)
{
    /// <summary>種 <paramref name="seed"/> の試合で、<paramref name="k"/> 番目に向かう角 [度] と、着いてから止まる長さ [s]。</summary>
    public (float Degrees, float Dwell) Target(int seed, int k) =>
        (Range[0] + ((Range[1] - Range[0]) * SeededUnit.At(seed, 4000 + (2 * k))), Dwell[0] + ((Dwell[1] - Dwell[0]) * SeededUnit.At(seed, 4001 + (2 * k))));

    internal bool IsValid()
    {
        static bool Pair(float[] v, float min, float max) => v is { Length: 2 } && v.All(x => float.IsFinite(x) && x >= min && x <= max);
        return Pair(Center, -VenuePiece.MaxReach, VenuePiece.MaxReach) && Pair(Range, -180f, 180f) && Range[1] >= Range[0]
            && float.IsFinite(Speed) && Speed is > 0f and <= 45f && Pair(Dwell, 0f, 600f) && Dwell[1] >= Dwell[0];
    }

    /// <summary>配列の中身まで値で比べる。</summary>
    public bool Equals(VenueSlew? other) =>
        other is not null && Center.SequenceEqual(other.Center) && Range.SequenceEqual(other.Range) && Speed.Equals(other.Speed) && Dwell.SequenceEqual(other.Dwell);

    public override int GetHashCode() => HashCode.Combine(Center[0], Range[0], Speed);
}

/// <summary>種と番号だけから決まる [0, 1) の数（分割ミックス。時計・種なしの乱数を使わない、CLAUDE.md §1.6）。会場の仕掛けの時刻表・筋書きが使う。</summary>
public static class SeededUnit
{
    public static float At(int seed, int k)
    {
        unchecked
        {
            var z = ((ulong)(uint)seed * 0x9E3779B97F4A7C15UL) + ((ulong)(uint)k * 0xBF58476D1CE4E5B9UL) + 0x94D049BB133111EBUL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return (float)((z >> 40) / (double)(1UL << 24));
        }
    }
}
