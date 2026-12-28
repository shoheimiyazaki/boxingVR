using System.Numerics;
using Aigis.Physics.Voxels;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>
/// 手が握っている所に、物のセルが残っているか（docs/VOXEL_WEAPONS.md §3.2）。握りの継手は剛体どうしをつなぐだけなので、握る所のセルが削れて無くなっても
/// 剛体は手に付いたままになる（柄を失った斧の頭が、手に触れずに浮いて動いた、2026-12-26）。握る拳の内側（<see cref="HandCavity"/>）にセルが
/// 1 つも無い手は、何も握っていないので放す。拾う・添えるときも同じ判定を通す（放した次の歩に、また空の所を握らない）。
/// </summary>
public sealed partial class BoxingGame
{
    private readonly List<VoxelHold> _holdScratch = [];
    private readonly List<(Fighter Fighter, Hand Hand)> _lostGrips = [];

    /// <summary>握る所にセルが残っているか（<see cref="HoldPoint"/>）を、最後に見たときの格子の形の版と答え。</summary>
    private readonly Dictionary<Weapon, (int Version, Vector3? Point)> _holdable = [];

    /// <summary>握る所 <paramref name="grips"/> の手の置き場（柄の軸の X）を求める（握り方は物から決まる）。</summary>
    private static void PlaceHands(WeaponKind kind, ReadOnlySpan<float> grips, Span<float> at)
    {
        if (Weapon.HeldFromAbove(kind))
        {
            GripHand.Centers(Weapon.HandleSpanOf(kind), grips, at, Weapon.HandleObliqueOf(kind));
        }
        else
        {
            AlongGripHand.Wrists(Weapon.HandleSpanOf(kind), grips, at); // 上から添える握りでない物は前の握りの手（AlongGripHand）
        }
    }

    /// <summary>置き場 <paramref name="at"/>（<see cref="PlaceHands"/>）の手の格子の中心（武器のローカル）。</summary>
    private static Vector3 HandCenterAt(WeaponKind kind, float at)
    {
        // 拳の位置は半セルの刻み（滑らせている間に、細かいずれのたびに当たりの箱を作り直さない）。
        const float Step = 0.5f * HandSkeleton.Cell;
        var snapped = MathF.Round(at / Step) * Step;
        return (Weapon.HeldFromAbove(kind) ? GripHand.CenterLocal(snapped) : AlongGripHand.CenterLocal(snapped)) + Weapon.HandleAxisOf(kind);
    }

    /// <summary>銃を握る手の格子の中心: 引き金の手は握り、添える手は添える点（先台と一緒に動く）。</summary>
    private static Vector3 GunHandCenter(Firearm gun, bool main) =>
        main ? gun.Spec.Grip : gun.Spec.Support + (gun.Spec.SelfLoading ? Vector3.Zero : new Vector3(0f, gun.Action * gun.Spec.Travel, 0f));

    /// <summary>手 <paramref name="hand"/> の拳の内側（手の格子の中心から見た箱）。<paramref name="gunSupport"/> は銃に添える手。</summary>
    private static (Vector3 Center, Vector3 HalfExtents) CavityOf(Weapon weapon, Hand hand, bool gunSupport) =>
        weapon.Firearm is { } gun ? HandCavity.Above(hand, 0f, gunSupport ? gun.Spec.SupportTurn : Quaternion.Identity)
        : Weapon.HeldFromAbove(weapon.Kind) ? HandCavity.Above(hand, Weapon.HandleObliqueOf(weapon.Kind), Quaternion.Identity)
        : HandCavity.Along;

    /// <summary>
    /// 手 <paramref name="hand"/> が点 <paramref name="grip"/>（武器のローカル）を握ったとき、拳の内側に武器のセルがあるか。<paramref name="other"/> は、
    /// 同じ武器をもう握っている手の握る所のローカル X（2 つの拳は重ならないようにずらして置く）。握った後の判定（<see cref="DropLostGrips"/>）と同じ箱で見る。
    /// </summary>
    internal static bool HasCellsToHold(Weapon weapon, Hand hand, Vector3 grip, float? other = null)
    {
        if (Weapon.IsWorn(weapon.Kind) || Weapon.IsFixture(weapon.Kind))
        {
            return true; // はめる物・会場の備え付けは、握る物ではない
        }

        Vector3 center;
        var gunSupport = false;
        if (weapon.Firearm is { } gun)
        {
            gunSupport = Vector3.DistanceSquared(grip, gun.Spec.Grip) >= Vector3.DistanceSquared(grip, gun.Spec.Support);
            center = GunHandCenter(gun, !gunSupport);
        }
        else
        {
            Span<float> grips = [grip.X, other ?? 0f];
            Span<float> at = stackalloc float[2];
            var count = other is null ? 1 : 2;
            PlaceHands(weapon.Kind, grips[..count], at[..count]);
            center = HandCenterAt(weapon.Kind, at[0]);
        }

        var cavity = CavityOf(weapon, hand, gunSupport);
        return weapon.Body.IsHeldBy(new VoxelHold(center + cavity.Center, cavity.HalfExtents, grip));
    }

