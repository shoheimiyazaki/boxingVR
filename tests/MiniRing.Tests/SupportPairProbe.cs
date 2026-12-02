using System.Globalization;
using System.Numerics;

namespace MiniRing.Tests;

/// <summary>
/// 支えの対（docs/plans/SUPPORT_PAIR_PLAN.md）の調べ: 立たせて時系列を出す。環境変数 PAIR_SECONDS・PAIR_ATTHZ（姿勢の Hz）・PAIR_SERVOHZ（脚の内蔵サーボ）・
/// PAIR_SILENCE（1 = 脚の内蔵サーボを切る）・PAIR_PUSH（x,z m/s を 3 秒に胸へ）・PAIR_SHIFT（体重の置き場 0..1 を 2 秒から）・PAIR_EVERY（出力の間隔の歩）。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class SupportPairProbe
{
    public TestContext TestContext { get; set; } = null!;

    private static float Env(string name, float fallback) =>
        float.TryParse(Environment.GetEnvironmentVariable(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    [TestMethod]
    public void Stand_Timeline()
    {
        var baseTuning = FighterTuning.SupportPairStand;
        var layer = baseTuning.Locomotion! with
        {
            AttitudeHz = Env("PAIR_ATTHZ", baseTuning.Locomotion!.AttitudeHz),
            SilenceLegServos = Env("PAIR_SILENCE", 0f) > 0.5f,
        };
        var tuning = baseTuning with { Locomotion = layer, LegServoHz = Env("PAIR_SERVOHZ", baseTuning.LegServoHz) };
        var pushText = Environment.GetEnvironmentVariable("PAIR_PUSH");
        var push = Vector3.Zero;
        if (pushText is { } t0 && t0.Split(',') is [var px, var pz])
        {
            push = new Vector3(float.Parse(px, CultureInfo.InvariantCulture), 0f, float.Parse(pz, CultureInfo.InvariantCulture));
        }

        var shift = Env("PAIR_SHIFT", float.NaN);
        var every = (int)Env("PAIR_EVERY", 24f);
        var step = 0;
        var outcome = LocomotionLayerHarness.RunStand(tuning, Env("PAIR_SECONDS", 6f), push, shift: float.IsNaN(shift) ? null : t => t > 2f ? shift : null, observe: (t, f, frame) =>
        {
            if (step++ % every != 0 || f.LocomotionLayer is not { } l)
            {
                return;
            }

            var pelvis = f.World.GetState(f.Parts.Pelvis);
            var up = Vector3.Transform(Vector3.UnitY, pelvis.Orientation);
            var tilt = MathF.Acos(Math.Clamp(up.Y, -1f, 1f)) * 180f / MathF.PI;
            var w = f.TotalMass * 9.81f;
            var foot = frame is { } fr ? string.Join("/", fr.FootForce.Select(v => (v.Y / w).ToString("F2", CultureInfo.InvariantCulture))) : "-";
            TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"t={t:F2} h={pelvis.Position.Y - BoxingGame.RingSurfaceHeight:F3} tilt={tilt:F1} pts={l.Grounded} carried={l.PairCarried / w:F2} sat={l.SaturatedJoints} dist={l.DistributedTotal.Y / w:F2} feet={foot} cap={l.CaptureError.Length() * 100f:F1}cm state={f.State} F={l.Demand.Force / w} M={l.Demand.Torque} w={pelvis.AngularVelocity} q={pelvis.Orientation}"));
        });
        TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"down={outcome.DownAt:F2} end={outcome.EndHeight:F3} ground={outcome.GroundShare:F2} ghost={outcome.GhostShare:F3} gap={outcome.MaxGap * 100f:F1}cm diff={outcome.DiffMean:F3} bias={outcome.DiffBias:F3}"));
    }
}
