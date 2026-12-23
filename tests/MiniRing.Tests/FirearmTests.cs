using System.Numerics;
using Aigis.Foundation.Voxels;
using MiniRing.Bots;
using MiniRing.Materials;
using MiniRing.Replay;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 銃（docs/FIREARMS.md）: 弾は質量と速さを持つ物として飛び、材質の値で止まる・抜ける・跳ねる。反動は等しく逆向き。期待値は物理の不変量と同じビルドの中の比べ（金型を持たない）。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class FirearmTests
{
    private const float Dt = 1f / 240f;
    private static readonly WeaponKind[] Guns = [WeaponKind.Pistol, WeaponKind.Shotgun, WeaponKind.SubmachineGun];

    /// <summary>構えて狙い、撃ち、込める入力元（gunlab と同じ手順）。</summary>
    private sealed class Shooter(float fireFrom = 1.5f, bool unload = false) : IFighterControl
    {
        private float _time;

        public GunHandling Handling { get; } = new();

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            _time += dt;
            if (sense.SelfFirearm is not { } gun)
            {
                return new StandGuard().Read(sense, dt);
            }

            var reload = GunHandling.Empty(gun) || Handling.Reloading != GunHandling.Stage.None || (unload && _time > 1f && _time < 1.1f);
            return Handling.Drive(sense, gun, new GunIntent(sense.OpponentChest, _time > fireFrom, reload), Vector3.Zero, (sense.OpponentChest - sense.Self.Origin) with { Y = 0f }, dt);
        }
    }

    private static BoxingGame Match(WeaponKind gun, Shooter shooter, int seed = 1) =>
        new(seed: seed, corners: new BoxingCorners("champion", _ => new StandGuard(), _ => shooter, PlayerWeapon: gun, PlayerTwoHanded: true, Referee: false));

    private static BoxingGame Quiet() => new(seed: 1, corners: new BoxingCorners("champion", _ => new StandGuard(), _ => new StandGuard()));

    [TestMethod]
    public void Depth_GrowsWithSpeed_AndShrinksWithStrength()
    {
        var bullet = FirearmSpec.For(WeaponKind.Pistol).Projectile;
        var last = 0f;
        for (var v = 100f; v <= 500f; v += 50f)
        {
            var depth = Ballistics.StoppingDepth(bullet, v, MaterialTable.Muscle);
            Assert.IsGreaterThan(last, depth, "a faster bullet goes deeper");
            last = depth;
        }

        float At(VoxelMechanics m) => Ballistics.StoppingDepth(bullet, 360f, m);
        Assert.IsGreaterThan(At(MaterialTable.Bone), At(MaterialTable.Muscle));
        Assert.IsGreaterThan(At(MaterialTable.Concrete), At(MaterialTable.Bone));
        Assert.IsGreaterThan(At(MaterialTable.Iron), At(MaterialTable.Concrete));
        Assert.IsTrue(At(MaterialTable.Muscle) is > 0.3f and < 0.9f, $"a 9 mm goes 0.3-0.9 m into tissue: {At(MaterialTable.Muscle):0.00} m");
    }

    [TestMethod]
    public void Through_DoesNotDependOnHowTheWayIsCut()
    {
        var bullet = FirearmSpec.For(WeaponKind.Pistol).Projectile;
        var whole = Ballistics.Through(bullet, bullet.Area, 360f, MaterialTable.Muscle, 0.2f).Speed;
        var speed = 360f;
        for (var i = 0; i < 20; i++)
        {
            speed = Ballistics.Through(bullet, bullet.Area, speed, MaterialTable.Muscle, 0.01f).Speed;
        }

        Assert.AreEqual(whole, speed, 0.05f);
    }

    [TestMethod]
    public void Ricochet_IsFromTheAngleAndTheHardness()
    {
        var bullet = FirearmSpec.For(WeaponKind.Pistol).Projectile;
        bool Skips(float degrees, VoxelMechanics m) => Ballistics.Ricochets(bullet, bullet.Area, 360f * MathF.Sin(degrees * MathF.PI / 180f), m);
        Assert.IsTrue(Skips(5f, MaterialTable.Iron), "a grazing bullet skips off steel");
        Assert.IsFalse(Skips(80f, MaterialTable.Muscle), "a square hit enters flesh");
        for (var a = 1f; a < 90f; a += 1f)
        {
            Assert.IsTrue(!Skips(a, MaterialTable.Muscle) || Skips(a, MaterialTable.Iron), "wherever flesh turns a bullet, steel does too");
        }

        var bounced = Ballistics.Bounce(new Vector3(300f, -50f, 0f), Vector3.UnitY);
        Assert.IsTrue(bounced.Y > 0f && bounced.Length() < new Vector3(300f, -50f, 0f).Length(), "it leaves the surface, slower");
    }

    [TestMethod]
    public void Guns_AreOnePieceEach_AndWeighLikeGuns()
    {
        foreach (var kind in Guns)
        {
            var grid = Weapon.Build(kind);
            var pieces = Pieces(grid);
            Assert.HasCount(1, pieces, $"{kind}: {string.Join(" / ", pieces)}: every cell is joined to the rest (loose cells would fall off)");
            var firearm = new Firearm(kind, grid);
            Assert.IsTrue(firearm.BarrelIntact(grid), $"{kind}: a new barrel is whole");
        }

        Assert.IsTrue(Weapon.MassOf(WeaponKind.Pistol) is > 0.7f and < 1.4f, $"{Weapon.MassOf(WeaponKind.Pistol):0.00} kg");
        Assert.IsTrue(Weapon.MassOf(WeaponKind.Shotgun) is > 2.8f and < 4.2f, $"{Weapon.MassOf(WeaponKind.Shotgun):0.00} kg");
        Assert.IsTrue(Weapon.MassOf(WeaponKind.SubmachineGun) is > 2.5f and < 4f, $"{Weapon.MassOf(WeaponKind.SubmachineGun):0.00} kg");

        static List<string> Pieces(VoxelGrid grid)
        {
            var (nx, ny, nz) = grid.Dimensions;
            var seen = new bool[grid.CellCount];
            var pieces = new List<string>();
            var queue = new Queue<int>();
            for (var i = 0; i < seen.Length; i++)
            {
                if (seen[i] || grid.MaterialAt(i) == 0)
                {
                    continue;
                }

                var (cx, cy, cz) = grid.Coordinates(i);
                var cells = 0;
                seen[i] = true;
                queue.Enqueue(i);
                while (queue.Count > 0)
                {
                    var (x, y, z) = grid.Coordinates(queue.Dequeue());
                    cells++;
                    foreach (var (dx, dy, dz) in new[] { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1) })
                    {
                        var (ax, ay, az) = (x + dx, y + dy, z + dz);
                        if (ax >= 0 && ay >= 0 && az >= 0 && ax < nx && ay < ny && az < nz && grid.Index(ax, ay, az) is var n && !seen[n] && grid.MaterialAt(n) != 0)
                        {
                            seen[n] = true;
                            queue.Enqueue(n);
                        }
                    }
                }

                pieces.Add($"{cells} cells from {grid.CellCenter(cx, cy, cz):0.000}");
            }

            return pieces;
        }
    }

    [TestMethod]
    [DataRow(WeaponKind.Pistol)]
    [DataRow(WeaponKind.Shotgun)]
    [DataRow(WeaponKind.SubmachineGun)]
    public void Recoil_IsWhatLeavesTheMuzzle(WeaponKind kind)
    {
        using var game = Quiet();
        var gun = game.AddWeapon(kind, new Vector3(0f, 4f, 0f), Quaternion.Identity); // 誰も握っていない銃
        var mass = game.World.GetMass(gun.Body.BodyId);
        var before = game.World.GetState(gun.Body.BodyId).LinearVelocity;
        game.Discharge(gun, gun.Firearm!, shooter: null);
        var kick = (game.World.GetState(gun.Body.BodyId).LinearVelocity - before) * mass;
        var spec = gun.Firearm!.Spec;
        Assert.AreEqual(spec.Pellets, game.BulletsInFlight);
        Assert.AreEqual(spec.RecoilImpulse, kick.Length(), 0.02f * spec.RecoilImpulse, "equal and opposite to the shot and its gas");
        Assert.IsTrue(kick.Y > 0f, "backwards: the muzzle is the gun's −Y");
    }

    [TestMethod]
    public void ThinPlate_IsNeverSkipped()
    {
        // 1 歩に 1.5 m 進む弾が、厚さ 3 cm ほどの物（ナックルの幅）を、どの距離に置いても飛ばさない。
        using var game = Quiet();
        for (var k = 0; k < 24; k++)
        {
            var gun = game.AddWeapon(WeaponKind.Pistol, new Vector3(0f, 5f, 0f), Quaternion.Identity);
            var muzzle = Vector3.Transform(gun.Firearm!.Spec.Muzzle, gun.Body.GridToWorld());
            var target = game.AddWeapon(WeaponKind.Bat, muzzle + new Vector3(0f, -0.4f - (0.11f * k), 0f), Quaternion.Identity); // 弾の道を横切るバット（太い所の半径 3.3 cm）
            game.Discharge(gun, gun.Firearm, null);
            var hit = false;
            for (var i = 0; i < 6 && !hit; i++)
            {
                game.Step(default, Dt);
                hit = game.BulletHits.Any(h => h.Victim is null && h.Material == BoxerAnatomy.Wood);
            }

            Assert.IsTrue(hit, $"a bat {0.4f + (0.11f * k):0.00} m from the muzzle is hit");
            game.World.MakeKinematic(gun.Body.BodyId);
            game.World.SetKinematicPose(gun.Body.BodyId, new Vector3(30f + k, 50f, 0f), Quaternion.Identity);
            game.World.MakeKinematic(target.Body.BodyId);
            game.World.SetKinematicPose(target.Body.BodyId, new Vector3(30f + k, 60f, 0f), Quaternion.Identity);
        }
    }

    [TestMethod]
    [DataRow(WeaponKind.Pistol)]
    [DataRow(WeaponKind.Shotgun)]
    [DataRow(WeaponKind.SubmachineGun)]
    public void Shooter_AimsFiresAndHitsTheOpponent(WeaponKind kind)
    {
        using var game = Match(kind, new Shooter());
        var (shots, hits) = (0, 0);
        for (var i = 0; i < 3 * 240; i++)
        {
            game.Step(default, Dt);
            shots += game.Shots.Count;
            hits += game.BulletHits.Count(h => h.Victim == game.Cpu);
        }

        Assert.IsGreaterThan(1, shots, "it fires more than once (the next round is chambered)");
        Assert.IsGreaterThan(0, hits, "and the rounds reach the opponent");
        Assert.IsGreaterThan(0f, game.Cpu.BloodLoss, "the wounds bleed");
    }

    [TestMethod]
    [DataRow(WeaponKind.Pistol)]
    [DataRow(WeaponKind.Shotgun)]
    [DataRow(WeaponKind.SubmachineGun)]
    public void Reload_IsDoneByTheHand(WeaponKind kind)
    {
        // 撃たずに込め直す: 弾倉を落とす → 腰から取る → 差す。散弾は 1 発ずつ。
        using var game = Match(kind, new Shooter(fireFrom: 100f));
        for (var i = 0; i < 240; i++)
        {
            game.Step(default, Dt);
        }

        var firearm = game.Weapons.Single(w => w.Firearm is not null).Firearm!;
        firearm.Rounds = 0;
        firearm.Chambered = false;
        var events = new List<FirearmEventKind>();
        for (var i = 0; i < 8 * 240 && !(firearm.Chambered && firearm.Rounds > 0); i++)
        {
            game.Step(default, Dt);
            events.AddRange(game.FirearmEvents.Select(e => e.Kind));
        }

        Assert.IsTrue(firearm.Chambered, $"ready to fire again: {string.Join(", ", events)}");
        Assert.IsTrue(events.Contains(FirearmEventKind.Grab) && events.IndexOf(FirearmEventKind.Grab) < events.IndexOf(kind == WeaponKind.Shotgun ? FirearmEventKind.RoundIn : FirearmEventKind.MagazineIn),
            "taken from the pouch before it goes in");
        if (kind != WeaponKind.Shotgun)
        {
            Assert.IsLessThan(events.IndexOf(FirearmEventKind.MagazineIn), events.IndexOf(FirearmEventKind.MagazineOut), "the old magazine leaves first");
        }
    }

    [TestMethod]
    [DataRow(WeaponKind.Shotgun)]
    [DataRow(WeaponKind.SubmachineGun)]
    public void SameSeed_SameMatch(WeaponKind kind)
    {
        ulong Play(int seed)
        {
            using var game = Match(kind, new Shooter(), seed);
            var shots = 0;
            for (var i = 0; i < 4 * 240; i++)
            {
                game.Step(default, Dt);
                shots += game.Shots.Count;
            }

            Assert.IsGreaterThan(0, shots, "a match without a shot says nothing about the spread");
            return game.StateChecksum();
        }

        Assert.AreEqual(Play(3), Play(3));
        Assert.AreNotEqual(Play(3), Play(4), "the spread is drawn from the match's seed");
    }

    [TestMethod]
    public void Command_SurvivesTheRecording()
    {
        var command = new FighterCommand(Vector3.UnitX, Vector3.UnitZ, new HandCommand(Vector3.One, true), new HandCommand(Vector3.Zero, false), Firearm: new FirearmCommand(1f, true, false, 0.5f));
        using var game = new BoxingGame(corners: BotCatalog.Corners("boxer") with { ExternalBlue = true });
        using var stream = new MemoryStream();
        using (var recorder = new ReplayRecorder(stream, game, "test"))
        {
            recorder.Step(game, new BoxingInput(command), 1f / 60f);
            recorder.Step(game, new BoxingInput(command with { Firearm = null }), 1f / 60f);
        }

        var data = ReplayFile.Read(new MemoryStream(stream.ToArray()));
        Assert.AreEqual(command.Firearm, data.Steps[0].Input.Player.Firearm);
        Assert.IsNull(data.Steps[1].Input.Player.Firearm);
    }

    [TestMethod]
    [DataRow(WeaponKind.Pistol)]
    [DataRow(WeaponKind.Shotgun)]
    [DataRow(WeaponKind.SubmachineGun)]
    public void Bot_KeepsItsDistanceAndShoots(WeaponKind kind)
    {
        // 前へ出てくるボクサーに、銃のボット（教科書のまま）が撃って当てる。
        using var game = new BoxingGame(seed: 2, corners: BotCatalog.Corners("swarmer") with { RedBotStyle = BotCatalog.Champion, PlayerWeapon = kind, PlayerTwoHanded = true, UseWeaponBots = true, Referee = false });
        var (shots, hits) = (0, 0);
        for (var i = 0; i < 4 * 240 && !game.Cpu.IsDead; i++)
        {
            game.Step(default, Dt);
            shots += game.Shots.Count;
            hits += game.BulletHits.Count(h => h.Victim == game.Cpu);
        }

        Assert.IsGreaterThan(1, shots);
        Assert.IsGreaterThan(0, hits);
    }

    [TestMethod]
    public void BotBout_ReplaysBitForBit()
    {
        using var game = new BoxingGame(seed: 5, corners: BotCatalog.Corners("swarmer") with { RedBotStyle = BotCatalog.Champion, PlayerWeapon = WeaponKind.SubmachineGun, PlayerTwoHanded = true, UseWeaponBots = true, Referee = false });
        using var stream = new MemoryStream();
        using (var recorder = new ReplayRecorder(stream, game, "test"))
        {
            for (var i = 0; i < 3 * 60; i++)
            {
                recorder.Step(game, default, 1f / 60f);
            }
        }

        var result = ReplayPlayer.Verify(ReplayFile.Read(new MemoryStream(stream.ToArray())));
        Assert.IsNull(result.FirstDivergence, "the same shots, hits and wounds");
        Assert.IsGreaterThan(0, result.ChecksumsMatched);
    }

    [TestMethod]
    public void Intent_HeavyFires_AndGrabReloads()
    {
        var intent = new FirearmIntent();
        var input = new FighterIntent(Vector2.Zero);
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("champion", _ => new StandGuard(), _ => new Pilot(intent, () => input), PlayerWeapon: WeaponKind.Pistol, PlayerTwoHanded: true, Ring: RingLayout.Weapons, Referee: false));
        var (idle, fired, loaded) = (0, 0, false);
        for (var i = 0; i < 6 * 240; i++)
        {
            input = new FighterIntent(Vector2.Zero, Heavy: i is >= 240 and < 480, Grab: i is >= 500 and < 520);
            game.Step(default, Dt);
            idle += i < 240 ? game.Shots.Count : 0;
            fired += game.Shots.Count;
            loaded |= game.FirearmEvents.Any(e => e.Kind == FirearmEventKind.MagazineIn);
        }

        Assert.AreEqual(0, idle, "it does not fire by itself");
        Assert.IsGreaterThan(1, fired);
        Assert.IsTrue(loaded, "the grab key changes the magazine");
    }

    [TestMethod]
    public void Desktop_HeavyPullsTheTrigger_OnlyWhileTheGunIsHeld()
    {
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("champion", _ => new StandGuard(), PlayerWeapon: WeaponKind.Pistol, PlayerTwoHanded: true, Ring: RingLayout.Weapons, Referee: false));
        var control = new MiniRing.Desktop.DesktopFighterControl(WeaponKind.Pistol);
        var shots = 0;
        for (var i = 0; i < 3 * 240; i++)
        {
            game.Step(new BoxingInput(control.Read(new FighterIntent(Vector2.Zero, Heavy: true), game.PlayerSense, Dt)), Dt);
            shots += game.Shots.Count;
        }

        Assert.IsGreaterThan(1, shots);
        var empty = control.Read(new FighterIntent(Vector2.Zero, Heavy: true), game.PlayerSense with { SelfFirearm = null }, Dt);
        Assert.IsNull(empty.Firearm, "without a gun the same key punches");
    }

    private sealed class Pilot(FirearmIntent intent, Func<FighterIntent> input) : IFighterControl
    {
        public FighterCommand Read(in FighterSense sense, float dt)
        {
            var stand = new StandGuard().Read(sense, dt);
            return sense.SelfFirearm is { } gun ? intent.Read(input(), sense, gun, stand, dt) : stand;
        }
    }

    [TestMethod]
    public void VrHand_PointsTheMuzzle()
    {
        // コントローラの前（−Z）が銃口、上（+Y）が銃の上になる。
        var frame = new BodyFrame(Vector3.Zero, 0.7f);
        var controller = Quaternion.CreateFromYawPitchRoll(0.4f, 0.2f, 0.1f);
        var gun = MiniRing.Motion.VrFirearm.Orientation(controller, frame);
        var muzzle = frame.Rotate(Vector3.Transform(FirearmSpec.Forward, gun));
        var up = frame.Rotate(Vector3.Transform(Vector3.UnitX, gun));
        Assert.IsLessThan(1e-4f, Vector3.Distance(muzzle, Vector3.Transform(-Vector3.UnitZ, controller)));
        Assert.IsLessThan(1e-4f, Vector3.Distance(up, Vector3.Transform(Vector3.UnitY, controller)));
    }
}
