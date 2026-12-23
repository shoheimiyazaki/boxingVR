using Aigis.Physics;
using System.Numerics;

namespace MiniRing;

/// <summary>
/// 腰を掛ける体と、顔を向ける首（2026-12-23、会場の客: docs/plans/STAGES_PLAN.md §5.1）。どちらも入力の目標（<see cref="FighterCommand.Seat"/>・<see cref="FighterCommand.Gaze"/>）を体が力で追う:
/// 腰は座面の高さまで力を抜いて下り、<b>座面との当たりが体重を持つ</b>。足は腰の前（腿の長さ）へ置く。座面が無くなれば（椅子が蹴られる・壊れる）、腰は足より後ろにあるので、支えの外へ倒れる。
/// </summary>
public sealed partial class Fighter
{
    /// <summary>
    /// 腰の行き先を、座面に乗る高さよりこれだけ低くする [m]: 行き先が座面の下なら、腰を吊る力（<c>ApplyHover</c>）は抜けて、重さは座面の当たりが受ける。
    /// </summary>
    private const float SeatSink = 0.04f;

    /// <summary>立ち上がりのうち、体重を座面から足へ移す間の割合（人はお辞儀をして腰を足の上へ運んでから立つ）。</summary>
    private const float SeatFeetShare = 0.35f;

    /// <summary>首で顔を向けられる角（ひねりの制限 70° と、傾きの制限 45° の内側）。</summary>
    private const float MaxGazeYaw = 65f * MathF.PI / 180f;
    private const float MaxGazePitch = 35f * MathF.PI / 180f;

    /// <summary>掛けている度合い（1 = 座面に掛けている、0 = 立っている）と、掛けている座面の高さ [m]（足の下の床から）。</summary>
    private float _seated;
    private float _seatHeight;

    /// <summary>直前の歩に座面が体を押し上げた力 [N]。</summary>
    private float _seatLoad;

    private readonly int[] _seatParts = new int[3];
    private readonly List<ContactForce> _seatContacts = [];
    private readonly HashSet<int> _seatSeen = [];

    /// <summary>首のサーボの目標を、見る点へ向けているか（やめた歩に元へ戻す）。</summary>
    private bool _gazing;

    /// <summary>腰を掛けているか、掛けた所から立ち上がる途中か。</summary>
    public bool IsSeated => _seated > 0f;

    /// <summary>座面が受けている重さの、体重に対する割合（調べもの・テスト用）。</summary>
    public float SeatBearing => _seatLoad / MathF.Max(1e-3f, TotalMass * -_world.Gravity.Y);

    /// <summary>腰を掛ける目標を読む。立ち上がりは、寝た所から立つのと同じ時間（<see cref="FighterTuning.RiseTime"/>）をかける。立っていない体は掛けていない。</summary>
    private void UpdateSeat(in FighterCommand command, float dt)
    {
        _seatLoad = 0f;
        if (State != FighterState.Standing)
        {
            _seated = 0f;
            return;
        }

        var step = dt / MathF.Max(1e-3f, _tuning.RiseTime);
        if (command.Seat is { } seat && float.IsFinite(seat))
        {
            _seatHeight = seat;
            _seated = MathF.Min(1f, _seated + step);
        }
        else
        {
            _seated = MathF.Max(0f, _seated - step);
        }
    }

    /// <summary>腿の裏が高さ <paramref name="seat"/> の座面に乗るときの、骨盤の中心の高さ [m]（床から）。</summary>
    private float PelvisHeightOnSeat(float seat) => seat + HalfExtents.Thigh.Z + _thighBehind - _legParts[0].PivotOnPelvis.Y;

    /// <summary>腿の中心が、股の回る中心より後ろにある量 [m]（腿を前へ上げると、その分だけ下になる）。</summary>
    private float _thighBehind;

    /// <summary>腰の高さの目標: 掛けている度合いに応じて、立つ高さ <paramref name="standing"/> から座面に乗る高さの下へ。</summary>
    private float SeatedHeight(float standing)
        => _seated <= 0f ? standing
            : MathF.Min(standing, Lerp(standing, PelvisHeightOnSeat(_seatHeight) - SeatSink, Math.Clamp(_seated / (1f - SeatFeetShare), 0f, 1f)));

