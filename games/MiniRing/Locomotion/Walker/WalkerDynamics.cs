using System.Numerics;
using Aigis.Physics;

namespace MiniRing.Locomotion.Walker;

/// <summary>剛体 1 つの加速（重心の並進の加速 [m/s²] と角加速度 [rad/s²]、世界）。</summary>
public readonly record struct BodyAcceleration(Vector3 Linear, Vector3 Angular);

/// <summary>
/// 簡略の二足の全身の逆動力学（docs/plans/WALKER_WHOLE_BODY_DYNAMICS.md §6 の段 1）。毎歩、Bepu の状態（位置・速さ・質量・慣性）から体の木（骨盤を根に、
/// 上半身・脚 2 本）を読み、部位ごとの加速の目標を組んで、(1) 床に頼む重心まわりのモーメント（全部位の角運動量の変化の速さの和）と、(2) 関節より先の部位の
/// 慣性のトルク（支持の脚の静力学に足す）を出す。準静的な見積もり（骨盤の向きの PD × 骨盤と上半身の慣性・遊脚の股のトルク・上半身の I φ̈）が落としていた、
/// 腰の点の加速に上半身を連れていく分（m L a）・遊脚の振りの反動・脚の部位の慣性が、ここで全部入る。
/// <para>
/// 加速の目標の組み方: 骨盤 = (a_p, 向きの PD の角加速度)。上半身 = 腰の点の加速 + 骨盤の角加速度 + 傾きの目標の φ̈（腰のサーボが目標からのずれを戻す分は
/// 入れない）。支持の脚 = 足は止まり、股の点の加速を足首から膝・股の 2 つの剛体の回りで出す（閉じた鎖の最小ノルムの解）。遊脚 = 股の点の加速 +
/// 測った骨盤に対する相対の加速（遊脚は自分の PD で動き、ここの値を使わないので、測りを使っても自分へ返る輪はできない。押しの一様な速さの変化は相対に入らない）。
/// どの部位の加速も a_p の 1 次式なので、体全体の重心の加速が床の力の指令（M a = F + M g）に合う a_p を 3×3 の連立で解く。
/// </para>
/// </summary>
public sealed class WalkerDynamics
{
    private const float ChainDamping = 1e-4f; // 閉じた鎖の減衰付き最小二乗の λ² [m²]（膝を伸ばし切った特異な形で解が飛ばない。脚の長さ² 約 0.7 の 1e-4）

    private readonly WalkerBody _body;
    private readonly WalkerTuning _tuning;
    private readonly int[] _ids;
    private readonly BodyState[] _state;
    private readonly Matrix4x4[] _inertia;
    private readonly float[] _mass;
    private readonly Vector3[] _lastLinear;
    private readonly Vector3[] _lastAngular;
    private readonly BodyAcceleration[] _measured;
    private readonly BodyAcceleration[] _plan;
    private readonly BodyAcceleration[] _trial;
    private bool _hasLast;

    /// <summary>作る。</summary>
    public WalkerDynamics(WalkerBody body, WalkerTuning tuning)
    {
        _body = body ?? throw new ArgumentNullException(nameof(body));
        _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
        _ids = [.. body.AllBodies];
        var size = _ids.Max() + 1;
        _state = new BodyState[size];
        _inertia = new Matrix4x4[size];
        _mass = new float[size];
        _lastLinear = new Vector3[size];
        _lastAngular = new Vector3[size];
        _measured = new BodyAcceleration[size];
        _plan = new BodyAcceleration[size];
        _trial = new BodyAcceleration[size];
        foreach (var id in _ids)
        {
            _mass[id] = body.World.GetMass(id);
        }
    }

    /// <summary>直前の <see cref="Read"/> の体全体の重心（世界）。</summary>
    public Vector3 Com { get; private set; }

    /// <summary>直前の <see cref="Plan"/> に渡した床の力の指令。</summary>
    public Vector3 PlannedForce { get; private set; }

    /// <summary>直前の <see cref="Plan"/> の部位 <paramref name="body"/> の加速の目標。</summary>
    public BodyAcceleration Planned(int body) => _plan[body];

    /// <summary>直前の <see cref="Read"/> で測った部位 <paramref name="body"/> の加速（前の歩からの速さの差 / dt）。</summary>
    public BodyAcceleration Measured(int body) => _measured[body];

