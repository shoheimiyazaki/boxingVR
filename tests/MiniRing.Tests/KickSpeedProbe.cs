#pragma warning disable
using MiniRing.Body;
using System.Numerics;
using MiniRing.Arena;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>P9-1 の切り分け（調査用）: 蹴りの目標（足首・膝の指令）の先の速さと、体の足首・つま先の速さを同じ蹴りで並べる。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class KickSpeedProbe
{
    private static float Peak(List<Vector3> p, float dt, int k = 4)
    {
        float best = 0f;
        for (var i = k; i < p.Count - k; i++)
        {
            best = MathF.Max(best, ((p[i + k] - p[i - k]) / (2 * k * dt)).Length());
        }
        return best;
    }

    private static float PeakAt(List<Vector3> p, float dt, int k = 4)
    {
        float best = 0f; var at = 0;
        for (var i = k; i < p.Count - k; i++) { var v = ((p[i + k] - p[i - k]) / (2 * k * dt)).Length(); if (v > best) { best = v; at = i; } }
        return at * dt;
    }

    [TestMethod]
    public void GoalVsBody()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("| 蹴り | 後ろ脚 | 時間 s | 足首の目標 m/s | 膝の目標 m/s | 体の足首 m/s | 体のつま先 m/s | 体の膝 m/s | 目標経路の長さ(足首) m | 当たりの足の速さ m/s | 当たりの時刻 s | 足首の山の時刻 s | 当たったか |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var tech in new[] { KickTechnique.Front, KickTechnique.Middle, KickTechnique.High, KickTechnique.Roundhouse, KickTechnique.RoundhouseHigh, KickTechnique.Side, KickTechnique.Back, KickTechnique.Axe, KickTechnique.Knee })
        {
            foreach (var rear in new[] { false, true })
            {
                var spec = KickSpec.Of(tech);
                var duration = spec.Seconds ?? spec.Duration;
                var side = rear ? Hand.Right : Hand.Left;
                var goalA = new List<Vector3>(); var goalK = new List<Vector3>(); var ankle = new List<Vector3>(); var toe = new List<Vector3>(); var knee = new List<Vector3>();
                const float dt = 1f / 240f;
                var outcome = KickMocap.Doll(BodyBuild.Standard, spec, side, spec.Standoff, duration, 1, (game, _, t) =>
                {
                    var a = game.Player;
                    if (t > duration) { return; }
                    ankle.Add(a.AnklePosition(side)); knee.Add(a.KneePosition(side));
                    toe.Add(a.HeelPosition(side));
                }, (game, leg, t) =>
                {
                    var a = game.Player;
                    if (leg is { } l && t <= duration)
                    {
                        goalA.Add(a.Frame.LocalToWorld(l.TargetLocal));
                        if (l.KneeLocal is { } k) { goalK.Add(a.Frame.LocalToWorld(k)); }
                    }
                });
                var len = 0f; for (var i = 1; i < goalA.Count; i++) { len += (goalA[i] - goalA[i - 1]).Length(); }
                sb.AppendLine($"| {tech} | {rear} | {duration:F2} | {Peak(goalA, dt):F1} | {(goalK.Count > 8 ? Peak(goalK, dt).ToString("F1") : "-")} | {Peak(ankle, dt):F1} | (かかと){Peak(toe, dt):F1} | {Peak(knee, dt):F1} | {len:F2} | {outcome.Speed:F1} | {outcome.HitTime:F2} | {PeakAt(ankle, dt):F2} | {outcome.Landed} {outcome.Part} |");
            }
        }
        File.WriteAllText(Environment.GetEnvironmentVariable("KICKSPEED_OUT") ?? "kickspeed.md", sb.ToString());
    }
}
