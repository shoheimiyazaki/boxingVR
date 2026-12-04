using System.Numerics;

namespace MiniRing.Locomotion.Walker;

/// <summary>足の役。</summary>
public enum FootRole
{
    /// <summary>支持: 床に着いた足で体を支える（足は床の力の配りと脚の静力学で駆動し、位置の指令は持たない）。</summary>
    Stance,

    /// <summary>遊脚: 足首を目標の位置へ運ぶ。</summary>
    Swing,
}

/// <summary>足 1 本の指令。位置は足裏の中心（床の上の点）で言う（足首の点への換算は支えの層が足の形から行う）。</summary>
/// <param name="Role">役。</param>
/// <param name="Sole">支持: 固定の接地アンカー（記録と、浮いたときに戻す位置）。遊脚: 足裏の中心の目標。</param>
/// <param name="Velocity">遊脚の目標の速さ。</param>
/// <param name="Acceleration">遊脚の目標の加速度。</param>
public readonly record struct FootGoal(FootRole Role, Vector3 Sole, Vector3 Velocity = default, Vector3 Acceleration = default);

/// <summary>次に運ぶ（または運んでいる）足の予定。支えの層は、左右の捕捉点をこの一歩に合わせて動かす。</summary>
/// <param name="SwingLeg">運ぶ足（0 = 左、1 = 右）。</param>
/// <param name="Landing">着地点（足裏の中心、床の上）。</param>
/// <param name="SwingTime">振り出しの時間 [s]。</param>
/// <param name="TimeLeft">着地までの残り時間 [s]。null = まだ離地していない（両脚支持で、残す足へ荷重を移している）。</param>
public readonly record struct StepPlan(int SwingLeg, Vector3 Landing, float SwingTime, float? TimeLeft);

/// <summary>支えの層への指令（歩行の制御 → 支えの層）。</summary>
/// <param name="Left">左足。</param>
/// <param name="Right">右足。</param>
/// <param name="Heading">体の向き [rad]（+Z から +X へ回る角。0 = +Z）。</param>
/// <param name="ForwardSpeed">胴体の前進の目標速度 [m/s]（向きに沿って）。</param>
/// <param name="Hold">止まる点（捕捉点をここへ戻す）。null なら前後は速さを追い、左右は一歩の予定に合わせる。</param>
/// <param name="Plan">一歩の予定（無ければ左右も止まる点か支えの中心へ戻す）。</param>
/// <param name="PelvisHeight">骨盤の剛体の原点の高さの目標（世界の Y）。null = 立つ高さ <see cref="WalkerSupport.StandHeight"/>。</param>
/// <param name="LiftAcceleration">
/// 重心の上向きの加速度の指令 [m/s²]（重力の打ち消しに足す分）。null = 骨盤の高さの PD。蹴り出し（跳ぶ・走る）と着地の受け止めで、高さの PD の代わりに使う
/// （床の縦の力 = 質量 × (g + これ)。床は引けないので 0 より下へは出さない）。
/// </param>
/// <param name="HoldVelocity">止める点の動く速さ [m/s]（止める点を経路で動かすときの先送り。null = 止まった点）。</param>
/// <param name="Lean">骨盤（上半身の質点ごと）の前への傾きの目標 [rad]（向きに沿って前へ倒す向きが正。0 = 直立）。</param>
/// <param name="ForceLean">
/// 床の力の線の前への傾き [rad]（水平の前後の力 = 縦の力 × tan、力の線は重心を通す）。null = 前後は速さ（<paramref name="ForwardSpeed"/>）か止める点を追う。
/// 走りの蹴り出しで、蹴る向きを体の傾きにそろえるのに使う。
/// </param>
public readonly record struct SupportCommand(FootGoal Left, FootGoal Right, float Heading, float ForwardSpeed, Vector2? Hold, StepPlan? Plan, float? PelvisHeight = null,
    float? LiftAcceleration = null, Vector2? HoldVelocity = null, float Lean = 0f, float? ForceLean = null)
{
    /// <summary>足 <paramref name="leg"/> の指令。</summary>
    public FootGoal Foot(int leg) => leg == 0 ? Left : Right;
}

/// <summary>支えの層の 1 歩の結果（測りと指令、記録・試験用）。</summary>
public sealed class SupportReport
{
    /// <summary>足ごとの床の縦の力 [N]（直前の物理の歩の接触）。</summary>
    public float[] Load { get; } = new float[2];

    /// <summary>足ごとの、床に着いている（荷重がある）か。</summary>
    public bool[] Contact { get; } = new bool[2];

    /// <summary>足ごとの、足裏の着いた点の数（床から <see cref="WalkerTuning.GroundedHeight"/> 以内の角）。</summary>
    public int[] GroundedPoints { get; } = new int[2];

    /// <summary>足ごとの測った圧力中心（水平。荷重が無ければ null）。</summary>
    public Vector2?[] Cop { get; } = new Vector2?[2];

    /// <summary>足ごとの指令の床の力（支持の足だけ、[N]）。</summary>
    public Vector3[] FootForce { get; } = new Vector3[2];

    /// <summary>足ごとの指令の圧力中心（支持の足だけ、水平）。</summary>
    public Vector2[] FootCop { get; } = new Vector2[2];

    /// <summary>足ごとの掛けた股・膝（蝶番の軸まわり）・足首のトルク [N·m]（記録・試験用）。</summary>
    public Vector3[] HipTorque { get; } = new Vector3[2];

    /// <inheritdoc cref="HipTorque"/>
    public float[] KneeTorque { get; } = new float[2];

    /// <summary>足ごとの床の力の水平 ÷ 垂直（測り）。</summary>
    public float[] Tangential { get; } = new float[2];

    /// <summary>遊脚の足首の位置の誤差（目標 − 今）[m]。支持の足は 0。</summary>
    public Vector3[] SwingError { get; } = new Vector3[2];

    /// <summary>足ごとの掛けた足首のトルク（足のローカルの (底屈, ねじれ, ロール)）[N·m]。</summary>
    public Vector3[] AnkleTorque { get; } = new Vector3[2];

    /// <summary>足ごとの指令の荷重の割合（配りの α）。</summary>
    public float[] CommandShare { get; } = new float[2];

    /// <summary>足ごとの、抜く荷重の上限（1 = 制限なし）。</summary>
    public float[] LoadCap { get; } = [1f, 1f];

    /// <summary>重心（世界）。</summary>
    public Vector3 Com { get; internal set; }

    /// <summary>重心の速さ。</summary>
    public Vector3 ComVelocity { get; internal set; }

    /// <summary>捕捉点（水平）。</summary>
    public Vector2 Dcm { get; internal set; }

    /// <summary>捕捉点の参照（水平）。</summary>
    public Vector2 DcmReference { get; internal set; }

    /// <summary>指令の圧力中心（体全体、水平）。</summary>
    public Vector2 CopCommand { get; internal set; }

    /// <summary>倒立振子の固有の速さ ω [1/s]。</summary>
    public float Omega { get; internal set; }

    /// <summary>指令の床の力（体全体）[N]。</summary>
    public Vector3 Force { get; internal set; }

    /// <summary>骨盤の傾き [rad]（上向きと鉛直の角）。</summary>
    public float PelvisTilt { get; internal set; }

    /// <summary>関節トルクが上限に張り付いた数（この歩）。</summary>
    public int Saturated { get; internal set; }

    /// <summary>上半身に頼んだモーメント（腰の戦略、<see cref="UpperBodyRequest.Moment"/>）[N·m]。</summary>
    public Vector3 UpperAsked { get; internal set; }

    /// <summary>上半身の返事（腰のトルク・角運動量の変化の速さ・引き受けた分）。</summary>
    public UpperBodyResponse Upper { get; internal set; }
}

/// <summary>
/// 支えの層（計画書の「既存機能」を簡略の体の上に作ったもの: 胴体の移動指令・足の移動目標と支持の指定・接触と支持の準備状態）。関節トルクだけで体を動かし、外から力を足さない。
/// <para>
/// 毎歩: (1) 遊脚は足首を目標へ運ぶ仮想の力を脚の静力学（<see cref="LegStatics"/>）で股・膝のトルクにし、足は平らに前へ向ける。
/// (2) 体全体の床の力: 縦は骨盤の高さの PD、水平は捕捉点（DCM）の制御が決める CMP、重心まわりのモーメントは骨盤の向きの PD（+ 遊脚の股のトルクの反作用の打ち消し）。
/// (3) 床の力を支持の足へ配る: 体全体の圧力中心を、足の中心を結ぶ線へ射影した割合で縦の力を分け、残りのずれは各足の圧力中心を同じだけ動かす（足裏の多角形の内へ寄せる）。
/// (4) 支持の脚: 足ごとの床の力と圧力中心を、脚の部位の重さと一緒に静力学で受ける股・膝・足首のトルク（膝は蝶番の軸、足首は底屈とロールだけ）。
/// </para>
/// 左右の捕捉点は、次の一歩の着地点と振り出しの時間から、着地の時刻に新しい足の内側の決まった所（周期の歩行の値 <see cref="Dcm.LateralOffset"/>）へ着くように運ぶ。
/// </summary>
public sealed class WalkerSupport
{
    private const float MinTimeLeft = 0.06f;
    private readonly WalkerBody _body;
    private readonly UpperBody _upper;
    private readonly WalkerDynamics _dynamics;
    private readonly WalkerTuning _tuning;
    private readonly Vector3[] _ankleOnSole = new Vector3[2];
    private readonly float _ankleHeight;
    private readonly float[] _cap = [1f, 1f];

