using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Aigis.Foundation.Fixed;
using Aigis.Foundation.Voxels;
using Aigis.Physics;
using Aigis.Physics.Voxels;
using Aigis.Physics.Voxels.Lite;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing;

public sealed partial class BoxingGame
{
    private enum LiteAttack { Weapon, Fist, Kick, Elbow }

    private readonly record struct LiteActor(LiteShape Shape, LiteAttack Attack, Fighter? Fighter, Hand Hand, Weapon? Weapon, bool GripHand);
    private readonly struct LiteTarget(LiteShape shape, Fighter? fighter, VoxelPart? part, Weapon? weapon, bool gripHand)
    {
        public readonly LiteShape Shape = shape;
        public readonly Fighter? Fighter = fighter;
        public readonly VoxelPart? Part = part;
        public readonly Weapon? Weapon = weapon;
        public readonly bool GripHand = gripHand;
    }
    private readonly record struct LiteCandidate(LiteActor Actor, LiteTarget Target, LiteSweep Sweep, LiteContact Contact, int Order,
        LiteOccupiedBox? Occupied = null, int TargetSlice = -1)
    {
        public (int, int) Pair
        {
            get
            {
                var a = Actor.Shape.Body.BodyId;
                var b = Target.Shape.Body.BodyId;
                return Actor.Weapon is not null && Target.Weapon is not null && a > b ? (b, a) : (a, b);
            }
        }
    }

    private readonly record struct LiteShape(VoxelBody Body, VoxelGrid Grid, long GeometryVersion, Vector3 Offset,
        BodyState Before, BodyState After, Vector3 CenterBefore, Vector3 CenterAfter,
        Quaternion InverseBefore, Quaternion InverseAfter, FixVec3 Half, Vector3 Min, Vector3 Max)
    {
        public bool IsCurrent => ReferenceEquals(Grid, Body.Grid) && GeometryVersion == Grid.GeometryVersion && Offset == Body.GridCenterLocal;

        public Vector3 ToWorld(FixVec3 local, float time) => Vector3.Lerp(CenterBefore, CenterAfter, time)
            + Vector3.Transform(Float(local), Quaternion.Slerp(Before.Orientation, After.Orientation, time));
    }

    private sealed class LiteShapeProfile(LiteProfile profile)
    {
        public LiteProfile Profile = profile;
    }

    private readonly ConditionalWeakTable<VoxelGrid, LiteShapeProfile> _liteProfiles = new();
    private readonly List<LiteActor> _liteActors = [];
    private readonly List<LiteTarget> _liteTargets = [];
    private readonly List<LiteCandidate> _liteCandidates = [];
    private readonly List<VoxelPart> _liteParts = [];
    private readonly HashSet<(int, int)> _liteLegacyPairs = [];
    private HashSet<(int, int)> _litePreviousContacts = [];
    private HashSet<(int, int)> _liteCurrentContacts = [];

    private void ResolveLiteContacts()
    {
        var gatherStart = StepProfile.Begin();
        GatherLiteShapes();
        StepProfile.End(StepProfile.Slot.LiteGather, gatherStart);

        var sweepStart = StepProfile.Begin();
        GatherLiteCandidates();
        ReleaseSeparatedLiteSpawns();
        StepProfile.End(StepProfile.Slot.LiteFindContacts, sweepStart);

        var resolveStart = StepProfile.Begin();
        ApplyLiteCandidates();
        StepProfile.End(StepProfile.Slot.LiteApplyContacts, resolveStart);
    }

