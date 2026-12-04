using System.Numerics;

namespace MiniRing.Locomotion.Walker;

/// <summary>ボクシングの足運びの重心の揺らし（リズム）の向き。</summary>
public enum FootworkRhythm
{
    /// <summary>揺らさない（構えの両足の中点で止まる）。</summary>
    None,

    /// <summary>前後: 前の足と後ろの足の間で重心を踏みかえる。</summary>
    FrontBack,

    /// <summary>左右: 左右の足の間で重心を踏みかえる。</summary>
    SideToSide,
}

/// <summary>
/// ボクシングの足運びの入力（どれも目標であって位置の書き込みではない、CLAUDE.md §1.1）。
/// </summary>
/// <param name="Guard">構える: 前後・左右に開いた構えの足の形（オーソドックス: 左足が前）を取る。false なら両足をそろえた立ち方へ戻る。</param>
/// <param name="Rhythm">構えて止まっている間の重心の揺らし。</param>
/// <param name="Move">ステップの向き（体の向きの (前, 右)。長さは使わず向きだけ。0 なら動かない）。構えている間だけ。</param>
public readonly record struct FootworkInput(bool Guard, FootworkRhythm Rhythm, Vector2 Move);

/// <summary>
/// ボクシングの足運び（ユーザーの指示 2026-12-04「前後または左右に重心を踏みかえるリズム、ステップなど」）。歩行と同じ状態（停止・振り出し・両脚支持）と
/// 支えの層を使い、足をどこへ運ぶかと、重心をどこへ寄せるかの目標だけを出す。
/// <list type="bullet">
/// <item>構え: 両足の中点を保ったまま、前の足を前へ、後ろの足を後ろへ（左右は構えの幅へ）1 歩ずつ運ぶ。</item>
/// <item>送り足のステップ: 進む向きの側の足（前 = 前の足、後ろ = 後ろの足、左 = 左足、右 = 右足）を先に運び、もう一方を同じだけ寄せて構えの形へ戻す。
/// 足を上げる前に、残す足の上へ重心（捕捉点）を移し終える（支えの層の止める点 = 残す足の中心）。振り出しの間も重心は残す足の上に置き、着いた足へ次に移す。</item>
/// <item>リズム: 構えの両足の間で、重心を正弦の経路で揺らす。重心を振幅 A・角速度 Ω で揺らすのに要る圧力中心の振幅は A (1 + Ω²/ω²)（倒立振子の
/// p = x − ẍ/ω²）なので、圧力中心が両足の押せる範囲に収まる振幅に切る（速く揺らすほど重心は小さくしか動かず、足の荷重が大きく入れ替わる）。</item>
/// </list>
/// </summary>
public sealed partial class WalkController
{
    /// <summary>
    /// 予定の一歩: 運ぶ足と着地点。<c>Offset</c> があれば、着地点は上げる時にもう一方の足の今のアンカーからのずれで取り直す（先の一歩が予定より手前に着いても
    /// 構えの形を保つ。決めた時の着地点のままでは、横へ送る一歩で両足が重なりうる）。
    /// </summary>
    private readonly Queue<(int Leg, Vector3 Landing, Vector2? Offset)> _footworkSteps = new();

    private FootworkRhythm _lastRhythm;
    private bool _inGuard;
    private bool _footworkStep;
    private float _rhythmClock;

    /// <summary>
    /// 押された送り足の向き（入力が 0 から向きへ変わった時に覚える）。前の足運びが終わってから 1 回踏む（短く押したボタンを、足運びの途中でも落とさない）。
    /// </summary>
    private Vector2? _pendingMove;

    private Vector2 _lastMove;

    /// <summary>荷重を移す間の止める点（残す足の中心へ一定の速さで動かす）。null = 次に移し始める時に今の捕捉点から始める。</summary>
    private Vector2? _shiftHold;

    /// <summary>ボクシングの足運びの入力（<see cref="FootworkInput"/>）。既定は構えない。</summary>
    public FootworkInput Footwork { get; set; }

    /// <summary>構えの足の形を目標にしているか（構えの 2 歩を予定した時に変わる。運び終えたかは問わない。中断で解ける）。</summary>
    public bool InGuard => _inGuard;

    /// <summary>構えで落とした腰の深さ [m]（<see cref="WalkerTuning.FootworkCrouch"/> へ一定の速さで近づける）。</summary>
    private float _guardDrop;

