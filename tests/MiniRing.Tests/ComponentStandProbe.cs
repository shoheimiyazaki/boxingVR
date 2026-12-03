using System.Numerics;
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
            ("部品", ComponentStandTests.With(ComponentStandTests.Stack)),
            ("部品 ピッチ 3 Hz", ComponentStandTests.With(ComponentStandTests.Stack with { TrunkPitchHz = 3f })),
            ("部品 ピッチ 3 Hz 踏み出し", ComponentStandTests.With(ComponentStandTests.Stack with { TrunkPitchHz = 3f, StepTriggerDeficit = 0.025f })),
        })
        {
            foreach (var (name, direction) in new (string, Vector3)[] { ("前", Vector3.UnitZ), ("後", -Vector3.UnitZ), ("横", Vector3.UnitX) })
            {
                foreach (var speed in new[] { 0.12f, 0.25f, 0.4f })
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

    /// <summary>踏み出しの時系列（前へ 0.4 m/s の押し）: 相・捕捉点・足首・荷重・骨盤の傾き。</summary>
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

    /// <summary>体重の置き場（0.1）を片足へ寄せたときの荷重の割合（旧い層との比べ）。</summary>
    [TestMethod]
    public void Probe_WeightShift()
    {
        static float? Program(float t) => t < 3f ? null : 0.5f - (0.4f * ComponentStandTests.Smooth((t - 3f) / 0.5f));
        foreach (var (label, tuning) in new (string, FighterTuning)[] { ("旧い層", FighterTuning.LocomotionStand), ("部品", ComponentStandTests.With(ComponentStandTests.Stack)) })
        {
            var (outcome, shares) = ComponentStandTests.RunShift(tuning, 9f, Program);
            double Mean(float from, float to) => shares.Where(x => x.Time >= from && x.Time < to).Select(x => (double)x.Share).DefaultIfEmpty(double.NaN).Average();
            Console.WriteLine($"{label} 置き場 0.1: downAt={outcome.DownAt} 荷重の割合(足 0) 3 秒前 {Mean(2f, 3f):0.00} 5〜6 秒 {Mean(5f, 6f):0.00} 8〜9 秒 {Mean(8f, 9f):0.00} 高さ {outcome.EndHeight:0.000} 配りと床の差 {outcome.DiffMean:0.000}");
        }
    }
}
