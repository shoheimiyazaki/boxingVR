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

    /// <summary>床の板（floor-*）の削れ・離れた塊・床の面の高さを時刻ごとに出す（床抜けの調べ）。</summary>
    [TestMethod]
    public void Probe_FloorBreaking()
    {
        var corners = new BoxingCorners("bout", s => new StationaryControl(Bots.BotCatalog.Create("swarmer", s)), s => new StationaryControl(Bots.BotCatalog.Create("champion", s)), VoxelGloves: true)
            with { Venue = VenueCatalog.Get("demolition") with { Starts = [[-4.5f, 0f, -1.2f], [-2.5f, 0f, -1.2f]] } };
        using var game = new BoxingGame(seed: 1, corners: corners);
        var venue = VenueCatalog.Get("demolition");
        var tiles = venue.Walls!.Select((w, i) => (w, i)).Where(t => t.w.Name.StartsWith("floor", StringComparison.Ordinal)).ToArray();
        var surface = game.Ring.SurfaceCenter;
        Console.WriteLine($"tiles {tiles.Length} cells {game.Walls[tiles[0].i].Body.Grid.FilledCount} each; balls {game.Swings.Count} mass {game.Swings[1].Mass:0} kg");
        for (var i = 0; i < (int)(40f / Dt); i++)
        {
            game.Step(default, Dt);
            if (i % 240 == 0)
            {
                var filled = string.Join(",", tiles.Select(t => game.Walls[t.i].Body.Grid.FilledCount));
                var s = game.Swings[1];
                var pieces = game.Weapons.Count(w => w.Kind == WeaponKind.Wall && w.IsPiece);
                                Console.WriteLine($"t {i * Dt:0} ball2 ({s.Center.X - surface.X:0.00},{s.Center.Y - surface.Y:0.00},{s.Center.Z - surface.Z:0.00}) v {s.Velocity.Length():0.0} tiles {filled} pieces {pieces} floor {string.Join(" ", tiles.Select(t => { var y = game.Terrain.Below(new Vector3(t.w.Center[0], 0f, t.w.Center[2]) + surface, 0.25f).Y - surface.Y; return float.IsNegativeInfinity(y) ? "gap" : y.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture); }))}");
            }
        }
    }

    /// <summary>床の板の留めを切ったあとの、板と体の高さの時間変化（床抜けの調べ）。</summary>
    [TestMethod]
    public void Probe_TileLetsGo()
    {
        var venue = VenueCatalog.Get("demolition");
        var idx = venue.Walls!.ToList().FindIndex(w => w.Name == "floor-x0-z1");
        var tile = venue.Walls![idx];
        var corners = new BoxingCorners("bout", s => new StationaryControl(Bots.BotCatalog.Create("swarmer", s)), s => new StationaryControl(Bots.BotCatalog.Create("champion", s)), VoxelGloves: true)
            with { Venue = venue with { Swings = [], Starts = [[tile.Center[0] - 0.2f, 0f, tile.Center[2]], [tile.Center[0] + 0.2f, 0f, tile.Center[2]]] } };
        using var game = new BoxingGame(seed: 1, corners: corners);
        var surface = game.Ring.SurfaceCenter;
        for (var i = 0; i < (int)(3.5f / Dt); i++)
        {
            if (i == (int)(1.5f / Dt))
            {
                Console.WriteLine($"release; has {game.World.HasConstraint(game.WallWelds[idx])}; removed {game.World.RemoveConstraint(game.WallWelds[idx])}");
            }

            game.Step(default, Dt);
            if (i % 60 == 0)
            {
                var st = game.World.GetState(game.Walls[idx].Body.BodyId);
                Console.WriteLine($"t {i * Dt:0.00} tile y {st.Position.Y - surface.Y:0.00} v {st.LinearVelocity.Y:0.00} chest {game.Player.ChestPosition.Y - surface.Y:0.00} {game.Cpu.ChestPosition.Y - surface.Y:0.00}");
            }
        }
    }

    /// <summary>解体現場の壁と床が 40 秒で失うセルと離れた塊の数（材料・折れの式を変える前後で、壁の崩れ方がどれだけ変わるかを見る）。</summary>
    [TestMethod]
    public void Probe_HowMuchTheSiteBreaks()
    {
        var corners = new BoxingCorners("bout", s => new StationaryControl(Bots.BotCatalog.Create("swarmer", s)), s => new StationaryControl(Bots.BotCatalog.Create("champion", s)), VoxelGloves: true)
            with { Venue = VenueCatalog.Get("demolition") with { Starts = [[-4.5f, 0f, -1.2f], [-2.5f, 0f, -1.2f]] } };
        for (var seed = 1; seed <= 4; seed++)
        {
            using var game = new BoxingGame(seed: seed, corners: corners);
            var before = game.Walls.Select(w => w.Body.Grid.FilledCount).ToArray();
            for (var i = 0; i < (int)(40f / Dt); i++)
            {
                game.Step(default, Dt);
            }

            var lost = game.Walls.Select((w, i) => before[i] - w.Body.Grid.FilledCount).ToArray();
            Console.WriteLine($"seed {seed}: lost {lost.Sum()} of {before.Sum()} cells ({string.Join(",", lost)}), pieces {game.Weapons.Count(w => w.Kind == WeaponKind.Wall && w.IsPiece)}");
        }
    }
}
