using System.Globalization;
using System.Text;
using MiniRing.Arena;

namespace MiniRing.Tests;

/// <summary>調査（P3、2026-12-08）: 股・膝・足首の拘束の固さで、右ストレートの胸の回り（鉛直軸）がなぜ速くなるか。胸・骨盤・腹の角速度の最大と、足の接地・骨盤の高さを、間合い 6 点の平均で出す。環境変数 TR_OUT に書く。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class TrunkRateProbe
{
    private static (float Chest, float Pelvis, float Abdomen, float ChestMinusPelvis, float PelvisY) Measure(FighterTuning tuning, float range)
    {
        using var bout = new PunchLab.Bout(new(PunchLabPath.Standard, "still", "reach", range, false), 1, 0.1343f, tuning with { HipTwistShare = 0.45f, ChestTwistResponseSeconds = 0.025f }, new PunchLab.DriveKnobs());
        for (var guard = 0; bout.PunchTime is null; guard++)
        {
            if (guard > 6000) { return default; }
            bout.Step();
        }

        var f = bout.Game.Player;
        var world = bout.Game.World;
        float chestMax = 0f, pelvisMax = 0f, abdomenMax = 0f, relMax = 0f, py = 0f;
        var n = 0;
        while (bout.PunchTime is { } t && t < 0.13f)
        {
            if (t >= 0f)
            {
                var chest = MathF.Abs(world.GetState(f.Parts.Chest).AngularVelocity.Y);
                var pelvis = MathF.Abs(world.GetState(f.Parts.Pelvis).AngularVelocity.Y);
                var abd = MathF.Abs(world.GetState(f.Parts.Abdomen ?? f.Parts.Chest).AngularVelocity.Y);
                chestMax = MathF.Max(chestMax, chest);
                pelvisMax = MathF.Max(pelvisMax, pelvis);
                abdomenMax = MathF.Max(abdomenMax, abd);
                relMax = MathF.Max(relMax, MathF.Abs(world.GetState(f.Parts.Chest).AngularVelocity.Y - world.GetState(f.Parts.Pelvis).AngularVelocity.Y));
                py += f.PelvisPosition.Y;
                n++;
            }

            bout.Step();
        }

        return (chestMax, pelvisMax, abdomenMax, relMax, n == 0 ? 0f : py / n);
    }

    [TestMethod]
    public void Dump()
    {
        var path = Environment.GetEnvironmentVariable("TR_OUT");
        if (string.IsNullOrEmpty(path)) { return; }
        var sb = new StringBuilder();
        var legacy = FighterTuning.Default with { TrunkRotatorTorque = 28.2f, TrunkTwistFeedForward = 0f };
        foreach (var (name, hip, knee, ankle) in new[] { ("legs 0", 0f, 0f, 0f), ("hip15", 15f, 0f, 0f), ("knee15", 0f, 15f, 0f), ("ankle20", 0f, 0f, 20f), ("final", 15f, 15f, 20f), ("all20", 20f, 20f, 20f) })
        {
            var tuning = legacy with { HipJointHz = hip, KneeJointHz = knee, AnkleJointHz = ankle };
            var rows = PunchPathTests.Ranges.Select(r => Measure(tuning, r)).ToArray();
            string Fmt(Func<(float Chest, float Pelvis, float Abdomen, float ChestMinusPelvis, float PelvisY), float> g) => string.Join(" ", rows.Select(r => g(r).ToString("0.00", CultureInfo.InvariantCulture))) + $" | mean {rows.Average(g):0.00}";
            sb.AppendLine(CultureInfo.InvariantCulture, $"{name}: baseline torque 28.2 N·m");
            sb.AppendLine("  chest   " + Fmt(r => r.Chest));
            sb.AppendLine("  pelvis  " + Fmt(r => r.Pelvis));
            sb.AppendLine("  abdomen " + Fmt(r => r.Abdomen));
            sb.AppendLine("  chest-pelvis " + Fmt(r => r.ChestMinusPelvis));
            sb.AppendLine("  pelvisY " + Fmt(r => r.PelvisY));
        }

        File.WriteAllText(path, sb.ToString());
    }
}