    /// <summary>状態を読む（支えの層の毎歩の始めに 1 回）。</summary>
    public void Read(float dt)
    {
        var world = _body.World;
        var com = Vector3.Zero;
        foreach (var id in _ids)
        {
            var s = world.GetState(id);
            _state[id] = s;
            _inertia[id] = WorldTensor(world.GetLocalInertiaDiagonal(id), s.Orientation);
            com += s.Position * _mass[id];
            _measured[id] = _hasLast && dt > 0f
                ? new BodyAcceleration((s.LinearVelocity - _lastLinear[id]) / dt, (s.AngularVelocity - _lastAngular[id]) / dt)
                : default;
            _lastLinear[id] = s.LinearVelocity;
            _lastAngular[id] = s.AngularVelocity;
        }

        _hasLast = true;
        Com = com / _body.TotalMass;
    }

    /// <summary>
    /// 加速の目標を組む。<paramref name="force"/> は床の力の指令の和（世界）、<paramref name="pelvisAlpha"/> は骨盤の向きの PD の角加速度、<paramref name="upper"/> は
    /// 上半身の部品の返事、<paramref name="supporting"/> は足ごとの支持。
    /// </summary>
    public void Plan(Vector3 force, Vector3 pelvisAlpha, in UpperBodyResponse upper, ReadOnlySpan<bool> supporting)
    {
        PlannedForce = force;
        var gravity = _body.World.Gravity;
        var wanted = force + (_body.TotalMass * gravity); // Σ m a の目標

        // Σ m a(a_p) は a_p の 1 次式: 0 と 3 つの単位の向きで組んで解く。
        var s0 = Build(Vector3.Zero, pelvisAlpha, upper, supporting, _trial);
        var ax = Build(Vector3.UnitX, pelvisAlpha, upper, supporting, _trial) - s0;
        var ay = Build(Vector3.UnitY, pelvisAlpha, upper, supporting, _trial) - s0;
        var az = Build(Vector3.UnitZ, pelvisAlpha, upper, supporting, _trial) - s0;
        // 行ベクトルの約束（v M）: 列 = 各単位の向きの応答なので、行 i に応答 i を置いて転置で解く。
        var a = new Matrix4x4(ax.X, ax.Y, ax.Z, 0f, ay.X, ay.Y, ay.Z, 0f, az.X, az.Y, az.Z, 0f, 0f, 0f, 0f, 1f);
        var pelvisLinear = Matrix4x4.Invert(a, out var inverse)
            ? Vector3.TransformNormal(wanted - s0, inverse)
            : (wanted - s0) / _body.TotalMass;
        Build(pelvisLinear, pelvisAlpha, upper, supporting, _plan);
    }

    /// <summary>
    /// 直前の <see cref="Plan"/> の加速を出すのに要る、床から体への重心まわりのモーメント（= 全部位の重心まわりの角運動量の変化の速さの和: Σ (p − c) × m a + I α + ω × I ω）。
    /// </summary>
    public Vector3 MomentRate() => MomentRateOf(_plan);

    /// <summary>直前の <see cref="Read"/> で測った加速（前の歩の結果）での、重心まわりの角運動量の変化の速さの和（モデルの確かめ: 床の実際のモーメントと比べる）。</summary>
    public Vector3 MeasuredMomentRate() => MomentRateOf(_measured);

    /// <summary>部位 <paramref name="body"/> を加速 <paramref name="acc"/> で動かす、重心まわりの角運動量の変化の速さ（確かめ: 部位ごとに計画と測りを比べる）。</summary>
    public Vector3 BodyMomentRate(int body, in BodyAcceleration acc) => Rate(body, Com, acc);

    private Vector3 MomentRateOf(BodyAcceleration[] acc)
    {
        var sum = Vector3.Zero;
        foreach (var id in _ids)
        {
            sum += Rate(id, Com, acc[id]);
        }

        return sum;
    }

    /// <summary>
    /// 部位 <paramref name="bodies"/> を直前の <see cref="Plan"/> の加速で動かすのに要る、点 <paramref name="point"/> まわりのモーメント（重さを除く慣性の分:
    /// Σ (p − 点) × m a + I α + ω × I ω）。関節より先の部位を渡すと、関節のトルク（子へ）のうち慣性の分になる（重さと床の力の分は静力学）。
    /// </summary>
    public Vector3 InertialTorque(ReadOnlySpan<int> bodies, Vector3 point)
    {
        var sum = Vector3.Zero;
        foreach (var id in bodies)
        {
            sum += Rate(id, point, _plan[id]);
        }

        return sum;
    }

