using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Bots;
using MiniRing.Venues;

namespace MiniRing.Arena;

/// <summary>
/// 足場の会場でのボット同士の試合を数える（docs/plans/STAGES_PLAN.md 段 S1 の完了の条件 ②）: 自分から落ちた回数と、押し出されて（打たれて・投げられて）落ちた回数、
/// 落ちた体の死・生き残り。地形の読み（<see cref="TerrainRead"/>）を外した比べ（<c>--blind</c>: 入力元に足の下の面を見せない）も同じ種で回す。
/// <c>venuebout --venue building --red champion --blue swarmer --bouts 8 --seconds 60 [--blind] --out docs/arena/venuebout.md</c>
/// <para>
/// 落ちた: 腰が会場の基準の面（リングの面の中心だった高さ）より <see cref="LeftLevel"/> 下へ出た瞬間。押し出された: その前 <see cref="PushWindow"/> 秒の間に
/// 相手の打撃が入った（<see cref="BoxingGame.RecentHits"/>）か、投げられた（<see cref="BoxingGame.Thrown"/>）。それ以外で、立っていた（<see cref="FighterState.Standing"/>）なら
/// 自分から落ちた（足運びの失敗。地形の読みが減らすべきもの）、倒れていた・起き上がる途中なら転げ落ちた（倒れた体の動きで、足運びの外）。
/// 立っていても、落ちる前に水平の速さが <see cref="GlideSpeed"/> を超えたまま <see cref="GlideSeconds"/> 流れ続けていたら、体が流れて落ちた（歩く指令で止まらない体: 
/// 片足を振り出している最中に放ったステップの後、足が着かないまま減速が効かない。体の側の不具合で、足運びの判断の外。docs/plans/STAGES_PLAN.md §11 S1）。
/// </para>
/// </summary>
internal static class VenueBout
{
    /// <summary>落ちたとみなす、腰が基準の面より下へ出た深さ [m]（倒れて床に寝た腰は面の 0.1〜0.2 m 上）。</summary>
    public const float LeftLevel = 0.3f;

    /// <summary>押し出されたとみなす、落ちる前の打撃・投げからの時間 [s]（打たれてよろけ、端を踏み外すまで）。</summary>
    public const float PushWindow = 1.5f;

    public static int Run(Options o)
    {
        var venue = VenueOption.Get(o) ?? VenueCatalog.Get("building");
        var red = o.Get("red") ?? "champion";
        var blue = o.Get("blue") ?? "swarmer";
        var bouts = o.Int("bouts", 6, min: 1);
        var seconds = o.Float("seconds", 60f, min: 1f);
        var baseSeed = o.Int("seed", 1);
        var blind = o.Get("blind") is not null;
        Verbose = o.Get("verbose") is not null;
        Frames = o.Get("frames")?.Split(',');
        var tallies = new List<Tally>();
        for (var b = 0; b < bouts; b++)
        {
            var t = Bout(venue, red, blue, baseSeed + b, seconds, blind);
            tallies.Add(t);
            Console.WriteLine(t.Line());
        }

        var total = tallies.Aggregate(new Tally(0, 0, 0, 0, 0, 0, 0, 0, []), (a, t) => a.Add(t));
        var summary = string.Create(CultureInfo.InvariantCulture,
            $"{venue.Id} {red} vs {blue} {bouts} 試合 × {seconds:0} s{(blind ? "（地形を読まない）" : "")}: 立っていて自分から落ちた {total.SelfFalls}・体が流れて落ちた {total.GlideFalls}・倒れていて転げ落ちた {total.DownFalls}・押し出されて落ちた {total.PushedFalls}・落ちて死んだ {total.FallDeaths}・打たれて死んだ {total.OtherDeaths}・ラウンド {total.Rounds}");
        Console.WriteLine(summary);
        if (o.Get("out") is { } path)
        {
            var sb = new StringBuilder();
            sb.AppendLine(CultureInfo.InvariantCulture, $"# 足場の会場の試合（venuebout、{PhysicsVersions.Label}）");
            sb.AppendLine();
            sb.AppendLine(summary);
            sb.AppendLine();
            sb.AppendLine("| 種 | ラウンド | 立っていて自分から落ちた | 体が流れて落ちた | 倒れていて転げ落ちた | 押し出されて落ちた | 落ちて死んだ | 打たれて死んだ | 決着 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
            foreach (var t in tallies)
            {
                sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"| {t.Seed} | {t.Rounds} | {t.SelfFalls} | {t.GlideFalls} | {t.DownFalls} | {t.PushedFalls} | {t.FallDeaths} | {t.OtherDeaths} | {string.Join("; ", t.Calls)} |"));
            }

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.AppendAllText(path, sb.ToString() + Environment.NewLine);
            Console.WriteLine($"足した: {path}");
        }