    /// <summary>構えの骨盤の高さ（立つ高さから落とした深さだけ低い）。構えておらず腰も戻りきっていれば null。</summary>
    private float? GuardHeight => _inGuard || _guardDrop > 0f ? _support.StandHeight - _guardDrop : null;

    /// <summary>構えの腰の深さまで落とし終えた（構えていなければ戻し終えた）。</summary>
    private bool Crouched => _guardDrop == (_inGuard ? _tuning.FootworkCrouch : 0f);

    /// <summary>
    /// 腰の深さを、構えなら <see cref="WalkerTuning.FootworkCrouch"/> へ、構えでなければ 0 へ <see cref="WalkerTuning.FootworkCrouchSpeed"/> で動かす（毎歩）。
    /// 一度に落とすと、膝が前へ出て重心が前へ動き、捕捉点が両足の前の縁まで流れた（測り: 6 cm を一度に落として 0.15 秒で捕捉点が 3 cm 前へ、捕捉の一歩が出た）。
    /// </summary>
    private void UpdateGuardDrop(float dt)
    {
        // 押された送り足を覚える（振り出しの間に押して離しても落とさないよう、毎歩見る）。構えている間だけ。
        var move = Footwork.Move;
        if (_inGuard && move.LengthSquared() >= 1e-6f && _lastMove.LengthSquared() < 1e-6f)
        {
            _pendingMove = move;
        }

        _lastMove = move;

        // リズムの種類が変わったら、中点へ戻してから振幅を上げ直す（揺らす向きが変わると、育った振幅のずれが一度に別の軸へ跳ぶ）。
        if (Footwork.Rhythm != _lastRhythm)
        {
            _rhythmClock = 0f;
            _shiftHold = null;
            _lastRhythm = Footwork.Rhythm;
        }

        var target = _inGuard ? _tuning.FootworkCrouch : 0f;
        var step = _tuning.FootworkCrouchSpeed * dt;
        _guardDrop = MathF.Abs(target - _guardDrop) <= step ? target : _guardDrop + MathF.CopySign(step, target - _guardDrop);
    }

    /// <summary>振り出しの時間（足運びの一歩は短く低く滑らせる）。</summary>
    private float StepTime => _footworkStep ? _tuning.FootworkSwingTime : _tuning.SwingTime;

    /// <summary>足の持ち上げ量。</summary>
    private float StepClearance => _footworkStep ? _tuning.FootworkClearance : _tuning.Clearance;

    /// <summary>
    /// 支えのある間（停止・両脚支持）の足運び: 予定の一歩があれば、残す足へ荷重を移し終えたら振り出す。予定が無ければ、入力から次の予定を立てる。
    /// 足運びを進めた（または荷重を移している）なら true（歩行の判断はしない）。
    /// </summary>
    private bool UpdateFootwork(SupportReport report, bool timeReady)
    {
        if (_footworkSteps.Count == 0 && timeReady)
        {
            PlanFootwork();
        }

        if (_footworkSteps.Count == 0)
        {
            return false;
        }

        var (leg, landing) = NextFootworkStep();
        NextSwing = leg;
        if (!timeReady || !Crouched || !LiftReady(leg, landing, report))
        {
            return true;
        }

        _footworkSteps.Dequeue();
        _liftOff = _anchor[leg];
        _landing = landing;
        _liftOffObserved = false;
        _footworkStep = true;
        _pelvisHeight = null;
        Enter(WalkState.Swing, leg == 0 ? "左を運ぶ" : "右を運ぶ");
        return true;
    }

    /// <summary>次の予定の一歩（着地点はもう一方の足の今のアンカーから取り直す）。</summary>
    private (int Leg, Vector3 Landing) NextFootworkStep()
    {
        var (leg, landing, offset) = _footworkSteps.Peek();
        if (offset is { } relative && Ground(Horizontal(_anchor[1 - leg]) + relative) is { } floor)
        {
            var flat = Horizontal(_anchor[1 - leg]) + relative;
            landing = new Vector3(flat.X, floor, flat.Y);
        }

        return (leg, landing);
    }

    /// <summary>予定の足運びを捨てる（歩く・捕捉の一歩・跳ぶ・走るが始まった時と中断: 予定の着地点は世界の点なので、体が動いた後に残すと遠くの点へ運ぼうとする）。</summary>
    private void DropFootworkPlan()
    {
        _footworkSteps.Clear();
        _pendingMove = null;
        _shiftHold = null;
    }

