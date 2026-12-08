using MiniRing.Body;
using System.Numerics;
using Aigis.Physics;

namespace GaitSpike;

internal enum Timing
{
    /// <summary>SIMBICON: 状態の時計 + 足が着いたら次の状態へ。</summary>
    Simbicon,

    /// <summary>CPG: 二つの位相振動子を逆位相へ引き合わせる。足の接地は見ない（開ループ）。</summary>
    Cpg,

    /// <summary>CPG + 足が着いた瞬間に位相を引き寄せる（感覚による同調）。</summary>
    CpgEntrained,
}

internal sealed class BipedConfig
{
    public Timing Timing = Timing.Simbicon;
    public bool Smooth; // 目標の経路を滑らかに（CPG 向き）

    // 体
    public float PelvisHalfX = 0.20f; // 広い腰（足の間 0.29 m）。左右の釣り合いを助ける近道
    public float HipForce = 450f;
    public float KneeForce = 450f;
    public float AnkleForce = 250f;
    public float ServoHz = 20f;
    public float ServoSpeed = 40f;
    public bool LatCapture;
    public float LatMargin = 0.10f;
    public float LegLen = 0.65f;
    public bool Boom;
    public float BoomK = 20000f;
    public float BoomC = 1000f;
    public float BoomRollK = 4000f;
    public float BoomRollC = 300f;
    public float BoomYawK = 1500f;
    public float BoomYawC = 150f;
    public float AnchorHz = 60f;
    public float FootMass = 3f; // 接地の有効質量（軽い足は 17.87 Hz の床の接触で体重に負けて沈む）
    public float JointMotorScale = 0.1f; // ラグドールの受動の減衰（既定 75 N·m はサーボと喧嘩する）

    // 歩容（SIMBICON の表: 周期・目標・フィードバック）
    public float Period = 0.7f;
    public float Cd = 0.5f;
    public float Cv = 0.2f;
    public float SwingFlex0 = 0.05f;
    public float LiftFlex = 0.45f;
    public float LiftKnee = 1.0f;
    public float ReachKnee = 0.1f;
    public float StanceKnee = 0.08f;
    public float TorsoLean = 0.05f;
    public float KTorso = 1.2f;
    public float KTorsoD = 0.15f;
    public float KRoll = 1.0f;
    public float KRollD = 0.1f;
    public float KLat = 1.5f;
    public float Phi0 = 0.03f;
    public float CdLat = 0.6f;
    public float CvLat = 0.25f;
    public float CpgCoupling = 3f;
    public float EntrainRate = 12f;
    public float StartSpeed = 0.5f;
}

internal sealed class Biped : IDisposable
{
    private const float Dt = 1f / 240f;

    private readonly BipedConfig _c;
    private readonly int[] _all;
    private readonly HumanoidRagdoll.HalfExtents _h;
    private readonly int[] _thigh, _shin, _foot, _hip, _knee, _ankle;
    private readonly float[] _sigma = [-1f, 1f]; // 0 = 左（-X）, 1 = 右（+X）

    // 時計
    private int _swingLeg = 1;
    private float _t;
    private readonly float[] _u = [0f, 0.5f];
    private float _time;
    private bool _started;

    public PhysicsWorld World { get; }

    public HumanoidRagdoll.Parts P { get; }

    public Recorder Rec { get; }

    public float Time => _time;

    // 結果
    public float FellAt { get; private set; } = -1f;

    public int Steps { get; private set; }

    public float MaxPitch { get; private set; }

    public float MaxRoll { get; private set; }

    public float LastStepTime { get; private set; }

    public readonly List<float> StepIntervals = [];

