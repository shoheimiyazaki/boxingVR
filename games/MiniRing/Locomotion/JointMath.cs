using System.Numerics;
using Aigis.Physics;

namespace MiniRing.Locomotion;

/// <summary>関節を動かす部品（足の作用・脚）が共有する小さな式。純粋な関数。</summary>
internal static class JointMath
{
    /// <summary>回転を軸 × 角度（最短）で。</summary>
    internal static Vector3 RotationVector(Quaternion q)
    {
        if (q.W < 0f)
        {
            q = new Quaternion(-q.X, -q.Y, -q.Z, -q.W);
        }

        var v = new Vector3(q.X, q.Y, q.Z);
        var length = v.Length();
        return length < 1e-6f ? 2f * v : v * (2f * MathF.Atan2(length, q.W) / length);
    }

    /// <summary>暗黙の PD（ソルバーの柔らかい拘束と同じ式: 高い剛さでも発散しない）: 次の歩の角速度 ω' = (ω + dt K e / I) / (1 + dt D / I + dt² K / I)、D = 2 ζ √(K I)、トルク = I (ω' − ω) / dt。</summary>
    internal static float ImplicitTorque(float error, float spin, float inertia, float stiffness, float dt, float dampingRatio = 1f)
    {
        var damping = 2f * dampingRatio * MathF.Sqrt(stiffness * inertia);
        var denominator = 1f + (dt * damping / inertia) + (dt * dt * stiffness / inertia);
        var next = (spin + (dt * stiffness / inertia * error)) / denominator;
        return inertia * (next - spin) / dt;
    }

    /// <summary>剛体の局所の慣性の主値のうち最も小さいもの（軽い軸で明示積分が発散しないための尺度）。運動学の体（動かない台）は無限大（調和平均で子の慣性になる）。</summary>
    internal static float MinInertia(PhysicsWorld world, int body)
    {
        if (world.IsKinematic(body))
        {
            return float.PositiveInfinity;
        }

        var d = world.GetLocalInertiaDiagonal(body);
        return MathF.Min(d.X, MathF.Min(d.Y, d.Z));
    }

    /// <summary>2 つの慣性の調和平均（親子の関節の換算慣性）。</summary>
    internal static float Harmonic(float a, float b)
    {
        if (float.IsPositiveInfinity(a))
        {
            return b;
        }

        return float.IsPositiveInfinity(b) ? a : (a * b) / MathF.Max(1e-9f, a + b);
    }
}
