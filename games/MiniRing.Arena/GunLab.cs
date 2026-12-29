using System.Globalization;
using System.Numerics;
using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Arena;

/// <summary>
/// <c>gunlab</c>（docs/FIREARMS.md）: 3 種の銃を同じ体・同じ標的（構えて立つ相手）で撃ち、反動・まとまり・撃つ間隔・込める時間・貫いた深さを数える。
/// 引数: <c>--gun pistol|shotgun|smg|all</c>・<c>--seconds 12</c>・<c>--seed 1</c>・<c>--trace</c>（0.05 s ごとの状態）・<c>--video x.mp4</c>（測る代わりに撮る）・
/// <c>--bouts 4 --red ramon --blue galva</c>（銃を持った赤と、名簿の青の試合を数える）。
/// </summary>
internal static class GunLab
{
    /// <summary>構えて、狙って、弾の続く限り撃ち、込め直して、また撃つ入力元。</summary>
    internal sealed class Shooter(bool reload = true) : IFighterControl
    {
        private float _settle;

        public GunHandling Handling { get; } = new();

        public bool Hold { get; set; }

        /// <summary>相手でなく、相手の横の動かない点を狙う（反動だけを測る。相手が倒れると、狙いが下がって混ざる）。</summary>
        public bool Aside { get; init; }

        private Vector3? _aside;

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            if (sense.SelfFirearm is not { } gun)
            {
                return new StandGuard().Read(sense, dt);
            }