    private Biped(PhysicsWorld world, HumanoidRagdoll.Parts parts, HumanoidRagdoll.HalfExtents h, BipedConfig c, HumanoidRagdoll.LegServos s)
    {
        World = world;
        P = parts;
        _h = h;
        _c = c;
        _all = parts.All;
        _thigh = [parts.LeftThigh, parts.RightThigh];
        _shin = [parts.LeftShin, parts.RightShin];
        _foot = [parts.LeftFoot, parts.RightFoot];
        _hip = [s.LeftHip, s.RightHip];
        _knee = [s.LeftKnee, s.RightKnee];
        _ankle = [s.LeftAnkle, s.RightAnkle];
        Rec = new Recorder(world);
        Rec.Track(parts.Pelvis, "pelvis", h.Pelvis);
        Rec.Track(parts.Chest, "chest", h.Chest);
        Rec.Track(parts.Head, "head", h.Head);
        Rec.Track(parts.LeftUpperArm, "l_uarm", h.UpperArm);
        Rec.Track(parts.RightUpperArm, "r_uarm", h.UpperArm);
        Rec.Track(parts.LeftForearm, "l_farm", h.Forearm);
        Rec.Track(parts.RightForearm, "r_farm", h.Forearm);
        Rec.Track(parts.LeftThigh, "l_thigh", h.Thigh);
        Rec.Track(parts.RightThigh, "r_thigh", h.Thigh);
        Rec.Track(parts.LeftShin, "l_shin", h.Shin);
        Rec.Track(parts.RightShin, "r_shin", h.Shin);
        Rec.Track(parts.LeftFoot, "l_foot", h.Foot);
        Rec.Track(parts.RightFoot, "r_foot", h.Foot);
    }

    public static Biped Create(BipedConfig c)
    {
        var world = new PhysicsWorld();
        world.AddStaticBox(new Vector3(0f, -1f, 0f), new Vector3(300f, 1f, 300f));
        var half = HumanoidRagdoll.HalfExtents.Default with { Pelvis = new Vector3(c.PelvisHalfX, 0.09f, 0.10f) };
        var masses = new HumanoidRagdoll.MassDistribution(10f, 20f, 5f, 2f, 1.3f, 8f, 4f, c.FootMass);
        var (parts, h, joints) = HumanoidRagdoll.BuildDetachable(world, new Vector3(0f, 0.873f, 0f), "b", masses, half, jointMotorScale: c.JointMotorScale);

        // 胴は一枚の剛体（SIMBICON の胴）: 背骨と首を溶接で置き換える。
        foreach (var joint in joints)
        {
            if (joint.Joint is HumanoidRagdoll.RagdollJoint.Spine or HumanoidRagdoll.RagdollJoint.Neck)
            {
                foreach (var id in joint.AllConstraintIds)
                {
                    world.RemoveConstraint(id, forget: true);
                }
            }
        }

        world.AddWeld(parts.Pelvis, parts.Chest, frequency: 60f);
        world.AddWeld(parts.Chest, parts.Head, frequency: 60f);

        // 脚の関節の固定バネ（既定 8.9 Hz は体重で 1 関節あたり数 cm 沈む）。240 Hz の歩みで安定に解ける範囲へ上げる。
        foreach (var joint in joints)
        {
            if (joint.Joint is HumanoidRagdoll.RagdollJoint.LeftHip or HumanoidRagdoll.RagdollJoint.RightHip
                or HumanoidRagdoll.RagdollJoint.LeftKnee or HumanoidRagdoll.RagdollJoint.RightKnee
                or HumanoidRagdoll.RagdollJoint.LeftAnkle or HumanoidRagdoll.RagdollJoint.RightAnkle)
            {
                world.SetJointSpring(joint.PrimaryConstraintId, c.AnchorHz, 1f);
            }
        }

        var s = HumanoidRagdoll.AddLegServos(world, parts, c.ServoHz, anklePitchMaxForce: c.AnkleForce, kneeMaxForce: c.KneeForce);
        world.SetAngularServoSettings(s.LeftHip, c.ServoHz, c.HipForce, 1f, c.ServoSpeed);
        world.SetAngularServoSettings(s.RightHip, c.ServoHz, c.HipForce, 1f, c.ServoSpeed);
        foreach (var id in new[] { s.LeftKnee, s.RightKnee })
        {
            world.SetTwistServoSettings(id, c.ServoHz, c.KneeForce, 1f, c.ServoSpeed);
        }

        foreach (var id in new[] { s.LeftAnkle, s.RightAnkle })
        {
            world.SetTwistServoSettings(id, c.ServoHz, c.AnkleForce, 1f, c.ServoSpeed);
        }

        return new Biped(world, parts, h, c, s);
    }

    public void Dispose() => World.Dispose();

    private readonly bool[] _lifted = [false, false];
    private Vector3 _comV;

    /// <summary>足が持ち上がったことがあり（_lifted）、いま床の高さまで降りてきた。</summary>
    private bool Contact(int leg)
    {
        var low = U.LowestY(World, _foot[leg], _h.Foot);
        if (low > 0.04f)
        {
            _lifted[leg] = true;
        }

        var v = World.GetState(_foot[leg]).LinearVelocity.Y;
        return _lifted[leg] && low < 0.012f && v < 0.35f;
    }

