using System.Numerics;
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

    private static string Describe(LocomotionLayerHarness.Outcome o) => FormattableString.Invariant(
        $"{(float.IsNaN(o.DownAt) ? "立っている" : $"{o.DownAt:0.00} 秒に倒れた")} 終わりの骨盤高 {o.EndHeight:0.00} m 床の上向き {o.GroundShare * 100:0}%W 外の力 {o.GhostShare * 100:0.0}%W 隙間 最大 {o.MaxGap * 100:0.0} cm 捕捉点の誤差(終) {o.PushEnd * 100:0.0} cm 配った力と床の差 {o.DiffMean * 100:0.0}%W（偏り {o.DiffBias * 100:0.0} = x {o.BiasVector.X * 100:0.0} y {o.BiasVector.Y * 100:0.0} z {o.BiasVector.Z * 100:0.0}）");

    private static float EnvF(string name, float fallback) => float.TryParse(Environment.GetEnvironmentVariable(name), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : fallback;

    private static FighterTuning WithPosture(float hz) => FighterTuning.LocomotionStand with
    {
        Locomotion = FighterTuning.LocomotionStand.Locomotion! with { PostureHz = hz, TrunkStiffnessRatio = EnvF("LAYER_TRUNK", 0f), AnklePitchStiffness = EnvF("LAYER_PITCH", FighterTuning.LocomotionStand.Locomotion!.AnklePitchStiffness), PostureNullSpace = EnvF("LAYER_NULL", 1f) > 0f, YawHoldHz = EnvF("LAYER_YAW", FighterTuning.LocomotionStand.Locomotion!.YawHoldHz), YawHoldDampingRatio = EnvF("LAYER_YAWZ", 1f), HeightForceLimit = EnvF("LAYER_FMAX", FighterTuning.LocomotionStand.Locomotion!.HeightForceLimit), AnkleRollStiffness = EnvF("LAYER_FLAT", FighterTuning.LocomotionStand.Locomotion!.AnkleRollStiffness), CaptureRate = EnvF("LAYER_K", FighterTuning.LocomotionStand.Locomotion!.CaptureRate), HeightHz = EnvF("LAYER_HEIGHTHZ", FighterTuning.LocomotionStand.Locomotion!.HeightHz) },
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
            var outcome = LocomotionLayerHarness.RunStand(WithPosture(hz), total, shift: t => ShiftProgram(t, move, hold), observe: (t, cpu, frame) =>
            {
                if (t > 2f && cpu.State == FighterState.Standing)
                {
                    var s = LocomotionState.Measure(cpu, BoxingGame.RingSurfaceHeight, LocomotionParameters.Default);
                    if (Environment.GetEnvironmentVariable("LAYER_TIMELINE") == "1" && (int)Math.Round(t / Dt) % 24 == 0)
                    {
                        float Roll(int body) => MathF.Asin(Math.Clamp(Vector3.Transform(Vector3.UnitY, cpu.World.GetState(body).Orientation).X, -1f, 1f)) * 180f / MathF.PI;
                        float Pitch(int body) => MathF.Asin(Math.Clamp(Vector3.Transform(Vector3.UnitY, cpu.World.GetState(body).Orientation).Z, -1f, 1f)) * 180f / MathF.PI;
                        var c0 = cpu.GetLegChain(0);
                        var c1 = cpu.GetLegChain(1);
                        var sumLoad = s.FootLoad[0] + s.FootLoad[1];
                        Console.WriteLine(FormattableString.Invariant(
                            $"    t={t:0.00} 目標 {ShiftProgram(t, 0.5f, 1.5f) ?? -1f:0.00} 足0の割合 {(sumLoad > 1e-6f ? s.FootLoad[0] / sumLoad : float.NaN):0.00} 着いた点 {s.GroundedCount} 重心x {s.Com.X * 100:0.0} z {s.Com.Z * 100:0.0} 足0中心 x {(c0.Ankle.X) * 100:0.0} z {c0.Ankle.Z * 100:0.0} 足1 x {c1.Ankle.X * 100:0.0} z {c1.Ankle.Z * 100:0.0} cm 捕捉点誤差 {(cpu.LocomotionLayer?.CaptureError.Length() ?? 0) * 100:0.0} cm 足0 ピッチ かかと {Pitch(c0.Heel):0.0}° つま先 {Pitch(c0.Toe):0.0}° ロール かかと {Roll(c0.Heel):0.0}° 脛 {Roll(c0.Shin):0.0}° 腿 {Roll(c0.Thigh):0.0}° 足1 かかと {Roll(c1.Heel):0.0}° 骨盤 {Roll(cpu.Parts.Pelvis):0.0}° 骨盤高 {cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:0.00}"));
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

    /// <summary>
    /// 体重移動で崩れる瞬間（既定 2.9〜3.3 秒）を 1 歩ずつ測る: 足ごとの床の力（実測と配った力）・圧力中心（実測と指令）・着いた点の数・足の滑り・足の傾き。
    /// 環境変数: LAYER_FROM・LAYER_TO・LAYER_EVERY（歩）・LAYER_MOVE。力は体重 [%W]、位置は cm。
    /// </summary>
    [TestMethod]
    public void Layer_FailureInstant()
    {
        var move = EnvF("LAYER_MOVE", 0.5f);
        var from = EnvF("LAYER_FROM", 2.9f);
        var to = EnvF("LAYER_TO", 3.3f);
        var every = Math.Max(1, (int)EnvF("LAYER_EVERY", 2f));
        var hold = 1.5f;
        var total = to + 0.1f;
        var hz = EnvF("LAYER_POSTURE", 5f);
        var step = 0;
        LocomotionLayerHarness.RunStand(WithPosture(hz), total, shift: t => ShiftProgram(t, move, hold), observe: (t, cpu, frame) =>
        {
            step++;
            if (t < from || t > to || step % every != 0 || frame is not { } f || cpu.LocomotionLayer is not { } layer)
            {
                return;
            }

            float Pitch(int body) => MathF.Asin(Math.Clamp(Vector3.Transform(Vector3.UnitY, cpu.World.GetState(body).Orientation).Z, -1f, 1f)) * 180f / MathF.PI;
            float Roll(int body) => MathF.Asin(Math.Clamp(Vector3.Transform(Vector3.UnitY, cpu.World.GetState(body).Orientation).X, -1f, 1f)) * 180f / MathF.PI;
            float KneeFlex(LegChainInfo c)
            {
                var rel = Quaternion.Concatenate(cpu.World.GetState(c.Shin).Orientation, Quaternion.Conjugate(cpu.World.GetState(c.Thigh).Orientation));
                return 2f * MathF.Acos(Math.Clamp(MathF.Abs(rel.W), 0f, 1f)) * 180f / MathF.PI;
            }

            var line = new System.Text.StringBuilder(FormattableString.Invariant($"t={t:0.000} 目標 {ShiftProgram(t, move, hold) ?? -1f:0.00} 全体 床Fy {f.Ground.Y / f.Weight * 100:0} 配Fy {layer.DistributedTotal.Y / f.Weight * 100:0} 指令Fy {layer.CommandedForce.Y / f.Weight * 100:0} 床Fxz ({f.Ground.X / f.Weight * 100:0},{f.Ground.Z / f.Weight * 100:0}) 配Fxz ({layer.DistributedTotal.X / f.Weight * 100:0},{layer.DistributedTotal.Z / f.Weight * 100:0}) 他の接触Fy {f.OtherGround.Y / f.Weight * 100:0}"));
            for (var foot = 0; foot < 2; foot++)
            {
                var c = cpu.GetLegChain(foot);
                var heel = cpu.World.GetState(c.Heel);
                var fa = f.FootForce[foot];
                var cop = f.FootCop[foot];
                var d = layer.FootDistributed[foot];
                var ratio = fa.Y > 1f ? new Vector2(fa.X, fa.Z).Length() / fa.Y : float.NaN;
                line.Append(FormattableString.Invariant(
                    $"\n    足{foot}: 床Fy {fa.Y / f.Weight * 100:0} Fxz ({fa.X / f.Weight * 100:0},{fa.Z / f.Weight * 100:0}) 摩擦比 {ratio:0.00} | 配Fy {d.Y / f.Weight * 100:0} Fxz ({d.X / f.Weight * 100:0},{d.Z / f.Weight * 100:0}) 点 {layer.FootPointCount[foot]} | CoP {(cop is { } cp ? $"({cp.X * 100:0.0},{cp.Z * 100:0.0})" : "なし")} かかと x {heel.Position.X * 100:0.0} z {heel.Position.Z * 100:0.0} y {(heel.Position.Y - BoxingGame.RingSurfaceHeight) * 100:0.0} 速さ ({heel.LinearVelocity.X * 100:0.0},{heel.LinearVelocity.Z * 100:0.0}) cm/s ピッチ かかと {Pitch(c.Heel):0.0}° つま先 {Pitch(c.Toe):0.0}° ロール {Roll(c.Heel):0.0}° 膝の曲がり {KneeFlex(c):0.0}° 脛の長さ方向の伸び {(c.Hip - c.Ankle).Length() * 100:0.0} cm"));
            }

            line.Append(FormattableString.Invariant($"\n    重心高 {(f.Com.Y - BoxingGame.RingSurfaceHeight) * 100:0.0} 参照 {layer.HeightReference * 100:0.0} cm 指令CMP ({layer.CommandedCmp.X * 100:0.0},{layer.CommandedCmp.Y * 100:0.0}) 実CoP {(f.Cop is { } cc ? $"({cc.X * 100:0.0},{cc.Z * 100:0.0})" : "なし")} 重心 ({f.Com.X * 100:0.0},{f.Com.Z * 100:0.0}) 骨盤ロール {Roll(cpu.Parts.Pelvis):0.0}° ピッチ {Pitch(cpu.Parts.Pelvis):0.0}° 着いた点 {layer.Grounded}"));
            Console.WriteLine(line.ToString());
        });
    }

    /// <summary>
    /// 荷重が抜けた足（体重移動で浮く足）の足裏の点を 1 点ずつ測る（P3b の 6 回目 (a)）: 点の床からの高さ・着いた印・体（かかと / つま先）ごとの荷重・足の体の向き（ピッチ・ロール・ヨー）・膝と股。
    /// 環境変数: LAYER_FROM・LAYER_TO・LAYER_EVERY（歩）・LAYER_MOVE・LAYER_LO・LAYER_POSTURE。力は体重 [%W]、高さは mm。
    /// </summary>
    [TestMethod]
    public void Layer_HoverFoot()
    {
        var move = EnvF("LAYER_MOVE", 0.5f);
        var from = EnvF("LAYER_FROM", 3.5f);
        var to = EnvF("LAYER_TO", 5.0f);
        var every = Math.Max(1, (int)EnvF("LAYER_EVERY", 24f));
        var hold = 1.5f;
        var hz = EnvF("LAYER_POSTURE", 5f);
        var step = 0;
        LocomotionLayerHarness.RunStand(WithPosture(hz), to + 0.05f, shift: t => ShiftProgram(t, move, hold), observe: (t, cpu, frame) =>
        {
            step++;
            if (t < from || t > to || step % every != 0 || frame is not { } f || cpu.LocomotionLayer is not { } layer)
            {
                return;
            }

            var s = LocomotionState.Measure(cpu, BoxingGame.RingSurfaceHeight, LocomotionParameters.Default);
            var sum = s.FootLoad[0] + s.FootLoad[1];
            var weak = s.FootLoad[0] <= s.FootLoad[1] ? 0 : 1;
            var c = cpu.GetLegChain(weak);
            string Tilt(int body)
            {
                var q = cpu.World.GetState(body).Orientation;
                var up = Vector3.Transform(Vector3.UnitY, q);
                var fwd = Vector3.Transform(Vector3.UnitZ, q);
                var pitch = MathF.Asin(Math.Clamp(fwd.Y, -1f, 1f)) * 180f / MathF.PI;
                var roll = MathF.Asin(Math.Clamp(up.X, -1f, 1f)) * 180f / MathF.PI;
                var yaw = MathF.Atan2(fwd.X, fwd.Z) * 180f / MathF.PI;
                return FormattableString.Invariant($"ピッチ {pitch:0.0}° ロール {roll:0.0}° ヨー {yaw:0.0}°");
            }

            float Load(int body) => s.BodyLoad.TryGetValue(body, out var l) ? l / (Dt * f.Weight) * 100f : 0f;
            var heel = cpu.World.GetState(c.Heel);
            var toe = cpu.World.GetState(c.Toe);
            float KneeFlex()
            {
                var rel = Quaternion.Concatenate(cpu.World.GetState(c.Shin).Orientation, Quaternion.Conjugate(cpu.World.GetState(c.Thigh).Orientation));
                return 2f * MathF.Acos(Math.Clamp(MathF.Abs(rel.W), 0f, 1f)) * 180f / MathF.PI;
            }

            var line = new System.Text.StringBuilder(FormattableString.Invariant(
                $"t={t:0.000} 目標 {ShiftProgram(t, move, hold) ?? -1f:0.00} 抜けた足 {weak} 割合 {(sum > 1e-6f ? s.FootLoad[weak] / sum : float.NaN):0.00} 荷重 かかと {Load(c.Heel):0.0}%W つま先 {Load(c.Toe):0.0}%W 配Fy {layer.FootDistributed[weak].Y / f.Weight * 100:0}%W 点 {layer.FootPointCount[weak]}"));
            line.Append(FormattableString.Invariant($"\n    かかと 中心高 {(heel.Position.Y - BoxingGame.RingSurfaceHeight) * 1000:0.0} mm {Tilt(c.Heel)} | つま先 中心高 {(toe.Position.Y - BoxingGame.RingSurfaceHeight) * 1000:0.0} mm {Tilt(c.Toe)} | 脛 {Tilt(c.Shin)} | 腿 {Tilt(c.Thigh)} | 膝の曲がり {KneeFlex():0.0}° | 骨盤 {Tilt(cpu.Parts.Pelvis)} | 他方のかかと {Tilt(cpu.GetLegChain(1 - weak).Heel)} | 他方の腿 {Tilt(cpu.GetLegChain(1 - weak).Thigh)}"));
            line.Append("\n    点の高さ[mm](着:*) ");
            for (var i = 0; i < s.Points.Count; i++)
            {
                var p = s.Points[i];
                if (p.Foot != weak)
                {
                    continue;
                }

                line.Append(FormattableString.Invariant($"{(p.Body == c.Heel ? 'H' : 'T')}{(p.Position.Y - BoxingGame.RingSurfaceHeight) * 1000:0.0}{(s.Grounded[i] ? "*" : "")} "));
            }

            Console.WriteLine(line.ToString());
        });
    }

    /// <summary>
    /// 配った床の力と実際の床の力の一致を、崩れる前（既定 0〜4.2 秒: 前足へ移して保つところまで）だけで測る。条件は環境変数（LAYER_NULL・LAYER_FMAX・LAYER_POSTUREHZ・LAYER_LO・LAYER_FLAT・LAYER_HEIGHTHZ）。
    /// 差 = |配った合計 − 床の合計| の平均 [%W]、偏り = その平均ベクトル（縦が符号つきで、配った方が大きければ +）。
    /// </summary>
    [TestMethod]
    public void Layer_ForceMatch()
    {
        var seconds = EnvF("LAYER_SECONDS", 4.2f);
        foreach (var hz in (Environment.GetEnvironmentVariable("LAYER_POSTUREHZ") ?? "5").Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)))
        {
            Console.WriteLine(FormattableString.Invariant($"一致 姿勢 {hz,3:0.#} Hz: {Describe(LocomotionLayerHarness.RunStand(WithPosture(hz), seconds, shift: t => ShiftProgram(t, 0.5f, 1.5f)))}"));
        }
    }

    /// <summary>検査台の押し（胸の質量 × 速さの力積）が、体の重心の速さへ換算するといくつになるか。</summary>
    [TestMethod]
    public void Layer_PushScale()
    {
        using var game = new BoxingGame(FighterTuning.LocomotionStand, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        var cpu = game.Cpu;
        var chest = game.World.GetMass(cpu.Parts.Chest);
        var total = cpu.AllParts.Sum(id => game.World.GetMass(id));
        Console.WriteLine(FormattableString.Invariant($"押しの尺度: 胸 {chest:0.0} kg / 全体 {total:0.0} kg = {chest / total:0.000}（検査台の押し 1 m/s は重心の速さ {chest / total:0.000} m/s）"));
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
            Console.WriteLine(FormattableString.Invariant($"姿勢 {hz,4:0.#} Hz: {Describe(LocomotionLayerHarness.RunStand(WithPosture(hz), seconds, push))}"));
        }
    }
}
