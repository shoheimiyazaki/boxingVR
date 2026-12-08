using System.Globalization;
using System.Text;
using MiniRing.Arena;
using MiniRing.Diagnostics;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>調査（P4、2026-12-08）: 手の質量を変える前後で、素手・グローブの右ストレートの拳の最高速・当たりの質量と運動量・打った側の前腕の曲がりを、間合い 6 点 × 種 3 つで出す。環境変数 HM_OUT に書く。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class HandMassProbe
{
    [TestMethod]
    public void Dump()
    {
        var path = Environment.GetEnvironmentVariable("HM_OUT");
        if (string.IsNullOrEmpty(path)) { return; }
        var sb = new StringBuilder();
        var inv = CultureInfo.InvariantCulture;
        foreach (var wear in new[] { HandWear.None, HandWear.Glove })
        {
            var peaks = new List<float>();
            var masses = new List<float>();
            var speeds = new List<float>();
            var momenta = new List<float>();
            var bends = new List<float>();
            var boneBreaks = 0;
            var hits = 0;
            var runs = 0;
            foreach (var seed in new[] { 1, 2, 3 })
            {
                foreach (var range in PunchPathTests.Ranges)
                {
                    using var bout = new PunchLab.Bout(new(PunchLabPath.Standard, "still", "reach", range, false), seed, 0.1343f, FighterTuning.Default, new PunchLab.DriveKnobs(), wear);
                    var log = new HitLog(bout.Game);
                    var peak = 0f;
                    for (var guard = 0; bout.PunchTime is null; guard++)
                    {
                        if (guard > 6000) { break; }
                        bout.Step();
                        log.Record(guard / 240f);
                    }

                    if (bout.PunchTime is null) { continue; }
                    runs++;
                    for (var k = 0; k < 360 && bout.PunchTime is { } t && t < 1.2f; k++)
                    {
                        peak = MathF.Max(peak, bout.Game.Player.GloveVelocity(Hand.Right).Length());
                        bout.Step();
                        log.Record(k / 240f);
                    }

                    peaks.Add(peak);
                    var first = log.Events.FirstOrDefault(e => e.Kind == HitLogKind.Hit && e.Attacker == "red");
                    if (first is not null)
                    {
                        hits++;
                        var note = first.Note;
                        var mass = float.Parse(note.Split("mass=")[1].Split("kg")[0], inv);
                        masses.Add(mass);
                        speeds.Add(first.Speed);
                        momenta.Add(mass * first.Speed);
                    }

                    foreach (var e in log.Events)
                    {
                        if (e.Victim == "red" && e.Kind == HitLogKind.Cut && e.Part == "Forearm" && !float.IsNaN(e.BentRatio) && e.BentRatio > 0f) { bends.Add(e.BentRatio); }
                        if (e.Victim == "red" && e.Kind is HitLogKind.Bone or HitLogKind.Sever) { boneBreaks++; }
                    }
                }
            }

            string Stat(List<float> v) => v.Count == 0 ? "-" : $"mean {v.Average():0.00} min {v.Min():0.00} max {v.Max():0.00} (n {v.Count})";
            sb.AppendLine(inv, $"{wear}: runs {runs}, hits {hits}");
            sb.AppendLine("  peak fist speed m/s " + Stat(peaks));
            sb.AppendLine("  hit speed m/s " + Stat(speeds));
            sb.AppendLine("  hit effective mass kg " + Stat(masses));
            sb.AppendLine("  hit momentum kg m/s " + Stat(momenta));
            sb.AppendLine(inv, $"  puncher forearm bend>0 events: {bends.Count} {Stat(bends)}; bone/sever events on the puncher: {boneBreaks}");
        }

        File.WriteAllText(path, sb.ToString());
    }
}
