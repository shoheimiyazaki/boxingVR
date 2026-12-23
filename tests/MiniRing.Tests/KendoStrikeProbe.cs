using System.Numerics;
using MiniRing.Characters;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>竹刀どうしの試合の当たりの分布（速さ・部位・切っ先からの距離・刃筋）と傷み。有効打突の線（docs/KENDO.md）と防具の要否を決めるための測定。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class KendoStrikeProbe
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void ShinaiHits()
    {
        var kind = WeaponLibrary.Get("shinai").Kind;
        TestContext.WriteLine($"shinai {WeaponLibrary.Get("shinai").Mass:0.000} kg");
        foreach (var (a, b, seed) in new[] { ("jin", "konrad", 1), ("jin", "marcus", 2) })
        {
            var red = CharacterRoster.Get(a) with { Weapon = kind, Wear = HandWear.None, Education = CharacterEducation.Empty };
            var blue = CharacterRoster.Get(b) with { Weapon = kind, Wear = HandWear.None, Education = CharacterEducation.Empty };
            var corners = CharacterBout.For(red, blue, seed) with { Ring = new RingLayout(9f, 2.8f, ArenaShape.OpenFloor) };
            using var game = new BoxingGame(seed: seed, corners: corners, rules: new MatchRules(60f, 1, 0f, 0f) { CountsDowns = false });
            var time = 0f;
            for (var i = 0; i < 60 * 45 && !game.MatchOver; i++)
            {
                game.Step(default, 1f / 60f);
                time += 1f / 60f;
                foreach (var h in game.WeaponHits.Where(h => h.Attacker != h.Victim))
                {
                    var weapon = game.WeaponOf(h.Attacker);
                    if (weapon is null) { continue; }
                    var s = game.World.GetState(weapon.Body.BodyId);
                    var inverse = Quaternion.Conjugate(s.Orientation);
                    var point = Vector3.Transform(h.Point - s.Position, inverse);
                    var swing = Vector3.Transform(Vector3.Normalize(h.Swing), inverse);
                    var across = new Vector2(swing.Y, swing.Z);
                    var edge = MathF.Acos(Math.Clamp(-swing.Y / MathF.Max(1e-6f, across.Length()), -1f, 1f)) * 180f / MathF.PI;
                    TestContext.WriteLine($"{time,5:0.00} {(h.Attacker == game.Player ? a : b),-7} {h.Zone,-12} v {h.Speed,5:0.0} |swing| {h.Swing.Length(),5:0.0} from tip {Weapon.TipOf(kind).X - point.X,5:0.00} edge {edge,4:0} axial {swing.X,5:0.00} dmg {h.Damage,5:0.0} cells {h.Cells} twist {h.HeadTwist:0.0}");
                }
            }

            foreach (var f in new[] { game.Player, game.Cpu })
            {
                TestContext.WriteLine($"  end {time:0.0}s: dead {f.IsDead} {f.DeathCause} state {f.State} consciousness {f.Consciousness:0.00} damage {f.Condition.TotalDamage:0} weapon {(game.WeaponOf(f) is { } w ? w.Body.Grid.FilledCount : 0)} centre {f.PelvisPosition}");
            }

            TestContext.WriteLine($"  over {game.MatchOver} {game.Message}");
        }
    }

    /// <summary>ある 1 試合の「やめ」の間と、続けられない判定の前の、両者の手と体。</summary>
    [TestMethod]
    public void WhyUnableToContinue()
    {
        var org = MiniRing.Arena.Organizations.Get("vkf");
        var (red, blue, division) = MiniRing.Arena.OrgBouts.Enter(org, MiniRing.Arena.Ranking.RankedPool.Find("dongwook-park")!, MiniRing.Arena.Ranking.RankedPool.Find("ryo-kurosawa")!, "open");
        var last = "";
        MiniRing.Arena.TvScout.Run(MiniRing.Arena.RosterLeague.ContenderOf(red, blue.Id, null), MiniRing.Arena.RosterLeague.ContenderOf(blue, red.Id, null), red.Wear, blue.Wear, red.Weapon, blue.Weapon,
            3, [647163738], 1f, 30, red, blue, referee: true, 16.78f, org.In(division), (_, game) => time =>
            {
                string Of(Fighter f) => $"{f.State} L{f.Wields(Hand.Left)} R{f.Wields(Hand.Right)} can {f.CanHoldWeapon(Hand.Right, 0.5f)}/{f.CanHoldWeapon(Hand.Left, 0.5f)} severed {f.ArmSevered(Hand.Left)}/{f.ArmSevered(Hand.Right)} con {f.Consciousness:0.0} dmg {f.Condition.TotalDamage:0} own {game.WeaponOf(f) is not null}";
                var now = $"reset {game.InReset} {game.Message} | {Of(game.Player)} | {Of(game.Cpu)}";
                foreach (var e in game.RecentSevers) { TestContext.WriteLine($"{time,6:0.00} SEVER {e.Strength:0.00} {(e.Victim == game.Player ? "red" : "blue")} body {e.Body} at {e.Position}"); }
                foreach (var h in game.WeaponHits.Where(h => h.Victim == game.Player && h.Part is BodyPartKind.UpperArm or BodyPartKind.Forearm)) { TestContext.WriteLine($"{time,6:0.00} ARM {h.Part} {h.Zone} cells {h.Cells} v {h.Speed:0.0} p {h.Momentum:0.0} swing {h.Swing.Length():0.0} at {h.Point}"); }
                foreach (var c in game.RecentCuts.Where(_ => time is > 23.5f and < 23.6f)) { TestContext.WriteLine($"{time,6:0.00} CUT {c}"); }
                if (time is > 23.5f and < 23.6f)
                {
                    foreach (var h in game.WeaponHits) { TestContext.WriteLine($"{time,6:0.00} HIT {(h.Attacker == game.Player ? "red" : "blue")} on {(h.Victim == game.Player ? "red" : "blue")} {h.Part} {h.Zone} cells {h.Cells} v {h.Speed:0.0} p {h.Momentum:0.0}"); }
                    foreach (var h in game.SelfTouches) { TestContext.WriteLine($"{time,6:0.00} SELF {(h.Fighter == game.Player ? "red" : "blue")} {h.Part} {h.Removed}"); }
                    foreach (var h in game.RecentHits) { TestContext.WriteLine($"{time,6:0.00} BODY {h}"); }
                    foreach (var b in game.BrokenBones) { TestContext.WriteLine($"{time,6:0.00} BONE {b}"); }
                    TestContext.WriteLine($"{time,6:0.00} gap {(game.Player.PelvisPosition - game.Cpu.PelvisPosition).Length():0.00} hands {game.Player.GloveCenter(Hand.Left)} {game.Player.GloveCenter(Hand.Right)} pelvis {game.Player.PelvisPosition}");
                }

                if (now != last) { TestContext.WriteLine($"{time,6:0.00} {now}"); last = now; }
            });
    }
}
