using System.Numerics;

namespace MiniRing.Locomotion.Walker;

/// <summary>捕捉の一歩: 振り出す足・着地点・腰の高さ・外れ（着地の時刻の捕捉点が望む所からどれだけ外れるか [m]。小さいほどよい）。</summary>
internal readonly record struct CaptureStep(int Leg, Vector3 Landing, float PelvisHeight, float Miss);

/// <summary>跳び直し: 蹴る足・外れ（<see cref="CaptureStep.Miss"/> と同じ量）。</summary>
internal readonly record struct HopStep(int Push, float Miss);

/// <summary>
/// 跳ぶ・走る・跳び直す（docs/plans/WALKING_CONTROLLER_PLAN.md §7）: どれも同じ 3 つの段で書く。
/// <list type="number">
/// <item>蹴り出し: 支えの脚で、重心を上向きの決まった速さまで押し上げる（縦の加速度 = (v_to² − v²) / 2d、d は離地の高さまでの残り。下向きに動いている間は
/// v² / 2d で決まった深さに止める加速度と、下限から離地の高さまでで離地の速さになる加速度の大きい方）。体を上げるのは床の力だけ（支えの層が脚の静力学で関節トルクにする）。</item>
/// <item>空中: 支えが無いので重心は放物線（水平は等速）。両脚を遊脚にし、着地の時刻の重心の位置から決めた着地点へ足を運ぶ（足は着地の時の脚の長さに保ち、
/// 体が下りるにつれて床へ着く）。</item>
/// <item>着地: 着いた足から支えに戻し、下向きの速さを決まった深さで止める。</item>
/// </list>
/// 何のために跳ぶか（その場の跳び上がり・走る・押されて跳び直す）は入力の意図で、着地点の決め方だけが違う（体の動きの式は同じ）。
/// </summary>
public sealed partial class WalkController
{
    /// <summary>跳ぶ意図。</summary>
    private enum Bound
    {
        /// <summary>その場で跳び上がり、同じ足の形で両足で着く。</summary>
        Jump,

        /// <summary>走る: 片足で蹴り、反対の足で着く（体の傾きで速さを追う: <see cref="RunLean"/>）。</summary>
        Run,

        /// <summary>押されて跳び直す: 荷重の乗った足で蹴り、空中で両足を捕捉点へ運んで両足で着く。</summary>
        Hop,
    }

    private Bound _bound;
    private bool _jumpPending;

    /// <summary>蹴り出しの離地の上向きの速さ [m/s]。0 = 蹴り出していない。</summary>
    private float _takeoffSpeed;
    private float _takeoffHeight;

    /// <summary>蹴る脚がこの長さ（股から足首）まで伸びたら、骨盤が離地の高さに届かなくても離地する [m]。null = 骨盤の高さだけで決める。</summary>
    private float? _takeoffExtension;
    private float _lowHeight;
    private float _crouchTurn;
    private bool _crouch;
    private readonly bool[] _push = new bool[2];

    private readonly bool[] _airborne = new bool[2];

    /// <summary>両足で着く跳びで、先に床へ着いた足（もう一方が着くまで支えにする）。</summary>
    private readonly bool[] _touched = new bool[2];
    private readonly bool[] _lands = new bool[2];
    private readonly Vector3[] _flightTarget = new Vector3[2];

    /// <summary>空中の足の目標の速さ（遊脚の減衰が追う）。</summary>
    private readonly Vector3[] _flightVelocity = new Vector3[2];
    private readonly Vector2[] _shape = new Vector2[2];

    /// <summary>離地の時の股から足への水平のずれ（空中で脚をどれだけ振ったかの基準）。</summary>
    private readonly Vector2[] _takeoffReach = new Vector2[2];

    /// <summary>離地の時の足の床からの高さ（空中で着地の直前まで保つ隙間の下限）。</summary>
    private readonly float[] _takeoffClearance = new float[2];

    /// <summary>走りで、脚を振り戻し始めた時刻（その脚の離地。走り出しの最初の一歩は蹴り出しの始め）。</summary>
    private readonly float[] _recoveryStart = new float[2];

    /// <summary>振り戻しの始めの、股から足への水平のずれ。</summary>
    private readonly Vector2[] _recoveryFrom = new Vector2[2];

    /// <summary>振り戻しの始めの、足の床からの高さ [m]。</summary>
    private readonly float[] _recoveryHeight = new float[2];

    /// <summary>振り戻しの始めの骨盤の高さ [m]（体が上がった分だけ足も上げ、脚を伸ばして床を押し続けない）。</summary>
    private readonly float[] _recoveryPelvis = new float[2];

    /// <summary>蹴り出しの間に捕捉点を止める点（走りは null: 速さを追う）。</summary>
    private Vector2? _thrustHold;
    private float _landPelvis;

    private bool _absorbing;

    /// <summary>受け止めの後、立つ高さへ戻している（次の一歩か次の蹴り出しまで）。</summary>
    private bool _rising;
    private float _absorbLow;

    private float _stanceTime;
    private float _stanceStart;
    private float _clock;

    /// <summary>その場で跳ぶ（止まっているときに受け付け、次の更新から沈み込む）。</summary>
    public void Jump() => _jumpPending = true;

    private bool Thrusting => _takeoffSpeed > 0f;

    /// <summary>股から足首の高さが脚の長さの <paramref name="share"/> 倍のときの骨盤の高さ（足が平らに床に着いた形）。</summary>
    private float PelvisAtLegShare(float share)
    {
        var ankle = _support.AnkleFor(0, new Vector3(0f, _support.FloorY, 0f), _heading).Y;
        return ankle + (share * _body.LegLength) - _body.Legs[0].HipOnPelvis.Y;
    }

    /// <summary>蹴り出しを始める。<paramref name="pushLeft"/>・<paramref name="pushRight"/> は蹴る脚、<paramref name="low"/> は沈める下限、<paramref name="crouch"/> は反動の沈み込みから始めるか。</summary>
    private void BeginThrust(Bound bound, bool pushLeft, bool pushRight, float speed, float low, float takeoff, bool crouch, float? extension = null)
    {
        _takeoffExtension = extension;
        _bound = bound;
        _push[0] = pushLeft;
        _push[1] = pushRight;
        _takeoffSpeed = speed;
        _lowHeight = low;
        _takeoffHeight = takeoff;
        _crouch = crouch;
        _crouchTurn = 0.5f * (_body.World.GetState(_body.Pelvis).Position.Y + low);
        _absorbing = false;
        _rising = false;
        _stanceStart = _clock;
        // 止まる点は着地で今の捕捉点から取り直す（跳ぶ前の止まる点が残ると、足より 6 cm 前の点へ重心を運ぼうとして着地の直後に前へ流れた）。
        _hold = null;
    }

