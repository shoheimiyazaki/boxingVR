using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// 調査用（2026-12-25、docs/arena/body_blow_2026-12-25.md）: 胴への 1 発の圧力が、皮膚・筋肉・骨・臓器のセルの列を通ってどこまで届くか。試合の計算は変えない（読むだけ）。
/// 式は BoxerBody.Press（ここは傷みを残さずに測るだけ）。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class BodyPressureProbe
{
    private const float Dt = 1f / 240f;

    private static readonly string[] Organs = ["heart", "lung", "liver", "gut"];

    private static string F(FormattableString s) => FormattableString.Invariant(s);

    private static PressureReport? Press(Fighter f, Vector3 point, Vector3 direction, float energy, float radius)
        => f.Voxels!.Press(new PressingBlow(f.Parts.Chest, point, direction, energy, radius), f.Owns, wear: false)
            ?? f.Voxels.Press(new PressingBlow(f.Parts.Abdomen ?? f.Parts.Pelvis, point, direction, energy, radius), f.Owns, wear: false);

    private static string Row(PressureReport r) => F($"F {r.Force,5:0} N, dent {r.Dent * 100f,4:0.0} cm | ") + string.Join(" | ", Organs.Select((o, i) => F($"{o} {r.Strain[i]:0.0000}")));

    /// <summary>止まった体への 1 発: 場所 × エネルギー。</summary>
    [TestMethod]
    public void WhereThePressureGoes()
    {
        var (game, cpu) = DamageModelTests.NewGame();
        using (game)
        {
            var from = game.Player.HeadPosition;
            var chest = cpu.ChestPosition;
            var front = -cpu.Frame.Forward;
            var spots = new (string Name, Vector3 Point, Vector3 Direction)[]
            {
                ("liver-aimed", cpu.AsTarget.Point(AimGoal.Liver, from)!.Value, Vector3.Normalize(cpu.Voxels!.OrganCenter(BoxerAnatomy.Liver)!.Value - cpu.AsTarget.Point(AimGoal.Liver, from)!.Value)),
                ("liver-hook", cpu.AsTarget.Point(AimGoal.Liver, from)!.Value, Vector3.Normalize(front + (cpu.Frame.Right * MathF.Sign(Vector3.Dot(chest - cpu.AsTarget.Point(AimGoal.Liver, from)!.Value, cpu.Frame.Right))))),
                ("liver-level", cpu.Voxels.OrganCenter(BoxerAnatomy.Liver)!.Value + (cpu.Frame.Forward * 0.11f), front),
                ("solar-plexus", cpu.AsTarget.Point(AimGoal.SolarPlexus, from)!.Value, front),
                ("chest-centre", chest + (cpu.Frame.Forward * cpu.HalfExtents.Chest.Z), front),
                ("belly-low", cpu.AsTarget.Point(AimGoal.SolarPlexus, from)!.Value - (Vector3.UnitY * 0.17f), front),
            };
            foreach (var (name, point, direction) in spots)
            {
                foreach (var m in MiniRing.Voxels.BoxerBody.TrunkOrgans)
                {
                    var (near, sum, n) = (float.MaxValue, Vector3.Zero, 0);
                    foreach (var part in cpu.Voxels!.Parts)
                    {
                        var grid = part.Body.Grid;
                        for (var i = 0; i < grid.CellCount; i++)
                        {
                            if (grid.AtIndex(i) == m)
                            {
                                var (x, y, z) = grid.Coordinates(i);
                                var at = Vector3.Transform(grid.CellCenter(x, y, z), part.Body.GridToWorld()) - point;
                                (near, sum, n) = (MathF.Min(near, at.Length()), sum + at, n + 1);
                            }
                        }
                    }

                    var c = sum / n * 100f;
                    Console.WriteLine(F($"  {name} {BoxerAnatomy.Palette[m].Name,-6} cells {n,5} nearest {near * 100f:0.0} cm, centre: right {Vector3.Dot(c, cpu.Frame.Right):0.0} up {c.Y:0.0} ahead {Vector3.Dot(c, direction):0.0}"));
                }

                foreach (var energy in new[] { 15f, 48f, 200f })
                {
                    var load = Press(cpu, point, direction, energy, cpu.GloveRadius);
                    Console.WriteLine(F($"{name,-13} {energy,4:0} J ") + (load is null ? "missed" : Row(load.Value)));
                }
            }

            var clock = Stopwatch.StartNew();
            for (var i = 0; i < 20; i++)
            {
                Press(cpu, spots[0].Point, front, 48f, cpu.GloveRadius);
            }

            Console.WriteLine(F($"one blow costs {clock.Elapsed.TotalMilliseconds / 20:0.00} ms (unoptimised)"));
        }
    }

    /// <summary>名簿の拳の試合で実際に当たった胴の打撃（ラウンド 1）: 1 発ごとの量と、受けた側の 1 ラウンドの積もり。</summary>
    [TestMethod]
    public void InRealBouts()
    {
        var pairs = new[] { ("marcus", "ramon", 101), ("yoandry", "dmitri", 105), ("ramon", "joao", 102), ("dmitri", "gaston", 103), ("joao", "albert", 107), ("vikram", "ramon", 108), ("gaston", "yoandry", 109), ("albert", "vikram", 110) };
        var all = new ConcurrentBag<(string Who, float Energy, PressureReport Load)>();
        Parallel.ForEach(pairs, new ParallelOptions { MaxDegreeOfParallelism = 8 }, pair =>
        {
            var red = CharacterRoster.Get(pair.Item1);
            var blue = CharacterRoster.Get(pair.Item2);
            var (redStyle, blueStyle) = (red.Resolve(blue.Id), blue.Resolve(red.Id));
            var corners = new BoxingCorners(blueStyle.Name, s => new BoxerBot(blueStyle, s), s => new BoxerBot(redStyle, s),
                PlayerWear: red.Wear, CpuWear: blue.Wear, PlayerBody: red.Build, CpuBody: blue.Build);
            using var game = new BoxingGame(seed: pair.Item3, corners: corners, rules: new MatchRules(50.35f, 1, 0f));
            for (var step = 0; step < (int)(50.35f / Dt) && !game.MatchOver; step++)
            {
                game.Step(default, Dt);
                foreach (var h in game.RecentHits)
                {
                    if (h.Zone is HitZone.Body or HitZone.Liver or HitZone.SolarPlexus or HitZone.Heart
                        && Press(h.Victim, h.Point, h.Point - h.Attacker.ShoulderPosition(h.Hand), h.Energy, h.Attacker.GloveRadius) is { } load)
                    {
                        all.Add((F($"{pair.Item1}-{pair.Item2}:{(h.Victim == game.Player ? "red" : "blue")}"), h.Energy, load));
                    }
                }
            }
        });
        Console.WriteLine(F($"{all.Count} body blows in {pairs.Length} rounds, energy median {all.Select(b => b.Energy).Order().ElementAt(all.Count / 2):0} J"));
        for (var o = 0; o < Organs.Length; o++)
        {
            var one = all.Select(b => b.Load.Strain[o]).Order().ToArray();
            var round = all.GroupBy(b => b.Who).Select(g => g.Sum(b => b.Load.Strain[o])).Order().ToArray();
            Console.WriteLine(F($"  {Organs[o],-6} (P/S)^2 mean over organ: median {one[one.Length / 2]:0.0000} p90 {one[one.Length * 9 / 10]:0.0000} max {one[^1]:0.0000} | taken in a round: median {round[round.Length / 2]:0.000} max {round[^1]:0.000}"));
        }
    }
}