    /// <summary>床の高さを測る光線の始まり: 掛けている間は、低い方の足のすぐ上（腰の真下は座面なので）。</summary>
    private Vector3 SeatedGroundProbe
    {
        get
        {
            var (a, b) = (_world.GetState(_legParts[0].Heel).Position, _world.GetState(_legParts[1].Heel).Position);
            return (a.Y < b.Y ? a : b) + new Vector3(0f, 2f * HalfExtents.Foot.Y, 0f);
        }
    }

    /// <summary>体重を座面に預けている割合（掛けていれば 1、立ち上がりの始めの <see cref="SeatFeetShare"/> の間に 0 へ）。</summary>
    private float SeatedShare => _seated <= 0f ? 0f : Math.Clamp((_seated - (1f - SeatFeetShare)) / SeatFeetShare, 0f, 1f);

    /// <summary>掛けている間と立ち上がる間の足の運び: 体が足の上に無くても、倒れかけとも置き直しとも数えず、足は床に置いたままにする（座面が支え、立つときは腰の方を足の上へ運ぶ）。</summary>
    private FootworkInput SeatedFootwork(in FootworkInput input)
    {
        var feet = _footwork.SupportCenter;
        return input with
        {
            LegHeld = true,
            LeadFree = false,
            RearFree = false,
            Twist = 0f,
            Weight = 0f,
            Body = feet,
            BodyVelocity = Vector2.Zero,
            Com = input.Com is null ? null : feet,
            ComVelocity = input.ComVelocity is null ? null : Vector2.Zero,
        };
    }

    /// <summary>
    /// 座面に触れている所を、立たせる力の支え（<see cref="_support"/>）に足す: 体は足の裏と座面の両方で世界に支えられている。触れていて、上へ押されている当たりだけを数えるので、
    /// 椅子が抜かれた歩から支えは足だけに戻る。
    /// </summary>
    private void GatherSeat(float dt)
    {
        if (_seated <= 0f || dt <= 0f)
        {
            return;
        }

        (_seatParts[0], _seatParts[1], _seatParts[2]) = (Parts.Pelvis, Parts.LeftThigh, Parts.RightThigh);
        _world.GatherContactForces(_seatParts, _seatContacts, _seatSeen);
        foreach (var contact in _seatContacts)
        {
            var own = Array.IndexOf(_seatParts, contact.A) >= 0;
            var up = own ? contact.Impulse.Y : -contact.Impulse.Y;
            var normal = own ? contact.Normal.Y : -contact.Normal.Y;
            if (up > 0f && normal > 0.5f)
            {
                _support.Add(new Vector2(contact.Point.X, contact.Point.Z));
                _seatLoad += up / dt;
            }
        }
    }

    /// <summary>
    /// 首を、顔が見る点（<see cref="FighterCommand.Gaze"/>）へ向ける目標: 首のサーボが追うので、打たれれば振られ、首が折れれば向けられない。あごの反射（<see cref="ApplyChinReflex"/>）と同じ目標に足す。
    /// 見る点が無ければ、今まで通りあごの反射だけ。
    /// </summary>
    private void ApplyGaze(in FighterCommand command)
    {
        if (!_world.HasConstraint(_neck))
        {
            return;
        }

        if (command.Gaze is not { } point || Awareness <= 0f)
        {
            if (_gazing)
            {
                _gazing = false;
                _world.SetAngularServoTarget(_neck, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -_chinTarget));
            }

            return;
        }

        _gazing = true;

        var chest = _world.GetState(Parts.Chest).Orientation;
        var to = Vector3.Transform(point - HeadPosition, Quaternion.Conjugate(chest));
        var flat = MathF.Sqrt((to.X * to.X) + (to.Z * to.Z));
        if (!float.IsFinite(flat) || flat < 1e-3f)
        {
            return;
        }

