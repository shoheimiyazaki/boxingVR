using System.Numerics;

namespace MiniRing.Locomotion.Walker;

/// <summary>歩行の状態（計画書 §3 の 3 状態と、中断）。</summary>
public enum WalkState
{
    /// <summary>停止: 両足を実接地位置に固定する。</summary>
    Stopped,

    /// <summary>振り出し: 支持足を固定し、遊脚だけを着地点へ運ぶ。</summary>
    Swing,

    /// <summary>両脚支持: 両足を固定し、新しく着いた足へ荷重を移す。</summary>
    DoubleSupport,

    /// <summary>中断: 歩行を止め、両足を今の位置で支えに戻す（新しい一歩は出さない）。両足が着いて止まればアンカーを取り直して停止へ。</summary>
    Aborted,
}

/// <summary>歩行の制御の 1 歩の記録（計画書 §6「状態、左右の支持、アンカー、目標と実際の足位置、胴体速度を固定更新単位で記録」）。</summary>
public readonly record struct WalkFrame(
    float Time,
    bool Forward,
    WalkState State,
    int NextSwing,
    Vector3 LeftAnchor,
    Vector3 RightAnchor,
    FootRole LeftRole,
    FootRole RightRole,
    Vector3 LeftTarget,
    Vector3 RightTarget,
    Vector3 LeftSole,
    Vector3 RightSole,
    float LeftLoad,
    float RightLoad,
    bool LeftContact,
    bool RightContact,
    Vector3 Com,
    Vector3 ComVelocity,
    Vector2 Dcm,
    Vector2 CopCommand,
    float ForwardSpeedCommand,
    float PelvisTilt,
    int Saturated,
    string? Event);

/// <summary>
/// 歩行の制御（docs/plans/WALKING_CONTROLLER_PLAN.md）: どの足を・いつ・どこへ運ぶかを決める。物理・体の駆動・足の追従・接触と支持は支えの層（<see cref="WalkerSupport"/>）を使い、
/// 胴体の座標は書き換えない。操作は「前進 / 停止」の 2 つ。
/// <para>
/// 保持する値（計画書 §3）: 左右の接地アンカー・次に振り出す足（初回は左）・状態の経過時間・遊脚の開始位置と着地点・離地を観測したか。向きは歩き始めに固定し、
/// 着地点の左右は歩き始めの両足の中点から ±足の間隔/2 の 2 本の平行線に置く。
/// </para>
/// </summary>
public sealed class WalkController
{
    private readonly WalkerBody _body;
    private readonly WalkerSupport _support;
    private readonly WalkerTuning _tuning;
    private readonly Vector3[] _anchor = new Vector3[2];
    private readonly float[] _noContact = new float[2];
    private Vector3 _liftOff;
    private Vector3 _landing;
    private bool _liftOffObserved;
    private readonly float _heading;
    private float _lineCenter;
    private float _speed;
    private string? _event;

    /// <summary>作る。両足のアンカーを今の足裏の中心から取る（計画書 §6 の 1: 左右の初期アンカー）。</summary>
    public WalkController(WalkerBody body, WalkerSupport support, WalkerTuning tuning, float heading = 0f)
    {
        _body = body ?? throw new ArgumentNullException(nameof(body));
        _support = support ?? throw new ArgumentNullException(nameof(support));
        _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
        _heading = heading;
        StanceWidth = tuning.StanceWidth ?? body.HipWidth;
        TakeAnchors();
    }

    /// <summary>今の状態。</summary>
    public WalkState State { get; private set; } = WalkState.Stopped;

    /// <summary>状態に入ってからの時間 [s]。</summary>
    public float Elapsed { get; private set; }

    /// <summary>次に振り出す足（0 = 左、1 = 右）。</summary>
    public int NextSwing { get; private set; }

    /// <summary>着地が確定した歩の数。</summary>
    public int Steps { get; private set; }

    /// <summary>左右の足の間隔 [m]。</summary>
    public float StanceWidth { get; }

    /// <summary>足 <paramref name="leg"/> の接地アンカー。</summary>
    public Vector3 Anchor(int leg) => _anchor[leg];

