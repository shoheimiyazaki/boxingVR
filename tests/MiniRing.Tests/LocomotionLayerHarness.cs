using System.Numerics;
using Aigis.Physics;
using MiniRing.Diagnostics;
using MiniRing.Locomotion;

namespace MiniRing.Tests;

/// <summary>重心と足裏の層（P3a）を立たせて測る共通の道具（通常のテストと <see cref="LocomotionLayerProbe"/> が使う。テストのクラスではない）。</summary>
internal static class LocomotionLayerHarness
{
    private const float Dt = 1f / 240f;

    internal readonly record struct Outcome(float DownAt, float EndHeight, float GroundShare, float GhostShare, float MaxGap, float PushEnd, float DiffMean, float DiffBias, Vector3 BiasVector = default);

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
        return new Outcome(downAt, cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight, (float)(ground / m), (float)(ghost / m), maxGap, pushEnd, (float)(diff / m), (bias / m).Length(), bias / m);
    }
}