    /// <summary>止まった所から跳ぶ: 両足で、反動の沈み込みから。着地の足の形は今の両足の形（重心からの水平のずれ）。</summary>
    private void BeginJump()
    {
        DropFootworkPlan();
        _footworkStep = false;
        _jumpPending = false;
        var com = Horizontal(_support.Report.Com);
        for (var leg = 0; leg < 2; leg++)
        {
            _shape[leg] = Horizontal(_anchor[leg]) - com;
        }

        // 止める点は両足の押せる範囲の中央（構え ReadyToJump で捕捉点をここへ寄せてから沈む）。
        _thrustHold = _support.SupportMiddle();

        BeginThrust(Bound.Jump, true, true, _tuning.JumpSpeed, PelvisAtLegShare(_tuning.CrouchLegShare), PelvisAtLegShare(_tuning.TakeoffLegShare), crouch: true);
        _event = "沈み込む";
    }

    /// <summary>
    /// 跳ぶ構えができた: 止まる点が両足の押せる範囲の中央へ着き、捕捉点がそこから <see cref="WalkerTuning.JumpReadyDistance"/> の内。立った重心は足の前の縁から
    /// 2.4 cm しかなく、沈み込みの間（縦の力が体重の半分）は重心を後ろへ戻す力がほとんど出ない: 前の縁で押し上げると、圧力中心を重心より前へ置けず、
    /// 体全体の前回りの角運動量を戻せないまま跳んだ（測り: 離地で H = 8〜12 kg·m²/s）。構えの間は止まる点を中央へ寄せる（WalkCommand）。
    /// </summary>
    private bool ReadyToJump(SupportReport report)
    {
        var middle = _support.SupportMiddle();
        return _hold is { } hold && Vector2.Distance(hold, middle) < 1e-4f && Vector2.Distance(report.Dcm, middle) <= _tuning.JumpReadyDistance;
    }

    /// <summary>
    /// 跳び直し（ホップ）の見積もり: 足 p で蹴り、空中でその足を捕捉点の外へ運んで片足で着く（もう一方の足は着いてから捕捉の一歩で出す）。体重の乗った足は
    /// 上げられず、もう一方の足は交差できないので、捕捉点が体重の乗った足の外へ出ると一歩では届かない（<see cref="Recovery"/> の外れが大きい）。
    /// 蹴り出しの間 <see cref="WalkerTuning.HopThrustTime"/> は圧力中心を足 p の捕捉点に最も近い点に置いたまま捕捉点が e^{ωT} で離れ、空中 2 v_hop / g の間は
    /// 重心と捕捉点が同じ速さで流れる（空中では離れていかない）。着地点の決め方は <see cref="HopTarget"/>（空中で決め直すのと同じ式）。外れ = 着地点と
    /// 望む所の距離（一歩の外れと同じ量）。両足を蹴る足の候補にし、外れの小さい方。
    /// </summary>
    private HopStep? HopPlan(SupportReport report, int? onlyPush = null)
    {
        var omega = report.Omega;
        if (omega <= 1e-3f)
        {
            return null;
        }

        var g = MathF.Abs(_body.World.Gravity.Y);
        var xi = report.Dcm;
        var thrust = _tuning.HopThrustTime;
        var flight = 2f * _tuning.HopSpeed / g;
        var x = Horizontal(report.Com);
        var takeoffX = x + (Horizontal(report.ComVelocity) * thrust);
        HopStep? best = null;
        for (var push = 0; push < 2; push++)
        {
            if (onlyPush is { } only && push != only)
            {
                continue;
            }

            var cop = _support.CopToward(push, xi);
            var takeoffXi = cop + ((xi - cop) * MathF.Exp(omega * thrust));
            var takeoffV = omega * (takeoffXi - takeoffX);
            var landingXi = takeoffXi + (takeoffV * flight);
            var landingX = takeoffX + (takeoffV * flight);
            var (target, want) = HopTarget(push, landingX, landingXi, takeoffV, x, omega, flight);
            var miss = Vector2.Distance(target, want);
            if (best is not { } b || miss < b.Miss)
            {
                best = new HopStep(push, miss);
            }
        }

        return best;
    }

