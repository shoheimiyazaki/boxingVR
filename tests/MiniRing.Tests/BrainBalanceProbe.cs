using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;

namespace MiniRing.Tests;

/// <summary>
/// 脳の働きと釣り合いの実験（<c>Fighter.BrainBalance.cs</c>）の調査用: 意識を一定に保って 10 秒立たせ（攻めない・打たれない）、
/// 腰の高さ・重心の揺れ・足の踏み直し・倒れた割合を、設定 × 意識 × 種で並べる。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class BrainBalanceProbe
{
    private const float Dt = 1f / 240f;
    private static readonly float[] Pushes = [1.6f, 2.4f];

    private sealed record Row(string Name, float Level, float Pushed, float Height, float Sway, float Lean, float Walked, bool Fell, float FellAt);

    [TestMethod]
    public void StandingAtEachLevel()
    {
        // 腰の直書き（FaintSag）を 0 にして、腰の高さがバランスだけで決まる体にする。「腰なし」は、同じ揺れで腰を落とさない（対照）。
        FighterTuning Make(float swayDegrees, float loss, float stance) => FighterTuning.Default with
        {
            BrainSway = swayDegrees * MathF.PI / 180f, BrainBalanceLag = 0.3f, BrainRecoveryLoss = loss, BrainStanceShare = stance, FaintSag = 0f,
        };
        const float noSag = 1000f;
        var setups = new (string Name, FighterTuning Tuning)[]
        {
            ("今", FighterTuning.Default),
            ("揺れ0 損1.1", FighterTuning.Default with { BrainRecoveryLoss = 1.1f }),
            ("揺れ35 損0 腰なし", Make(35f, 0f, noSag)), ("揺れ35 損0 腰3", Make(35f, 0f, 3f)),
            ("揺れ35 損1.1 腰なし", Make(35f, 1.1f, noSag)), ("揺れ35 損1.1 腰3", Make(35f, 1.1f, 3f)),
        };
        var levels = new[] { 0.6f, 0.4f };
        var work = setups.SelectMany(s => levels.SelectMany(l => Pushes.SelectMany(p => Enumerable.Range(1, 12).Select(seed => (s, l, p, seed))))).ToList();
        var rows = new ConcurrentBag<Row>();
        Parallel.ForEach(work, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount / 2) }, w => rows.Add(Run(w.s.Name, w.s.Tuning, w.l, w.p, w.seed)));
        Console.WriteLine("| 設定 | 意識 | 押す | 腰の高さ | 重心の揺れ cm | 上体の傾き 平均° | 足の動き m | 倒れた | 倒れた時刻 |");
        foreach (var (name, _) in setups)
        {
            foreach (var pushed in Pushes)
            {
                foreach (var level in levels)
                {
                    var r = rows.Where(x => x.Name == name && x.Level == level && x.Pushed == pushed).ToList();
                    var fell = r.Where(x => x.Fell).ToList();
                    Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                        $"| {name} | {level:0.00} | {pushed:0.0} | {r.Average(x => x.Height):P0} | {100f * r.Average(x => x.Sway):0.0} | {r.Average(x => x.Lean):0.0} | {r.Average(x => x.Walked):0.00} | {fell.Count}/{r.Count} | {(fell.Count > 0 ? fell.Average(x => x.FellAt).ToString("0.0", CultureInfo.InvariantCulture) : "-")} |"));
                }
            }
        }
    }

    private static Row Run(string name, FighterTuning tuning, float level, float pushed, int seed)
    {
        using var game = new BoxingGame(tuning, seed, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        var f = game.Cpu;
        for (var t = 0f; t < 1.5f + (0.07f * seed); t += Dt) // 種ごとに始めをずらす（立つだけの構えは種で動きが変わらない）
        {
            game.Step(default, Dt);
        }

        var ground = BoxingGame.RingSurfaceHeight;
        var stand = f.PelvisPosition.Y - ground;
        var feet = new[] { f.FootworkState.Pose(0).Ball, f.FootworkState.Pose(1).Ball };
        var walked = 0f;
        var heights = 0f;
        var lean = 0f;
        var n = 0;
        var points = new List<Vector2>();
        var nextPush = 2f;
        for (var t = 0f; t < 10f; t += Dt)
        {
            f.Concussion = 1f - level;
            if (pushed > 0f && t >= nextPush)
            {
                // 全身へ同じ速さを足す（向きは種と回で変える）: 打撃の種類によらない、立ち直りの物差し。
                nextPush += 2.5f;
                var angle = (seed * 2.4f) + t;
                var dv = new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle)) * pushed;
                foreach (var id in f.AllParts)
                {
                    game.World.ApplyLinearImpulse(id, dv * game.World.GetMass(id));
                }
            }

            game.Step(default, Dt);
            if (f.State != FighterState.Standing)
            {
                return Result(true, t);
            }

            for (var i = 0; i < 2; i++)
            {
                var ball = f.FootworkState.Pose(i).Ball;
                walked += new Vector2(ball.X - feet[i].X, ball.Z - feet[i].Z).Length();
                feet[i] = ball;
            }

            var com = f.CenterOfMass;
            var middle = 0.5f * (feet[0] + feet[1]);
            if (t > 1f)
            {
                points.Add(new Vector2(com.X - middle.X, com.Z - middle.Z)); // 足の真ん中から見た重心
                heights += (f.PelvisPosition.Y - ground) / stand;
                lean += MathF.Acos(Math.Clamp(Vector3.Transform(Vector3.UnitY, f.TorsoOrientation).Y, -1f, 1f)) * 180f / MathF.PI;
                n++;
            }
        }

        return Result(false, 10f);

        Row Result(bool fell, float at)
        {
            var mean = points.Count > 0 ? points.Aggregate(Vector2.Zero, (a, b) => a + b) / points.Count : Vector2.Zero;
            var sway = points.Count > 0 ? MathF.Sqrt(points.Average(p => Vector2.DistanceSquared(p, mean))) : 0f;
            return new Row(name, level, pushed, n > 0 ? heights / n : 0f, sway, n > 0 ? lean / n : 0f, walked, fell, at);
        }
    }
}