    /// <summary>作る（体を生成した直後、足が平らな立ち姿で呼ぶ: 足首と足裏の中心の位置の関係と、立つ高さ = 生成の骨盤の高さをここで測る）。</summary>
    public WalkerSupport(WalkerBody body, UpperBody upper, WalkerTuning tuning, float floorY)
    {
        _body = body ?? throw new ArgumentNullException(nameof(body));
        _upper = upper ?? throw new ArgumentNullException(nameof(upper));
        _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
        _dynamics = new WalkerDynamics(body, tuning);
        FloorY = floorY;
        for (var leg = 0; leg < 2; leg++)
        {
            // 平らな足の、足裏の中心から足首までの差（体の向き +Z の座標）。
            _ankleOnSole[leg] = body.Chain(leg).Ankle - body.SoleCenter(leg);
            _ankleOnSole[leg].Y = body.Chain(leg).Ankle.Y - floorY;
        }

        _ankleHeight = _ankleOnSole[0].Y;
        StandHeight = body.World.GetState(body.Pelvis).Position.Y;
    }

    /// <summary>床の高さ。</summary>
    public float FloorY { get; }

    /// <summary>骨盤の剛体の原点の立つ高さ（世界）: 生成の立ち姿（膝を曲げた形、<see cref="WalkerTuning.StandLegShare"/>）の高さ。</summary>
    public float StandHeight { get; }

    /// <summary>直前の歩の結果。</summary>
    public SupportReport Report { get; private set; } = new();

    /// <summary>全身の逆動力学のモデル（測りのため毎歩、加速の目標を組む。制御には使わない）。</summary>
    public WalkerDynamics Dynamics => _dynamics;

    /// <summary>足裏の中心 <paramref name="sole"/>（床の上）に、向き <paramref name="heading"/> の平らな足を置いたときの足首の点。</summary>
    public Vector3 AnkleFor(int leg, Vector3 sole, float heading)
    {
        var offset = Vector3.Transform(_ankleOnSole[leg] with { Y = 0f }, Quaternion.CreateFromAxisAngle(Vector3.UnitY, heading));
        return new Vector3(sole.X + offset.X, sole.Y + _ankleHeight, sole.Z + offset.Z);
    }

    /// <summary>向き <paramref name="heading"/> の前（水平の単位ベクトル、(X, Z)）。</summary>
    public static Vector2 Forward(float heading) => new(MathF.Sin(heading), MathF.Cos(heading));

    /// <summary>向き <paramref name="heading"/> の右（前 × 上。+Z を向くとき −X）。</summary>
    public static Vector2 Right(float heading) => new(-MathF.Cos(heading), MathF.Sin(heading));

    /// <summary>
    /// 一歩の予定 <paramref name="plan"/> の足を上げてよいか（計画書の「反対足で単独支持できる」）: 残す足が平らに着いて体重の <see cref="WalkerTuning.SingleSupportLoadShare"/> 以上を受け、
    /// 振り出しの間に残す足の中で圧力中心を置けば、着地の時刻に捕捉点が新しい足の内側の決まった所へ着く（左右の捕捉の条件）。直前の歩の測りで答える。
    /// </summary>
    public bool CanLift(in StepPlan plan)
    {
        var r = Report;
        var stance = 1 - plan.SwingLeg;
        var total = r.Load[0] + r.Load[1];
        if (r.GroundedPoints[stance] < 3 || total < 0.5f * _body.Weight || r.Load[stance] < _tuning.SingleSupportLoadShare * total)
        {
            return false;
        }

        return LateralReady(plan, r);
    }

    /// <summary>
    /// 足 <paramref name="swing"/> を上げて <paramref name="time"/> 秒後に捕捉点を <paramref name="target"/> へ着けるには、振り出しの間ずっと残す足の中に置く圧力中心 p が
    /// どこに要るか: 倒立振子の捕捉点は ξ(T) = p + (ξ₀ − p) e^{ωT} なので、p = (e^{ωT} ξ₀ − 目標) / (e^{ωT} − 1)。その p が残す足の押せる範囲の内にあれば
    /// true（上げてよい）。捕捉点が目標にあって残す足の中にあれば p = 捕捉点（準静的に上げる条件はこの特別な場合）。直前の歩の測りで答える。
    /// </summary>
    public bool CanSteerTo(int swing, Vector2 target, float time)
    {
        var r = Report;
        var stance = 1 - swing;
        if (r.GroundedPoints[stance] < 3)
        {
            return false;
        }

        var cop = SteerCop(target, time);
        return Vector2.DistanceSquared(SoleGeometry.NearestInside(cop, StancePolygon(stance)), cop) < 1e-8f;
    }

    /// <summary>
    /// 一定の圧力中心で、<paramref name="time"/> 秒後に捕捉点を <paramref name="target"/> へ着ける圧力中心 p = (e^{ωT} ξ − 目標) / (e^{ωT} − 1)（直前の歩の測り）。
    /// 止める点を今の捕捉点にし、先送り（<see cref="SupportCommand.HoldVelocity"/>）を ω (ξ − p) にすると、支えの層の CMP が p になる。
    /// </summary>
    public Vector2 SteerCop(Vector2 target, float time)
    {
        var r = Report;
        var growth = MathF.Exp(r.Omega * time);
        return ((growth * r.Dcm) - target) / (growth - 1f);
    }

    /// <summary>足 <paramref name="leg"/> の押せる範囲（縁の余裕を除く）で、点 <paramref name="point"/> に最も近い圧力中心。</summary>
    public Vector2 CopToward(int leg, Vector2 point) => SoleGeometry.NearestInside(point, StancePolygon(leg));

    /// <summary>
    /// 今の支持の押せる範囲（凸包）の中央: 範囲の頂点の平均。足裏の点の平均（<see cref="WalkerBody.SoleCenter"/>）はつま先の側の点が多く、範囲の中央より
    /// 2.7 cm 前にある（測り: 範囲 [−0.030, 0.092] に対して足裏の点の平均 0.058）。
    /// </summary>
    public Vector2 SupportMiddle()
    {
        var polygon = SupportPolygon(Supporting());
        if (polygon.Length == 0)
        {
            return Flat(_body.Com());
        }

        var sum = Vector2.Zero;
        foreach (var point in polygon)
        {
            sum += point;
        }

        return sum / polygon.Length;
    }

    /// <summary>今の支持（床に着いている足）の押せる範囲で、点 <paramref name="point"/> に最も近い点（範囲が無ければ点のまま）。</summary>
    public Vector2 HoldPoint(Vector2 point)
    {
        var polygon = SupportPolygon(Supporting());
        return polygon.Length > 0 ? SoleGeometry.NearestInside(point, polygon) : point;
    }

    /// <summary>
    /// 今の支持のまま捕捉点 <paramref name="dcm"/> を止められるか: 床に着いている支持足の押せる範囲（縁の余裕を除いた凸包）の内に捕捉点がある。
    /// 外なら、圧力中心をどこへ置いても捕捉点は足の外へ離れていく（止まるには足を捕捉点の所へ出すしかない）。
    /// </summary>
    public bool Holds(Vector2 dcm)
    {
        var polygon = SupportPolygon(Supporting());
        return polygon.Length >= 3 && Vector2.DistanceSquared(SoleGeometry.NearestInside(dcm, polygon), dcm) < 1e-8f;
    }

    /// <summary>
    /// 跳ぶ仕組み（蹴り出し・空中・着地の受け止め: 縦の加速度を指令する <see cref="SupportCommand.LiftAcceleration"/>）の間。この間だけ、水平の力を倒立振子の ω のまま
    /// にし、体全体の角運動量を戻し、空中の脚の重さを打ち消さない。歩く・押しを耐える間は従来の式のまま（docs/DEBT.md「簡略の二足の歩行」(12):
    /// 歩く間にも使うと押しの掃きで 1〜7 本減った）。
    /// </summary>
    private bool _bounding;

    /// <summary>どの足も床に着いていない（直前の測り）: 体に外から掛かるのは重力だけ。</summary>
    private bool FreeFall
    {
        get
        {
            var supporting = Supporting();
            return !supporting[0] && !supporting[1];
        }
    }

    /// <summary>足ごとの、床に着いているか（荷重がある・足裏の角が床に着いている。直前の測り）。</summary>
    private bool[] Supporting()
    {
        var supporting = new bool[2];
        for (var leg = 0; leg < 2; leg++)
        {
            supporting[leg] = Report.Contact[leg] || Report.GroundedPoints[leg] > 0;
        }

        return supporting;
    }

    /// <summary>
    /// 測り（物理の歩の直後、制御の頭に 1 度呼ぶ）: 直前の物理の歩で確定した重心・捕捉点・足ごとの荷重・接触を <see cref="Report"/> に置く。
    /// <paramref name="dt"/> は直前の物理の歩の長さ（接触の力積 → 力）。
    /// </summary>
    public SupportReport Measure(float dt)
    {
        var world = _body.World;
        var weight = _body.Weight;
        var g = MathF.Abs(world.Gravity.Y);
        var report = new SupportReport();
        var com = _body.Com();
        var comVelocity = _body.ComVelocity();
        var height = MathF.Max(0.3f, com.Y - FloorY);
        var omega = MathF.Sqrt(g / height);
        var x = new Vector2(com.X, com.Z);
        var v = new Vector2(comVelocity.X, comVelocity.Z);
        var xi = x + (v / omega);
        report.Com = com;
        report.ComVelocity = comVelocity;
        report.Dcm = xi;
        report.Omega = omega;
        var readings = new SoleReading[2];
        for (var leg = 0; leg < 2; leg++)
        {
            readings[leg] = _body.ReadSole(leg, dt);
            report.Load[leg] = readings[leg].Load;
            report.Cop[leg] = readings[leg].Cop;
            report.GroundedPoints[leg] = GroundedCount(leg);
            report.Tangential[leg] = readings[leg].TangentialRatio;
            report.Contact[leg] = readings[leg].Load > _tuning.TouchdownLoadShare * weight || report.GroundedPoints[leg] >= 3;
        }

        var up = Vector3.Transform(Vector3.UnitY, world.GetState(_body.Pelvis).Orientation);
        report.PelvisTilt = MathF.Acos(Math.Clamp(up.Y, -1f, 1f));
        Report = report;
        return report;
    }

