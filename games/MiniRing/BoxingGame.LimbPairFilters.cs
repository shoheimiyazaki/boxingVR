using System.Runtime.InteropServices;
using MiniRing.Voxels;

namespace MiniRing;

public sealed partial class BoxingGame
{
    private readonly record struct LimbFilterBody(int Seat, int BodyId);

    private sealed class LimbPairFilter
    {
        public readonly HashSet<(int Striker, int Part)> Excluded = [];
        public List<LimbFilterBody> Strikers = [];

        public void Reset()
        {
            Excluded.Clear();
            Strikers.Clear();
        }
    }

    private readonly LimbPairFilter _kickFilter = new();
    private readonly LimbPairFilter _elbowFilter = new();
    private List<LimbFilterBody> _limbTargets = [];
    private List<LimbFilterBody> _previousLimbTargets = [];
    private List<LimbFilterBody> _limbStrikers = [];
    private readonly HashSet<(int Striker, int Part)> _wantedLimbPairs = [];
    private readonly List<(int Striker, int Part)> _releasedLimbPairs = [];

    // Bepu's boxes must leave room for voxel contacts while a leg or elbow strikes.
    // Rebuild the filters only when the ordered lists of strikers or target parts change.
    private void FilterLimbPairs()
    {
        var kicking = AnyoneKicking();
        var elbowing = AnyoneElbowing();
        if (!kicking && !elbowing && _kickFilter.Excluded.Count == 0 && _elbowFilter.Excluded.Count == 0)
        {
            return;
        }

        _limbTargets.Clear();
        if (kicking || elbowing)
        {
            for (var seat = 0; seat < Fighters.Length; seat++)
            {
                if (Fighters[seat].Voxels is { } body)
                {
                    AddLimbTargets(seat, body.Layers);
                    AddLimbTargets(seat, body.Fragments);
                }
            }
        }

        var targetsChanged = !CollectionsMarshal.AsSpan(_limbTargets).SequenceEqual(CollectionsMarshal.AsSpan(_previousLimbTargets));
        UpdateLimbPairFilter(_kickFilter, kicking, kick: true, targetsChanged);
        UpdateLimbPairFilter(_elbowFilter, elbowing, kick: false, targetsChanged);
        (_limbTargets, _previousLimbTargets) = (_previousLimbTargets, _limbTargets);
    }

    private void AddLimbTargets(int seat, IReadOnlyList<VoxelPart> parts)
    {
        for (var i = 0; i < parts.Count; i++)
        {
            _limbTargets.Add(new LimbFilterBody(seat, parts[i].Body.BodyId));
        }
    }

    private void UpdateLimbPairFilter(LimbPairFilter filter, bool active, bool kick, bool targetsChanged)
    {
        _limbStrikers.Clear();
        if (active)
        {
            GatherLimbStrikers(kick);
        }

        if (!targetsChanged && CollectionsMarshal.AsSpan(_limbStrikers).SequenceEqual(CollectionsMarshal.AsSpan(filter.Strikers)))
        {
            return;
        }

        _wantedLimbPairs.Clear();
        foreach (var striker in _limbStrikers)
        {
            foreach (var target in _limbTargets)
            {
                if (striker.Seat != target.Seat)
                {
                    _wantedLimbPairs.Add((striker.BodyId, target.BodyId));
                }
            }
        }

        _releasedLimbPairs.Clear();
        foreach (var pair in filter.Excluded)
        {
            if (!_wantedLimbPairs.Contains(pair))
            {
                _releasedLimbPairs.Add(pair);
            }
        }

        foreach (var pair in _releasedLimbPairs)
        {
            _world.SetPairCollisionEnabled(pair.Striker, pair.Part, true);
            filter.Excluded.Remove(pair);
        }

        foreach (var pair in _wantedLimbPairs)
        {
            if (filter.Excluded.Add(pair))
            {
                _world.SetPairCollisionEnabled(pair.Striker, pair.Part, false);
            }
        }

        (_limbStrikers, filter.Strikers) = (filter.Strikers, _limbStrikers);
    }

    private void GatherLimbStrikers(bool kick)
    {
        for (var seat = 0; seat < Fighters.Length; seat++)
        {
            var fighter = Fighters[seat];
            if (fighter.Voxels is not { } body)
            {
                continue;
            }

            foreach (var side in Hands)
            {
                if (!(kick ? fighter.IsKicking(side) : fighter.IsElbowing(side)))
                {
                    continue;
                }

                var parts = body.Parts;
                for (var i = 0; i < parts.Count; i++)
                {
                    var id = parts[i].Body.BodyId;
                    if (kick ? fighter.IsKickingBody(side, id) : fighter.IsElbowingBody(side, id))
                    {
                        _limbStrikers.Add(new LimbFilterBody(seat, id));
                    }
                }
            }
        }
    }

    private void ResetLimbPairFilters()
    {
        _kickFilter.Reset();
        _elbowFilter.Reset();
        _previousLimbTargets.Clear();
    }
}
