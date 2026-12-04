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

    /// <summary>空中: 両足が床を離れている（跳ぶ・走る・跳び直す）。両脚を遊脚にして着地点へ運び、着いた足から支えに戻す。</summary>
    Flight,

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
    string? Event,
    float PelvisPitch = 0f,
    float LeftKnee = 0f,
    float RightKnee = 0f,
    float Lean = 0f,
    Vector3 Force = default);

/// <summary>
/// 歩行の制御（docs/plans/WALKING_CONTROLLER_PLAN.md）: どの足を・いつ・どこへ運ぶかを決める。物理・体の駆動・足の追従・接触と支持は支えの層（<see cref="WalkerSupport"/>）を使い、
/// 胴体の座標は書き換えない。操作は「前進 / 停止」の 2 つ。
/// <para>
/// 保持する値（計画書 §3）: 左右の接地アンカー・次に振り出す足（初回は左）・状態の経過時間・遊脚の開始位置と着地点・離地を観測したか。向きは歩き始めに固定し、
/// 着地点の左右は歩き始めの両足の中点から ±足の間隔/2 の 2 本の平行線に置く。
/// </para>
/// </summary>
public sealed partial class WalkController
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

    /// <summary>骨盤の高さの目標（世界の Y）。null = 立つ高さ。捕捉の一歩で腰を落とすときに置き、止まる・歩き出すときに戻す。</summary>
    private float? _pelvisHeight;

    /// <summary>捕捉の一歩の最中か、その後に両足で止まるところ（<see cref="Recovery"/> が腰の高さを置いてから、止まる・歩き出すまで）。</summary>
    private bool Capturing => _pelvisHeight is not null;

    /// <summary>前進の入力で走る（<see cref="WalkerTuning.RunSpeed"/> まで上げ、片足で蹴って跳ぶ一歩を続ける: 計画 §7.3）か、歩く（<see cref="WalkerTuning.WalkSpeed"/>、計画書の歩行）か。</summary>
    public bool Running { get; set; }

    /// <summary>前進の入力で目指す速さ [m/s]。</summary>
    private float Cruise => Running ? _tuning.RunSpeed : _tuning.WalkSpeed;

    /// <summary>両足で止まるときの止める点（捕捉点を戻す先）。null = まだ決めていない（次に止まるとき、今の捕捉点から始める）。</summary>
    private Vector2? _hold;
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
        _clock += dt;
        UpdateGuardDrop(dt);
        var start = State;
        for (var leg = 0; leg < 2; leg++)
        {
            _noContact[leg] = report.Contact[leg] ? 0f : _noContact[leg] + dt;
        }

        if (Fallen(report) && State != WalkState.Aborted)
        {
            Abort("転倒");
        }
        else if (start == WalkState.Flight)
        {
            UpdateFlight(forward, report);
        }
        else if (Thrusting)
        {
            UpdateThrust(forward, report);
        }
        else if (_jumpPending && start == WalkState.Stopped && ReadyToJump(report))
        {
            BeginJump();
        }
        else if (start is WalkState.Stopped or WalkState.DoubleSupport)
        {
            UpdateSupported(forward, report);
        }
        else if (start == WalkState.Swing)
        {
            UpdateSwing(forward, report);
        }
        else if (start == WalkState.Aborted)
        {
            // 既存の支持で両足が着いて止まれば、アンカーを取り直して停止から再開できる（計画書 §5）。
            if (report.Contact[0] && report.Contact[1] && Horizontal(report.ComVelocity).Length() <= _tuning.StopSpeed && !Fallen(report))
            {
                TakeAnchors();
                _pelvisHeight = null;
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
            r.Com, r.ComVelocity, r.Dcm, commanded.CopCommand, command.ForwardSpeed, r.PelvisTilt, commanded.Saturated, _event,
            PelvisPitch(), KneeBend(0), KneeBend(1), command.Lean, commanded.Force);
    }

    /// <summary>骨盤の前への傾き [rad]（向きに沿って前へ倒れているのが正）。</summary>
    private float PelvisPitch()
    {
        var up = Vector3.Transform(Vector3.UnitY, _body.World.GetState(_body.Pelvis).Orientation);
        var forward = WalkerSupport.Forward(_heading);
        return MathF.Atan2((up.X * forward.X) + (up.Z * forward.Y), up.Y);
    }

    /// <summary>脚 <paramref name="leg"/> の膝の曲がり [rad]（腿とすねの長軸のなす角。伸び切りで 0）。</summary>
    private float KneeBend(int leg)
    {
        var l = _body.Legs[leg];
        var thigh = Vector3.Transform(Vector3.UnitY, _body.World.GetState(l.Thigh).Orientation);
        var shin = Vector3.Transform(Vector3.UnitY, _body.World.GetState(l.Shin).Orientation);
        return MathF.Acos(Math.Clamp(Vector3.Dot(thigh, shin), -1f, 1f));
    }

    private void UpdateSupported(bool forward, SupportReport report)
    {
        // 両脚支持で支えを失う = 残す側（次の支持足）の接触が途切れた。次に振り出す足のかかとが浮いて接触が切れるのは、荷重を移し終えた後の早めの離地で、
        // 体はもう一方の足が受けている（測り: 前の足が体重の 0.9〜1 倍を受けたまま、後ろの足が 50 ms 浮いて中断した）。浮いた足は支えの層が床へ戻す。
        // 振り出しの間に支えの足の接触が途切れても中断しない（転倒の判定だけが中断する）: 捕捉の一歩で腰を落として踏み込む間、支えの足は床を蹴って
        // 一瞬浮くことがあり、体はまだ遊脚の着地で受けられる（旧い判定「旧支持足の支持を失った」は、その浮きで捕捉の一歩を中断させた）。
        if (State == WalkState.DoubleSupport && Lost(1 - NextSwing))
        {
            Abort("両脚支持中に接触を失った");
            return;
        }

        // 捕捉の一歩: 前進の入力が無くても、捕捉点が支持足の押せる範囲の外にあれば、足を捕捉点へ出して止める（押された・歩きを止めた: どの向きでも同じ）。
        // 両足を着いたまま減速するだけでは、足の縁（前は中心から 3〜4 cm）より先の捕捉点は戻らない（測り: 0.5 m/s から離すと捕捉点が新しい足の 9 cm 先で中断、
        // 立った所から 0.3 m/s 前へ押すと 1 歩も出ずに倒れた）。
        var timeReady = State == WalkState.Stopped || Elapsed >= _tuning.MinDoubleSupportTime;
        // 歩いている間（前進の入力）も、捕捉点が支えの後ろ（前へ進む向きの逆）へ出たら捕捉の一歩: 歩行の候補は前へしか置かず、後ろの捕捉点を止められない
        // （測り: 前後に開いて止まった所から歩き出し、後ろの足を前の足の横へ出した後、両足の後ろへ捕捉点が出て、両脚支持のまま後ろへ倒れた）。
        var escape = report.Dcm - _support.HoldPoint(report.Dcm);
        var behind = Vector2.Dot(escape, WalkerSupport.Forward(_heading)) < 0f;
        if ((!forward || behind) && timeReady && !_support.Holds(report.Dcm))
        {
            // 一歩と跳び直し（ホップ）を同じ外れの式で比べる: 跳び直しは、一歩の外れより足の幅の半分（足の中で圧力中心が受けられる外れ）以上よいときだけ
            // （外れが同じほどなら一歩: 跳び直しの外れの見積もりは蹴り出しと空中の足の運びを仮定で置くので、足の中で受けられる分は一歩に譲る）。
            var step = Recovery(report, null, _tuning.SwingTime);
            if (HopPlan(report) is { } hop && (step is null || hop.Miss < step.Value.Miss - _body.HeelHalf.X))
            {
                BeginHop(hop, rebound: false);
                return;
            }

            if (step is { } recovery)
            {
                StartCapture(recovery, recovery.Leg == 0 ? "左で踏み出す" : "右で踏み出す");
                return;
            }
        }

        if (!forward && !_jumpPending && UpdateFootwork(report, timeReady))
        {
            return;
        }

        if (forward && Running && timeReady)
        {
            BeginRunFromStand();
            return;
        }

        if (forward)
        {
            _pelvisHeight = null;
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
            _pelvisHeight = null;
            Enter(WalkState.Stopped, "止まった");
        }
    }

    /// <summary>捕捉の一歩（押された・止める・片足で着いた後）を始める: 荷重の移しを待たずに上げる（押された体の捕捉点は e^{ωt} で離れていき、移し終える 0.2 秒の間に届かない所へ出る）。</summary>
    private void StartCapture(CaptureStep step, string reason)
    {
        NextSwing = step.Leg;
        _liftOff = _body.SoleCenter(step.Leg) with { Y = _support.FloorY };
        _landing = step.Landing;
        _pelvisHeight = step.PelvisHeight;
        _liftOffObserved = false;
        _footworkStep = false;
        Enter(WalkState.Swing, reason);
    }

    private void UpdateSwing(bool forward, SupportReport report)
    {
        var swing = NextSwing;
        // 捕捉の一歩は、振り出しの間も毎歩、今の捕捉点と残りの時間で着地点を決め直す: 離地の時に決めた着地点のままでは、振り出しの遅れ・遊脚の反動の分だけ
        // 捕捉点が見積もりより数 cm 先へ出て、足の前の縁（中心から 3〜4 cm）を越え、止める一歩の後にもう一歩、と歩き続けた（測り: 0.5 m/s から止めて 6 cm 先）。
        // 予定の振り出しの時間を過ぎて接地を探る間（猶予）は決め直さない（足を床の上で横へ動かさない）。
        if (Capturing && Elapsed < _tuning.SwingTime && Recovery(report, swing, MathF.Max(_tuning.SwingTime - Elapsed, _tuning.MinReplanTime)) is { } again)
        {
            _landing = again.Landing;
            _pelvisHeight = again.PelvisHeight;
        }

        var weight = _body.Weight;
        var sole = _body.SoleCenter(swing);
        // 離地: 荷重が抜けた（足がもう体重を受けていない）。床の点が残っていても、つま先を床に擦ったまま運ぶ足は支えではない（測り: 構えで後ろの足を
        // 前へ寄せる一歩で、つま先が床に着いたまま 15 cm 運ばれ、左へ 12 cm 寄せる一歩でも 8 cm 運ばれて荷重は体重の 0.2〜0.8%。床の点が 0 になるのを
        // 待つと離地が返らず、着地も受けられずに中断した）。
        if (report.Load[swing] < _tuning.LiftOffLoadShare * weight
            || Vector2.Distance(WalkerSupport.Flat(sole), WalkerSupport.Flat(_liftOff)) > _tuning.TouchdownRadius)
        {
            _liftOffObserved = true;
        }

        var descending = Elapsed >= 0.5f * StepTime;
        // 一歩の向きに運び終えた割合も見る（短い一歩では、離地の所の近くまで受け入れの範囲に入り、半分運んだ所で床に触れた足を着地とした: 測り: 構えの 15 cm の
        // 一歩が 7〜8 cm で止まり、構えの前後の開きが目標の半分。範囲を一歩の長さの割合で切ると、8 cm の一歩で 2 cm になり、足が少し回って着くだけで外れた）。
        var span = WalkerSupport.Flat(_landing) - WalkerSupport.Flat(_liftOff);
        var progress = span.LengthSquared() < 1e-6f ? 1f : Vector2.Dot(WalkerSupport.Flat(sole) - WalkerSupport.Flat(_liftOff), span) / span.LengthSquared();
        var near = Vector2.Distance(WalkerSupport.Flat(sole), WalkerSupport.Flat(_landing)) <= _tuning.TouchdownRadius
            && progress >= 1f - _tuning.TouchdownSpanShare;
        // 接地 = 支えの層の「床に着いている」（荷重が足の重さを超えたか、足裏が平らに床へ着いた: SupportReport.Contact）。遊脚の足は床の高さを目標にするので、
        // 床へ押し付けず、平らに乗っても荷重が足の重さほどしか出ないことがある（測り: 足裏の 8 点が床に着いたまま荷重 0 で、接地が返らず中断した）。
        if (_liftOffObserved && descending && report.Contact[swing] && near)
        {
            // 着いた位置で足を固定する（床へ押し込み続けない）。アンカーは実接地の位置。
            _anchor[swing] = sole with { Y = _support.FloorY };
            if (Capturing)
            {
                // 捕捉の一歩・走る一歩は歩行の左右の線の外へ足を置く: 次に歩き出す左右の線を今の両足の中点に取り直す（古い線のままでは、横へ押されて
                // 0.3〜0.5 m 運んだ後に歩き出すと、候補の足が古い線の上へ戻ろうとする）。
                _lineCenter = LateralOf(0.5f * (_anchor[0] + _anchor[1]));
            }
            NextSwing = 1 - swing;
            Steps++;
            _footworkStep = false;
            Enter(WalkState.DoubleSupport, swing == 0 ? "左が着地" : "右が着地");
            return;
        }

        if (Elapsed > StepTime + _tuning.TouchdownGrace)
        {
            Abort("接地が返らない");
        }
    }

    private SupportCommand Command(bool forward, SupportReport report, float dt)
    {
        if (State == WalkState.Flight)
        {
            return FlightCommand(forward);
        }

        if (Thrusting)
        {
            return ThrustCommand(forward, report);
        }

        var command = WalkCommand(forward, report, dt);
        return AbsorbLift(command.PelvisHeight ?? _support.StandHeight) is { } absorb ? command with { LiftAcceleration = absorb } : command;
    }

    private SupportCommand WalkCommand(bool forward, SupportReport report, float dt)
    {
        if (forward || State is WalkState.Swing or WalkState.Aborted)
        {
            _hold = null;
        }

        switch (State)
        {
            case WalkState.Swing:
            {
                var swing = NextSwing;
                var target = SwingTarget();
                var stance = new FootGoal(FootRole.Stance, _anchor[1 - swing]);
                // 停止の入力は同じ更新から前進の目標を 0 に。予定の時間を過ぎて接地を待つ間（猶予）は速さを上げずに保つ（数 ms 遅れただけで 0 へ落とすと、
                // 上げ直しに 1 秒かかり、毎歩の速さが 0 と 0.6 の間を往復した）。
                var speed = Ramp(!forward ? 0f : Elapsed <= StepTime ? Cruise : _speed, dt);
                var plan = new StepPlan(swing, _landing, StepTime, MathF.Max(0f, StepTime - Elapsed));
                // 捕捉の一歩の間は、圧力中心を捕捉点に最も近い支持足の点へ（止める点 = 今の捕捉点）: 着地点の見積もり（Recovery）と同じ仮定。歩行の参照のまま
                // にすると、左右の圧力中心が足の中心に残り、捕捉点が見積もりの倍ほど横へ流れた（測り: 後ろへ 0.6 m/s の押しで 0.15 m の見積もりに 0.32 m）。
                // 足運びの一歩は、振り出しの間、着いた後の両足の中点へ捕捉点を着ける一定の圧力中心 p を毎歩の残りの時間で置き直す（上げる条件 LiftReady と同じ式）:
                // 止める点 = 今の捕捉点、先送り = ω (ξ − p) で、支えの層の CMP が p になる。止める点を中点にして追わせると、追う式の圧力中心が見積もりと違い、
                // 着いた時に捕捉点が中点から 4 cm 外れて、構えの斜めの帯の縁に止まった。
                Vector2? hold = Capturing ? report.Dcm : _footworkStep ? report.Dcm : null;
                Vector2? holdVelocity = null;
                if (_footworkStep)
                {
                    var remaining = MathF.Max(StepTime - Elapsed, _tuning.MinReplanTime);
                    holdVelocity = report.Omega * (report.Dcm - _support.SteerCop(LandingMiddle(swing, _landing), remaining));
                }
                // 足運びの一歩は、運ぶ足が着地点に届く高さまで腰を落とす（重心を残す足の上に置いたまま運ぶので、遠くへ運ぶほど腰が下がる）。
                var height = _pelvisHeight ?? (_footworkStep ? ReachableHeight(GuardHeight ?? _support.StandHeight, swing) : _inGuard ? GuardHeight : null);
                return swing == 0
                    ? new SupportCommand(target, stance, _heading, speed, hold, plan, height, HoldVelocity: holdVelocity)
                    : new SupportCommand(stance, target, _heading, speed, hold, plan, height, HoldVelocity: holdVelocity);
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
                if (!forward && !_jumpPending && FootworkCommand(report, dt) is { } footwork)
                {
                    return footwork;
                }

                var middle = _jumpPending ? _support.SupportMiddle() : Horizontal(0.5f * (_body.SoleCenter(0) + _body.SoleCenter(1)));
                if (forward && Candidate(report, forward) is { } landing)
                {
                    // 次の支持足へ荷重を移す。両脚支持（歩行中）は前進を続け、停止からの歩き始めは速さ 0 のまま移す: 両足を着いたまま前進の速さを追うと、
                    // 荷重を移し終える前に重心が前へ出て、圧力中心が足の前の縁に張り付き、左右へ移せなくなる（測り: 1 歩も出ずに 1.2 秒で前へ倒れた）。
                    // 前へ進む勢いは最初の振り出しの間に付ける（前進の速さの指令は振り出しから）。
                    // 骨盤の高さは両足が届く高さまで（止まった間と同じ）: 前後に広く開いた両足（上半身を質点に分けた体は止める一歩が 0.4 m）で立つ高さを求めると、
                    // 脚が伸び切って縦の力の指令が体重の 1.3 倍に張り付き、指令した圧力中心が出ず荷重を移せないまま止まった（測り: 止め / 再開の 2 回目が出ない）。
                    var speed = Ramp(State == WalkState.DoubleSupport ? _tuning.WalkSpeed : 0f, dt);
                    var startHeight = State == WalkState.Stopped ? ReachableHeight(_pelvisHeight ?? GuardHeight ?? _support.StandHeight) : (float?)null;
                    return new SupportCommand(left, right, _heading, speed, null, new StepPlan(NextSwing, landing, _tuning.SwingTime, null), startHeight);
                }

                // 止まる・次の一歩を始められない: 支持足を保持して減速し、両足の間に戻る。止める点は今の捕捉点（支えの中へ寄せた所）から始め、両足の中点へ
                // RecenterSpeed で寄せる: 初めから中点を止める点にすると、捕捉点が片足の上にある間（捕捉の一歩の直後）は圧力中心がその足の外の縁に張り付き、
                // 骨盤の向きを戻すモーメントの余地が無くなって骨盤が傾き続けた（測り: 後ろへ 0.3 m/s の押しの一歩の後、片足に体重を載せたまま骨盤が 0.7 秒で 18°）。
                var hold = _hold ?? _support.HoldPoint(report.Dcm);
                var toMiddle = middle - hold;
                var stepLength = _tuning.RecenterSpeed * dt;
                _hold = toMiddle.Length() <= stepLength ? middle : hold + (toMiddle * (stepLength / toMiddle.Length()));
                return new SupportCommand(left, right, _heading, Ramp(0f, dt), _hold, null, ReachableHeight(_pelvisHeight ?? GuardHeight ?? _support.StandHeight));
            }
        }
    }

    /// <summary>計画書 §4 の足先の軌道: 位置の補間（smoothstep）+ 足上げ 16 c u²(1−u)²。両端で速さ 0。予定の時間を過ぎたら着地点のまま。</summary>
    private FootGoal SwingTarget()
    {
        var time = StepTime;
        var u = Math.Clamp(Elapsed / time, 0f, 1f);
        var s = u * u * (3f - (2f * u));
        var ds = 6f * u * (1f - u) / time;
        var dds = (6f - (12f * u)) / (time * time);
        var c = StepClearance;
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

    /// <summary>
    /// 捕捉の一歩（押された・止まる）: どちらの足で・どこへ出すか。足ごとに、残す足の押せる範囲で捕捉点に最も近い所に圧力中心を置いたまま振り出しの時間が
    /// 過ぎたときの捕捉点 ξ_td = p + (ξ − p) e^{ωT}（p = その圧力中心）を求め、その近く（進む向きへ余裕、残す足の側へ周期の歩行のずれ）へ足の中心を置く。
    /// 脚の届く所まで（着地の時刻の腰から）・脚を横へ倒せる角まで切り、最後に足どうしを重ねない（残す足から、脚の側へ足の幅 + 隙間
    /// <see cref="WalkerTuning.FootClearance"/> 以上）。脚は交差させない: 捕捉点が残す足の向こう側（体重の乗った足の外）へ出たら、もう一方の足はその足の横まで
    /// しか寄れず、外れが大きく残る。それを埋めるのは軸足で蹴って空中で両足を置き直す跳び（<see cref="HopPlan"/>、同じ外れで比べる）。2 本のうち、切った後の
    /// 着地点が ξ_td に近い方（同じほどなら交互の番、さらに同じなら足の動く距離が短い方）を選ぶ。種類で分けず、どちらも同じ式の値の比べ。
    /// </summary>
    private CaptureStep? Recovery(SupportReport report, int? onlyLeg, float time)
    {
        var omega = report.Omega;
        if (omega <= 1e-3f)
        {
            return null;
        }

        var right = WalkerSupport.Right(_heading);
        var growth = MathF.Exp(omega * time);
        var velocity = Horizontal(report.ComVelocity);
        var gap = (2f * _body.HeelHalf.X) + _tuning.FootClearance;
        var reach = _tuning.MaxReach * _body.LegLength;
        var lowest = _tuning.LungeLegShare * _body.LegLength;
        (CaptureStep Step, float Travel)? best = null;
        for (var leg = 0; leg < 2; leg++)
        {
            if (onlyLeg is { } only && leg != only)
            {
                continue;
            }

            var stance = 1 - leg;
            var cop = _support.CopToward(stance, report.Dcm);
            var touchdown = cop + ((report.Dcm - cop) * growth);

            // 足は、着地の時刻の捕捉点が新しい足の内側（残す足の側）へ周期の歩行と同じずれだけ入る所へ置く: 捕捉点を足の中心や外の縁に着けると、
            // 両足を着いた後も体が新しい足の外へ流れ続け、もう一方の足は交差できないので戻せない（測り: 前へ 0.3 m/s の押しで、捕捉点が着いた足の外の縁に
            // 残り、骨盤が 25° 傾いて倒れた）。左右の捕捉点は、振り出しの間に支えの層が同じずれへ運ぶ（WalkerSupport.LateralCopForStep）。
            // 足を置く側は脚の側（交差させない）。
            var stanceFlat = Horizontal(_body.SoleCenter(stance));
            var across = Vector2.Dot(touchdown - stanceFlat, right);
            var side = _body.Legs[leg].Side;
            var inward = Dcm.LateralOffset(MathF.Abs(across), omega, _tuning.SwingTime + _tuning.MinDoubleSupportTime);
            // 進む向き（捕捉点が残す足から離れていく向き）にも、足の中で押し戻せる余裕 CaptureMargin だけ先へ置く（着地の時刻の捕捉点が足の後ろ寄りに来る。
            // 捕捉点を足の中心に着けると、前の縁は中心から 3〜4 cm しか無く、止めきれずに次の一歩、と歩き続けて速くなった）。
            var away = touchdown - cop;
            var ahead = away.LengthSquared() > 1e-8f ? Vector2.Normalize(away) * _tuning.CaptureMargin : Vector2.Zero;
            var target = touchdown + ahead + (right * (side * inward));
            var wanted = target;

            // 届く所まで: 着地の時刻の腰（今の股を重心の速さで進めた所）から、足首まで脚の長さ × MaxReach。遠ければ腰を落として届かせる（股が低いほど
            // 脚が水平に届く: 立つ高さの股（脚の 0.92 倍）では水平に 27 cm しか届かず、1 m/s の押しの捕捉点に足が届かなかった）。落とせるのは、支える脚が
            // 保てる深さ（股から足首の高さが脚の長さの LungeLegShare 倍）まで。
            var hip = _body.Chain(leg).Hip;
            var hipFlat = Horizontal(hip) + (velocity * time);
            var hipOnPelvis = _body.Legs[leg].HipOnPelvis.Y;
            var standHip = _support.StandHeight + hipOnPelvis;
            var ankleHeight = _support.AnkleFor(leg, new Vector3(target.X, _support.FloorY, target.Y), _heading).Y;
            var distance = Vector2.Distance(target, hipFlat);
            var needed = MathF.Sqrt(MathF.Max(0f, (reach * reach) - (distance * distance)));
            var hipHeight = Math.Clamp(ankleHeight + needed, ankleHeight + lowest, MathF.Max(standHip, ankleHeight + lowest));
            var horizontal = MathF.Sqrt(MathF.Max(0f, (reach * reach) - ((hipHeight - ankleHeight) * (hipHeight - ankleHeight))));
            var fromHip = target - hipFlat;
            if (fromHip.Length() > horizontal)
            {
                target = hipFlat + (fromHip * (horizontal / fromHip.Length()));
            }

            // 横は、脚の横の傾きが足首で足を平らに保てる角（MaxLegRoll）まで: 足首の内返し・外返しは弱く（底屈の 1/4）、脚を大きく横へ倒すと足が外の縁で
            // 着いて転がった（測り: 横へ 0.6 m/s の押しで 0.6 m 横へ踏み出し、両脚が 40° ずつ開いて足が縁で立ち、倒れた）。届かない分は次の歩で受ける。
            var sideways = Vector2.Dot(target - hipFlat, right);
            var sideReach = MathF.Tan(_tuning.MaxLegRoll) * (hipHeight - ankleHeight);
            if (MathF.Abs(sideways) > sideReach)
            {
                target -= right * (sideways - (MathF.Sign(sideways) * sideReach));
            }

            // 足どうしを重ねない: 残す足から左右に gap 以上（置く側へ寄せる）。
            var lateral = Vector2.Dot(target - stanceFlat, right);
            if (side * lateral < gap)
            {
                target += right * ((side * gap) - lateral);
            }

            if (Ground(target) is not { } floor)
            {
                continue;
            }

            // 外れの比べでは、次の番の脚（交互）を、足の幅の半分（足の中で圧力中心が受けられる外れ）だけ有利にする: 外れが同じほどなら交互に踏む。
            var miss = Vector2.Distance(target, wanted) - (leg == NextSwing ? _body.HeelHalf.X : 0f);
            var travel = Vector2.Distance(target, Horizontal(_body.SoleCenter(leg)));
            if (best is not { } b || miss < b.Step.Miss - 1e-3f || (MathF.Abs(miss - b.Step.Miss) <= 1e-3f && travel < b.Travel))
            {
                best = (new CaptureStep(leg, new Vector3(target.X, floor, target.Y), hipHeight - hipOnPelvis, miss), travel);
            }
        }

        return best?.Step;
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

    /// <summary>
    /// 両足で立つときの骨盤の高さ: 望む高さ <paramref name="wanted"/> を、着いている両足に脚が届く高さで切る（足を前後・左右に開いた形では、立つ高さまで
    /// 伸び上がると後ろの脚が伸び切り、膝の止めで突っ張って体を押した: 測り: 前へ 1 m/s の押しの踏み込みの後）。腰を落とせる深さより下へは下げない。
    /// </summary>
    /// <param name="wanted">望む骨盤の高さ [m]。</param>
    /// <param name="swing">振り出している足（null = 両足が着いている）。この足は今の足首でなく、着地点（<see cref="_landing"/>）に着いた時の足首へ届く高さで切る
    /// （足運びで後ろの足を、重心を前の足に残したまま後ろへ運ぶと、立った高さでは脚が 1.5 cm 届かず床に着けなかった: 測り: 前の足から 0.43 m 後ろへ）。</param>
    private float ReachableHeight(float wanted, int? swing = null)
    {
        var reach = _tuning.MaxReach * _body.LegLength;
        var pelvis = _body.World.GetState(_body.Pelvis);
        var height = wanted;
        for (var leg = 0; leg < 2; leg++)
        {
            var chain = _body.Chain(leg);
            var ankle = chain.Ankle;
            if (leg == swing)
            {
                // 着地点に平らに着いた足の足首。
                ankle = _support.AnkleFor(leg, _landing, _heading);
            }

            var flat = Vector2.Distance(Horizontal(chain.Hip), Horizontal(ankle));
            var lowest = ankle.Y + (_tuning.LungeLegShare * _body.LegLength);
            var hip = MathF.Max(lowest, ankle.Y + MathF.Sqrt(MathF.Max(0f, (reach * reach) - (flat * flat))));
            height = MathF.Min(height, hip + (pelvis.Position.Y - chain.Hip.Y));
        }

        return height;
    }

    /// <summary>足 <paramref name="leg"/> の接触が <see cref="WalkerTuning.SupportLossTime"/> 以上続けて途切れた（着いたばかりの足の跳ねは数えない）。</summary>
    private bool Lost(int leg) => _noContact[leg] >= _tuning.SupportLossTime;

    private bool Fallen(SupportReport report) =>
        report.PelvisTilt > MathF.PI / 4f || report.Com.Y - _support.FloorY < 0.5f * _body.LegLength;

    private void Abort(string reason)
    {
        // 跳ぶ仕組みの途中で倒れたら、蹴り出し・受け止めをやめる（残すと中断の後も蹴り出しの指令が続き、離地で空中へ入り直した）。
        _takeoffSpeed = 0f;
        _crouch = false;
        _absorbing = false;
        _rising = false;
        _jumpPending = false;
        DropFootworkPlan();
        _footworkStep = false;
        _inGuard = false;
        Enter(WalkState.Aborted, "中断: " + reason);
    }

    private void Enter(WalkState state, string reason)
    {
        if (state is WalkState.Swing or WalkState.Flight && !_footworkStep)
        {
            DropFootworkPlan();
        }

        if (state is WalkState.Swing or WalkState.Flight)
        {
            // 振り出し・空中の後は、止める点を今の捕捉点から動かし直す（前の止める点から動かすと、捕捉点から遠い止める点で圧力中心が縁に張り付く）。
            _shiftHold = null;
        }

        State = state;
        Elapsed = 0f;
        _event = reason;
    }

    private float LateralOf(Vector3 p) => Vector2.Dot(Horizontal(p), WalkerSupport.Right(_heading));

    private static Vector2 Horizontal(Vector3 p) => new(p.X, p.Z);
}
