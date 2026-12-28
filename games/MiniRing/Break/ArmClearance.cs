using System.Numerics;

namespace MiniRing.Break;

/// <summary>腕の骨組み（ワールド）: 肩・拳の目標・上腕と前腕の長さと太さ。<paramref name="Follows"/> はもう一方の手の目標に付いていく手（柄に添えた手）。</summary>
internal readonly record struct ArmView(Vector3 Shoulder, Vector3 Goal, float Upper, float Lower, float UpperRadius, float LowerRadius, bool Follows);

/// <summary>腕が避ける体の部位の形: 部位の箱に内接する楕円柱（軸は局所 Y）か、楕円体（<paramref name="Round"/>）。</summary>
internal readonly record struct BodySolid(Vector3 Center, Quaternion Orientation, Vector3 Half, bool Round)
{
    /// <summary>点 <paramref name="point"/> の表面からの距離（中は負）と、外へ向く向き（ワールド）。</summary>
    public (float Distance, Vector3 Outward) At(Vector3 point)
    {
        var q = Vector3.Transform(point - Center, Quaternion.Conjugate(Orientation));
        var flat = Round ? q : q with { Y = 0f };
        var scaled = flat / Half;
        var k = scaled.Length();
        if (k < 1e-4f)
        {
            return (-MathF.Min(Half.X, Half.Z), Vector3.Transform(Vector3.UnitZ, Orientation));
        }

        var radial = flat.Length() * (1f - (1f / k)); // 中心から見た向きでの、表面までの距離
        var normal = Vector3.Normalize(scaled / Half);
        if (!Round)
        {
            var above = MathF.Abs(q.Y) - Half.Y;
            if (above > 0f)
            {
                var side = MathF.Max(radial, 0f);
                var cap = (normal * side) + (Vector3.UnitY * (MathF.Sign(q.Y) * above));
                return (cap.Length(), Vector3.Transform(Vector3.Normalize(cap), Orientation));
            }
        }

        return (radial, Vector3.Transform(normal, Orientation));
    }
}

/// <summary>
/// 動作（エモート）の腕が自分の体を通らない通り道。物理は自分の部位どうしを当てないので、目標の側が体を避ける: 動作の手の目標から腕の形を解き（体と同じ 2 ボーンの IK）、
/// 上腕・前腕・拳が胴・頭・腿・反対の腕に入る深さをいちばん小さくする肘の向き（<see cref="HandCommand.Swivel"/>）を選び、肘だけでは避けきれない分だけ手の目標を外へ押す。
/// 姿勢は書かない（出すのは目標だけ。体はバネで追う: CLAUDE.md §1.1・§1.2）。動作・武器・体格で分けず、どれも同じ式。
/// </summary>
public sealed class ArmClearance
{
    /// <summary>体の表面と腕の表面の間に空ける距離 [m]（服の厚みと、腕が目標を追う揺れの分）。</summary>
    private const float Margin = 0.02f;

    /// <summary>肘の向きの候補の刻みと範囲 [rad]（内へは脇を締めて胴の前まで、外・上へは肩の外転で腕を水平より上まで張れる）。</summary>
    private const float SwivelStep = MathF.PI / 18f;
    private const int InwardSteps = 6;
    private const int OutwardSteps = 13;

    /// <summary>肘を楽な向き（脇の下・やや外）から離す負担と、前の歩の向きから離す負担（入る深さ [m] の 2 乗の和と比べる重み [m²]）。</summary>
    private const float ComfortCost = 0.0006f;
    private const float ChangeCost = 0.0004f;

    /// <summary>肘の向き・手のずれが、解いた値を追う時定数 [s]（1 歩ごとの解の飛びで腕が跳ねない）。</summary>
    private const float SettleSeconds = 0.12f;

    /// <summary>手の目標を押す繰り返しの回数。</summary>
    private const int Pushes = 8;

    private readonly float[] _swivel = new float[2];
    private readonly Vector3[] _push = new Vector3[2];

    /// <summary>指令 <paramref name="command"/> の手の目標と肘の向きを、体を避けるものに直して返す。</summary>
    internal FighterCommand Clear(Fighter fighter, in FighterCommand command, float dt)
    {
        var solids = fighter.TrunkSolids().ToArray();
        var blend = 1f - MathF.Exp(-dt / SettleSeconds);
        var result = command;
        var frame = fighter.Frame;
        // 柄に添えた手は利き手の目標に付いていくので、その腕が押された分も利き手の目標へ足す（両手は 1 本の武器で繋がっている）。
        var shared = Vector3.Zero;
        var follower = -1;
        for (var i = 0; i < 2; i++)
        {
            if (Solve(fighter, command, (Hand)i, solids) is not { } solved)
            {
                continue;
            }

            _swivel[i] += (solved.Swivel - _swivel[i]) * blend;
            _push[i] = Vector3.Lerp(_push[i], frame.InverseRotate(solved.Push), blend);
            if (solved.Follows)
            {
                (shared, follower) = (_push[i], i);
            }
        }

        for (var i = 0; i < 2; i++)
        {
            var hand = command.For((Hand)i);
            var push = i == follower ? Vector3.Zero : _push[i] + (follower >= 0 ? shared : Vector3.Zero);
            var cleared = hand with { TargetLocal = hand.TargetLocal + push, Swivel = _swivel[i] };
            result = i == (int)Hand.Left ? result with { Left = cleared } : result with { Right = cleared };
        }

        return result;
    }

