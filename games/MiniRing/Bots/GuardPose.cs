using System.Numerics;
using MiniRing.Motion;

namespace MiniRing.Bots;

/// <summary>
/// 構えの絶対の目標（Studio の構え編集で作った 6 自由度: 握りの手の位置と刃の向き・回り）。<see cref="GuardStance.Pose"/> として基の構えから寄せる。
/// 姿勢を書き込むのでなく、<c>FighterCommand</c> の手の目標と刃の向きの既定値（体はバネで追う）。種類の分岐は無く、寄せる重みは <see cref="GuardStance"/> が決める。
/// </summary>
/// <param name="X">握りの手の左右 [腕の長さ]（体フレーム、+X が左）。</param>
/// <param name="Y">握りの手の上下 [腕の長さ]。</param>
/// <param name="Z">握りの手の前後 [腕の長さ]。</param>
/// <param name="Azimuth">刃の方位角 [rad]（0 = 前、正 = 左）。</param>
/// <param name="Elevation">刃の仰角 [rad]（正 = 上）。</param>
/// <param name="Roll">刃の軸まわりの回り [rad]（基準は刃が真下側）。</param>
/// <param name="RollWeight">回りを目標へ寄せる重み（0..1）。残りは基の構えの刃筋のまま（手首・肘・肩が無理のない角度を優先、Studio の <c>RollWeight</c> と同じ意味）。</param>
public sealed record GuardPose(float X, float Y, float Z, float Azimuth, float Elevation, float Roll, float RollWeight = 0.15f)
{
    /// <summary>基の構え <paramref name="guard"/> から重み <paramref name="weight"/> でこの構えへ寄せた枠（握りの手・刃・刃筋。後ろの手は刃の逆向きへ手の間隔 <paramref name="spacing"/>）。</summary>
    public MotionFrame Blend(in MotionFrame guard, float weight, float spacing)
    {
        if (weight <= 0f)
        {
            return guard;
        }

        var right = Vector3.Lerp(guard.Right, new Vector3(X, Y, Z), weight);
        var blade = Vector3.Normalize(SwordForms.Slerp(guard.Blade, SwordForms.Direction(Azimuth, Elevation), weight));
        var wanted = SwordForms.EdgeFor(SwordForms.Direction(Azimuth, Elevation), Roll);
        var kept = SwordMotion.Perpendicular(guard.Edge, blade);
        var mixed = (kept * (1f - RollWeight)) + (SwordMotion.Perpendicular(wanted, blade) * RollWeight);
        var edge = SwordMotion.Perpendicular(Vector3.Lerp(kept, mixed, weight), blade);
        var left = guard.LeftFacing == default && spacing != 0f ? right - (blade * spacing) : guard.Left + (right - guard.Right);
        return guard with { Right = right, Left = left, Blade = blade, Edge = edge };
    }

    /// <summary>範囲の検査。</summary>
    public GuardPose Validated()
    {
        if (!float.IsFinite(X + Y + Z + Azimuth + Elevation + Roll + RollWeight) || MathF.Abs(X) > 2f || MathF.Abs(Y) > 2f || MathF.Abs(Z) > 2f
            || RollWeight is < 0f or > 1f)
        {
            throw new ArgumentOutOfRangeException(nameof(X), "GuardPose の値が範囲の外です（手は ±2 腕の長さ、RollWeight は 0〜1）。");
        }

        return this;
    }
}
