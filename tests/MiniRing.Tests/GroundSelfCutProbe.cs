using System.Numerics;
using MiniRing.Arena;
using MiniRing.Bots;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>
/// 調べ物: 倒れた相手への斬り下ろし（jin・cut・流れる型）で、攻め手が自分のどの部位を、振りのどの時刻に削るか（種 1〜8）。
/// GroundFormIngestTests と同じ場面（daichi を 2.5 秒で気絶させて倒す）。docs/plans/SWORD_LUNGE_PLAN.md §10。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class GroundSelfCutProbe
{
    private static readonly int[] VideoSeeds = [3, 6];

    private static readonly int[] TraceSeeds = [1, 3];

    [TestMethod]
    public void WhereTheGroundCutHitsItsOwnBody()
    {
        var results = new (int Self, int Victim, string Line)[8];
        Parallel.For(1, 9, new ParallelOptions { MaxDegreeOfParallelism = 4 }, seed => results[seed - 1] = Measure(seed));
        foreach (var r in results)
        {
            Console.WriteLine(r.Line);
        }

        Console.WriteLine($"total self {results.Sum(r => r.Self)} victim {results.Sum(r => r.Victim)}");
    }

    private static (int Self, int Victim, string Line) Measure(int seed)
    {
        {
            var corners = GroundLab.ForceMove(CharacterBout.For(CharacterRoster.Get("daichi"), CharacterRoster.Get("jin"), seed, referee: false), CharacterRoster.Get("jin"), Environment.GetEnvironmentVariable("GSC_MOVE") ?? "cut");
            using var game = new BoxingGame(seed: seed, corners: corners);
            var was = false;
            var start = 0f;
            Dictionary<string, int> Parts() => game.Cpu.Voxels!.Parts.GroupBy(p => p.Kind.ToString()).ToDictionary(g => g.Key, g => g.Sum(p => p.Body.Grid.FilledCount));
            var before = new Dictionary<string, int>();
            var victim0 = 0;
            int Victim() => game.Player.Voxels!.Parts.Sum(p => p.Body.Grid.FilledCount);
            var log = new List<string>();
            var bladeSelf = 0;
            for (var t = 0f; t < 14f; t += 1f / 60f)
            {
                if (t > 2.518f)
                {
                    game.Player.Concussion = 0.97f;
                }

                var prev = Parts();
                game.Step(default, 1f / 60f);
                var striking = (game.CpuControl as GroundStriker)?.Ground.Striking == true;
                if (striking && !was)
                {
                    start = t;
                    before = prev;
                    victim0 = Victim();
                    var d = new Vector2(game.Cpu.PelvisPosition.X - game.Player.PelvisPosition.X, game.Cpu.PelvisPosition.Z - game.Player.PelvisPosition.Z).Length();
                    log.Add($"start d {d:0.00}");
                }

                if (striking)
                {
                    var w = game.CpuSense.SelfWeapon;
                    foreach (var h in game.SelfWeaponHits.Where(h => h.Victim == game.Cpu))
                    {
                        log.Add($"{t - start:0.00}s hit {h.Part} {h.Cells} at {Vector3.Dot(h.Point - w.Grip, w.Blade):+0.00;-0.00}/{w.Reach:0.00} m");
                    }

                    foreach (var h in game.SelfTouches.Where(h => h.Fighter == game.Cpu && h.Removed > 0))
                    {
                        bladeSelf += h.Part == BodyPartKind.Head ? 0 : h.Removed;
                        log.Add($"{t - start:0.00}s touch {h.Part} {h.Removed} at {Vector3.Dot(h.Point - w.Grip, w.Blade):+0.00;-0.00}/{w.Reach:0.00} m");
                    }

                    var now = Parts();
                    foreach (var (k, v) in prev)
                    {
                        if (now.GetValueOrDefault(k) < v)
                        {
                            log.Add($"{t - start:0.00}s {k} -{v - now.GetValueOrDefault(k)}");
                        }
                    }
                }

                if (!striking && was)
                {
                    var after = Parts();
                    var self = before.Sum(kv => Math.Max(0, kv.Value - after.GetValueOrDefault(kv.Key)));
                    return (self, victim0 - Victim(), $"seed {seed}: self {self} victim {victim0 - Victim()} blade {bladeSelf} | {string.Join("; ", log)}");
                }

                was = striking;
            }
        }

        return (0, 0, $"seed {seed}: no strike");
    }

    /// <summary>動画（2 倍スロー、測りと同じ 1/60 秒の歩み）: 種 3・6 の倒れた相手への斬り下ろし。出力は media_tmp/ground/ground_selfcut.mp4。</summary>
    [TestMethod]
    public void VideoOfTheWorstSeeds()
    {
        var shots = VideoSeeds.Select(seed => new SwingVideo.Shot("倒れた相手への斬り下ろし", $"jin cut seed {seed}", "自分の体を削る所", afterStep =>
        {
            var corners = GroundLab.ForceMove(CharacterBout.For(CharacterRoster.Get("daichi"), CharacterRoster.Get("jin"), seed, referee: false), CharacterRoster.Get("jin"), Environment.GetEnvironmentVariable("GSC_MOVE") ?? "cut");
            using var game = new BoxingGame(seed: seed, corners: corners);
            var was = false;
            for (var t = 0f; t < 8f; t += 1f / 60f)
            {
                if (t > 2.518f)
                {
                    game.Player.Concussion = 0.97f;
                }

                game.Step(default, 1f / 60f);
                var striking = (game.CpuControl as GroundStriker)?.Ground.Striking == true;
                if (t > 2.3f)
                {
                    afterStep(game, t, striking);
                }

                if (!striking && was)
                {
                    break;
                }

                was = striking;
            }

            return $"seed {seed}";
        })).ToList();
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "CLAUDE.md")))
        {
            root = root.Parent;
        }

        Assert.IsNotNull(root);
        var dir = Path.Combine(root.FullName, "media_tmp", "ground");
        Directory.CreateDirectory(dir);
        new SwingVideo(1280, 720, 30, 2f).Make(shots, Path.Combine(dir, Environment.GetEnvironmentVariable("GROUND_VIDEO") ?? "ground_selfcut.mp4"), Console.Out);
    }

    /// <summary>種 1（自傷なし）と 3（自傷が多い）の振りの、体の枠（肩の中心・向き）での握り・切先・相手の腰と、指令の右手の目標（4 歩ごと）。</summary>
    [TestMethod]
    public void TraceTheSwingInTheBodyFrame()
    {
        foreach (var seed in TraceSeeds)
        {
            var corners = GroundLab.ForceMove(CharacterBout.For(CharacterRoster.Get("daichi"), CharacterRoster.Get("jin"), seed, referee: false), CharacterRoster.Get("jin"), Environment.GetEnvironmentVariable("GSC_MOVE") ?? "cut");
            using var game = new BoxingGame(seed: seed, corners: corners);
            var was = false;
            var start = 0f;
            var n = 0;
            Console.WriteLine($"seed {seed}: t | grip | tip | 指令の右手 | 相手の腰 | 頭 y・腰 y");
            for (var t = 0f; t < 8f; t += 1f / 60f)
            {
                if (t > 2.518f)
                {
                    game.Player.Concussion = 0.97f;
                }

                game.Step(default, 1f / 60f);
                var striking = (game.CpuControl as GroundStriker)?.Ground.Striking == true;
                if (striking && !was)
                {
                    start = t;
                }

                if (striking && n++ % 3 == 0)
                {
                    var f = game.Cpu.Frame;
                    var w = game.CpuSense.SelfWeapon;
                    static string V(Vector3 v) => $"({v.X:+0.00;-0.00},{v.Y:+0.00;-0.00},{v.Z:+0.00;-0.00})";
                    Console.WriteLine($"  {t - start:0.00} | {V(f.WorldToLocal(w.Grip))} | {V(f.WorldToLocal(w.Grip + (w.Blade * w.Reach)))} | {V(game.Cpu.LastCommand.Right.TargetLocal)} | {V(f.WorldToLocal(game.Player.PelvisPosition))} | {f.WorldToLocal(game.Cpu.HeadPosition).Y:+0.00} {f.WorldToLocal(game.Cpu.PelvisPosition).Y:+0.00}");
                }

                if (!striking && was)
                {
                    break;
                }

                was = striking;
            }
        }
    }
}