    /// <summary>
    /// 跳び直しで蹴った足 <paramref name="leg"/> の着地点: 一歩（<see cref="Recovery"/>）と同じ置き方で、着地の時刻の捕捉点 <paramref name="landingXi"/> から
    /// 流れる向きへ余裕 CaptureMargin、脚の側へ周期の歩行のずれ（もう一方の足が次に出る間隔から）。着地の時刻の股（<paramref name="landingCom"/> に今の股の
    /// 重心からのずれを足した所、高さは立つ高さ: 空中では脚の形を離地のまま保つ）から脚の届く所（MaxReach）・脚を横へ倒せる角（MaxLegRoll）で切り、
    /// 空中で足を運べる距離 <see cref="WalkerTuning.HopTravel"/>（残りの空中の時間 <paramref name="time"/> の割合）で切る。返すのは（切った着地点, 望む所）。
    /// </summary>
    private (Vector2 Target, Vector2 Want) HopTarget(int leg, Vector2 landingCom, Vector2 landingXi, Vector2 velocity, Vector2 com, float omega, float time)
    {
        var right = WalkerSupport.Right(_heading);
        var side = _body.Legs[leg].Side;
        var other = Horizontal(_body.SoleCenter(1 - leg));
        var across = Vector2.Dot(landingXi - other, right);
        var inward = Dcm.LateralOffset(MathF.Abs(across), omega, _tuning.SwingTime + _tuning.MinDoubleSupportTime);
        var ahead = velocity.LengthSquared() > 1e-8f ? Vector2.Normalize(velocity) * _tuning.CaptureMargin : Vector2.Zero;
        var want = landingXi + ahead + (right * (side * inward));

        var hip = landingCom + (Horizontal(_body.Chain(leg).Hip) - com);
        var ankleHeight = _support.AnkleFor(leg, new Vector3(want.X, _support.FloorY, want.Y), _heading).Y;
        var hipHeight = _support.StandHeight + _body.Legs[leg].HipOnPelvis.Y - ankleHeight;
        var sideReach = MathF.Tan(_tuning.MaxLegRoll) * hipHeight;
        var reach = MathF.Sqrt(MathF.Max(0f, MathF.Pow(_tuning.MaxReach * _body.LegLength, 2f) - (hipHeight * hipHeight)));
        var offset = want - hip;
        var sideways = Vector2.Dot(offset, right);
        if (MathF.Abs(sideways) > sideReach)
        {
            offset -= right * (sideways - (MathF.Sign(sideways) * sideReach));
        }

        if (offset.Length() > reach)
        {
            offset *= reach / offset.Length();
        }

        // 空中で運べるのは股に対する足の動き（体と一緒に流れる分は運ばなくてよい）: 今の股からの足のずれから、着地の股からのずれまで。
        var now = Horizontal(_body.SoleCenter(leg)) - Horizontal(_body.Chain(leg).Hip);
        var flight = 2f * _tuning.HopSpeed / MathF.Abs(_body.World.Gravity.Y);
        var travel = _tuning.HopTravel * Math.Clamp(time / flight, 0f, 1f);
        var move = offset - now;
        if (move.Length() > travel)
        {
            offset = now + (move * (travel / move.Length()));
        }

        // 足どうしを交差させない: もう一方の足から脚の側へ足の幅 + 隙間（一歩の Recovery・上げた足の Tuck と同じ）。
        var target = hip + offset;
        var lateral = Vector2.Dot(target - other, right);
        var gap = (2f * _body.HeelHalf.X) + _tuning.FootClearance;
        if (side * lateral < gap)
        {
            target += right * ((side * gap) - lateral);
        }

        return (target, want);
    }

    /// <summary>
    /// 跳び直しを始める: 蹴る足で浅く沈んで（反動）から押し上げ、もう一方の足は床から上げる。着地の直後（<paramref name="rebound"/>）は、着地で下りてくる
    /// 動きが反動になる（沈み込みを足さずに受け止めて押し返す: 走りの一歩と同じ）。
    /// </summary>
    private void BeginHop(HopStep hop, bool rebound)
    {
        DropFootworkPlan();
        _footworkStep = false;
        var y = _body.World.GetState(_body.Pelvis).Position.Y;
        BeginThrust(Bound.Hop, hop.Push == 0, hop.Push == 1, _tuning.HopSpeed, y - _tuning.HopDepth, y, crouch: !rebound);
        NextSwing = hop.Push; // 空中へ出て先に着くのは蹴った足
        _pelvisHeight = null;
        Enter(WalkState.Stopped, hop.Push == 0 ? "左で蹴って跳び直す" : "右で蹴って跳び直す");
    }

    /// <summary>
    /// 走り出す: 立った所から、次の番でない足で浅く沈んで（反動、跳び直しと同じ深さ）から蹴り、次の番の足で着く。速さの指令は蹴り出しの間に上げ始める
    /// （支えの層が圧力中心を重心の後ろへ置いて前へ倒す）。
    /// </summary>
    private void BeginRunFromStand()
    {
        DropFootworkPlan();
        _footworkStep = false;
        var y = _body.World.GetState(_body.Pelvis).Position.Y;
        var push = 1 - NextSwing;
        _stanceTime = 0f; // 支えの時間は走りの中の歩から測り直す（前の走り・跳び直しの支えの時間を持ち越さない。最初の歩は既定の RunStanceTime）
        var top = PelvisAtLegShare(_tuning.RunLegShare);
        BeginThrust(Bound.Run, push == 0, push == 1, RunTakeoffSpeed, MathF.Min(y, top) - _tuning.HopDepth, top, crouch: true, _tuning.RunLegShare * _body.LegLength);
        StartRecovery(NextSwing);
        _event = "走り出す";
    }

    /// <summary>走る一歩の離地の上向きの速さ（空中の時間 <see cref="WalkerTuning.RunFlightTime"/> = 2 v / g）。</summary>
    private float RunTakeoffSpeed => 0.5f * MathF.Abs(_body.World.Gravity.Y) * _tuning.RunFlightTime;

    /// <summary>
    /// 蹴り出しの縦の加速度: 下向きに動いている間は <see cref="_lowHeight"/> で止まる v² / 2d と、下限から離地の高さまでで離地の速さになる v_to² / 2Δ の大きい方、
    /// 上向きなら離地の高さで離地の速さになる (v_to² − v²) / 2d。
    /// 反動の沈み込みの前半は下へ落とす。
    /// </summary>
    private float ThrustLift(float y, float vy)
    {
        var g = MathF.Abs(_body.World.Gravity.Y);
        if (_crouch)
        {
            return -_tuning.CrouchAcceleration * g;
        }

        // 押し上げ: 離地の高さで離地の速さになる一定の加速度。下向きに動いている間は、下限で止まる加速度と、止まった所から押し上げる加速度の大きい方
        // （止めるだけだと、下限の近くで止める加速度が 0 へ縮み、ゆっくり沈み続けて押し上げに移らなかった: 測り: 3 cm/s で 0.8 秒沈み続けた）。
        // 下向きに動いている間の押し上げは、下限から離地の高さまでで離地の速さになる加速度（今の高さからの (v_to² + v²) / 2Δ にすると、離地の高さで着く走りの一歩
        // では Δ ≈ 0 で最大の押しになり、沈まずに 0.03 秒で蹴り終えた: 測り: 1 秒に 8 歩の小刻みな走りで、蹴る間の上下が 1.4 cm。等加速度の (v_to² − v²) / 2Δ は、
        // 走りの速さが指令から 1〜2 割ずれ、1.4 m/s 以上の走り出しで倒れた）。跳ぶ・跳び直すも同じ式: 前の (v_to² + v²) / 2Δ と比べて、その場の跳びの頂点の重心
        // 1.016 → 1.010 m・沈みの底 0.837 → 0.831 m、押しの総当たり（§7.1）の止まった本数 40 → 41/80。
        var push = ((_takeoffSpeed * _takeoffSpeed) - (vy * MathF.Abs(vy))) / (2f * MathF.Max(_takeoffHeight - y, _tuning.ThrustMinDepth));
        var a = vy < 0f
            ? MathF.Max(vy * vy / (2f * MathF.Max(y - _lowHeight, _tuning.ThrustMinDepth)), _takeoffSpeed * _takeoffSpeed / (2f * MathF.Max(_takeoffHeight - _lowHeight, _tuning.ThrustMinDepth)))
            : push;
        return Math.Clamp(a, -g, _tuning.MaxThrust * g);
    }