    /// <summary>1 歩の制御（<see cref="Measure"/> の後、物理の歩の直前に呼ぶ）。関節トルクを掛け、指令の側の値を <see cref="Report"/> に足す。</summary>
    public SupportReport Run(in SupportCommand command, float dt)
    {
        var world = _body.World;
        var mass = _body.TotalMass;
        var g = MathF.Abs(world.Gravity.Y);
        var report = Report;
        _heading = command.Heading;
        var com = report.Com;
        var omega = report.Omega;
        var height = MathF.Max(0.3f, com.Y - FloorY);
        var x = new Vector2(com.X, com.Z);
        var v = new Vector2(report.ComVelocity.X, report.ComVelocity.Z);
        var xi = report.Dcm;

        // 支持に使う足: 役が支持で、床に着いている。役が支持でも浮いた足は、アンカーへ戻す（遊脚と同じ式）。
        var supporting = new bool[2];
        for (var leg = 0; leg < 2; leg++)
        {
            // 着いたばかりの足は縁から着いて平らになるまで数十 ms かかる（足裏の 2 点だけ・荷重は足の重さほど）。その間も支持に数え、足を平らに保つトルクで寝かせる
            // （支持に数えないと浮いた足としてアンカーへ戻され、荷重を受けられないまま捕捉点が新しい足の外まで流れた）。荷重の割合は上限（LoadRate）で少しずつ増える。
            supporting[leg] = command.Foot(leg).Role == FootRole.Stance && (report.Contact[leg] || report.GroundedPoints[leg] > 0);
        }

        var saturated = 0;
        var swingHipTorque = Vector3.Zero;
        _bounding = command.LiftAcceleration is not null;
        _dynamics.Read(dt);

        // ---- (1) 遊脚（と浮いた支持の足） ----
        for (var leg = 0; leg < 2; leg++)
        {
            if (supporting[leg])
            {
                continue;
            }

            var goal = command.Foot(leg);
            var held = goal.Role == FootRole.Swing ? goal : goal with { Velocity = Vector3.Zero, Acceleration = Vector3.Zero };
            var hip = SwingLeg(leg, held, command.Heading, dt, ref saturated);
            swingHipTorque += hip;
        }

        // ---- (2) 体全体の床の力 ----
        var pelvis = world.GetState(_body.Pelvis);
        var errorY = (command.PelvisHeight ?? StandHeight) - pelvis.Position.Y;
        var wz = 2f * MathF.PI * _tuning.HeightHz;
        var lift = command.LiftAcceleration ?? ((wz * wz * errorY) - (2f * _tuning.HeightDamping * wz * pelvis.LinearVelocity.Y));
        if (_tuning.MaxLiftShare > 0f && command.LiftAcceleration is null)
        {
            lift = Math.Clamp(lift, -_tuning.MaxLiftShare * g, _tuning.MaxLiftShare * g);
        }

        var vertical = mass * (g + lift);
        vertical = MathF.Max(0f, vertical);

        var forward = Forward(command.Heading);
        var right = Right(command.Heading);
        var support = SupportPolygon(supporting);
        var xiRef = DcmReference(command, x, v, xi, omega, supporting, out var feedForward);
        report.DcmReference = xiRef;
        var k = _tuning.CaptureGain;
        var cmp = xi + ((k / omega) * (xi - xiRef)) - (feedForward / omega);

        // 一歩の最中は、左右だけ「着地の時刻に捕捉点が決まった所へ着く」圧力中心にする（前後は上の速さの式のまま）。
        if (command.Hold is null && command.Plan is { TimeLeft: { } timeLeft } swingPlan && supporting[1 - swingPlan.SwingLeg] && !supporting[swingPlan.SwingLeg])
        {
            var lateral = LateralCopForStep(swingPlan, xi, omega, MathF.Max(MinTimeLeft, timeLeft), StancePolygon(1 - swingPlan.SwingLeg));
            cmp += right * Vector2.Dot(lateral - cmp, right);
        }

        // CMP を支えの中へ（出せない加速度は出さない）。左右を保ち、前後だけを諦める: 前後は速さを追うだけで、遅れても次の歩で取り戻せるが、
        // 左右の捕捉点が足の外へ出ると戻せない（測り: 両足の多角形の後ろの斜めの縁へ最も近い点で切ると、前へ加速したい分が左右の圧力中心を内へ引き、
        // 捕捉点が新しい足の外へ流れた）。
        if (support.Length > 0)
        {
            // 足運び（HoldVelocity がある。0 なら止まった止める点: 構えの荷重の移し・リズム・構えて止まる）の間は、捕捉点から CMP への向きを保って支えの中へ縮める。前後を諦める
            // 切り方では、前後に開いた両足の斜めの帯の中で、横へ運ぶ分が足の幅で切られ、前後へ運ぶ分だけが残って捕捉点が弧を描き帯の外へ出た
            // （測り: 前の足へ荷重を移す間に捕捉点が前へ流れ、捕捉の一歩が出た）。止まる・押しを耐える間は従来の切り方（向きを保つ切り方を使うと
            // 押しの掃きで前へ 0.3 m/s の押しに耐えられなくなった）。
            cmp = command.HoldVelocity is not null ? ClampToward(xi, cmp, support) ?? SoleGeometry.ClampAlong(cmp, forward, support) : SoleGeometry.ClampAlong(cmp, forward, support);
        }

        // 水平の力は捕捉点の式が仮定する倒立振子の ω² = g / h のまま: m g (x − CMP) / h。縦の加速度（跳ぶ蹴り出し・着地の受け止め）で縦の力が体重の
        // 何倍にもなっても水平の力を同じ倍にしない（倍にすると捕捉点の制御の利得が縦の力と同じだけ上がり、着地の 0.03 秒で前へ 0.25 m/s 流れた）。
        // 圧力中心は下でこの水平の力と縦の力から決まる（CMP = x − 水平 h / 縦）。
        if (_bounding && vertical > 1e-3f)
        {
            cmp = x - ((mass * g / vertical) * (x - cmp));
            if (support.Length > 0)
            {
                cmp = SoleGeometry.ClampAlong(cmp, forward, support);
            }
        }

        if (command.ForceLean is { } forceLean)
        {
            // 力の線の向きを指令で決める（前後だけ。左右は上の捕捉点の式のまま）: 重心の真下から h tan θ 後ろの点を通る力は、水平 = 縦 × tan θ。
            // 支えの中へ切る（足の外の点は力の線が重心を通らないので、出せる分まで）。
            cmp += forward * (Vector2.Dot(x, forward) - (height * MathF.Tan(forceLean)) - Vector2.Dot(cmp, forward));
            if (support.Length > 0)
            {
                cmp = SoleGeometry.ClampAlong(cmp, forward, support);
            }
        }

        // 上半身（計画 §10）: 傾きの目標と、腰の戦略のモーメントを頼む。捕捉点が支えの外へ出ている間だけ、捕捉点を支えの縁へ戻す
        // CMP（ξ + k/ω (ξ − 支えの最も近い点)）のうち足の外の分 d を頼む: 圧力中心は足の縁のまま CMP を d 外へ出すと、重心まわりに (d_z F_y, 0, −d_x F_y) の
        // モーメントが要る。捕捉点が支えの内にある間は頼まない（止める点へ戻す強い利得の CMP を上半身に頼むと、上半身が可動域の端まで反ったまま残った）。
        // 水平の力は床の摩擦の内まで（|x − CMP| ≤ μ h）。跳ぶ相と、力の線を指令する走りの蹴り出しは頼まない（縦の力が体重から離れ、上の式の CMP と違う）。
        var lean = Vector3.Zero; // 上半身は骨盤に対して真上（走りの体の傾きは骨盤の向きの目標が持ち、上半身は骨盤に付いて傾く）
        var ask = Vector3.Zero;
        var hipStrategy = !_bounding && command.ForceLean is null && support.Length > 0 && vertical > 1e-3f;
        // 頼むのは止める点がある間（立つ・押しを耐える・捕捉の一歩）だけ: 歩く片足の間は捕捉点が次の足へ向かって支えの外にあるのが普通で、そこで頼むと
        // 上半身が毎歩振れて歩きが崩れた（測り: 歩行が 2 歩で中断）。
        // 捕捉の一歩の最中は、支えに着地点を足した凸包で見る（一歩で届かない分だけを頼む）: 支えだけで見ると、一歩で受け止める分まで上半身で受け、上半身が
        // 27° 斜めに倒れたまま着地し、戻す反動で止まった後に跳び直して倒れた（測り: 前へ 0.3 m/s の押し）。採らなかった見方（押しの掃き、計画 §10）: 着地の足の
        // 形を足した凸包は 39/80（後ろへ 1.0 m/s を耐えられない）、着地の時刻の捕捉点の予測 ξ_T = CMP + (ξ − CMP) e^{ωT} が着地の足の外へ出る分は 33/80
        // （着地点を捕捉点へ合わせ直す一歩の中で、予測が大きく外へ出て頼みすぎる）、一歩の間は頼まないは 38/80。
        if (hipStrategy && _tuning.HipStrategyShare > 0f && command.Hold is not null)
        {
            var reachable = command.Plan is { } stepPlan && !supporting[stepPlan.SwingLeg]
                ? SoleGeometry.ConvexHull([.. support, Flat(stepPlan.Landing)])
                : support;

            // 捕捉点を支えの縁へ戻す CMP（ξ + k/ω (ξ − 支えの最も近い点)、水平の力は床の摩擦の内 |x − CMP| ≤ μ h まで）のうち、いまの CMP より外の分。
            var outside = xi - SoleGeometry.NearestInside(xi, reachable);
            if (outside.LengthSquared() > 1e-8f)
            {
                var reach = x - (xi + ((k / omega) * outside));
                var limit = _tuning.Friction * height;
                if (reach.Length() > limit)
                {
                    reach *= limit / reach.Length();
                }

                var toward = Vector2.Normalize(outside);
                var deficit = toward * MathF.Max(0f, Vector2.Dot(x - reach - cmp, toward));
                ask = new Vector3(deficit.Y * vertical, 0f, -deficit.X * vertical) * _tuning.HipStrategyShare;
            }
        }

        var upper = _upper.Run(new UpperBodyRequest(lean, ask), dt);
        report.UpperAsked = ask;
        report.Upper = upper;

        // 上半身の角運動量の変化（腰の戦略で引き受けた分・傾きを戻す分）は、床の水平の力で出す: 圧力中心はそのままで、CMP を (−Ṙ_z, Ṙ_x) / F_y ずらす
        // （腰が骨盤へ返す反作用を床が受け、骨盤は回らない）。圧力中心は足の縁に張り付いていることが多く（押された時）、圧力中心で受けると縁で切られ、
        // 受けられなかった分で骨盤が後ろへ 45° 回った（測り: 後ろへ 0.3 m/s の押しで上半身を止める間）。重心はこの水平の力で動き、捕捉点の制御が次の歩で受ける。
        // ずらすのは引き受けた分（Granted）だけ。可動域の中へ戻す分は圧力中心で出す（傾きのモーメントに足す）: 戻す分も CMP で出すと、着地の後に上半身を
        // 戻す反動で重心が押し返され、余分な一歩が続いた（測り: 後ろへ 0.6 m/s の押しで 3 歩、止まった後に流れて 0/4）。
        var upperShift = hipStrategy ? new Vector2(-upper.Granted.Z, upper.Granted.X) / vertical : Vector2.Zero;
        cmp += upperShift;

        var horizontal = vertical * (x - cmp) / height;

        var force = new Vector3(horizontal.X, vertical, horizontal.Y);
        report.Force = force;

        // 骨盤（上半身の質点ごと）の向き: 傾きを戻し、ヨーを向きへ。
        var target = Quaternion.CreateFromAxisAngle(Vector3.UnitY, command.Heading);
        if (command.Lean != 0f)
        {
            // 前へ倒す: 向きの左の軸（上 × 前）まわりに正へ回すと、上の軸が前へ倒れる。
            target = Quaternion.Concatenate(target, Quaternion.CreateFromAxisAngle(Vector3.Cross(Vector3.UnitY, new Vector3(forward.X, 0f, forward.Y)), command.Lean));
        }

        var error = JointMath.RotationVector(Quaternion.Concatenate(Quaternion.Conjugate(pelvis.Orientation), target));
        var moment = PelvisAttitude(pelvis, error, out var pelvisAlpha);
        // 全身の逆動力学のモデルは、制御には使わず測りのためだけに毎歩組む（WalkerDynamicsProbe が計画と実際を比べる）。今の層（骨盤の向きの PD × 骨盤と上半身の
        // 慣性 + 遊脚の股のトルク + 上半身の I φ̈、支持の脚は静力学）に全身の慣性を差し込むと、どの場面も倒れた（docs/plans/WALKER_WHOLE_BODY_DYNAMICS.md §7）。
        _dynamics.Plan(force, pelvisAlpha, upper, supporting);

        if (_bounding)
        {
            // 体全体の角運動量 H を 0 へ戻す（傾きの 2 軸）: −H / τ。骨盤の傾きの PD は骨盤だけを見るので、脚を伸ばす間に床の力の線が重心から外れて
            // 体全体に溜まる回転を見ない。空中では H を消せないので、蹴り出しの間に 0 へ寄せておく（測り: 骨盤の PD だけの跳びは離地で H = 15 kg·m²/s、
            // 空中で骨盤か脚のどちらかが 0.1 秒に数度ずつ回り続け、着地で倒れた）。
            var h = _body.AngularMomentum();
            moment -= new Vector3(h.X, 0f, h.Z) * (_tuning.MomentumRate * vertical / (mass * g));
        }

        moment += swingHipTorque; // 遊脚の股が骨盤を逆へ回す分を、床から打ち消す
        if (hipStrategy)
        {
            moment += upper.MomentumRate; // 腰が骨盤を逆へ回す分（上半身を回す分。重さを支える分は脚の静力学が受ける）を、床から打ち消す（CMP のずれと合わせて圧力中心は動かない）
        }

        // 傾きのモーメントは圧力中心のずれ δ（CMP から）で出す: M_x = −δz F_y、M_z = δx F_y。捕捉点の誤差は次の着地で受ける（歩行の一歩は着地点を
        // 捕捉点から決める）。ただし捕捉の一歩（止める点がある片足の支え）の間だけは、圧力中心を CMP のまま（捕捉点を止めるのに使い切る）にし、傾きは
        // 支持の股から骨盤へ掛ける（下の lost）: 押された体は捕捉点の離れ方がそのまま届くかどうかを決める（測り: 片足の間も傾きを圧力中心で出すと、
        // 前・後ろへ 0.6 m/s の押しで着地が捕捉点に届かず倒れた）。歩行の片足の間に傾きを圧力中心で出さないと、遊脚の反動を受けられず骨盤が後ろへ 20° 傾き、
        // 止まった所からの歩き出しで後ろへ倒れた。
        var cop = cmp - upperShift; // 上半身の分は圧力中心を動かさない（下で傾きのモーメントに足した Ṙ が打ち消すか、捕捉の一歩では出した分として lost から引かれる）
        var single = (supporting[0] ? 1 : 0) + (supporting[1] ? 1 : 0) == 1;
        var capturing = single && command.Hold is not null;
        if (vertical > 1e-3f && !capturing)
        {
            cop += new Vector2(moment.Z / vertical, -moment.X / vertical) + upperShift;
        }

        if (support.Length > 0)
        {
            cop = SoleGeometry.NearestInside(cop, support);
        }

        report.CopCommand = cop;

        // 圧力中心が支えの縁で切られて出せなかった傾きのモーメントは、支持の股から骨盤へ直に掛ける（股が骨盤を立て、反作用は支持の脚が受ける。SIMBICON の立脚の股と同じ考え）。
        // 片脚の支えでは足の幅が狭く、捕捉点の左右の制御で圧力中心が縁へ寄ると、傾きを戻す余地が残らない（測り: 振り出しの間に骨盤が 9° 後ろへ傾いた）。
        var realized = new Vector3(-(cop.Y - cmp.Y) * vertical, 0f, (cop.X - cmp.X) * vertical);
        var lost = new Vector3(moment.X, 0f, moment.Z) - realized;
        if (_bounding && vertical > 1e-3f)
        {
            // 跳ぶ相では、出せなかった傾きのモーメントを床の水平の力で出す（重心の高さ h の下で水平の力 F を足すと、重心まわりに h F のモーメント）。
            // Raibert の跳ぶ機械が支えの間に股のトルクで胴の傾きを直すのと同じ（股のトルクの反作用は脚を回し、足が床の摩擦で受ける）。片足の支えは足の幅が狭く、
            // 圧力中心では傾きを戻す分がほとんど残らない（測り: 走りの支えで骨盤の向きの PD が前へ約 200 N·m を求め、圧力中心で出せたのは約 60 N·m）。
            // 足す水平の力は、床の摩擦が持てる分（水平 ≤ μ × 縦、<see cref="WalkerTuning.Friction"/>）までで切る（切らないと蹴る足が床の上を滑った: 測り:
            // 横へ 1 m/s 押されて跳び直す蹴り出しで、蹴る足が 0.12 m 内へ滑り、もう一方の足と 3 mm 交差した）。
            var added = new Vector2(lost.Z / height, -lost.X / height) * _tuning.BoundTiltByForce;
            var used = _tuning.BoundTiltByForce * WithinFriction(new Vector2(force.X, force.Z), added, _tuning.Friction * vertical);
            force += new Vector3(added.X, 0f, added.Y) * (used / MathF.Max(_tuning.BoundTiltByForce, 1e-6f));
            report.Force = force;
            lost *= 1f - used;
        }

        // 床が受けられない傾きのモーメント（lost）を支持の股から掛けるのは、捕捉の一歩と、歩く両脚支持（止める点なし、跳ぶ・走るの着地と踏み切りは除く: そこでは lost を床の水平の力で先に使う BoundTiltByForce）の間（歩行の片足の間は掛けない:
        // UnheldHipShare の説明。足運びの両脚支持（止める点あり）で掛けると、送り足の荷重の移しが崩れて送り足が半分も進まなかった）。
        // 両脚支持で掛けないと、止まった所からの歩き出しの 1 歩目の着地の後、圧力中心が両足の後ろの縁に張り付いて捕捉点を止めるのに使い切られ、骨盤と上半身が
        // 後ろへ 36° 傾いた（測り: 止め / 再開の 2 回目。上半身を質点に分けた体）。

        // ---- (3) 足ごとへ配る ----
        UpdateCaps(command, report, dt);
        var share = Split(supporting, cop, report, out var copPerFoot);

        // ---- (4) 支持の脚 ----
        for (var leg = 0; leg < 2; leg++)
        {
            report.CommandShare[leg] = share[leg];
            if (!supporting[leg])
            {
                continue;
            }

            var f = force * share[leg];
            var point = new Vector3(copPerFoot[leg].X, FloorY, copPerFoot[leg].Y);
            report.FootForce[leg] = f;
            report.FootCop[leg] = copPerFoot[leg];
            var yaw = moment.Y * share[leg];
            StanceLeg(leg, f, point, yaw, -lost * share[leg], capturing || (!single && command.Hold is null && !_bounding) ? _tuning.UnheldHipShare : 0f, command.Heading, dt, ref saturated);
        }

        report.Saturated = saturated;
        return report;
    }

