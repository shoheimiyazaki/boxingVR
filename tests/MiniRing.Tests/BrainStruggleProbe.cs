using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;

namespace MiniRing.Tests;

/// <summary>
/// 朦朧とした体が「流れる」だけか「立て直そうとする」かを測る調査用（<c>Fighter.BrainBalance.cs</c>）: その場に立つだけの体の、上体が崩れていく速さと戻す速さ
/// （戻す方が速いほど、気づいて踏ん張って見える）・腰の上下・張り・足の踏み直し・倒れた数。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class BrainStruggleProbe
{
    private const float Dt = 1f / 240f;
    private static readonly float[] Levels = [0.6f, 0.45f];

    [TestMethod]
    public void Struggle()
    {
        var flow = FighterTuning.Default with { BrainRighting = 0f, BrainBrace = 0f, BrainSteadySag = 1f };
        FighterTuning Try(float righting, float brace, float sag, float sway = 0.6f, float swaySeconds = 0.5f) =>
            flow with { BrainRighting = righting, BrainBrace = brace, BrainSteadySag = sag, BrainSway = sway, BrainSwaySeconds = swaySeconds };
        var setups = new (string Name, FighterTuning Tuning)[]
        {
            ("流れるだけ 35°", flow),
            ("直す9 揺れ50° 腰3", Try(9f, 0.9f, 0.3f, 0.87f) with { BrainStanceShare = 3f }),
            ("直す9 揺れ50° 腰4.5", Try(9f, 0.9f, 0.3f, 0.87f) with { BrainStanceShare = 4.5f }),
            ("直す9 揺れ50° 腰4.5 残り0.5", Try(9f, 0.9f, 0.5f, 0.87f) with { BrainStanceShare = 4.5f }),
        };
        var work = setups.SelectMany(s => Levels.SelectMany(c => Enumerable.Range(1, 6).Select(seed => (s, c, seed)))).ToList();
        var rows = new ConcurrentBag<(string Name, float Level, float[] V)>();
        Parallel.ForEach(work, new ParallelOptions { MaxDegreeOfParallelism = 5 }, w => rows.Add((w.s.Name, w.c, Run(w.s.Tuning, w.c, w.seed))));
        Console.WriteLine("| 設定 | 意識 | 傾き ° 平均 | 崩れる速さ °/s | 戻す速さ °/s | 戻す / 崩れる | 腰の高さ % | 腰の上下 cm | 張り | 踏ん張り | 足 m | 倒れ |");
        foreach (var g in setups.SelectMany(s => Levels.Select(c => (s.Name, c))))
        {
            var r = rows.Where(x => x.Name == g.Name && x.Level == g.c).Select(x => x.V).ToList();
            float A(int i) => r.Average(x => x[i]);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"| {g.Name} | {g.c:0.00} | {A(0):0.0} | {A(1):0} | {A(2):0} | {A(2) / A(1):0.00} | {A(3) * 100f:0} | {A(4) * 100f:0.0} | {A(5):0.00} | {A(6):0.00} | {A(7):0.0} | {r.Count(x => x[8] > 0f)}/{r.Count} |"));
        }
    }

    private static float[] Run(FighterTuning tuning, float level, int seed)
    {
        using var game = new BoxingGame(tuning, seed, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        var f = game.Cpu;
        for (var t = 0f; t < 1.5f + (0.07f * seed); t += Dt)
        {
            game.Step(default, Dt);
        }

        var stand = f.PelvisPosition.Y - BoxingGame.RingSurfaceHeight;
        List<float> tilt = [], away = [], back = [], height = [];
        var tone = 0f;
        var strive = 0f;
        var walked = 0f;
        var fell = 0f;
        var feet = new[] { f.FootworkState.Pose(0).Ball, f.FootworkState.Pose(1).Ball };
        for (var i = 0; i < 240 * 9; i++)
        {
            f.Concussion = 1f - level;
            game.Step(default, Dt);
            if (f.State != FighterState.Standing)
            {
                fell = 1f;
                break;
            }

            tone += f.Tone;
            strive += f.Striving;
            for (var k = 0; k < 2; k++)
            {
                var ball = f.FootworkState.Pose(k).Ball;
                walked += (ball - feet[k]).Length();
                feet[k] = ball;
            }

            if (i % 24 == 0) // 0.1 秒ごと: 細かい震えを速さに数えない
            {
                tilt.Add(MathF.Acos(Math.Clamp(Vector3.Transform(Vector3.UnitY, f.TorsoOrientation).Y, -1f, 1f)) * 180f / MathF.PI);
                height.Add(f.PelvisPosition.Y - BoxingGame.RingSurfaceHeight);
                if (tilt.Count > 1)
                {
                    var rate = (tilt[^1] - tilt[^2]) * 10f;
                    (rate > 0f ? away : back).Add(MathF.Abs(rate));
                }
            }
        }

        // 速い方から 1/5 の平均: ゆっくり戻る間に混ざる、はっとした戻しを拾う。
        static float Fast(List<float> x) => x.Count == 0 ? 0f : x.OrderDescending().Take(Math.Max(1, x.Count / 5)).Average();
        var mean = height.Average();
        var n = MathF.Max(1f, tilt.Count * 24f);
        return [tilt.Average(), Fast(away), Fast(back), mean / stand, MathF.Sqrt(height.Average(h => (h - mean) * (h - mean))), tone / n, strive / n, walked, fell];
    }
}