    private void GatherLiteCandidates()
    {
        _liteCandidates.Clear();
        var targets = CollectionsMarshal.AsSpan(_liteTargets);
        foreach (ref readonly var actor in CollectionsMarshal.AsSpan(_liteActors))
        {
            var source = actor.Shape;
            var profile = LiteProfileOf(source.Body);
            var first = 0;
            var last = profile.Slices.Count - 1;
            while (first <= last && profile.Slices[first].Fronts[0].Material == 0)
            {
                first++;
            }

            if (first > last)
            {
                continue;
            }

            while (profile.Slices[last].Fronts[0].Material == 0)
            {
                last--;
            }

            var start = Along(profile.Axis, profile.Slices[first].AxialCenter.ToSingle());
            var end = Along(profile.Axis, profile.Slices[last].AxialCenter.ToSingle());
            if (actor.Attack == LiteAttack.Fist)
            {
                // The old controller collides with a fist sphere at the forearm tip.
                var glove = actor.Fighter!.GloveCenter(actor.Hand);
                start = end = Vector3.Transform(glove - source.CenterAfter, source.InverseAfter);
            }

            var a = source.CenterBefore + Vector3.Transform(start, source.Before.Orientation);
            var b = source.CenterBefore + Vector3.Transform(end, source.Before.Orientation);
            var c = source.CenterAfter + Vector3.Transform(start, source.After.Orientation);
            var d = source.CenterAfter + Vector3.Transform(end, source.After.Orientation);
            var min = Vector3.Min(Vector3.Min(a, b), Vector3.Min(c, d));
            var max = Vector3.Max(Vector3.Max(a, b), Vector3.Max(c, d));

            foreach (ref readonly var target in targets)
            {
                ref readonly var shape = ref target.Shape;
                if (actor.Attack != LiteAttack.Fist && !Overlaps(min, max, shape.Min, shape.Max))
                {
                    continue;
                }

                if (!CanLiteStrike(actor, target))
                {
                    continue;
                }

                if (actor.Attack == LiteAttack.Fist)
                {
                    var pair = (source.Body.BodyId, shape.Body.BodyId);
                    if (!_liteLegacyPairs.Contains(pair) || target.Fighter!.DistanceToPart(pair.Item2, c) > _tuning.GloveRadius * 1.6f)
                    {
                        continue;
                    }

                    var local = Vector3.Transform(c - shape.CenterAfter, shape.InverseAfter);
                    var half = Float(shape.Half);
                    var entry = Vector3.Clamp(local, -half, half);
                    // DistanceToPart also admits the near side of a sphere already touching the part.
                    _liteCandidates.Add(new LiteCandidate(actor, target, default, new LiteContact(Fixed(entry), default, default, default), _liteCandidates.Count));
                    continue;
                }

                var sweep = new LiteSweep(
                    Fixed(Vector3.Transform(a - shape.CenterBefore, shape.InverseBefore)),
                    Fixed(Vector3.Transform(b - shape.CenterBefore, shape.InverseBefore)),
                    Fixed(Vector3.Transform(c - shape.CenterAfter, shape.InverseAfter)),
                    Fixed(Vector3.Transform(d - shape.CenterAfter, shape.InverseAfter)));
                if (sweep.TryIntersect(shape.Half, out var contact))
                {
                    if (actor.Weapon is not null && target.Weapon is not null)
                    {
                        if (LiteProfileOf(shape.Body).TryIntersectOccupied(sweep, out contact, out var box, out var slice))
                        {
                            _liteCandidates.Add(new LiteCandidate(actor, target, sweep, contact, _liteCandidates.Count, box, slice));
                        }
                    }
                    else
                    {
                        _liteCandidates.Add(new LiteCandidate(actor, target, sweep, contact, _liteCandidates.Count));
                    }
                }
            }
        }
    }

    private void ApplyLiteCandidates()
    {
        _liteCandidates.Sort(static (a, b) =>
        {
            var pair = a.Pair.CompareTo(b.Pair);
            var time = a.Contact.Time.CompareTo(b.Contact.Time);
            return pair != 0 ? pair : time != 0 ? time : a.Order.CompareTo(b.Order);
        });

        _liteCurrentContacts.Clear();
        foreach (var candidate in _liteCandidates)
        {
            var pair = candidate.Pair;
            if (!_liteCurrentContacts.Contains(pair) && ResolveLiteContact(candidate))
            {
                _liteCurrentContacts.Add(pair);
            }
        }

        // Keep a time-zero overlap suppressed until it separates. Test current motion on every new arrival.
        foreach (var candidate in _liteCandidates)
        {
            if (candidate.Contact.Time.Raw == 0 && _litePreviousContacts.Contains(candidate.Pair))
            {
                _liteCurrentContacts.Add(candidate.Pair);
            }
        }

        (_litePreviousContacts, _liteCurrentContacts) = (_liteCurrentContacts, _litePreviousContacts);
    }

