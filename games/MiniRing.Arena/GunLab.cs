using System.Globalization;
using System.Numerics;
using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Arena;

/// <summary>
/// <c>gunlab</c>（docs/FIREARMS.md）: 3 種の銃を同じ体・同じ標的（構えて立つ相手）で撃ち、反動・まとまり・撃つ間隔・込める時間・貫いた深さを数える。
/// 引数: <c>--gun pistol|shotgun|smg|all</c>・<c>--seconds 12</c>・<c>--seed 1</c>・<c>--trace</c>（0.05 s ごとの状態）・<c>--wall</c>（相手でなく壁を撃つ）。
/// </summary>
internal static class GunLab
{
    /// <summary>構えて、狙って、弾の続く限り撃ち、込め直して、また撃つ入力元。</summary>
    internal sealed class Shooter(bool reload = true) : IFighterControl
    {
        private float _settle;

        public GunHandling Handling { get; } = new();

        public bool Hold { get; set; }

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            if (sense.SelfFirearm is not { } gun)
            {
                return new StandGuard().Read(sense, dt);
            }

            _settle += dt;
            var face = (sense.OpponentChest - sense.Self.Origin) with { Y = 0f };
            var empty = GunHandling.Empty(gun);
            return Handling.Drive(sense, gun, new GunIntent(_settle > 0.5f ? sense.OpponentChest : null, _settle > 1.5f && !Hold, reload && (empty || Handling.Reloading != GunHandling.Stage.None)), Vector3.Zero, face, dt);
        }
    }

    public static int Run(string[] args)
    {
        string? Value(string name) => Array.IndexOf(args, name) is var i and >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        var seconds = float.Parse(Value("--seconds") ?? "12", CultureInfo.InvariantCulture);
        var seed = int.Parse(Value("--seed") ?? "1", CultureInfo.InvariantCulture);
        var kinds = (Value("--gun") ?? "all") switch
        {
            "pistol" => new[] { WeaponKind.Pistol },
            "shotgun" => [WeaponKind.Shotgun],
            "smg" => [WeaponKind.SubmachineGun],
            _ => [WeaponKind.Pistol, WeaponKind.Shotgun, WeaponKind.SubmachineGun],
        };
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var trace = args.Contains("--trace");
        foreach (var kind in kinds)
        {
            Measure(kind, seconds, seed, trace);
        }

        return 0;
    }

    private static void Measure(WeaponKind kind, float seconds, int seed, bool trace)
    {
        var shooter = new Shooter();
        using var game = new BoxingGame(seed: seed, corners: new BoxingCorners("champion", _ => new StandGuard(), _ => shooter, PlayerWeapon: kind, PlayerTwoHanded: true));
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
