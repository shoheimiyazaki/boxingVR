using System.Globalization;
using System.Numerics;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>
/// はめた物（グローブ・素手・カタール）の手首が、打ち出し・当たる瞬間・当たった後にどれだけ曲がるか（前腕の長軸と、はめた物の長軸のなす角）。
/// 向きの指令が無いはめた物の目標は前腕に沿う向きなので、この角がそのまま目標からの外れ。試合は変えない（読むだけ）。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class WornWristProbe
{
    private const float Dt = 1f / 240f;
    private const int Before = 24; // 当たる前の 0.1 s
    private const int After = 36; // 当たった後の 0.15 s

    [TestMethod]
    [DataRow("vikram", "marcus")]
    [DataRow("dmitri", "yoandry")]
    [DataRow("narong", "akira")]
    public void Bouts(string red, string blue)
    {
        var results = new System.Collections.Concurrent.ConcurrentBag<string>();
        var variants = Variants();
        Parallel.ForEach(variants, new ParallelOptions { MaxDegreeOfParallelism = 6 }, v => results.Add(Measure(red, blue, v.Name, v.Tuning)));
        Console.WriteLine("who wear variant hits | bend deg: launch p50 p90 max | at hit p50 p90 max | after p50 p90 max | energy J p50 p90 | impact mass p50 | fist m/s p50");
        foreach (var line in results.OrderBy(x => x, StringComparer.Ordinal))
        {
            Console.WriteLine(line);
        }
    }

    internal static (string Name, FighterTuning Tuning)[] Variants()
    {
        var t = FighterTuning.Default;
        return
        [
            ("0 now", t),
            ("1 stops only", t with { GripWristServoHz = 8.94f, GripWristMaxTorque = 10f, GripWristDampingRatio = 1f }), // 体の版 178 までの拳の手首 + 止め
            ("2 z1", t with { GripWristDampingRatio = 1f }),
            ("3 10Nm", t with { GripWristMaxTorque = 10f }),
        ];
    }

    internal static string Measure(string red, string blue, string label, FighterTuning tuning)
    {
        List<float>[] launch = [[], []], at = [[], []], after = [[], []], energy = [[], []], mass = [[], []], speed = [[], []];
        for (var seed = 1; seed <= 5; seed++)
        {
            using var game = new BoxingGame(tuning, seed, CharacterBout.For(CharacterRoster.Get(red), CharacterRoster.Get(blue), seed));
            Fighter[] fighters = [game.Player, game.Cpu];
            var history = new List<float>[2, 2] { { [], [] }, { [], [] } };
            var hits = new List<(int Side, int Hand, int Step)>();
            for (var i = 0; i < 240 * 60; i++)
            {
                game.Step(default, Dt);
                for (var side = 0; side < 2; side++)
                {
                    foreach (var hand in new[] { Hand.Left, Hand.Right })
                    {
                        history[side, (int)hand].Add(Bend(game, fighters[side], hand));
                    }
                }

                foreach (var hit in game.RecentHits.Where(h => !h.Kick && !h.Elbow && h.Speed > 3f))
                {
                    var side = ReferenceEquals(hit.Attacker, game.Player) ? 0 : ReferenceEquals(hit.Attacker, game.Cpu) ? 1 : -1;
                    if (side < 0 || hits.Any(h => h.Side == side && h.Hand == (int)hit.Hand && i - h.Step < After))
                    {
                        continue;
                    }

                    hits.Add((side, (int)hit.Hand, i));
                    energy[side].Add(hit.Energy);
                    mass[side].Add(hit.ImpactMass);
                    speed[side].Add(hit.Speed);
                }
            }

            foreach (var (side, hand, step) in hits)
            {
                var line = history[side, hand];
                if (step < Before || step + After >= line.Count || line.Skip(step - Before).Take(Before + After).Any(float.IsNaN))
                {
                    continue;
                }

                launch[side].Add(line.Skip(step - Before).Take(Before - 1).Max());
                at[side].Add(line[step - 1]); // 当たる直前の歩
                after[side].Add(line.Skip(step).Take(After).Max());
            }
        }

        var c = CultureInfo.InvariantCulture;
        string Row(int s, string who) => string.Create(c,
            $"{who,-8} {CharacterRoster.Get(who).Wear,-6} {label,-16} {speed[s].Count,4} | {Q(launch[s], .5f),4:0} {Q(launch[s], .9f),4:0} {Q(launch[s], 1f),4:0} | {Q(at[s], .5f),4:0} {Q(at[s], .9f),4:0} {Q(at[s], 1f),4:0} | {Q(after[s], .5f),4:0} {Q(after[s], .9f),4:0} {Q(after[s], 1f),4:0} | {Q(energy[s], .5f),4:0} {Q(energy[s], .9f),4:0} | {Q(mass[s], .5f):0.00} | {Q(speed[s], .5f):0.0}");
        return Row(0, red) + "\n" + Row(1, blue);
    }

    /// <summary>はめた物の長軸（ローカル X）と、前腕の長軸（肘 → 手首）のなす角 [°]。はめていなければ NaN。</summary>
    internal static float Bend(BoxingGame game, Fighter fighter, Hand hand)
    {
        if (fighter.WieldedBody(hand) is not { } worn || !fighter.WearsGlove(hand))
        {
            return float.NaN;
        }

        var forearm = game.World.GetState(fighter.ForearmId(hand));
        var x = Vector3.Transform(Vector3.UnitX, forearm.Orientation);
        // 体から遠い側が拳: はめた物の剛体のある向きへそろえる（腕の側で前腕の X の符号が逆）。
        var axis = x * MathF.Sign(Vector3.Dot(x, game.World.GetState(worn).Position - forearm.Position));
        var along = Vector3.Transform(Vector3.UnitX, game.World.GetState(worn).Orientation);
        return MathF.Acos(Math.Clamp(Vector3.Dot(axis, along), -1f, 1f)) * 180f / MathF.PI;
    }

    private static float Q(List<float> values, float q)
    {
        if (values.Count == 0)
        {
            return float.NaN;
        }

        var sorted = values.Order().ToList();
        return sorted[(int)MathF.Round(q * (sorted.Count - 1))];
    }
}
