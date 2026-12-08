using System.Diagnostics;
using System.Globalization;
using System.Text;
using MiniRing.Bots;
using MiniRing.Arena;

namespace MiniRing.Tests;

/// <summary>調査（P3、2026-12-08）: 関節の固さを 1 つずつ変えて、試合（champion vs swarmer）と蹴りでの関節の開きと時間を測る。環境変数 JG_OUT に結果を書く。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class JointGapProbe
{
    private static readonly string[] Joints = ["Neck", "Spine", "LeftHip", "RightHip", "LeftKnee", "RightKnee", "LeftAnkle", "RightAnkle", "LeftShoulder", "RightShoulder", "LeftElbow", "RightElbow"];

    [TestMethod]
    public void Dump()
    {
        var path = Environment.GetEnvironmentVariable("JG_OUT");
        if (string.IsNullOrEmpty(path)) { return; }
        var spec = Environment.GetEnvironmentVariable("JG_VARIANTS") ?? "base";
        var sb = new StringBuilder();
        var baseTuning = FighterTuning.Default;
        foreach (var v in spec.Split(';'))
        {
            var tuning = baseTuning;
            if (v != "base")
            {
                foreach (var kv in v.Split(','))
                {
                    var parts = kv.Split('=');
                    var hz = float.Parse(parts[1], CultureInfo.InvariantCulture);
                    tuning = parts[0] switch
                    {
                        "hip" => tuning with { HipJointHz = hz },
                        "knee" => tuning with { KneeJointHz = hz },
                        "ankle" => tuning with { AnkleJointHz = hz },
                        "neck" => tuning with { NeckJointHz = hz },
                        "leg" => tuning with { LegJointHz = hz },
                        _ => throw new ArgumentException(parts[0]),
                    };
                }
            }

            var max = Joints.ToDictionary(j => j, _ => 0f);
            var samples = Joints.ToDictionary(j => j, _ => new List<float>());
            var sw = Stopwatch.StartNew();
            ulong sum = 0;
            foreach (var seed in new[] { 1, 2 })
            {
                var corners = new BoxingCorners("swarmer", s => BotCatalog.Create("swarmer", s), s => BotCatalog.Create("champion", s));
                using var game = new BoxingGame(tuning, seed, corners);
                for (var i = 0; i < 30 * 60; i++)
                {
                    game.Step(default, 1f / 60f);
                    foreach (var fighter in new[] { game.Player, game.Cpu })
                    {
                        foreach (var (joint, gap) in fighter.JointGaps())
                        {
                            if (max.TryGetValue(joint, out var m))
                            {
                                max[joint] = MathF.Max(m, gap);
                                samples[joint].Add(gap);
                            }
                        }
                    }
                }

                sum ^= game.StateChecksum();
            }

            sw.Stop();
            var line = new StringBuilder();
            line.Append(CultureInfo.InvariantCulture, $"{v}|wall {sw.Elapsed.TotalSeconds:0.0}s|cs {sum:x16}|");
            foreach (var j in Joints)
            {
                var s = samples[j];
                s.Sort();
                var p99 = s.Count == 0 ? 0f : s[(int)(0.99 * (s.Count - 1))];
                line.Append(CultureInfo.InvariantCulture, $"{j} max {max[j] * 1000f:0.0} p99 {p99 * 1000f:0.0}|");
            }

            // 蹴りの振りの間の最大の開き（LegJointGapTests と同じ測り方）
            var mid = KickShin.Heights.First(x => x.File == "roundhouse_mid");
            var kick = LegJointGapTests.SwingGaps(tuning, mid, rear: true);
            line.Append(CultureInfo.InvariantCulture, $"KICK toe {kick.Toe * 1000f:0.0} ankle {kick.Ankle * 1000f:0.0} knee {kick.Knee * 1000f:0.0}");
            sb.AppendLine(line.ToString());
            File.WriteAllText(path, sb.ToString());
        }
    }
}