    /// <summary>振り出し中の着地点（保存した値）。</summary>
    public Vector3 Landing => _landing;

    /// <summary>
    /// 1 回の固定更新（計画書 §5）。<see cref="WalkerSupport.Measure"/> の後に呼び、支えの層への指令を返す（呼ぶ側が <see cref="WalkerSupport.Run"/> へ渡す）。
    /// 状態の変更は 1 回まで、変更したら経過時間を 0 に戻す。
    /// </summary>
    public SupportCommand Update(bool forward, float dt)
    {
        var report = _support.Report;
        _event = null;
        Elapsed += dt;
        var start = State;
        for (var leg = 0; leg < 2; leg++)
        {
            _noContact[leg] = report.Contact[leg] ? 0f : _noContact[leg] + dt;
        }

        if (Fallen(report) && State != WalkState.Aborted)
        {
            Abort("転倒");
        }
        else if (start == WalkState.Swing && Lost(1 - NextSwing))
        {
            Abort("旧支持足の支持を失った");
        }
        else if (start is WalkState.Stopped or WalkState.DoubleSupport)
        {
            UpdateSupported(forward, report);
        }
        else if (start == WalkState.Swing)
        {
            UpdateSwing(report);
        }
        else if (start == WalkState.Aborted)
        {
            // 既存の支持で両足が着いて止まれば、アンカーを取り直して停止から再開できる（計画書 §5）。
            if (report.Contact[0] && report.Contact[1] && Horizontal(report.ComVelocity).Length() <= _tuning.StopSpeed && !Fallen(report))
            {
                TakeAnchors();
                Enter(WalkState.Stopped, "支えに戻った");
            }
        }

        return Command(forward, report, dt);
    }

    /// <summary>
    /// 前進の速さの指令: 上げるときは <see cref="WalkerTuning.WalkAcceleration"/> の速さまで、下げるときはすぐ（計画書 §5「停止の入力は同じ更新から前進の目標を 0 に」）。
    /// </summary>
    private float Ramp(float target, float dt)
    {
        _speed = target <= _speed ? target : MathF.Min(target, _speed + (_tuning.WalkAcceleration * dt));
        return _speed;
    }

    /// <summary>直前の <see cref="Update"/> で起きたこと（状態の変更など。無ければ null）。</summary>
    public string? LastEvent => _event;

    /// <summary>今の歩の記録（物理の歩の後の測りの後に呼ぶ）。<paramref name="commanded"/> は物理の歩の前に支えの層が返した指令の側の値（指令の圧力中心・張り付いた数）。</summary>
    public WalkFrame Record(float time, bool forward, in SupportCommand command, SupportReport commanded)
    {
        ArgumentNullException.ThrowIfNull(commanded);
        var r = _support.Report;
        return new WalkFrame(time, forward, State, NextSwing, _anchor[0], _anchor[1], command.Left.Role, command.Right.Role,
            command.Left.Sole, command.Right.Sole, _body.SoleCenter(0), _body.SoleCenter(1), r.Load[0], r.Load[1], r.Contact[0], r.Contact[1],
            r.Com, r.ComVelocity, r.Dcm, commanded.CopCommand, command.ForwardSpeed, r.PelvisTilt, commanded.Saturated, _event);
    }