    /// <summary>
    /// 物を取るときの握る所（武器のローカル）: いつもの握る所（<see cref="Weapon.GripOf"/>、両手で握れる物ならその 2 か所も）のうち、まだ握るセルのある
    /// 最初の 1 つ。どこにも無ければ null で、床の「手に取れる物」に数えない・浮かせて戻さない。格子の形が変わったときだけ調べ直す。
    /// </summary>
    private Vector3? HoldPoint(Weapon weapon)
    {
        var version = weapon.Body.Grid.GeometryVersion;
        if (_holdable.TryGetValue(weapon, out var known) && known.Version == version)
        {
            return known.Point;
        }

        Vector3? point = null;
        var usual = Weapon.GripOf(weapon.Kind);
        if (HasCellsToHold(weapon, WeaponHand, usual))
        {
            point = usual;
        }
        else if (Weapon.CanTwoHand(weapon.Kind))
        {
            var (top, bottom) = Weapon.TwoHandGripsOf(weapon.Kind);
            point = HasCellsToHold(weapon, WeaponHand, top) ? top : HasCellsToHold(weapon, WeaponHand, bottom) ? bottom : null;
        }

        _holdable[weapon] = (version, point);
        return point;
    }

    /// <summary>
    /// 武器の剛体に、握られている所（<see cref="VoxelBody.Holds"/>: 利き手・添えた手・力の抜けた手の順）を教える。折れた・削れて分かれた武器は、
    /// 握られた側が元の剛体（継手でつながった側）に残る。手の置き場が変わらなければ何もしない。
    /// </summary>
    private void NoteHolds(Weapon weapon)
    {
        _holdScratch.Clear();
        for (var rank = 0; rank <= 2; rank++)
        {
            foreach (var (owner, hand, grip) in weapon.GripHands)
            {
                if (grip.Occupied && Firmness((Fighter)owner, hand, weapon) == rank)
                {
                    _holdScratch.Add(grip.Hold);
                }
            }
        }

        if (!SameHolds(weapon.Body.Holds, _holdScratch))
        {
            weapon.Body.Holds = [.. _holdScratch];
        }
    }

    /// <summary>握りの固さの順: 利き手 0、添えた手 1、力の抜けた手 2。</summary>
    private static int Firmness(Fighter fighter, Hand hand, Weapon weapon) =>
        fighter.WieldedBody(hand) == weapon.Body.BodyId ? 0 : fighter.Wields(hand) ? 1 : 2;

    private static bool SameHolds(IReadOnlyList<VoxelHold> a, List<VoxelHold> b)
    {
        if (a.Count != b.Count)
        {
            return false;
        }

        for (var i = 0; i < b.Count; i++)
        {
            if (a[i] != b[i])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// 拳の内側にセルが 1 つも残っていない手は、武器を放す（<see cref="SplitDisconnectedWeapons"/> が、つながっていない部分を分けた後に呼ぶ）。
    /// 両手で握っていて片方の所だけが無くなれば、残った手だけで持つ（<see cref="LetGo"/> と同じ道）。
    /// </summary>
    private void DropLostGrips(Weapon weapon)
    {
        _lostGrips.Clear();
        foreach (var (owner, hand, grip) in weapon.GripHands)
        {
            if (grip.Occupied && !weapon.Body.IsHeldBy(grip.Hold))
            {
                _lostGrips.Add(((Fighter)owner, hand));
            }
        }

        var body = weapon.Body.BodyId;
        foreach (var fighter in _bodies)
        {
            var left = _lostGrips.Contains((fighter, Hand.Left));
            var right = _lostGrips.Contains((fighter, Hand.Right));
            if (left || right)
            {
                foreach (var hand in Hands)
                {
                    if (!(hand == Hand.Left ? left : right))
                    {
                        continue;
                    }

                    if (fighter.WieldedBody(hand) == body)
                    {
                        LetGo(fighter, hand, otherLetsGoToo: left && right);
                    }
                    else if (fighter.Wields(hand))
                    {
                        fighter.LetGoSupport(hand);
                    }
                    else
                    {
                        fighter.ReleaseDeadGrip(hand, body);
                    }
                }

                SyncGripHands(fighter); // 放した手の拳を、落ちる武器からすぐに外す
            }

            // 握りに行っている途中の添える手: 行き先のセルが無くなったら、行くのをやめる。
            foreach (var hand in Hands)
            {
                if (fighter.ReachingFor(hand) is { } reach && reach.Body == body && !HasCellsToHold(weapon, hand, reach.Grip, fighter.GripX(hand == Hand.Left ? Hand.Right : Hand.Left)))
                {
                    fighter.LetGoSupport(hand);
                }
            }
        }
    }

    /// <summary>滑らせて握れる範囲を、武器に残ったセルの範囲までにする（折れた棒の先の、何も無い所へ手を滑らせない）。無傷の武器では何も変わらない。</summary>
    private void KeepSlidesOnCells(Weapon weapon)
    {
        if (CellSpan(weapon) is not { } cells)
        {
            return;
        }

        foreach (var fighter in _bodies)
        {
            fighter.KeepSlideWithin(weapon.Body.BodyId, cells.Min, cells.Max);
        }
    }

    /// <summary>拾う物の、滑らせて握れる範囲（<see cref="Weapon.SlideSpanOf"/> のうち、セルの残っている所）。</summary>
    internal static (float Min, float Max)? SlideSpanLeft(Weapon weapon) =>
        Weapon.SlideSpanOf(weapon.Kind) is not { } span ? null
        : CellSpan(weapon) is not { } cells ? span
        : (Math.Clamp(span.Min, cells.Min, cells.Max), Math.Clamp(span.Max, cells.Min, cells.Max));

    private static (float Min, float Max)? CellSpan(Weapon weapon) =>
        weapon.Body.Grid.OccupiedBounds() is { } bounds
            ? (weapon.Body.GridCenterLocal.X + bounds.Center.X - bounds.HalfExtents.X, weapon.Body.GridCenterLocal.X + bounds.Center.X + bounds.HalfExtents.X)
            : null;
}
