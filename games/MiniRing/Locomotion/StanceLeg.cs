using System.Numerics;

namespace MiniRing.Locomotion;

/// <summary>脚の関節トルク（子へ +、親へ −: 股は 骨盤 → 腿、膝は 腿 → すね）[N·m]。基節（coxa）を持つ脚の股は 基節 → 腿 で、基節の蝶番（骨盤 → 基節）のトルクが <paramref name="Coxa"/>。</summary>
/// <param name="Hip">股のトルク。</param>
/// <param name="Knee">膝のトルク。</param>
/// <param name="Coxa">基節の蝶番のトルク（蝶番の軸の向きだけ。基節の無い脚は 0）。</param>
public readonly record struct LegTorques(Vector3 Hip, Vector3 Knee, Vector3 Coxa = default);

/// <summary>
/// 脚の部品（立脚、docs/plans/LOWER_BODY_COMPONENTS_PLAN.md の F3）: 足の作用（<see cref="FootActuation"/>）が決めた床の力と作用点を、股・膝のトルクで受け止める
/// （腿・すね・足の重さ込みの静力学。<see cref="LegStatics"/>）。足の作用が足首・つま先のトルクを出し、この部品が股・膝のトルクを出して、脚の鎖全体が「床が足へかける力」を保つ。
/// 脚の姿勢（骨盤に対する腿、腿に対するすねの向き）は、床の力と取り合わない成分だけ基準へ戻す（床の力が作る股・膝のトルクの範囲を除いた残り。足が着いていない脚はそのまま保つ）。
/// 脚の重さは、脚の関節（股・膝）が受け止める（静力学の重さの項）。
/// </summary>
internal sealed class StanceLeg
{
    /// <summary>姿勢のトルクの範囲の投影が全部かかる荷重（体重の割合）。これ未満では、荷重に比例して弱める（<see cref="Compute"/> の weight を渡したとき）。</summary>
    private const float LoadBlendShare = 0.1f;

    private readonly LocomotionTuning _tuning;
    private readonly ForceRangeProjector _projector = new();
    private readonly Quaternion[] _hipReference;
    private readonly Quaternion[] _kneeReference;
    private readonly bool[] _captured;
    private readonly Vector3[] _posture = new Vector3[2]; // 股・膝（足ごとではなく関節ごと）
    private readonly Vector3[] _arms = new Vector3[2];

    /// <param name="tuning">層の調整値。</param>
    /// <param name="legCount">脚の数（足の番号は 0 から legCount − 1。既定 2 = 二足）。</param>
    internal StanceLeg(LocomotionTuning tuning, int legCount = 2)
    {
        _tuning = tuning;
        _hipReference = new Quaternion[legCount];
        _kneeReference = new Quaternion[legCount];
        _captured = new bool[legCount];
    }

    /// <summary>脚 <paramref name="foot"/> の今の姿勢（骨盤に対する腿、腿に対するすねの向き）を基準に取る（立っているときに 1 度）。</summary>
    internal void Capture(Fighter fighter, int foot)
    {
        var c = fighter.GetLegChain(foot);
        var world = fighter.World;
        _hipReference[foot] = LegStatics.Relative(world.GetState(c.Pelvis).Orientation, world.GetState(c.Thigh).Orientation);
        _kneeReference[foot] = LegStatics.Relative(world.GetState(c.Thigh).Orientation, world.GetState(c.Shin).Orientation);
        _captured[foot] = true;
    }

    /// <summary>
    /// 脚 <paramref name="foot"/> の股・膝のトルクを出す。<paramref name="foot"/> の足の作用の結果 <paramref name="actuation"/>（床の力と作用点）を、
    /// 腿・すね・足の重さと一緒に受け止める静力学のトルクに、床の力と取り合わない成分だけの姿勢のトルクを足す。
    /// </summary>
    internal LegTorques Compute(Fighter fighter, int foot, in FootActuation actuation, float dt, float weight = 0f)
    {
        var world = fighter.World;
        var c = fighter.GetLegChain(foot);
        var floor = actuation.FloorForce;
        var point = actuation.CopPoint;
        var torques = LegStatics.Torques(world, c, floor, point);

        if (_captured[foot] && _tuning.LegPostureHz > 0f)
        {
            var wn = 2f * MathF.PI * _tuning.LegPostureHz;
            var damping = 2f * _tuning.PostureDampingRatio * wn;
            _posture[0] = LegStatics.PostureTorque(world, c.Pelvis, c.Thigh, _hipReference[foot], wn, damping);
            _posture[1] = LegStatics.PostureTorque(world, c.Thigh, c.Shin, _kneeReference[foot], wn, damping);
            if (actuation.Points > 0 && floor.Y > 0f)
            {
                var free0 = _posture[0];
                var free1 = _posture[1];
                // 床の力が作る股・膝のトルクの範囲を除く（残りは足先の力を変えない成分だけ）。
                _arms[0] = point - c.Hip;
                _arms[1] = point - c.Knee;
                // モーメントも範囲に入れる（既定）: 股・膝の 6 成分がすべて範囲に入り、着いた脚の姿勢のトルクは 0 になる（床の力と関節の形は、足の作用と静力学が決める）。
                // 力だけの範囲にして姿勢のトルクを残すと、姿勢の目標が静力学のつり合いと取り合い、床の力が 44%W に落ちた（指令 50%W、StanceLegTests の測り）。
                _projector.Project(_posture, _arms);
                if (weight > 0f)
                {
                    // 荷重の割合で投影を連続に入れる: 荷重が体重の 10% 以上で全部（範囲を除く）、0 に近づくと除かない姿勢のトルクへ連続につながる
                    // （「荷重 0⁺ で全部除き、0 ちょうどで全部かかる」段差を作らない）。
                    var s = Math.Clamp(floor.Y / (LoadBlendShare * weight), 0f, 1f);
                    _posture[0] = free0 + (s * (_posture[0] - free0));
                    _posture[1] = free1 + (s * (_posture[1] - free1));
                }
            }

            torques = torques with { Hip = torques.Hip + _posture[0], Knee = torques.Knee + _posture[1] };
        }

        return torques;
    }
}