    /// <summary>直前の <see cref="Plan"/> の加速での、腰の点で骨盤が上半身へ掛けるトルク（重さを支える分と慣性の分）[N·m]。腰のサーボが実際に出す値と比べる（測り）。</summary>
    public Vector3 LumbarTorque()
    {
        var lumbar = LumbarPoint();
        var upper = _body.Upper;
        var arm = _state[upper].Position - lumbar;
        return Rate(upper, lumbar, _plan[upper]) - Vector3.Cross(arm, _mass[upper] * _body.World.Gravity);
    }

    private Vector3 Rate(int id, Vector3 point, in BodyAcceleration acc)
    {
        var s = _state[id];
        var w = s.AngularVelocity;
        var iw = Vector3.TransformNormal(w, _inertia[id]);
        return Vector3.Cross(s.Position - point, _mass[id] * acc.Linear) + Vector3.TransformNormal(acc.Angular, _inertia[id]) + Vector3.Cross(w, iw);
    }

    private Vector3 LumbarPoint()
    {
        var pelvis = _state[_body.Pelvis];
        return pelvis.Position + Vector3.Transform(_body.LumbarOnPelvis, pelvis.Orientation);
    }

    /// <summary>骨盤の並進の加速 <paramref name="pelvisLinear"/> での全部位の加速を <paramref name="into"/> に書き、Σ m a を返す。</summary>
    private Vector3 Build(Vector3 pelvisLinear, Vector3 pelvisAlpha, in UpperBodyResponse upper, ReadOnlySpan<bool> supporting, BodyAcceleration[] into)
    {
        var pelvis = _state[_body.Pelvis];
        into[_body.Pelvis] = new BodyAcceleration(pelvisLinear, pelvisAlpha);

        // 上半身: 腰の点の加速 + 骨盤に対する回り（傾きの目標の φ̈ と、回る骨盤の上での φ̇ の向きの変わり）。腰のサーボが目標からのずれを戻す分は入れない
        // （ω_s² × ずれ で見積もると、Bepu の柔らかい拘束が実際に出すトルクの 2〜4 倍になり、立つだけで倒れた: 測り 0.15 秒に予測 353 N·m・実際 129 N·m）。
        var lumbar = LumbarPoint();
        var lumbarAcc = PointAcceleration(pelvis, into[_body.Pelvis], lumbar);
        var u = _state[_body.Upper];
        var servo = upper.LeanAcceleration;
        var upperAlpha = pelvisAlpha + servo + Vector3.Cross(pelvis.AngularVelocity, upper.LeanRate);
        var r = u.Position - lumbar;
        into[_body.Upper] = new BodyAcceleration(lumbarAcc + Vector3.Cross(upperAlpha, r) + Vector3.Cross(u.AngularVelocity, Vector3.Cross(u.AngularVelocity, r)), upperAlpha);

        var pelvisMeasured = _measured[_body.Pelvis];
        for (var leg = 0; leg < 2; leg++)
        {
            var l = _body.Legs[leg];
            var c = _body.Chain(leg);
            var hipAcc = PointAcceleration(pelvis, into[_body.Pelvis], c.Hip);
            if (supporting[leg])
            {
                StanceChain(c, l, hipAcc, into);
            }
            else
            {
                // 遊脚: 股の点の加速の目標 + 測った股の点に対する相対の加速。骨盤の角加速度の計画と測りの差は、脚ごと股のまわりに回す（並進と回りを同じ動きにそろえる）。
                var hipMeasured = PointAcceleration(pelvis, pelvisMeasured, c.Hip);
                var extra = pelvisAlpha - pelvisMeasured.Angular;
                foreach (var id in (ReadOnlySpan<int>)[l.Thigh, l.Shin, l.Heel, l.Toe])
                {
                    var m = _measured[id];
                    var arm = _state[id].Position - c.Hip;
                    into[id] = new BodyAcceleration(hipAcc + (m.Linear - hipMeasured) + Vector3.Cross(extra, arm), m.Angular + extra);
                }
            }
        }

        var sum = Vector3.Zero;
        foreach (var id in _ids)
        {
            sum += _mass[id] * into[id].Linear;
        }

        return sum;
    }

