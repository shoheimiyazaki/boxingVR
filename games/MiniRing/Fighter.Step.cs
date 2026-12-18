using System.Numerics;

namespace MiniRing;

/// <summary>
/// ステップ（2026-11-18）: 構えで縮めてある脚のバネを、床を蹴る力として体の移動へ放つ。
/// <list type="bullet">
/// <item>貯める: 両足が床に着いている（踏み出している足・蹴っている足が無い）間だけ、脚の筋肉が仕事率 <see cref="FootworkTuning.StepLoadPowerPerKg"/> でバネを縮める。
/// 仕事はスタミナから払う（疲れると貯まるのが遅い）。空いている分だけ腰が伸び上がる（貯めきると構えの高さ）。上限は <see cref="FootworkTuning.StepSpringPerKg"/> × 支える質量 × 脚の力。</item>
/// <item>放つ: 指令の向き（<see cref="FighterCommand.Step"/>）に対して腰より後ろにある、床に着いた足が蹴る（前へ出るなら後ろ足、下がるなら前足）。
/// 脚は股と母指球を結ぶ線に沿ってしか押せないので、移動の向きへの効率はその線の水平の傾き（足が腰の真下なら 0）で、水平の力は床の摩擦
/// （押し付ける力 = 体重 + 脚が押す力の鉛直の成分）までしか出ない。放ったエネルギーは湧かない: バネにあった分だけ。</item>
/// <item>その後: 体は勢いで滑り、足の運び（倒立振子の捕捉点）が前へ出て体を受け止め、構えを整え直す。足が宙にある間は貯められないので、
/// 「足を整え直す時間 + 筋肉がバネを縮め直す時間」がそのままクールダウンになる（時計は持たない）。</item>
/// </list>
/// </summary>
public sealed partial class Fighter
{
    /// <summary>脚のバネに貯まっているエネルギー [J]（ステップに放てる分）。</summary>
    public float StepSpring { get; private set; } = float.NaN;

    /// <summary>脚のバネに貯められる上限 [J]: 支える質量 × <see cref="FootworkTuning.StepSpringPerKg"/> × 弱い方の脚の力（体格・傷み）。</summary>
    public float StepSpringCapacity => MathF.Max(0f, _tuning.Footwork.StepSpringPerKg * SupportedMass * MathF.Min(LegStrength(true), LegStrength(false)));

    /// <summary>脚のバネの貯まり具合（0..1）。</summary>
    public float StepCharge => !float.IsFinite(StepSpring) || StepSpringCapacity <= 1e-6f ? 1f : Math.Clamp(StepSpring / StepSpringCapacity, 0f, 1f); // 生成直後（まだ数えていない）は構えて貯めてある。貯められない脚（力 0）は伸び上がらない

    /// <summary>これまでにステップで体の移動へ渡した運動エネルギーの合計 [J]（調べもの・テスト用）。</summary>
    internal float StepEnergyReleased { get; private set; }

    /// <summary>蹴り出した向き（水平の単位ベクトル）。体の勢いを足が受け止め終わるまで（<see cref="FootworkTuning.StepBrakeAccel"/> で減速する間）持つ。</summary>
    private Vector3? _glide;

    /// <summary>この歩に脚が床を蹴ったか（蹴っている間は勢いを止めない: <see cref="GlideBrake"/>）。</summary>
    private bool _pushing;

    private float _stepDt = 1f / 240f;

    /// <summary>蹴り出してからの、足ごとの「一度でも床を離れたか」（その後に着いた足だけが、勢いを受け止める足になる）。</summary>
    private readonly bool[] _swungInGlide = new bool[2];

    /// <summary>蹴り終えてから経った時間 [s]（構えのまま床を離れなかった前の足が、勢いを受け止める足になるまで）。</summary>
    private float _glideCoastTime;

    /// <summary>脚のバネを放とうとしている水平の向き（指令のステップがあり、バネが残っているとき。無ければ 0）。足の運びが、蹴る足を持ち上げないため。</summary>
    private Vector2 Thrust(in FighterCommand command)
    {
        var step = command.ClampedStep;
        var flat = new Vector2(step.X, step.Z);
        return flat.LengthSquared() > 1e-8f && StepSpring > 1e-6f ? Vector2.Normalize(flat) : Vector2.Zero;
    }