    // ---- 捕捉点の参照 ----

    private Vector2 DcmReference(in SupportCommand command, Vector2 x, Vector2 v, Vector2 xi, float omega, bool[] supporting, out Vector2 feedForward)
    {
        feedForward = Vector2.Zero;
        if (command.Hold is { } hold)
        {
            feedForward = command.HoldVelocity ?? Vector2.Zero;
            return hold;
        }

        var forward = Forward(command.Heading);
        var right = Right(command.Heading);

        // 前後: 速さを追う（ξ_ref = x + v_des/ω を体と一緒に動かす: p = x + (1 + k/ω)(v − v_des)/ω）。
        var reference = x + (forward * (command.ForwardSpeed / omega));
        feedForward = forward * command.ForwardSpeed;
        if (command.Plan is { TimeLeft: null } lift && Vector2.Dot(xi, forward) < BackEdge(1 - lift.SwingLeg, forward) + _tuning.LiftBackMargin)
        {
            // 捕捉点が残す足の押せる範囲の後ろの縁より後ろなら、離地の前に捕捉点を残す足の上（押せる範囲の重心）へ運ぶ（後ろにあるまま上げると、片足の圧力中心は
            // 捕捉点より前にしか置けず、捕捉点が後ろへ離れていく: 測り: 前後に開いて止まった所から後ろの足を出し、体が後ろへ 21° 傾いて倒れた）。前後だけを
            // 寄せると、前後に開いた両足の多角形の斜めの縁に捕捉点が張り付き、左右が動かなくなった。
            return SoleGeometry.Centroid(StancePolygon(1 - lift.SwingLeg));
        }

        // 左右: 次の一歩の離地の時刻に、捕捉点が「残す足の中心に圧力中心を置けば着地の時刻に決まった所へ着く」位置にあるように。
        var lateral = Vector2.Dot(SupportCenter(supporting), right);
        if (command.Plan is { } plan && plan.TimeLeft is null)
        {
            var stance = Flat(_body.SoleCenter(1 - plan.SwingLeg));
            var landing = Flat(plan.Landing);
            var touchdown = LateralTouchdown(stance, landing, omega, plan.SwingTime, right);
            lateral = Vector2.Dot(stance, right) + ((touchdown - Vector2.Dot(stance, right)) * MathF.Exp(-omega * plan.SwingTime));
        }

        return reference + (right * (lateral - Vector2.Dot(reference, right)));
    }