        return 0;
    }

    /// <summary>1 試合の数え。</summary>
    internal sealed record Tally(int Seed, int Rounds, int SelfFalls, int GlideFalls, int DownFalls, int PushedFalls, int FallDeaths, int OtherDeaths, List<string> Calls)
    {
        public Tally Add(Tally t) => new(0, Rounds + t.Rounds, SelfFalls + t.SelfFalls, GlideFalls + t.GlideFalls, DownFalls + t.DownFalls, PushedFalls + t.PushedFalls, FallDeaths + t.FallDeaths, OtherDeaths + t.OtherDeaths, []);

        public string Line() => string.Create(CultureInfo.InvariantCulture,
            $"種 {Seed}: ラウンド {Rounds}・立っていて自分から落ちた {SelfFalls}・体が流れて落ちた {GlideFalls}・倒れていて転げ落ちた {DownFalls}・押し出されて落ちた {PushedFalls}・落ちて死んだ {FallDeaths}・打たれて死んだ {OtherDeaths}  {string.Join("; ", Calls)}");
    }

    /// <summary>落ちるたびに時刻・場所・体の状態を書き出す（<c>--verbose</c>）。</summary>
    private static bool Verbose { get; set; }

    /// <summary>立ったまま流れ続ける体を数える速さ [m/s] と長さ [s]（ステップの山 ≈ 1.6 m/s・減速 3 m/s² なら 0.5 s で止まる）。</summary>
    private const float GlideSpeed = 1.2f;

    /// <summary>1 歩ごとに書き出す区間と人（<c>--frames 4.8,5.6,blue</c>: 指令・重心と腰の速さ・脚のバネ・振り出している足）。</summary>
    private static string[]? Frames { get; set; }

    private const float GlideSeconds = 1f;

    private static readonly Dictionary<Fighter, float> Glides = [];

    /// <summary>落ちる前の 5 秒の様子（<c>--verbose</c>: 0.1 秒ごと）。</summary>
    private static readonly Dictionary<Fighter, Queue<string>> History = [];

    /// <summary>
    /// 1 試合（<paramref name="seconds"/> 秒。決着のたびにラウンドを作り直す）を回して数える。<paramref name="blind"/> なら両者に足の下の面を見せない
    /// （リングの無い会場でも、見えないロープのある既定の場 <see cref="RingLayout.DrillBoxing"/> の中にいると思って動く）。
    /// </summary>
    internal static Tally Bout(Venue venue, string red, string blue, int seed, float seconds, bool blind)
    {
        IFighterControl Wrap(IFighterControl c) => blind ? new BlindControl(c) : c;
        var cpu = BotCatalog.Corners(blue);
        var corners = cpu with
        {
            Cpu = s => Wrap(cpu.Cpu(s)),
            Player = s => Wrap(BotCatalog.Create(red, s)),
            PlayerName = red,
            Venue = venue,
        };
        using var game = new BoxingGame(null, seed, corners);
        Glides.Clear();
        History.Clear();
        var tally = new Tally(seed, 1, 0, 0, 0, 0, 0, 0, []);
        var lastPush = new Dictionary<Fighter, float>();
        var fallen = new HashSet<Fighter>();
        var dead = new HashSet<Fighter>();
        var clock = 0f;
        game.Thrown += (_, victim) => lastPush[victim] = clock;
        const float dt = 1f / 240f;
        var wasOver = false;
        for (; clock < seconds; clock += dt)
        {
            game.Step(default, dt);
            foreach (var hit in game.RecentHits)
            {
                lastPush[hit.Victim] = clock;
            }

            var level = game.Ring.SurfaceHeight - LeftLevel;
            if (Frames is [var from, var to, var who]
                && clock >= float.Parse(from, CultureInfo.InvariantCulture) && clock <= float.Parse(to, CultureInfo.InvariantCulture))
            {
                var f = who == "red" ? game.Player : game.Cpu;
                var c = f.LastCommand;
                var v = f.CenterOfMassVelocity;
                var pv = game.World.GetState(f.Parts.Pelvis).LinearVelocity;
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"F {clock:0.000} 歩 ({c.MoveWorld.X:0.00},{c.MoveWorld.Z:0.00}) 跳 ({c.Step.X:0.00},{c.Step.Z:0.00}) 重心 ({v.X:0.00},{v.Z:0.00}) 腰 ({pv.X:0.00},{pv.Z:0.00}) 加速 {f.DiagLocomotionAccel:0.0} 溜め {f.StepCharge:0.00} 足 {(f.Footwork.Pose(0).Swinging ? "S" : "-")}{(f.Footwork.Pose(1).Swinging ? "S" : "-")} 向き {f.Frame.Forward.X:0.00},{f.Frame.Forward.Z:0.00}"));
            }

            foreach (var f in new[] { game.Player, game.Cpu })
            {
                // 立ったまま速く流れ続ける体（調べもの、--verbose）: 水平の速さが GlideSpeed を超えたまま GlideSeconds 続いたら 1 行。
                var v = f.CenterOfMassVelocity;
                var fast = f.State == FighterState.Standing && new Vector2(v.X, v.Z).Length() > GlideSpeed;
                var run = fast ? (Glides.TryGetValue(f, out var g) ? g : 0f) + dt : 0f;
                Glides[f] = run;
                if (Verbose && run >= GlideSeconds && run - dt < GlideSeconds)
                {
                    Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"    種 {seed} {clock,5:0.0}s {(f == game.Player ? "red" : "blue")} 立ったまま {GlideSpeed} m/s より速く {GlideSeconds} s 流れた"));
                }
            }

            if (Verbose && (int)MathF.Round(clock * 240f) % 24 == 0)
            {
                foreach (var f in new[] { game.Player, game.Cpu })
                {
                    var p = f.PelvisPosition;
                    var c = f.LastCommand;
                    var v = f.CenterOfMassVelocity;
                    var line = string.Create(CultureInfo.InvariantCulture,
                        $"      {clock,5:0.0}s ({p.X - game.Ring.Center.X:0.00},{p.Z - game.Ring.Center.Z:0.00}) 危 {game.Terrain.Cost(f.Frame.Origin, game.Terrain.StandHeight(f.Frame.Origin)):0.00} 歩 ({c.MoveWorld.X:0.0},{c.MoveWorld.Z:0.0}) 跳 ({c.Step.X:0.0},{c.Step.Z:0.0}) 速 ({v.X:0.0},{v.Z:0.0}) 蹴った {f.StepEnergyReleased:0} J 加速 {f.DiagLocomotionAccel:0.0} 望む {f.DiagLocomotionDesired:0.0} 綱 {f.DiagTetherCut:0.00} 浮 {f.PelvisPosition.Y - game.Ring.SurfaceHeight:0.00} {f.State} 相手 {Vector3.Distance(game.Player.PelvisPosition, game.Cpu.PelvisPosition):0.00} m{(f.IsGrabbed ? " 掴まれ" : "")}{(game.Holding ? " 待て" : "")}");
                    var q = History.TryGetValue(f, out var h) ? h : History[f] = new Queue<string>();
                    q.Enqueue(line);
                    while (q.Count > 50)
                    {
                        q.Dequeue();
                    }
                }
            }

            foreach (var f in new[] { game.Player, game.Cpu })
            {
                if (!fallen.Contains(f) && f.PelvisPosition.Y < level)
                {
                    fallen.Add(f);
                    var pushed = lastPush.TryGetValue(f, out var at) && clock - at <= PushWindow;
                    tally = pushed ? tally with { PushedFalls = tally.PushedFalls + 1 }
                        : f.State == FighterState.Standing && Glides.GetValueOrDefault(f) >= GlideSeconds ? tally with { GlideFalls = tally.GlideFalls + 1 }
                        : f.State == FighterState.Standing ? tally with { SelfFalls = tally.SelfFalls + 1 }
                        : tally with { DownFalls = tally.DownFalls + 1 };
                    if (Verbose)
                    {
                        if (!pushed && History.TryGetValue(f, out var past))
                        {
                            foreach (var l in past)
                            {
                                Console.WriteLine(l);
                            }
                        }

                        var since = lastPush.TryGetValue(f, out var a) ? clock - a : float.PositiveInfinity;
                        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                            $"    種 {seed} {clock,5:0.0}s {(f == game.Player ? "red" : "blue")} {(pushed ? "pushed" : "self")} at ({f.PelvisPosition.X - game.Ring.Center.X:0.00},{f.PelvisPosition.Z - game.Ring.Center.Z:0.00}) state {f.State} 意識 {f.Consciousness:0.00} 最後の当たりから {since:0.0}s"));
                    }
                }

                if (f.IsDead && dead.Add(f))
                {
                    tally = fallen.Contains(f) ? tally with { FallDeaths = tally.FallDeaths + 1 } : tally with { OtherDeaths = tally.OtherDeaths + 1 };
                }
            }

            if (game.RoundOver && !wasOver)
            {
                tally.Calls.Add(string.Create(CultureInfo.InvariantCulture, $"{clock:0.0}s {game.Message}"));
            }

            if (wasOver && !game.RoundOver)
            {
                tally = tally with { Rounds = tally.Rounds + 1 };
            }

            wasOver = game.RoundOver;
        }

        return tally;
    }

    /// <summary>足の下の面を見せない入力元（地形の読みを外した比べ）。</summary>
    private sealed class BlindControl(IFighterControl inner) : IFighterControl
    {
        public FighterCommand Read(in FighterSense sense, float dt) => inner.Read(sense with { Terrain = null }, dt);

        public void OnPunchLanded(Hand hand, float damage) => inner.OnPunchLanded(hand, damage);

        public void CarryOver(IFighterControl previous) => inner.CarryOver(previous is BlindControl b ? b.Inner : previous);

        public void OnPunchTaken(in HitEvent hit) => inner.OnPunchTaken(in hit);

        private IFighterControl Inner => inner;
    }
}