    private (float Swivel, Vector3 Push, bool Follows)? Solve(Fighter fighter, in FighterCommand command, Hand hand, BodySolid[] solids)
    {
        if (fighter.ArmFor(hand, command) is not { } arm)
        {
            return null;
        }

        var other = fighter.ArmNow(hand == Hand.Left ? Hand.Right : Hand.Left);
        var side = hand.LocalSide();
        var frame = fighter.Frame;
        // 肘の楽な向き: Fighter の腕の IK の Tuck 0 と同じ（下・外・やや後ろ）。
        var pole = arm.Shoulder + (-Vector3.UnitY + (frame.Rotate(Vector3.UnitX * side) * 0.6f) - (frame.Forward * 0.3f));
        var reach = (arm.Upper + arm.Lower) * 0.98f;
        // 柄に添えた手が届かない所へ利き手が行くと、腕が胸の前を張って横切る。届く所までしか行かせない（足りない分は利き手の目標へ返る）。
        var goal = arm.Follows ? ArmIk.ClampReach(arm.Shoulder, arm.Goal, reach * 0.95f) : arm.Goal;
        var swivel = 0f;
        for (var n = 0; n < Pushes; n++)
        {
            var best = float.MaxValue;
            (float Depth, Vector3 Outward, float Along) worst = default;
            for (var c = -InwardSteps; c <= OutwardSteps; c++)
            {
                var angle = c * SwivelStep;
                var (elbow, wrist) = ArmIk.SolveTwoBone(arm.Shoulder, goal, ArmIk.Swivel(arm.Shoulder, goal, pole, angle * side), arm.Upper, arm.Lower);
                var (cost, deepest) = Depths(arm, elbow, wrist, solids, other);
                cost += (ComfortCost * (1f - MathF.Cos(angle))) + (ChangeCost * (1f - MathF.Cos(angle - _swivel[(int)hand])));
                if (cost < best)
                {
                    (best, swivel, worst) = (cost, angle, deepest);
                }
            }

            if (worst.Depth <= Margin * 0.5f)
            {
                break;
            }

            // いちばん深い点が外へ出るだけ手を押す（肘に近い点ほど、手を動かしてもあまり動かない）。
            goal += worst.Outward * (worst.Depth / MathF.Max(0.5f, worst.Along));
            goal = ArmIk.ClampReach(arm.Shoulder, goal, reach);
        }

        return (swivel, goal - arm.Goal, arm.Follows);
    }

    /// <summary>腕の骨の上の点が体に入る深さ（間 <see cref="Margin"/> を足す）の 2 乗の和と、そのうちいちばん深い所（手を外へ押す向きと、肩からの割合）。</summary>
    private static (float Cost, (float Depth, Vector3 Outward, float Along) Worst) Depths(ArmView arm, Vector3 elbow, Vector3 wrist, BodySolid[] solids, (Vector3 Shoulder, Vector3 Elbow, Vector3 Hand)? other)
    {
        var cost = 0f;
        (float Depth, Vector3 Outward, float Along) worst = default;
        void Check(Vector3 point, float radius, float along)
        {
            foreach (var solid in solids)
            {
                var (distance, outward) = solid.At(point);
                Add(radius + Margin - distance, outward);
            }

            if (other is { } o)
            {
                Beside(o.Shoulder, o.Elbow, arm.UpperRadius);
                Beside(o.Elbow, o.Hand, arm.LowerRadius);
            }

            void Beside(Vector3 a, Vector3 b, float thickness)
            {
                var ab = b - a;
                var on = a + (ab * Math.Clamp(Vector3.Dot(point - a, ab) / MathF.Max(1e-6f, ab.LengthSquared()), 0f, 1f));
                var away = point - on;
                var distance = away.Length();
                Add((radius + thickness - distance) * 0.5f, distance > 1e-4f ? away / distance : Vector3.UnitY); // 半分ずつ（反対の腕も同じだけ避ける）
            }

            void Add(float depth, Vector3 outward)
            {
                if (depth <= 0f)
                {
                    return;
                }

                cost += depth * depth;
                if (depth > worst.Depth)
                {
                    worst = (depth, outward, along);
                }
            }
        }

        // 上腕は肩寄りの 4 割を見ない（肩は胴に付いている）。
        for (var i = 0; i <= 3; i++)
        {
            var along = 0.45f + (0.55f * i / 3f);
            Check(Vector3.Lerp(arm.Shoulder, elbow, along), arm.UpperRadius, along * 0.5f); // 肘は手の半分ほどしか動かない
        }

        for (var i = 1; i <= 6; i++)
        {
            Check(Vector3.Lerp(elbow, wrist, i / 6f), arm.LowerRadius, i / 6f);
        }

        return (cost, worst);
    }
}