    /// <summary>
    /// 着地の受け止めの縦の加速度: 下向きの速さを <see cref="_absorbLow"/> で止め（v² / 2d）、止まったら立つ高さ <paramref name="height"/> へ高さの PD で
    /// 戻す。戻す加速度は ±<see cref="WalkerTuning.LandingRiseShare"/> g で切る: 高さの PD のままだと、沈んだ 10 cm を 2.5 g で押し上げ、止める側の加速度が
    /// −g を超えて（床は引けない）体が上へ抜け、両足が浮いて倒れた（測り: その場の跳びの着地の 0.15 秒後）。切るのは次の一歩か次の蹴り出しまで（頂点で
    /// 外すと、行き過ぎた数 cm を高さの PD が床の力 0 で戻そうとして弾んだ）。受け止めていなければ null。
    /// </summary>
    private float? AbsorbLift(float height)
    {
        if (!_absorbing && !_rising)
        {
            return null;
        }

        var pelvis = _body.World.GetState(_body.Pelvis);
        var vy = pelvis.LinearVelocity.Y;
        var g = MathF.Abs(_body.World.Gravity.Y);
        if (_absorbing)
        {
            if (vy < 0f)
            {
                return Math.Clamp(vy * vy / (2f * MathF.Max(pelvis.Position.Y - _absorbLow, _tuning.ThrustMinDepth)), 0f, _tuning.MaxThrust * g);
            }

            _absorbing = false;
            _rising = true;
        }

        var wz = 2f * MathF.PI * _tuning.HeightHz;
        var lift = (wz * wz * (height - pelvis.Position.Y)) - (2f * _tuning.HeightDamping * wz * vy);
        var cap = _tuning.LandingRiseShare * g;

        // 次の一歩（捕捉・歩き出し）からは支えの層の高さの PD へ（跳ぶ相の支えの式を立っている間に残さない）。止まった所では、高さの PD の加速度が切る上限の内へ
        // 収まってから渡す（続けてつながる）: 受け止めの沈みがゆっくり続いたまま止まると、止まった所で切らない PD へ渡った瞬間に沈んだ 13 cm を 4 g で押し上げ、
        // 体が浮いて一歩が出た（測り: その場の跳びの着地の 1.1 秒後）。
        if (State is WalkState.Swing || (State is WalkState.Stopped && MathF.Abs(lift) <= cap))
        {
            _rising = false;
            return null;
        }

        return Math.Clamp(lift, -cap, cap);
    }

    /// <summary>蹴り出しの間の更新: 沈み込みの切り替え・離地。走る支えで前進の入力が離されたら、蹴らずに捕捉の一歩へ。</summary>
    private void UpdateThrust(bool forward, SupportReport report)
    {
        var pelvis = _body.World.GetState(_body.Pelvis);
        var y = pelvis.Position.Y;
        var vy = pelvis.LinearVelocity.Y;
        if (_crouch && y <= _crouchTurn)
        {
            _crouch = false;
        }

        if (_bound == Bound.Run && !forward && State == WalkState.Swing && vy >= 0f && RunStop(report, NextSwing) is { } stop)
        {
            // 止める: 蹴らずに、上げている足を捕捉の一歩で着く。
            _takeoffSpeed = 0f;
            StartCapture(stop, NextSwing == 0 ? "左で止める" : "右で止める");
            return;
        }

        var pushing = false;
        var extended = false;
        var com = Horizontal(report.Com);
        for (var leg = 0; leg < 2; leg++)
        {
            pushing |= _push[leg] && !Lost(leg);
            // 重心が蹴る足を越えた後に脚がその長さまで伸びた: 斜めの脚では骨盤が離地の高さへ届く前に伸び切る（測り: 1.5 m/s の走り出しの 2 歩目で、重心が足より
            // 30 cm 前へ出ても骨盤が離地の高さに届かず、0.69 秒蹴り続けて脚が伸び切ったまま前へ倒れた）。
            // 脚が伸びている間だけ（沈む間に、立った長さの脚を「伸び切った」としない）。骨盤が上へ動いている間だけ（速い支えでは重心が前へ出るだけで脚が伸び、
            // 下向きのまま離地すると空中の時間が 0 で着地点が今の重心になる）。
            var chain = _body.Chain(leg);
            var axis = chain.Hip - chain.Ankle;
            var extending = Vector3.Dot(pelvis.LinearVelocity, axis) > 0f;
            var travel = Horizontal(report.ComVelocity);
            var past = Vector2.Dot(com - Horizontal(_anchor[leg]), travel) / MathF.Max(travel.Length(), 1e-3f);
            extended |= _push[leg] && vy > 0f && extending && _takeoffExtension is { } reach && past > 0f && axis.Length() >= reach;
        }

        // 離地: 骨盤が離地の高さに着いた（脚を伸ばし切る前に遊脚へ移し、足を体と一緒に持ち上げる）か、蹴る足が床から離れた。足が離れるまで蹴り続けると、
        // 足首で蹴る（踵を上げる）脚の伸びが無いので、伸び切った脚が足を床に残したまま重力で体が減速し、離れたのは頂点の近くだった（測り: 空中 0.03 秒）。
        if (!_crouch && ((vy > 0f && (y >= _takeoffHeight || !pushing)) || extended))
        {
            TakeOff(report);
            return;
        }

        if (_clock - _stanceStart > _tuning.FlightTimeout)
        {
            _takeoffSpeed = 0f;
            _event = "蹴り出しをやめた";
        }
    }

