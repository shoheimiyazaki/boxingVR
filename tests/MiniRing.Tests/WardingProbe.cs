using System.Numerics;
using MiniRing.Desktop;

namespace MiniRing.Tests;

/// <summary>マウス操作の武器の受け（<see cref="Motion.BladeGesture"/>）が、立つだけより当たりを減らすかの調べもの（<c>MouseControlTests.Warding_TakesFewerHitsThanStanding</c> と同じ相手）。</summary>
[TestClass]
[TestCategory("Probe")]
public class WardingProbe
{
    private const float Dt = 1f / 240f;

    /// <summary>当たりの数（全部 / 頭）と得点: 間合い 5 通り × 向き 5 通り。</summary>
    [TestMethod]
    public void Hits_ByGapAndMode()
    {
        Vector2[] aims = [new(0f, 1f), new(0.7f, 0.7f), new(-0.7f, 0.7f), new(1f, 0f), new(-1f, 0f)];
        float[] nears = [1.7f, 1.8f, 1.9f, 2f, 2.1f];
        var jobs = (from n in nears from a in aims select (n, a)).ToArray();
        var rows = jobs.AsParallel().AsOrdered().WithDegreeOfParallelism(8).Select(j => (j.n, j.a,
            Idle: MouseControlTests.UnderCuts(j.a, default, j.n),
            Aimed: MouseControlTests.UnderCuts(j.a, new FighterIntent(Vector2.Zero, Light: true, Lean: new Vector2(-j.a.X, j.a.Y)), j.n),
            Space: MouseControlTests.UnderCuts(j.a, new FighterIntent(Vector2.Zero, Evade: true), j.n))).ToList();
        foreach (var r in rows) { Console.WriteLine($"guard {r.n:0.0} {r.a.X:0.0},{r.a.Y:0.0}  立つ {r.Idle}  向き {r.Aimed}  Space {r.Space}"); }
        foreach (var n in nears) { var k = rows.Where(r => r.n == n).ToList(); Console.WriteLine($"guard 計 {n:0.0}: 立つ {k.Sum(r => r.Idle.Hits)}/{k.Sum(r => r.Idle.Head)}  向き {k.Sum(r => r.Aimed.Hits)}/{k.Sum(r => r.Aimed.Head)}  Space {k.Sum(r => r.Space.Hits)}/{k.Sum(r => r.Space.Head)}"); }
    }

    /// <summary>受けの当たりの中身: 部位・速さ・運動量・振りのどの時刻か・その前に刃どうしが触れたか。</summary>
    [TestMethod]
    public void Hits_InDetail()
    {
        Vector2[] aims = [new(0f, 1f), new(0.7f, 0.7f), new(-0.7f, 0.7f), new(1f, 0f), new(-1f, 0f)];
        float[] nears = [1.7f, 1.8f, 1.9f];
        var modes = new (string Name, Func<Vector2, FighterIntent> Intent)[]
        {
            ("立つ", _ => default),
            ("向き", a => new FighterIntent(Vector2.Zero, Light: true, Lean: new Vector2(-a.X, a.Y))),
            ("Space", _ => new FighterIntent(Vector2.Zero, Evade: true)),
        };
        var jobs = (from n in nears from a in aims from m in modes select (n, a, m)).ToArray();
        var rows = jobs.AsParallel().AsOrdered().WithDegreeOfParallelism(8).Select(j => (j.n, j.a, Mode: j.m.Name, Hits: Details(j.a, j.m.Intent(j.a), j.n))).ToList();
        foreach (var r in rows.Where(r => r.n == 1.8f))
        {
            Console.WriteLine($"ward {r.n:0.0} {r.a} {r.Mode} 刃の触れた振り {r.Hits.Clashed}/6 間合い {r.Hits.Gap:0.00}");
            foreach (var h in r.Hits.List) { Console.WriteLine($"ward    {h}"); }
        }

        foreach (var n in nears)
        {
            foreach (var (mode, _) in modes)
            {
                var g = rows.Where(r => r.n == n && r.Mode == mode).ToList();
                var all = g.SelectMany(r => r.Hits.List).ToList();
                Console.WriteLine($"ward 計 {n:0.0} {mode}: 当たり {all.Count} 振り中 {all.Count(h => h.Phase < 0.8f)} 5m/s超 {all.Count(h => h.Speed > 5f)} 運動量 {all.Sum(h => h.Momentum):0.0} 得点 {all.Sum(h => h.Damage):0.00} 刃 {g.Sum(r => r.Hits.Clashed)}/30 間合い {g.Average(r => r.Hits.Gap):0.00} | "
                    + string.Join(" ", all.GroupBy(h => h.Part).OrderByDescending(x => x.Count()).Select(x => $"{x.Key} {x.Count()}({x.Average(h => h.Speed):0.0}m/s,{x.Sum(h => h.Damage):0.00})")));
            }
        }
    }

    private readonly record struct WardHit(float T, float Phase, string Part, float Speed, float Momentum, float Damage, float? SinceClash, Vector3 At);

    private static (List<WardHit> List, int Clashed, float Gap, bool Lost) Details(Vector2 aim, FighterIntent intent, float near)
    {
        var match = new MatchSelection(MatchMode.Single, MiniRing.Characters.CharacterRoster.Get("jin"), MiniRing.Characters.CharacterRoster.Get("jin"), Competition: Competition.Practice(MiniRing.Arena.Organizations.Get("vkf")));
        using var game = new BoxingGame(corners: match.Corners with { Cpu = _ => new MouseControlTests.Cutter(aim, near), UseWeaponBots = false });
        var control = new MiniRing.Desktop.DesktopFighterControl(MiniRing.Weapons.WeaponKind.Katana);
        var list = new List<WardHit>();
        var clashes = new HashSet<int>();
        float? clash = null;
        var gap = 0f;
        for (var i = 0; i < 240 * 12; i++)
        {
            game.Step(new BoxingInput(control.Read(intent, game.PlayerSense, Dt), false), Dt);
            var t = (i + 1) * Dt;
            var mine = game.Weapons.Where(w => game.HolderOf(w) == game.Player).Select(w => w.Body).ToHashSet();
            var theirs = game.Weapons.Where(w => game.HolderOf(w) == game.Cpu).Select(w => w.Body).ToHashSet();
            if (game.RecentCuts.Any(c => c.Touched && ((mine.Contains(c.A!) && theirs.Contains(c.B!)) || (mine.Contains(c.B!) && theirs.Contains(c.A!))))) { clash = t; clashes.Add((int)((t - 0.6f) / 2f)); }
            var sense = game.PlayerSense;
            gap += Vector3.Distance(sense.Self.Origin, sense.OpponentChest) / sense.ArmReach / (240 * 12);
            foreach (var h in game.WeaponHits.Where(h => h.Victim == game.Player))
            {
                list.Add(new WardHit(t, ((t + 0.8f) % 2f), h.Part.ToString(), h.Speed, h.Momentum, h.Damage, clash is { } c ? t - c : null, sense.Self.WorldToLocal(h.Point) / sense.ArmReach));
            }
        }

        return (list, clashes.Count, gap, !game.PlayerSense.SelfWeapon.Held);
    }
}
