using System.Diagnostics;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>駅のホーム（段 S2）の最初の実験: キネマティックな重い電車と関節でつながった体の接触で、計算が暴れないか・重くならないか（通常の実行から外す）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class StationProbeTests
{
    private const float Dt = 1f / 240f;

    private static BoxingCorners Standing(Venue venue) =>
        new BoxingCorners("bout", s => new StationaryControl(Bots.BotCatalog.Create("swarmer", s)), s => new StationaryControl(Bots.BotCatalog.Create("champion", s)), VoxelGloves: true) with { Venue = venue };

    /// <summary>線路の上（電車の通り道）に立たせて轢かせる。部位の速さの最大・体の行き先・衝撃・歩の時間（平均・p99・最大）を出す。</summary>
    [TestMethod]
    [DataRow(true, "track")]
    [DataRow(false, "track-no-train")]
    [DataRow(true, "niche")]
    public void Probe_TrainHitsStandingBodies(bool train, string where)
    {
        var station = VenueCatalog.Get("station");
        var venue = station with
        {
            Starts = where == "niche" ? [[-3.5f, -0.75f, -1.0f], [-2.0f, -0.75f, -1.0f]] : [[-2.0f, -1.1f, 2.6f], [0.0f, -1.1f, 2.6f]],
            Trains = train ? [station.Trains![0] with { FirstAt = 4f }] : null,
        };
        using var game = new BoxingGame(seed: 1, corners: Standing(venue));
        var times = new List<double>();
        var maxPart = 0f;
        var nan = false;
        for (var i = 0; i < (int)(14f / Dt); i++)
        {
            var t0 = Stopwatch.GetTimestamp();
            game.Step(default, Dt);
            times.Add(Stopwatch.GetElapsedTime(t0).TotalMilliseconds);
            foreach (var impact in game.TrainImpacts)
            {
                Console.WriteLine($"t {i * Dt:0.000} IMPACT {impact.Victim.Name} {impact.Part} {impact.Energy:0} J, dv {impact.DeltaSpeed:0.0}");
            }

            foreach (var f in game.AllFighters)
            {
                foreach (var id in f.AllParts)
                {
                    var s = game.World.GetState(id);
                    if (!float.IsFinite(s.Position.X) || !float.IsFinite(s.LinearVelocity.X)) { nan = true; }
                    maxPart = MathF.Max(maxPart, s.LinearVelocity.Length());
                }
            }

            if (i % 30 == 0)
            {
                var v = game.Trains.Count > 0 ? game.Trains[0] : default;
                Console.WriteLine($"t {i * Dt:0.00} train {(game.Trains.Count > 0 ? $"x {v.Center.X:0.0} run {v.Running} cue {v.Cue}" : "-")} | red {game.AllFighters[0].CenterOfMass:0.0} dead {game.AllFighters[0].IsDead} | blue {game.AllFighters[1].CenterOfMass:0.0} dead {game.AllFighters[1].IsDead} | maxPart {maxPart:0.0}");
            }
        }

        times.Sort();
        Console.WriteLine($"{where} train={train}: nan {nan} maxPartSpeed {maxPart:0.0} step ms mean {times.Average():0.000} p99 {times[(int)(times.Count * 0.99)]:0.000} max {times[^1]:0.000}");
    }
}

/// <summary>ボットが電車をよけるか: 同じ場所（段の下の通り道の端）から、ボット・動かない相手のそれぞれで、電車が通り過ぎるまでの衝撃と、電車が来たときの Z（通り道の外 Z &lt; 1.75 + 2.7）を出す。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class StationDodgeProbeTests
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    [DataRow("station-ramp", true)]
    [DataRow("station-ramp", false)]
    [DataRow("station-track", true)]
    [DataRow("station-track", false)]
    public void Probe_BotsVersusDummies(string venueId, bool bots)
    {
        foreach (var seed in new[] { 1, 2, 3, 4 })
        {
            var venue = VenueCatalog.Get(venueId);
            var corners = bots
                ? Bots.BotCatalog.Corners("swarmer") with { RedBotStyle = Bots.BotCatalog.Style("champion"), Venue = venue }
                : new BoxingCorners("bout", s => new StationaryControl(Bots.BotCatalog.Create("swarmer", s)), s => new StationaryControl(Bots.BotCatalog.Create("champion", s)), VoxelGloves: true) with { Venue = venue };
            using var game = new BoxingGame(seed: seed, corners: corners);
            var energy = 0f;
            var zAtFront = new float[2];
            var captured = false;
            var minZ = new float[] { 99f, 99f };
            for (var i = 0; i < (int)(16f / Dt); i++)
            {
                game.Step(default, Dt);
                foreach (var impact in game.TrainImpacts) { energy += impact.Energy; }
                if (game.Trains.Count > 0 && game.Trains[0].Running && game.Trains[0].Center.X > -12f && !captured)
                {
                    captured = true;
                    for (var f = 0; f < 2; f++) { zAtFront[f] = game.AllFighters[f].CenterOfMass.Z - game.Ring.SurfaceCenter.Z; }
                }

                for (var f = 0; f < 2; f++) { minZ[f] = MathF.Min(minZ[f], game.AllFighters[f].CenterOfMass.Z - game.Ring.SurfaceCenter.Z); }
            }

            Console.WriteLine($"{venueId} bots={bots} seed {seed}: train energy {energy:0} J, relZ when train near [{zAtFront[0]:0.00}, {zAtFront[1]:0.00}], min relZ [{minZ[0]:0.00}, {minZ[1]:0.00}], dead [{game.AllFighters[0].IsDead}, {game.AllFighters[1].IsDead}]");
        }
    }
}