    private void UpdateSupported(bool forward, SupportReport report)
    {
        // 両脚支持で支えを失う = 残す側（次の支持足）の接触が途切れた。次に振り出す足のかかとが浮いて接触が切れるのは、荷重を移し終えた後の早めの離地で、
        // 体はもう一方の足が受けている（測り: 前の足が体重の 0.9〜1 倍を受けたまま、後ろの足が 50 ms 浮いて中断した）。浮いた足は支えの層が床へ戻す。
        if (State == WalkState.DoubleSupport && Lost(1 - NextSwing))
        {
            Abort("両脚支持中に接触を失った");
            return;
        }

        // 止める一歩: 前進の入力が無くても、捕捉点が支持足の押せる範囲の外にあれば、足を捕捉点へ出して止める（速さ 0 の歩: 先へ置く分 0）。
        // 前へ出る捕捉点だけを受ける（着地点は前へ・左右は決まった線の上）。横・後ろへ出た捕捉点を受ける一歩は無い（DEBT「簡略の二足の歩行」）。
        // 両足を着いたまま減速するだけでは、足の前の縁（中心から 3〜4 cm）より先の捕捉点は戻らない（測り: 0.5 m/s から離すと捕捉点が新しい足の 9 cm 先で中断）。
        if (forward || (State == WalkState.DoubleSupport && !_support.Holds(report.Dcm)))
        {
            var timeOk = State == WalkState.Stopped || Elapsed >= _tuning.MinDoubleSupportTime;
            // 次に振り出す足がもう床を離れている（早めの離地）なら、荷重の移しの条件（CanLift）を待たずに振り出す: 待つと浮いた足は支えにも一歩にもならず、
            // 体がもう一方の足の外へ流れた（測り: 後ろの足が 0.6 秒浮いたまま、捕捉点が横へ 0.5 m 出て倒れた）。
            if (timeOk && Candidate(report, forward) is { } landing
                && (Lost(NextSwing) || _support.CanLift(new StepPlan(NextSwing, landing, _tuning.SwingTime, null))))
            {
                // 振り出しの起点はアンカー。引きずられた・先に浮いた足ではアンカーと今の足がずれ、軌道の目標が起点で跳ぶ（レビューの指摘）。今の足を起点にすると
                // 止め / 再開が 1 回目の後に倒れた（ぎりぎりの所にある: docs/plans/WALKING_CONTROLLER_PLAN.md §4）ので、今はアンカーのまま。
                _liftOff = _anchor[NextSwing];
                _landing = landing;
                _liftOffObserved = false;
                if (State == WalkState.Stopped)
                {
                    // 歩き始めに向きと左右の 2 本の線を決める（両足の中点の左右の座標）。
                    _lineCenter = LateralOf(0.5f * (_anchor[0] + _anchor[1]));
                }

                Enter(WalkState.Swing, NextSwing == 0 ? "左を振り出す" : "右を振り出す");
            }

            return;
        }

        if (State == WalkState.DoubleSupport && Elapsed >= _tuning.MinDoubleSupportTime && Horizontal(report.ComVelocity).Length() <= _tuning.StopSpeed)
        {
            // 止まった所の足の位置を取り直す（荷重の抜けた後ろ足は両脚支持の間に床の上を引きずられることがある: 測り: 止める一歩の後に 22 cm）。
            TakeAnchors();
            Enter(WalkState.Stopped, "止まった");
        }
    }

    private void UpdateSwing(SupportReport report)
    {
        var swing = NextSwing;
        var weight = _body.Weight;
        if (report.Load[swing] < _tuning.LiftOffLoadShare * weight && report.GroundedPoints[swing] == 0)
        {
            _liftOffObserved = true;
        }

        var descending = Elapsed >= 0.5f * _tuning.SwingTime;
        var sole = _body.SoleCenter(swing);
        var near = Vector2.Distance(WalkerSupport.Flat(sole), WalkerSupport.Flat(_landing)) <= _tuning.TouchdownRadius;
        // 接地 = 支えの層の「床に着いている」（荷重が足の重さを超えたか、足裏が平らに床へ着いた: SupportReport.Contact）。遊脚の足は床の高さを目標にするので、
        // 床へ押し付けず、平らに乗っても荷重が足の重さほどしか出ないことがある（測り: 足裏の 8 点が床に着いたまま荷重 0 で、接地が返らず中断した）。
        if (_liftOffObserved && descending && report.Contact[swing] && near)
        {
            // 着いた位置で足を固定する（床へ押し込み続けない）。アンカーは実接地の位置。
            _anchor[swing] = sole with { Y = _support.FloorY };
            NextSwing = 1 - swing;
            Steps++;
            Enter(WalkState.DoubleSupport, swing == 0 ? "左が着地" : "右が着地");
            return;
        }

        if (Elapsed > _tuning.SwingTime + _tuning.TouchdownGrace)
        {
            Abort("接地が返らない");
        }
    }