    /// <summary>1 歩（1/240 s）進める。</summary>
    public void Step()
    {
        if (FellAt < 0f)
        {
            Control();
        }

        World.Step(Dt);
        _time += Dt;
        var pelvis = World.GetState(P.Pelvis);
        MaxPitch = MathF.Max(MaxPitch, MathF.Abs(U.PitchX(pelvis.Orientation)));
        MaxRoll = MathF.Max(MaxRoll, MathF.Abs(U.RollZ(pelvis.Orientation)));
        if (FellAt < 0f && (pelvis.Position.Y < 0.5f || MathF.Abs(U.PitchX(pelvis.Orientation)) > 1.0f || MathF.Abs(U.RollZ(pelvis.Orientation)) > 1.0f))
        {
            FellAt = _time;
        }
    }

    private void Control()
    {
        var pelvis = World.GetState(P.Pelvis);
        var pX = U.PitchX(pelvis.Orientation);
        var pZ = U.RollZ(pelvis.Orientation);
        var com = U.BodyCom(World, _all, out var comV, out var mass);
        _comV = comV;

        if (!_started && _time > 0.4f)
        {
            _started = true;
            foreach (var id in _all)
            {
                World.ApplyLinearImpulse(id, new Vector3(0f, 0f, _c.StartSpeed * World.GetMass(id)));
            }
        }

        // 時計
        bool[] stance = [true, true];
        var s = new float[2];
        if (_time > 0.4f)
        {
            switch (_c.Timing)
            {
                case Timing.Simbicon:
                    _t += Dt;
                    var half = _c.Period * 0.5f;
                    var progress = _t / half;
                    var swing = _swingLeg;
                    var contact = Contact(swing);
                    if ((progress > 0.4f && contact) || _t > half + 0.25f)
                    {
                        Steps++;
                        StepIntervals.Add(_time - LastStepTime);
                        LastStepTime = _time;
                        _lifted[0] = false;
                        _lifted[1] = false;
                        _swingLeg = 1 - _swingLeg;
                        _t = 0f;
                        swing = _swingLeg;
                        progress = 0f;
                    }

                    stance[swing] = false;
                    s[swing] = MathF.Min(1f, progress);
                    break;
                default:
                    AdvanceCpg();
                    for (var i = 0; i < 2; i++)
                    {
                        stance[i] = _u[i] >= 0.5f;
                        s[i] = _u[i] < 0.5f ? _u[i] / 0.5f : 0f;
                    }

                    break;
            }
        }

        if (_c.Boom)
        {
            // 左右・ロール・ヨーだけを仮想のブームで止める（前後は自由）。調査用: 前後の SIMBICON だけを切り出して試す。
            var yaw = MathF.Atan2(Vector3.Transform(Vector3.UnitZ, pelvis.Orientation).X, Vector3.Transform(Vector3.UnitZ, pelvis.Orientation).Z);
            var fx = (-_c.BoomK * pelvis.Position.X) - (_c.BoomC * pelvis.LinearVelocity.X);
            World.ApplyLinearImpulse(P.Pelvis, new Vector3(fx * Dt, 0f, 0f));
            var torque = new Vector3(
                0f,
                (-_c.BoomYawK * yaw) - (_c.BoomYawC * pelvis.AngularVelocity.Y),
                (-_c.BoomRollK * pZ) - (_c.BoomRollC * pelvis.AngularVelocity.Z));
            World.ApplyAngularImpulse(P.Pelvis, torque * Dt);
        }

        // 足が着いているほう（フィードバックの基準）: 両方なら低いほう。
        var anchor = stance[0] && !stance[1] ? 0 : stance[1] && !stance[0] ? 1 : (World.GetState(_foot[0]).Position.Y <= World.GetState(_foot[1]).Position.Y ? 0 : 1);
        var anchorPos = World.GetState(_foot[anchor]).Position;
        var d = com.Z - anchorPos.Z;
        var v = comV.Z;
        // 横: 振り出す側（遊脚の側）から見た量
        var wingSide = -_sigma[anchor];
        var dLat = wingSide * (com.X - anchorPos.X);
        var vLat = wingSide * comV.X;

        for (var leg = 0; leg < 2; leg++)
        {
            DriveLeg(leg, stance[leg], s[leg], pelvis, pX, pZ, d, v, dLat, vLat, com, anchorPos);
        }

        if (Trace && (int)(_time * 240f) % 24 == 0)
        {
            var lh = U.LowestY(World, _foot[0], _h.Foot);
            var rh = U.LowestY(World, _foot[1], _h.Foot);
            if (TraceJoints)
            {
                for (var leg = 0; leg < 2; leg++)
                {
                    var th = World.GetState(_thigh[leg]);
                    var sh = World.GetState(_shin[leg]);
                    var ft = World.GetState(_foot[leg]);
                    var (rx, rz) = U.RelativeXZ(pelvis.Orientation, th.Orientation);
                    Console.WriteLine($"   leg{leg} y: thigh={th.Position.Y - pelvis.Position.Y:+0.00;-0.00} shin={sh.Position.Y - pelvis.Position.Y:+0.00;-0.00} foot={ft.Position.Y - pelvis.Position.Y:+0.00;-0.00}  x: thigh={th.Position.X - pelvis.Position.X:+0.00;-0.00} shin={sh.Position.X - pelvis.Position.X:+0.00;-0.00} foot={ft.Position.X - pelvis.Position.X:+0.00;-0.00}");
                    Console.WriteLine($"   leg{leg} hipRel x={rx:+0.00;-0.00} z={rz:+0.00;-0.00} thighX={U.PitchX(th.Orientation):+0.00;-0.00} shinX={U.PitchX(sh.Orientation):+0.00;-0.00} footX={U.PitchX(ft.Orientation):+0.00;-0.00} thighZ={U.RollZ(th.Orientation):+0.00;-0.00}");
                }
            }

            Console.WriteLine($"t={_time:0.00} swing={(stance[0] ? (stance[1] ? "-" : "R") : "L")} s={Math.Max(s[0], s[1]):0.00} pitch={pX:+0.00;-0.00} roll={pZ:+0.00;-0.00} d={d:+0.00;-0.00} v={v:+0.00;-0.00} dLat={dLat:+0.00;-0.00} vLat={vLat:+0.00;-0.00} comX={com.X:+0.00;-0.00} footY L={lh:0.00} R={rh:0.00} pelvisY={pelvis.Position.Y:0.00}");
        }
    }