        var yaw = Math.Clamp(MathF.Atan2(to.X, to.Z), -MaxGazeYaw, MaxGazeYaw);
        var down = Math.Clamp(-MathF.Atan2(to.Y, flat), -MaxGazePitch, MaxGazePitch);
        _world.SetAngularServoTarget(_neck, Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitX, down - _chinTarget), Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw)));
    }

    /// <summary>掛けた形に置くとき、横へ広げた腕を前へ回す角度と、そこから下げる角度 [rad]（卓の上で両手が肩幅より少し狭い所に来る）。</summary>
    private const float SeatArmsForward = 1.4f, SeatArmsDown = 0.35f;

    /// <summary>
    /// 生成の直後に一度だけ、高さ <paramref name="seat"/> の座面に掛けた形に置く（腰を下ろし、股と膝を曲げて足の裏を床に着ける）。<see cref="Spawn"/> の向き合わせと同じ、
    /// 1 歩も進めていない体の置き方で、以後は <see cref="FighterCommand.Seat"/> の目標を力で追うだけ。
    /// </summary>
    internal void SeatAtSpawn(float seat)
    {
        var standing = _world.GetState(Parts.Pelvis);
        var unturn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -_facingYaw);
        _thighBehind = MathF.Max(0f, -Vector3.Transform(_world.GetState(_legParts[0].Thigh).Position - LegPivot(_legParts[0], standing), unturn).Z);
        var drop = new Vector3(0f, PelvisHeightOnSeat(seat) - _standHeight, 0f);
        foreach (var id in _all)
        {
            var s = _world.GetState(id);
            _world.SetDynamicPose(id, s.Position + drop, s.Orientation);
        }

        var facing = Quaternion.CreateFromAxisAngle(Vector3.UnitY, _facingYaw);
        var pelvis = _world.GetState(Parts.Pelvis);
        foreach (var leg in _legParts)
        {
            var hip = LegPivot(leg, pelvis);
            var thigh = Vector3.Transform(leg.ThighToKnee, pelvis.Orientation);
            // 膝は、足の裏が床に着く高さ（立った形の膝の高さ）へ。腿はそこまで上げる。
            var knee = LegPivot(leg, standing).Y + thigh.Y;
            var below = Math.Clamp((hip.Y - knee) / MathF.Max(1e-3f, thigh.Length()), -0.9f, 0.9f);
            var bend = Quaternion.Concatenate(Quaternion.Concatenate(Quaternion.Conjugate(facing),
                Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.Asin(below) - (0.5f * MathF.PI))), facing);
            var t = _world.GetState(leg.Thigh);
            _world.SetDynamicPose(leg.Thigh, hip + Vector3.Transform(t.Position - hip, bend), Quaternion.Concatenate(t.Orientation, bend));
            var moved = Vector3.Transform(thigh, bend) - thigh;
            foreach (var id in (int[])[leg.Shin, leg.Heel, leg.Toe])
            {
                var s = _world.GetState(id);
                _world.SetDynamicPose(id, s.Position + moved, s.Orientation);
            }
        }

        // 腕: 生成の姿勢は横へ広げた T 字で、隣に掛けた人の体に重なる。肩を軸に、卓の上へ前に出した向きへ回す。
        foreach (var (upper, forearm) in (ReadOnlySpan<(int, int)>)[ArmParts(Hand.Left), ArmParts(Hand.Right)])
        {
            var outward = OnPlusXSide(upper) ? 1f : -1f;
            var u = _world.GetState(upper);
            var shoulder = u.Position - Vector3.Transform(new Vector3(outward * HalfExtentsOf(upper).X, 0f, 0f), u.Orientation);
            var swing = Quaternion.Concatenate(Quaternion.Concatenate(Quaternion.Conjugate(facing),
                Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitY, -outward * SeatArmsForward), Quaternion.CreateFromAxisAngle(Vector3.UnitX, SeatArmsDown))), facing);
            foreach (var id in (int[])[upper, forearm])
            {
                var s = _world.GetState(id);
                _world.SetDynamicPose(id, shoulder + Vector3.Transform(s.Position - shoulder, swing), Quaternion.Concatenate(s.Orientation, swing));
            }
        }

        (_seated, _seatHeight) = (1f, seat);
        ResetFootwork();
    }
}