    /// <summary>入力から次の足運びの予定（1〜2 歩）を立てる。</summary>
    private void PlanFootwork()
    {
        var input = Footwork;
        var forward = WalkerSupport.Forward(_heading);
        var right = WalkerSupport.Right(_heading);
        if (input.Guard != _inGuard)
        {
            // 構える / 戻る: 両足の中点を保って、構えの形（またはそろえた形）へ 1 歩ずつ。前の足から。
            var middle = Horizontal(0.5f * (_anchor[0] + _anchor[1]));
            var lead = _tuning.FootworkLead;
            var depth = input.Guard ? 0.5f * _tuning.FootworkStance : 0f;
            var width = 0.5f * (input.Guard ? _tuning.FootworkStanceWidth : StanceWidth);
            Vector2? leadFlat = null;
            foreach (var leg in (ReadOnlySpan<int>)[lead, 1 - lead])
            {
                var along = leg == lead ? depth : -depth;
                var flat = middle + (forward * along) + (right * (_body.Legs[leg].Side * width));
                Plan(leg, flat, leadFlat is { } f ? flat - f : null);
                leadFlat ??= flat;
            }

            _inGuard = input.Guard;
            return;
        }

        var pressed = input.Move.LengthSquared() >= 1e-6f ? input.Move : _pendingMove ?? Vector2.Zero;
        _pendingMove = null;
        if (!_inGuard || pressed.LengthSquared() < 1e-6f)
        {
            return;
        }

        // 送り足: 進む向きの側の足から。向きの成分（体の向きで）の大きい方の側で決める（前後なら前 / 後ろの足、左右なら左 / 右の足）。
        // 押し続ければ続けて踏み、短く押せば 1 回（押された時に覚えた向き）。
        var move = Vector2.Normalize(pressed);
        var direction = (forward * move.X) + (right * move.Y);
        var first = MathF.Abs(move.X) >= MathF.Abs(move.Y)
            ? (move.X > 0f ? _tuning.FootworkLead : 1 - _tuning.FootworkLead)
            : (move.Y > 0f ? 1 : 0);
        var step = direction * _tuning.FootworkStepLength;
        Plan(first, Horizontal(_anchor[first]) + step, null);
        Plan(1 - first, Horizontal(_anchor[1 - first]) + step, Horizontal(_anchor[1 - first] - _anchor[first]));
    }

    private void Plan(int leg, Vector2 flat, Vector2? offset)
    {
        if (Ground(flat) is { } floor)
        {
            _footworkSteps.Enqueue((leg, new Vector3(flat.X, floor, flat.Y), offset));
        }
    }

    /// <summary>
    /// 足 <paramref name="swing"/> を上げてよいか（動的な送り足）: 両足に体重の半分以上が乗り（両足が床にある）、振り出しの時間で捕捉点を着いた後の両足の中点
    /// （<see cref="LandingMiddle"/>）へ運ぶ圧力中心が、残す足の中に置ける（<see cref="WalkerSupport.CanSteerTo"/>）。重心を残す足の上へ移し終えるのを待たない
    /// （待つと送り足 1 回に約 2.5 秒かかった）。着いた時に捕捉点が両足の範囲の内にあるだけを条件にすると、前後に開いた構えの斜めの細い支えの縁に着き、
    /// 縁の外へ出た捕捉点は両足でも戻せず捕捉の一歩が出た（測り: 前へ送る一歩の後、捕捉点が支えの帯の中心の線から 7 cm）。
    /// </summary>
    private bool LiftReady(int swing, Vector3 landing, SupportReport report)
    {
        var total = report.Load[0] + report.Load[1];
        return total >= 0.5f * _body.Weight && _support.CanSteerTo(swing, LandingMiddle(swing, landing), _tuning.FootworkSwingTime);
    }

    /// <summary>足 <paramref name="swing"/> が <paramref name="landing"/> に着いた後の両足の中点（足裏の中心の中点。振り出しの間の止める点）。</summary>
    private Vector2 LandingMiddle(int swing, Vector3 landing) => 0.5f * (Horizontal(_anchor[1 - swing]) + Horizontal(landing));