    public bool Trace { get; set; }

    public bool TraceJoints { get; set; }

    private void AdvanceCpg()
    {
        var f = 1f / _c.Period;
        for (var i = 0; i < 2; i++)
        {
            var j = 1 - i;
            var coupling = _c.CpgCoupling * MathF.Sin(2f * MathF.PI * (_u[j] - _u[i] - 0.5f)) / (2f * MathF.PI);
            var du = f + coupling;
            var touching = Contact(i);
            if (_c.Timing == Timing.CpgEntrained && _u[i] > 0.3f && _u[i] < 0.5f && touching)
            {
                du += _c.EntrainRate * (0.5f - _u[i]);
                if (_u[i] > 0.45f)
                {
                    Steps++;
                    StepIntervals.Add(_time - LastStepTime);
                    LastStepTime = _time;
                }
            }

            _u[i] += du * Dt;
        }

        for (var i = 0; i < 2; i++)
        {
            var wrapped = _u[i] >= 1f;
            _u[i] -= MathF.Floor(_u[i]);
            if (wrapped)
            {
                _lifted[i] = false;
            }
        }

        if (_c.Timing == Timing.Cpg)
        {
            // 開ループでは歩数は時計で数える（u が 0.5 を跨いだとき）。
            for (var i = 0; i < 2; i++)
            {
                if (_u[i] >= 0.5f && _u[i] < 0.5f + (1.5f * Dt / _c.Period))
                {
                    Steps++;
                }
            }
        }
    }