    private void GatherLiteShapes()
    {
        _liteTargets.Clear();
        _liteActors.Clear();
        var oldFists = false;
        foreach (var fighter in Fighters)
        {
            _liteParts.Clear();
            fighter.Voxels?.AddContactParts(_liteParts);
            foreach (var part in _liteParts)
            {
                if (!TryLiteShape(part.Body, out var shape))
                {
                    continue;
                }

                _liteTargets.Add(new LiteTarget(shape, fighter, part, null, false));
                if (fighter.IsDead || part.FragmentOf is not null || part.Body.PreferField)
                {
                    continue;
                }

                foreach (var side in Hands)
                {
                    var id = part.Body.BodyId;
                    if (fighter.IsKickingBody(side, id))
                    {
                        _liteActors.Add(new LiteActor(shape, LiteAttack.Kick, fighter, side, null, false));
                    }
                    else if (fighter.IsElbowingBody(side, id))
                    {
                        _liteActors.Add(new LiteActor(shape, LiteAttack.Elbow, fighter, side, null, false));
                    }
                    else if (fighter.ForearmId(side) == id && !fighter.ArmSevered(side) && !fighter.Wields(side) && !fighter.WearsGlove(side))
                    {
                        _liteActors.Add(new LiteActor(shape, LiteAttack.Fist, fighter, side, null, false));
                        oldFists = true;
                    }
                }
            }
        }

        _liteLegacyPairs.Clear();
        if (oldFists)
        {
            foreach (var contact in _world.Contacts())
            {
                if (!contact.StaticA && !contact.StaticB)
                {
                    _liteLegacyPairs.Add((contact.A, contact.B));
                    _liteLegacyPairs.Add((contact.B, contact.A));
                }
            }
        }

        foreach (var weapon in _weapons)
        {
            if (_floating.ContainsKey(weapon))
            {
                continue;
            }

            for (var i = 0; i < weapon.Grids.Count; i++)
            {
                if (!TryLiteShape(weapon.Grids[i], out var shape))
                {
                    continue;
                }

                var grip = weapon.IsHandGrid(i);
                _liteActors.Add(new LiteActor(shape, LiteAttack.Weapon, OwnerOf(weapon), default, weapon, grip));
                _liteTargets.Add(new LiteTarget(shape, null, null, weapon, grip));
            }
        }
    }

    private bool TryLiteShape(VoxelBody body, out LiteShape shape)
    {
        shape = default;
        if (body.Grid.FilledCount == 0 || !_beforeStep.TryGetValue(body.BodyId, out var before))
        {
            return false;
        }

        var after = _world.GetState(body.BodyId);
        var a = before.Position + Vector3.Transform(body.GridCenterLocal, before.Orientation);
        var b = after.Position + Vector3.Transform(body.GridCenterLocal, after.Orientation);
        var half = body.Grid.HalfExtents;
        var radius = new Vector3(half.Length());
        shape = new LiteShape(body, body.Grid, body.Grid.GeometryVersion, body.GridCenterLocal,
            before, after, a, b, Quaternion.Conjugate(before.Orientation), Quaternion.Conjugate(after.Orientation),
            Fixed(half), Vector3.Min(a, b) - radius, Vector3.Max(a, b) + radius);
        return true;
    }

    private bool CanLiteStrike(in LiteActor actor, in LiteTarget target)
    {
        if (actor.Shape.Body.BodyId == target.Shape.Body.BodyId)
        {
            return false;
        }

        if (actor.Weapon is not { } weapon)
        {
            return target.Fighter is { } victim && victim != actor.Fighter
                && (actor.Attack != LiteAttack.Fist || (!RoundOver && !Holding && MayStrike(victim) && target.Part?.FragmentOf is null));
        }

        if (target.Weapon is { } other)
        {
            var sameOwner = actor.Fighter is { } owner && OwnerOf(other) == owner;
            return !sameOwner || (!actor.GripHand && !target.GripHand && !(Weapon.IsWorn(weapon.Kind) && Weapon.IsWorn(other.Kind)));
        }

        return target.Fighter is { } fighter && (!actor.GripHand || actor.Fighter != fighter)
            && LiteWeaponCanTarget(weapon, fighter, target.Shape.Body);
    }

    private readonly List<(Weapon, VoxelBody)> _liteSeparatedSpawns = [];

