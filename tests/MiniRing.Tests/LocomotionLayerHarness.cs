using MiniRing.Body;
using System.Numerics;
using MiniRing.Diagnostics;
using MiniRing.Locomotion;

namespace MiniRing.Tests;

/// <summary>重心と足裏の層（P3a）を立たせて測る共通の道具（通常のテストと <see cref="LocomotionLayerProbe"/> が使う。テストのクラスではない）。</summary>
internal static class LocomotionLayerHarness
{
    private const float Dt = 1f / 240f;

    internal readonly record struct Outcome(float DownAt, float EndHeight, float GroundShare, float GhostShare, float MaxGap, float PushEnd, float DiffMean, float DiffBias, Vector3 BiasVector = default);

    /// <summary>層の設定で立たせ、(秒) 走らせる。<paramref name="pushAt"/> 秒に胸へ <paramref name="push"/> [m/s]（水平）を与える。</summary>
    internal static Outcome RunStand(FighterTuning tuning, float seconds, Vector3 push = default, float pushAt = 3f, Func<float, float?>? shift = null, Action<float, Fighter, BalanceFrame?>? observe = null, Vector2? bodyPush = null, Func<float, float?>? yaw = null, bool pushByTotalMass = false)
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
            if (shift is not null || yaw is not null)
            {
                cpu.LocomotionGoal = new LocomotionGoal(shift?.Invoke(t), yaw?.Invoke(t));
            }

            if (i == (int)(pushAt / Dt))
            {
                var pushNow = push;
                if (bodyPush is { } body)
                {
                    // 体の前後左右（骨盤の前 = ローカル +Z、左 = 上 × 前）で押す: 青はコーナーから斜めに向いているので、ワールドの軸と 45° ずれる。
                    var forward = Vector3.Transform(Vector3.UnitZ, game.World.GetState(cpu.Parts.Pelvis).Orientation);
                    forward.Y = 0f;
                    forward = Vector3.Normalize(forward);
                    pushNow = (forward * body.X) + (Vector3.Cross(Vector3.UnitY, forward) * body.Y);
                }

                if (pushNow != Vector3.Zero)
                {
                    // 既定は胸の質量 × 速さ（P3a からの記録と同じ。体の重心では約 1/5 の速さ）。pushByTotalMass は総質量 × 速さ（重心の速さがそのまま変わる。動画 standpair の押しと同じ）。
                    var mass = pushByTotalMass ? cpu.TotalMass : game.World.GetMass(cpu.Parts.Chest);
                    game.World.ApplyLinearImpulse(cpu.Parts.Chest, pushNow * mass);
                }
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