    private SupportCommand Command(bool forward, SupportReport report, float dt)
    {
        switch (State)
        {
            case WalkState.Swing:
            {
                var swing = NextSwing;
                var target = SwingTarget();
                var stance = new FootGoal(FootRole.Stance, _anchor[1 - swing]);
                // 停止の入力は同じ更新から前進の目標を 0 に。予定の時間を過ぎて接地を待つ間（猶予）は速さを上げずに保つ（数 ms 遅れただけで 0 へ落とすと、
                // 上げ直しに 1 秒かかり、毎歩の速さが 0 と 0.6 の間を往復した）。
                var speed = Ramp(!forward ? 0f : Elapsed <= _tuning.SwingTime ? _tuning.WalkSpeed : _speed, dt);
                var plan = new StepPlan(swing, _landing, _tuning.SwingTime, MathF.Max(0f, _tuning.SwingTime - Elapsed));
                return swing == 0
                    ? new SupportCommand(target, stance, _heading, speed, null, plan)
                    : new SupportCommand(stance, target, _heading, speed, null, plan);
            }

            case WalkState.Aborted:
            {
                // 両足を今の水平の位置の床へ（浮いた足の目標を今の高さにすると、脚の重さを打ち消す静力学のまま宙に留まり、両足が着かずに停止へ戻れない）。
                var left = _body.SoleCenter(0) with { Y = _support.FloorY };
                var right = _body.SoleCenter(1) with { Y = _support.FloorY };
                return new SupportCommand(new FootGoal(FootRole.Stance, left), new FootGoal(FootRole.Stance, right),
                    _heading, Ramp(0f, dt), Horizontal(0.5f * (left + right)), null);
            }

            default:
            {
                var left = new FootGoal(FootRole.Stance, _anchor[0]);
                var right = new FootGoal(FootRole.Stance, _anchor[1]);
                // 止まる所は、今の両足の中点（アンカーでなく実際の足: 引きずられた足のアンカーの中点は足の外になり、体を支えの外へ引いて後ろへ倒した）。
                var middle = Horizontal(0.5f * (_body.SoleCenter(0) + _body.SoleCenter(1)));
                var stopping = !forward && State == WalkState.DoubleSupport && !_support.Holds(report.Dcm);
                if ((forward || stopping) && Candidate(report, forward) is { } landing)
                {
                    // 次の支持足へ荷重を移す。両脚支持（歩行中）は前進を続け、停止からの歩き始めは速さ 0 のまま移す: 両足を着いたまま前進の速さを追うと、
                    // 荷重を移し終える前に重心が前へ出て、圧力中心が足の前の縁に張り付き、左右へ移せなくなる（測り: 1 歩も出ずに 1.2 秒で前へ倒れた）。
                    // 前へ進む勢いは最初の振り出しの間に付ける（前進の速さの指令は振り出しから）。
                    var speed = Ramp(forward && State == WalkState.DoubleSupport ? _tuning.WalkSpeed : 0f, dt);
                    return new SupportCommand(left, right, _heading, speed, null, new StepPlan(NextSwing, landing, _tuning.SwingTime, null));
                }

                // 止まる・次の一歩を始められない: 支持足を保持して減速し、両足の間に戻る。
                return new SupportCommand(left, right, _heading, Ramp(0f, dt), middle, null);
            }
        }
    }

    /// <summary>計画書 §4 の足先の軌道: 位置の補間（smoothstep）+ 足上げ 16 c u²(1−u)²。両端で速さ 0。予定の時間を過ぎたら着地点のまま。</summary>
    private FootGoal SwingTarget()
    {
        var time = _tuning.SwingTime;
        var u = Math.Clamp(Elapsed / time, 0f, 1f);
        var s = u * u * (3f - (2f * u));
        var ds = 6f * u * (1f - u) / time;
        var dds = (6f - (12f * u)) / (time * time);
        var c = _tuning.Clearance;
        var h = 16f * c * u * u * (1f - u) * (1f - u);
        var dh = 32f * c * u * (1f - u) * (1f - (2f * u)) / time;
        var ddh = 32f * c * (1f - (6f * u) + (6f * u * u)) / (time * time);
        var span = _landing - _liftOff;
        var moving = u < 1f ? 1f : 0f;
        var position = _liftOff + (span * s) + (Vector3.UnitY * h);
        var velocity = moving * ((span * ds) + (Vector3.UnitY * dh));
        var acceleration = moving * ((span * dds) + (Vector3.UnitY * ddh));

        // 予定の時間を過ぎて接地を待つ間（猶予）は、着地点の真下へ一定の速さで下ろし続けて床を探る（足が床の上で止まって浮いたまま待たない）。
        var late = Elapsed - time;
        if (late > 0f)
        {
            position -= Vector3.UnitY * (_tuning.TouchdownProbeSpeed * late);
            velocity = -Vector3.UnitY * _tuning.TouchdownProbeSpeed;
        }

        return new FootGoal(FootRole.Swing, position, velocity, acceleration);
    }