    /// <summary>着地の時刻に左右の捕捉点が着くべき位置（右の座標）: 着地点から、残す足の側へ周期の歩行のずれ <see cref="Dcm.LateralOffset"/> だけ内側。</summary>
    private float LateralTouchdown(Vector2 stance, Vector2 landing, float omega, float swingTime, Vector2 right)
    {
        var s = Vector2.Dot(stance, right);
        var l = Vector2.Dot(landing, right);
        var period = swingTime + _tuning.MinDoubleSupportTime;
        return l - Dcm.LateralOffset(l - s, omega, period);
    }

    /// <summary>振り出しの残り <paramref name="timeLeft"/> の間、一定の圧力中心で左右の捕捉点を着地の時刻の位置へ運ぶ圧力中心（足裏の多角形の中へ寄せる前）。</summary>
    private Vector2 LateralCopForStep(in StepPlan plan, Vector2 xi, float omega, float timeLeft, Vector2[] polygon)
    {
        var right = Right(_heading);
        var stance = Flat(_body.SoleCenter(1 - plan.SwingLeg));
        var touchdown = LateralTouchdown(stance, Flat(plan.Landing), omega, plan.SwingTime, right);
        var growth = MathF.Exp(omega * timeLeft);
        var lateral = (touchdown - (Vector2.Dot(xi, right) * growth)) / (1f - growth);
        var center = polygon.Length > 0 ? SoleGeometry.Centroid(polygon) : stance;
        return center + (right * (lateral - Vector2.Dot(center, right)));
    }

    /// <summary>足 <paramref name="leg"/> の押せる範囲の、向き <paramref name="forward"/> の後ろの縁（座標）。</summary>
    private float BackEdge(int leg, Vector2 forward)
    {
        var back = float.PositiveInfinity;
        foreach (var corner in StancePolygon(leg))
        {
            back = MathF.Min(back, Vector2.Dot(corner, forward));
        }

        return back;
    }

    /// <summary>直前の指令の向き（一歩の左右の計算の座標）。</summary>
    private float _heading;

    // ---- 配り ----

    private void UpdateCaps(in SupportCommand command, SupportReport report, float dt)
    {
        var total = MathF.Max(1e-3f, report.Load[0] + report.Load[1]);
        for (var leg = 0; leg < 2; leg++)
        {
            // 止める点がある（走る両足の支え）なら、左右の用意を待たずに抜く: 次の一歩の着地点は捕捉点から決め直すので、離地の時刻の左右の位置は問わない。
            var unloading = command.Plan is { TimeLeft: null } plan && plan.SwingLeg == leg && (command.Hold is not null || LateralReady(plan, report));
            _cap[leg] = unloading
                ? MathF.Max(0f, MathF.Min(_cap[leg], report.Load[leg] / total) - (_tuning.UnloadRate * dt))
                : MathF.Min(1f, _cap[leg] + (_tuning.LoadRate * dt));
            report.LoadCap[leg] = _cap[leg];
        }
    }

    private bool LateralReady(in StepPlan plan, SupportReport report)
    {
        var stance = 1 - plan.SwingLeg;
        if (report.GroundedPoints[stance] < 3)
        {
            return false;
        }

        var polygon = StancePolygon(stance);
        if (Vector2.Dot(report.Dcm, Forward(_heading)) < BackEdge(stance, Forward(_heading)) + _tuning.LiftBackMargin)
        {
            return false;
        }

        var p = LateralCopForStep(plan, report.Dcm, report.Omega, plan.SwingTime, polygon);
        var right = Right(_heading);
        var lateral = MathF.Abs(Vector2.Dot(p - SoleGeometry.Centroid(polygon), right));
        if (lateral <= _tuning.LiftCopTolerance)
        {
            return true;
        }

        // 前の捕捉点が残す足の押せる範囲の前の縁より先なら、両足で待っても前へ流れるだけなので、左右が縁の内で届く（要る圧力中心が足の中）なら上げる。
        var forward = Forward(_heading);
        var front = float.NegativeInfinity;
        foreach (var corner in polygon)
        {
            front = MathF.Max(front, Vector2.Dot(corner, forward));
        }

        var inside = Vector2.Distance(SoleGeometry.NearestInside(p, polygon), p) < 1e-4f;
        return inside && Vector2.Dot(report.Dcm, forward) > front;
    }

    /// <summary>
    /// 体全体の圧力中心 <paramref name="cop"/> を足ごとの荷重の割合と圧力中心へ。割合は足の中心を結ぶ線へ射影した位置（抜く足の上限で切る）、
    /// 残りのずれは両足の圧力中心を同じだけ動かして（足裏の多角形の内へ寄せる）合わせる。
    /// </summary>
    private float[] Split(bool[] supporting, Vector2 cop, SupportReport report, out Vector2[] copPerFoot)
    {
        var share = new float[2];
        copPerFoot = new Vector2[2];
        var polygons = new Vector2[2][];
        var centers = new Vector2[2];
        for (var leg = 0; leg < 2; leg++)
        {
            polygons[leg] = supporting[leg] ? StancePolygon(leg) : [];
            centers[leg] = polygons[leg].Length > 0 ? SoleGeometry.Centroid(polygons[leg]) : Vector2.Zero;
        }

        if (supporting[0] && supporting[1])
        {
            var d = centers[0] - centers[1];
            var a = d.LengthSquared() > 1e-8f ? Math.Clamp(Vector2.Dot(cop - centers[1], d) / d.LengthSquared(), 0f, 1f) : 0.5f;
            // 抜いていない足には最小の荷重を残す（床に押し付けておく）: 荷重 0 の支持の足は脚の重さだけを持つ脚になり、少しの乱れで浮いて「接触を失った」になる
            // （測り: 止まる指令で圧力中心が片足の縁へ寄り、もう片足が浮いて中断した）。
            var lo = MathF.Max(1f - _cap[1], MathF.Min(_tuning.MinStanceShare, _cap[0]));
            var hi = MathF.Min(_cap[0], 1f - MathF.Min(_tuning.MinStanceShare, _cap[1]));
            a = lo <= hi ? Math.Clamp(a, lo, hi) : 0.5f * (lo + hi);
            share[0] = a;
            share[1] = 1f - a;
            var offset = cop - ((a * centers[0]) + ((1f - a) * centers[1]));
            for (var leg = 0; leg < 2; leg++)
            {
                copPerFoot[leg] = SoleGeometry.NearestInside(centers[leg] + offset, polygons[leg]);
            }
        }
        else
        {
            for (var leg = 0; leg < 2; leg++)
            {
                if (supporting[leg])
                {
                    share[leg] = 1f;
                    copPerFoot[leg] = SoleGeometry.NearestInside(cop, polygons[leg]);
                }
            }
        }

        return share;
    }

