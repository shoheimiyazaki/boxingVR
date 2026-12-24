using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Text.Json;

namespace MiniRing.Tests;

/// <summary>
/// ランキング戦の記録の試合を回し直し、床の外へ流れて落ちた選手の足の運びを読む（通常の実行から外す）。
/// 環境変数 RINGOUT_BOUTS に試合の id（カンマ区切り）、RINGOUT_TAIL に落ちる前の何秒を出すか。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class RingOutProbe
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void HowTheBodyRunsAwayFromItsFeet()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "CLAUDE.md"))) { root = Path.GetDirectoryName(root)!; }
        var wanted = (Environment.GetEnvironmentVariable("RINGOUT_BOUTS") ?? "r1-07-open-011").Split(',');
        var tail = float.Parse(Environment.GetEnvironmentVariable("RINGOUT_TAIL") ?? "2.2", CultureInfo.InvariantCulture);
        var dbg = float.Parse(Environment.GetEnvironmentVariable("RINGOUT_DBG") ?? "1e9", CultureInfo.InvariantCulture);
        var glide = typeof(Fighter).GetField("_glide", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var org = MiniRing.Arena.Organizations.Get("vkf");
        foreach (var line in File.ReadLines(Path.Combine(root, Environment.GetEnvironmentVariable("RINGOUT_LEAGUE") ?? "league/ranking/vkf/bouts.jsonl")))
        {
            var b = JsonDocument.Parse(line).RootElement;
            var id = b.GetProperty("id").GetString()!;
            if (!wanted.Contains(id)) { continue; }

            var (red, blue, division) = MiniRing.Arena.OrgBouts.Enter(org, MiniRing.Arena.Ranking.RankedPool.Find(b.GetProperty("red").GetString()!)!, MiniRing.Arena.Ranking.RankedPool.Find(b.GetProperty("blue").GetString()!)!);
            var lost = b.GetProperty("winner").GetString() == "red" ? 1 : 0;
            var log = new Queue<(float T, string Text)>();
            var results = MiniRing.Arena.TvScout.Run(MiniRing.Arena.RosterLeague.ContenderOf(red, blue.Id, null), MiniRing.Arena.RosterLeague.ContenderOf(blue, red.Id, null), red.Wear, blue.Wear, red.Weapon, blue.Weapon,
                b.GetProperty("rounds").GetInt32(), [b.GetProperty("seed").GetInt32()], b.GetProperty("speed").GetSingle(), b.GetProperty("fps").GetInt32(), red, blue, referee: true, b.GetProperty("breakSeconds").GetSingle(), org.In(division), (_, game) =>
                {
                    var n = 0;
                    return time =>
                    {
                        if (n++ % 3 != 0) { return; }
                        var f = lost == 0 ? game.Player : game.Cpu;
                        var p = f.PelvisPosition;
                        var v = f.CenterOfMassVelocity with { Y = 0f };
                        var dir = v.Length() > 0.05f ? Vector3.Normalize(v) : Vector3.Zero;
                        string Foot(int k)
                        {
                            var pose = f.Footwork.Pose(k);
                            return $"{(pose.Swinging ? "S" : "-")}{Ahead(pose.Ball):+0.00;-0.00}";
                        }

                        float Ahead(Vector3 q) => Vector3.Dot((q - p) with { Y = 0f }, dir);
                        var landing = f.Footwork.Landing is { } l ? $"to {Ahead(new Vector3(l.Ball.X, 0f, l.Ball.Y)):+0.00;-0.00} u {f.Footwork.SwingFraction:0.0}" : "";
                        var side = Vector3.Dot(dir, f.Frame.Forward);
                        log.Enqueue((time, string.Create(CultureInfo.InvariantCulture, $"{time:0.00} {(game.InReset ? "RESET " : "")}{f.State} edge {game.Layout.EdgeDistance(p):0.00} h {p.Y:0.00} v {v.Length():0.00} fwd {side:+0.0;-0.0} lead {Foot(0)} rear {Foot(1)} {landing} glide {(glide.GetValue(f) is Vector3 g ? Vector3.Dot(g, dir).ToString("0.0", CultureInfo.InvariantCulture) : "-")} accel {f.DiagLocomotionAccel:0.0} charge {f.StepCharge:0.00}")));
                        while (log.Peek().T < time - tail) { log.Dequeue(); }
                    };
                });
            Console.WriteLine($"RESULT {id} was {b.GetProperty("finish").GetString()!.Split("  ")[0]} now {results[0].Finish} R{results[0].Round} {results[0].RoundTime.ToString("0.0", CultureInfo.InvariantCulture)}");
            TestContext.WriteLine($"== {id} lost {(lost == 0 ? "red" : "blue")} leg? {results[0].Finish} {results[0].RoundTime:0.00} checksum {results[0].Checksum:x16} / {b.GetProperty("checksum")}");
            foreach (var (_, text) in log) { TestContext.WriteLine(text); }
        }
    }
}
