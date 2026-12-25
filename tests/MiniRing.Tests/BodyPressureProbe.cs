using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using Aigis.Foundation.Voxels;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// 調査用（2026-12-25、docs/arena/body_blow_2026-12-25.md）: 胴への 1 発の圧力が、皮膚・筋肉・骨・臓器のセルの列を通ってどこまで届くか。試合の計算は変えない（読むだけ）。
/// 力は層のばねの直列から: 層 i は圧力 P_i = F / A_i（A_i = π (r0 + d_i)²、面の下の 45° の円錐 = VoxelContact.CrushBeneath と同じ広がり）で Give_i × P_i / Strength_i だけたわむ。
/// E = ½ F² Σ Give_i / (Strength_i A_i) を F について解く。骨の層は、下の柔らかい層の上の板として荷重を l = (D / k)^¼ だけ横へ広げる（弾性床の上の板）。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class BodyPressureProbe
{
    private const float Dt = 1f / 240f;

    private static readonly byte[] Organs = [BoxerAnatomy.Liver, BoxerAnatomy.Gut, BoxerAnatomy.Heart, BoxerAnatomy.Lung];

    private static string F(FormattableString s) => FormattableString.Invariant(s);

    /// <summary>1 発の結果: 力・押し込み・骨に隠れた列の割合・皮膚から腹筋を抜けるまでの深さ・材質ごとの (圧力 / 強さ) の平均と二乗平均と最大。</summary>
    private sealed record Load(float Force, float Dent, float BoneShare, Dictionary<byte, (float Mean, float Square, float Peak, float Depth)> By);

    private static byte MaterialAt(VoxelGrid[] grids, Matrix4x4[] toLocal, Vector3 world, out VoxelMechanics mechanics)
    {
        for (var g = 0; g < grids.Length; g++)
        {
            var cell = grids[g].CellAt(Vector3.Transform(world, toLocal[g]));
            if (cell >= 0 && grids[g].AtIndex(cell) is var m and not 0)
            {
                mechanics = grids[g].Palette[m].MechanicsOrDefault;
                return m;
            }
        }

        mechanics = VoxelMechanics.Default;
        return 0;
    }

    private static Load? Press(Fighter f, Vector3 point, Vector3 direction, float energy, float radius)
    {
        var torso = f.Voxels!.Parts.Where(p => p.Kind is BodyPartKind.Chest or BodyPartKind.Abdomen or BodyPartKind.Pelvis).ToArray();
        var grids = torso.Select(p => p.Body.Grid).ToArray();
        var toWorld = torso.Select(p => p.Body.GridToWorld()).ToArray();
        var toLocal = toWorld.Select(m => Matrix4x4.Invert(m, out var i) ? i : default).ToArray();
        var along = Vector3.Normalize(direction);
        var u = Vector3.Normalize(Vector3.Cross(along, MathF.Abs(along.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX));
        var w = Vector3.Cross(along, u);
        var cell = grids[0].CellSize.X;
        var step = 0.5f * cell;

        // 当たった円の中の列ごとに、面と、骨の深さを調べる。
        var columns = new List<(float Front, float Bone, float Below, float Stiff)>();
        float compliance = 0f;
        for (var a = -radius; a <= radius; a += cell)
        {
            for (var b = -radius; b <= radius; b += cell)
            {
                if ((a * a) + (b * b) > radius * radius)
                {
                    continue;
                }

                var from = point + (u * a) + (w * b) - (along * 0.12f);
                float front = -1f, bone = -1f, soft = 0f, below = 0f, stiff = 0f, column = 0f, spread = 0f;
                var empty = 0;
                for (var s = 0f; s < 0.45f; s += step)
                {
                    if (MaterialAt(grids, toLocal, from + (along * s), out var mech) is not (var m and not 0))
                    {
                        if (front >= 0f && ++empty > 4)
                        {
                            break;
                        }

                        continue;
                    }

                    empty = 0;
                    front = front < 0f ? s : front;
                    var d = s - front;
                    var isBone = m == BoxerAnatomy.Bone;
                    if (isBone && bone < 0f && d < 0.08f)
                    {
                        bone = d;
                        stiff = mech.Stiffness ?? 0f;
                        // 板の広がりの長さ: 下の柔らかい層 0.1 m の床のばね k = 1 / Σ(Give / Strength)。
                        var k = 0f;
                        for (var t = s + cell; t < s + 0.1f; t += cell)
                        {
                            if (MaterialAt(grids, toLocal, from + (along * t), out var under) is var n and not 0 && n != BoxerAnatomy.Bone)
                            {
                                k += under.Give / under.Strength;
                            }
                        }

                        below = k > 0f ? 1f / k : 0f;
                        spread = below > 0f ? MathF.Pow(stiff * cell * cell * cell / 12f / below, 0.25f) : 0f;
                    }

                    soft += isBone ? 0f : step;
                    var reach = radius + d + spread;
                    column += mech.Give * (step / cell) / (mech.Strength * MathF.PI * reach * reach);
                }

                if (front >= 0f)
                {
                    columns.Add((front - 0.12f, bone, spread, stiff));
                    compliance += column;
                }
            }
        }

        if (columns.Count == 0)
        {
            return null;
        }

        compliance /= columns.Count;
        var force = MathF.Sqrt(2f * energy / compliance);
        var face = columns.Average(c => c.Front);
        var covered = columns.Count(c => c.Bone >= 0f) / (float)columns.Count;
        var plate = columns.Where(c => c.Bone >= 0f).Select(c => c.Below).DefaultIfEmpty(0f).Average();
        var plateAt = columns.Where(c => c.Bone >= 0f).Select(c => c.Bone).DefaultIfEmpty(0f).Average();
        var sums = new Dictionary<byte, (float N, float Mean, float Square, float Peak, float Depth)>();
        for (var g = 0; g < grids.Length; g++)
        {
            for (var i = 0; i < grids[g].CellCount; i++)
            {
                var m = grids[g].AtIndex(i);
                if (m != BoxerAnatomy.Muscle && !Organs.Contains(m))
                {
                    continue;
                }

                var (x, y, z) = grids[g].Coordinates(i);
                var at = Vector3.Transform(grids[g].CellCenter(x, y, z), toWorld[g]) - point;
                var d = MathF.Max(0f, Vector3.Dot(at, along) - face);
                var side = (at - (along * Vector3.Dot(at, along))).Length();
                var open = side <= radius + d ? (1f - covered) / (MathF.PI * (radius + d) * (radius + d)) : 0f;
                var wide = radius + plate + d;
                var shut = d > plateAt && side <= wide ? covered / (MathF.PI * wide * wide) : d <= plateAt && side <= radius + d ? covered / (MathF.PI * (radius + d) * (radius + d)) : 0f;
                var ratio = force * (open + shut) / grids[g].Palette[m].MechanicsOrDefault.Strength;
                var s = sums.TryGetValue(m, out var known) ? known : (N: 0f, Mean: 0f, Square: 0f, Peak: 0f, Depth: float.MaxValue);
                sums[m] = (s.N + 1f, s.Mean + ratio, s.Square + (MathF.Min(1f, ratio) * MathF.Min(1f, ratio)), MathF.Max(s.Peak, ratio), ratio > 0f ? MathF.Min(s.Depth, d) : s.Depth);
            }
        }

        return new Load(force, force * compliance, covered, sums.ToDictionary(p => p.Key, p => (p.Value.Mean / p.Value.N, p.Value.Square / p.Value.N, p.Value.Peak, p.Value.Depth)));
    }

    private static string Row(Load l) => F($"F {l.Force,5:0} N, dent {l.Dent * 100f,4:0.0} cm, bone over {l.BoneShare,4:P0} | ")
        + string.Join(" | ", new[] { BoxerAnatomy.Muscle }.Concat(Organs).Where(l.By.ContainsKey).Select(m => F($"{BoxerAnatomy.Palette[m].Name} mean {l.By[m].Mean:0.000} sq {l.By[m].Square:0.0000} peak {l.By[m].Peak:0.00}")));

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
                ("liver-front", cpu.AsTarget.Point(AimGoal.Liver, from)!.Value, front),
                ("liver-hook", cpu.AsTarget.Point(AimGoal.Liver, from)!.Value, Vector3.Normalize(front + (cpu.Frame.Right * MathF.Sign(Vector3.Dot(chest - cpu.AsTarget.Point(AimGoal.Liver, from)!.Value, cpu.Frame.Right))))),
                ("solar-plexus", cpu.AsTarget.Point(AimGoal.SolarPlexus, from)!.Value, front),
                ("chest-centre", chest + (cpu.Frame.Forward * cpu.HalfExtents.Chest.Z), front),
                ("belly-low", cpu.AsTarget.Point(AimGoal.SolarPlexus, from)!.Value - (Vector3.UnitY * 0.17f), front),
            };
            foreach (var (name, point, direction) in spots)
            {
                foreach (var energy in new[] { 15f, 48f, 200f })
                {
                    var load = Press(cpu, point, direction, energy, cpu.GloveRadius);
                    Console.WriteLine(F($"{name,-13} {energy,4:0} J ") + (load is null ? "missed" : Row(load)));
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
        var all = new ConcurrentBag<(string Who, float Energy, Load Load)>();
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
                        && Press(h.Victim, h.Point, h.Victim.ChestPosition - h.Attacker.ShoulderPosition(h.Hand), h.Energy, h.Attacker.GloveRadius) is { } load)
                    {
                        all.Add((F($"{pair.Item1}-{pair.Item2}:{(h.Victim == game.Player ? "red" : "blue")}"), h.Energy, load));
                    }
                }
            }
        });
        Console.WriteLine(F($"{all.Count} body blows in {pairs.Length} rounds, energy median {all.Select(b => b.Energy).Order().ElementAt(all.Count / 2):0} J"));
        foreach (var m in new[] { BoxerAnatomy.Muscle }.Concat(Organs))
        {
            var sq = all.Where(b => b.Load.By.ContainsKey(m)).Select(b => b.Load.By[m]).ToArray();
            var peak = sq.Select(v => v.Peak).Order().ToArray();
            var mean = sq.Select(v => v.Mean).Order().ToArray();
            var round = all.Where(b => b.Load.By.ContainsKey(m)).GroupBy(b => b.Who).Select(g => g.Sum(b => b.Load.By[m].Square)).Order().ToArray();
            Console.WriteLine(F($"  {BoxerAnatomy.Palette[m].Name,-8} P/S mean over organ: median {mean[mean.Length / 2]:0.000} p90 {mean[mean.Length * 9 / 10]:0.000} max {mean[^1]:0.000} | peak cell median {peak[peak.Length / 2]:0.00} p90 {peak[peak.Length * 9 / 10]:0.00} max {peak[^1]:0.00} | sum of (P/S)^2 taken in a round: median {round[round.Length / 2]:0.000} max {round[^1]:0.000}"));
        }
    }
}