    private void TakeOff(SupportReport report)
    {
        _takeoffSpeed = 0f;
        _crouch = false;
        if (_bound == Bound.Run)
        {
            _stanceTime = _clock - _stanceStart;
        }

        // 着地の骨盤の高さ = 離地の骨盤の高さ: 空中では脚の長さを離地の形のまま保ち、体が下りるにつれて足が床へ着く。脚を空中で縮めない: 離地の脚は
        // ほぼ伸び切っていて、足首を股へ引き寄せる力は膝のトルクにほとんどならず（伸びた脚の特異点）、股のトルクの反作用で骨盤が回った
        // （測り: 着地の脚の伸びを 0.92 にすると、足首が目標より 5 cm 下に残ったまま股に 30〜80 N·m 掛かり続け、跳んで 0.06 秒で骨盤が前へ 2 rad/s）。
        // 受け止めは着いてから膝を曲げて行う（LandingDepth）。
        _landPelvis = _body.World.GetState(_body.Pelvis).Position.Y;
        for (var leg = 0; leg < 2; leg++)
        {
            _airborne[leg] = false;
            _touched[leg] = false;
            _takeoffReach[leg] = Horizontal(_body.SoleCenter(leg)) - Horizontal(_body.Chain(leg).Hip);
            _takeoffClearance[leg] = MathF.Max(0f, _body.SoleCenter(leg).Y - _support.FloorY);
            _lands[leg] = _bound == Bound.Jump || leg == NextSwing;
            if (_bound == Bound.Run && _push[leg])
            {
                StartRecovery(leg);
            }
        }

        Enter(WalkState.Flight, "跳んだ");
        UpdateFlightTargets(report);
    }

    /// <summary>空中の更新: 着地点を決め直し、離れた足が床に着いたら着地。</summary>
    private void UpdateFlight(bool forward, SupportReport report)
    {
        UpdateFlightTargets(report);
        var landed = new bool[2];
        var any = false;
        for (var leg = 0; leg < 2; leg++)
        {
            if (!report.Contact[leg] && report.GroundedPoints[leg] == 0)
            {
                _airborne[leg] = true;
            }

            // 着くのは着く足だけ（走り・跳び直しで蹴った後ろの足が床に触れても着地にしない: 同じ足で 2 度続けて着き、もう一方の足が空中に残った）。
            landed[leg] = _lands[leg] && _airborne[leg] && report.Contact[leg];
            any |= landed[leg];
        }

        if (_bound == Bound.Jump)
        {
            TouchDown(landed);
            if (_touched[0] && _touched[1])
            {
                return;
            }
        }
        else if (any)
        {
            Land(forward, landed);
            return;
        }

        if (Elapsed > _tuning.FlightTimeout)
        {
            Abort("着地しない");
        }
    }

    /// <summary>
    /// 両足で着く跳び: 着いた足から支えにして受け止めを始め（下向きの速さを止める）、もう一方が着いたら両足の支えへ。足は離地の形のまま下りるが、
    /// 体の小さな傾きで片方が数十 ms 先に着く。先に着いた足だけで「片足の着地」として歩き出すと、遅れた足が捕捉の一歩になって前へ流れた（測り: 右が
    /// 0.02 秒先に着き、左を 0.3 m 前へ踏み出して倒れた）。
    /// </summary>
    private void TouchDown(bool[] landed)
    {
        var pelvisY = _body.World.GetState(_body.Pelvis).Position.Y;
        for (var leg = 0; leg < 2; leg++)
        {
            if (!landed[leg] || _touched[leg])
            {
                continue;
            }

            _touched[leg] = true;
            _anchor[leg] = _body.SoleCenter(leg) with { Y = _support.FloorY };
            Steps++;
            if (!_absorbing)
            {
                _absorbing = true;
                _absorbLow = pelvisY - _tuning.LandingDepth;
            }
        }

        if (_touched[0] && _touched[1])
        {
            _pelvisHeight = null;
            _lineCenter = LateralOf(0.5f * (_anchor[0] + _anchor[1]));
            Enter(WalkState.DoubleSupport, "両足で着地");
        }
    }

    private void Land(bool forward, bool[] landed)
    {
        var pelvisY = _body.World.GetState(_body.Pelvis).Position.Y;
        for (var leg = 0; leg < 2; leg++)
        {
            if (landed[leg])
            {
                _anchor[leg] = _body.SoleCenter(leg) with { Y = _support.FloorY };
                Steps++;
            }
        }

        if (landed[0] && landed[1])
        {
            _absorbing = true;
            _absorbLow = pelvisY - _tuning.LandingDepth;
            _pelvisHeight = null;
            _lineCenter = LateralOf(0.5f * (_anchor[0] + _anchor[1]));
            Enter(WalkState.DoubleSupport, "両足で着地");
            return;
        }

        var stance = landed[0] ? 0 : 1;
        var other = 1 - stance;
        NextSwing = other;
        if (_bound == Bound.Run && Running && (forward || RunStop(_support.Report, other) is null))
        {
            // 次の一歩: 着いた足で沈んで蹴り返す（沈む深さ RunCompression、離地は走る高さ RunLegShare）。離地を着地の高さにすると、着地は離地より低い所で
            // 起きるので、歩ごとに腰が沈んでいった（測り: 5 歩で骨盤が 14 cm 下がり、脚が曲がり切って潰れた）。
            _liftOff = _body.SoleCenter(other);
            _landing = _flightTarget[other];
            _liftOffObserved = true;
            Enter(WalkState.Swing, stance == 0 ? "左で着いて蹴る" : "右で着いて蹴る");
            var top = PelvisAtLegShare(_tuning.RunLegShare);
            BeginThrust(Bound.Run, stance == 0, stance == 1, RunTakeoffSpeed, MathF.Min(pelvisY, top) - _tuning.RunCompression, MathF.Min(pelvisY, top), crouch: false, _tuning.RunLegShare * _body.LegLength);
            return;
        }

        // 片足で着いた（走りを止めた・跳び直した）: 受け止めて、もう一方の足を捕捉の一歩で着く（着地点は一歩と同じ見積もり、振り出しの間も決め直す）。
        _absorbing = true;
        _absorbLow = pelvisY - _tuning.LandingDepth;
        var step = Recovery(_support.Report, other, _tuning.SwingTime);
        // もう一方の足では捕捉点に届かない（着いた足の外へ捕捉点が出たまま: 交差はできない）なら、着いた足でもう一度跳び直す（地上の判断と同じ比べ）。
        if (HopPlan(_support.Report, stance) is { } hop && (step is null || hop.Miss < step.Value.Miss - _body.HeelHalf.X))
        {
            _absorbing = false;
            BeginHop(hop, rebound: true);
            return;
        }

        StartCapture(step ?? new CaptureStep(other, _flightTarget[other] with { Y = _support.FloorY }, _support.StandHeight, 0f), stance == 0 ? "左で着地" : "右で着地");
    }