    /// <summary>
    /// 支持の脚: 足（かかと・つま先）は止まり、股の点の加速 <paramref name="hipAcc"/> を、足首のまわりのすねの回り α_s と、膝の蝶番の軸 n のまわりの曲げ β
    /// （腿の回り = α_s + β n）で出す。股 − 足首 = r、膝 − 足首 = r_k、股 − 膝 = r_t として α_s × r + β n × r_t = a_股 − 向心の分。4 つの未知に 3 つの式なので、
    /// 減衰付きの最小ノルムの解（脚の長軸まわりの回りは 0 に寄る）。
    /// </summary>
    private void StanceChain(in LegChainInfo c, in WalkerLeg l, Vector3 hipAcc, BodyAcceleration[] into)
    {
        var shin = _state[l.Shin];
        var thigh = _state[l.Thigh];
        var rk = c.Knee - c.Ankle;
        var rt = c.Hip - c.Knee;
        var r = c.Hip - c.Ankle;
        var n = Vector3.Transform(Vector3.UnitX, thigh.Orientation);
        var ws = shin.AngularVelocity;
        var wt = thigh.AngularVelocity;
        // 腿の角加速度 = α_s + β n + ω_s × ω_t（n は体と一緒に回るので、膝の曲げの速さの向きが変わる分）。
        var coriolis = Vector3.Cross(ws, wt);
        var b = hipAcc - Vector3.Cross(ws, Vector3.Cross(ws, rk)) - Vector3.Cross(wt, Vector3.Cross(wt, rt)) - Vector3.Cross(coriolis, rt);

        // J = [−[r]× | n × r_t]（3 × 4）。x = Jᵀ (J Jᵀ + λ² 1)⁻¹ b。
        var q = Vector3.Cross(n, rt);
        var rr = Vector3.Dot(r, r);
        // −[r]× (−[r]×)ᵀ = [r]× [r]×ᵀ = |r|² 1 − r rᵀ。
        var jj = new Matrix4x4(
            rr - (r.X * r.X) + (q.X * q.X) + ChainDamping, (-r.X * r.Y) + (q.X * q.Y), (-r.X * r.Z) + (q.X * q.Z), 0f,
            (-r.Y * r.X) + (q.Y * q.X), rr - (r.Y * r.Y) + (q.Y * q.Y) + ChainDamping, (-r.Y * r.Z) + (q.Y * q.Z), 0f,
            (-r.Z * r.X) + (q.Z * q.X), (-r.Z * r.Y) + (q.Z * q.Y), rr - (r.Z * r.Z) + (q.Z * q.Z) + ChainDamping, 0f,
            0f, 0f, 0f, 1f);
        var y = Matrix4x4.Invert(jj, out var inverse) ? Vector3.TransformNormal(b, inverse) : Vector3.Zero;
        // Jᵀ y: α_s = (−[r]×)ᵀ y = [r]× y = r × y、β = q · y。
        var alphaShin = Vector3.Cross(r, y);
        var beta = Vector3.Dot(q, y);
        var alphaThigh = alphaShin + (beta * n) + coriolis;

        var kneeAcc = Vector3.Cross(alphaShin, rk) + Vector3.Cross(ws, Vector3.Cross(ws, rk));
        var rs = shin.Position - c.Ankle;
        into[l.Shin] = new BodyAcceleration(Vector3.Cross(alphaShin, rs) + Vector3.Cross(ws, Vector3.Cross(ws, rs)), alphaShin);
        var rth = thigh.Position - c.Knee;
        into[l.Thigh] = new BodyAcceleration(kneeAcc + Vector3.Cross(alphaThigh, rth) + Vector3.Cross(wt, Vector3.Cross(wt, rth)), alphaThigh);
        into[l.Heel] = default;
        into[l.Toe] = default;
    }

    /// <summary>剛体の点 <paramref name="point"/> の加速（a + α × r + ω × (ω × r)、ω は今の角速度）。</summary>
    private static Vector3 PointAcceleration(in BodyState body, in BodyAcceleration acc, Vector3 point)
    {
        var r = point - body.Position;
        return acc.Linear + Vector3.Cross(acc.Angular, r) + Vector3.Cross(body.AngularVelocity, Vector3.Cross(body.AngularVelocity, r));
    }

    /// <summary>自分の重心まわりの慣性（世界の 3×3、Matrix4x4 の左上。行ベクトルの約束で対称）。</summary>
    internal static Matrix4x4 WorldTensor(Vector3 diagonal, Quaternion orientation)
    {
        var r = Matrix4x4.CreateFromQuaternion(orientation);
        var t = Matrix4x4.Transpose(r) * Matrix4x4.CreateScale(diagonal) * r;
        t.M44 = 0f;
        return t;
    }
}
