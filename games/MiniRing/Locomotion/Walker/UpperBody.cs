using System.Numerics;
using Aigis.Physics;

namespace MiniRing.Locomotion.Walker;

/// <summary>上半身への頼み（下半身 → 上半身、毎歩）。</summary>
/// <param name="Lean">上半身の傾きの目標（世界の水平の軸 × 角 [rad] で言い、骨盤に対する角として追う: 骨盤の上の軸から、腰の点から質点への向きの回り。0 = 骨盤の真上）。</param>
/// <param name="Moment">
/// 下半身が上半身に引き受けてほしい角運動量の変化の速さ [N·m]（世界、水平の 2 軸）。下半身は床の力を足裏の内でしか出せない（圧力中心が足の外へ出ない）が、
/// 床の水平の力は摩擦の内なら足の外の CMP まで出せる: その分の重心まわりのモーメントを、上半身を腰のまわりに回して受ける（腰の戦略）。0 = 頼まない。
/// </param>
public readonly record struct UpperBodyRequest(Vector3 Lean, Vector3 Moment);

/// <summary>上半身の返事（上半身 → 下半身、毎歩）。</summary>
/// <param name="Torque">腰のトルクの見積もり [N·m]（上半身へ +、骨盤へ −: 重さを支える分 + <paramref name="MomentumRate"/>。実際はサーボが出す）。</param>
/// <param name="MomentumRate">
/// 上半身の腰のまわりの角運動量を変える速さ [N·m] = <paramref name="Torque"/> − 重さを支える分。下半身はこれを床のモーメントに足す: 骨盤に返る反作用 −Torque のうち、
/// 重さを支える分は脚が床の力で受け（静力学）、残りの回す分を床のモーメントで打ち消すと、上半身を振っても骨盤は回らない。
/// </param>
/// <param name="Granted"><see cref="UpperBodyRequest.Moment"/> のうち引き受けた分 [N·m]（腰の可動域の残りで止められる速さまで）。</param>
/// <param name="LeanRate">骨盤に対する傾きの目標の角速度 φ̇（世界の向きで言う）[rad/s]。</param>
/// <param name="LeanAcceleration">骨盤に対する傾きの目標の角加速度 φ̈（世界の向きで言う）[rad/s²]。全身の逆動力学（<see cref="WalkerDynamics"/>）が上半身の加速の目標に使う。</param>
public readonly record struct UpperBodyResponse(Vector3 Torque, Vector3 MomentumRate, Vector3 Granted, Vector3 LeanRate = default, Vector3 LeanAcceleration = default);

/// <summary>上半身の測り。</summary>
/// <param name="Mass">質量 [kg]。</param>
/// <param name="Com">重心（質点の位置、世界）。</param>
/// <param name="ComVelocity">重心の速さ。</param>
/// <param name="Lumbar">腰の点（世界）。</param>
/// <param name="LumbarVelocity">腰の点の速さ（骨盤の動き）。</param>
public readonly record struct UpperBodyState(float Mass, Vector3 Com, Vector3 ComVelocity, Vector3 Lumbar, Vector3 LumbarVelocity)
{
    /// <summary>腰の点から重心へ。</summary>
    public Vector3 Arm => Com - Lumbar;

    /// <summary>上半身の傾き（世界の水平の軸 × 鉛直からの角 [rad]）。</summary>
    public Vector3 Tilt => UpperBody.TiltOf(Vector3.Normalize(Arm));
}

/// <summary>
/// 上半身の質点の制御（2026-12-04 の 7 つめの依頼、docs/plans/WALKING_CONTROLLER_PLAN.md §10）。腰の球関節のまわりに振れる質点を、腰の筋のサーボ
/// （骨盤に対する向きを目標へ、ソルバーが骨盤と上半身を一緒に解く）の目標を動かして振る独立の部品。下半身とは <see cref="UpperBodyRequest"/>（下 → 上: 傾きの目標・
/// 引き受けてほしいモーメント）と <see cref="UpperBodyResponse"/>（上 → 下: 角運動量の変化の速さ）だけでつながる。下半身は上半身を含む体全体の重心を制御し、
/// 上半身は自分の重心を、下半身が受けられる範囲で動かす。
/// <para>
/// 部品は、骨盤に対する上半身の傾きの目標 φ（骨盤のローカルの水平の軸 × 角）とその速さ φ̇ を持ち、毎歩: (1) φ を傾きの目標へ戻す（固有の振動数
/// <see cref="WalkerTuning.UpperHz"/>）。(2) 頼まれたモーメントを引き受ける: 頼まれた向き u へ φ を回す角加速度 = 頼み / I（I = 腰のまわりの慣性 m L²）から、
/// 可動域の残り a（傾きの大きさの上限の円で測る）で今の速さ s を止める減速度 s² / 2a を引き、この 1 歩で端を越えない分に抑える（端で止まる）。戻す動きと合わせて、腰の筋が重さを支えた残りの強さを超えない。引き受けている間は、戻す動きのうち頼みと逆向きの分を止める。(3) φ を積分してサーボの
/// 目標にし、端で止めた後の I φ̈（世界）を角運動量の変化の速さとして返す。重さを支えるトルクと、骨盤の動きに付いていくトルクはサーボが出す（下半身の脚の静力学と、骨盤と
/// 上半身を一体で回す骨盤の向きの PD が受ける）。
/// </para>
/// </summary>
public sealed class UpperBody
{
    private readonly PhysicsWorld _world;
    private readonly WalkerTuning _tuning;
    private readonly int _pelvis;
    private readonly int _upper;
    private readonly int _servo;
    private readonly Vector3 _lumbarOnPelvis;
    private readonly float _maxTorque;
    private Vector3 _lean;
    private Vector3 _leanRate;