    /// <summary>
    /// 空中の足の目標: 着地の時刻 t（骨盤が着地の高さ <see cref="_landPelvis"/> へ下りる放物線の時刻）の重心の水平の位置 x_L = x + v t から、意図ごとの着地点へ。
    /// 足は、骨盤が着地の高さより上にある分だけ床より上に保つ（脚の長さを着地の形に保ち、体が下りるにつれて床へ着く）。着かない脚は床から上げる。
    /// </summary>
    private void UpdateFlightTargets(SupportReport report)
    {
        var pelvis = _body.World.GetState(_body.Pelvis);
        var g = MathF.Abs(_body.World.Gravity.Y);
        var y = pelvis.Position.Y;
        var vy = pelvis.LinearVelocity.Y;
        var drop = y - _landPelvis;
        var disc = (vy * vy) + (2f * g * MathF.Max(0f, drop));
        var t = (vy + MathF.Sqrt(disc)) / g;
        var velocity = Horizontal(report.ComVelocity);
        var landingCom = Horizontal(report.Com) + (velocity * t);
        // 床からの隙間: 離地の時の足の高さ（少なくとも FlightClearance）を保ち、着地の FlightClearanceTime 前から 0 へ下ろす（着地の時刻に床へ着く）。
        // 骨盤が離地の高さにあるうちに跳び立つ跳び直しでは、隙間が無いと足の目標が床の高さのままで、空中で外へ運ぶ足が床を擦り、その摩擦が体全体の
        // 角運動量を足した（測り: 横へ 1 m/s の跳び直しで、離地から 0.06 秒に前後の軸まわりの角運動量が 7 → 21 kg·m²/s、骨盤が 40° 傾いた。3 cm の
        // 隙間で 7 → 12）。走りでは、後ろから振り出した足（床から上げてある: 今は振り戻しの経路で RunKneeLift）を空中の初めに床の近くへ下ろすと、前へ運ぶ間につま先が床に掛かり、
        // 足が後ろに残って前へ倒れた（測り: 7 歩目）。
        var fade = Math.Clamp(t / _tuning.FlightClearanceTime, 0f, 1f);
        // 目標の速さ（減衰が追う速さ）: 着地の時刻の重心 x_L は放物線の間は動かないので水平は 0、高さは骨盤が着地の高さより上にある間は骨盤と同じ速さで動く。
        // 世界に対して 0 にすると、跳び上がる体と一緒に昇る足を減衰が下へ押し、その反作用（股のトルク）で骨盤が回る（測り: 跳んで 0.06 秒で骨盤が前へ 2 rad/s）。
        var footVy = drop > 0f ? vy : 0f;
        var hipVelocity = new Vector3(pelvis.LinearVelocity.X, 0f, pelvis.LinearVelocity.Z);
        var forward = WalkerSupport.Forward(_heading);
        var right = WalkerSupport.Right(_heading);
        var com = Horizontal(report.Com);
        Vector2? swing = null;
        for (var leg = 0; leg < 2; leg++)
        {
            if (!_lands[leg])
            {
                continue;
            }

            Vector2 flat;
            if (_bound == Bound.Run)
            {
                flat = landingCom + RunPlacement(leg, velocity, report.Com.Y - _support.FloorY - MathF.Max(0f, drop));
            }
            else if (_bound == Bound.Hop)
            {
                // 跳び直し: 着地の時刻の捕捉点（着地の高さの倒立振子の ω で）の外へ、見積もり（HopPlan）と同じ式で。
                var comHeight = MathF.Max(0.3f, report.Com.Y - _support.FloorY - MathF.Max(0f, drop));
                var omega = MathF.Sqrt(g / comHeight);
                flat = HopTarget(leg, landingCom, landingCom + (velocity / omega), velocity, com, omega, t).Target;
            }
            else
            {
                flat = landingCom + _shape[leg];
            }

            // 離地から着地までに、この脚を股に対して振る量（もう一方の脚の振り返しに使う）。
            swing = flat - landingCom - (Horizontal(_body.Chain(leg).Hip) - com) - _takeoffReach[leg];
            var clearance = MathF.Max(_tuning.FlightClearance, _takeoffClearance[leg]);
            var footY = _support.FloorY + MathF.Max(0f, drop) + (clearance * fade);
            // 目標の高さの時間の変化（下ろす間は隙間を時間で減らす分だけ速く下ろす）。
            var lowering = fade < 1f ? clearance / _tuning.FlightClearanceTime : 0f;
            _flightTarget[leg] = new Vector3(flat.X, footY, flat.Y);
            _flightVelocity[leg] = new Vector3(0f, footVy - lowering, 0f);
        }

        for (var leg = 0; leg < 2; leg++)
        {
            if (_lands[leg])
            {
                continue;
            }

            // 着かない脚: 床から上げ、離地の形から、着く脚を振る量の逆へ振る（空中では体全体の角運動量が変わらないので、脚を股に対して振ると、その反動で
            // 骨盤が逆へ回る: 測り: 横へ 1 m/s の跳び直しで、着く右足を外へ、上げた左足を股の真下へ、と両足を同じ向きへ振り、空中で骨盤が 0.2 秒に 43° 回った）。
            // 両脚の慣性は同じなので、逆へ同じだけ振れば打ち消す。交差はさせない（Tuck）。
            if (_bound == Bound.Run)
            {
                // 走り: 蹴り終えた脚は、着地の脚の振りに関わらず振り戻しの経路で前へ（両脚は空中で逆へ振れ、反動は打ち消し合う）。
                var recovery = RecoveryGoal(leg);
                _flightTarget[leg] = recovery.Sole;
                _flightVelocity[leg] = recovery.Velocity;
                continue;
            }

            var tuck = Tuck(leg, _takeoffReach[leg] - (swing ?? Vector2.Zero));
            _flightTarget[leg] = tuck;
            _flightVelocity[leg] = hipVelocity;
        }
    }

