using System.Numerics;
using MiniRing.Venues;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>解体現場（段 S1c）の調べ: 鉄球の振れ・エネルギー・壁のセルの減り方を時刻ごとに出す（通常の実行から外す）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class DemolitionProbeTests
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    public void Probe_SwingAndWalls()
    {
        var corners = new BoxingCorners("bout", s => new StationaryControl(Bots.BotCatalog.Create("swarmer", s)), s => new StationaryControl(Bots.BotCatalog.Create("champion", s)), VoxelGloves: true)
            with { Venue = VenueCatalog.Get("demolition") with { Starts = [[-4.5f, 0f, -1.2f], [-2.5f, 0f, -1.2f]] } };
        using var game = new BoxingGame(seed: 1, corners: corners);
        var cells0 = game.Walls.Select(w => w.Body.Grid.FilledCount).ToArray();
        Console.WriteLine($"ball mass {game.Swings[0].Mass:0} kg, wall cells {string.Join(",", cells0)} start {game.Swings[0].Swing.StartCenter} pivot {game.Swings[0].Pivot} ball {game.Swings[0].Center} surface {game.Ring.SurfaceCenter}");
        foreach (var w in game.Walls) { Console.WriteLine($"wall at {game.World.GetState(w.Body.BodyId).Position}"); }
        var maxSpeed = 0f;
        for (var i = 0; i < (int)(60f / Dt); i++)
        {
            game.Step(default, Dt);
            var s = game.Swings[0];
            if (s.Velocity.Length() > maxSpeed) { maxSpeed = s.Velocity.Length(); Console.WriteLine($"  new max {maxSpeed:0.00} at {i * Dt:0.000}"); }
            if (i % 48 == 0)
            {
                var pieces = game.Weapons.Count(w => w.Kind == WeaponKind.Wall && w.IsPiece);
                Console.WriteLine($"t {i * Dt:0.0} ball ({s.Center.X:0.00},{s.Center.Y:0.00},{s.Center.Z:0.00}) v {s.Velocity.Length():0.00} E {s.Energy:0} J walls {string.Join(",", game.Walls.Select(w => w.Body.Grid.FilledCount))} pieces {pieces}");
            }
        }

        Console.WriteLine($"max ball speed {maxSpeed:0.00}");
    }

    /// <summary>動画と同じ試合（champion 対 swarmer、種 1）: 切断・骨折の時刻と鉄球からの距離、足場から落ちた時刻、鉄球が体に近づいた時刻。</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Probe_BoutNearBall(bool underPath)
    {
        var venue = VenueCatalog.Get("demolition");
        if (underPath) { venue = venue with { Starts = [[1.6f, 0f, 0.6f], [2.8f, 0f, 0.6f]] }; }
        var corners = Bots.BotCatalog.Corners("swarmer") with { RedBotStyle = Bots.BotCatalog.Style("champion"), Venue = venue };
        using var game = new BoxingGame(seed: 1, corners: corners);
        var near = new int[2];
        var fell = new bool[2];
        for (var i = 0; i < (int)(60f / Dt); i++)
        {
            game.Step(default, Dt);
            var s = game.Swings[0];
            var t = i * Dt;
            foreach (var sv in game.RecentSevers)
            {
                Console.WriteLine($"t {t:0.00} SEVER {sv.Victim?.Name} at {sv.Position} ball {Vector3.Distance(sv.Position, s.Center) - s.Radius:0.00} m, v {s.Velocity.Length():0.0}");
                foreach (var w in game.Weapons)
                {
                    var st = game.World.GetState(w.Body.BodyId);
                    if (Vector3.Distance(st.Position, sv.Position) < 1.2f) { Console.WriteLine($"   near {w.Kind} piece {w.IsPiece} held {game.WielderOf(w)?.Name} at {st.Position} v {st.LinearVelocity.Length():0.0} cells {w.Body.Grid.FilledCount}"); }
                }

                var vf = sv.Victim!;
                Console.WriteLine($"   victim chest {vf.ChestPosition} v {vf.ChestVelocity.Length():0.0}");
            }

            foreach (var b in game.BrokenBones)
            {
                Console.WriteLine($"t {t:0.00} BONE {b.Victim.Name} {b.Part} {b.Source} ball {Vector3.Distance(b.Position, s.Center) - s.Radius:0.00}");
            }

            for (var k = 0; k < 2; k++)
            {
                var f = k == 0 ? game.Player : game.Cpu;
                var chest = f.ChestPosition;
                var d = MathF.Min(Vector3.Distance(chest, s.Center), Vector3.Distance(game.World.GetState(f.Parts.Pelvis).Position, s.Center)) - s.Radius;
                if (d < 0.3f) { near[k]++; if (near[k] % 24 == 1) { Console.WriteLine($"t {t:0.00} {f.Name} NEAR ball {d:0.00} m v {s.Velocity.Length():0.0}"); } }
                if (!fell[k] && chest.Y < game.Ring.SurfaceCenter.Y - 0.5f) { fell[k] = true; Console.WriteLine($"t {t:0.00} {f.Name} FELL at {chest}"); }
                if (fell[k] && chest.Y > game.Ring.SurfaceCenter.Y + 0.5f) { fell[k] = false; }
            }
        }

        Console.WriteLine($"near steps red {near[0]} blue {near[1]}");
    }
}