    /// <summary>
    /// 作る。<paramref name="pelvis"/>・<paramref name="upper"/> は腰の球関節でつながった剛体、<paramref name="servo"/> はその向きの角のサーボ（目標 = 骨盤のローカルでの
    /// 上半身の向き）、<paramref name="lumbarOnPelvis"/>・<paramref name="lumbarOnUpper"/> は腰の点のそれぞれのローカル、<paramref name="maxTorque"/> は腰のトルクの上限 [N·m]。
    /// </summary>
    public UpperBody(PhysicsWorld world, WalkerTuning tuning, int pelvis, int upper, int servo, Vector3 lumbarOnPelvis, Vector3 lumbarOnUpper, float maxTorque)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(tuning);
        if (!(maxTorque > 0f) || lumbarOnUpper.LengthSquared() < 1e-6f)
        {
            throw new ArgumentOutOfRangeException(nameof(maxTorque), "腰のトルクの上限は正、腰の点は質点から離れていること。");
        }

        _world = world;
        _tuning = tuning;
        _pelvis = pelvis;
        _upper = upper;
        _servo = servo;
        _lumbarOnPelvis = lumbarOnPelvis;
        _maxTorque = maxTorque;
        Arm = lumbarOnUpper.Length();
        Mass = world.GetMass(upper);
    }

    /// <summary>簡略の二足の体の上半身を作る。</summary>
    public UpperBody(WalkerBody body, WalkerTuning tuning)
        : this((body ?? throw new ArgumentNullException(nameof(body))).World, tuning, body.Pelvis, body.Upper, body.UpperServo, body.LumbarOnPelvis, body.LumbarOnUpper,
            body.UpperTorque)
    {
    }

    /// <summary>質量 [kg]。</summary>
    public float Mass { get; }

    /// <summary>腰の点から質点までの長さ [m]。</summary>
    public float Arm { get; }

    /// <summary>腰のまわりの慣性 [kg·m²]（m L² + 自分の慣性の最小の主値）。</summary>
    public float PivotInertia => (Mass * Arm * Arm) + JointMath.MinInertia(_world, _upper);

    /// <summary>骨盤に対する上半身の傾きの目標（骨盤のローカルの水平の軸 × 角 [rad]、サーボの目標）。</summary>
    public Vector3 LeanTarget => _lean;

    /// <summary>直前の <see cref="Run"/> の返事。</summary>
    public UpperBodyResponse Last { get; private set; }

    /// <summary>直前の <see cref="Run"/> が受けた頼み。</summary>
    public UpperBodyRequest LastRequest { get; private set; }

    /// <summary>今の測り。</summary>
    public UpperBodyState State
    {
        get
        {
            var pelvis = _world.GetState(_pelvis);
            var upper = _world.GetState(_upper);
            var offset = Vector3.Transform(_lumbarOnPelvis, pelvis.Orientation);
            return new UpperBodyState(Mass, upper.Position, upper.LinearVelocity, pelvis.Position + offset,
                pelvis.LinearVelocity + Vector3.Cross(pelvis.AngularVelocity, offset));
        }
    }

    /// <summary>単位の向き <paramref name="direction"/> の、鉛直からの傾き（水平の軸 × 角）。</summary>
    public static Vector3 TiltOf(Vector3 direction)
    {
        var axis = Vector3.Cross(Vector3.UnitY, direction);
        var sin = axis.Length();
        return sin < 1e-7f ? Vector3.Zero : axis * (MathF.Atan2(sin, direction.Y) / sin);
    }

    /// <summary>1 歩の制御: 腰の筋のサーボの目標を動かし、返事を返す。物理の歩の直前に呼ぶ。</summary>
    public UpperBodyResponse Run(in UpperBodyRequest request, float dt)
    {
        if (!(dt > 0f))
        {
            throw new ArgumentOutOfRangeException(nameof(dt), dt, "刻みは正。");
        }

        var state = State;
        var r = state.Arm;
        var inertia = PivotInertia;
        var pelvis = _world.GetState(_pelvis);
        var toPelvis = Quaternion.Conjugate(pelvis.Orientation);
        var gravity = new Vector3(0f, _world.Gravity.Y, 0f);
        var holdWeight = -Vector3.Cross(r, Mass * gravity);

        // (1) 傾きの目標へ戻す（骨盤のローカルの水平の 2 軸）。腰の筋が重さを支えた残りで出せる角加速度 spare を超えない（超えるとサーボが飽和し、
        // 返す角運動量の変化の速さが実際より大きくなって、下半身が実際より大きな反作用を床で打ち消してしまう）。
        var goal = Clamp(Horizontal(Vector3.Transform(request.Lean, toPelvis)), _tuning.UpperMaxLean);
        var w = 2f * MathF.PI * _tuning.UpperHz;
        var accel = (w * w * (goal - _lean)) - (2f * _tuning.UpperDamping * w * _leanRate);
        var spare = MathF.Max(0f, _maxTorque - holdWeight.Length()) / inertia;

        // (2) 頼まれたモーメントを引き受ける。可動域の残りは傾きの大きさの上限（円）で測る: 頼みの向き u に沿って、横の傾きを残したまま端まで行ける角。
        var asked = Horizontal(Vector3.Transform(request.Moment, toPelvis));
        var amount = 0f;
        var u = Vector3.Zero;
        if (asked.LengthSquared() > 1e-6f && spare > 0f)
        {
            u = Vector3.Normalize(asked);
            var against = Vector3.Dot(accel, u);
            if (against < 0f)
            {
                accel -= u * against;
            }

            var along = Vector3.Dot(_lean, u);
            var across = _lean.LengthSquared() - (along * along);
            var room = MathF.Sqrt(MathF.Max(0f, (_tuning.UpperMaxLean * _tuning.UpperMaxLean) - across)) - along;
            var left = MathF.Max(1e-3f, room);
            var speed = MathF.Max(0f, Vector3.Dot(_leanRate, u));
            var brake = speed * speed / (2f * left);
            // この 1 歩で端を越えない: 次の歩の角 = along + (speed + a dt) dt ≤ 端。
            var step = MathF.Max(0f, ((MathF.Max(0f, room) / dt) - speed) / dt);
            amount = Math.Clamp(MathF.Min(MathF.Min(asked.Length() / inertia, spare) - brake, step), -spare, spare);
        }

        accel = Clamp(accel, MathF.Max(0f, spare - MathF.Abs(amount))) + (u * amount);

        // (3) 積分してサーボの目標へ。可動域の端では外へ向かう速さを止める。返す角運動量の変化の速さと引き受けた分は、端で止めた後の実際の角加速度から出す
        // （端に張り付いている間は、上半身はもう回らないので何も引き受けていない）。
        var before = _leanRate;
        _leanRate += accel * dt;
        _lean += _leanRate * dt;
        var angle = _lean.Length();
        if (angle > _tuning.UpperMaxLean)
        {
            var outward = _lean / angle;
            _lean = outward * _tuning.UpperMaxLean;
            _leanRate -= outward * MathF.Max(0f, Vector3.Dot(_leanRate, outward));
        }

        var actual = (_leanRate - before) / dt;
        var grantedNow = u * Math.Clamp(Vector3.Dot(actual, u) - Vector3.Dot(accel - (u * amount), u), MathF.Min(0f, amount), MathF.Max(0f, amount));
        _world.SetAngularServoTarget(_servo, _lean.LengthSquared() > 1e-12f ? Quaternion.CreateFromAxisAngle(Vector3.Normalize(_lean), _lean.Length()) : Quaternion.Identity);
        // 端で外への速さを 1 歩で止めた分は、腰の筋の強さを超える分をサーボが出せない（飽和する）ので、返す速さも重さを支えた残りの強さまでにする。
        var rate = Vector3.Transform(Clamp(inertia * actual, spare * inertia), pelvis.Orientation);
        LastRequest = request;
        Last = new UpperBodyResponse(holdWeight + rate, rate, Vector3.Transform(inertia * grantedNow, pelvis.Orientation),
            Vector3.Transform(_leanRate, pelvis.Orientation), Vector3.Transform(Clamp(actual, spare), pelvis.Orientation));
        return Last;
    }

    private static Vector3 Horizontal(Vector3 v) => new(v.X, 0f, v.Z);

    private static Vector3 Clamp(Vector3 v, float max)
    {
        var length = v.Length();
        return length > max ? v * (max / length) : v;
    }
}