    /// <summary>
    /// 着地点の候補（計画書 §4）: 振り出し中に胴体が進む距離の見積もり + 先へ置く分、左右は 2 本の平行線の上。地面照会で床に合わせ、着地の時刻の腰から届くか・
    /// 旧い支持脚が伸び切らないかを見て、前へ出しすぎなら手前へ縮めて確かめ直す。成り立たなければ null（今の支持を保つ）。
    /// </summary>
    private Vector3? Candidate(SupportReport report, bool walking)
    {
        var swing = NextSwing;
        var stance = 1 - swing;
        var side = _body.Legs[swing].Side;
        var forward = WalkerSupport.Forward(_heading);
        var right = WalkerSupport.Right(_heading);
        var com = Horizontal(report.Com);
        var speed = Vector2.Dot(Horizontal(report.ComVelocity), forward);
        var stepTime = _tuning.SwingTime + _tuning.MinDoubleSupportTime;
        var predictedTravel = Math.Clamp(speed, 0f, _tuning.WalkSpeed) * _tuning.SwingTime;
        // 先へ置く分は、この一歩の間に指令する速さで（計画書の walkSpeed を、速さの指令の上げ方 WalkAcceleration で頭打ちにした値）。止まった所からの 1 歩目に
        // 歩く速さの分だけ先へ置くと、重心が新しい足の上へ渡れず、両脚支持のまま後ろへ戻った（測り: 0.18 m 先へ着いて 1 秒後に後ろへ倒れた）。
        // 止める一歩（前進の入力が無い）は速さ 0 の歩: 先へ置く分 0、着地の時刻の捕捉点の上へ置く。
        var stepSpeed = walking ? MathF.Min(_tuning.WalkSpeed, _speed + (_tuning.WalkAcceleration * stepTime)) : 0f;
        var lead = 0.5f * stepSpeed * stepTime;

        // 捕捉点で前へ足す（計画書の式には無い）: 着地の時刻の前後の捕捉点（残す足の中心に圧力中心を置いたときの予測）が、新しい足から周期の歩行のずれ
        // b = L / (e^{ωT} − 1) の所に来る着地点より手前なら、そこまで先へ置く。この体の足は押せる範囲が足の中心から前へ 3〜4 cm しかなく、片足の間に
        // 圧力中心で速さを抑えられない。計画書の着地（重心 + 速さ × 時間 + 先へ置く分、速さは walkSpeed で頭打ち）だけでは、速くなった体の捕捉点に
        // 足が追いつかなかった（測り: 2 歩目の着地の時刻に捕捉点が新しい足の 30 cm 先、速さ 1.04 m/s）。
        var omega = _support.Report.Omega;
        var captureAhead = float.NegativeInfinity;
        if (omega > 1e-3f)
        {
            var center = Vector2.Dot(Horizontal(_body.SoleCenter(stance)), forward);
            var xi = Vector2.Dot(report.Dcm, forward);
            var touchdownXi = center + ((xi - center) * MathF.Exp(omega * _tuning.SwingTime));
            var period = MathF.Exp(omega * stepTime) - 1f;
            var offset = period > 1e-4f ? stepSpeed * stepTime / period : 0f;
            captureAhead = touchdownXi - offset - Vector2.Dot(com, forward);
        }
        var lineCenter = State == WalkState.Stopped ? LateralOf(0.5f * (_anchor[0] + _anchor[1])) : _lineCenter;
        var lateral = lineCenter + (side * 0.5f * StanceWidth);

        // 着地の時刻の腰（予測）: 今の股の点を、今の重心の水平の速さで振り出しの時間だけ進め、高さは立つ高さ。
        var hip = _body.Chain(swing).Hip;
        var hipAtLanding = Horizontal(hip) + (Horizontal(report.ComVelocity) * _tuning.SwingTime);
        var hipHeight = _support.StandHeight + _body.Legs[swing].HipOnPelvis.Y;
        var stanceAnkle = _body.Chain(stance).Ankle;
        var reach = _tuning.MaxReach * _body.LegLength;
        // 旧い支持脚は、着地までの間に伸び切ってよい（伸びた脚で体を前へ渡すのが歩行。膝を曲げたまま届く所に限ると、速く歩くほど毎歩の候補が消えた）。
        var stanceReach = _body.LegLength;
        // 今の支持で捕捉点を止められないなら、旧い支持脚の伸びでは一歩を止めない（止めれば両足のまま倒れるだけ: 測り: 体が支持足の 0.3 m 先へ出て、
        // 候補が 1 つも残らず両脚支持のまま前へ倒れた）。届く限りで最も捕捉点に近い所へ出す。
        var mustStep = !_support.Holds(report.Dcm);

        // 探す前の端は、着地の時刻の腰から脚が届く所まで（それより先は届かない: 倒れかけて捕捉点が遠いときに無駄に回さない）。
        var reachable = Vector2.Dot(hipAtLanding, forward) + reach - Vector2.Dot(com, forward);
        for (var ahead = MathF.Min(MathF.Max(predictedTravel + lead, captureAhead), reachable); ahead >= -0.5f * lead; ahead -= _tuning.ShrinkStep)
        {
            var along = Vector2.Dot(com, forward) + ahead;
            var flat = (forward * along) + (right * lateral);
            if (Ground(flat) is not { } floor)
            {
                continue;
            }

            var landing = new Vector3(flat.X, floor, flat.Y);
            var ankle = _support.AnkleFor(swing, landing, _heading);
            var hip3 = new Vector3(hipAtLanding.X, hipHeight, hipAtLanding.Y);
            var swingReach = Vector3.Distance(hip3, ankle);
            if (swingReach <= reach && (mustStep || Vector3.Distance(hip3, stanceAnkle) <= stanceReach))
            {
                return landing;
            }
        }

        return null;
    }

