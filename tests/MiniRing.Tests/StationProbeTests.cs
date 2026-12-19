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
