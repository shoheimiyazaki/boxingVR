#pragma warning disable
using MiniRing.Body;
using System.Numerics;
using MiniRing.Arena;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>P9-1（調査用）: 回し蹴り上の前脚で、体が目標に届かない原因（サーボの速さの上限・トルクの上限・足の力の上限）を、上限を倍にして体の足首の山が動くかで切り分ける。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class KickLimitProbe
{
    private static float Peak(List<Vector3> p, float dt, int k = 4)
    {
        float best = 0f;
        for (var i = k; i < p.Count - k; i++) { best = MathF.Max(best, ((p[i + k] - p[i - k]) / (2 * k * dt)).Length()); }
        return best;
    }

    [TestMethod]
    public void WhichLimit()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("| 蹴り | 脚 | 設定 | 目標 足首 m/s | 体 足首 m/s | 大腿の角速度の山 rad/s | 膝の相対角速度の山 rad/s | 目標との距離の最大 m |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|");
        var baseT = FighterTuning.Default;
        var fw = baseT.Footwork;
        var variants = new (string Name, FighterTuning T)[]
        {
            ("基準", baseT),
            ("サーボの速さ ×2", baseT with { Footwork = fw with { KickLegServoSpeed = fw.KickLegServoSpeed * 2f } }),
            ("脚のトルク ×2", baseT with { Footwork = fw with { KickLegTorqueGain = fw.KickLegTorqueGain * 2f } }),
            ("足・膝の力 ×2", baseT with { Footwork = fw with { KickFootForceGain = fw.KickFootForceGain * 2f, KickKneeForceGain = fw.KickKneeForceGain * 2f, MaxFootForce = fw.MaxFootForce * 2f } }),
            ("足首の力の係数 ×2", baseT with { Footwork = fw with { KickFootForceGain = fw.KickFootForceGain * 2f } }),
            ("膝の力の係数 ×2", baseT with { Footwork = fw with { KickKneeForceGain = fw.KickKneeForceGain * 2f } }),
            ("足の力の上限 ×2", baseT with { Footwork = fw with { MaxFootForce = fw.MaxFootForce * 2f } }),
            ("全部 ×2", baseT with { Footwork = fw with { KickLegServoSpeed = fw.KickLegServoSpeed * 2f, KickLegTorqueGain = fw.KickLegTorqueGain * 2f, KickFootForceGain = fw.KickFootForceGain * 2f, KickKneeForceGain = fw.KickKneeForceGain * 2f, MaxFootForce = fw.MaxFootForce * 2f } }),
        };
        foreach (var tech in new[] { KickTechnique.RoundhouseHigh })
        {
            foreach (var rear in new[] { false, true })
            {
                foreach (var (name, tuning) in variants)
                {
                    var spec = KickSpec.Of(tech);
                    var duration = spec.Seconds ?? spec.Duration;
                    var side = rear ? Hand.Right : Hand.Left;
                    var goalA = new List<Vector3>(); var ankle = new List<Vector3>(); var thighW = new List<float>(); var kneeW = new List<float>();
                    float maxErr = 0f;
                    KickMocap.Doll(BodyBuild.Standard, spec, side, spec.Standoff, duration, 1, (game, _, t) =>
                    {
                        var a = game.Player;
                        if (t > duration) { return; }
                        ankle.Add(a.AnklePosition(side));
                        var p = a.Parts; var legs = side == Hand.Left ? (p.LeftThigh, p.LeftShin) : (p.RightThigh, p.RightShin);
                        var th = game.World.GetState(legs.Item1); var sh = game.World.GetState(legs.Item2);
                        thighW.Add((th.AngularVelocity - game.World.GetState(p.Pelvis).AngularVelocity).Length());
                        kneeW.Add((sh.AngularVelocity - th.AngularVelocity).Length());
                    }, (game, leg, t) =>
                    {
                        var a = game.Player;
                        if (leg is { } l && t <= duration)
                        {
                            var g = a.Frame.LocalToWorld(l.TargetLocal);
                            goalA.Add(g);
                            if (ankle.Count > 0) { maxErr = MathF.Max(maxErr, (g - a.AnklePosition(side)).Length()); }
                        }
                    }, tuning: tuning);
                    sb.AppendLine($"| {tech} | {(rear ? "後ろ" : "前")} | {name} | {Peak(goalA, 1f / 240f):F1} | {Peak(ankle, 1f / 240f):F1} | {(thighW.Count > 0 ? thighW.Max() : 0):F1} | {(kneeW.Count > 0 ? kneeW.Max() : 0):F1} | {maxErr:F2} |");
                }
            }
        }
        File.WriteAllText(Environment.GetEnvironmentVariable("KLIMIT_OUT") ?? "klimit.md", sb.ToString());
    }
}