    // ---- 脚 ----

    /// <summary>
    /// 支持の脚: 床の力 <paramref name="force"/>（圧力中心 <paramref name="point"/>、鉛直まわりのモーメント <paramref name="yaw"/>）を受ける股・膝・足首のトルク。
    /// <paramref name="hipExtra"/> は股へ足すトルク（腿へ。骨盤は逆を受ける）: 圧力中心で出せなかった骨盤の傾きの分。
    /// </summary>
    private void StanceLeg(int leg, Vector3 force, Vector3 point, float yaw, Vector3 hipExtra, float unheldShare, float heading, float dt, ref int saturated)
    {
        var world = _body.World;
        var c = _body.Chain(leg);
        var l = _body.Legs[leg];
        var gravity = new Vector3(0f, world.Gravity.Y, 0f);
        var floorMoment = new Vector3(0f, yaw, 0f);

        // 各関節より先（足の側）の外の力: 床の力（と鉛直のモーメント）・部位の重さ。トルク（子へ）= −Σ r × F − 床のモーメント。
        Vector3 About(Vector3 center, ReadOnlySpan<int> below, float scale = 1f)
        {
            var sum = (Vector3.Cross(point - center, force) + floorMoment) * scale;
            foreach (var body in below)
            {
                sum += Vector3.Cross(world.GetState(body).Position - center, gravity * world.GetMass(body));
            }

            return -sum;
        }

        var hip = About(c.Hip, [l.Thigh, l.Shin, l.Heel, l.Toe]);
        var knee = About(c.Knee, [l.Shin, l.Heel, l.Toe]);
        // 足首は、床が今受けている垂直の力（直前の測り）までで床の力を見積もる: 足首のトルクを圧力中心 × 指令の力で出すと、床の力が指令より小さい間は
        // 実際の圧力中心が指令の何倍も前へ出て足の縁を越え、かかとが浮いて足がつま先で転がった（測り: 片脚の支えで荷重が体重の 0.5 倍まで下がった時、
        // 足首の底屈 50 N·m でかかとが 4 cm 浮いた）。
        var measured = Report.Load[leg];
        var scale = force.Y > 1e-3f ? Math.Clamp(measured / force.Y, 0f, 1f) : 1f;
        var ankle = About(c.Ankle, [l.Heel, l.Toe], scale);

        // 股へ足す骨盤のトルク hipExtra は、反作用を膝・足首にも同じだけ足して足から床へ渡す（腿・すねに残すと脚が足首のまわりに回り、支持の足を蹴り上げた:
        // 測り: 遊脚の股の反作用を打ち消す 100 N·m を股だけに掛けると、0.15 秒で支持の足の荷重が 0 になった）。床が受けられるのは、足首のトルクが示す圧力中心が
        // 足裏の押せる範囲に入る分まで（床の垂直の力は直前の測り）。越える分は掛けず、骨盤の傾きとして残す（両脚支持で圧力中心のずれで戻す）。
        hipExtra = new Vector3(hipExtra.X, 0f, hipExtra.Z);
        var wantedExtra = hipExtra;
        if (hipExtra.LengthSquared() > 0f && measured > 1e-3f)
        {
            var total = ankle + hipExtra;
            var implied = new Vector2(c.Ankle.X - (total.Z / measured), c.Ankle.Z + (total.X / measured));
            var held = SoleGeometry.NearestInside(implied, StancePolygon(leg));
            var allowed = new Vector3((held.Y - c.Ankle.Z) * measured, total.Y, -(held.X - c.Ankle.X) * measured);
            hipExtra -= total - allowed;
            hipExtra.Y = 0f;
        }
        else
        {
            hipExtra = Vector3.Zero;
        }

        // 床が受けられない分を股から掛けるのは、支持の足が床に乗っている割合（scale）の分だけ。指令の垂直の力が 0 の間（腰を落とし始める瞬間: 高さの PD が
        // −g より下を指令する）は scale = 1 のまま全部を掛ける: 0 にすると、踏み込みの始めに骨盤が倒れ、前へ 1 m/s の押しが耐えなくなった
        // （押しの掃き 48 → 42/80、前は 0.3 まで）。
        hip += hipExtra + ((wantedExtra - hipExtra) * (unheldShare * MathF.Pow(scale, _tuning.UnheldLoadPower)));
        knee += hipExtra;
        ankle += hipExtra;

        // 足首のねじれ（鉛直まわり）は、足裏の摩擦が持てるねじれの範囲まで（μ × 垂直の力 × 足裏の実効の半径）。超えると足が床の上で回る
        // （測り: 片脚の支えで足首のねじれ 20 N·m、足が 0.15 秒で 100° 回った）。持てない分は、股から上（骨盤のヨー）が受ける。
        var twist = _tuning.Friction * MathF.Max(0f, MathF.Min(force.Y, measured)) * TwistRadius(leg);
        ankle.Y = Math.Clamp(ankle.Y, -twist, twist);

        // 足を平らに: 足の傾き（世界の水平 2 軸）を戻すトルク。足の作用の部品 F2 と同じ暗黙の PD（足の軽い慣性に対して高い固さでも発散しない。
        // 明示の PD では足が細かく揺れて 2 秒で倒れた）。ヨーは床の摩擦が持つ（足を床の上で回さない）。
        var heel = world.GetState(l.Heel);
        var flat = Quaternion.CreateFromAxisAngle(Vector3.UnitY, heading);
        var tilt = JointMath.RotationVector(Quaternion.Concatenate(Quaternion.Conjugate(heel.Orientation), flat));
        var footInertia = JointMath.MinInertia(world, l.Heel);
        var k = _tuning.FootFlatStiffness * _body.Weight;
        ankle += new Vector3(
            JointMath.ImplicitTorque(tilt.X, heel.AngularVelocity.X, footInertia, k, dt),
            0f,
            JointMath.ImplicitTorque(tilt.Z, heel.AngularVelocity.Z, footInertia, k, dt));

        ApplyLeg(leg, hip + Swivel(leg, c), knee, ankle, dt, ref saturated);
    }

    /// <summary>
    /// 足裏の摩擦がねじれ（鉛直まわり）を持つ実効の半径 [m]: 押せる範囲の角の、中心からの距離の平均の半分（一様な圧力の長方形の、面の点の中心からの距離の平均は
    /// 角までの距離の 0.5〜0.55 倍）。
    /// </summary>
    private float TwistRadius(int leg)
    {
        var points = _body.PressPoints(leg);
        var center = Flat(_body.SoleCenter(leg));
        var sum = 0f;
        foreach (var p in points)
        {
            sum += Vector2.Distance(Flat(p), center);
        }

        return points.Length == 0 ? 0f : 0.5f * sum / points.Length;
    }

    /// <summary>
    /// 脚のねじれ（骨盤に対する腿の長軸まわりの回り = 股の内旋・外旋）を 0 へ戻す、腿へのトルク。股を 3 軸・膝を蝶番・足首を 2 軸で動かす脚は、股と足首を止めても
    /// その 2 点を結ぶ線 u のまわりに回れる（足首のひねりは受け身）ので、立脚の静力学・遊脚の足首の追従のどちらでも決まらないこの回りを、ここで持つ。
    /// ねじれの PD（腿の長軸まわり）を u へ射影して掛ける: u のまわりの回りだけを動かし、足の床の力・足首の位置の追従と取り合わない。
    /// <para>
    /// 股の球関節は骨盤の中心線上の 1 点で、腿はそこから横へ ずれて下がる（ファイターと同じ組み立て）。腿が長軸まわりにねじれると膝が中心線のまわりに振れ、
    /// 両脚が X 字に寄る（測り: ねじれを持たないと 0.2 秒で足が交差した）。「膝をまっすぐ前へ」を目標にすると、股の横のずれのぶん膝が外を向く自然な形と合わない。
    /// </para>
    /// </summary>
    private Vector3 Swivel(int leg, in LegChainInfo c)
    {
        var world = _body.World;
        var l = _body.Legs[leg];
        var line = c.Ankle - c.Hip;
        var length = line.Length();
        if (length < 1e-4f)
        {
            return Vector3.Zero;
        }

        var u = line / length;
        var pelvis = world.GetState(_body.Pelvis);
        var thigh = world.GetState(l.Thigh);
        var relative = LegStatics.Relative(pelvis.Orientation, thigh.Orientation); // 骨盤から見た腿
        var twist = 2f * MathF.Atan2(relative.Y, relative.W); // 腿の長軸（ローカル Y）まわりのねじれ
        if (twist > MathF.PI)
        {
            twist -= 2f * MathF.PI;
        }
        else if (twist < -MathF.PI)
        {
            twist += 2f * MathF.PI;
        }

        var axis = Vector3.Transform(Vector3.UnitY, thigh.Orientation);
        var rate = Vector3.Dot(thigh.AngularVelocity - pelvis.AngularVelocity, axis);

        // u のまわりの腿・すねの慣性（部位の質点 + 腿の自分の回り）。
        var inertia = MinInertia(l.Thigh);
        foreach (var body in (ReadOnlySpan<int>)[l.Thigh, l.Shin])
        {
            var r = world.GetState(body).Position - c.Hip;
            inertia += world.GetMass(body) * (r - (Vector3.Dot(r, u) * u)).LengthSquared();
        }

        var w = 2f * MathF.PI * _tuning.LegTwistHz;
        var torque = axis * (inertia * ((-w * w * twist) - (2f * w * rate)));
        return u * Vector3.Dot(torque, u);
    }

