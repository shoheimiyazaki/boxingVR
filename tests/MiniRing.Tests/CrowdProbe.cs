using System.Diagnostics;
using System.Globalization;
using MiniRing.Bots;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>
/// 調べもの（通常の実行から外す）: レストランの会場（段 S4）の NPC が立つ・歩く・倒れるか、1 秒ごとに状態を出す。
/// <c>CROWD_SECONDS</c>（既定 10）・<c>CROWD_SEED</c>（既定 1）。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class CrowdProbe
{
    [TestMethod]
    public void RestaurantCrowd_Timeline()
    {
        var seconds = float.Parse(Environment.GetEnvironmentVariable("CROWD_SECONDS") ?? "10", CultureInfo.InvariantCulture);
        var seed = int.Parse(Environment.GetEnvironmentVariable("CROWD_SEED") ?? "1", CultureInfo.InvariantCulture);
        var venue = VenueCatalog.Load(Environment.GetEnvironmentVariable("CROWD_VENUE") ?? "restaurant");
        var corners = BotCatalog.Corners("champion") with { RedBotStyle = BotCatalog.Swarmer, Venue = venue };
        var build = Stopwatch.StartNew();
        using var game = new BoxingGame(seed: seed, corners: corners);
        Console.WriteLine($"build {build.ElapsedMilliseconds} ms, crowd {game.Crowd.Count}, weapons {game.Weapons.Count}, mass {string.Join(",", game.Crowd.Select(f => f.TotalMass.ToString("0", CultureInfo.InvariantCulture)))} (player {game.Player.TotalMass:0})");
        var watch = Stopwatch.StartNew();
        var frames = (int)(seconds * 60f);
        for (var i = 1; i <= frames; i++)
        {
            game.Step(default, 1f / 60f);
            if (i % 60 == 0)
            {
                var line = string.Join(" ", game.Crowd.Select((f, k) =>
                    $"{k}:{f.State.ToString()[0]}{(f.IsDead ? "x" : "")} p{f.PelvisPosition.Y - game.Ring.SurfaceHeight:0.00}@({f.PelvisPosition.X - game.Ring.SurfaceCenter.X:0.0},{f.PelvisPosition.Z - game.Ring.SurfaceCenter.Z:0.0}){(f.Wields(Hand.Right) ? "T" : "")}"));
                Console.WriteLine($"t={i / 60f:0} {watch.Elapsed.TotalMilliseconds / i:0.0} ms/frame R{game.Player.State.ToString()[0]} B{game.Cpu.State.ToString()[0]} | {line}");
                var c = game.Ring.SurfaceCenter;
                Console.WriteLine("  props " + string.Join(" ", game.Weapons.Where(w => w.Kind is Weapons.WeaponKind.Table or Weapons.WeaponKind.Chair).Select(w => game.World.GetState(w.Body.BodyId).Position - c).Select(p => $"({p.X:0.0},{p.Y:0.00},{p.Z:0.0})")));
            }
        }
    }

    /// <summary>
    /// NPC の速さと選手との関わりの表（種 1〜6 を並べて 30 秒ずつ）: NPC ごとの平均と 9 割の速さ・立っている割合・選手に触れるほど近い時間・
    /// 選手から受けた / 選手へ当てた当たり（拳 + 物）・掴んでいた時間、試合の側は選手のダウンと、選手どうしの当たりの数。変える前と後に同じ表で比べる。
    /// </summary>
    [TestMethod]
    public void RestaurantCrowd_InteractionTable()
    {
        const float seconds = 30f;
        var lines = new string[6];
        Parallel.For(0, lines.Length, s => lines[s] = Interaction(s + 1, seconds));
        foreach (var line in lines)
        {
            Console.WriteLine(line);
        }
    }

    /// <summary>
    /// 突き飛ばしの 1 回ごとに、手が選手の体のどこまで届いたか（いちばん近い部位の中心まで）・手の速さ・選手の胸の速さの変わり方・当たりの記録の有無。
    /// </summary>
    [TestMethod]
    public void RestaurantCrowd_ShoveReach()
    {
        var venue = VenueCatalog.Get("restaurant") with { Crowd = [new VenueExtra(VenueExtra.Onlooker, [-1.9f, 0f, 0.1f], Ring: 1.2f, Temper: 1f), new VenueExtra(VenueExtra.Onlooker, [1.9f, 0f, 0.1f], Ring: 1.2f, Temper: 1f)] };
        var texts = new string[4];
        Parallel.For(0, texts.Length, s =>
        {
            using var game = new BoxingGame(seed: s + 1, corners: BotCatalog.Corners("champion") with { RedBotStyle = BotCatalog.Swarmer, Venue = venue });
            var text = new System.Text.StringBuilder();
            var near = new float[2];
            var fast = new float[2];
            var hits = new int[2];
            var was = new bool[2];
            for (var i = 0; i < 12 * 60; i++)
            {
                game.Step(default, 1f / 60f);
                for (var k = 0; k < 2; k++)
                {
                    var npc = game.Crowd[k];
                    var shoving = game.CrowdMinds[k].Act == MiniRing.Crowd.CrowdAct.Shove;
                    if (shoving && !was[k])
                    {
                        (near[k], fast[k], hits[k]) = (float.MaxValue, 0f, 0);
                    }

                    if (shoving)
                    {
                        foreach (var hand in new[] { Hand.Left, Hand.Right })
                        {
                            var at = npc.GloveCenter(hand);
                            var d = game.AllFighters.SelectMany(f => f.AllParts).Min(p => System.Numerics.Vector3.Distance(game.World.GetState(p).Position, at));
                            near[k] = MathF.Min(near[k], d);
                        }

                        fast[k] = MathF.Max(fast[k], game.World.GetState(npc.GloveBody(Hand.Left)).LinearVelocity.Length());
                        hits[k] += game.RecentHits.Count(h => h.Attacker == npc) + game.WeaponHits.Count(h => h.Attacker == npc);
                    }
                    else if (was[k])
                    {
                        text.Append(CultureInfo.InvariantCulture, $"seed {s + 1} t {i / 60f:0.0} n{k} {npc.State} nearest {near[k]:0.00} m hand {fast[k]:0.0} m/s hits {hits[k]}\n");
                    }

                    was[k] = shoving;
                }
            }

            text.Append(CultureInfo.InvariantCulture, $"seed {s + 1} outside {game.AllFighters.Sum(f => f.Condition.TotalDamage - game.ScoredAgainst(f)):0.00}\n");
            texts[s] = text.ToString();
        });
        Console.WriteLine(string.Concat(texts));
    }

    /// <summary>
    /// 肩と肘をつなぐ肉の保持力を、選手と NPC（粗いセル）で比べる。
    /// </summary>
    [TestMethod]
    public void RestaurantCrowd_JointHold()
    {
        using var game = new BoxingGame(seed: 1, corners: BotCatalog.Corners("champion") with { RedBotStyle = BotCatalog.Swarmer, Venue = VenueCatalog.Get("restaurant") });
        foreach (var f in new[] { game.Player, game.Crowd[0], game.Crowd[2] })
        {
            var parts = f.Voxels!.Parts.Select(p => p.Body.BodyId).ToList();
            foreach (var a in parts)
            {
                foreach (var b in parts.Where(b => f.Voxels.JointContactCount(a, b).Total > 0))
                {
                    Console.WriteLine($"{f.Name} {f.KindOf(a)}->{f.KindOf(b)} pairs {f.Voxels.JointContactCount(a, b).Total} hold {f.Voxels.JointHoldNow(a, b):0} N");
                }
            }
        }
    }

    /// <summary>
    /// 選手の骨折・切断が NPC のせいかを見る対照: 同じ種（1〜12、20 秒）を NPC ありとなしで回し、骨折・切断の数と、そのときの骨折の出どころ・掴み・NPC の当たりを並べる。
    /// </summary>
    [TestMethod]
    public void RestaurantCrowd_SeverControl()
    {
        const int seeds = 12;
        var lines = new string[2 * seeds];
        Parallel.For(0, lines.Length, i => lines[i] = Interaction((i / 2) + 1, 20f, crowd: i % 2 == 0));
        foreach (var line in lines)
        {
            Console.WriteLine(line.Split('\n')[0]);
        }
    }

    /// <summary>
    /// 切断の直前 0.6 秒の中身: 腕の関節の引き ÷ 保持力と、NPC の手が掴んでいる部位・その拘束の力・していること・当たり。<c>CROWD_SEEDS</c>（既定 5,7,9,10）。
    /// </summary>
    [TestMethod]
    public void RestaurantCrowd_SeverDetail()
    {
        var seeds = (Environment.GetEnvironmentVariable("CROWD_SEEDS") ?? "5,7,9,10").Split(',').Select(int.Parse).ToArray();
        var texts = new string[seeds.Length];
        Parallel.For(0, seeds.Length, i => texts[i] = SeverDetail(seeds[i], 7f));
        foreach (var text in texts)
        {
            Console.WriteLine(text);
        }
    }

    /// <summary>店員が転ぶ押しの強さ: 全身へ足す速さ [m/s] ごとに、倒れたか・トレイを放したか。</summary>
    [TestMethod]
    public void RestaurantWaiter_PushToFall()
    {
        var speeds = new[] { 3f, 4f, 5f, 6f, 8f };
        var lines = new string[speeds.Length];
        Parallel.For(0, speeds.Length, i =>
        {
            var corners = BotCatalog.Corners("champion") with { RedBotStyle = BotCatalog.Swarmer, Venue = VenueCatalog.Get("restaurant") };
            using var game = new BoxingGame(corners: corners);
            for (var k = 0; k < 60; k++)
            {
                game.Step(default, 1f / 60f);
            }

            var waiter = game.Crowd[0];
            foreach (var part in waiter.AllParts)
            {
                game.World.SetLinearVelocity(part, game.World.GetState(part).LinearVelocity + new System.Numerics.Vector3(0f, 0f, -speeds[i]));
            }

            var fellAt = float.NaN;
            for (var k = 0; k < 180; k++)
            {
                game.Step(default, 1f / 60f);
                fellAt = float.IsNaN(fellAt) && waiter.State != FighterState.Standing ? k / 60f : fellAt;
            }

            lines[i] = $"push {speeds[i]} m/s: fell at {fellAt:0.00} s, holds tray {waiter.Wields(BoxingGame.WeaponHand)}, state {waiter.State}";
        });
        foreach (var line in lines)
        {
            Console.WriteLine(line);
        }
    }

    private static string SeverDetail(int seed, float seconds)
    {
        var corners = BotCatalog.Corners("champion") with { RedBotStyle = BotCatalog.Swarmer, Venue = VenueCatalog.Get("restaurant") };
        using var game = new BoxingGame(seed: seed, corners: corners);
        var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        var loads = typeof(Fighter).GetField("_jointLoad", flags)!;
        var recent = new Queue<string>();
        for (var i = 0; i < (int)(seconds * 60f); i++)
        {
            game.Step(default, 1f / 60f);
            Fighter[] fighters = [game.Player, game.Cpu];
            var line = new System.Text.StringBuilder(string.Create(CultureInfo.InvariantCulture, $"  {i / 60f:0.00}"));
            foreach (var f in fighters)
            {
                var load = (float[])loads.GetValue(f)!;
                line.Append(f == game.Player ? " red" : " blue");
                for (var j = 0; j < load.Length; j++)
                {
                    if (load[j] > 250f)
                    {
                        line.Append(string.Create(CultureInfo.InvariantCulture, $" {f.KindOf(f.ChildOf(j))}:{load[j]:0}N"));
                    }
                }
            }

            for (var k = 0; k < game.Crowd.Count; k++)
            {
                var npc = game.Crowd[k];
                line.Append(CultureInfo.InvariantCulture, $" | {k}{game.CrowdMinds[k].Act}");
                foreach (var hand in new[] { Hand.Left, Hand.Right })
                {
                    if (npc.GrabbedKind(hand) is { } kind)
                    {
                        line.Append(CultureInfo.InvariantCulture, $" {hand}:{kind}:{npc.GripForce(hand):0}N");
                    }
                }
            }

            foreach (var h in game.WeaponHits.Where(h => h.Victim is { } v && fighters.Contains(v)))
            {
                line.Append(CultureInfo.InvariantCulture, $" HIT {h}");
            }

            recent.Enqueue(line.ToString());
            if (recent.Count > 30)
            {
                recent.Dequeue();
            }

            if (game.RecentSevers.Any(s => s.Victim is { } v && fighters.Contains(v)))
            {
                return $"seed {seed} SEVER\n" + string.Join("\n", recent.Select(r => r.Length > 700 ? r[..700] : r));
            }
        }

        return $"seed {seed}: no sever";
    }

    /// <summary>
    /// 選手が店の床の外へ出るか: 動画と同じ組み立ての試合を種 1〜12・30 秒、NPC ありとなしで回し、床の外へ落ちた時刻と、落ちる前 6 秒の位置・速さ・NPC のしていることを出す。
    /// </summary>
    [TestMethod]
    public void RestaurantCrowd_OffTheFloor()
    {
        const int seeds = 12;
        var texts = new string[2 * seeds];
        Parallel.For(0, texts.Length, i => texts[i] = OffTheFloor((i / 2) + 1, crowd: i % 2 == 0));
        foreach (var text in texts)
        {
            Console.WriteLine(text);
        }
    }

    private static string OffTheFloor(int seed, bool crowd)
    {
        var venue = VenueCatalog.Get("restaurant");
        var (red, blue) = (Contender.Named("champion"), Contender.Named("swarmer"));
        var corners = MiniRing.Characters.CharacterBout.Corners(red, blue, seed, Weapons.HandWear.Glove, Weapons.HandWear.Glove, null, null, s => blue.Create(s), s => red.Create(s))
            with { Venue = crowd ? venue : venue with { Crowd = [] } };
        using var game = new BoxingGame(seed: seed, corners: corners);
        var origin = game.Ring.SurfaceCenter;
        var name = $"seed {seed}{(crowd ? "" : " (no crowd)")}";
        var recent = new Queue<string>();
        var (farX, nearZ) = (0f, 0f);
        for (var i = 0; i < 30 * 60; i++)
        {
            game.Step(default, 1f / 60f);
            var line = new System.Text.StringBuilder(string.Create(CultureInfo.InvariantCulture, $"  {i / 60f:0.00}"));
            foreach (var f in new[] { game.Player, game.Cpu })
            {
                var (p, v) = (f.PelvisPosition - origin, f.CenterOfMassVelocity);
                (farX, nearZ) = (MathF.Max(farX, MathF.Abs(p.X)), MathF.Min(nearZ, p.Z));
                line.Append(CultureInfo.InvariantCulture, $" {(f == game.Player ? "red" : "blue")} {f.State.ToString()[0]} ({p.X:0.0},{p.Y:0.00},{p.Z:0.0}) v({v.X:0.0},{v.Z:0.0})");
                if (p.Y < -0.3f)
                {
                    return $"{name}: {(f == game.Player ? "red" : "blue")} OFF at {i / 60f:0.0} s\n" + string.Join("\n", recent);
                }
            }

            for (var k = 0; k < game.Crowd.Count; k++)
            {
                line.Append(CultureInfo.InvariantCulture, $" {k}{game.CrowdMinds[k].Act}{(game.Crowd[k].IsHolding(Hand.Left) || game.Crowd[k].IsHolding(Hand.Right) ? "*" + game.CrowdMinds[k].Target : "")}");
            }

            if (i % 15 == 0)
            {
                recent.Enqueue(line.ToString());
                if (recent.Count > 24)
                {
                    recent.Dequeue();
                }
            }
        }

        return $"{name}: stays, |x| max {farX:0.0}, z min {nearZ:0.0}";
    }

    private static string Interaction(int seed, float seconds, bool crowd = true)
    {
        var venue = VenueCatalog.Get("restaurant");
        venue = crowd ? venue : venue with { Crowd = [] };
        var corners = BotCatalog.Corners("champion") with { RedBotStyle = BotCatalog.Swarmer, Venue = venue };
        using var game = new BoxingGame(seed: seed, corners: corners);
        var n = game.Crowd.Count;
        var speeds = Enumerable.Range(0, n).Select(_ => new List<float>()).ToArray();
        var standing = new int[n];
        var near = new int[n];
        var taken = new int[n];
        var given = new int[n];
        var holding = new int[n];
        var falls = 0;
        var npcFalls = new int[n];
        var npcUp = Enumerable.Repeat(true, n).ToArray();
        var out_ = new int[n];
        var between = 0;
        var up = new[] { true, true };
        var severs = new List<string>();
        var npcSevers = new List<string>();
        var npcHit = float.NegativeInfinity;
        var frames = (int)(seconds * 60f);
        for (var i = 0; i < frames; i++)
        {
            game.Step(default, 1f / 60f);
            Fighter[] fighters = [game.Player, game.Cpu];
            for (var f = 0; f < 2; f++)
            {
                var stands = fighters[f].State == FighterState.Standing;
                falls += up[f] && !stands ? 1 : 0;
                up[f] = stands;
            }

            foreach (var b in game.BrokenBones.Where(b => fighters.Contains(b.Victim)))
            {
                var grips = game.Crowd.Count(c => c.IsHolding(Hand.Left) || c.IsHolding(Hand.Right));
                severs.Add($"{(b.Victim == game.Player ? "red" : "blue")} BONE {b.Part}{(b.Bent ? " bent" : "")} at {i / 60f:0.0} s src='{b.Source}' {b.Victim.State} grips {grips} lastNpcHit {(i / 60f) - npcHit:0.0} s ago");
            }

            foreach (var s in game.RecentSevers.Where(s => s.Victim is { } v && game.Crowd.Contains(v)))
            {
                npcSevers.Add($"n{game.Crowd.ToList().IndexOf(s.Victim!)} {s.Victim!.KindOf(s.Body)} off {i / 60f:0.0} s");
            }

            foreach (var b in game.BrokenBones.Where(b => game.Crowd.Contains(b.Victim)))
            {
                npcSevers.Add($"n{game.Crowd.ToList().IndexOf(b.Victim)} {b.Part} {b.Source} {i / 60f:0.0} s");
            }

            if (game.RecentHits.Any(h => game.Crowd.Contains(h.Attacker)) || game.WeaponHits.Any(h => h.Attacker is { } a && game.Crowd.Contains(a)))
            {
                npcHit = i / 60f;
            }

            foreach (var s in game.RecentSevers.Where(s => s.Victim is { } v && fighters.Contains(v)))
            {
                var victim = s.Victim!;
                var closest = game.Crowd.Count == 0 ? float.NaN : game.Crowd.Min(c => System.Numerics.Vector3.Distance(c.CenterOfMass with { Y = 0f }, s.Position with { Y = 0f }));
                severs.Add($"{(victim == game.Player ? "red" : "blue")} part {victim.AllParts.ToList().IndexOf(s.Body)} at {i / 60f:0.0} s {victim.State}, npc {closest:0.0} m");
            }

            between += game.RecentHits.Count(h => !game.Crowd.Contains(h.Attacker) && !game.Crowd.Contains(h.Victim));
            for (var k = 0; k < n; k++)
            {
                var npc = game.Crowd[k];
                var v = npc.CenterOfMassVelocity;
                speeds[k].Add(MathF.Sqrt((v.X * v.X) + (v.Z * v.Z)));
                var stands = npc.State == FighterState.Standing;
                standing[k] += stands ? 1 : 0;
                npcFalls[k] += npcUp[k] && !stands ? 1 : 0;
                npcUp[k] = stands;
                out_[k] += npc.Consciousness < 0.3f ? 1 : 0;
                near[k] += fighters.Any(f => System.Numerics.Vector3.Distance(f.CenterOfMass, npc.CenterOfMass) < 0.7f) ? 1 : 0;
                holding[k] += npc.IsHolding(Hand.Left) || npc.IsHolding(Hand.Right) ? 1 : 0;
                taken[k] += game.RecentHits.Count(h => h.Victim == npc && fighters.Contains(h.Attacker));
                given[k] += game.RecentHits.Count(h => h.Attacker == npc && fighters.Contains(h.Victim)) + game.WeaponHits.Count(h => h.Attacker == npc && fighters.Contains(h.Victim));
            }
        }

        var table = string.Join("\n", Enumerable.Range(0, n).Select(k =>
        {
            speeds[k].Sort();
            return $"   {k} {venue.Crowd![k].Role,-8} speed mean {speeds[k].Average():0.00} p90 {speeds[k][(int)(0.9f * speeds[k].Count)]:0.00} m/s, stands {standing[k] / (float)frames:P0}, falls {npcFalls[k]}, out {out_[k] / (float)frames:P0}{(game.Crowd[k].IsDead ? " DEAD" : "")}, near {near[k] / 60f:0.0} s, taken {taken[k]}, given {given[k]}, holds {holding[k] / 60f:0.0} s, shoves {game.CrowdMinds[k].Shoves}, pulls {game.CrowdMinds[k].Pulls}, throws {game.CrowdMinds[k].Throws}{(game.Crowd[k].IsDead ? ", DEAD" : "")}";
        }));
        return $"seed {seed}{(crowd ? "" : " (no crowd)")}: fighter falls {falls}, hits between fighters {between}, wins {game.PlayerWins}-{game.CpuWins}, severs [{string.Join("; ", severs)}], npc breaks [{string.Join("; ", npcSevers)}]\n{table}";
    }
}
