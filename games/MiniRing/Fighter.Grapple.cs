using System.Numerics;
using System.Runtime.CompilerServices;

namespace MiniRing;

/// <summary>組み技のための、体の見える点（肘・手首・重心の速さ）。docs/GRAPPLING.md。</summary>
public sealed partial class Fighter
{
    /// <summary>
    /// 手首（前腕の拳の側の端、ワールド）: 拳（グローブ）の中心から肘へ <see cref="WristShare"/> だけ寄った点。
    /// 掴むなら、ここ（拳の手前の細い所）が手で握れる所。
    /// </summary>
    public Vector3 WristPosition(Hand hand) => Vector3.Lerp(_arms[(int)hand].GlovePosition(_world), ElbowPosition(hand), WristShare); // 前腕の先（拳の点 GloveCenter はグローブでは手首の前）

    /// <summary>手首の点の、拳の中心から肘までの割合（前腕の長さに対する、拳の半分 ＋ 手首の幅のおよその比）。</summary>
    public const float WristShare = 0.3f;

    /// <summary>脚（腿・すね・足・つま先）の質量の合計 [kg]。</summary>
    public float LegMass => SupportedLegMass;

    /// <summary>切り離された（切り落とされた・折れて離れた）部位か。</summary>
    internal bool IsDetachedPart(int id) => _detached.Contains(id);

    /// <summary>今の体の重心の速度（削られて軽くなった分・切り落とされた部位を除く）。</summary>
    public Vector3 CenterOfMassVelocity => CenterOfMassMotion(position: false, velocity: true).Velocity;

    /// <summary>同じ姿勢から重心と速度を読む。切り離された部位はどちらにも含めない。</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal (Vector3 Position, Vector3 Velocity) CenterOfMassMotion(bool position = true, bool velocity = true)
    {
        var positionSum = Vector3.Zero;
        var velocitySum = Vector3.Zero;
        var mass = 0f;
        foreach (var id in _all)
        {
            if (_detached.Contains(id))
            {
                continue;
            }

            var m = _world.GetMass(id);
            var state = _world.GetState(id);
            if (position)
            {
                positionSum += state.Position * m;
            }

            if (velocity)
            {
                velocitySum += state.LinearVelocity * m;
            }

            mass += m;
        }

        var divisor = MathF.Max(1e-6f, mass);
        return (position ? positionSum / divisor : default, velocity ? velocitySum / divisor : default);
    }

    /// <summary>この歩で、掴んだ手と相手をつなぐ拘束が伝えた力 [N]（掴んでいなければ 0）。引き・押しの物差し。</summary>
    public float GripForce(Hand hand)
    {
        var arm = _arms[(int)hand];
        return arm.GrabConstraint is { } id && _world.HasConstraint(id) ? _world.GetConstraintImpulseMagnitude(id) / MathF.Max(1e-6f, _lastDt) : 0f;
    }
}
