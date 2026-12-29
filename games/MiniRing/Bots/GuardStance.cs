using System.Numerics;
using MiniRing.Motion;

namespace MiniRing.Bots;

/// <summary>
/// 守りの構え（技を出していない間の目標: <see cref="MotionFrame"/>）を、相手との距離に応じて連続に寄せる値（CLAUDE.md §1.2・§1.3、docs/WEAPON_DEFENSE.md「構え」）。
/// 構えは姿勢の書き込みではなく、握りの手・剣先の向き・頭・胴のひねりという <c>FighterCommand</c> の目標の既定値で、体はバネで追う。
/// 防御力は倍率ではなく幾何から出る: 手の位置と剣先の向きが変われば、相手の振りの通り道を遮る面積・位置と、次の動き出しまでの手の移動距離が変わる。
/// 全部 0 なら基の構えのまま（既定）。種類による分岐は無く、重み <see cref="Weight(float)"/> が距離だけから連続に決まる。
/// 単位: 腕の長さ（手の位置）・rad。基の構えの枠で、X は右・Y は上・Z は前。
/// </summary>
/// <param name="Raise">握りの手を上げる量 [腕の長さ]（負で下げる）。</param>
/// <param name="Forward">握りの手を前へ出す量 [腕の長さ]。</param>
/// <param name="Inward">握りの手を体の中心線へ寄せる量 [腕の長さ]（右手なら左へ）。</param>
/// <param name="Tilt">剣先を上げる回り [rad]（体の左右軸まわり。正で剣先が上がる）。</param>
/// <param name="Yaw">剣先を横へ振る回り [rad]（体の上下軸まわり。負で剣先が左へ = 体を横切る。額の上で刃を斜め横に構える受け、ユーザーの指定 2026-12-20）。</param>
/// <param name="Sink">頭（腰）を沈める量 [腕の長さ]（重心を低くする）。</param>
/// <param name="Turn">胴を回す量 [rad]（半身の度合い）。</param>
/// <param name="Pose">構えの絶対の目標（Studio の構え編集で作った値）。あれば重みの分だけ基の構えからここへ寄せる（その後に上の差分を重ねる）。null なら使わない。</param>
/// <param name="Near">この距離 [m] 以内で全開（相手が踏み込める間合い）。</param>
/// <param name="HeightFrom">相手の武器が自分の胸より上へ上がっている高さ [腕の長さ]（柄・切っ先の高い方）がこの値から効き始める（0 なら高さを見ない）。</param>
/// <param name="HeightTo">この高さで全開（<see cref="HeightFrom"/> から滑らかに。相手の刃が頭の上へ構えられているほど重い）。</param>
/// <param name="Far">この距離 [m] より遠くでは基の構え。<see cref="Near"/> から <see cref="Far"/> の間は滑らかに（smoothstep）。<see cref="Far"/> が 0 なら距離によらず全開。</param>
public sealed record GuardStance(float Raise = 0f, float Forward = 0f, float Inward = 0f, float Tilt = 0f, float Sink = 0f, float Turn = 0f, float Near = 0f, float Far = 0f, float HeightFrom = 0f, float HeightTo = 0f, float Yaw = 0f, GuardPose? Pose = null)
{
    /// <summary>
    /// 二刀流の左手の武器の構え（<see cref="Pose"/> と同じ 6 自由度を、左手の握り・刃について）。左手に武器を持つ構えの上でだけ効く。null なら基の構えの左手のまま。
    /// </summary>
    public GuardPose? Left { get; init; }

    /// <summary>距離 <paramref name="distance"/> [m] での重み（0〜1）。</summary>
    public float Weight(float distance)
    {
        if (Far <= 0f)
        {
            return 1f;
        }

        var x = Math.Clamp((Far - distance) / MathF.Max(1e-3f, Far - Near), 0f, 1f);
        return x * x * (3f - (2f * x));
    }