    /// <summary>
    /// 走りを止める捕捉の一歩（足 <paramref name="leg"/> で）: 速さが <see cref="WalkerTuning.RunStopSpeed"/> 以下で、一歩で捕捉点に届く（外れが足の幅の半分以内）なら、
    /// その一歩。そうでなければ null で、走り続けて
    /// 速さの指令 0 の傾き（後ろへ倒す）で速さを落とす（入力を離した瞬間に 1.2 m/s のまま捕捉の一歩へ移ると、高く上げた脚を前の捕捉点まで下ろしきれず倒れた）。
    /// </summary>
    private CaptureStep? RunStop(SupportReport report, int leg) =>
        Horizontal(report.ComVelocity).Length() <= _tuning.RunStopSpeed && Recovery(report, leg, _tuning.SwingTime) is { } stop && stop.Miss <= _body.HeelHalf.X ? stop : null;

    /// <summary>
    /// 走りの体の傾き [rad]（前が正）: 速さの誤差から望む加速度 a = <see cref="WalkerTuning.RunLeanGain"/> (v_des − v) を決め、それを重心を通る床の力で出す
    /// 傾き θ = atan(a / g)（±<see cref="WalkerTuning.RunMaxLean"/>）。重心を通る力の線が鉛直から θ 傾くと、水平の力 = 縦の力 × tan θ で、支えの間の縦の力の
    /// 平均は体重なので、歩をならした加速度が a になる。速さは傾きで決まる: 走り出しは大きく前へ倒れ、速さに着くにつれて起き、止めるときは後ろへ倒れる。
    /// 一定の速さで傾きが 0 になるのは、空気の抵抗の無い床の上で、速さを保つのに要る水平の力が 0 だから。
    /// </summary>
    private float RunLean(SupportReport report, Vector2 direction, float target)
    {
        var g = MathF.Abs(_body.World.Gravity.Y);
        var v = Vector2.Dot(Horizontal(report.ComVelocity), direction);
        return Math.Clamp(MathF.Atan(_tuning.RunLeanGain * (target - v) / g), -_tuning.RunMaxLean, _tuning.RunMaxLean);
    }

    /// <summary>
    /// 走る一歩の着地点（着地の時刻の重心から、<paramref name="height"/> は着地の時刻の重心の床からの高さ）: 支えの間の力の線の傾きの平均が、傾きの指令
    /// <see cref="RunLean"/> になる所。支えの間に重心は足の上を v T_s 渡るので、足を中立の点 v T_s / 2（力の線の傾きの平均が 0）から h tan θ だけ手前に着くと、
    /// 平均で θ だけ前へ傾いた力の線で押す（Raibert の足の置き方の帰還 K (v − v_des) と同じ形で、K = h × <see cref="WalkerTuning.RunLeanGain"/> / g）。
    /// 左右も同じ式で、横の速さの目標は 0。脚の側へ間隔の半分を足す。
    /// </summary>
    private Vector2 RunPlacement(int leg, Vector2 velocity, float height)
    {
        var forward = WalkerSupport.Forward(_heading);
        var right = WalkerSupport.Right(_heading);
        var stanceTime = _stanceTime > 0f ? _stanceTime : _tuning.RunStanceTime;
        var vf = Vector2.Dot(velocity, forward);
        var vr = Vector2.Dot(velocity, right);
        var report = _support.Report;
        var along = (0.5f * vf * stanceTime) - (height * MathF.Tan(RunLean(report, forward, _speed)));
        var across = (_body.Legs[leg].Side * 0.5f * _tuning.RunStepWidth) + (0.5f * vr * stanceTime) - (height * MathF.Tan(RunLean(report, right, 0f)));
        return (forward * along) + (right * across);
    }

    /// <summary>空中の指令: 両脚を遊脚にして着地点へ。床の力は無い（支えの層は遊脚だけを動かす）。走りの速さの指令は空中でも入力から取り直す（離した歩から後ろへ傾ける）。</summary>
    private SupportCommand FlightCommand(bool forward)
    {
        _speed = _bound == Bound.Run && forward ? _tuning.RunSpeed : 0f;
        var goals = new FootGoal[2];
        for (var leg = 0; leg < 2; leg++)
        {
            goals[leg] = _touched[leg] ? new FootGoal(FootRole.Stance, _anchor[leg]) : new FootGoal(FootRole.Swing, _flightTarget[leg], _flightVelocity[leg]);
        }

        // 先に着いた足があれば受け止める（AbsorbLift）。着いていなければ床の力は無い。
        var lift = AbsorbLift(_support.StandHeight) ?? 0f;
        var lean = _bound == Bound.Run ? RunLean(_support.Report, WalkerSupport.Forward(_heading), _speed) : 0f;
        return new SupportCommand(goals[0], goals[1], _heading, _speed, null, null, null, lift, Lean: lean);
    }

    /// <summary>
    /// 蹴り出しの間の指令: 蹴る脚は支え、蹴らない脚は床から上げる。縦は <see cref="ThrustLift"/>。水平は、走るなら速さを追い（捕捉点の参照を前へ運ぶ）、
    /// その場の跳び上がりなら構えで決めた点（両足の押せる範囲の中央）に捕捉点を止める。
    /// </summary>
    private SupportCommand ThrustCommand(bool forward, SupportReport report)
    {
        var pelvis = _body.World.GetState(_body.Pelvis);
        var lift = ThrustLift(pelvis.Position.Y, pelvis.LinearVelocity.Y);
        // 蹴らない足: 走りでは膝を畳んで前へ振る経路（RecoveryGoal）、跳ぶ・跳び直すでは股の真下で床から上げる。
        var goals = new FootGoal[2];
        for (var leg = 0; leg < 2; leg++)
        {
            goals[leg] = _push[leg]
                ? new FootGoal(FootRole.Stance, _anchor[leg])
                : _bound == Bound.Run
                    ? RecoveryGoal(leg)
                    : new FootGoal(FootRole.Swing, Tuck(leg, Vector2.Zero));
        }

        // 速さの指令は走るなら走る速さ、跳ぶなら 0（跳ぶ・跳び直すは止める点を追うので使わない）。どれだけ速く着くかは傾きの上限が決める。
        _speed = _bound == Bound.Run && forward ? _tuning.RunSpeed : 0f;
        var lean = _bound == Bound.Run ? RunLean(report, WalkerSupport.Forward(_heading), _speed) : 0f;
        // 走りは速さを追い、跳び直しは止める点 = 今の捕捉点（捕捉の一歩と同じ: 圧力中心を捕捉点に最も近い蹴る足の点へ、離れていくのを遅らせる）、
        // その場の跳びは構えで決めた点。
        var hold = _bound switch
        {
            Bound.Run => (Vector2?)null,
            Bound.Hop => report.Dcm,
            _ => _thrustHold,
        };
        // 走りは蹴る向き（床の力の線）と体（骨盤）を同じ傾きにそろえる。
        return _bound == Bound.Run
            ? new SupportCommand(goals[0], goals[1], _heading, _speed, hold, null, null, lift, Lean: lean, ForceLean: lean)
            : new SupportCommand(goals[0], goals[1], _heading, _speed, hold, null, null, lift);
    }

