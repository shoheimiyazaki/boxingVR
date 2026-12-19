using System.Numerics;
using MiniRing.Venues;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>床の物が浮いて回る不具合の調べ（2026-12-19、ユーザーの報告: 折れた剣・レストランの皿）。通常の実行から外す。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class FloatingPropProbeTests
{
    private const float Dt = 1f / 60f;

    /// <summary>刀どうしの試合: 誰も握っていない物（折れた刃・落ちた刀）が、止まったまま回っている（浮いて回る）フレームの数。</summary>
    [TestMethod]
    public void Probe_BrokenSwords()
    {
        var corners = BoxingCorners.Default with
        {
            Player = Bots.SwordBot.Basic, Cpu = Bots.SwordBot.Basic,
            PlayerWeapon = WeaponKind.Katana, CpuWeapon = WeaponKind.Katana,
            PlayerTwoHanded = true, CpuTwoHanded = true,
        };
        var spinning = 0;
        var loose = 0;
        var maxSpin = 0f;
        for (var seed = 1; seed <= 4; seed++)
        {
            using var game = new BoxingGame(seed: seed, corners: corners);
            for (var frame = 0; frame < 60 * 60; frame++)
            {
                game.Step(default, 1f / 60f);
                foreach (var w in game.Weapons)
                {
                    if (game.WielderOf(w) is not null || Weapon.IsWorn(w.Kind)) { continue; }
                    loose++;
                    var st = game.World.GetState(w.Body.BodyId);
                    var spin = st.AngularVelocity.Length();
                    if (spin > 6f && st.LinearVelocity.Length() < 0.5f)
                    {
                        spinning++;
                        maxSpin = MathF.Max(maxSpin, spin);
                        Console.WriteLine($"  seed {seed} t {frame / 60f:0.00} {w.Kind}{(w.IsPiece ? " piece" : "")} y {st.Position.Y - game.Ring.SurfaceCenter.Y:0.000} v {st.LinearVelocity} w {st.AngularVelocity} cells {w.Body.Grid.FilledCount} mass {game.World.GetMass(w.Body.BodyId):0.000}");
                    }
                }
            }
        }

        Console.WriteLine($"loose object-frames {loose}, spinning in place {spinning}, max spin {maxSpin:0.0}");
    }

    /// <summary>机 1 つと皿 1 枚（と物どうしの組だけ）: 歩ごとの皿の高さ・速さ・回り。</summary>
    [TestMethod]
    [DataRow("plate", 0.762f)]
    [DataRow("cup", 0.80f)]
    [DataRow("cupUpright", 0.80f)]
    [DataRow("plate", 0.10f)]
    [DataRow("group", 0.8f)]
    [DataRow("noChairs", 0.8f)]
    public void Probe_OnePropOnATable(string kind, float y)
    {
        var baseVenue = VenueCatalog.Get("restaurant");
        var venue = baseVenue with { Props = [new VenueProp("table", [0f, 0.38f, 2.6f]), kind == "cup" ? new VenueProp("cup", [0.05f, y, 2.62f], 0f, 90f) : new VenueProp(kind == "cupUpright" ? "cup" : kind, [0.05f, y, 2.62f])], Crowd = [], Starts = [[-4f, 0f, -1f], [-2f, 0f, -1f]] };
        if (y < 0.5f) { venue = venue with { Props = [new VenueProp(kind, [0.05f, y, 2.62f])] }; }
        if (kind == "group")
        {
            venue = venue with { Props = [new VenueProp("table", [0f, 0.38f, 2.6f]), new VenueProp("chair", [-0.62f, 0.43f, 2.6f], 90f, 90f), new VenueProp("chair", [0.62f, 0.43f, 2.6f], -90f, 90f),
                new VenueProp("plate", [-0.18f, 0.762f, 2.48f]), new VenueProp("plate", [0.18f, 0.762f, 2.72f]), new VenueProp("cup", [0.15f, 0.8f, 2.4f], 0f, 90f)] };
        }
        else if (kind == "noChairs")
        {
            venue = venue with { Props = [new VenueProp("table", [0f, 0.38f, 2.6f]),
                new VenueProp("plate", [-0.18f, 0.762f, 2.48f]), new VenueProp("plate", [0.18f, 0.762f, 2.72f]), new VenueProp("cup", [0.15f, 0.8f, 2.4f], 0f, 90f)] };
        }
        var corners = new BoxingCorners("bout", s => new StationaryControl(Bots.BotCatalog.Create("swarmer", s)), s => new StationaryControl(Bots.BotCatalog.Create("champion", s)), VoxelGloves: true) with { Venue = venue };
        using var game = new BoxingGame(seed: 1, corners: corners);
        var floor = game.Ring.SurfaceCenter.Y;
        var prop = game.Weapons.First(w => w.Kind == (kind is "cup" or "cupUpright" ? WeaponKind.Cup : WeaponKind.Plate));
        var frame = Environment.GetEnvironmentVariable("PROBE_DT") == "60" ? 1f / 60f : 1f / 240f;
        for (var i = 0; i < (int)(4f / frame); i++)
        {
            game.Step(default, frame);
            var st = game.World.GetState(prop.Body.BodyId);
            if (i % 12 == 0 || st.AngularVelocity.Length() > 3f && i % 4 == 0)
            {
                foreach (var o in game.Weapons.Where(o => o != prop && !Weapon.IsWorn(o.Kind) && game.World.GetState(o.Body.BodyId).AngularVelocity.Length() > 3f))
                {
                    Console.WriteLine($"  other {o.Kind} y {game.World.GetState(o.Body.BodyId).Position.Y - floor:0.000} w {game.World.GetState(o.Body.BodyId).AngularVelocity.Length():0.0}");
                }

                Console.WriteLine($"step {i} {prop.Kind} y {st.Position.Y - floor:0.0000} vy {st.LinearVelocity.Y:0.000} vxz {new Vector2(st.LinearVelocity.X, st.LinearVelocity.Z).Length():0.000} w {st.AngularVelocity.Length():0.00} up {Vector3.Transform(Vector3.UnitY, st.Orientation).Y:0.000}");
            }
        }
    }

    [TestMethod]
    [DataRow("restaurant", true)]
    [DataRow("restaurant", false)]
    public void Probe_FreeObjects(string venueId, bool fight)
    {
        var venue = VenueCatalog.Get(venueId);
        if (Environment.GetEnvironmentVariable("PROBE_CROWD") == "0") { venue = venue with { Crowd = [] }; }
        var corners = fight
            ? Bots.BotCatalog.Corners("swarmer") with { RedBotStyle = Bots.BotCatalog.Style("champion"), Venue = venue }
            : new BoxingCorners("bout", s => new StationaryControl(Bots.BotCatalog.Create("swarmer", s)), s => new StationaryControl(Bots.BotCatalog.Create("champion", s)), VoxelGloves: true) with { Venue = venue };
        using var game = new BoxingGame(seed: 1, corners: corners);
        var floor = game.Ring.SurfaceCenter.Y;
        var reported = new HashSet<Weapon>();
        for (var i = 0; i < (int)(40f / Dt); i++)
        {
            game.Step(default, Dt);
            if (Environment.GetEnvironmentVariable("PROBE_TRACK") == "1" && i % (int)(1f / Dt) == 0)
            {
                foreach (var c in game.Weapons.Where(c => c.Kind == WeaponKind.Cup))
                {
                    var cs = game.World.GetState(c.Body.BodyId);
                    Console.WriteLine($"  track t {i * Dt:0} cup#{game.Weapons.ToList().IndexOf(c)} p {cs.Position - new Vector3(0, floor, 0)} v {cs.LinearVelocity.Length():0.00} w {cs.AngularVelocity.Length():0.0}");
                }
            }

            foreach (var w in game.Weapons)
            {
                if (game.WielderOf(w) is not null || Weapon.IsWorn(w.Kind)) { continue; }
                var st = game.World.GetState(w.Body.BodyId);
                var spin = st.AngularVelocity.Length();
                if (spin > 6f && st.LinearVelocity.Length() < 0.5f && (i % 30 == 0 || reported.Add(w)))
                {
                    Console.WriteLine($"t {i * Dt:0.00} {w.Kind}{(w.IsPiece ? " piece" : "")} y {st.Position.Y - floor:0.000} v {st.LinearVelocity.Length():0.00} vy {st.LinearVelocity.Y:0.00} spin {spin:0.0} w {st.AngularVelocity} mass {game.World.GetMass(w.Body.BodyId):0.000} cells {w.Body.Grid.FilledCount} half {w.Body.Grid.HalfExtents}");
                }
            }
        }
    }
}