            _settle += dt;
            var face = (sense.OpponentChest - sense.Self.Origin) with { Y = 0f };
            _aside ??= sense.OpponentChest + (Vector3.Normalize(Vector3.Cross(Vector3.UnitY, face)) * 0.8f);
            face = Aside ? (_aside.Value - sense.Self.Origin) with { Y = 0f } : face;
            var empty = GunHandling.Empty(gun);
            return Handling.Drive(sense, gun, new GunIntent(_settle > 0.5f ? (Aside ? _aside.Value : sense.OpponentChest) : null, _settle > 1.5f && !Hold, reload && (empty || Handling.Reloading != GunHandling.Stage.None)), Vector3.Zero, face, dt);
        }
    }

    public static int Run(string[] args)
    {
        string? Value(string name) => Array.IndexOf(args, name) is var i and >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        var seconds = float.Parse(Value("--seconds") ?? "12", CultureInfo.InvariantCulture);
        var seed = int.Parse(Value("--seed") ?? "1", CultureInfo.InvariantCulture);
        var kinds = Value("--gun") is { } id and not "all"
            ? [.. id.Split(',').Select(n => FirearmCatalog.Find(n)?.Kind ?? throw new ArgumentException($"--gun '{n}' は {FirearmCatalog.Ids}|all のどれか（, で並べられる）。"))]
            : FirearmCatalog.All.Select(e => e.Kind).ToArray();
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        if (Value("--video") is { } video)
        {
            new GunVideo(1280, 720, 30).Make(kinds, seed, video, args.Contains("--wound"), args.Contains("--recoil"));
            return 0;
        }

        var trace = args.Contains("--trace");
        if (Value("--bouts") is { } bouts)
        {
            foreach (var kind in kinds)
            {
                Bouts(kind, Value("--red") ?? "ramon", Value("--blue") ?? "galva", int.Parse(bouts, CultureInfo.InvariantCulture), seconds, seed, trace);
            }

            return 0;
        }

        if (args.Contains("--wound"))
        {
            Wounds(kinds, seed);
            return 0;
        }

        if (args.Contains("--recoil"))
        {
            foreach (var kind in kinds)
            {
                Recoil(kind, seed, trace);
            }

            return 0;
        }

        foreach (var kind in kinds)
        {
            Measure(kind, seconds, seed, trace);
        }

        return 0;
    }

    /// <summary>銃を持ったボット（赤）と、名簿のキャラ（青）の試合: 決着・間合い・撃った数と当たり・込めた数・銃で打った数・1 歩の時間。</summary>
    private static void Bouts(WeaponKind kind, string redId, string blueId, int count, float seconds, int seed, bool trace)
    {
        var red = MiniRing.Characters.CharacterRoster.Find(redId) ?? throw new ArgumentException($"名簿に {redId} がいません。");
        var blue = MiniRing.Characters.CharacterRoster.Find(blueId) ?? throw new ArgumentException($"名簿に {blueId} がいません。");
        const float dt = 1f / 240f;
        for (var n = 0; n < count; n++)
        {
            var corners = MiniRing.Characters.CharacterBout.For(red, blue, seed + n, referee: false) with { PlayerOffWeapon = null, PlayerWeapon = kind, PlayerTwoHanded = true, PlayerWeaponStyle = null, UseWeaponBots = true, RedBotStyle = red.Resolve(blue), RedControlStyle = null };
            using var game = new BoxingGame(seed: seed + n, corners: corners);
            var (shots, hits, loads, blows, taken, near, steps) = (0, 0, 0, 0, 0, 0f, 0);
            var (lostGun, end, slowest, total) = (-1f, seconds, 0.0, 0.0);
            var clock = new System.Diagnostics.Stopwatch();
            var heavy = new List<(double Ms, float T, int Hits)>();
            for (var i = 0; i < seconds / dt; i++)
            {
                var t = i * dt;
                clock.Restart();
                game.Step(default, dt);
                var ms = clock.Elapsed.TotalMilliseconds;
                total += ms;
                slowest = Math.Max(slowest, ms);
                heavy.Add((ms, t, game.BulletHits.Count));
                steps++;
                shots += game.Shots.Count;
                hits += game.BulletHits.Count(h => h.Victim == game.Cpu);
                loads += game.FirearmEvents.Count(e => e.Kind is FirearmEventKind.MagazineIn or FirearmEventKind.RoundIn);
                blows += game.WeaponHits.Count(w => w.Attacker == game.Player && w.Speed < 60f);
                taken += game.RecentHits.Count(h => h.Victim == game.Player);
                near += Vector3.Distance(game.Player.ChestPosition with { Y = 0f }, game.Cpu.ChestPosition with { Y = 0f });
                if (lostGun < 0f && game.FirearmSenseOf(game.Player) is null)
                {
                    lostGun = t;
                }

                if (trace && i % 60 == 0)
                {
                    var g = game.FirearmSenseOf(game.Player);
                    Console.WriteLine($"  t={t:0.00} 間合い {Vector3.Distance(game.Player.ChestPosition, game.Cpu.ChestPosition):0.00} 残 {g?.Rounds}+{(g?.Chambered == true ? 1 : 0)} 添 {(g?.Supported == true ? 1 : 0)} 撃 {shots} 当 {hits} 赤 {game.Player.State} 意識 {game.Player.Consciousness:0.00} 青 {game.Cpu.State} 意識 {game.Cpu.Consciousness:0.00} 血 −{game.Cpu.BloodLoss * 100f:0}%");
                }

                if (game.Player.IsDead || game.Cpu.IsDead)
                {
                    end = t;
                    break;
                }
            }

            var spread = heavy.OrderByDescending(h => h.Ms).ToList();
            Console.WriteLine($"{kind} {redId} 対 {blueId} 種 {seed + n}: {end:0.0} s 赤 {(game.Player.IsDead ? "死" : game.Player.State)} 青 {(game.Cpu.IsDead ? $"死（{game.Cpu.DeathCause}）" : game.Cpu.State)}  間合いの平均 {near / steps:0.00} m  撃った {shots} 当たり {hits} 込めた {loads} 銃で打った {blows} 打たれた {taken} 銃を失った {(lostGun < 0f ? "-" : lostGun.ToString("0.0", CultureInfo.InvariantCulture))}"
                + $"  1 歩 平均 {total / steps:0.0} p99 {spread[steps / 100].Ms:0.0} 最大 {slowest:0.0} ms（{string.Join(" ", spread.Take(4).Select(h => $"{h.T:0.00}s:{h.Ms:0}ms/{h.Hits}発"))}）");
        }
    }

    /// <summary>構えて立つ相手の部位の真ん中へ、1.5 m から 1 発だけ撃ち、削れた量・断たれたか・血・倒れるまで・点数を読む（銃は宙に置く: 当たりの所を揃える）。</summary>
    private static void Wounds(IReadOnlyList<WeaponKind> kinds, int seed)
    {
        const float dt = 1f / 240f;
        const float seconds = 20f;
        var cases = kinds.SelectMany(k => Places.Select(p => (Gun: k, Place: p))).ToArray();
        var lines = new string[cases.Length];
        Parallel.For(0, cases.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, i =>
        {
            var (kind, place) = cases[i];
            using var game = new BoxingGame(seed: seed, corners: new BoxingCorners("champion", _ => new StandGuard(), _ => new StandGuard(), Ring: RingLayout.Weapons, Referee: false));
            for (var n = 0; n < 240; n++)
            {
                game.Step(default, dt);
            }

            var body = game.Cpu.Voxels!;
            var (part, _) = ShootAt(game, kind, place);
            var own = part.Body.Grid.FilledCount; // 弾が届くのは次の歩から
            var (severed, down, out_, dead, at5) = (0, -1f, -1f, -1f, 0f);
            var (gone, parted) = (0, 0);
            // 部位と、そこから骨が断たれて分かれた破片（破片へ移っただけのセルは、失った分に数えない）。
            IEnumerable<Aigis.Foundation.Voxels.VoxelGrid> Pieces() => body.Fragments.Where(f => f.FragmentOf == part.Body.BodyId).Select(f => f.Body.Grid).Prepend(part.Body.Grid);
            var points = 0f;
            var lostArtery = 0;
            var rate = 0f;
            for (var n = 0; n < seconds / dt && dead < 0f; n++)
            {
                game.Step(default, dt);
                severed += game.RecentSevers.Count(s => s.Victim == game.Cpu) + game.BrokenBones.Count(s => s.Victim == game.Cpu);
                points = n <= 12 ? game.Cpu.Condition.TotalDamage : points; // 当たった分だけ（後で倒れた衝撃は入れない）
                lostArtery = n <= 12 ? part.Body.Grid.Initial(Voxels.BoxerAnatomy.Artery) - Pieces().Sum(g => Enumerable.Range(0, g.CellCount).Count(c => g.MaterialAt(c) == Voxels.BoxerAnatomy.Artery)) : lostArtery;
                gone = n <= 12 ? own - Pieces().Sum(g => g.FilledCount) : gone;
                parted = n <= 12 ? Pieces().Skip(1).Sum(g => g.FilledCount) : parted;
                rate = MathF.Max(rate, game.Cpu.BleedRate * 1e6f);
                var t = n * dt;
                down = down < 0f && game.Cpu.State != FighterState.Standing ? t : down;
                out_ = out_ < 0f && game.Cpu.Consciousness < 0.1f ? t : out_;
                dead = game.Cpu.IsDead ? t : dead;
                at5 = t < 5f ? game.Cpu.BloodLoss : at5;
            }

            var cell = part.Body.Grid.CellVolume * 1e6f;
            lines[i] = $"{kind,-17} {place}\t抜けた {gone,4} セル（{gone * cell,5:0} cm³、部位の {100f * gone / own:0}%、断たれた先 {100f * parted / own:0}%） 骨が断たれた {severed} 動脈 {part.Body.Grid.Initial(Voxels.BoxerAnatomy.Artery)} セル中 {lostArtery} 出血 最大 {rate,4:0} ml/s 5 s で血 −{at5 * 100f:0}% 倒れる {Time(down)} 気を失う {Time(out_)} 死 {Time(dead)}（{game.Cpu.DeathCause}） 点 {points:0.0}";
        });
        foreach (var line in lines)
        {
            Console.WriteLine(line);
        }

        static string Time(float t) => t < 0f ? "-" : t.ToString("0.0", CultureInfo.InvariantCulture) + " s";
    }

    /// <summary>傷を測る・撮る部位。</summary>
    internal static readonly string[] Places = ["心臓", "腹", "上腕", "腿", "頭"];

    /// <summary>構えて立つ相手の部位の真ん中へ、1.5 m から 1 発撃つ（銃は宙に置く: 当たりの所を揃える）。撃った部位と弾の向きを返す。</summary>
    internal static (Voxels.VoxelPart Part, Vector3 Way) ShootAt(BoxingGame game, WeaponKind kind, string place)
    {
        var parts = game.Cpu.Parts;
        var part = game.Cpu.Voxels!.PartOf((place switch { "心臓" => parts.Chest, "腹" => parts.Abdomen, "上腕" => parts.LeftUpperArm, "腿" => parts.LeftThigh, _ => (int?)parts.Head }) ?? parts.Chest)!;
        var at = place == "心臓" ? Heart(part) : game.World.GetState(part.Body.BodyId).Position;
        var way = Vector3.Normalize((at - game.Player.ChestPosition) with { Y = 0f });
        if (place is "上腕" or "腿")
        {
            way = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, way) * -1f); // 手足は横から（胴を先に通らない）
        }

        var turn = GunHandling.Pointing(way, default, 0f);
        var gun = game.AddWeapon(kind, at - (way * 1.5f) - Vector3.Transform(FirearmSpec.For(kind).Muzzle, turn), turn);
        game.Discharge(gun, gun.Firearm!, null);
        return (part, way);
    }

    private static Vector3 Heart(Voxels.VoxelPart part)
    {
        var (grid, sum, count) = (part.Body.Grid, Vector3.Zero, 0);
        for (var i = 0; i < grid.CellCount; i++)
        {
            if (grid.MaterialAt(i) == Voxels.BoxerAnatomy.Heart)
            {
                var (x, y, z) = grid.Coordinates(i);
                (sum, count) = (sum + grid.CellCenter(x, y, z), count + 1);
            }
        }

        return Vector3.Transform(sum / Math.Max(1, count), part.Body.GridToWorld());
    }

    /// <summary>撃たない同じ試合（引き金を <paramref name="holdFrom"/> 歩目から引かない）の、銃と胸の位置。</summary>
    private static List<(Vector3 Gun, Vector3 Chest)> Unfired(WeaponKind kind, int seed, int holdFrom, int steps)
    {
        var shooter = new Shooter(reload: false) { Aside = true };
        using var game = RecoilMatch(kind, seed, shooter);
        var track = new List<(Vector3, Vector3)>();
        for (var i = 0; i < steps; i++)
        {
            shooter.Hold = i >= holdFrom;
            game.Step(default, 1f / 240f);
            track.Add((game.FirearmSenseOf(game.Player)?.Position ?? track[^1].Item1, game.Player.ChestPosition));
        }

        return track;
    }

    private static BoxingGame RecoilMatch(WeaponKind kind, int seed, Shooter shooter) =>
        new(seed: seed, corners: new BoxingCorners("champion", _ => new StandGuard(), _ => shooter, PlayerWeapon: kind, PlayerTwoHanded: true, Ring: RingLayout.Weapons, Referee: false));

    /// <summary>1 発だけ撃って、撃った人の動きを読む: 銃口の上がり・銃と胸が後ろへ動いた量（撃たない同じ試合との差）・戻るまでの時間。</summary>
    private static void Recoil(WeaponKind kind, int seed, bool trace)
    {
        var shooter = new Shooter(reload: false) { Aside = true };
        using var game = new BoxingGame(seed: seed, corners: new BoxingCorners("champion", _ => new StandGuard(), _ => shooter, PlayerWeapon: kind, PlayerTwoHanded: true, Ring: RingLayout.Weapons, Referee: false));
        const float dt = 1f / 240f;
        var (at, pitch0, way) = (-1f, 0f, Vector3.Zero);
        var (rise, riseAt, back, backAt, sway, swayAt, settled) = (0f, 0f, 0f, 0f, 0f, 0f, 0f);
        var line = new List<string>();
        List<(Vector3 Gun, Vector3 Chest)> still = [];
        var origin = Vector3.Zero;
        var (bore, butt) = (0f, 0f);
        for (var i = 0; i < 5f / dt && (at < 0f || i * dt < at + 2.5f); i++)
        {
            var t = i * dt;
            if (game.FirearmSenseOf(game.Player) is not { } before)
            {
                break;
            }

            game.Step(default, dt);
            if (at < 0f && game.Shots.Count > 0)
            {
                (at, way) = (t, before.Forward);
                origin = game.World.GetState(game.Player.Parts.Pelvis).Position;
                still = Unfired(kind, seed, i - 2, i + 1 + (int)(2.5f / dt)); // 引き金は 1〜2 歩前から引かれている
                pitch0 = MathF.Asin(before.Forward.Y);
                var top = Vector3.Transform(Vector3.UnitX, before.Orientation);
                bore = Vector3.Dot(game.Shots[0].Muzzle - game.FirearmSenseOf(game.Player)!.Value.Position, top);
                butt = before.Spec.Butt is { } end ? Vector3.Dot(before.At(end) - before.Position, top) : 0f;
                shooter.Hold = true;
            }

            if (at < 0f || game.FirearmSenseOf(game.Player) is not { } g)
            {
                continue;
            }

            var since = t - at;
            var up = (MathF.Asin(Math.Clamp(g.Forward.Y, -1f, 1f)) - pitch0) * 180f / MathF.PI;
            var gunBack = -Vector3.Dot(g.Position - still[Math.Min(i, still.Count - 1)].Gun, way);
            var chestBack = -Vector3.Dot(game.Player.ChestPosition - still[Math.Min(i, still.Count - 1)].Chest, way);
            (rise, riseAt) = up > rise ? (up, since) : (rise, riseAt);
            (back, backAt) = gunBack > back ? (gunBack, since) : (back, backAt);
            (sway, swayAt) = chestBack > sway ? (chestBack, since) : (sway, swayAt);
            settled = up > 0.25f * rise ? since : settled;
            if (trace && i % 6 == 0)
            {
                line.Add($"{since * 1000f:0}ms {up:0.0}°/{gunBack * 100f:0.0}/{chestBack * 100f:0.0}cm 足 {Foot(game.Player.Parts.LeftFoot):0}/{Foot(game.Player.Parts.RightFoot):0} 腰 {Foot(game.Player.Parts.Pelvis):0}");

                float Foot(int body) => -100f * Vector3.Dot(game.World.GetState(body).Position - origin, way);
            }
        }

        Console.WriteLine($"{kind,-18} 銃口 +{rise:0.0}°（{riseAt * 1000f:0} ms） 銃 {back * 100f:0.0} cm 後ろ（{backAt * 1000f:0} ms） 胸 {sway * 100f:0.0} cm 後ろ（{swayAt * 1000f:0} ms） 戻り {settled * 1000f:0} ms  銃身の線は重心の {bore * 100f:0.0} cm 上・銃床は {butt * 100f:0.0} cm");
        if (trace)
        {
            Console.WriteLine("  " + string.Join(" | ", line));
        }
    }

    private static void Measure(WeaponKind kind, float seconds, int seed, bool trace)
    {
        var shooter = new Shooter();
        using var game = new BoxingGame(seed: seed, corners: new BoxingCorners("champion", _ => new StandGuard(), _ => shooter, PlayerWeapon: kind, PlayerTwoHanded: true, Ring: RingLayout.Weapons, Referee: false));
        var spec = FirearmSpec.For(kind);
        const float dt = 1f / 240f;
        var shots = new List<float>();
        var rises = new List<float>();
        var misses = new List<float>();
        var hits = new Dictionary<BulletOutcome, int>();
        var bodyHits = 0;
        var reloadFrom = -1f;
        var reloads = new List<float>();
        var (peak, before, firstShot, downAt) = (0f, 0f, -1f, -1f);
        var clock = new System.Diagnostics.Stopwatch();
        var (steps, slowest) = (0, 0.0);
        Console.WriteLine($"── {kind}  質量 {Weapon.MassOf(kind):0.00} kg  1 発の反動 {spec.RecoilImpulse:0.00} N·s");
        for (var i = 0; i < seconds / dt; i++)
        {
            var t = i * dt;
            var miss = shooter.Handling.AimError;
            clock.Start();
            var from = clock.Elapsed.TotalMilliseconds;
            game.Step(default, dt);
            clock.Stop();
            slowest = Math.Max(slowest, i > 240 ? clock.Elapsed.TotalMilliseconds - from : 0);
            steps++;
            firstShot = firstShot < 0f && game.Shots.Count > 0 ? t : firstShot;
            downAt = downAt < 0f && game.Cpu.State != FighterState.Standing ? t : downAt;
            var gun = game.FirearmSenseOf(game.Player);
            if (gun is not { } g)
            {
                Console.WriteLine($"  t={t:0.00} 銃を放した");
                break;
            }

            var pitch = MathF.Asin(Math.Clamp(g.Forward.Y, -1f, 1f)) * 180f / MathF.PI;
            peak = MathF.Max(peak, pitch);
            foreach (var shot in game.Shots)
            {
                if (shots.Count > 0)
                {
                    rises.Add(peak - before);
                }

                (before, peak) = (pitch, pitch);
                shots.Add(t);
                misses.Add(miss);
                _ = shot;
            }

            foreach (var hit in game.BulletHits)
            {
                hits[hit.Outcome] = hits.GetValueOrDefault(hit.Outcome) + 1;
                bodyHits += hit.Victim is not null && hit.Outcome != BulletOutcome.Ricochet ? 1 : 0;
                if (trace)
                {
                    Console.WriteLine($"  t={t:0.000} 弾 {hit.Outcome} {hit.Part?.ToString() ?? "物"} 材質{hit.Material} {hit.Speed:0} → {hit.ExitSpeed:0} m/s 深さ {hit.Depth * 100f:0.0} cm");
                }
            }

            if (trace)
            {
                foreach (var s in game.RecentSevers)
                {
                    Console.WriteLine($"  t={t:0.000} 断たれた {(s.Victim == game.Cpu ? "相手" : "自分")} 強さ {s.Strength:0.00} 体 {s.Body}");
                }

                foreach (var w in game.WeaponHits.Concat(game.SelfWeaponHits))
                {
                    Console.WriteLine($"  t={t:0.000} 銃で打った {(w.Victim == game.Cpu ? "相手" : "自分")} {w.Part} セル {w.Cells} 速さ {w.Speed:0.0} m/s 運動量 {w.Momentum:0.0} N·s");
                }
            }

            foreach (var e in game.FirearmEvents)
            {
                if (e.Kind == FirearmEventKind.MagazineOut || (e.Kind == FirearmEventKind.Grab && spec.Feed == FeedKind.Tube && reloadFrom < 0f))
                {
                    reloadFrom = t;
                }

                if (trace)
                {
                    Console.WriteLine($"  t={t:0.000} {e.Kind}");
                }
            }

            if (reloadFrom >= 0f && shooter.Handling.Reloading == GunHandling.Stage.None)
            {
                reloads.Add(t - reloadFrom);
                reloadFrom = -1f;
            }

            if (trace && i % 12 == 0)
            {
                Console.WriteLine($"  t={t:0.00} {shooter.Handling.Reloading,-7} 残 {g.Rounds}+{(g.Chambered ? 1 : 0)} 動 {g.Action:0.00} 添 {(g.Supported ? 1 : 0)} 上向き {pitch,6:0.0}° 外れ {shooter.Handling.AimError:0.00} m 持 {g.Carried} 手→弾入れ {Vector3.Distance(g.OffFist, g.Pouch):0.00} 手→口 {Vector3.Distance(g.OffFist, g.At(spec.LoadPort)):0.00} 立 {game.Player.State}/{game.Cpu.State}{(game.Cpu.IsDead ? "死" : "")}");
            }
        }

        var body = game.Cpu.Voxels!;
        Console.WriteLine($"  相手の体: 血 −{game.Cpu.BloodLoss * 100f:0}% 出血 {game.Cpu.BleedRate * 1e6f:0} ml/s 脳の働き {game.Cpu.BrainPerfusion:0.00} 意識 {game.Cpu.Consciousness:0.00} 倒れるまで {(downAt < 0f ? "-" : (downAt - firstShot).ToString("0.0", CultureInfo.InvariantCulture))} s  失った割合 "
            + string.Join(" ", new[] { Voxels.BoxerAnatomy.Heart, Voxels.BoxerAnatomy.Lung, Voxels.BoxerAnatomy.Liver, Voxels.BoxerAnatomy.Muscle, Voxels.BoxerAnatomy.Bone, Voxels.BoxerAnatomy.Artery }
                .Select(m => $"{Voxels.BoxerAnatomy.Palette[m].Name} {Lost(body, m):0.00}")) + $"  1 歩の時間 平均 {clock.Elapsed.TotalMilliseconds / Math.Max(1, steps):0.0} ms 最大 {slowest:0.0} ms");
        static float Lost(Voxels.BoxerBody body, byte m)
        {
            var (left, start) = (body.Parts.Sum(p => p.Body.Grid.Remaining(m)), body.Parts.Sum(p => p.Body.Grid.Initial(m)));
            return start == 0 ? 0f : 1f - ((float)left / start);
        }

        string Mean(List<float> values, string format) => values.Count == 0 ? "-" : values.Average().ToString(format, CultureInfo.InvariantCulture);
        var gaps = shots.Zip(shots.Skip(1), (a, b) => b - a).ToList();
        Console.WriteLine($"  撃った {shots.Count} 回  間隔の中央 {(gaps.Count == 0 ? "-" : gaps.Order().ElementAt(gaps.Count / 2).ToString("0.000", CultureInfo.InvariantCulture))} s  撃つたびの銃口の上がり 平均 {Mean(rises, "0.0")}°  撃った時の照準の外れ 平均 {Mean(misses, "0.000")} m");
        Console.WriteLine($"  弾の当たり {string.Join(" ", hits.Select(h => $"{h.Key}={h.Value}"))}  体に入った {bodyHits}  込める時間 {string.Join(", ", reloads.Select(r => r.ToString("0.0", CultureInfo.InvariantCulture)))} s  相手 {(game.Cpu.IsDead ? "死" : game.Cpu.State.ToString())}");
    }
}
