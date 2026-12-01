using System.Diagnostics;
using System.Numerics;
using Aigis.Foundation.Fixed;
using Aigis.Foundation.Voxels;
using Aigis.Physics;
using Aigis.Physics.Voxels;
using Aigis.Physics.Voxels.Lite;
using MiniRing.Arena;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

[TestClass]
[TestCategory("Probe")]
public sealed class LiteSweepProbe
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void MeasureRoyale16Intersections()
    {
        using var game = PerfCommand.Create("royale16", seed: 1);
        var rate = checked((int)game.SubstepRate);
        var dt = 1f / rate;
        const int seconds = 8;
        const int warmSeconds = 2;
        var profiles = new Dictionary<VoxelGrid, LiteProfile>();
        var previous = new Dictionary<int, BodyState>();
        var sliceSize = Fix.FromSingle(game.Tuning.VoxelSize);
        var timings = new List<double>();
        var impacts = new List<LiteImpact>();
        long pairs = 0, clips = 0, hits = 0, events = 0;
        for (var i = 0; i < seconds * rate; i++)
        {
            Capture(game, previous);
            game.Step(default, dt);
            var started = Stopwatch.GetTimestamp();
            var sample = Count(game, i, previous, profiles, sliceSize, impacts);
            var elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            if (i >= warmSeconds * rate)
            {
                pairs += sample.Pairs;
                clips += sample.Clips;
                hits += sample.Hits;
                events += impacts.Count;
                timings.Add(elapsed);
            }
        }

        timings.Sort();
        TestContext.WriteLine($"royale16: seed 1, {timings.Count} steps at {rate} Hz, {hits} intersections and {events} impacts");
        TestContext.WriteLine($"pairs {pairs / (double)timings.Count:F1}, fixed tests {clips / (double)timings.Count:F2}, intersections {hits / (double)timings.Count:F3} per step");
        TestContext.WriteLine($"ms/step: mean {timings.Average():F3}, p99 {timings[timings.Count * 99 / 100]:F3}, max {timings[^1]:F3}");
        Assert.IsGreaterThan(0L, events);
    }

    private static void Capture(BoxingGame game, Dictionary<int, BodyState> into)
    {
        into.Clear();
        foreach (var weapon in game.Weapons)
        {
            into[weapon.Body.BodyId] = game.World.GetState(weapon.Body.BodyId);
        }

        foreach (var fighter in game.AllFighters)
        {
            if (fighter.Voxels is { } body)
            {
                foreach (var part in body.Parts)
                {
                    into[part.Body.BodyId] = game.World.GetState(part.Body.BodyId);
                }
            }
        }
    }

    private static (int Pairs, int Clips, int Hits) Count(BoxingGame game, int step, Dictionary<int, BodyState> previous,
        Dictionary<VoxelGrid, LiteProfile> profiles, Fix sliceSize, List<LiteImpact> impacts)
    {
        impacts.Clear();
        var targets = new List<Target>();
        foreach (var fighter in game.AllFighters)
        {
            if (fighter.Voxels is { } body)
            {
                foreach (var part in body.Parts)
                {
                    if (previous.TryGetValue(part.Body.BodyId, out var old))
                    {
                        targets.Add(Target.Create(fighter, part, old, game.World.GetState(part.Body.BodyId)));
                    }
                }
            }
        }

        var pairs = 0;
        var clips = 0;
        var hits = 0;
        foreach (var weapon in game.Weapons)
        {
            Visit(weapon.Body, null, weapon, null);
        }

        foreach (var target in targets)
        {
            var id = target.Part.Body.BodyId;
            var fighter = target.Fighter;
            if (fighter.IsKickingBody(Hand.Left, id) || fighter.IsKickingBody(Hand.Right, id)
                || fighter.IsElbowingBody(Hand.Left, id) || fighter.IsElbowingBody(Hand.Right, id))
            {
                Visit(target.Part.Body, target.Part.SeverAxis, null, fighter);
            }
        }

        impacts.Sort(LiteImpact.Order);
        return (pairs, clips, hits);

        void Visit(VoxelBody source, int? axis, Weapon? weapon, Fighter? owner)
        {
            if (!previous.TryGetValue(source.BodyId, out var old))
            {
                return;
            }

            var grid = source.Grid;
            var profile = profiles.TryGetValue(grid, out var cached)
                ? cached.Refresh() : LiteProfile.Build(grid, sliceSize, axis);
            profiles[grid] = profile;
            var first = 0;
            var last = profile.Slices.Count - 1;
            while (first <= last && profile.Slices[first].Fronts[0].Material == 0)
            {
                first++;
            }

            if (first > last)
            {
                return;
            }

            while (profile.Slices[last].Fronts[0].Material == 0)
            {
                last--;
            }

            var start = source.GridCenterLocal + Along(profile.Axis, profile.Slices[first].AxialCenter.ToSingle());
            var end = source.GridCenterLocal + Along(profile.Axis, profile.Slices[last].AxialCenter.ToSingle());
            var now = game.World.GetState(source.BodyId);
            var a = WorldPoint(old, start);
            var b = WorldPoint(old, end);
            var c = WorldPoint(now, start);
            var d = WorldPoint(now, end);
            var min = Vector3.Min(Vector3.Min(a, b), Vector3.Min(c, d));
            var max = Vector3.Max(Vector3.Max(a, b), Vector3.Max(c, d));
            foreach (var target in targets)
            {
                if (target.Fighter == owner)
                {
                    continue;
                }

                pairs++;
                if (!Overlaps(min, max, target.Min, target.Max)
                    || (weapon is not null && !game.LiteWeaponCanTarget(weapon, target.Fighter, target.Part.Body)))
                {
                    continue;
                }

                clips++;
                var sweep = new LiteSweep(
                    Local(a, target.Before, target.BeforeInverse), Local(b, target.Before, target.BeforeInverse),
                    Local(c, target.After, target.AfterInverse), Local(d, target.After, target.AfterInverse));
                if (sweep.TryIntersect(target.Half, out var contact))
                {
                    hits++;
                    if (game.TryMakeLiteImpact(step, old, now, target.BeforeState, target.AfterState,
                        target.Part.Body.GridCenterLocal, first, last, contact, out var impact))
                    {
                        impacts.Add(impact);
                    }
                }
            }
        }
    }

    private static bool Overlaps(Vector3 min, Vector3 max, Vector3 otherMin, Vector3 otherMax)
        => min.X <= otherMax.X && min.Y <= otherMax.Y && min.Z <= otherMax.Z
            && max.X >= otherMin.X && max.Y >= otherMin.Y && max.Z >= otherMin.Z;

    private static Vector3 Along(int axis, float position) => axis == 0 ? new Vector3(position, 0, 0)
        : axis == 1 ? new Vector3(0, position, 0) : new Vector3(0, 0, position);

    private static Vector3 WorldPoint(BodyState pose, Vector3 point)
        => pose.Position + Vector3.Transform(point, pose.Orientation);

    private static FixVec3 Local(Vector3 point, Vector3 center, Quaternion inverse)
        => Quantize(Vector3.Transform(point - center, inverse));

    private static FixVec3 Quantize(Vector3 value)
        => new(Fix.FromSingle(value.X), Fix.FromSingle(value.Y), Fix.FromSingle(value.Z));

    private readonly record struct Target(Fighter Fighter, VoxelPart Part, BodyState BeforeState, BodyState AfterState,
        FixVec3 Half, Vector3 Before, Vector3 After,
        Quaternion BeforeInverse, Quaternion AfterInverse, Vector3 Min, Vector3 Max)
    {
        public static Target Create(Fighter fighter, VoxelPart part, BodyState before, BodyState after)
        {
            var gridHalf = part.Body.Grid.HalfExtents;
            var a = WorldPoint(before, part.Body.GridCenterLocal);
            var b = WorldPoint(after, part.Body.GridCenterLocal);
            var radius = new Vector3(gridHalf.Length());
            return new Target(fighter, part, before, after, Quantize(gridHalf), a, b,
                Quaternion.Conjugate(before.Orientation), Quaternion.Conjugate(after.Orientation),
                Vector3.Min(a, b) - radius, Vector3.Max(a, b) + radius);
        }
    }
}
