using System.Numerics;
using Aigis.Physics;

namespace MiniRing.Locomotion;

/// <summary>
/// 脚の部品（<see cref="StanceLeg"/> 立脚・<see cref="SwingLeg"/> 遊脚）が共有する静力学と姿勢の PD。読み書きしない（トルクを返すだけ）。決定的。
/// </summary>
internal static class LegStatics
{
    /// <summary>
    /// 股・膝のトルク（子へ +、親へ −）: 腿・すね・足の重さと、足の点 <paramref name="point"/> に掛かる力 <paramref name="force"/>（立脚では床が足へかける力、遊脚では足首を目標へ加速する仮想の力）を、
    /// つり合わせる（静力学。各関節の子から先の部位だけを数える。足首・つま先のトルクは脚の内部の力で、ここに現れない）。
    /// </summary>
    internal static LegTorques Torques(PhysicsWorld world, in LegChainInfo c, Vector3 force, Vector3 point)
    {
        var down = new Vector3(0f, -MathF.Abs(world.Gravity.Y), 0f);

        Vector3 About(Vector3 center, ReadOnlySpan<int> subtree)
        {
            var sum = Vector3.Cross(point - center, force);
            foreach (var body in subtree)
            {
                sum += Vector3.Cross(world.GetState(body).Position - center, down * world.GetMass(body));
            }

            return -sum;
        }

        // 基節の蝶番（骨盤 → 基節）: 蝶番から先（基節・腿・すね・足）の重さと床の力のモーメントを、蝶番の軸の向きだけ受ける
        // （軸の向き以外のモーメントは蝶番の拘束が受ける。股・膝のトルクは脚の内部の力で、蝶番から先の合計には現れない）。
        var coxa = c.Root >= 0 ? Vector3.Dot(About(c.CoxaPivot, [c.Pelvis, c.Thigh, c.Shin, c.Heel, c.Toe]), c.CoxaAxis) * c.CoxaAxis : Vector3.Zero;
        return new LegTorques(About(c.Hip, [c.Thigh, c.Shin, c.Heel, c.Toe]), About(c.Knee, [c.Shin, c.Heel, c.Toe]), coxa);
    }

    /// <summary>親から見た子の向き（子 = 親 × 結果）。</summary>
    internal static Quaternion Relative(Quaternion parent, Quaternion child) => Quaternion.Concatenate(child, Quaternion.Conjugate(parent));

    /// <summary>子の向きを、親の向き × 基準の相対の向きへ戻す PD（トルク = 慣性 × (ωn² 誤差 − 2ζωn 相対の角速度)）。</summary>
    internal static Vector3 PostureTorque(PhysicsWorld world, int parent, int child, Quaternion reference, float wn, float damping)
    {
        var a = world.GetState(parent);
        var b = world.GetState(child);
        var target = Quaternion.Concatenate(reference, a.Orientation);
        var error = JointMath.RotationVector(Quaternion.Concatenate(Quaternion.Conjugate(b.Orientation), target));
        var inertia = JointMath.Harmonic(JointMath.MinInertia(world, parent), JointMath.MinInertia(world, child));
        return inertia * ((wn * wn * error) - (damping * (b.AngularVelocity - a.AngularVelocity)));
    }
}