    /// <summary>
    /// 脚のバネを貯める・放つ（足の運びの歩ごと、体を足の上へ運ぶ前）。<paramref name="groundY"/> は床の高さ、<paramref name="legs"/> は脚の力の倍率。
    /// </summary>
    private void StepWithLegSpring(in FighterCommand command, float groundY, float legs, float dt, float yawPush = 0f)
    {
        var t = _tuning.Footwork;
        var capacity = StepSpringCapacity;
        if (!float.IsFinite(StepSpring))
        {
            StepSpring = capacity; // 生成直後は構えて貯めてある
        }

        StepSpring = MathF.Min(StepSpring, capacity); // 脚が傷めば貯めておける分も減る
        // 脚ごとに、床に着いている脚の筋肉だけが自分のバネを縮め直す（宙にある足・蹴っている足は床を押せない）。両足が着いていれば全力、片足なら半分。
        var planted = 0f;
        var limbCount = _legParts.Length + _rearLegs.Length;
        for (var i = 0; i < limbCount; i++)
        {
            var (leg, pose) = StanceLeg(i);
            planted += !pose.Swinging && leg.Command is null && (_rearFootwork is null || !_detached.Contains(leg.Heel)) ? 1f / limbCount : 0f;
        }

        var step = command.ClampedStep;
        var share = step.Length();
        var releaseSeconds = FormValue(t.StepPushTime, FighterTuning.DynamicPunch.Footwork.StepPushTime);
        var release = 1f - MathF.Exp(-dt / MathF.Max(1e-4f, releaseSeconds));
        var pushed = share > 1e-4f && StepSpring > 1e-6f && Push(step / share, share, groundY, dt, release);
        _pushing = pushed;
        _stepDt = dt;
        if ((!pushed || _tuning.AdaptivePunchForm) && planted >= 1f && MathF.Abs(yawPush) > 1e-4f && StepSpring > 1e-6f)
        {
            // 両方に配分したときも、回旋へ使う分は踏み込み後に残った同じばねから払う。
            pushed |= PushYaw(yawPush, dt, release);
        }

        if (!pushed && planted > 0f && StepSpring < capacity)
        {
            // 仕事はスタミナから払う（疲れると縮め直すのが遅い）。
            var power = t.StepLoadPowerPerKg * SupportedMass * MathF.Max(0f, legs) * LegsVigor * planted;
            StepSpring += SpendLegsEnergy(MathF.Min(capacity - StepSpring, power * dt));
        }
    }

    /// <summary>
    /// 脚のバネを、向き <paramref name="direction"/>（水平の単位ベクトル）へ割合 <paramref name="share"/> だけ放つ。蹴るのは、その向きに対して腰より後ろにある、
    /// 床に着いた足。脚は股と母指球を結ぶ線に沿って押すので、移動の向きへの効率はその線の水平の成分で、水平の力は床の摩擦までしか出ない。
    /// <paramref name="release"/> はこの刻みで解放できるばねエネルギーの割合。
    /// </summary>
    /// <returns>床を蹴ったか（蹴れる足が無い・足が腰の真下か前にあるなら蹴らない）。</returns>
    private bool Push(Vector3 direction, float share, float groundY, float dt, float release)
    {
        var t = _tuning.Footwork;
        var pelvis = _world.GetState(Parts.Pelvis);
        Leg? pusher = null;
        var best = float.PositiveInfinity;
        for (var i = 0; i < _legParts.Length + _rearLegs.Length; i++)
        {
            var (leg, pose) = StanceLeg(i);
            if (pose.Swinging || leg.Command is not null || (_rearFootwork is not null && _detached.Contains(leg.Heel)))
            {
                continue; // 宙にある足は蹴れない
            }

            var ball = BallOnGround(leg);
            var behind = ((ball.X - pelvis.Position.X) * direction.X) + ((ball.Y - pelvis.Position.Z) * direction.Z);
            if (behind < best)
            {
                best = behind;
                pusher = leg;
            }
        }

        if (pusher is null)
        {
            return false;
        }

        // 脚の線（母指球 → 股）。移動の向きへの成分が、脚の伸びが体を押す効率（足が腰の真下なら 0、腰より前なら押せない）。
        var foot = BallOnGround(pusher);
        var hip = pelvis.Position + Vector3.Transform(pusher.PivotOnPelvis, pelvis.Orientation);
        var axis = hip - new Vector3(foot.X, groundY, foot.Y);
        var length = axis.Length();
        if (length < 1e-4f)
        {
            return false;
        }

        axis /= length;
        var along = Vector3.Dot(axis, direction);
        if (along <= 1e-3f)
        {
            return false;
        }

        var mass = SupportedMass;
        var released = StepSpring * share * release;
        var velocity = Vector3.Dot(pelvis.LinearVelocity, direction);
        var forward = MathF.Max(0f, velocity);
        // 移動の向きへ渡る運動エネルギー。脚は体が水平に動く分だけ（脚の線の水平の成分 along だけ）しか伸びられないので、この刻みに放てるのは
        // 放とうとした分の along 倍まで。伸びられなかった残りはバネに残り、体が前へ出て脚の線が寝るほど次の刻みに多く放てる（湧かない・消えない。BodyVersion 130）。
        var gain = along * released;
        var impulse = mass * (MathF.Sqrt((forward * forward) + (2f * gain / mass)) - forward);
        // 床の摩擦: 水平の力 ≤ μ × (体重 + 脚が押す力の鉛直の成分)。脚が立っているほど押し付けが増えて滑らない（μ × 鉛直 / 水平 ≥ 1 なら上限なし）。
        var horizontal = MathF.Sqrt(MathF.Max(1e-8f, 1f - (axis.Y * axis.Y)));
        var grip = 1f - (t.StepFriction * axis.Y / horizontal);
        if (grip > 1e-4f)
        {
            var limit = t.StepFriction * mass * -_world.Gravity.Y * dt / grip;
            if (impulse > limit)
            {
                // 滑って押しきれない分はバネに残る（渡した運動エネルギーから逆算）。
                var reached = forward + (limit / mass);
                gain = 0.5f * mass * ((reached * reached) - (forward * forward));
                impulse = limit;
            }
        }

        StepSpring = MathF.Max(0f, StepSpring - gain);
        StepEnergyReleased += gain;
        ApplySharedImpulse(direction * impulse);
        if (_glide is null)
        {
            Array.Clear(_swungInGlide);
        }

        _glide = direction;
        _glideCoastTime = 0f;
        return true;
    }

