using System.Numerics;
using System.Text.Json.Serialization;
using MiniRing.Gimmicks;
using MiniRing.Voxels;

namespace MiniRing.Venues;

/// <summary>
/// クレーンから吊った鉄球（解体現場、docs/plans/STAGES_PLAN.md 段 S1c・§10.2 の 2）。会場のファイルの値だけで決まり、コードに会場の名前での分岐は無い。
/// <para>
/// 球は鉄のボクセルの物（武器・拾える物と同じ材料のモデル）で、質量は見える大きさ × 鉄の密度（半径 0.35 m で約 1400 kg）。吊り点（クレーンのフック）とは
/// 長さ <see cref="Length"/> の伸びない吊り具（物理の玉継手）でつながり、重力で振り子として振れる（周期は 2π√(L/g) から出る。決めた時計ではない）。
/// クレーンの運転は、振りのエネルギーが振れ幅 <see cref="Amplitude"/> のエネルギーに届かない分を、モーターの力の上限 <see cref="Power"/> [W] までで足す
/// （<c>BoxingGame.Site.cs</c>）。当たった体・壁とは他の物と同じボクセルの当たり（運動量の受け渡しと、材料の強さで潰れる）。
/// </para>
/// </summary>
/// <param name="Name">名前（ファイルを読む人のため。試合には響かない）。</param>
/// <param name="Pivot">吊り点 [m]（X, Y, Z。リングの面の中心から）。</param>
/// <param name="Length">吊り点から球の中心までの長さ [m]。</param>
/// <param name="Radius">球の半径 [m]。</param>
/// <param name="Amplitude">クレーンが保つ振れ幅 [度]（鉛直からの角）。</param>
/// <param name="Direction">振る向き（水平の X, Z）。始めは吊り点からこの向きへ <see cref="Start"/> 度傾けて止めた所から放す。</param>
/// <param name="Start">始めの角 [度]（<see cref="Direction"/> の向きへ。負なら逆へ）。</param>
/// <param name="Power">クレーンのモーターが振りへ足せる仕事率の上限 [W]（0 なら運転しない: 振りは当たるたびに減っていく）。</param>
/// <param name="Cell">球のボクセルのセルの大きさ [m]。</param>
/// <param name="Slew">クレーンの旋回（<see cref="VenueSlew"/>）。無ければ吊り点は動かない。</param>
public sealed record VenueSwing(string Name, float[] Pivot, float Length, float Radius, float Amplitude, float[] Direction, float Start, float Power = 20000f, float Cell = 0.025f, VenueSlew? Slew = null) : IGimmickSpec
{
    /// <summary>1 つの会場に置ける鉄球の上限。</summary>
    public const int MaxSwings = 8;

    /// <summary>吊り点（リングの面の中心から）。</summary>
    [JsonIgnore]
    public Vector3 PivotVector => new(Pivot[0], Pivot[1], Pivot[2]);

    /// <summary>振る向き（水平、長さ 1）。</summary>
    [JsonIgnore]
    public Vector3 DirectionVector => Vector3.Normalize(new Vector3(Direction[0], 0f, Direction[1]));

    /// <summary>始めの球の中心（リングの面の中心から）: 吊り点から <see cref="Start"/> 度傾けた長さ <see cref="Length"/> の先。</summary>
    [JsonIgnore]
    public Vector3 StartCenter
    {
        get
        {
            var a = Start * (MathF.PI / 180f);
            return PivotVector + (DirectionVector * (Length * MathF.Sin(a))) - (Vector3.UnitY * (Length * MathF.Cos(a)));
        }
    }

    public void Validate(string venue)
    {
        string Where() => $"会場 {venue} の鉄球 {Name}";
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 64 || Name.Any(char.IsControl))
        {
            throw new ArgumentException($"会場 {venue} の鉄球の Name は 1〜64 文字の制御文字なしです。");
        }

        if (Pivot is not { Length: 3 } || !Pivot.All(float.IsFinite) || PivotVector.Length() > VenuePiece.MaxReach)
        {
            throw new ArgumentException($"{Where()}: Pivot は有限の数 3 つで、リングの面の中心から {VenuePiece.MaxReach} m 以内です。");
        }