    /// <summary>
    /// 足運びの指令（停止・両脚支持の間）: 予定の一歩があれば、残す足の中心へ荷重を移す。構えていれば両足の中点へ戻し、止まっていてリズムの入力があれば
    /// 中点のまわりのリズムの経路。どちらでもなければ null（歩行の指令のまま）。
    /// </summary>
    private SupportCommand? FootworkCommand(SupportReport report, float dt)
    {
        var left = new FootGoal(FootRole.Stance, _anchor[0]);
        var right = new FootGoal(FootRole.Stance, _anchor[1]);
        if (_footworkSteps.Count > 0)
        {
            // 一歩の予定（StepPlan）は渡さない: 予定があると支えの層は上げる足の荷重の上限を先に下げ、止める点へ運ぶための圧力中心（上げる足の側）を
            // 出せなくなる（測り: 圧力中心の指令が上げる足の外の縁に張り付いたまま、荷重は残す足へ移り、捕捉点が 0.2 秒で 4 cm しか動かなかった）。
            // 腰を落とし終えるまでは両足の中点に置いたまま。
            var (leg, landing) = NextFootworkStep();
            var (shift, velocity, _) = ShiftToward(Crouched ? ShiftTarget(1 - leg, landing) : Horizontal(0.5f * (_anchor[0] + _anchor[1])), report, dt);
            _rhythmClock = 0f;
            // 止める点が着いて動かない間も先送り（0）を渡し、支えの層に圧力中心を捕捉点からの線の上で切らせる（前後の向きで切ると、構えの斜めの細い支えで
            // 圧力中心が捕捉点の内側へ寄り、捕捉点を帯の外へ押した: 測り: 後ろへ送る一歩の後、両脚支持の 0.6 秒で捕捉点が帯の縁へ流れ、捕捉の一歩が出た）。
            return new SupportCommand(left, right, _heading, Ramp(0f, dt), shift, null, GuardHeight, HoldVelocity: velocity);
        }

        if (!_inGuard)
        {
            _rhythmClock = 0f;
            _shiftHold = null;
            return null;
        }

        // 構えて止まる: 両足の中点へ戻す（足を運んだ後は重心が最後に残した足の上にある）。着いてからリズムを始め、振幅は 1 周期かけて上げる
        // （前の足の上から、いきなり中点のまわりの経路を目標にすると、圧力中心が前の足の前の縁に張り付き、捕捉点が後ろへ流れて捕捉の一歩が出た）。
        // 中点は止まった所の両足（アンカー）から取る（今の足裏から取ると、足のわずかな揺れで毎歩動き、着いた判定が切れてリズムが始め直しになった）。
        var center = Horizontal(0.5f * (_anchor[0] + _anchor[1]));
        var rhythm = State == WalkState.Stopped && Footwork.Rhythm != FootworkRhythm.None;
        Vector2 hold, holdVelocity;
        var depth = 0f;
        if (rhythm && _rhythmClock > 0f)
        {
            (hold, holdVelocity) = (center, Vector2.Zero);
        }
        else
        {
            (hold, holdVelocity, var arrived) = ShiftToward(center, report, dt);
            rhythm &= arrived;
        }

        if (rhythm)
        {
            _rhythmClock += dt;
            var (offset, offsetVelocity, bob) = RhythmPath(center, report);
            hold += offset;
            holdVelocity += offsetVelocity;
            depth = bob;
        }
        else
        {
            _rhythmClock = 0f;
        }

        return new SupportCommand(left, right, _heading, Ramp(0f, dt), hold, null, GuardHeight - depth, HoldVelocity: holdVelocity);
    }

    /// <summary>
    /// 止める点を、前の止める点（無ければ今の捕捉点を支えの中へ寄せた所）から <paramref name="target"/> へ一定の速さ <see cref="WalkerTuning.FootworkShiftSpeed"/> で
    /// まっすぐ動かす。返す速さは支えの層の先送り。遠い点を一度に止める点にすると、圧力中心が支えの外へ出る所を前後の向きで切られ、捕捉点が弧を描いて
    /// 前後に開いた両足の支えの外へ出た（測り: 前の足へ移す間に捕捉点が前へ流れ、捕捉の一歩が出た）。
    /// </summary>
    private (Vector2 Hold, Vector2 Velocity, bool Arrived) ShiftToward(Vector2 target, SupportReport report, float dt)
    {
        _hold = null;
        var from = _shiftHold ?? _support.HoldPoint(report.Dcm);
        var toTarget = target - from;
        var stepLength = _tuning.FootworkShiftSpeed * dt;
        if (toTarget.Length() <= stepLength)
        {
            _shiftHold = target;
            return (target, Vector2.Zero, true);
        }

        _shiftHold = from + (toTarget * (stepLength / toTarget.Length()));
        return (_shiftHold.Value, toTarget * (_tuning.FootworkShiftSpeed / toTarget.Length()), false);
    }