    // 左右の足の反力を偶力として扱い、並進力積は加えない。
    private bool PushYaw(float request, float dt, float release)
    {
        var feet = Vector2.Distance(BallOnGround(_legParts[0]), BallOnGround(_legParts[1]));
        var footwork = _tuning.Footwork;
        var pelvis = _world.GetState(Parts.Pelvis);
        var localAxis = Vector3.Transform(Vector3.UnitY, Quaternion.Conjugate(pelvis.Orientation));
        var inertia = _world.GetLocalInertiaDiagonal(Parts.Pelvis);
        var inverseInertia = Vector3.Dot(localAxis, localAxis / Vector3.Max(inertia, new Vector3(1e-4f)));
        var sign = MathF.Sign(request);
        var workSpeed = MathF.Max(0f, sign * pelvis.AngularVelocity.Y);
        var budget = StepSpring * MathF.Abs(request) * release;
        var velocityAfter = MathF.Sqrt(workSpeed * workSpeed + 2f * inverseInertia * budget);
        var fromEnergy = (velocityAfter - workSpeed) / inverseInertia;
        // 足の荷重は半分ずつと見積もり、摩擦と母指球の間隔で偶力を制限する。
        var fromGrip = footwork.StepFriction * SupportedMass * -_world.Gravity.Y * feet * 0.5f * dt;
        var impulse = MathF.Min(fromEnergy, fromGrip);
        if (impulse <= 1e-6f)
        {
            return false;
        }

        var energy = impulse * (workSpeed + 0.5f * inverseInertia * impulse);
        StepSpring = MathF.Max(0f, StepSpring - energy);
        StepEnergyReleased += energy;
        BodyTorque(Parts.Pelvis, Vector3.UnitY * (sign * impulse));
        return true;
    }

    /// <summary>
    /// 蹴り出した後の勢い（BodyVersion 130）: 体を足の上へ運ぶ加速度 <paramref name="accel"/> の、蹴った向きの成分を決める。
    /// <list type="bullet">
    /// <item>蹴っている間（脚がまだ伸びている）: 今まで通り、止める向きは <see cref="FootworkTuning.StepBrakeAccel"/> まで。</item>
    /// <item>蹴り終えて、体より前（蹴った向き）に着いた足が無い間（前の足が宙にある・後ろの足だけが着いている）: 何も止めない（体は勢いのまま進む）。
    /// 後ろに着いた足は体を後ろから押せても前から止められない。</item>
    /// <item>体より前に足が着いたら: その足が勢いを受け止め、蹴った向きの減速はちょうど <see cref="FootworkTuning.StepBrakeAccel"/>
    /// （床の摩擦が許す上限）。体を足の上へ運ぶ目標（前へ出ていく捕捉点を追う）に任せると、速い踏み込みでは止まらなかった。</item>
    /// </list>
    /// 勢いが行きたい速さ <paramref name="desired"/>（移動の指令の歩く速さ）まで落ちたら、普段の足の運びへ戻る。
    /// </summary>
    private Vector3 GlideBrake(Vector3 accel, Vector3 velocity, Vector3 desired, Vector3 pelvis)
    {
        if (_glide is not { } direction)
        {
            return accel;
        }

        var excess = Vector3.Dot(velocity, direction) - Vector3.Dot(desired, direction);
        if (excess <= 0f)
        {
            _glide = null;
            return accel;
        }

        var along = Vector3.Dot(accel, direction);
        var brake = MathF.Min(_tuning.Footwork.StepBrakeAccel, excess / MathF.Max(1e-4f, _stepDt));
        if (_pushing)
        {
            return along < -brake ? accel + (direction * (-brake - along)) : accel;
        }

        _glideCoastTime += _stepDt;

        return CatchAccel(direction, pelvis, velocity) is { } catchAccel ? accel + (direction * (-MathF.Min(catchAccel, brake) - along)) : accel - (direction * along);
    }