        if (Direction is not { Length: 2 } || !Direction.All(float.IsFinite) || (Direction[0] * Direction[0]) + (Direction[1] * Direction[1]) < 1e-6f)
        {
            throw new ArgumentException($"{Where()}: Direction は 0 でない水平の向き（X, Z の数 2 つ）です。");
        }

        if (!float.IsFinite(Length) || Length is < 1f or > 40f || !float.IsFinite(Radius) || Radius is < 0.1f or > 1f || Radius >= Length)
        {
            throw new ArgumentException($"{Where()}: Length は 1〜40 m、Radius は 0.1〜1 m（Length より短い）です。");
        }

        if (!float.IsFinite(Amplitude) || Amplitude is < 0f or > 80f || !float.IsFinite(Start) || MathF.Abs(Start) > 80f)
        {
            throw new ArgumentException($"{Where()}: Amplitude は 0〜80 度、Start は −80〜80 度です。");
        }

        if (!float.IsFinite(Power) || Power is < 0f or > 1e6f)
        {
            throw new ArgumentException($"{Where()}: Power は 0〜1,000,000 W です。");
        }

        if (!float.IsFinite(Cell) || Cell is < 0.01f or > 0.1f || Radius / Cell > 24f)
        {
            throw new ArgumentException($"{Where()}: Cell は 0.01〜0.1 m で、半径はセル 24 個までです（球のセルの数を抑える）。");
        }

        if (Slew is not null && !Slew.IsValid())
        {
            throw new ArgumentException($"{Where()}: Slew は Center（X, Z）・Range（−180〜180 度の最小と最大）・Speed（0 より大きく 45 度/s まで）・Dwell（0〜600 s の最小と最大）です。");
        }
    }

    /// <summary>配列の中身まで値で比べる。</summary>
    public bool Equals(VenueSwing? other) =>
        other is not null && Name == other.Name && Pivot.SequenceEqual(other.Pivot) && Length.Equals(other.Length) && Radius.Equals(other.Radius)
        && Amplitude.Equals(other.Amplitude) && Direction.SequenceEqual(other.Direction) && Start.Equals(other.Start) && Power.Equals(other.Power) && Cell.Equals(other.Cell) && Equals(Slew, other.Slew);

    public override int GetHashCode() => HashCode.Combine(Name, Length, Radius, Amplitude);
}

/// <summary>
/// 壊せる壁（解体現場、段 S1c）: コンクリートかれんが（目地のモルタル入り）のボクセルの板。床に立てて置き、足元を動かない点へ切れない溶接で留める（近道: docs/DEBT.md「解体現場」）。
/// 鉄球・体・物の打撃で、他の物と同じボクセルの当たり（応力と材質の強さ）で削れ、つながりの切れた塊は落ちて床に残る（武器が折れるのと同じ道）。
/// </summary>
/// <param name="Name">名前（試合には響かない）。</param>
/// <param name="Center">板の中心 [m]（X, Y, Z。リングの面の中心から）。床に立てるなら Y は床の上面 ＋ 高さの半分。</param>
/// <param name="Half">板の半分の大きさ [m]（X = 長さ、Y = 高さ、Z = 厚さ。回す前）。</param>
/// <param name="YawDegrees">Y 軸まわりの回転 [度]（<see cref="VenuePiece.YawDegrees"/> と同じ向き）。</param>
/// <param name="Material">材質: <c>concrete</c> か <c>brick</c>。</param>
/// <param name="Cell">セルの大きさ [m]。</param>
/// <param name="Bond">足元の留め: <c>rigid</c>（既定。動かない点へ切れない溶接: 近道、docs/DEBT.md「解体現場」）か <c>mortar</c>（目地のモルタルの引張の強さ × 支えに載っている面積の力で切れる。
/// 切れた板は支えを離れて落ちる。床の板はこちら）。</param>
public sealed record VenueWall(string Name, float[] Center, float[] Half, float YawDegrees = 0f, string Material = "concrete", float Cell = 0.05f, string Bond = "rigid") : IGimmickSpec
{
    /// <summary>1 つの会場に置ける壁の上限。</summary>
    public const int MaxWalls = 32;