    /// <summary>地面照会: 水平の点の真上から下へ光線を当て、床（動かない当たり）の高さを返す。床が無ければ null。</summary>
    private float? Ground(Vector2 flat)
    {
        var from = new Vector3(flat.X, _support.FloorY + 1f, flat.Y);
        var hit = _body.World.Raycast(from, -Vector3.UnitY, 3f, includeStatics: true, includeKinematics: false, includeDynamics: false);
        return hit is { IsStatic: true } h && h.Normal.Y > 0.9f ? h.Point.Y : null;
    }

    private void TakeAnchors()
    {
        for (var leg = 0; leg < 2; leg++)
        {
            _anchor[leg] = _body.SoleCenter(leg) with { Y = _support.FloorY };
        }
    }

    /// <summary>足 <paramref name="leg"/> の接触が <see cref="WalkerTuning.SupportLossTime"/> 以上続けて途切れた（着いたばかりの足の跳ねは数えない）。</summary>
    private bool Lost(int leg) => _noContact[leg] >= _tuning.SupportLossTime;

    private bool Fallen(SupportReport report) =>
        report.PelvisTilt > MathF.PI / 4f || report.Com.Y - _support.FloorY < 0.5f * _body.LegLength;

    private void Abort(string reason)
    {
        Enter(WalkState.Aborted, "中断: " + reason);
    }

    private void Enter(WalkState state, string reason)
    {
        State = state;
        Elapsed = 0f;
        _event = reason;
    }

    private float LateralOf(Vector3 p) => Vector2.Dot(Horizontal(p), WalkerSupport.Right(_heading));

    private static Vector2 Horizontal(Vector3 p) => new(p.X, p.Z);
}