    /// <summary>
    /// 遊脚のねじれ: 腿の長軸まわりのねじれ（骨盤に対する）を 0 へ戻す PD（長軸まわりの腿・すね・足の慣性に対して）。遊脚では足首が床に止められていないので、
    /// 長軸まわりにそのまま掛ける（立脚の <see cref="Swivel"/> のように股と足首を結ぶ線へ射影しない）。
    /// </summary>
    private Vector3 SwingTwist(int leg, in LegChainInfo c)
    {
        var world = _body.World;
        var l = _body.Legs[leg];
        var pelvis = world.GetState(_body.Pelvis);
        var thigh = world.GetState(l.Thigh);
        var relative = LegStatics.Relative(pelvis.Orientation, thigh.Orientation);
        var twist = 2f * MathF.Atan2(relative.Y, relative.W);
        if (twist > MathF.PI)
        {
            twist -= 2f * MathF.PI;
        }
        else if (twist < -MathF.PI)
        {
            twist += 2f * MathF.PI;
        }

        var axis = Vector3.Transform(Vector3.UnitY, thigh.Orientation);
        var rate = Vector3.Dot(thigh.AngularVelocity - pelvis.AngularVelocity, axis);
        var inertia = Vector3.Dot(axis, WorldInertia(l.Thigh, thigh.Orientation, axis));
        foreach (var body in (ReadOnlySpan<int>)[l.Shin, l.Heel, l.Toe])
        {
            var r = world.GetState(body).Position - c.Hip;
            inertia += world.GetMass(body) * (r - (Vector3.Dot(r, axis) * axis)).LengthSquared();
        }

        var w = 2f * MathF.PI * _tuning.LegTwistHz;
        return axis * (inertia * ((-w * w * twist) - (2f * w * rate)));
    }

    /// <summary>遊脚: 足首を目標へ運ぶ股・膝のトルクと、足を平らに前へ向ける足首のトルク。返すのは股が腿へ掛けたトルク（骨盤には逆向き）。</summary>
    private Vector3 SwingLeg(int leg, in FootGoal goal, float heading, float dt, ref int saturated)
    {
        var world = _body.World;
        var c = _body.Chain(leg);
        var l = _body.Legs[leg];
        var ankleTarget = AnkleFor(leg, goal.Sole, heading);
        var heel = world.GetState(l.Heel);
        var ankleVelocity = heel.LinearVelocity + Vector3.Cross(heel.AngularVelocity, c.Ankle - heel.Position);

        // 足首の有効質量: 部位の質点が股のまわりに持つ慣性 ÷ 股から足首の長さの 2 乗（遊脚の部品 F3 と同じ近似）。
        var reach = MathF.Max(0.1f, Vector3.DistanceSquared(c.Hip, c.Ankle));
        var inertia = 0f;
        foreach (var body in (ReadOnlySpan<int>)[l.Thigh, l.Shin, l.Heel, l.Toe])
        {
            inertia += world.GetMass(body) * Vector3.DistanceSquared(world.GetState(body).Position, c.Hip);
        }

        var effective = inertia / reach;
        Report.SwingError[leg] = ankleTarget - c.Ankle;
        var ws = 2f * MathF.PI * _tuning.SwingHz;
        var push = effective * ((ws * ws * (ankleTarget - c.Ankle)) + (2f * _tuning.SwingDamping * ws * (goal.Velocity - ankleVelocity)) + goal.Acceleration);
        // 体が自由落下している（どの足も床に着いていない: 外から掛かるのは重力だけ）間は、股から見て脚の重さは無い: 脚の重さを打ち消さない
        // （打ち消すと脚を持ち上げるトルクになり、反作用で骨盤が回る: 測り: その場の跳び上がりの空中 0.12 秒で骨盤が前へ 2 rad/s まで回った）。
        var share = _bounding && FreeFall ? 0f : 1f;
        var torques = LegStatics.Torques(world, c, -push, c.Ankle, share);

        // 足: 平らに・前へ（足の慣性で）+ 足の重さ。
        var target = Quaternion.CreateFromAxisAngle(Vector3.UnitY, heading);
        var error = JointMath.RotationVector(Quaternion.Concatenate(Quaternion.Conjugate(heel.Orientation), target));
        // 暗黙の PD（立脚の足を平らに保つのと同じ式）を、足の最も軽い軸の慣性で: 足の長軸まわり（ロール）の慣性は、つま先までの距離で決まる縦の軸の慣性より
        // ずっと小さい。縦の軸の慣性で明示の PD を組むとロールが 40 Hz で発散した（測り: 振り出しの終わりに足のロールが 3 歩ごとに符号を変えて 0.1 秒で 25°）。
        var wf = 2f * MathF.PI * _tuning.SwingFootHz;
        var footInertia = MinInertia(l.Heel);
        var stiffness = footInertia * wf * wf;
        var gravity = new Vector3(0f, world.Gravity.Y * share, 0f);
        var footTurn = new Vector3(
            JointMath.ImplicitTorque(error.X, heel.AngularVelocity.X, footInertia, stiffness, dt, _tuning.SwingDamping),
            JointMath.ImplicitTorque(error.Y, heel.AngularVelocity.Y, footInertia, stiffness, dt, _tuning.SwingDamping),
            JointMath.ImplicitTorque(error.Z, heel.AngularVelocity.Z, footInertia, stiffness, dt, _tuning.SwingDamping));
        var ankle = footTurn
            - Vector3.Cross(heel.Position - c.Ankle, gravity * world.GetMass(l.Heel))
            - Vector3.Cross(world.GetState(l.Toe).Position - c.Ankle, gravity * world.GetMass(l.Toe));

        // 足を回すトルクの反作用（すねへ −footTurn）を、膝と股でも持つ: 持たないと反作用で脚ごと逆へ回り、足の傾きが戻らずトルクが育った
        // （測り: 振り出しの終わりに足首のロールが 0.1 秒で 7 → 180 N·m）。足の重さは上の静力学に入っているので、回す分だけを足す。
        var knee = torques.Knee + footTurn;
        var hipStatics = torques.Hip + footTurn;

        // 股のトルクから腿の長軸まわりの成分を除き、ねじれは長軸まわりの PD で持つ。股の球関節は骨盤の中心線上にあり、腿はそこから横へずれて下がるので、
        // 足首を運ぶ力の静力学は「脚を中心線のまわりにヨーさせて足を前へ出す」成分を含む（測り: 振り出した脚が鉛直のまわりに 40° 外へ回った）。
        // 足首の 3 次元の位置は、股の残りの 2 軸（曲げ・開き）と膝で運べる。
        var thighAxis = Vector3.Transform(Vector3.UnitY, world.GetState(l.Thigh).Orientation);
        var hip = hipStatics - (thighAxis * Vector3.Dot(hipStatics, thighAxis)) + SwingTwist(leg, c);

        return ApplyLeg(leg, hip, knee, ankle, dt, ref saturated);
    }

    /// <summary>股（3 軸、大きさを上限で切る）・膝（蝶番の軸だけ）・足首（底屈・ロール・ねじれ）を上限で切って掛ける。返すのは掛けた股のトルク。</summary>
    private Vector3 ApplyLeg(int leg, Vector3 hip, Vector3 knee, Vector3 ankle, float dt, ref int saturated)
    {
        var world = _body.World;
        var l = _body.Legs[leg];
        var limits = _body.Limits;

        if (hip.Length() > limits.Hip)
        {
            hip *= limits.Hip / hip.Length();
            saturated++;
        }

        var hinge = Vector3.Transform(Vector3.UnitX, world.GetState(l.Thigh).Orientation);
        var kneeAmount = Vector3.Dot(knee, hinge);
        if (MathF.Abs(kneeAmount) > limits.Knee)
        {
            kneeAmount = MathF.CopySign(limits.Knee, kneeAmount);
            saturated++;
        }

        var heel = world.GetState(l.Heel).Orientation;
        var pitchAxis = Vector3.Transform(Vector3.UnitX, heel);
        var rollAxis = Vector3.Transform(Vector3.UnitZ, heel);
        var yawAxis = Vector3.Transform(Vector3.UnitY, heel);
        var pitch = Vector3.Dot(ankle, pitchAxis);
        var roll = Vector3.Dot(ankle, rollAxis);
        var yaw = Vector3.Dot(ankle, yawAxis);
        if (MathF.Abs(pitch) > limits.Ankle)
        {
            pitch = MathF.CopySign(limits.Ankle, pitch);
            saturated++;
        }

        if (MathF.Abs(roll) > limits.AnkleRoll)
        {
            roll = MathF.CopySign(limits.AnkleRoll, roll);
            saturated++;
        }

        // 足首のねじれ（ヨー）もロールと同じ上限で駆動する（DEBT「足首のねじれの駆動」）。ファイターの足首のねじれは受け身（±12°）だが、それでは支持の脚が足に対して
        // 自由に回り、骨盤のヨーを床の摩擦へ伝える経路が無い（測り: 1 歩目で骨盤・両脚・支持の足まで 30° 以上ヨーした）。
        if (MathF.Abs(yaw) > limits.AnkleRoll)
        {
            yaw = MathF.CopySign(limits.AnkleRoll, yaw);
            saturated++;
        }

        Report.HipTorque[leg] = hip;
        Report.KneeTorque[leg] = kneeAmount;
        Report.AnkleTorque[leg] = new Vector3(pitch, yaw, roll);
        _body.ApplyJointTorque(_body.Pelvis, l.Thigh, hip, dt);
        _body.ApplyJointTorque(l.Thigh, l.Shin, hinge * kneeAmount, dt);
        _body.ApplyJointTorque(l.Shin, l.Heel, (pitchAxis * pitch) + (rollAxis * roll) + (yawAxis * yaw), dt);
        return hip;
    }