    private void DriveLeg(int leg, bool stance, float s, BodyState pelvis, float pX, float pZ, float d, float v, float dLat, float vLat, Vector3 com, Vector3 anchor)
    {
        var thigh = World.GetState(_thigh[leg]);
        var shin = World.GetState(_shin[leg]);
        var (rx, rz) = U.RelativeXZ(pelvis.Orientation, thigh.Orientation);
        float targetX, targetZ, knee, ankleDesired;
        if (_c.Boom && _time > 0.4f && !stance)
        {
            // 前後だけ（ブームが左右を止める）: 遊脚は前後の SIMBICON の式、左右は鉛直。
            float flexB;
            float kneeB;
            if (_c.Smooth)
            {
                var target = _c.SwingFlex0 + (_c.Cd * d) + (_c.Cv * v);
                flexB = Lerp(-0.1f, target, U.Smooth(s));
                kneeB = _c.ReachKnee + ((_c.LiftKnee - _c.ReachKnee) * MathF.Pow(MathF.Sin(MathF.PI * s), 1.5f));
            }
            else if (s < 0.5f)
            {
                flexB = _c.LiftFlex;
                kneeB = _c.LiftKnee;
            }
            else
            {
                flexB = _c.SwingFlex0 + (_c.Cd * d) + (_c.Cv * v);
                kneeB = _c.ReachKnee;
            }

            targetX = -flexB - pX;
            targetZ = -pZ;
            knee = kneeB;
            ankleDesired = -0.12f;
        }
        else if (_c.Boom && _time > 0.4f)
        {
            targetX = rx + (_c.KTorso * (pX - _c.TorsoLean)) + (_c.KTorsoD * pelvis.AngularVelocity.X);
            targetZ = -pZ;
            knee = _c.StanceKnee;
            ankleDesired = 0f;
        }
        else if (_time <= 0.4f)
        {
            // 立ち上がり: 前後は胴の PD（腿は追従）、左右は腿を世界の鉛直に保つ（両足が着いている間の開脚を止める）。
            targetX = rx + (_c.KTorso * (pX - _c.TorsoLean)) + (_c.KTorsoD * pelvis.AngularVelocity.X);
            targetZ = -pZ;
            knee = _c.StanceKnee;
            ankleDesired = 0f;
        }
        else if (stance)
        {
            var dPitch = pX - _c.TorsoLean;
            targetX = rx + (_c.KTorso * dPitch) + (_c.KTorsoD * pelvis.AngularVelocity.X);
            var footX = World.GetState(_foot[leg]).Position.X;
            targetZ = rz + (_c.KRoll * pZ) + (_c.KRollD * pelvis.AngularVelocity.Z) + (_c.KLat * (com.X - footX));
            knee = _c.StanceKnee;
            ankleDesired = 0f;
        }
        else
        {
            float flex;
            if (_c.Smooth)
            {
                var target = _c.SwingFlex0 + (_c.Cd * d) + (_c.Cv * v);
                flex = Lerp(-0.1f, target, U.Smooth(s));
                knee = _c.ReachKnee + ((_c.LiftKnee - _c.ReachKnee) * MathF.Pow(MathF.Sin(MathF.PI * s), 1.5f));
            }
            else if (s < 0.5f)
            {
                flex = _c.LiftFlex;
                knee = _c.LiftKnee;
            }
            else
            {
                flex = _c.SwingFlex0 + (_c.Cd * d) + (_c.Cv * v);
                knee = _c.ReachKnee;
            }

            // 世界座標の腿の角（X まわり。前へ出す = 負）→ 骨盤に対する角。
            targetX = -flex - pX;
            // 横: 遊脚の足を外へ（遊脚の側へ）出す。足は +X 側へ出る向きが Z まわりの正。
            var phi = _sigma[leg] * (_c.Phi0 + (_c.CdLat * dLat) + (_c.CvLat * vLat));
            if (_c.LatCapture)
            {
                // 左右の足の置き場 = 横の捕捉点（重心 + 速さ / ω）の外側へ余白ぶん。腰の横位置からの角へ直す。
                var omega = MathF.Sqrt(9.81f / MathF.Max(0.5f, com.Y));
                var xf = com.X + (_comV.X / omega) + (_sigma[leg] * _c.LatMargin);
                var xhip = pelvis.Position.X + (_sigma[leg] * _c.PelvisHalfX * 0.65f);
                phi = MathF.Asin(U.Clamp((xf - xhip) / _c.LegLen, -0.5f, 0.5f));
            }

            targetZ = phi - pZ;
            ankleDesired = -0.12f;
        }

        World.SetAngularServoTarget(_hip[leg], Quaternion.Concatenate(U.Rx(U.Clamp(targetX, -1.3f, 1.3f)), U.Rz(U.Clamp(targetZ, -0.6f, 0.6f))));
        World.SetTwistServoTarget(_knee[leg], U.Clamp(knee, 0f, 2.2f));
        World.SetTwistServoTarget(_ankle[leg], U.Clamp(ankleDesired - U.PitchX(shin.Orientation), -0.7f, 0.7f));
    }

    private static float Lerp(float a, float b, float t) => a + ((b - a) * t);

    public Vector3 Pelvis => World.GetState(P.Pelvis).Position;
}
