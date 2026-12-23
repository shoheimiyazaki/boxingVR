using System.Numerics;
using Aigis.Physics;
using Aigis.Physics.Voxels;
using MiniRing.Venues;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>会場の物が、どれだけ止まっているか（docs/plans/PERF_IMPROVEMENT_PLAN.md P2 の下調べ）。通常の実行から外す。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class PropRestProbeTests
{
    /// <summary>誰も持っていない物について、5 秒ごとに: Bepu で眠っている数・速さ・1 秒の間に最も遠い点が動いた量・触れうる組の数と、そのうち両方が眠っている組。</summary>
    [TestMethod]
    [DataRow("restaurant")]
    [DataRow("demolition")]
    public void Probe_HowStill(string venueId)
    {
        var venue = VenueCatalog.Get(venueId);
        if (venue.Crowd is not null) { venue = venue with { Crowd = [] }; }
        var corners = Bots.BotCatalog.Corners("swarmer") with { RedBotStyle = Bots.BotCatalog.Style("champion"), Venue = venue };
        using var game = new BoxingGame(seed: 1, corners: corners);
        var past = new Dictionary<Weapon, BodyState>();
        for (var i = 0; i < 60 * 30; i++)
        {
            game.Step(default, 1f / 60f);
            if (i % 60 != 0) { continue; }
            var loose = game.Weapons.Where(w => !Weapon.IsWorn(w.Kind) && game.WielderOf(w) is null).ToList();
            var states = loose.ToDictionary(w => w, w => game.World.GetState(w.Body.BodyId));
            if (i % 300 == 0 || i == 60)
            {
                var (pairs, bothAsleep, bothStill) = (0, 0, 0);
                bool Still(Weapon w) => past.TryGetValue(w, out var p) && Moved(w, p, states[w]) < 0.001f;
                for (var a = 0; a < loose.Count; a++)
                {
                    for (var b = a + 1; b < loose.Count; b++)
                    {
                        if (!loose[a].Grids.Any(ga => loose[b].Grids.Any(gb => VoxelContact.MayTouch(ga, states[loose[a]], gb, states[loose[b]], 0.02817f)))) { continue; }
                        pairs++;
                        if (!states[loose[a]].Awake && !states[loose[b]].Awake) { bothAsleep++; }
                        if (Still(loose[a]) && Still(loose[b])) { bothStill++; }
                    }
                }

                Console.WriteLine($"t {i / 60}: loose {loose.Count} asleep {states.Values.Count(s => !s.Awake)} still(1mm/s) {loose.Count(Still)} pairs {pairs} bothAsleep {bothAsleep} bothStill {bothStill}");
                foreach (var g in loose.GroupBy(w => w.Kind))
                {
                    var speeds = g.Select(w => states[w].LinearVelocity.Length()).Order().ToList();
                    var spins = g.Select(w => states[w].AngularVelocity.Length()).Order().ToList();
                    var moved = g.Where(past.ContainsKey).Select(w => Moved(w, past[w], states[w]) * 1000f).Order().ToList();
                    Console.WriteLine($"   {g.Key} n {g.Count()} asleep {g.Count(w => !states[w].Awake)} v50 {speeds[speeds.Count / 2]:0.000} vmax {speeds[^1]:0.000} w50 {spins[spins.Count / 2]:0.00} wmax {spins[^1]:0.00} moved mm/s 50% {(moved.Count > 0 ? moved[moved.Count / 2] : -1):0.00} max {(moved.Count > 0 ? moved[^1] : -1):0.00}");
                }
            }

            past = states;
        }
    }

    private static float Moved(Weapon w, BodyState before, BodyState now)
    {
        var turn = Quaternion.Normalize(now.Orientation * Quaternion.Conjugate(before.Orientation));
        var angle = 2f * MathF.Asin(MathF.Min(1f, new Vector3(turn.X, turn.Y, turn.Z).Length()));
        var radius = w.Body.Grid.HalfExtents.Length();
        return Vector3.Distance(before.Position, now.Position) + angle * radius;
    }
}