    private void ReleaseSeparatedLiteSpawns()
    {
        if (_spawnOverlaps.Count == 0)
        {
            return;
        }

        // Release after collecting all sweeps. The step that began overlapped is still exempt.
        foreach (var pair in _spawnOverlaps)
        {
            var (weapon, part) = pair;
            if (!_spawnGrace.ContainsKey(weapon) && HasLiteSpawnPair(weapon, part) && !GridBoxesOverlap(weapon, part))
            {
                _liteSeparatedSpawns.Add(pair);
            }
        }

        foreach (var pair in _liteSeparatedSpawns)
        {
            _spawnOverlaps.Remove(pair);
        }

        _liteSeparatedSpawns.Clear();
    }

    private bool HasLiteSpawnPair(Weapon weapon, VoxelBody part)
    {
        foreach (ref readonly var actor in CollectionsMarshal.AsSpan(_liteActors))
        {
            if (actor.Weapon != weapon || actor.Shape.Body.BodyId == part.BodyId)
            {
                continue;
            }

            foreach (ref readonly var target in CollectionsMarshal.AsSpan(_liteTargets))
            {
                if (target.Fighter is not null && target.Shape.Body == part)
                {
                    return true;
                }
            }

            break;
        }

        return false;
    }

    private LiteProfile LiteProfileOf(VoxelBody body)
    {
        var grid = body.Grid;
        if (!_liteProfiles.TryGetValue(grid, out var entry))
        {
            entry = new LiteShapeProfile(LiteProfile.Build(grid, Fix.FromSingle(_tuning.VoxelSize),
                body.BeamAxis, boneOnly: body.BeamAxis.HasValue));
            _liteProfiles.Add(grid, entry);
        }

        entry.Profile = entry.Profile.Refresh();
        return entry.Profile;
    }

    private void AddLiteChecksum(Action<int> add)
    {
        foreach (var fighter in Fighters)
        {
            _liteParts.Clear();
            fighter.Voxels?.AddContactParts(_liteParts);
            foreach (var part in _liteParts)
            {
                AddGrid(part.Body);
            }
        }

        foreach (var weapon in _weapons)
        {
            foreach (var body in weapon.Grids)
            {
                AddGrid(body);
            }
        }

        void AddGrid(VoxelBody body)
        {
            var grid = body.Grid;
            var size = grid.Dimensions;
            add(body.BodyId);
            add(size.X);
            add(size.Y);
            add(size.Z);
            for (var i = 0; i < grid.CellCount; i++)
            {
                add(grid.MaterialAt(i));
                add(grid.FixedHealthAt(i));
            }
        }
    }

    private static FixVec3 Fixed(Vector3 v) => new(Fix.FromSingle(v.X), Fix.FromSingle(v.Y), Fix.FromSingle(v.Z));
    private static Vector3 Float(FixVec3 v) => new(v.X.ToSingle(), v.Y.ToSingle(), v.Z.ToSingle());
    private static Vector3 Along(int axis, float v) => axis == 0 ? new(v, 0f, 0f) : axis == 1 ? new(0f, v, 0f) : new(0f, 0f, v);
    private static bool Overlaps(Vector3 min, Vector3 max, Vector3 otherMin, Vector3 otherMax)
        => min.X <= otherMax.X && min.Y <= otherMax.Y && min.Z <= otherMax.Z
            && max.X >= otherMin.X && max.Y >= otherMin.Y && max.Z >= otherMin.Z;

    /// <summary>Full の武器の自己接触の条件を、毎歩の Lite 掃引で使う読み取り専用の判定。</summary>
    internal bool LiteWeaponCanTarget(Weapon weapon, Fighter fighter, VoxelBody target)
    {
        var holds = HolderOf(weapon) == fighter;
        var deadHand = fighter.DeadHandOn(weapon.Body.BodyId);
        return (!holds && deadHand is null)
            || (WeaponsHitHolder && !Weapon.IsWorn(weapon.Kind) && deadHand?.Hand != target.BodyId
                && (!holds || (!IsGripping(fighter, target.BodyId) && !_spawnGrace.ContainsKey(weapon)
                    && !_spawnOverlaps.Contains((weapon, target)))));
    }
}