    // ---- 幾何 ----

    private int GroundedCount(int leg)
    {
        var n = 0;
        foreach (var point in _body.SolePoints(leg))
        {
            n += point.Position.Y - FloorY < _tuning.GroundedHeight ? 1 : 0;
        }

        return n;
    }

    /// <summary>
    /// 足 <paramref name="leg"/> の押せる範囲: かかとの足裏の 4 角と、つま先の後ろの 2 角（母指球の線、<see cref="WalkerBody.PressCorners"/>）を床へ落とした凸包を余裕だけ縮めたもの。
    /// <list type="bullet">
    /// <item>つま先の前の角まで入れると、母指球より前に圧力中心を置き、足首のトルクがかかとを浮かせて足がつま先の蝶番で転がる（つま先は弱いサーボで 0 へ戻るだけ。
    /// 測り: 骨盤を固定しても荷重が指令の 1/3 に落ち、測った圧力中心がつま先の上にあった）。</item>
    /// <item>いま着いている角だけで作ると、足が少し転がっただけで範囲が縁へ縮み、圧力中心をその縁へ置いて転がりを進める（正の帰還）。足の形の範囲に置けば、足首のトルクが浮いた側を床へ戻す。</item>
    /// </list>
    /// </summary>
    private Vector2[] StancePolygon(int leg)
    {
        var flat = _body.PressPoints(leg).Select(Flat).ToArray();
        return SoleGeometry.Inset(SoleGeometry.ConvexHull(flat), _tuning.CopMargin);
    }

    private Vector2[] SupportPolygon(bool[] supporting)
    {
        var all = new List<Vector2>();
        for (var leg = 0; leg < 2; leg++)
        {
            if (supporting[leg])
            {
                all.AddRange(StancePolygon(leg));
            }
        }

        return all.Count == 0 ? [] : SoleGeometry.ConvexHull([.. all]);
    }

    private Vector2 SupportCenter(bool[] supporting)
    {
        var sum = Vector2.Zero;
        var n = 0;
        for (var leg = 0; leg < 2; leg++)
        {
            if (supporting[leg])
            {
                sum += Flat(_body.SoleCenter(leg));
                n++;
            }
        }

        return n == 0 ? Flat(_body.Com()) : sum / n;
    }

    /// <summary>
    /// 捕捉点 <paramref name="xi"/>（支えの中）から CMP <paramref name="cmp"/> への線の上で、支えの中に残る最も遠い点（向きを保って縮める）。捕捉点が支えの外なら null。
    /// </summary>
    private static Vector2? ClampToward(Vector2 xi, Vector2 cmp, Vector2[] polygon)
    {
        static bool Inside(Vector2 p, Vector2[] polygon) => Vector2.DistanceSquared(SoleGeometry.NearestInside(p, polygon), p) < 1e-10f;
        if (Inside(cmp, polygon))
        {
            return cmp;
        }

        if (!Inside(xi, polygon))
        {
            return null;
        }

        float lo = 0f, hi = 1f;
        for (var i = 0; i < 24; i++)
        {
            var mid = 0.5f * (lo + hi);
            if (Inside(xi + ((cmp - xi) * mid), polygon))
            {
                lo = mid;
            }
            else
            {
                hi = mid;
            }
        }

        return xi + ((cmp - xi) * lo);
    }

    /// <summary>
    /// 水平の力 <paramref name="baseForce"/> に <paramref name="added"/> の何割（0〜1）を足すと、和の大きさが <paramref name="limit"/> に収まるか（収まる最大の割合）。
    /// もとの力がすでに上限を越えていれば 0。
    /// </summary>
    private static float WithinFriction(Vector2 baseForce, Vector2 added, float limit)
    {
        if ((baseForce + added).Length() <= limit)
        {
            return 1f;
        }

        if (baseForce.Length() >= limit)
        {
            return 0f;
        }

        // |b + s a|² = limit² の正の根: (a·a) s² + 2 (a·b) s + (b·b − limit²) = 0。
        var a2 = Vector2.Dot(added, added);
        var ab = Vector2.Dot(added, baseForce);
        var c = Vector2.Dot(baseForce, baseForce) - (limit * limit);
        return Math.Clamp((-ab + MathF.Sqrt(MathF.Max(0f, (ab * ab) - (a2 * c)))) / a2, 0f, 1f);
    }

    /// <summary>
    /// 骨盤の向きの PD のモーメント（世界）: 骨盤と上半身の質点を合わせた一体の、重心まわりの慣性 I × (ω² 誤差 − 2ζω ω_一体)。ω_一体 = I⁻¹ × 一体の角運動量。
    /// 腰の筋のサーボが固ければ、上半身を骨盤に固めていた頃と同じ式（骨盤の剛体 = 骨盤 + 上半身）。骨盤だけの慣性（約 0.05 kg·m²）では弱く、振り出しの反動で骨盤が
    /// 18° 傾いて倒れた。骨盤の剛体のまわりに上半身の質量 × 距離² を足した慣性に骨盤の角速度で掛けると、一体の重心より 0.25 m 下の骨盤の点のまわりの慣性
    /// （一体の重心まわりより大きい）で、立つだけで骨盤が揺れ続けて倒れた（測り: 押しの掃き 0〜14/80）。
    /// </summary>
    private Vector3 PelvisAttitude(in Aigis.Physics.BodyState pelvis, Vector3 error, out Vector3 alpha)
    {
        var world = _body.World;
        var upper = world.GetState(_body.Upper);
        var mp = world.GetMass(_body.Pelvis);
        var mu = world.GetMass(_body.Upper);
        var center = ((pelvis.Position * mp) + (upper.Position * mu)) / (mp + mu);
        var velocity = ((pelvis.LinearVelocity * mp) + (upper.LinearVelocity * mu)) / (mp + mu);
        var inertia = WorldTensor(_body.Pelvis, pelvis.Orientation) + WorldTensor(_body.Upper, upper.Orientation)
            + PointTensor(mp, pelvis.Position - center) + PointTensor(mu, upper.Position - center);
        var momentum = world.GetAngularMomentum(_body.Pelvis) + world.GetAngularMomentum(_body.Upper)
            + Vector3.Cross(pelvis.Position - center, (pelvis.LinearVelocity - velocity) * mp)
            + Vector3.Cross(upper.Position - center, (upper.LinearVelocity - velocity) * mu);
        var spin = Matrix4x4.Invert(inertia + ZeroW(), out var inverse) ? Vector3.TransformNormal(momentum, inverse) : pelvis.AngularVelocity;
        var wa = 2f * MathF.PI * _tuning.AttitudeHz;
        alpha = (wa * wa * error) - (2f * _tuning.AttitudeDamping * wa * spin);
        return Vector3.TransformNormal(alpha, inertia);
    }

    /// <summary>剛体 <paramref name="body"/> の自分の重心まわりの慣性（世界の 3×3、Matrix4x4 の左上）。</summary>
    private Matrix4x4 WorldTensor(int body, Quaternion orientation)
    {
        var d = _body.World.GetLocalInertiaDiagonal(body);
        var r = Matrix4x4.CreateFromQuaternion(orientation);
        var local = Matrix4x4.CreateScale(d);
        return Matrix4x4.Transpose(r) * local * r - ZeroW();
    }

    /// <summary>質点 <paramref name="mass"/> の、<paramref name="d"/> だけ離れた点のまわりの慣性（m (|d|² 1 − d dᵀ)）。</summary>
    private static Matrix4x4 PointTensor(float mass, Vector3 d)
    {
        var dd = Vector3.Dot(d, d);
        return new Matrix4x4(
            mass * (dd - (d.X * d.X)), -mass * d.X * d.Y, -mass * d.X * d.Z, 0f,
            -mass * d.Y * d.X, mass * (dd - (d.Y * d.Y)), -mass * d.Y * d.Z, 0f,
            -mass * d.Z * d.X, -mass * d.Z * d.Y, mass * (dd - (d.Z * d.Z)), 0f,
            0f, 0f, 0f, 0f);
    }

    /// <summary>右下の 1（Matrix4x4 の w の成分）を消す。</summary>
    private static Matrix4x4 ZeroW() => new(0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 1f);

    private Vector3 WorldInertia(int body, Quaternion orientation, Vector3 vector)
    {
        var local = Vector3.Transform(vector, Quaternion.Conjugate(orientation));
        return Vector3.Transform(local * _body.World.GetLocalInertiaDiagonal(body), orientation);
    }


    private float MinInertia(int body)
    {
        var d = _body.World.GetLocalInertiaDiagonal(body);
        return MathF.Min(d.X, MathF.Min(d.Y, d.Z));
    }

    internal static Vector2 Flat(Vector3 p) => new(p.X, p.Z);
}
