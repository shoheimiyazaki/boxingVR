using System.Numerics;
using Aigis.Physics;
using MiniRing.Diagnostics;
using MiniRing.Locomotion;

namespace MiniRing.Tests;

/// <summary>
/// 重心と足裏の層（P3a、docs/plans/LOCOMOTION_LAYER_PLAN.md）の調べ: 層だけで立つか・押しに戻るか・体重を足へ移せるか、姿勢の PD の固さの幅。
/// 環境変数: LAYER_SECONDS（既定 4）・LAYER_POSTUREHZ（"a,b,c"）・LAYER_PUSH（"x,z" m/s）。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class LocomotionLayerProbe
{
    private const float Dt = 1f / 240f;

    internal readonly record struct Outcome(float DownAt, float EndHeight, float GroundShare, float GhostShare, float MaxGap, float PushEnd, float DiffMean, float DiffBias);

    /// <summary>層の設定で立たせ、(秒) 走らせる。<paramref name="pushAt"/> 秒に胸へ <paramref name="push"/> [m/s]（水平）を与える。</summary>
    internal static Outcome RunStand(FighterTuning tuning, float seconds, Vector3 push = default, float pushAt = 3f, Func<float, float?>? shift = null, Action<float, Fighter, BalanceFrame?>? observe = null)
    {
        using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        var cpu = game.Cpu;
        using var ledger = new BalanceLedger(game, g => g.Cpu);
        var downAt = float.NaN;
        double ground = 0, ghost = 0, diff = 0;
        var bias = Vector3.Zero;
        var n = 0;
        var maxGap = 0f;
        var joints = new[]
        {
            HumanoidRagdoll.RagdollJoint.LeftHip, HumanoidRagdoll.RagdollJoint.RightHip, HumanoidRagdoll.RagdollJoint.LeftKnee,
            HumanoidRagdoll.RagdollJoint.RightKnee, HumanoidRagdoll.RagdollJoint.LeftAnkle, HumanoidRagdoll.RagdollJoint.RightAnkle,
        };
        var steps = (int)(seconds / Dt);
        for (var i = 0; i < steps; i++)
        {
            var t = (i + 1) * Dt;
            if (shift is not null)
            {
                cpu.LocomotionGoal = new LocomotionGoal(shift(t));
            }

            if (i == (int)(pushAt / Dt) && push != Vector3.Zero)
            {
                game.World.ApplyLinearImpulse(cpu.Parts.Chest, push * game.World.GetMass(cpu.Parts.Chest));
            }

            game.Step(default, Dt);
            var frame = ledger.Record(t, Dt);
            observe?.Invoke(t, cpu, frame);
            if (float.IsNaN(downAt) && (cpu.State != FighterState.Standing || cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight < 0.5f))
            {
                downAt = t;
            }

            if (t > 1f && frame is { } f)
            {
                ground += f.Ground.Y / f.Weight;
                ghost += (Math.Abs(f.GhostForce.Y) + new Vector2(f.GhostForce.X, f.GhostForce.Z).Length()) / f.Weight;
                if (cpu.LocomotionLayer is { } layer)
                {
                    var d = (layer.DistributedTotal - f.Ground) / f.Weight;
                    diff += d.Length();
                    bias += d;
                }

                n++;
                foreach (var kind in joints)
                {
                    maxGap = MathF.Max(maxGap, cpu.JointGap(kind) ?? 0f);
                }
            }
        }

        var layerEnd = cpu.LocomotionLayer;
        var pushEnd = layerEnd is { Armed: true } ? layerEnd.CaptureError.Length() : float.NaN;
        var m = Math.Max(1, n);
        return new Outcome(downAt, cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight, (float)(ground / m), (float)(ghost / m), maxGap, pushEnd, (float)(diff / m), (bias / m).Length());
    }

    private static string Describe(Outcome o) => FormattableString.Invariant(
        $"{(float.IsNaN(o.DownAt) ? "立っている" : $"{o.DownAt:0.00} 秒に倒れた")} 終わりの骨盤高 {o.EndHeight:0.00} m 床の上向き {o.GroundShare * 100:0}%W 外の力 {o.GhostShare * 100:0.0}%W 隙間 最大 {o.MaxGap * 100:0.0} cm 捕捉点の誤差(終) {o.PushEnd * 100:0.0} cm 配った力と床の差 {o.DiffMean * 100:0.0}%W（偏り {o.DiffBias * 100:0.0}）");

    private static float EnvF(string name, float fallback) => float.TryParse(Environment.GetEnvironmentVariable(name), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : fallback;

    private static FighterTuning WithPosture(float hz) => FighterTuning.LocomotionStand with
    {
        Locomotion = FighterTuning.LocomotionStand.Locomotion! with { PostureHz = hz, TrunkStiffnessRatio = EnvF("LAYER_TRUNK", 0f), FootFlatStiffness = EnvF("LAYER_FLAT", FighterTuning.LocomotionStand.Locomotion!.FootFlatStiffness), CaptureRate = EnvF("LAYER_K", FighterTuning.LocomotionStand.Locomotion!.CaptureRate) },
    };

    /// <summary>体重の置き場の目標の時間変化（最小躍度）: 2 秒まで落ち着き、前足へ → 保つ → 後ろ足へ → 保つ → 前足へ。移る時間は <paramref name="move"/> 秒。</summary>
    internal static float? ShiftProgram(float t, float move, float hold)
    {
        float Smooth(float a, float b, float start) => a + ((b - a) * MinJerk(Math.Clamp((t - start) / move, 0f, 1f)));
        var t1 = 2f;
        var t2 = t1 + move + hold;
        var t3 = t2 + move + hold;
        if (t < t1)
        {
            return null;
        }

        // 落ち着いた置き場（中ほど）から、0（前足）→ 1（後ろ足）→ 0。
        var lo = EnvF("LAYER_LO", 0f);
        var hi = 1f - lo;
        return t < t2 ? Smooth(0.5f, lo, t1) : t < t3 ? Smooth(lo, hi, t2) : Smooth(hi, lo, t3);
    }

    private static float MinJerk(float x) => x * x * x * (10f + (x * ((6f * x) - 15f)));

    /// <summary>体重の置き場を動かし、足 0 の荷重の割合と目標（1 − 置き場）を比べる。</summary>
    [TestMethod]
    public void Layer_WeightShift()
    {
        var move = float.TryParse(Environment.GetEnvironmentVariable("LAYER_MOVE"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var m) ? m : 0.5f;
        var hold = 1.5f;
        var total = 2f + (3f * (move + hold)) + 1f;
        foreach (var hz in (Environment.GetEnvironmentVariable("LAYER_POSTUREHZ") ?? "3,5,8").Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)))
        {
            var samples = new List<(float Time, float Share, float Target)>();
            var outcome = RunStand(WithPosture(hz), total, shift: t => ShiftProgram(t, move, hold), observe: (t, cpu, frame) =>
            {
                if (t > 2f && cpu.State == FighterState.Standing)
                {
                    var s = LocomotionState.Measure(cpu, BoxingGame.RingSurfaceHeight, LocomotionParameters.Default);
                    if (Environment.GetEnvironmentVariable("LAYER_TIMELINE") == "1" && (int)Math.Round(t / Dt) % 24 == 0)
                    {
                        float Roll(int body) => MathF.Asin(Math.Clamp(Vector3.Transform(Vector3.UnitY, cpu.World.GetState(body).Orientation).X, -1f, 1f)) * 180f / MathF.PI;
                        var c0 = cpu.GetLegChain(0);
                        var c1 = cpu.GetLegChain(1);
                        var sumLoad = s.FootLoad[0] + s.FootLoad[1];
                        Console.WriteLine(FormattableString.Invariant(
                            $"    t={t:0.00} 目標 {ShiftProgram(t, 0.5f, 1.5f) ?? -1f:0.00} 足0の割合 {(sumLoad > 1e-6f ? s.FootLoad[0] / sumLoad : float.NaN):0.00} 着いた点 {s.GroundedCount} 重心x {s.Com.X * 100:0.0} z {s.Com.Z * 100:0.0} 足0中心 x {(c0.Ankle.X) * 100:0.0} z {c0.Ankle.Z * 100:0.0} 足1 x {c1.Ankle.X * 100:0.0} z {c1.Ankle.Z * 100:0.0} cm 捕捉点誤差 {(cpu.LocomotionLayer?.CaptureError.Length() ?? 0) * 100:0.0} cm 足0のロール かかと {Roll(c0.Heel):0.0}° 脛 {Roll(c0.Shin):0.0}° 腿 {Roll(c0.Thigh):0.0}° 足1 かかと {Roll(c1.Heel):0.0}° 骨盤 {Roll(cpu.Parts.Pelvis):0.0}° 骨盤高 {cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:0.00}"));
                    }

                    var sum = s.FootLoad[0] + s.FootLoad[1];
                    if (sum > 1e-6f)
                    {
                        var w = ShiftProgram(t, move, hold) ?? 0.5f;
                        samples.Add((t, s.FootLoad[0] / sum, 1f - w));
                    }
                }
            });
            var rms = samples.Count == 0 ? double.NaN : Math.Sqrt(samples.Average(x => (x.Share - x.Target) * (x.Share - x.Target)));
            double HoldMean(float lo, float hi) => samples.Where(x => x.Time >= lo && x.Time < hi).Select(x => (double)x.Share).DefaultIfEmpty(double.NaN).Average();
            var t1 = 2f + move;
            var t2 = t1 + hold + move;
            var t3 = t2 + hold + move;
            Console.WriteLine(FormattableString.Invariant(
                $"体重移動 姿勢 {hz,3:0.#} Hz 移る {move:0.0} 秒: {Describe(outcome)}  足0の荷重 RMS {rms:0.00}  前足で保つ間 {HoldMean(t1 + 0.5f, t1 + hold):0.00} 後ろ足で保つ間 {HoldMean(t2 + 0.5f, t2 + hold):0.00} 最後 {HoldMean(t3 + 0.5f, t3 + hold):0.00}（足0の荷重の割合）"));
        }
    }

    [TestMethod]
    public void Layer_Stand_PostureSweep()
    {
        var seconds = float.TryParse(Environment.GetEnvironmentVariable("LAYER_SECONDS"), out var s) ? s : 4f;
        var hzList = (Environment.GetEnvironmentVariable("LAYER_POSTUREHZ") ?? "2,3,5,8,12,16").Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture));
        var push = Environment.GetEnvironmentVariable("LAYER_PUSH") is { } ps && ps.Split(',') is [var px, var pz]
            ? new Vector3(float.Parse(px, System.Globalization.CultureInfo.InvariantCulture), 0f, float.Parse(pz, System.Globalization.CultureInfo.InvariantCulture)) : Vector3.Zero;
        foreach (var hz in hzList)
        {
            Console.WriteLine(FormattableString.Invariant($"姿勢 {hz,4:0.#} Hz: {Describe(RunStand(WithPosture(hz), seconds, push))}"));
        }
    }
}
