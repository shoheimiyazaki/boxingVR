using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Locomotion;

namespace MiniRing.Tests;

/// <summary>部品を積んだ立つ制御（<see cref="ComponentStandTests"/>）の調査用（通常の実行から外す）。押し・体重移動・踏み出しの様子を数字と時系列で見る。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class ComponentStandProbe
{
    private const float Dt = ComponentStandTests.Dt;
    private const float Degrees = ComponentStandTests.Degrees;

    /// <summary>押し（方向 × 速さ）への耐性。旧い層との比べと、踏み出しありなしの比べ。</summary>
    [TestMethod]
    public void Probe_Push()
    {
        foreach (var (label, tuning) in new (string, FighterTuning)[]
        {
            ("踏み出し 外挿 0.5", ComponentStandTests.With(ComponentStandTests.Stack with { StepTriggerDeficit = 0.025f })),
            ("踏み出し 外挿 0", ComponentStandTests.With(ComponentStandTests.Stack with { StepTriggerDeficit = 0.025f, StepLandShare = 0f })),
            ("踏み出し 外挿 0 閾値 0.04", ComponentStandTests.With(ComponentStandTests.Stack with { StepTriggerDeficit = 0.04f, StepLandShare = 0f })),
        })
        {
            foreach (var (name, direction) in new (string, Vector3)[] { ("後ろへ", Vector3.UnitZ), ("前へ", -Vector3.UnitZ), ("横へ", Vector3.UnitX) })
            {
                foreach (var speed in new[] { 1.2f, 1.6f, 2.0f })
                {
                    var steps = 0;
                    var o = LocomotionLayerHarness.RunStand(tuning, 7f, direction * speed, pushAt: 3f, observe: (_, cpu, _) => steps = cpu.LocomotionLayer?.Components?.Steps ?? steps);
                    Console.WriteLine($"{label} 押し {name} {speed} m/s: downAt={o.DownAt} 捕捉点の誤差(終) {o.PushEnd:0.000} 高さ {o.EndHeight:0.000} 歩数 {steps}");
                }
            }
        }
    }

    /// <summary>骨盤への乱れ（軸 × 大きさ）への戻り。前後の固さの比べ。</summary>
    [TestMethod]
    public void Probe_TrunkDisturbance()
    {
        foreach (var pitch in new[] { 0f, 3f })
        {
            var tuning = ComponentStandTests.With(ComponentStandTests.Stack with { TrunkPitchHz = pitch });
            foreach (var (name, axis) in new (string, Vector3)[] { ("ピッチ", Vector3.UnitX), ("ロール", Vector3.UnitZ), ("ヨー", Vector3.UnitY) })
            {
                foreach (var torque in new[] { 2f, 10f })
                {
                    var r = ComponentStandTests.Disturb(tuning, axis, torque);
                    Console.WriteLine($"前後 {pitch} Hz {name} {torque} N·m: downAt={r.DownAt} 横の最大 {r.PeakRoll:0.0}° 1 秒後 {r.RollAfter1s:0.0}° 前後の最大 {r.PeakPitch:0.0}° 1 秒後 {r.PitchAfter1s:0.0}° ヨーの最大 {r.PeakYaw:0.0}° 1 秒後 {r.YawAfter1s:0.0}°");
                }
            }
        }
    }

    /// <summary>踏み出しの時系列（後ろへ 0.4 m/s の押し。体は −Z を向く）: 相・捕捉点・足首・荷重・骨盤の傾き。</summary>
    [TestMethod]
    public void Probe_StepTrace()
    {
        var tuning = ComponentStandTests.With(ComponentStandTests.Stack with { StepTriggerDeficit = 0.025f });
        LocomotionLayerHarness.RunStand(tuning, 5f, Vector3.UnitZ * 0.4f, pushAt: 3f, observe: (t, cpu, _) =>
        {
            if (t >= 3f && t % 0.05f < Dt && cpu.LocomotionLayer?.Components is { } c)
            {
                var state = LocomotionState.Measure(cpu, BoxingGame.RingSurfaceHeight, LocomotionParameters.Default);
                var a0 = cpu.GetLegChain(0).Ankle;
                var a1 = cpu.GetLegChain(1).Ankle;
                var sum = Math.Max(1e-6f, state.FootLoad[0] + state.FootLoad[1]);
                var deficit = state.Pushable.Length > 0 ? Vector2.Distance(SoleGeometry.NearestInside(state.Capture, state.Pushable), state.Capture) : float.NaN;
                Console.WriteLine(FormattableString.Invariant($"t={t:0.00} 相 {c.StepPhase} 捕捉点Z {state.Capture.Y:0.000} 重心Z {state.Com.Z:0.000} 不足 {deficit:0.000} 足首0 ({a0.X:0.00},{a0.Y - BoxingGame.RingSurfaceHeight:0.00},{a0.Z:0.00}) 足首1 ({a1.X:0.00},{a1.Y - BoxingGame.RingSurfaceHeight:0.00},{a1.Z:0.00}) 荷重 {state.FootLoad[0] / sum:0.00}/{state.FootLoad[1] / sum:0.00} 接地 {c.Grounded} 骨盤の傾き {ComponentStandTests.PelvisTiltDegrees(cpu):0.0}° 着地 {c.Steps}"));
            }
        });
    }

    /// <summary>片足へ寄せた立ちで、足ごとの指令の縦の力と、足裏の測り（F1）が読む実際の縦の力・水平の力・かかとの傾き・膝（B3: 荷重の割合がずれる所）。</summary>
    [TestMethod]
    public void Probe_FootForceTracking()
    {
        static float? Program(float t) => t < 3f ? null : 0.5f - (0.5f * ComponentStandTests.Smooth((t - 3f) / 0.5f));
        var rows = new List<string>();
        foreach (var blend in new[] { 0.1f, 0.3f, 0.6f, 1.0f })
        {
            rows.Add($"--- 姿勢の投影が全部かかる荷重 {blend} W ---");
            var settled = new List<string>();
            var (outcome, _) = ComponentStandTests.RunShift(ComponentStandTests.With(ComponentStandTests.Stack with { LegPostureBlendLoad = blend }), 8f, Program, (t, cpu) =>
            {
                if (t >= 7f && t % 0.5f < Dt && cpu.LocomotionLayer?.Components is { } c)
                {
                    settled.Add(Describe(cpu, c, t));
                }
            });
            rows.Add($"downAt={outcome.DownAt}");
            rows.AddRange(settled.Take(1));
        }

        foreach (var row in rows)
        {
            Console.WriteLine(row);
        }
    }

    private static string Describe(Fighter cpu, StandController c, float t)
    {
        var w = cpu.TotalMass * 9.81f;
        var sb = new StringBuilder(string.Create(CultureInfo.InvariantCulture, $"t={t:0.0} 総 {c.CommandedForce.Y / w:0.00}W"));
        for (var foot = 0; foot < 2; foot++)
        {
            var r = FootSole.Read(cpu, foot, Dt, BoxingGame.RingSurfaceHeight, w);
            var chain = cpu.GetLegChain(foot);
            var rel = Quaternion.Concatenate(cpu.World.GetState(chain.Shin).Orientation, Quaternion.Conjugate(cpu.World.GetState(chain.Thigh).Orientation));
            var knee = 2f * MathF.Acos(Math.Clamp(MathF.Abs(rel.W), 0f, 1f)) * Degrees;
            sb.Append(CultureInfo.InvariantCulture, $" | 足{foot} 指令 {c.FootForce[foot].Y / w:0.00}W 実際 {r.Force.Y / w:0.00}W 膝 {knee:0}°");
        }

        return sb.ToString();
    }

    /// <summary>前へ歩く指令（B5a）の時系列: 相・歩数・捕捉点の誤差・骨盤の前方の位置と速さ・荷重・傾き。</summary>
    [TestMethod]
    public void Probe_WalkTrace()
    {
        var tuning = ComponentStandTests.With(ComponentStandTests.Stack with { StepTriggerDeficit = 0.025f });
        using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        var cpu = game.Cpu;
        var forward = Vector3.Transform(Vector3.UnitZ, cpu.World.GetState(cpu.Parts.Pelvis).Orientation);
        forward.Y = 0f;
        forward = Vector3.Normalize(forward);
        var velocity = new Vector2(forward.X, forward.Z) * 0.35f;
        var start = Vector3.Zero;
        for (var i = 0; i < 240 * 9; i++)
        {
            var t = (i + 1) * Dt;
            cpu.LocomotionGoal = new LocomotionGoal(null, null, t is >= 3f and < 6f ? velocity : null);
            game.Step(default, Dt);
            if (i == 240 * 3)
            {
                start = cpu.PelvisPosition;
            }

            if (i >= 240 * 3 - 12 && i % 24 == 0 && cpu.LocomotionLayer?.Components is { } c)
            {
                var state = LocomotionState.Measure(cpu, BoxingGame.RingSurfaceHeight, LocomotionParameters.Default);
                var sum = Math.Max(1e-6f, state.FootLoad[0] + state.FootLoad[1]);
                var ahead = (Vector3 p) => Vector3.Dot(p - start, forward);
                Console.WriteLine(FormattableString.Invariant($"t={t - 3f:0.0} 相 {c.StepPhase} 歩 {c.Steps} 足{c.SwingFoot} 捕捉点の誤差 ({c.CaptureError.X:0.00},{c.CaptureError.Y:0.00}) 重心の前方 {ahead(new Vector3(state.Com.X, start.Y, state.Com.Z)):0.00} 速さ {Vector3.Dot(state.ComVelocity, forward):0.00} 足首0 {ahead(new Vector3(cpu.GetLegChain(0).Ankle.X, start.Y, cpu.GetLegChain(0).Ankle.Z)):0.00} 足首1 {ahead(new Vector3(cpu.GetLegChain(1).Ankle.X, start.Y, cpu.GetLegChain(1).Ankle.Z)):0.00} 荷重 {state.FootLoad[0] / sum:0.00}/{state.FootLoad[1] / sum:0.00} 傾き {ComponentStandTests.PelvisTiltDegrees(cpu):0.0}° {cpu.State}"));
            }

            if (cpu.State != FighterState.Standing)
            {
                break;
            }
        }
    }

    /// <summary>釣り合いの舞台（動画の場）で、押さずに立たせたときの様子（試験の場との違いを見る）。</summary>
    [TestMethod]
    public void Probe_StageStand()
    {
        foreach (var (label, ring) in new (string, RingLayout?)[] { ("既定のリング", null), ("釣り合いの舞台", RingLayout.BalanceStage) })
        {
            var corners = new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard());
            if (ring is { } r)
            {
                corners = corners with { Ring = r };
            }

            using var game = new BoxingGame(ComponentStandTests.With(ComponentStandTests.Stack with { StepTriggerDeficit = 0.025f }), 1, corners);
            for (var i = 0; i < 240 * 8; i++)
            {
                if (i == 240 * 3)
                {
                    game.World.ApplyLinearImpulse(game.Cpu.Parts.Chest, Vector3.UnitZ * 1.2f * game.World.GetMass(game.Cpu.Parts.Chest));
                }

                game.Step(default, Dt);
                if (i % 120 == 0 && i >= 240 * 3 && game.Cpu.LocomotionLayer?.Components is { } c)
                {
                    var forward = Vector3.Transform(Vector3.UnitZ, game.Cpu.World.GetState(game.Cpu.Parts.Pelvis).Orientation);
                    Console.WriteLine(FormattableString.Invariant($"{label} t={i * Dt:0.0} 状態 {game.Cpu.State} 接地 {c.Grounded} 骨盤の高さ {game.Cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:0.000} 前向き ({forward.X:0.00},{forward.Z:0.00}) 骨盤の位置 {game.Cpu.PelvisPosition} 傾き {ComponentStandTests.PelvisTiltDegrees(game.Cpu):0.0}°"));
                }
            }
        }
    }

    /// <summary>体重の置き場（0.1）を片足へ寄せたときの荷重の割合（旧い層との比べ）。</summary>
    [TestMethod]
    public void Probe_WeightShift()
    {
        static float? Program(float t) => t < 3f ? null : 0.5f - (0.4f * ComponentStandTests.Smooth((t - 3f) / 0.5f));
        foreach (var (label, tuning) in new (string, FighterTuning)[]
        {
            ("旧い層", FighterTuning.LocomotionStand),
            ("部品", ComponentStandTests.With(ComponentStandTests.Stack)),
        })
        {
            var commanded = new List<float>();
            var (outcome, shares) = ComponentStandTests.RunShift(tuning, 9f, Program, (t, cpu) =>
            {
                if (t > 6f && cpu.LocomotionLayer?.Components is { } c && c.Grounded >= 3)
                {
                    commanded.Add(c.Share[0]);
                }
            });
            double Mean(float from, float to) => shares.Where(x => x.Time >= from && x.Time < to).Select(x => (double)x.Share).DefaultIfEmpty(double.NaN).Average();
            Console.WriteLine($"{label} 置き場 0.1: downAt={outcome.DownAt} 荷重の割合(足 0) 3 秒前 {Mean(2f, 3f):0.00} 5〜6 秒 {Mean(5f, 6f):0.00} 8〜9 秒 {Mean(8f, 9f):0.00}（指令 {(commanded.Count > 0 ? commanded.Average() : double.NaN):0.00}） 高さ {outcome.EndHeight:0.000} 配りと床の差 {outcome.DiffMean:0.000}");
        }
    }
}