    /// <summary>距離 <paramref name="distance"/> [m] と、相手の武器の高さ <paramref name="height"/>（自分の胸より上 [腕の長さ]）での重み。高さを見ない（<see cref="HeightTo"/> が 0）なら距離だけ。</summary>
    public float Weight(float distance, float height)
    {
        var w = Weight(distance);
        if (HeightTo <= HeightFrom)
        {
            return w;
        }

        var x = Math.Clamp((height - HeightFrom) / (HeightTo - HeightFrom), 0f, 1f);
        return w * x * x * (3f - (2f * x));
    }

    /// <summary>
    /// 基の構え <paramref name="guard"/> に重み <paramref name="weight"/> で寄せた構え。握りの手とともに両手持ちなら後ろの手も動かし（手の間隔は保つ）、
    /// 片手の武器なら前の手（盾・グローブ）は手の動きと同じだけずらす。
    /// </summary>
    public MotionFrame Apply(in MotionFrame guard, float weight, float spacing)
    {
        if (weight <= 0f)
        {
            return guard;
        }

        var g = Pose is { } target ? target.Blend(guard, weight, spacing) : guard;
        var blade = Vector3.Normalize(Vector3.Transform(Vector3.Transform(g.Blade, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -Tilt * weight)), Quaternion.CreateFromAxisAngle(Vector3.UnitY, Yaw * weight)));
        var right = g.Right + (new Vector3(-Inward, Raise, Forward) * weight);
        var left = g.LeftFacing == default && spacing != 0f
            ? right - (blade * spacing)
            : g.Left + (right - g.Right);
        var edge = SwordMotion.Perpendicular(g.Edge, blade);
        if (g.LeftEdge != default)
        {
            // 2 本目の武器は握りの手の動きに付いて行かず、自分の目標を持つ。
            var second = Left is { } own
                ? own.Blend(new MotionFrame(guard.Left, guard.Left, guard.LeftFacing, guard.LeftEdge, default, 0f, default), weight, 0f)
                : new MotionFrame(guard.Left, guard.Left, guard.LeftFacing, guard.LeftEdge, default, 0f, default);
            left = second.Right;
            g = g with { LeftFacing = second.Blade, LeftEdge = second.Edge };
        }

        return g with
        {
            Right = right,
            Left = left,
            Blade = blade,
            Edge = edge,
            Head = g.Head + new Vector3(0f, -Sink * weight, 0f),
            Twist = g.Twist + (Turn * weight),
        };
    }

    /// <summary>範囲の検査（外なら <see cref="ArgumentOutOfRangeException"/>）。</summary>
    /// <remarks>範囲は、試した値（±0.15 腕の長さ・±0.7 rad・0.08 沈み・0.4 rad の半身）を含む余裕。</remarks>
    public GuardStance Validated()
    {
        Check(Raise, -0.6f, 0.6f, nameof(Raise));
        Check(Forward, -0.6f, 0.6f, nameof(Forward));
        Check(Inward, -0.6f, 0.6f, nameof(Inward));
        Check(Tilt, -1.5f, 1.5f, nameof(Tilt));
        Check(Yaw, -2.0f, 2.0f, nameof(Yaw));
        Check(Sink, 0f, 0.6f, nameof(Sink));
        Check(Turn, -1.0f, 1.0f, nameof(Turn));
        Pose?.Validated();
        Left?.Validated();
        Check(Near, 0f, 5f, nameof(Near));
        Check(Far, 0f, 8f, nameof(Far));
        Check(HeightFrom, -2f, 3f, nameof(HeightFrom));
        Check(HeightTo, -2f, 3f, nameof(HeightTo));
        if (Far > 0f && Near > Far)
        {
            throw new ArgumentOutOfRangeException(nameof(Near), Near, "GuardStance.Near は Far 以下（滑らかに寄せる区間が要る）。");
        }

        return this;
    }

    private static void Check(float v, float lo, float hi, string name)
    {
        if (!float.IsFinite(v) || v < lo || v > hi)
        {
            throw new ArgumentOutOfRangeException(name, v, $"GuardStance.{name} は {lo}〜{hi}。");
        }
    }
}
