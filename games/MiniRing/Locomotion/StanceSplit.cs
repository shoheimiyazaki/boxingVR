using System.Numerics;

namespace MiniRing.Locomotion;

/// <summary>立脚の配りの結果（F5 の API）: 足ごとの指令、配った床の合力、満たせなかった差。</summary>
/// <param name="Feet">足ごとの指令（<see cref="FootCommand"/>）。荷重の無い足（着いた点が無い・縦の力が 0）は縦の力 0。</param>
/// <param name="Achieved">配った床の力の合計 [N]。</param>
/// <param name="Residual">指令の合力 − 配った合力 [N]（摩擦の四角錐・支えの外で満たせなかった差）。</param>
/// <param name="Share">足ごとの荷重の割合（縦の力 ÷ 縦の力の合計。着いた足が無ければ 0）。</param>
public readonly record struct StanceSplitResult(FootCommand[] Feet, Vector3 Achieved, Vector3 Residual, float[] Share);

/// <summary>
/// 立脚の配りの部品（F5、docs/plans/LOWER_BODY_COMPONENTS_PLAN.md）: 欲しい床の合力（力と、重心まわりのモーメント）を、足ごとの（力・圧力中心）の指令へ配る。
/// 着いた足裏の点へ、摩擦の四角錐の中で、合力を合わせる点ごとの力を求め（<see cref="WrenchDistribution"/>）、足ごとに力を足し合わせ、縦の力で重みをつけた点の位置を圧力中心にする。
/// 荷重の割合は、合力の作用点（CMP）が 2 つの足のどちらに近いかで連続に決まる（割合を直接決める式は持たない: 分岐なし）。
/// 上の部品は、足のどの角が着いているかを知らずに合力だけを言い、下の足の部品（<see cref="FootActuator"/>）が足ごとの指令を受ける。
/// </summary>
internal sealed class StanceSplit
{
    private readonly float _friction;
    private WrenchDistribution _distribution;
    private float _weight;
    private readonly float _wrenchEpsilon;
    private readonly bool _warm;
    private readonly bool _jointLimits;
    private readonly List<JointLimit> _limits = new(12);
    private readonly List<ContactPoint> _points = new(16);
    private readonly List<int> _owners = new(16);
    private Vector3[] _forces = [];

    internal StanceSplit(float weight, LocomotionTuning tuning)
    {
        _weight = weight;
        _wrenchEpsilon = tuning.WrenchEpsilon;
        _friction = tuning.Friction;
        _warm = tuning.WarmStartDistribution;
        _jointLimits = tuning.SplitJointLimits;
        _distribution = new WrenchDistribution(weight, _wrenchEpsilon) { WarmStart = _warm };
    }

    /// <summary>体重（体の質量は部位が切り落とされると変わる）。配りの正規化とモーメントの尺度を合わせる。</summary>
    internal void SetWeight(float weight)
    {
        if (MathF.Abs(weight - _weight) > 1e-3f * _weight)
        {
            _weight = weight;
            _distribution = new WrenchDistribution(weight, _wrenchEpsilon) { WarmStart = _warm };
        }
    }

    /// <summary>点ごとの力（診断・試験用: 直前の配り）。</summary>
    internal ReadOnlySpan<Vector3> LastForces => _forces;

    /// <summary>
    /// <paramref name="force"/> と、重心（<paramref name="state"/> の重心）まわりのモーメント <paramref name="moment"/> を、着いた足裏の点（<paramref name="state"/>）へ配る。
    /// </summary>
    internal StanceSplitResult Distribute(LocomotionState state, Vector3 force, Vector3 moment, Fighter? fighter = null)
    {
        _points.Clear();
        _owners.Clear();
        for (var i = 0; i < state.Points.Count; i++)
        {
            if (state.Grounded[i])
            {
                _points.Add(new ContactPoint(state.Points[i].Position, Vector3.UnitY, _friction, state.Points[i].Foot));
                _owners.Add(i);
            }
        }

        if (_forces.Length != _points.Count)
        {
            _forces = new Vector3[_points.Count];
        }

        Array.Clear(_forces);
        _limits.Clear();
        if (_jointLimits && fighter is not null)
        {
            // 点を持つ（着いている）脚だけ。宙の脚は床の力を受けないので行は要らない。
            var gravity = MathF.Abs(fighter.World.Gravity.Y);
            var last = -1;
            foreach (var owner in _owners)
            {
                var foot = state.Points[owner].Foot;
                if (foot > last)
                {
                    LegLimitRows.Append(fighter, foot, gravity, _limits, foot);
                    last = foot;
                }
            }
        }

        _distribution.Solve([.. _points], state.Com, new Wrench(force, moment), System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_limits), _forces, [], []);

        var legCount = state.FootLoad.Length;
        var feet = new FootCommand[legCount];
        var sum = new Vector3[legCount];
        var weighted = new Vector2[legCount];
        var total = Vector3.Zero;
        for (var k = 0; k < _owners.Count; k++)
        {
            var point = state.Points[_owners[k]];
            var f = _forces[k];
            total += f;
            sum[point.Foot] += f;
            var fy = MathF.Max(0f, f.Y);
            weighted[point.Foot] += new Vector2(point.Position.X, point.Position.Z) * fy;
        }

        var share = new float[legCount];
        var verticalSum = 0f;
        foreach (var s in sum)
        {
            verticalSum += s.Y;
        }

        var vertical = MathF.Max(1e-6f, verticalSum);
        for (var foot = 0; foot < legCount; foot++)
        {
            var fy = MathF.Max(0f, sum[foot].Y);
            // 縦の力で重みをつけた点の位置 = 足が受ける圧力中心。力が 0 の足は、足裏の中心（着いた点の平均）へ。
            var cop = fy > 1e-3f ? weighted[foot] / fy : FootCenter(state, foot);
            feet[foot] = new FootCommand(sum[foot], cop);
            share[foot] = sum[foot].Y > 0f ? sum[foot].Y / vertical : 0f;
        }

        return new StanceSplitResult(feet, total, force - total, share);
    }

    private static Vector2 FootCenter(LocomotionState state, int foot)
    {
        var sum = Vector2.Zero;
        var n = 0;
        for (var i = 0; i < state.Points.Count; i++)
        {
            if (state.Points[i].Foot == foot)
            {
                sum += new Vector2(state.Points[i].Position.X, state.Points[i].Position.Z);
                n++;
            }
        }

        return n == 0 ? Vector2.Zero : sum / n;
    }
}
