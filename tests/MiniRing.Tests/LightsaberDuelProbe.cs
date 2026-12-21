using MiniRing.Desktop;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>調査用: ライトセーバー同士の試合で、刃の軸がどこまで近づき、何度触れ合うか（docs/LIGHTSABER.md）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class LightsaberDuelProbe
{
    [TestMethod]
    public void HikaruGuard_WhatBurnsAtTheStart()
    {
        var hikaru = CharacterRoster.Get("hikaru");
        using var game = new BoxingGame(seed: 1, corners: new MatchSelection(MatchMode.Versus, hikaru, hikaru).Corners with { Cpu = _ => new StandGuard(), Player = _ => new StandGuard() });
        for (var i = 0; i < 240; i++)
        {
            game.Step(default, 1f / 240f);
            foreach (var b in game.PlasmaBurns.Where(b => b.Cells > 0))
            {
                var holder = b.Blade == game.WeaponOf(game.Player) ? "red" : "blue";
                var victim = b.Victim == game.Player ? "red" : b.Victim == game.Cpu ? "blue" : "-";
                Console.WriteLine($"t {i / 240f:0.000} blade {holder} -> {victim} {b.Part} target {(b.Target is null ? "-" : b.Target.Kind)} cells {b.Cells}");
            }

            if (game.Player.IsDead || game.Cpu.IsDead)
            {
                Console.WriteLine($"dead at {i / 240f:0.000}: red {game.Player.DeathCause} blue {game.Cpu.DeathCause}");
                break;
            }
        }
    }

    [TestMethod]
    [DataRow(5)]
    [DataRow(6)]
    public void HikaruVsHikaru_BladeDistances(int seed)
    {
        var hikaru = CharacterRoster.Get("hikaru");
        using var game = new BoxingGame(seed: seed, corners: CharacterBout.For(hikaru, hikaru, seed));
        var min = float.MaxValue;
        var clashes = 0;
        var fresh = 0;
        var near = new int[5]; // < 2, 5, 10, 20, 40 cm
        var bins = new[] { 0.02f, 0.05f, 0.10f, 0.20f, 0.40f };
        var burns = 0;
        var selfCells = 0;
        var foeCells = 0;
        var selfParts = new Dictionary<BodyPartKind, int>();
        for (var i = 0; i < 240 * 30; i++)
        {
            game.Step(default, 1f / 240f);
            var blades = game.PlasmaBlades();
            if (blades.Count == 2)
            {
                var (p, q) = BoxingGame.ClosestBetweenSegments(blades[0].Root, blades[0].End, blades[1].Root, blades[1].End);
                var d = System.Numerics.Vector3.Distance(p, q);
                min = MathF.Min(min, d);
                for (var b = 0; b < bins.Length; b++)
                {
                    if (d < bins[b])
                    {
                        near[b]++;
                    }
                }
            }

            clashes += game.PlasmaClashes.Count;
            fresh += game.PlasmaClashes.Count(c => c.Fresh);
            burns += game.PlasmaBurns.Count;
            foreach (var b in game.PlasmaBurns)
            {
                var own = b.Victim is { } v && game.WeaponOf(v) == b.Blade;
                if (b.Victim is not null)
                {
                    if (own)
                    {
                        selfCells += b.Cells;
                        selfParts[b.Part!.Value] = selfParts.GetValueOrDefault(b.Part!.Value) + b.Cells;
                    }
                    else
                    {
                        foeCells += b.Cells;
                    }
                }
            }
        }

        Console.WriteLine($"seed {seed}: min axis distance {min:0.000} m, frames under 2/5/10/20/40 cm: {string.Join("/", near)}, clash steps {clashes} (fresh {fresh}), burn events {burns}; cells burned on the foe {foeCells}, on oneself {selfCells} ({string.Join(", ", selfParts.Select(p => $"{p.Key} {p.Value}"))}); dead red {game.Player.DeathCause} blue {game.Cpu.DeathCause}");
    }
}
