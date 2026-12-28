using System.Numerics;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Desktop;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>マウスの操作の全部の振り・打ちの速さと、ボタンを離してからの時間を測る（調べ用、読むだけ）。</summary>
[TestClass]
[TestCategory("Probe")]
public class MouseSwingProbe
{
    private const float Dt = 1f / 240f;
    private static readonly float[] BladeHolds = [0.1f, 0.6f];
    private static readonly bool[] Buttons = [false, true];
    private static readonly float[] FistHolds = [0.05f, 0.6f];

    [TestMethod]
    [DataRow("vkf", "jin")]
    [DataRow("sword", "jin")]
    [DataRow("sword", "konrad")]
    public void Blades(string org, string who)
    {
        var fighter = CharacterRoster.Get(who);
        var match = new MatchSelection(MatchMode.Single, fighter, fighter, Competition: Competition.Practice(org == "vkf" ? MiniRing.Arena.Organizations.Get("vkf") : null));
        var corners = match.Corners with { Cpu = _ => new PassiveControl(), UseWeaponBots = false };
        if (corners.PlayerWeapon is null) { corners = corners with { PlayerWeapon = who == "konrad" ? WeaponKind.Longsword : WeaponKind.Katana, PlayerTwoHanded = true }; }
        var weapon = corners.PlayerWeapon!.Value;
        (string Name, Vector2? Aim, bool Light)[] swings =
        [
            ("上", new(0, 1), false), ("右上", new(.7f, .7f), false), ("右", new(1, 0), false), ("右下", new(.7f, -.7f), false), ("下", new(0, -1), false),
            ("左下", new(-.7f, -.7f), false), ("左", new(-1, 0), false), ("左上", new(-.7f, .7f), false), ("突き", Vector2.Zero, false),
            ("K 型", null, false), ("J 型", null, true),
        ];
        var rows = (from s in swings from hold in BladeHolds where s.Aim is not null || hold == 0.1f select (s, hold)).AsParallel().AsOrdered().Select(x =>
        {
            var (s, hold) = x;
            using var game = new BoxingGame(corners: corners);
            var control = new DesktopFighterControl(weapon, false, corners.PlayerStyle);
            var release = 240 + (int)(hold * 240);
            var origin = s.Aim is null ? 240 : release; // 型は押した瞬間に始まる
            var (start, front, peakAt, stop) = (-1, -1, -1, -1);
            var (peak, goal, atFront) = (0f, 0f, 0f);
            Vector3? last = null, lastGoal = null;
            for (var i = 0; i < origin + 300; i++)
            {
                var press = i >= 240 && i < release;
                var intent = new FighterIntent(Vector2.Zero, Light: press && s.Light, Heavy: press && !s.Light, Lean: s.Aim is { } a ? (press ? a : Vector2.Zero) : null);
                game.Step(new BoxingInput(control.Read(intent, game.PlayerSense, Dt), false), Dt);
                var sense = game.PlayerSense;
                Vector3 tip = sense.Self.WorldToLocal(game.Player.BladeTipWorld(Hand.Right) ?? default), aim = sense.Self.WorldToLocal(game.Player.BladeTipTargetWorld(Hand.Right) ?? default);
                if (i >= origin)
                {
                    if (start < 0 && (s.Aim is null || control.Blade!.Strike is not null)) { start = i; }
                    if (start >= 0 && i < start + 200)
                    {
                        var v = Vector3.Distance(tip, last ?? tip) / Dt;
                        if (v > peak) { peak = v; peakAt = i; }
                        goal = MathF.Max(goal, Vector3.Distance(aim, lastGoal ?? aim) / Dt);
                        var blade = sense.Self.InverseRotate(sense.SelfWeapon.Blade);
                        var side = s.Aim is { } d && d != Vector2.Zero ? Vector3.Dot(blade, Vector3.Normalize(new Vector3(-d.X, d.Y, 0f))) : blade.Y;
                        if (front < 0 && i > start + 12 && blade.Z > 0.5f && side < 0.35f) { front = i; atFront = v; }
                    }
                }

                (last, lastGoal) = (tip, aim);
            }

            string T(int step) => step < 0 ? "  - " : $"{(step - origin) * Dt:0.00}";
            return $"{s.Name,-4} 保持 {hold:0.0} | 斬り始め {T(start)} 正面 {T(front)} 最速 {T(peakAt)} s | 先の最速 {peak,5:0.0} 正面で {atFront,5:0.0} 目標の最速 {goal,5:0.0} m/s";
        }).ToList();
        Console.WriteLine($"== {org} {who} {weapon}");
        foreach (var row in rows) { Console.WriteLine(row); }
    }

    [TestMethod]
    public void Fists()
    {
        (string Name, Vector2 Lean)[] leans = [("構え", default), ("下", new(0, -1)), ("右", new(1, 0)), ("左", new(-1, 0)), ("上", new(0, 1))];
        var rows = (from l in leans from light in Buttons from hold in FistHolds select (l, light, hold)).AsParallel().AsOrdered().Select(x =>
        {
            var (l, light, hold) = x;
            var corners = BoxingCorners.Default with { Cpu = _ => new PassiveControl(), UseWeaponBots = false };
            using var game = new BoxingGame(corners: corners);
            var control = new DesktopFighterControl();
            var release = 240 + (int)(hold * 240);
            var hand = light ? Hand.Left : Hand.Right;
            var (peak, at, name) = (0f, release, "");
            for (var i = 0; i < release + 240; i++)
            {
                var press = i >= 240 && i < release;
                game.Step(new BoxingInput(control.Read(new FighterIntent(Vector2.Zero, Light: press && light, Heavy: press && !light, Lean: press ? l.Lean : Vector2.Zero), game.PlayerSense, Dt), false), Dt);
                var v = (game.CpuSense.Opponent(hand).Velocity - game.CpuSense.OpponentVelocity).Length();
                if (i >= release && v > peak) { (peak, at) = (v, i); }
            }

            return $"{(light ? "右ボタン=左手" : "左ボタン=右手")} {l.Name,-2} 保持 {hold:0.00} | 最速まで {(at - release) * Dt:0.00} s 拳 {peak:0.0} m/s";
        }).ToList();
        foreach (var row in rows) { Console.WriteLine(row); }
    }
}