    /// <summary>壁 1 枚のセルの数の上限（当たりの計算の重さを抑える。docs/PERFORMANCE.md）。</summary>
    public const int MaxCells = 20000;

    /// <summary>1 つの会場の壁のセルの合計の上限（壁 1 枚の上限の 3 倍: 解体現場の 2 枚で約 1 万。崩れた塊どうしの接触が毎歩の時間に効く、docs/PERFORMANCE.md §15）。</summary>
    public const int MaxVenueCells = 3 * MaxCells;

    /// <summary>板の中心（リングの面の中心から）。</summary>
    [JsonIgnore]
    public Vector3 CenterVector => new(Center[0], Center[1], Center[2]);

    /// <summary>板の半分の大きさ。</summary>
    [JsonIgnore]
    public Vector3 HalfVector => new(Half[0], Half[1], Half[2]);

    /// <summary>板の向き（Y 軸まわり）。</summary>
    [JsonIgnore]
    public Quaternion Orientation => Quaternion.CreateFromAxisAngle(Vector3.UnitY, YawDegrees * (MathF.PI / 180f));

    /// <summary>格子の材質（パレットの番号）。</summary>
    [JsonIgnore]
    public byte MaterialIndex => Material switch
    {
        "concrete" => BoxerAnatomy.Concrete,
        "brick" => BoxerAnatomy.Brick,
        _ => throw new ArgumentException($"壁の材質 {Material} はありません（concrete・brick）。"),
    };

    /// <summary>セルの数の見込み（各辺のセルの数の積）。</summary>
    [JsonIgnore]
    public long CellCount => (long)MathF.Ceiling(2f * Half[0] / Cell) * (long)MathF.Ceiling(2f * Half[1] / Cell) * (long)MathF.Ceiling(2f * Half[2] / Cell);

    public void Validate(string venue)
    {
        string Where() => $"会場 {venue} の壁 {Name}";
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 64 || Name.Any(char.IsControl))
        {
            throw new ArgumentException($"会場 {venue} の壁の Name は 1〜64 文字の制御文字なしです。");
        }

        if (Center is not { Length: 3 } || !Center.All(float.IsFinite) || CenterVector.Length() > VenuePiece.MaxReach)
        {
            throw new ArgumentException($"{Where()}: Center は有限の数 3 つで、リングの面の中心から {VenuePiece.MaxReach} m 以内です。");
        }

        if (!float.IsFinite(Cell) || Cell is < 0.02f or > 0.2f)
        {
            throw new ArgumentException($"{Where()}: Cell は 0.02〜0.2 m です。");
        }

        if (Half is not { Length: 3 } || !Half.All(h => float.IsFinite(h) && h >= Cell && h <= 10f))
        {
            throw new ArgumentException($"{Where()}: Half は Cell〜10 m の数 3 つです。");
        }

        if (!float.IsFinite(YawDegrees) || MathF.Abs(YawDegrees) > 360f)
        {
            throw new ArgumentException($"{Where()}: YawDegrees は −360〜360 です。");
        }

        if (Bond is not ("rigid" or "mortar"))
        {
            throw new ArgumentException($"{Where()}: Bond は rigid・mortar のどちらかです（{Bond}）。");
        }

        if (Material is not ("concrete" or "brick"))
        {
            throw new ArgumentException($"{Where()}: Material は concrete・brick のどちらかです（{Material}）。");
        }

        if (CellCount > MaxCells)
        {
            throw new ArgumentException($"{Where()}: セルが {CellCount} 個です（{MaxCells} 個まで。Cell を大きくするか板を分けます）。");
        }
    }

    /// <summary>配列の中身まで値で比べる。</summary>
    public bool Equals(VenueWall? other) =>
        other is not null && Name == other.Name && Center.SequenceEqual(other.Center) && Half.SequenceEqual(other.Half)
        && YawDegrees.Equals(other.YawDegrees) && Material == other.Material && Cell.Equals(other.Cell) && Bond == other.Bond;

    public override int GetHashCode() => HashCode.Combine(Name, YawDegrees, Material, Cell);
}