    /// <summary>蹴り出した後の惰性 [m/s]（水平）: 蹴った向きの速さのうち、まだ前に着いた足で受け止めていない分（足の運びが、着地までに進む分だけ先へ足を置く）。</summary>
    private Vector2 GlideCoast(Vector3 velocity)
    {
        if (_glide is not { } direction || CatchAccel(direction, _world.GetState(Parts.Pelvis).Position, velocity) is not null)
        {
            return Vector2.Zero;
        }

        var speed = MathF.Max(0f, Vector3.Dot(velocity, direction));
        return new Vector2(direction.X, direction.Z) * speed;
    }

    /// <summary>蹴り出した勢いを、体より前に着いた足が受け止めている（蹴り終えて、止まりつつある）。</summary>
    private bool GlideCaught => GlideCatchAccel is not null;

    /// <summary>蹴り出した勢いを前に着いた足が受け止めているときの、蹴った向きの減速の大きさ [m/s²]（<see cref="CatchAccel"/>。受け止めていなければ null）。</summary>
    private float? GlideCatchAccel => !_pushing && _glide is { } direction ? CatchAccel(direction, _world.GetState(Parts.Pelvis).Position, _world.GetState(Parts.Pelvis).LinearVelocity) : null;

    /// <summary>
    /// 蹴った向き <paramref name="direction"/> で、骨盤 <paramref name="pelvis"/> より前に床へ着いた足が勢いを受け止める減速 [m/s²]（受け止める足が無ければ null）。
    /// 蹴り出してから一度床を離れて着いた足（踏み出して受ける足）は、床の摩擦の上限（<see cref="FootworkTuning.StepBrakeAccel"/>、μg）で止める。構えのまま着いていた前の足は、
    /// 体がその上へ届くまでに止まれる勢い（止めるのに要る減速 v² / 2d が μg 以下: d は足までの距離）なら、その要る分（脚を支柱にして、足の上で止まる分）だけ受け止める。
    /// 越えていく勢いなら体に押されて抜けていく足で、1 歩を踏む時間（<see cref="FootworkTuning.StepTimeMax"/>）を過ぎても床を離れなかったとき（踏み出せない間: 蹴り・倒れかけ）
    /// だけ μg で受け止める。構えの前の足を勢いを問わず μg で受け止めると、ボクサーの踏み込みが蹴り終えた直後から止められ、拳に乗せる小さな蹴り
    /// （`PunchGroundDrive`）の体の勢いも消えた（ダウンが 6 試合で 11 → 4）。逆に勢いを問わず待たせると、小さな蹴りでも体が 1 歩の時間だけ止まらずに流れ、
    /// 連打で拳が遅れていった（StaminaRushTests）。
    /// </summary>
    private float? CatchAccel(Vector3 direction, Vector3 pelvis, Vector3 velocity)
    {
        var speed = MathF.Max(0f, Vector3.Dot(velocity, direction));
        var friction = _tuning.Footwork.StepBrakeAccel;
        float? best = null;
        for (var foot = 0; foot < 2; foot++)
        {
            var pose = _footwork.Pose(foot);
            _swungInGlide[foot] |= pose.Swinging;
            var ahead = ((pose.Ball.X - pelvis.X) * direction.X) + ((pose.Ball.Z - pelvis.Z) * direction.Z);
            if (pose.Swinging || ahead <= 0f)
            {
                continue;
            }

            if (_swungInGlide[foot] || _glideCoastTime > _tuning.Footwork.StepTimeMax)
            {
                return friction;
            }

            var needed = speed * speed / (2f * ahead);
            if (needed <= friction)
            {
                best = MathF.Max(best ?? 0f, needed);
            }
        }

        return best;
    }

    /// <summary>脚のバネが空いている分だけ腰が伸び上がる高さ（立つ高さの割合、正。貯めきった構えでは 0）。</summary>
    private float StepSinkShare => _tuning.Footwork.StepSink * (1f - StepCharge);
}
