using System.Numerics;
using System.Text.Json.Serialization;
using MiniRing.Weapons;

namespace MiniRing.Venues;

/// <summary>
/// 会場の床に置く拾える物（掴みの段 G、docs/GRAB.md）: 鉄パイプ・椅子・瓶・板。武器と同じボクセルの動く物として置き、手が触れて握れば持てる
/// （<see cref="Weapon"/>。拾い方・振り方・投げ方は武器と同じ）。位置はリングの面の中心から測る（<see cref="VenuePiece"/> と同じ）。
/// </summary>
/// <param name="Kind">物の種類: <c>pipe</c>・<c>chair</c>・<c>bottle</c>・<c>plank</c>、店の物（段 S4）の <c>table</c>・<c>plate</c>・<c>cup</c>・<c>tray</c>。</param>
/// <param name="Center">物の中心 [m]（X, Y, Z。リングの面の中心から。Y は上）。床に寝かせるなら Y は物の半分の太さ。</param>
/// <param name="YawDegrees">Y 軸まわりの回転 [度]（<see cref="VenuePiece.YawDegrees"/> と同じ向き）。</param>
/// <param name="PitchDegrees">物の長い向き（ローカル X）を水平から下へ傾ける角 [度]。90 で長い向きが真下（椅子を立てて置く）。</param>
public sealed record VenueProp(string Kind, float[] Center, float YawDegrees = 0f, float PitchDegrees = 0f)
{
    /// <summary>1 つの会場に置ける物の上限。</summary>
    public const int MaxProps = 96;

    private static readonly IReadOnlyDictionary<string, WeaponKind> Kinds = new Dictionary<string, WeaponKind>
    {
        ["pipe"] = WeaponKind.IronPipe,
        ["chair"] = WeaponKind.Chair,
        ["bottle"] = WeaponKind.Bottle,
        ["plank"] = WeaponKind.Plank,
        ["table"] = WeaponKind.Table,
        ["plate"] = WeaponKind.Plate,
        ["cup"] = WeaponKind.Cup,
        ["tray"] = WeaponKind.Tray,
    };

    /// <summary>物の種類（武器の種類の一覧の、拾える物）。</summary>
    [JsonIgnore]
    public WeaponKind WeaponKind => Kinds.TryGetValue(Kind ?? "", out var kind) ? kind : throw new ArgumentException($"拾える物の種類 {Kind} はありません（{string.Join(", ", Kinds.Keys)}）。");

    /// <summary>中心（リングの面の中心から）。</summary>
    [JsonIgnore]
    public Vector3 CenterVector => new(Center[0], Center[1], Center[2]);

    /// <summary>向き: Y 軸まわりに回してから、ローカル Z 軸まわりに長い向きを下へ傾ける。</summary>
    [JsonIgnore]
    public Quaternion Orientation =>
        Quaternion.CreateFromAxisAngle(Vector3.UnitY, YawDegrees * (MathF.PI / 180f))
        * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -PitchDegrees * (MathF.PI / 180f));

    internal static void ValidateAll(string venue, IReadOnlyList<VenueProp>? props)
    {
        if (props is null)
        {
            return;
        }

        if (props.Count > MaxProps)
        {
            throw new ArgumentException($"会場 {venue} の拾える物は 0〜{MaxProps} 個です。");
        }

        foreach (var prop in props)
        {
            (prop ?? throw new ArgumentException($"会場 {venue} に空の拾える物があります。")).Validate(venue);
        }
    }

    private void Validate(string venue)
    {
        if (Kind is null || !Kinds.ContainsKey(Kind))
        {
            throw new ArgumentException($"会場 {venue} の拾える物の種類 {Kind} はありません（{string.Join(", ", Kinds.Keys)}）。");
        }

        if (Center is not { Length: 3 } || !Center.All(float.IsFinite) || CenterVector.Length() > VenuePiece.MaxReach)
        {
            throw new ArgumentException($"会場 {venue} の拾える物 {Kind}: Center は有限の数 3 つで、リングの面の中心から {VenuePiece.MaxReach} m 以内です。");
        }

        if (!float.IsFinite(YawDegrees) || MathF.Abs(YawDegrees) > 360f || !float.IsFinite(PitchDegrees) || MathF.Abs(PitchDegrees) > 90f)
        {
            throw new ArgumentException($"会場 {venue} の拾える物 {Kind}: YawDegrees は −360〜360、PitchDegrees は −90〜90 です。");
        }
    }

    /// <summary>配列の中身まで値で比べる。</summary>
    public bool Equals(VenueProp? other) =>
        other is not null && Kind == other.Kind && Center.SequenceEqual(other.Center)
        && YawDegrees.Equals(other.YawDegrees) && PitchDegrees.Equals(other.PitchDegrees);

    public override int GetHashCode() => HashCode.Combine(Kind, YawDegrees, PitchDegrees);
}