    /// <summary>
    /// リズムの経路（両足の中点からのずれ）: 揺らす向きの単位ベクトル e へ、重心を x = A sin(Ωt) e で揺らす捕捉点の目標 ξ = x + ẋ/ω とその速さ（支えの層の
    /// 先送り）。A は望む振幅（<see cref="WalkerTuning.FootworkSway"/>）を、圧力中心の振幅 A (1 + Ω²/ω²) が両足の中心の間（縁の余裕を除く）に収まるように切り、
    /// 始めの 1 周期で 0 から上げる。
    /// 骨盤は重心が片足に乗る所（sin² の山）で <see cref="WalkerTuning.FootworkBob"/> だけ沈む（荷重の乗った脚の膝を曲げて受ける）。
    /// </summary>
    private (Vector2 Offset, Vector2 Velocity, float Depth) RhythmPath(Vector2 center, SupportReport report)
    {
        // 前後 = 後ろの足から前の足への線（構えでは斜め）、左右 = 体の向きの横。圧力中心を置ける長さは、中点からその向きの両側へ支えの押せる範囲
        // （縁の余裕を除いた両足の凸包）の縁までの短い方。前後に開いた構えの支えは斜めの細い帯で、体の向きの前後へ揺らすと帯の縁を越えた（測り: 止める点が
        // 縁の 0.1 mm 外へ出て捕捉の一歩が出た）。
        var lead = _tuning.FootworkLead;
        var stanceLine = Horizontal(_anchor[lead] - _anchor[1 - lead]);
        var axis = Footwork.Rhythm == FootworkRhythm.FrontBack && stanceLine.LengthSquared() > 1e-6f
            ? Vector2.Normalize(stanceLine)
            : WalkerSupport.Right(_heading);
        var reach = MathF.Min(Reach(center, axis), Reach(center, -axis));
        var omega = MathF.Max(report.Omega, 1e-3f);
        var rate = 2f * MathF.PI * _tuning.FootworkRhythmHz;
        var ramp = Math.Clamp(_rhythmClock * _tuning.FootworkRhythmHz, 0f, 1f);
        var amplitude = ramp * MathF.Min(_tuning.FootworkSway, reach / (1f + (rate * rate / (omega * omega))));
        var phase = rate * _rhythmClock;
        var sin = MathF.Sin(phase);
        var cos = MathF.Cos(phase);
        var offset = axis * (amplitude * (sin + (rate / omega * cos)));
        var velocity = axis * (amplitude * rate * (cos - (rate / omega * sin)));
        return (offset, velocity, ramp * _tuning.FootworkBob * sin * sin);
    }

    /// <summary>点 <paramref name="from"/>（支えの中）から向き <paramref name="direction"/> へ、支えの押せる範囲の中に留まる長さ（1 m まで、二分で探す）。</summary>
    private float Reach(Vector2 from, Vector2 direction)
    {
        bool Inside(Vector2 p) => Vector2.DistanceSquared(_support.HoldPoint(p), p) < 1e-10f;
        if (!Inside(from))
        {
            return 0f;
        }

        float lo = 0f, hi = 1f;
        for (var i = 0; i < 20; i++)
        {
            var mid = 0.5f * (lo + hi);
            if (Inside(from + (direction * mid)))
            {
                lo = mid;
            }
            else
            {
                hi = mid;
            }
        }

        return lo;
    }

    /// <summary>
    /// 足を上げる前に重心を移す先: 残す足 <paramref name="stance"/> の中心から、運ぶ足の着地点 <paramref name="landing"/> の側の押せる範囲の縁へ
    /// <see cref="WalkerTuning.FootworkShiftShare"/> だけ寄った点（既定は中心）。中心に載せて運ぶ足が届かない所は、腰を落として届かせる
    /// （<see cref="WalkerTuning.FootworkCrouch"/> と、振り出しの間の <see cref="ReachableHeight"/>）。縁まで寄せると、捕捉点の行き過ぎを押し戻す余地が無い。
    /// </summary>
    private Vector2 ShiftTarget(int stance, Vector3 landing)
    {
        var middle = StanceMiddle(stance);
        var edge = _support.CopToward(stance, Horizontal(landing));
        return middle + ((edge - middle) * _tuning.FootworkShiftShare);
    }

    /// <summary>足 <paramref name="leg"/> の押せる範囲の中で、足裏の中心に最も近い点（荷重を移す先）。</summary>
    private Vector2 StanceMiddle(int leg) => _support.CopToward(leg, Horizontal(_body.SoleCenter(leg)));
}
