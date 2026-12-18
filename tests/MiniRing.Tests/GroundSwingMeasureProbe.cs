using System.Numerics;
using MiniRing.Arena;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>
/// 調査用（2026-12-13）: 倒れた相手への武器の攻めの、本番での刃先の動き（目標と実際）・体の沈み。ラボの値（刀の打ち下ろし: 切先 29 m/s・道のり 7.1 m・0.84 s）と並べる。
/// 実行: --filter "FullyQualifiedName~GroundSwingMeasureProbe" --logger "console;verbosity=detailed"。環境変数 GSM_CHARS・GSM_MOVES・GSM_SEEDS で絞る。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class GroundSwingMeasureProbe
{
    [TestMethod]
    public void Measure()
    {
        var chars = (Environment.GetEnvironmentVariable("GSM_CHARS") ?? "jin").Split(',');
        var moves = (Environment.GetEnvironmentVariable("GSM_MOVES") ?? "cut,kesa,sweep,juji,thrust").Split(',');
        var seeds = (Environment.GetEnvironmentVariable("GSM_SEEDS") ?? "1,2").Split(',').Select(int.Parse).ToArray();
        var victimId = Environment.GetEnvironmentVariable("GSM_VICTIM") ?? "daichi";
        Console.WriteLine("| 攻め手 | 技 | 種 | 振り時間 s | 刃先最高速 m/s(実) | (目標) | 刃先最高 m(床上) | 刃先道のり m(実) | (目標) | 腰の最低 m | 腰の最高 m | 刃先の最高−最低 m | 刃先が頭の上へ m | 当たりJ | 削れセル | 自傷セル | 倒れた |");
        Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var id in chars)
        {
            var attacker = CharacterRoster.Get(id);
            var victim = CharacterRoster.Get(victimId);
            foreach (var move in moves)
            {
                foreach (var seed in seeds)
                {
                    Run(attacker, victim, move, seed);
                }
            }
        }
    }

    private static void Run(FighterCharacter attacker, FighterCharacter victim, string move, int seed)
    {
        var corners = GroundLab.ForceMove(CharacterBout.For(victim, attacker, seed, referee: false), attacker, move);
        using var game = new BoxingGame(seed: seed, corners: corners);
        const float dt = 1f / 60f;
        var wasStriking = false;
        var tips = new List<Vector3>();
        var overHead = new List<float>();
        var goals = new List<Vector3>();
        float pelvisMin = float.MaxValue, pelvisMax = float.MinValue, startAt = 0f, hits = 0f;
        var reported = 0;
        var cells = 0;
        var selfBefore = game.Cpu.Voxels is { } c0 ? c0.Parts.Sum(p => p.Body.Grid.FilledCount) : 0;
        var fell = false;
        var partsBefore = new Dictionary<string, int>();
        var cellsBefore = game.Player.Voxels is { } v0 ? v0.Parts.Sum(p => p.Body.Grid.FilledCount) : 0;
        for (var t = 0f; t < 14f && reported < 1; t += dt)
        {
            if (t > 2.518f)
            {
                game.Player.Concussion = 0.97f;
            }

            game.Step(default, dt);
            var control = game.CpuControl as GroundStriker;
            var striking = control?.Ground.Striking == true;
            if (striking)
            {
                if (!wasStriking)
                {
                    tips.Clear();
                    overHead.Clear();
                    goals.Clear();
                    pelvisMin = float.MaxValue;
                    pelvisMax = float.MinValue;
                    startAt = t;
                    hits = 0f;
                    selfBefore = game.Cpu.Voxels is { } c1 ? c1.Parts.Sum(p => p.Body.Grid.FilledCount) : 0;
                    fell = false;
                    partsBefore = Parts(game.Cpu);
                    cellsBefore = game.Player.Voxels is { } v1 ? v1.Parts.Sum(p => p.Body.Grid.FilledCount) : 0;
                }

                Vector3? tip = null, goal = null;
                foreach (var h in new[] { Hand.Right, Hand.Left })
                {
                    tip ??= game.Cpu.BladeTipWorld(h);
                    goal ??= game.Cpu.BladeTipTargetWorld(h);
                }

                if (tip is { } tp)
                {
                    tips.Add(tp);
                    overHead.Add(tp.Y - game.Cpu.HeadPosition.Y);
                }

                if (goal is { } gl)
                {
                    goals.Add(gl);
                }

                fell |= game.Cpu.State != FighterState.Standing;
                pelvisMin = MathF.Min(pelvisMin, game.Cpu.PelvisPosition.Y);
                pelvisMax = MathF.Max(pelvisMax, game.Cpu.PelvisPosition.Y);
                foreach (var hit in game.RecentHits)
                {
                    if (hit.Attacker == game.Cpu && hit.Victim == game.Player)
                    {
                        hits += hit.Energy;
                    }
                }
            }
            else if (wasStriking && tips.Count > 10)
            {
                cells = Math.Max(0, cellsBefore - (game.Player.Voxels is { } v2 ? v2.Parts.Sum(p => p.Body.Grid.FilledCount) : 0));
                var speeds = Speeds(tips, dt);
                var gSpeeds = Speeds(goals, dt);
                var floor = game.Cpu.PelvisPosition.Y; // 参考のため床の高さは別に出さない
                _ = floor;
                Console.WriteLine($"| {attacker.Id} | {move} | {seed} | {t - startAt:0.00} | {speeds.Max():0.0} | {(gSpeeds.Length > 0 ? gSpeeds.Max() : 0f):0.0} | {tips.Max(p => p.Y):0.00} | {Path(tips):0.0} | {Path(goals):0.0} | {pelvisMin:0.00} | {pelvisMax:0.00} | {tips.Max(p => p.Y) - tips.Min(p => p.Y):0.00} | {overHead.Max():0.00} | {hits:0} | {cells} | {Math.Max(0, selfBefore - (game.Cpu.Voxels is { } c2 ? c2.Parts.Sum(p => p.Body.Grid.FilledCount) : 0))} | {(fell ? "倒れた" : "-")} |");
                var after = Parts(game.Cpu);
                Console.WriteLine("   自傷の部位: " + string.Join(" ", after.Where(kv => partsBefore.GetValueOrDefault(kv.Key) - kv.Value >= 3).Select(kv => $"{kv.Key}-{partsBefore[kv.Key] - kv.Value}")));
                reported++;
            }

            wasStriking = striking;
        }

        if (reported == 0)
        {
            Console.WriteLine($"| {attacker.Id} | {move} | {seed} | 打たなかった |");
        }
    }

    private static Dictionary<string, int> Parts(Fighter f) => f.Voxels is { } v ? v.Parts.GroupBy(p => p.Kind.ToString()).ToDictionary(g => g.Key, g => g.Sum(p => p.Body.Grid.FilledCount)) : [];

    private static float Path(List<Vector3> p)
    {
        var l = 0f;
        for (var i = 1; i < p.Count; i++)
        {
            l += Vector3.Distance(p[i - 1], p[i]);
        }

        return l;
    }

    private static float[] Speeds(List<Vector3> p, float dt)
    {
        var s = new float[Math.Max(0, p.Count - 1)];
        for (var i = 1; i < p.Count; i++)
        {
            s[i - 1] = Vector3.Distance(p[i], p[i - 1]) / dt;
        }

        return s;
    }
}
