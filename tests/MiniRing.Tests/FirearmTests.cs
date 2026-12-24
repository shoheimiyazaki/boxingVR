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
    private static readonly WeaponKind[] Guns = [.. FirearmCatalog.All.Select(e => e.Kind)];

    private static IEnumerable<object[]> EveryGun => Guns.Select(g => new object[] { g });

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

    /// <summary>武器の試合の間合い（拳の間合いでは、長い銃の銃身が構える前から相手に触れる）。</summary>
    private static BoxingGame Match(WeaponKind gun, Shooter shooter, int seed = 1, RingLayout? ring = null) =>
        new(seed: seed, corners: new BoxingCorners("champion", _ => new StandGuard(), _ => shooter, PlayerWeapon: gun, PlayerTwoHanded: true, Referee: false, Ring: ring ?? RingLayout.Weapons));

    private static BoxingGame Quiet() => new(seed: 1, corners: new BoxingCorners("champion", _ => new StandGuard(), _ => new StandGuard()));

    /// <summary>構えて立つ相手の部位（<paramref name="aimAt"/> を渡せば、その材質の真ん中）へ、1.5 m から 1 発だけ撃つ（銃は宙に置く）。</summary>
    private static (BoxingGame Game, VoxelPart Part) ShootOnce(WeaponKind kind, Func<Fighter, int> of, byte aimAt = 0)
    {
        var game = new BoxingGame(seed: 1, corners: new BoxingCorners("champion", _ => new StandGuard(), _ => new StandGuard(), Ring: RingLayout.Weapons, Referee: false));
        for (var i = 0; i < 240; i++)
        {
            game.Step(default, Dt);
        }

        var part = game.Cpu.Voxels!.PartOf(of(game.Cpu))!;
        var grid = part.Body.Grid;
        var cells = Enumerable.Range(0, grid.CellCount).Where(c => aimAt == 0 ? grid.MaterialAt(c) != 0 : grid.MaterialAt(c) == aimAt).Select(c =>
        {
            var (x, y, z) = grid.Coordinates(c);
            return grid.CellCenter(x, y, z);
        }).ToArray();
        var at = Vector3.Transform(cells.Aggregate(Vector3.Zero, (a, b) => a + b) / cells.Length, part.Body.GridToWorld());
        var way = Vector3.Normalize((at - game.Player.ChestPosition) with { Y = 0f });
        way = part.Kind == BodyPartKind.UpperArm ? Vector3.Normalize(Vector3.Cross(way, Vector3.UnitY)) : way; // 腕は横から（胴を先に通らない）
        var turn = GunHandling.Pointing(way, default, 0f);
        var gun = game.AddWeapon(kind, at - (way * 1.5f) - Vector3.Transform(FirearmSpec.For(kind).Muzzle, turn), turn);
        game.Discharge(gun, gun.Firearm!, null);
        return (game, part);
    }

    [TestMethod]
    public void PushedTissue_TearsWhereItReachesTheSurface()
    {
        // 押しのけた組織の勢い: 弱い弾は肉が受け止めて穴だけ、強い弾は表面まで届いて大きく千切れる（腕は断たれる、厚い胴は断たれない）。
        var (gone, broken) = (new Dictionary<WeaponKind, int>(), new Dictionary<WeaponKind, int>());
        foreach (var kind in new[] { WeaponKind.Pistol, WeaponKind.AssaultRifle, WeaponKind.AntiMaterielRifle })
        {
            var (chest, part) = ShootOnce(kind, f => f.Parts.Chest);
            var (arm, _) = ShootOnce(kind, f => f.Parts.LeftUpperArm);
            using (chest)
            using (arm)
            {
                var before = part.Body.Grid.FilledCount;
                for (var i = 0; i < 12; i++)
                {
                    chest.Step(default, Dt);
                    arm.Step(default, Dt);
                    broken[kind] = broken.GetValueOrDefault(kind) + arm.RecentSevers.Count + (kind == WeaponKind.Pistol ? 0 : arm.BrokenBones.Count); // 拳銃でも上腕の骨は折れうる（腕は付いたまま）
                    Assert.IsEmpty(chest.RecentSevers, "a trunk is never cut in two by one bullet");
                }

                gone[kind] = before - part.Body.Grid.FilledCount;
            }
        }

        Assert.IsGreaterThan(gone[WeaponKind.Pistol], gone[WeaponKind.AssaultRifle]);
        Assert.IsGreaterThan(3 * gone[WeaponKind.AssaultRifle], gone[WeaponKind.AntiMaterielRifle], "a far bigger exit wound");
        Assert.AreEqual(0, broken[WeaponKind.Pistol], "a pistol leaves the arm on");
        Assert.IsGreaterThan(0, broken[WeaponKind.AntiMaterielRifle], "the arm bone goes with the tissue around it");
    }

    [TestMethod]
    public void HeavyBullet_ShattersOrgansAndBone_WiderThanTheFleshAroundThem()
    {
        // 伝わる衝撃: 重い弾の通り道のまわりでは、伸びない臓器と骨が、伸びる肉より広く砕ける。拳銃は細い穴だけ。
        int[] Lost(WeaponKind kind)
        {
            var (game, part) = ShootOnce(kind, f => f.Parts.Chest);
            using (game)
            {
                var grid = part.Body.Grid;
                var before = Enumerable.Range(0, grid.CellCount).Select(grid.MaterialAt).ToArray();
                for (var i = 0; i < 12; i++)
                {
                    game.Step(default, Dt);
                }

                var lost = new int[Enum.GetValues<VoxelTissue>().Length];
                for (var i = 0; i < before.Length; i++)
                {
                    lost[(int)grid.Palette[before[i]].Tissue] += before[i] != 0 && grid.MaterialAt(i) == 0 ? 1 : 0;
                }

                return lost;
            }
        }

        var (pistol, heavy) = (Lost(WeaponKind.Pistol), Lost(WeaponKind.AntiMaterielRifle));
        Assert.IsGreaterThan(8 * pistol[(int)VoxelTissue.Organ], heavy[(int)VoxelTissue.Organ]);
        Assert.IsGreaterThan(30, heavy[(int)VoxelTissue.Bone], "ribs and spine go with it");
        var material = BoxerAnatomy.Palette;
        Assert.IsLessThan(Ballistics.TearWork(material[BoxerAnatomy.Muscle]), Ballistics.TearWork(material[BoxerAnatomy.Heart]));
    }

    [TestMethod]
    public void Recoil_PushesTheShooterBack_AsMuchAsTheMomentum()
    {
        float Back(WeaponKind kind)
        {
            using var game = Match(kind, new Shooter(fireFrom: 100f), ring: RingLayout.Weapons);
            for (var i = 0; i < 480; i++)
            {
                game.Step(default, Dt);
            }

            var way = game.FirearmSenseOf(game.Player)!.Value.Forward;
            var from = game.Player.ChestPosition;
            game.Player.PushedBy(-way * FirearmSpec.For(kind).RecoilImpulse); // 腕を通る力積を除いた、足が受け止める分だけ
            for (var i = 0; i < 480; i++)
            {
                game.Step(default, Dt);
            }

            return Vector3.Dot(from - game.Player.ChestPosition, Vector3.Normalize(way with { Y = 0f }));
        }

        var (pistol, shotgun, heavy) = (Back(WeaponKind.Pistol), Back(WeaponKind.Shotgun), Back(WeaponKind.AntiMaterielRifle));
        Assert.IsGreaterThan(pistol + 0.03f, shotgun);
        Assert.IsGreaterThan(shotgun + 0.05f, heavy);
        Assert.IsGreaterThan(0.2f, heavy, "a heavy rifle drives the shooter back a step");
    }

    [TestMethod]
    public void HeartShot_BleedsOutInSeconds_NotAtOnce()
    {
        var (game, _) = ShootOnce(WeaponKind.Pistol, f => f.Parts.Chest, BoxerAnatomy.Heart);
        using (game)
        {
            var (faint, rate) = (-1f, 0f);
            for (var i = 0; i < 25 * 240 && faint < 0f; i++)
            {
                game.Step(default, Dt);
                rate = MathF.Max(rate, game.Cpu.BleedRate);
                faint = game.Cpu.Consciousness < 0.1f ? i * Dt : faint;
            }

            Assert.IsGreaterThan(100e-6f, rate, "a hole in the heart pours, though it is thinner than a voxel");
            Assert.IsLessThan(game.Cpu.CardiacOutput * 10f, rate, "but no more than the vessel can carry");
            Assert.IsTrue(faint is > 4f and < 25f, $"faints after {faint:0.0} s: the brain lives on the blood it has for a while");
        }
    }

    [TestMethod]
    public void Points_FollowTheEnergyLeft_AndOneBlastIsOneBlow()
    {
        Assert.IsGreaterThan(PunchMechanics.DamageOfEnergy(300f), PunchMechanics.DamageOfEnergy(900f));
        var scores = new[] { WeaponKind.Pistol, WeaponKind.Shotgun }.Select(kind =>
        {
            var (game, _) = ShootOnce(kind, f => f.Parts.Chest);
            using (game)
            {
                for (var i = 0; i < 12; i++)
                {
                    game.Step(default, Dt);
                }

                return game.Cpu.Condition.TotalDamage;
            }
        }).ToArray();
        Assert.IsGreaterThan(5f, scores[0], "a pistol wound counts for more than a jab");
        Assert.IsGreaterThan(scores[0], scores[1]);
        Assert.IsLessThan(2f * PunchMechanics.MaxDamage, scores[1], "nine pellets across several parts are still one blow");
    }

    [TestMethod]
    [DataRow(WeaponKind.Pistol)]
    [DataRow(WeaponKind.Revolver)]
    [DataRow(WeaponKind.Shotgun)]
    public void Recoil_ThrowsTheMuzzleUp_AndTheHandsBringItBack(WeaponKind kind)
    {
        using var game = Match(kind, new Shooter(), ring: RingLayout.Weapons); // 銃身が相手に触れない間合い
        var (at, from, rise, last) = (-1, 0f, 0f, 0f);
        for (var i = 0; i < 6 * 240 && (at < 0 || i < at + 120) && !(at >= 0 && i > at + 20 && game.Shots.Count > 0); i++)
        {
            var before = game.FirearmSenseOf(game.Player)!.Value.Forward.Y;
            game.Step(default, Dt);
            (at, from) = at < 0 && game.Shots.Count > 0 ? (i, before) : (at, from);
            last = MathF.Asin(game.FirearmSenseOf(game.Player)!.Value.Forward.Y) - MathF.Asin(from);
            rise = at >= 0 ? MathF.Max(rise, last) : rise;
        }

        Assert.IsGreaterThan(0.1f, rise, "the muzzle visibly climbs (over 6 degrees)");
        Assert.IsLessThan(0.5f * rise, last, "and comes back down on target");
    }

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

        // 弾を込めた、ふつうの大きさの銃の重さ（幅は同じ種類の銃の軽い物から重い物まで）。
        foreach (var (kind, least, most) in new[]
        {
            (WeaponKind.Pistol, 0.7f, 1.4f), (WeaponKind.Pistol45, 1f, 1.6f), (WeaponKind.Pistol9, 0.8f, 1.6f), (WeaponKind.Revolver, 1.1f, 1.8f), (WeaponKind.Shotgun, 2.8f, 4.2f),
            (WeaponKind.OverUnder, 2.8f, 4.8f), (WeaponKind.SubmachineGun, 2.5f, 4f), (WeaponKind.AssaultRifle, 3.6f, 6f), (WeaponKind.AntiMaterielRifle, 9f, 15f),
        })
        {
            Assert.IsTrue(Weapon.MassOf(kind) > least && Weapon.MassOf(kind) < most, $"{kind}: {Weapon.MassOf(kind):0.00} kg");
        }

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
    [DynamicData(nameof(EveryGun))]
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
    [DynamicData(nameof(EveryGun))]
    public void Shooter_AimsFiresAndHitsTheOpponent(WeaponKind kind)
    {
        using var game = Match(kind, new Shooter());
        var (shots, hits) = (0, 0);
        for (var i = 0; i < 9 * 240 && shots < 6; i++) // 重い銃ほど構えるのに時間がかかり、跳ねがおさまるまで次を撃たない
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
    [DynamicData(nameof(EveryGun))]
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
        var chipped = 0;
        for (var i = 0; i < 18 * 240 && !(firearm.Chambered && firearm.Rounds > 0); i++)
        {
            game.Step(default, Dt);
            events.AddRange(game.FirearmEvents.Select(e => e.Kind));
            chipped += game.RecentShatters.Sum(s => s.Grains.Count(g => g.Material == BoxerAnatomy.GunSteel));
        }

        Assert.AreEqual(0, chipped, "the hand working the gun does not chip its steel");

        Assert.IsTrue(firearm.Chambered, $"ready to fire again: {string.Join(", ", events)}");
        Assert.IsTrue(events.Contains(FirearmEventKind.Grab) && events.IndexOf(FirearmEventKind.Grab) < events.IndexOf(firearm.Spec.Feed == FeedKind.Magazine ? FirearmEventKind.MagazineIn : FirearmEventKind.RoundIn),
            "taken from the pouch before it goes in");
        if (firearm.Spec.Feed != FeedKind.Tube)
        {
            Assert.IsLessThan(events.IndexOf(FirearmEventKind.MagazineIn), events.IndexOf(FirearmEventKind.MagazineOut), "the old magazine leaves first");
        }

        if (firearm.Spec.Feed != FeedKind.Magazine)
        {
            var (loaded, grabs) = (events.Count(e => e == FirearmEventKind.RoundIn), events.Count(e => e == FirearmEventKind.Grab));
            Assert.AreEqual((loaded + FirearmSpec.Handful - 1) / FirearmSpec.Handful, grabs, "a handful at a time, and back to the pouch only when the hand is empty");
        }

        if (firearm.Spec.Feed == FeedKind.Chambers)
        {
            Assert.AreEqual(firearm.Spec.Capacity, events.Count(e => e == FirearmEventKind.RoundIn), "one round at a time");
            Assert.IsGreaterThan(events.LastIndexOf(FirearmEventKind.RoundIn), events.IndexOf(FirearmEventKind.MagazineIn), "and it closes after the last one");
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
    [DynamicData(nameof(EveryGun))]
    public void Bot_KeepsItsDistanceAndShoots(WeaponKind kind)
    {
        // 武器の試合の広さのリングで、前へ出てくるボクサーに、銃のボット（教科書のまま）が撃って当てる。拳の間合いから始めると、長い銃は銃口が相手の体の向こうへ出る。
        using var game = new BoxingGame(seed: 2, corners: BotCatalog.Corners("swarmer") with { RedBotStyle = BotCatalog.Champion, PlayerWeapon = kind, PlayerTwoHanded = true, UseWeaponBots = true, Ring = RingLayout.Weapons, Referee = false });
        var (shots, hits) = (0, 0);
        for (var i = 0; i < 12 * 240 && !game.Cpu.IsDead && shots < 8; i++)
        {
            game.Step(default, Dt);
            shots += game.Shots.Count;
            hits += game.BulletHits.Count(h => h.Victim == game.Cpu);
        }

        Assert.IsTrue(shots > 1 || (shots == 1 && game.Cpu.IsDead), $"{shots} shots: it goes on until the opponent is dead");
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

    [TestMethod]
    public void EnterBox_FindsTheNearFace_AndIgnoresMissesAndTheInside()
    {
        var half = new Vector3(1f, 2f, 3f);
        var hit = Ballistics.EnterBox(new Vector3(-5f, 0.5f, 0f), Vector3.UnitX, half);
        Assert.AreEqual(4f, hit!.Value.Distance, 1e-4f);
        Assert.AreEqual(-Vector3.UnitX, hit.Value.Normal);
        Assert.IsNull(Ballistics.EnterBox(new Vector3(-5f, 2.5f, 0f), Vector3.UnitX, half), "passes above");
        Assert.IsNull(Ballistics.EnterBox(new Vector3(-5f, 0f, 0f), -Vector3.UnitX, half), "behind");
        Assert.IsNull(Ballistics.EnterBox(Vector3.Zero, Vector3.UnitX, half), "from inside");
    }

    /// <summary>プレスの板は動力の剛体で、動かない物の光線には当たらない: それでも弾と視線は止まる。</summary>
    [TestMethod]
    public void AMachinesPlate_StopsTheLineOfFire()
    {
        var venue = MiniRing.Venues.VenueCatalog.Get(MiniRing.Venues.VenueCatalog.Ids.First(id => MiniRing.Venues.VenueCatalog.Get(id).Presses is { } p && p.Any()));
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("champion", _ => new StandGuard(), _ => new StandGuard(), Referee: false, Venue: venue));
        var plate = game.GimmickStates<PressView>()[0];
        var from = plate.Center + new Vector3(0f, 0f, plate.Half.Z + 0.05f);
        var hit = game.SolidAlong(from, -Vector3.UnitZ, 1f);
        Assert.IsNotNull(hit);
        Assert.IsNotNull(hit.Value.Machine, "the plate, not a wall");
        Assert.AreEqual(0.05f, hit.Value.Hit.Distance, 1e-3f);
    }

    /// <summary>銃身は途中で断たれても撃てない（銃口の近くだけを見ない）。</summary>
    [TestMethod]
    [DataRow(WeaponKind.Shotgun, 0.4f)]
    [DataRow(WeaponKind.SubmachineGun, 0.25f)]
    public void ABarrelCutInTheMiddle_CannotFire(WeaponKind kind, float back)
    {
        using var game = Match(kind, new Shooter(fireFrom: 99f));
        var gun = game.Weapons.First(w => w.Firearm is not null);
        var grid = gun.Body.Grid;
        Assert.IsTrue(gun.Firearm!.BarrelIntact(grid));
        var muzzle = gun.Firearm.Spec.Muzzle;
        for (var i = 0; i < grid.CellCount; i++)
        {
            var (x, y, z) = grid.Coordinates(i);
            var c = grid.CellCenter(x, y, z);
            if (MathF.Abs(c.Y - muzzle.Y - back) < 0.01f && MathF.Abs(c.X - muzzle.X) < 0.013f)
            {
                grid.SetCellState(i, (0, 0f, false, 0f));
            }
        }

        Assert.IsFalse(gun.Firearm.BarrelIntact(grid));
    }

    /// <summary>1 発撃つたびに殴りに変わらない: 近くても、先台を引けば次が撃てる間は引く。空なら殴る。</summary>
    [TestMethod]
    public void UpClose_TheShotgunIsPumped_NotSwung_WhileShellsRemain()
    {
        using var game = Match(WeaponKind.Shotgun, new Shooter(fireFrom: 99f));
        for (var i = 0; i < 240; i++)
        {
            game.Step(default, Dt);
        }

        var sense = game.PlayerSense;
        var gun = sense.SelfFirearm!.Value;
        Assert.IsTrue(gun.Supported);
        var near = sense with { OpponentChest = sense.Self.Origin + ((sense.OpponentChest - sense.Self.Origin) * (0.8f / Vector3.Distance(sense.OpponentChest, sense.Self.Origin))) };
        float Pumped(int rounds)
        {
            var bot = new GunBot(WeaponCatalog.Textbook(WeaponKind.Shotgun).Gun!, 1);
            var most = 0f;
            for (var i = 0; i < 100; i++)
            {
                most = MathF.Max(most, bot.Read(near with { SelfFirearm = gun with { Chambered = false, Spent = true, Rounds = rounds } }, Dt).Firearm?.Pump ?? 0f);
            }

            return most;
        }

        Assert.AreEqual(1f, Pumped(3));
        Assert.AreEqual(0f, Pumped(0));
    }

    /// <summary>
    /// ショットガンはポンプアクション: 撃っても次の弾は自分では入らない。先台を後ろいっぱいまで引いて薬莢を出し、前まで押して初めて次が撃てる。
    /// その往復は、反動を受け止めた後に、見て分かる長さで起きる。
    /// </summary>
    [TestMethod]
    public void TheShotgun_IsPumpAction()
    {
        using var game = Match(WeaponKind.Shotgun, new Shooter());
        var gun = game.Weapons.First(w => w.Firearm is not null).Firearm!;
        var shots = new List<float>();
        var events = new List<(FirearmEventKind Kind, float At)>();
        for (var i = 0; i < 4 * 240 && shots.Count < 3; i++)
        {
            var (open, ready) = (gun.Action, gun.Chambered && !gun.Spent);
            game.Step(default, Dt);
            var t = i * Dt;
            if (game.Shots.Count > 0)
            {
                Assert.IsTrue(ready && open <= 0.02f, "fires only with the fore-end home and a live shell");
                Assert.IsTrue(gun.Spent, "the empty case stays in the chamber until the fore-end is pulled");
                shots.Add(t);
            }

            events.AddRange(game.FirearmEvents.Where(e => e.Kind is FirearmEventKind.ActionBack or FirearmEventKind.ActionForward).Select(e => (e.Kind, t)));
        }

        Assert.HasCount(3, shots);
        for (var n = 1; n < shots.Count; n++)
        {
            var between = events.Where(e => e.At > shots[n - 1] && e.At <= shots[n]).ToList();
            CollectionAssert.AreEqual(new[] { FirearmEventKind.ActionBack, FirearmEventKind.ActionForward }, between.Select(e => e.Kind).ToArray());
            Assert.IsGreaterThan(0.2f, between[0].At - shots[n - 1], "the recoil is taken first, then the pull");
            Assert.IsGreaterThan(0.12f, between[1].At - between[0].At);
            Assert.IsLessThan(1.2f, shots[n] - shots[n - 1]);
        }
    }

    /// <summary>弾倉を差した後、引く前に殴りで手順が切れても、また引きに行く（撃てないまま固まらない）。</summary>
    [TestMethod]
    public void AFreshMagazineWithAnEmptyChamber_IsCharged_EvenAfterAStrike()
    {
        using var game = Match(WeaponKind.Pistol, new Shooter(fireFrom: 99f));
        for (var i = 0; i < 120; i++)
        {
            game.Step(default, Dt);
        }

        var sense = game.PlayerSense;
        var gun = sense.SelfFirearm!.Value with { Chambered = false, Spent = false, Rounds = 15, LockedOpen = true, Action = 1f };
        var handling = new GunHandling();
        handling.Strike(sense, gun, sense.OpponentChest, sense.OpponentLeft.Position, Vector3.Zero, Vector3.UnitZ, Dt);
        handling.Drive(sense, gun, new GunIntent(sense.OpponentChest, true, false), Vector3.Zero, Vector3.UnitZ, Dt);
        Assert.AreEqual(GunHandling.Stage.Charge, handling.Reloading);
    }

    /// <summary>引き金の手だけを放すと、先台の手では撃てない。空いた手で握り直せば、また撃てる。</summary>
    [TestMethod]
    public void TheForeHandAlone_CannotFire_UntilTheGripIsTakenAgain()
    {
        var hands = new Regripper();
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("champion", _ => new StandGuard(), _ => hands, PlayerWeapon: WeaponKind.Shotgun, PlayerTwoHanded: true, Referee: false));
        void Run(float seconds)
        {
            for (var i = 0; i < seconds * 240f; i++)
            {
                game.Step(default, Dt);
            }
        }

        var gun = game.Weapons.First(w => w.Firearm is not null).Firearm!;
        Run(1f);
        var main = game.PlayerSense.SelfFirearm!.Value.Main;
        (hands.LetGo, hands.Trigger) = (main, true);
        Run(0.3f);
        Assert.AreEqual(0, gun.Shots, "no finger on the trigger");
        Assert.AreNotEqual(main, game.PlayerSense.SelfFirearm!.Value.Main, "the fore hand still holds the gun");
        (hands.LetGo, hands.Trigger) = (null, false);
        Run(1f);
        Assert.AreEqual(main, game.PlayerSense.SelfFirearm!.Value.Main, "the grip is taken again");
        hands.Trigger = true;
        Run(0.1f);
        Assert.AreEqual(1, gun.Shots);
    }

    /// <summary>構えたまま、片手だけ放す・引き金を引く。</summary>
    private sealed class Regripper : IFighterControl
    {
        private readonly GunHandling _handling = new();

        public Hand? LetGo { get; set; }

        public bool Trigger { get; set; }

        private readonly Hand _main = Hand.Right;

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            if (sense.SelfFirearm is not { } gun)
            {
                return new StandGuard().Read(sense, dt);
            }

            // 握る手の目標は、いつも初めに握っていた側で作る（手が替わっても、放した手は握りへ戻る）。
            var command = _handling.Drive(sense, gun with { Main = _main, Supported = true }, new GunIntent(sense.OpponentChest, false, false), Vector3.Zero, Vector3.Normalize((sense.OpponentChest - sense.Self.Origin) with { Y = 0f }), dt);
            HandCommand Hold(HandCommand h, Hand hand) => LetGo == hand ? h with { Grip = false, LetGo = true } : h with { Grip = true, LetGo = false };
            return command with { Left = Hold(command.Left, Hand.Left), Right = Hold(command.Right, Hand.Right), Firearm = new FirearmCommand(Trigger ? 1f : 0f) };
        }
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

    [TestMethod]
    [DataRow(WeaponKind.Revolver)]
    [DataRow(WeaponKind.OverUnder)]
    public void Chambers_KeepTheirCasesUntilOpened(WeaponKind kind)
    {
        // 薬室へ直に込める銃: 全部撃つまで薬莢は出ず、開いた所でまとめて落ち、込めて閉じるとまた撃てる。
        // 武器のリングの間合いで: 拳の間合いで棒立ちのままだと、反動で下がった銃口が相手の腕の下に引っかかって撃てなくなる。
        using var game = Match(kind, new Shooter(), ring: RingLayout.Weapons);
        var firearm = game.Weapons.Single(w => w.Firearm is not null).Firearm!;
        var (shots, early, dropped, opened) = (0, 0, 0, false);
        for (var i = 0; i < 22 * 240 && shots <= firearm.Spec.Capacity; i++)
        {
            game.Step(default, Dt);
            shots += game.Shots.Count;
            opened |= game.FirearmEvents.Any(e => e.Kind == FirearmEventKind.MagazineOut);
            var cases = game.FirearmEvents.Count(e => e.Kind == FirearmEventKind.CaseOut);
            early += opened ? 0 : cases;
            dropped += cases;
        }

        Assert.AreEqual(0, early, "nothing falls out while it is closed");
        Assert.AreEqual(firearm.Spec.Capacity, dropped, "opening it drops every case at once");
        Assert.IsGreaterThan(firearm.Spec.Capacity, shots, "it holds its rounds, and fires again after the reload");
    }

    [TestMethod]
    public void OverUnder_FiresTheLowerBarrelThenTheUpper()
    {
        using var game = Quiet();
        var gun = game.AddWeapon(WeaponKind.OverUnder, new Vector3(0f, 4f, 0f), Quaternion.Identity);
        var firearm = gun.Firearm!;
        var heights = new List<float>();
        while (firearm.Chambered && heights.Count < 5)
        {
            var toLocal = Quaternion.Conjugate(game.World.GetState(gun.Body.BodyId).Orientation);
            var center = game.World.GetState(gun.Body.BodyId).Position;
            game.Discharge(gun, firearm, null);
            heights.Add(Vector3.Transform(game.Shots[^1].Muzzle - center, toLocal).X);
            firearm.Cycle(1f);
        }

        Assert.HasCount(2, heights);
        Assert.IsLessThan(heights[1] - 0.015f, heights[0], "two barrels, one above the other");
    }

    [TestMethod]
    public void Rifle_DoesNotStayOpen_SoTheBoltIsPulledAfterEveryReload()
    {
        using var game = Match(WeaponKind.AssaultRifle, new Shooter(fireFrom: 100f));
        for (var i = 0; i < 240; i++)
        {
            game.Step(default, Dt);
        }

        var firearm = game.Weapons.Single(w => w.Firearm is not null).Firearm!;
        firearm.Rounds = 0;
        game.Discharge(game.Weapons.Single(w => w.Firearm is not null), firearm, null);
        var events = new List<FirearmEventKind>();
        for (var i = 0; i < 8 * 240 && !(firearm.Chambered && firearm.Rounds > 0); i++)
        {
            game.Step(default, Dt);
            Assert.IsFalse(firearm.LockedOpen, "the bolt runs home on an empty magazine");
            events.AddRange(game.FirearmEvents.Select(e => e.Kind));
        }

        var (loaded, pulled) = (events.IndexOf(FirearmEventKind.MagazineIn), events.IndexOf(FirearmEventKind.ActionBack));
        Assert.IsTrue(loaded >= 0 && pulled > loaded && firearm.Chambered, $"magazine in, then the bolt by hand: {string.Join(", ", events)}");
    }

    [TestMethod]
    public void Pump_IsHeardAsTwoStrokes()
    {
        // 先台: 撃つ → 引き始める → 薬莢が出る → 押し始める → 次の弾が入る。音は引き始め・押し始めで鳴る。
        using var game = Match(WeaponKind.Shotgun, new Shooter());
        var (order, cues, shots) = (new List<FirearmEventKind>(), new List<MiniRing.Audio.GunCueKind>(), 0);
        for (var i = 0; i < 4 * 240 && shots < 2; i++)
        {
            game.Step(default, Dt);
            shots += game.Shots.Count;
            if (shots == 1)
            {
                order.AddRange(game.FirearmEvents.Select(e => e.Kind));
                cues.AddRange(MiniRing.Audio.GunAudio.Gather(game).Select(c => c.Kind));
            }
        }

        Assert.AreEqual(2, shots);
        CollectionAssert.AreEqual(new[] { FirearmEventKind.PumpBack, FirearmEventKind.ActionBack, FirearmEventKind.CaseOut, FirearmEventKind.PumpForward, FirearmEventKind.ActionForward }, order);
        CollectionAssert.AreEqual(new[] { MiniRing.Audio.GunCueKind.Shot, MiniRing.Audio.GunCueKind.ActionBack, MiniRing.Audio.GunCueKind.ActionForward }, cues);
    }

    [TestMethod]
    [DynamicData(nameof(EveryGun))]
    public void EveryCue_HasItsRecording(WeaponKind kind)
    {
        var spec = FirearmSpec.For(kind);
        foreach (var cue in Enum.GetValues<MiniRing.Audio.GunCueKind>())
        {
            var used = cue switch
            {
                MiniRing.Audio.GunCueKind.MagazineOut or MiniRing.Audio.GunCueKind.MagazineIn => spec.Feed != FeedKind.Tube,
                MiniRing.Audio.GunCueKind.RoundIn => spec.Feed == FeedKind.Tube,
                MiniRing.Audio.GunCueKind.ActionBack or MiniRing.Audio.GunCueKind.ActionForward => spec.Feed != FeedKind.Chambers,
                _ => true,
            };
            if (used)
            {
                var sound = new MiniRing.Audio.GunCue(cue, kind);
                Assert.IsGreaterThan(4000, sound.Synthesize(1).Length, $"{kind} {cue}");
                CollectionAssert.AreEqual(sound.Synthesize(7), sound.Synthesize(7), "the same seed, the same sound");
            }
        }
    }

    [TestMethod]
    public void HeavierFasterBullets_GoDeeper()
    {
        // 種類の順番は、質量・速さ・断面・硬さだけから出る。
        float Depth(WeaponKind kind, byte material) =>
            Ballistics.StoppingDepth(FirearmSpec.For(kind).Projectile, FirearmSpec.For(kind).MuzzleSpeed, BoxerAnatomy.Palette[material].MechanicsOrDefault);
        foreach (var material in new[] { BoxerAnatomy.Bone, BoxerAnatomy.Wood, BoxerAnatomy.GunSteel })
        {
            Assert.IsGreaterThan(Depth(WeaponKind.AssaultRifle, material), Depth(WeaponKind.AntiMaterielRifle, material));
            Assert.IsGreaterThan(Depth(WeaponKind.Pistol, material), Depth(WeaponKind.AssaultRifle, material));
        }
    }
}
