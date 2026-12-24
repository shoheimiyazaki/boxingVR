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
        _ = MiniRing.Arena.TvScout.Run(MiniRing.Arena.RosterLeague.ContenderOf(red, blue.Id, null), MiniRing.Arena.RosterLeague.ContenderOf(blue, red.Id, null), red.Wear, blue.Wear, red.Weapon, blue.Weapon,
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

    /// <summary>腕がちぎれる前の、関節ごとの引く力（一次の遅れの後）と保持力。</summary>
    [TestMethod]
    public void WhatTearsTheArm()
    {
        var org = MiniRing.Arena.Organizations.Get("vkf");
        var (red, blue, division) = MiniRing.Arena.OrgBouts.Enter(org, MiniRing.Arena.Ranking.RankedPool.Find("travis-mabry")!, MiniRing.Arena.Ranking.RankedPool.Find("abel-lozano")!, "open");
        const System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var loads = typeof(Fighter).GetField("_jointLoad", Private)!;
        var joints = typeof(Fighter).GetField("_joints", Private)!;
        var last = "";
        _ = MiniRing.Arena.TvScout.Run(MiniRing.Arena.RosterLeague.ContenderOf(red, blue.Id, null), MiniRing.Arena.RosterLeague.ContenderOf(blue, red.Id, null), red.Wear, blue.Wear, red.Weapon, blue.Weapon,
            3, [1], 1f, 30, red, blue, referee: true, 16.78f, org.In(division), (_, game) => time =>
            {
                if (time > 20.62f) { return; }
                var f = game.Cpu;
                var load = (float[])loads.GetValue(f)!;
                var i = 0;
                var line = $"{time,6:0.000}";
                foreach (var joint in (System.Collections.IEnumerable)joints.GetValue(f)!)
                {
                    dynamic j = joint;
                    int parent = j.ParentPart, child = j.ChildPart;
                    if (parent >= 0 && f.Voxels!.TearsByFlesh(parent, child)) { line += $" | {j.Joint} {(i < load.Length ? load[i] : 0f):0}/{f.Voxels.JointHoldNow(parent, child):0}"; }
                    i++;
                }

                var a = f.ShoulderPosition(Hand.Left);
                var holds = System.Text.RegularExpressions.Regex.Replace(line[6..], "-?[0-9]+/", "/");
                if (holds == last && time < 20.5f) { return; }

                last = holds;
                TestContext.WriteLine($"{line} | {f.State} arm {(f.ElbowPosition(Hand.Left) - a).Length():0.000} hand {(f.GloveCenter(Hand.Left) - f.ElbowPosition(Hand.Left)).Length():0.000} severs {game.RecentSevers.Count} cuts {game.RecentCuts.Count}");
            });
    }

    /// <summary>有効になりうる速さの当たりの全部: 的・回り込みの角・振りの向き。胴を脇だけに絞る線（minFlankDegrees）を決めるための分布。</summary>
    private void WhereTheBodyIsStruck(string a, string b)
    {
        var org = MiniRing.Arena.Organizations.Get("vkf");
        var (red, blue, division) = MiniRing.Arena.OrgBouts.Enter(org, MiniRing.Arena.Ranking.RankedPool.Find(a)!, MiniRing.Arena.Ranking.RankedPool.Find(b)!, "open");
        _ = MiniRing.Arena.TvScout.Run(MiniRing.Arena.RosterLeague.ContenderOf(red, blue.Id, null), MiniRing.Arena.RosterLeague.ContenderOf(blue, red.Id, null), red.Wear, blue.Wear, red.Weapon, blue.Weapon,
            3, [1], 1f, 30, red, blue, referee: true, 16.78f, org.In(division), (_, game) => time =>
            {
                foreach (var h in game.WeaponHits.Where(h => h.Attacker != h.Victim && h.Speed > 6f))
                {
                    if (game.WeaponOf(h.Attacker) is not { } weapon) { continue; }
                    var r = BoxingGame.ReadStrike(h, weapon);
                    var down = MathF.Asin(Math.Clamp(-h.Swing.Y / MathF.Max(1e-6f, h.Swing.Length()), -1f, 1f)) * 180f / MathF.PI;
                    TestContext.WriteLine($"STRIKE {time,6:0.00} {(h.Attacker == game.Player ? a : b)} {h.Part} {h.Zone} v {r.Speed:0.0} tip {r.FromTip:0.00} edge {r.EdgeDegrees:0} axis {r.AxisDegrees:0} flank {r.FlankDegrees:0} down {down:0} as {org.Match.Points!.Judge(r)?.Name ?? "-"}");
                }
            });
    }

    [TestMethod]
    public void WhereTheBodyIsStruck1() => WhereTheBodyIsStruck("dongwook-park", "ramiro-rosales");

    [TestMethod]
    public void WhereTheBodyIsStruck2() => WhereTheBodyIsStruck("grady-mercer", "seojin-jung");

    [TestMethod]
    public void WhereTheBodyIsStruck3() => WhereTheBodyIsStruck("isaiah-calloway", "taeho-seo");

    [TestMethod]
    public void WhereTheBodyIsStruck4() => WhereTheBodyIsStruck("thanawat-phromma", "yusei-miyagi");

    /// <summary>中段に構えて打たない相手への 1 本を、時刻つきで: 距離・剣先・相手の頭・竹刀どうしの接触。</summary>
    [TestMethod]
    [DataRow("flow-men", 0f, 0f, "bokken")]
    [DataRow("flow-do", 0f, 0f, "bokken")]
    [DataRow("flow-gyaku-do", 0f, 0f, "bokken")]
    [DataRow("flow-kote", 0f, 0.3f, "bokken")]
    [DataRow("flow-tsuki", 0f, 0f, "bokken")]
    public void OneFormStepByStep(string form, float reach, float yaw, string weapon)
    {
        var kind = weapon.Length > 0 ? WeaponLibrary.Get(weapon).Kind : WeaponKind.Katana;
        var textbook = MiniRing.Bots.WeaponCatalog.Textbook(kind);
        var names = MiniRing.Bots.FormSwordsman.FormNames(kind, textbook.FlowMoves);
        var still = textbook with { Defense = MiniRing.Bots.SwordDefense.None, TechniqueWeights = names.ToDictionary(n => n, _ => 0f) };
        var style = still with { Overrun = null, Lunge = textbook.Lunge! with { Approach = 0f }, TechniqueWeights = names.ToDictionary(n => n, n => n == form ? 1f : 0f), Forms = new Dictionary<string, MiniRing.Motion.FormTune> { [form] = new(Reach: reach, Follow: 1f, Yaw: yaw) } };
        MiniRing.Bots.SwordsmanBot? sword = null, other = null;
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("probe",
            s => { var b = MiniRing.Bots.FormSwordsman.Bot(kind, s, 0.581f, FighterTuning.Default, still); other = (MiniRing.Bots.SwordsmanBot)b.Armed; return new MiniRing.Arena.GuardOnly(b); },
            s => { var b = MiniRing.Bots.FormSwordsman.Bot(kind, s, 0.581f, FighterTuning.Default, style); sword = (MiniRing.Bots.SwordsmanBot)b.Armed; return b; },
            PlayerWeapon: kind, CpuWeapon: kind, PlayerTwoHanded: true, CpuTwoHanded: true, PlayerWear: HandWear.None, CpuWear: HandWear.None)
        { PlayerBody = CharacterRoster.Get("jin").Build, CpuBody = CharacterRoster.Get("yoandry").Build }.StartingAtCorners());
        var points = MiniRing.Arena.Organizations.Get("vkf").Match.Points!;
        for (var i = 0; i < 240 * 8 && sword!.Used.Count <= 1; i++)
        {
            game.Step(default, 1f / 240f);
            var t = i / 240f;
            foreach (var h in game.WeaponHits)
            {
                var r = BoxingGame.ReadStrike(h, game.WeaponOf(h.Attacker)!);
                TestContext.WriteLine($"  {t:0.000} HIT {(h.Attacker == game.Player ? "me" : "other")} {h.Part} {h.Zone} v {r.Speed:0.0} tip {r.FromTip:0.00} edge {r.EdgeDegrees:0} axis {r.AxisDegrees:0} down {r.DownDegrees:0} -> {points.Judge(r)?.Name ?? "-"}");
            }

            if (i % (sword.Current is null ? 60 : 4) == 0 && game.WeaponOf(game.Player) is { } w)
            {
                var pose = game.World.GetState(w.Body.BodyId);
                var tip = pose.Position + Vector3.Transform(Weapon.TipOf(kind), pose.Orientation) - game.Cpu.HeadPosition;
                var gap = game.Player.PelvisPosition - game.Cpu.PelvisPosition;
                var toward = Vector3.Normalize((game.Player.PelvisPosition - game.Cpu.PelvisPosition) with { Y = 0f });
                TestContext.WriteLine($"{t:0.000} me {sword.Current?.Name ?? "-"} other {other!.Current?.Name ?? "-"} gap {new Vector2(gap.X, gap.Z).Length():0.00} tip-head: short {Vector3.Dot(tip, toward):0.00} up {tip.Y:0.00} side {Vector3.Dot(tip, Vector3.Cross(Vector3.UnitY, toward)):0.00} hands L {Side(game.Player.GloveCenter(Hand.Left)):0.00} R {Side(game.Player.GloveCenter(Hand.Right)):0.00} chest {Side(game.Player.ChestPosition):0.00} blade-yaw {MathF.Atan2(Vector3.Dot(Blade(pose), Vector3.Cross(Vector3.UnitY, toward)), -Vector3.Dot(Blade(pose), toward)) * 180f / MathF.PI:0} face {MathF.Atan2(Vector3.Dot(game.Player.Frame.Forward, Vector3.Cross(Vector3.UnitY, toward)), -Vector3.Dot(game.Player.Frame.Forward, toward)) * 180f / MathF.PI:0}");
                float Side(Vector3 p) => Vector3.Dot(p - game.Cpu.HeadPosition, Vector3.Cross(Vector3.UnitY, toward));
                static Vector3 Blade(Aigis.Physics.BodyState s) => Vector3.Transform(Vector3.UnitX, s.Orientation);
            }
        }

        TestContext.WriteLine($"used {string.Join(',', sword!.Used)} at {string.Join(',', sword.UsedAt)} range {string.Join(',', sword.UsedRange)} abandoned {sword.Abandoned} other used {string.Join(',', other!.Used)}");
    }

    /// <summary>場外の反則の前後の、両者の位置・速さ・床の縁までの距離。</summary>
    [TestMethod]
    [DataRow("taeho-seo", "jarrah-cobden", 1, 36f)]
    public void HowAFighterLeavesTheFloor(string redId, string blueId, int seed, float from)
    {
        var org = MiniRing.Arena.Organizations.Get("vkf");
        var (red, blue, division) = MiniRing.Arena.OrgBouts.Enter(org, MiniRing.Arena.Ranking.RankedPool.Find(redId)!, MiniRing.Arena.Ranking.RankedPool.Find(blueId)!);
        var next = from;
        _ = MiniRing.Arena.TvScout.Run(MiniRing.Arena.RosterLeague.ContenderOf(red, blue.Id, null), MiniRing.Arena.RosterLeague.ContenderOf(blue, red.Id, null), red.Wear, blue.Wear, red.Weapon, blue.Weapon,
            3, [seed], 1f, 30, red, blue, referee: true, 16.78f, org.In(division), (_, game) => time =>
            {
                if (time < next) { return; }
                next = time + 0.1f;
                string Of(Fighter f) => $"edge {game.Layout.EdgeDistance(f.PelvisPosition):0.00} y {f.PelvisPosition.Y - game.Player.PelvisPosition.Y:0.00} v ({f.CenterOfMassVelocity.X:0.0},{f.CenterOfMassVelocity.Z:0.0}) at ({f.PelvisPosition.X:0.0},{f.PelvisPosition.Z:0.0})";
                TestContext.WriteLine($"{time:0.0} reset {game.InReset} {game.Message} | red {Of(game.Player)} | blue {Of(game.Cpu)}");
            }).ToList();
    }
}