    /// <summary>
    /// 床から上げておく足の目標: 股の真下（から <paramref name="offset"/>）で床から <see cref="WalkerTuning.RunTuck"/>。もう一方の足から脚の側へ足の幅 + 隙間より内へは寄せない（交差させない:
    /// 横へ押されて体が蹴る足の上へ流れると、股の真下は蹴る足の向こう側になり、上げた足が蹴る足を越えた）。
    /// </summary>
    private Vector3 Tuck(int leg, Vector2 offset) => Tuck(leg, offset, _tuning.RunTuck);

    /// <summary><see cref="Tuck(int, Vector2)"/> の、床からの高さ <paramref name="height"/> [m] を選ぶ形。</summary>
    private Vector3 Tuck(int leg, Vector2 offset, float height)
    {
        var right = WalkerSupport.Right(_heading);
        var side = _body.Legs[leg].Side;
        var flat = Horizontal(_body.Chain(leg).Hip) + offset;
        var other = Horizontal(_body.SoleCenter(1 - leg));
        var lateral = Vector2.Dot(flat - other, right);
        var gap = (2f * _body.HeelHalf.X) + _tuning.FootClearance;
        if (side * lateral < gap)
        {
            flat += right * ((side * gap) - lateral);
        }

        return new Vector3(flat.X, _support.FloorY + height, flat.Y);
    }

    /// <summary>脚 <paramref name="leg"/> の振り戻しを今から始める（今の足の位置から）。</summary>
    private void StartRecovery(int leg)
    {
        _recoveryStart[leg] = _clock;
        _recoveryFrom[leg] = Horizontal(_body.SoleCenter(leg)) - Horizontal(_body.Chain(leg).Hip);
        _recoveryHeight[leg] = MathF.Max(0f, _body.SoleCenter(leg).Y - _support.FloorY);
        _recoveryPelvis[leg] = _body.World.GetState(_body.Pelvis).Position.Y;
    }

    /// <summary>
    /// 走りの脚の振り戻し（蹴り終えた離地から、もう一方の脚の支えの終わりまで）: かかとを先に引き上げ（振り戻しの時間の前半 <see cref="WalkerTuning.RunHeelPhase"/>
    /// で足を床から <see cref="WalkerTuning.RunKneeLift"/> へ。股の真下より後ろにある足を上げるので膝が深く畳まれ、脚の股まわりの慣性が小さくなる）、
    /// 続けて足を股の前 <see cref="WalkerTuning.RunKneeReach"/> へ運ぶ（高いまま前へ出すので腿が前へ上がる: 膝を高く振り上げる形）。経路は滑らかな 3 次
    /// （始めと終わりの速さ 0）で、目標の速さ（遊脚の減衰が追う）は体の速さ + 経路の速さ: 減衰が脚の持つ運動量を止めない（世界に対して 0 にすると、走る体に
    /// 引かれる脚を後ろへ引き、その反作用で骨盤が後ろへ反った）。着く番の空中で、この高い所から着地点へ下ろす（<see cref="UpdateFlightTargets"/>）。
    /// </summary>
    private FootGoal RecoveryGoal(int leg)
    {
        var stanceTime = _stanceTime > 0f ? _stanceTime : _tuning.RunStanceTime;
        var period = _tuning.RunFlightTime + stanceTime;
        var elapsed = _clock - _recoveryStart[leg];
        var forward = WalkerSupport.Forward(_heading);
        var from = _recoveryFrom[leg];
        var to = from + (forward * (_tuning.RunKneeReach - Vector2.Dot(from, forward)));
        var (along, alongRate) = SmoothStep(elapsed, period);
        var (rise, riseRate) = SmoothStep(elapsed, _tuning.RunHeelPhase * period);
        // 骨盤が振り戻しの始めより上にある間は、その分だけ足も上げる（脚の長さを伸ばさない: 床の高さの目標のままだと、蹴り終えて昇る体に合わせて脚を伸ばし、
        // 離地の後も 0.025 秒、体重の 2 倍で床を押し続けた）。
        var pelvisState = _body.World.GetState(_body.Pelvis);
        var raised = pelvisState.Position.Y - _recoveryPelvis[leg];
        var height = _recoveryHeight[leg] + ((_tuning.RunKneeLift - _recoveryHeight[leg]) * rise) + MathF.Max(0f, raised);
        var sole = Tuck(leg, from + ((to - from) * along), height);
        var pelvis = pelvisState.LinearVelocity;
        var path = (to - from) * alongRate;
        var velocity = new Vector3(pelvis.X + path.X, ((_tuning.RunKneeLift - _recoveryHeight[leg]) * riseRate) + (raised > 0f ? pelvis.Y : 0f), pelvis.Z + path.Y);
        return new FootGoal(FootRole.Swing, sole, velocity);
    }

    /// <summary>時刻 <paramref name="time"/> の、長さ <paramref name="duration"/> の滑らかな 3 次 u²(3 − 2u)（0 → 1）とその時間の変化。</summary>
    private static (float Value, float Rate) SmoothStep(float time, float duration)
    {
        var u = Math.Clamp(time / MathF.Max(duration, 1e-3f), 0f, 1f);
        return (u * u * (3f - (2f * u)), u < 1f ? 6f * u * (1f - u) / MathF.Max(duration, 1e-3f) : 0f);
    }
}
