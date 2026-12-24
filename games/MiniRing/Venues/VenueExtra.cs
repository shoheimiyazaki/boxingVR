using System.Numerics;
using System.Text.Json.Serialization;

namespace MiniRing.Venues;

/// <summary>
/// 会場にいる NPC 1 人（段 S4、docs/plans/STAGES_PLAN.md §5.1）: 店員・客。体は選手と同じ道（<see cref="Fighter"/>、粗いボクセルの体
/// <see cref="Crowd.CrowdBody"/>）で、入力元だけが違う（<see cref="Crowd.CrowdMind"/>: <see cref="FighterCommand"/> を出す小さな頭）。どちらも自分からは選手に絡まず、危害を受けた後だけ手を出す。
/// 役の違いは目標の作り方の違い（道を歩く・席で食べる）で、体の強さは体格から（CLAUDE.md §1.7・§1.8: 能力値を体の外に持たない）。
/// 位置はリングの面の中心から測る（<see cref="VenuePiece"/> と同じ）。
/// </summary>
/// <param name="Role">役: <c>waiter</c>（<paramref name="Path"/> の点を順に歩いて往復し、両手で胸の前にトレイを持つ）・<c>diner</c>（<paramref name="Seat"/> に掛けて食べ、戦いを目で追う）。</param>
/// <param name="Start">始めの足の位置 [m]（X, Y, Z。リングの面の中心から。Y は床の高さ、部品の上なら上面へ上げる）。</param>
/// <param name="Path">店員の歩く道の点 [m]（X, Z の 2 つずつ。リングの面の中心から）。無ければその場に立つ。</param>
/// <param name="Pace">自分の場所で歩こうとする速さ [m/s]（既定 1.4: 人の普通の歩き。上限 <see cref="Crowd.CrowdBody.WalkSpeed"/> に対する割合が指令の大きさ）。</param>
/// <param name="Temper">気の強さ（0..1）: 受けた危害を腹立ち（手を出す）へ振る割合（残りは怖さ）。0 は手を出さず離れるだけ。</param>
/// <param name="Tray">店員がトレイに載せる物（<see cref="VenueProp.Kind"/> の名前: <c>plate</c>・<c>cup</c>・<c>bottle</c>）。トレイの板の上へ、並びの順で置く。</param>
/// <param name="Seat">客の掛ける座面の高さ [m]（床から。椅子の座面は 0.46）。<paramref name="Start"/> は腰の真下の床の点（椅子は <see cref="Venue.Props"/> に置く）。</param>
/// <param name="FacingDegrees">始めの向き [度]（0 = +Z、90 = +X）。無ければ、店員は最初の道の点へ、客は場の中心へ。</param>
/// <param name="Weapon">客が席でも手から離さない拳銃（<see cref="Weapons.FirearmCatalog"/> の短い名）。危害を受けるまでは卓に置いた手の中にあるだけ。</param>
/// <param name="Party">連れの名前: 同じ名前の人が受けた危害は、自分が受けたのと同じに怒る。</param>
/// <param name="Look">体格・顔・服（<see cref="CrowdLook"/>）。無ければ役の既定の服と、席の番号から決まる顔。</param>
public sealed record VenueExtra(string Role, float[] Start, float[][]? Path = null, IReadOnlyList<string>? Tray = null, float Pace = 1.4f, float Temper = 0.5f,
    float? Seat = null, float? FacingDegrees = null, CrowdLook? Look = null, string? Weapon = null, string? Party = null)
{
    /// <summary>1 つの会場に置ける NPC の上限（体 1 つは選手と同じ費用の道なので、`perf` で決めた人数の数倍まで）。</summary>
    public const int MaxCrowd = 16;

    /// <summary>道の点の上限。</summary>
    public const int MaxPath = 16;

    /// <summary>トレイに載せる物の上限。</summary>
    public const int MaxTray = 6;

    /// <summary>店員の役の名前。</summary>
    public const string Waiter = "waiter";

    /// <summary>客の役の名前。</summary>
    public const string Diner = "diner";

    /// <summary>始めの足の位置（リングの面の中心から）。</summary>
    [JsonIgnore]
    public Vector3 StartVector => new(Start[0], Start[1], Start[2]);

    /// <summary>道の点（リングの面の中心から、水平 X, Z）。無ければ空。</summary>
    [JsonIgnore]
    public IReadOnlyList<Vector2> PathPoints => Path is { } path ? path.Select(p => new Vector2(p[0], p[1])).ToArray() : [];

    internal static void ValidateAll(string venue, IReadOnlyList<VenueExtra>? crowd)
    {
        if (crowd is null)
        {
            return;
        }

        if (crowd.Count > MaxCrowd)
        {
            throw new ArgumentException($"会場 {venue} の NPC は 0〜{MaxCrowd} 人です。");
        }

        foreach (var extra in crowd)
        {
            (extra ?? throw new ArgumentException($"会場 {venue} に空の NPC があります。")).Validate(venue);
        }
    }

    private void Validate(string venue)
    {
        if (Role is not (Waiter or Diner))
        {
            throw new ArgumentException($"会場 {venue} の NPC の Role は {Waiter}・{Diner} のどれかです（{Role}）。");
        }

        if (Start is not { Length: 3 } || !Start.All(float.IsFinite) || StartVector.Length() > VenuePiece.MaxReach)
        {
            throw new ArgumentException($"会場 {venue} の NPC {Role}: Start は有限の数 3 つで、リングの面の中心から {VenuePiece.MaxReach} m 以内です。");
        }

        if (Path is not null && (Path.Length is < 1 or > MaxPath
            || Path.Any(p => p is not { Length: 2 } || !p.All(float.IsFinite) || new Vector2(p[0], p[1]).Length() > VenuePiece.MaxReach)))
        {
            throw new ArgumentException($"会場 {venue} の NPC {Role}: Path は 1〜{MaxPath} 個の、有限の数 2 つ（X, Z）です。");
        }

        if ((Role == Diner) != Seat.HasValue || Seat is { } seat && (!float.IsFinite(seat) || seat is < 0.3f or > 0.8f))
        {
            throw new ArgumentException($"会場 {venue} の NPC {Role}: Seat（座面の高さ 0.3〜0.8 m）は、客（{Diner}）だけが必ず持ちます。");
        }

        if (Weapon is { } weapon && (Role != Diner || Weapons.FirearmCatalog.Find(weapon) is not { } gun || Weapons.FirearmSpec.For(gun.Kind).Butt is not null))
        {
            throw new ArgumentException($"会場 {venue} の NPC {Role} の Weapon '{weapon}' は持てません（客だけ・片手で持てる銃: 肩当ての無い {Weapons.FirearmCatalog.Ids}）。");
        }

        Look?.Validate($"会場 {venue} の NPC {Role}");
        if (FacingDegrees is { } facing && !float.IsFinite(facing))
        {
            throw new ArgumentException($"会場 {venue} の NPC {Role}: FacingDegrees は有限の数です。");
        }

        if (!float.IsFinite(Pace) || Pace is < 0f or > Crowd.CrowdBody.WalkSpeed || !float.IsFinite(Temper) || Temper is < 0f or > 1f)
        {
            throw new ArgumentException($"会場 {venue} の NPC {Role}: Pace は 0〜{Crowd.CrowdBody.WalkSpeed} m/s、Temper は 0〜1 です。");
        }

        if (Tray is not null && (Tray.Count > MaxTray || Tray.Any(k => k is not ("plate" or "cup" or "bottle"))))
        {
            throw new ArgumentException($"会場 {venue} の NPC {Role}: Tray は {MaxTray} 個までの plate・cup・bottle です。");
        }

        if (Tray is { Count: > 0 } && (Role != Waiter || (Path?.Length ?? 0) == 0))
        {
            throw new ArgumentException($"会場 {venue} の NPC {Role}: Tray を持てるのは道（Path）を歩く店員だけです（黙って捨てない）。");
        }
    }

    /// <summary>配列の中身まで値で比べる。</summary>
    public bool Equals(VenueExtra? other) =>
        other is not null && Role == other.Role && Start.SequenceEqual(other.Start) && Seat.Equals(other.Seat) && FacingDegrees.Equals(other.FacingDegrees) && Equals(Look, other.Look) && Weapon == other.Weapon && Party == other.Party && Pace.Equals(other.Pace) && Temper.Equals(other.Temper)
        && (Path is null ? other.Path is null : other.Path is not null && Path.Length == other.Path.Length && Path.Zip(other.Path).All(p => p.First.SequenceEqual(p.Second)))
        && (Tray ?? []).SequenceEqual(other.Tray ?? []);

    public override int GetHashCode() => HashCode.Combine(Role, Start[0], Start[2]);
}
