using System.Numerics;
using MiniRing.Diagnostics;
using MiniRing.Locomotion;

namespace MiniRing.Tests;

/// <summary>
/// P0b（docs/plans/LOCOMOTION_LAYER_PLAN.md §7）: 一番のリスクの確かめ。外の補助を全部 0 にした体を、足裏の点へ配った床の力を、脚の関節トルク（ヤコビアン転置）で出すだけで
/// 4 秒立たせられるか。重さを足裏の点へ配り、各関節が先の部位（その関節から足の側）の重さと床の力を受け止めるトルクを、<see cref="Fighter.ApplyJointTorque"/> で掛ける
/// （体の中の力。外の力は 0）。重心の高さと捕捉点の誤差には、床の力だけで返す帰還を掛ける（<see cref="Dcm.CmpCommand"/>）。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class LocomotionP0bProbe
{
    private const float Dt = 1f / 240f;
    private const float G = 9.81f;

    /// <summary>3 秒に胸へ与える速さ [m/s]（P0B_PUSH="x,z"。既定は押さない）。</summary>
    private static readonly Vector3 PushSpeed = Environment.GetEnvironmentVariable("P0B_PUSH") is { } ps && ps.Split(',') is [var px, var pz]
        ? new Vector3(float.Parse(px, System.Globalization.CultureInfo.InvariantCulture), 0f, float.Parse(pz, System.Globalization.CultureInfo.InvariantCulture)) : Vector3.Zero;

    /// <summary>測る長さ [秒]（P0B_SECONDS。既定 4）。</summary>
    private static readonly int Seconds = int.TryParse(Environment.GetEnvironmentVariable("P0B_SECONDS"), out var sec) ? sec : 4;

    /// <summary>脚のサーボの固さ [Hz] の上書き（P0B_SERVOHZ。既定は変えない）。サーボは検査台の床の力のトルクとは別に足される内蔵のバネ。</summary>
    private static readonly float? ServoHzOverride = float.TryParse(Environment.GetEnvironmentVariable("P0B_SERVOHZ"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var sh) ? sh : null;

    /// <summary>構えのかかとの上げ（度）。既定の構えは母指球に乗ってかかとを浮かせる（P0B_HEEL で変えられる。0 = 平らな足）。</summary>
    private static readonly float P0bHeelRaise = float.TryParse(Environment.GetEnvironmentVariable("P0B_HEEL"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var hr) ? hr : 0f;

    /// <summary>外の補助を全部絞った体: ホバー・起こす回り・足を引く対・体を足の上へ運ぶ力は、補助 0 で使われない。脚の関節は固く、脛は立っている間は床から外す。</summary>
    internal static FighterTuning Bare(float legHz = -1f, float ankleLimitHz = 0f, bool shin = true, float servoHz = -1f) => FighterTuning.HybridPunch with
    {
        JointSupportAssist = 0f,
        HoverGravityShare = 0f,
        JointGravityTorqueShare = 0f,
        HoverLegHeightTarget = 0f,
        LegJointHz = legHz >= 0f ? legHz : (float.TryParse(Environment.GetEnvironmentVariable("P0B_LEGHZ"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var lh) ? lh : 30f),
        LegServoHz = servoHz >= 0f ? servoHz : (ServoHzOverride ?? FighterTuning.HybridPunch.LegServoHz),
        AnkleLimitHz = ankleLimitHz,
        ShinClearsFloor = shin,
        // 足の運び（今の計画）は踏み出さない: 踏み出すと脚のサーボが足を持ち上げ、P0b の測りを乱す（層では足の運びを使わない）。
        Footwork = FighterTuning.HybridPunch.Footwork with { StepThreshold = 100f, CaptureMargin = 100f, YawThresholdDegrees = 1000f, HeelRaiseDegrees = P0bHeelRaise, PivotHeelRaiseDegrees = 0f },
    };

    /// <summary>検査台の制御: 毎物理の歩に、床の力を配って関節トルクで出す（外の力は掛けない）。</summary>
    internal sealed class StandBench
    {
        private readonly WrenchDistribution _distribution;
        private readonly float _captureRate;
        private readonly float _heightGain;
        private readonly float _heightDamp;
        private readonly float _mu;
        private readonly float _trunkKp;
        private readonly float _trunkKd;
        private readonly float _footKp;
        private readonly float _footKd;
        private bool _started;
        private int _calls;
        private float _zRef;
        private Vector2 _xiRef;

        public StandBench(float weight, float captureRate, float heightGain, float heightDamp, float mu = 0.5f, float trunkKp = 0f, float trunkKd = 0f, float footKp = 0f, float footKd = 0f)
        {
            _footKp = footKp;
            _footKd = footKd;
            _trunkKp = trunkKp;
            _trunkKd = trunkKd;
            _distribution = new WrenchDistribution(weight, 0.2f);
            _captureRate = captureRate;
            _heightGain = heightGain;
            _heightDamp = heightDamp;
            _mu = mu;
        }

        /// <summary>直前の歩で配った力の合計（床反力の水平・垂直）。</summary>
        public Vector3 DistributedTotal { get; private set; }

        public int Grounded { get; private set; }

        public float Omega { get; private set; }

        public Vector2 CaptureError { get; private set; }

        public bool Residual { get; private set; }

        public void Run(Fighter f, float dt)
        {
            var state = LocomotionState.Measure(f, BoxingGame.RingSurfaceHeight, LocomotionParameters.Default);
            Grounded = state.GroundedCount;
            if (state.GroundedCount < 3)
            {
                DistributedTotal = Vector3.Zero;
                return;
            }

            // 立ち姿が落ち着く（1 秒）まで帰還を掛けない（重さの先出しだけ）。生成直後は体が沈んでいる途中で、その高さを基準にすると目標がずれる。
            var armed = ++_calls >= 240;
            if (armed && !_started)
            {
                _started = true;
                _zRef = state.Com.Y - state.FloorY;
                _xiRef = state.ComXZ;
            }

            var z = state.Com.Y - state.FloorY;
            Omega = state.Omega;
            CaptureError = armed ? state.Capture - _xiRef : Vector2.Zero;
            var p = armed && _captureRate > 0f
                ? Dcm.CmpCommand(state.Capture, Vector2.Zero, _xiRef, state.Omega, _captureRate)
                : state.ComXZ;
            var horizontal = Dcm.HorizontalForce(state.Mass, state.ComXZ, p, state.Omega);
            var fz = armed ? state.Mass * (G + (_heightGain * (_zRef - z)) - (_heightDamp * state.ComVelocity.Y)) : state.Mass * G;
            var force = new Vector3(horizontal.X, MathF.Max(0f, fz), horizontal.Y);
            // 床の点 p に掛かる力 F の、重心まわりのモーメント。
            var moment = Vector3.Cross(new Vector3(p.X, state.FloorY, p.Y) - state.Com, force);
            if (armed && _trunkKp > 0f)
            {
                // 胴（骨盤と胸の上向きの平均）を鉛直へ戻す回り: 上体を回す内力（股の関節トルク）の反作用は、足が床から受けるモーメントで受ける（床のモーメント = 上体を回すトルク）。
                var up = Vector3.Normalize(Vector3.Transform(Vector3.UnitY, f.World.GetState(f.Parts.Pelvis).Orientation) + Vector3.Transform(Vector3.UnitY, f.World.GetState(f.Parts.Chest).Orientation));
                var spin = f.World.GetState(f.Parts.Pelvis).AngularVelocity;
                var trunk = (_trunkKp * Vector3.Cross(up, Vector3.UnitY)) - (_trunkKd * new Vector3(spin.X, 0f, spin.Z));
                moment += trunk;
            }

            var points = new List<ContactPoint>(16);
            var owners = new List<int>(16);
            for (var i = 0; i < state.Points.Count; i++)
            {
                if (state.Grounded[i])
                {
                    points.Add(new ContactPoint(state.Points[i].Position, Vector3.UnitY, _mu));
                    owners.Add(i);
                }
            }

            var forces = new Vector3[points.Count];
            var solution = _distribution.Solve(points.ToArray(), state.Com, new Wrench(force, moment), [], forces, [], []);
            Residual = solution.Residual.Force.Length() > 0.05f * state.Mass * G;
            var total = Vector3.Zero;
            foreach (var v in forces)
            {
                total += v;
            }

            DistributedTotal = total;

            // 各点の力を、点の剛体ごとに集める（ワールドの点と力）。
            var byBody = new Dictionary<int, List<(Vector3 Point, Vector3 Force)>>();
            for (var k = 0; k < owners.Count; k++)
            {
                var sp = state.Points[owners[k]];
                if (!byBody.TryGetValue(sp.Body, out var list))
                {
                    list = [];
                    byBody[sp.Body] = list;
                }

                list.Add((sp.Position, forces[k]));
            }

            var gravity = new Vector3(0f, -G, 0f);
            for (var foot = 0; foot < 2; foot++)
            {
                var c = f.GetLegChain(foot);
                // 関節 = (親, 子, 中心, 子から先の剛体)。子から先の剛体の重さと、その剛体に付いた床の点の力を受け止めるトルク。
                (int Parent, int Child, Vector3 Center, int[] Subtree)[] joints =
                [
                    (c.Pelvis, c.Thigh, c.Hip, [c.Thigh, c.Shin, c.Heel, c.Toe]),
                    (c.Thigh, c.Shin, c.Knee, [c.Shin, c.Heel, c.Toe]),
                    (c.Shin, c.Heel, c.Ankle, [c.Heel, c.Toe]),
                    (c.Heel, c.Toe, c.Ball, [c.Toe]),
                ];
                foreach (var (parent, child, center, subtree) in joints)
                {
                    var sum = Vector3.Zero;
                    foreach (var body in subtree)
                    {
                        var s = f.World.GetState(body);
                        sum += Vector3.Cross(s.Position - center, gravity * f.World.GetMass(body));
                        if (byBody.TryGetValue(body, out var list))
                        {
                            foreach (var (point, fp) in list)
                            {
                                sum += Vector3.Cross(point - center, fp);
                            }
                        }
                    }

                    var torque = -sum;
                    if (_footKp > 0f && (child == c.Heel || child == c.Toe))
                    {
                        // 足裏の向き（かかと・つま先の箱の上向きを鉛直へ）の PD: 足が転がると着く点が減るので、足裏を床に平らに保つ。
                        // 足首ではかかと、母指球ではつま先を、世界の鉛直へ向ける（ワールドの角速度で減衰）。
                        var s = f.World.GetState(child);
                        var up = Vector3.Transform(Vector3.UnitY, s.Orientation);
                        var w = s.AngularVelocity;
                        // 利得は固有振動数（_footKp [Hz]、減衰比 1）で与え、慣性（一番小さい主慣性: 軽い軸で明示積分が発散しない）に掛ける。
                        var inertia = f.World.GetLocalInertiaDiagonal(child);
                        var i = MathF.Min(inertia.X, MathF.Min(inertia.Y, inertia.Z));
                        var wn = 2f * MathF.PI * _footKp;
                        torque += i * ((wn * wn * Vector3.Cross(up, Vector3.UnitY)) - (2f * wn * new Vector3(w.X, 0f, w.Z)));
                    }

                    f.ApplyJointTorque(parent, child, torque, dt);
                }
            }
        }
    }

    /// <summary>外の補助 0 の体を、床の力の配りだけ（重さの先出し + 帰還）で 4 秒立たせ、外の力・立つ高さ・床の力の差・関節の隙間を測る。</summary>
    [TestMethod]
    public void P0b_StandsOnTheSolesAlone()
    {
        var configs = new (string Name, FighterTuning Tuning, float CaptureRate, float HeightGain, float Trunk, float FootKp)[]
        {
            ("重さだけ（帰還なし）", Bare(), 0f, 0f, 0f, 0f),
            ("重さ + 高さの帰還", Bare(), 0f, 400f, 0f, 0f),
            ("重さ + 高さ + 捕捉点の帰還 k=4", Bare(), 4f, 400f, 0f, 0f),
            ("同 + 胴の起こし 1500", Bare(), 4f, 400f, 1500f, 0f),
            ("同 + 胴の起こし 4000", Bare(), 4f, 400f, 4000f, 0f),
            ("胴の起こしだけ 1500", Bare(), 0f, 400f, 1500f, 0f),
            ("同 k=8 + 胴 4000", Bare(), 8f, 400f, 4000f, 0f),
            ("足裏PD 5Hz 重さだけ", Bare(), 0f, 0f, 0f, 5f),
            ("足裏PD 10Hz 重さだけ", Bare(), 0f, 0f, 0f, 10f),
            ("足裏PD 20Hz 重さだけ", Bare(), 0f, 0f, 0f, 20f),
            ("足裏PD 10Hz + 高さ + 捕捉 k=4", Bare(), 4f, 400f, 0f, 10f),
            ("足裏PD 20Hz + 高さ + 捕捉 k=4", Bare(), 4f, 400f, 0f, 20f),
            ("足裏PD 10Hz + 高さ + 捕捉 k=4 + 胴 1500", Bare(), 4f, 400f, 1500f, 10f),
        };
        if (int.TryParse(Environment.GetEnvironmentVariable("P0B_ITER"), out var iter) && iter > 0)
        {
            // ソルバーの速度反復の数（既定 8）。
            Aigis.Physics.PhysicsWorld.DefaultVelocityIterationCount = iter;
        }
        if (float.TryParse(Environment.GetEnvironmentVariable("P0B_SUBSTEP"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var rate0) && rate0 > 0f)
        {
            // 下位ステップの速さ [Hz]（P0b の逃げ道: 試合の既定は 240 Hz）。ホストの 1/240 秒を割る。
            BoxingGame.DefaultSubstepRate = rate0;
        }

        var only = Environment.GetEnvironmentVariable("P0B_ONLY");
        var timeline = Environment.GetEnvironmentVariable("P0B_TIMELINE") == "1";
        foreach (var (name, tuning, rate, gain, trunk, footKp) in configs)
        {
            if (!string.IsNullOrEmpty(only) && !name.Contains(only, StringComparison.Ordinal))
            {
                continue;
            }

            using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
            var cpu = game.Cpu;
            var bench = new StandBench(cpu.TotalMass * G, rate, gain, 2f * MathF.Sqrt(gain) * 0.7f, 0.5f, trunk, trunk > 0f ? 0.07f * trunk : 0f, footKp, 0f);
            cpu.ControlHook = bench.Run;
            using var ledger = new BalanceLedger(game, g => g.Cpu);
            var frames = new List<BalanceFrame>();
            var downAt = float.NaN;
            var minHeight = float.MaxValue;
            var maxGap = 0f;
            var diff = new List<float>();
            var biasSum = Vector3.Zero;
            for (var i = 0; i < 240 * Seconds; i++)
            {
                var t = (i + 1) * Dt;
                if (i == 240 * 3 && PushSpeed != Vector3.Zero)
                {
                    // 胸への衝撃（P0B_PUSH="x,z" m/s）: 立っている体が捕捉点の帰還で戻るか。
                    game.World.ApplyLinearImpulse(cpu.Parts.Chest, PushSpeed * game.World.GetMass(cpu.Parts.Chest));
                }

                game.Step(default, Dt);
                if (ledger.Record(t, Dt) is { } frame)
                {
                    frames.Add(frame);
                    if (t > 1f && float.IsNaN(downAt))
                    {
                        // 直前の歩で配った床の力の合計と、床が実際に出した力の差（体重比）。立っている間だけ。
                        diff.Add((bench.DistributedTotal - frame.Ground).Length() / frame.Weight);
                        biasSum += (bench.DistributedTotal - frame.Ground) / frame.Weight;
                    }

                    if (timeline && i % 24 == 23)
                    {
                        var s = LocomotionState.Measure(cpu, BoxingGame.RingSurfaceHeight, LocomotionParameters.Default);
                        var ch = cpu.GetLegChain(0);
                        float Tilt(int body) => MathF.Asin(Math.Clamp(Vector3.Transform(Vector3.UnitY, cpu.World.GetState(body).Orientation).Z, -1f, 1f)) * 180f / MathF.PI;
                        var sup = s.Support;
                        Console.WriteLine(FormattableString.Invariant(
                            $"      足0 かかとの傾き {Tilt(ch.Heel):0.0}° つま先 {Tilt(ch.Toe):0.0}° 脛 {Tilt(ch.Shin):0.0}° 腿 {Tilt(ch.Thigh):0.0}°  重心z-足首z {(s.Com.Z - ch.Ankle.Z) * 100f:0.0} cm  足首高 {(ch.Ankle.Y - BoxingGame.RingSurfaceHeight) * 100f:0.0} cm  骨盤の傾き {Tilt(cpu.Parts.Pelvis):0.0}° 胸 {Tilt(cpu.Parts.Chest):0.0}° 足首 目標 {cpu.Ankle(0).Target * 180f / MathF.PI:0.0}° 実 {cpu.Ankle(0).Actual * 180f / MathF.PI:0.0}°"));
                        Console.WriteLine(FormattableString.Invariant(
                            $"    t={t:0.00} 骨盤高 {cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:0.00} 重心高 {s.Com.Y - s.FloorY:0.00} 起立度 {cpu.Uprightness:0.00} 重心の支えからのずれ {Vector2.Distance(SoleGeometry.NearestInside(s.ComXZ, s.Support), s.ComXZ) * 100f:0.0} cm 着いた点 {s.GroundedCount} 足の荷重 {s.FootLoad[0] / Dt:0}/{s.FootLoad[1] / Dt:0} N 配った {bench.DistributedTotal.Y:0} N 床 {frame.Ground.Y:0} N  水平 配 {bench.DistributedTotal.X:0},{bench.DistributedTotal.Z:0} 床 {frame.Ground.X:0},{frame.Ground.Z:0}"));
                    }
                }

                minHeight = MathF.Min(minHeight, cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight);
                if (float.IsNaN(downAt) && cpu.State != FighterState.Standing)
                {
                    downAt = t;
                }

                if (t > 1f)
                {
                    foreach (var kind in new[]
                    {
                        Aigis.Physics.HumanoidRagdoll.RagdollJoint.LeftHip, Aigis.Physics.HumanoidRagdoll.RagdollJoint.RightHip,
                        Aigis.Physics.HumanoidRagdoll.RagdollJoint.LeftKnee, Aigis.Physics.HumanoidRagdoll.RagdollJoint.RightKnee,
                        Aigis.Physics.HumanoidRagdoll.RagdollJoint.LeftAnkle, Aigis.Physics.HumanoidRagdoll.RagdollJoint.RightAnkle,
                    })
                    {
                        maxGap = MathF.Max(maxGap, cpu.JointGap(kind) ?? 0f);
                    }
                }
            }

            var window = frames.Where(f => f.Time > 1f).ToList();
            double Mean(Func<BalanceFrame, float> x) => window.Count == 0 ? double.NaN : window.Average(x);
            var top = window.SelectMany(f => f.Sources.Select(s => (s.Source, Force: s.Force.Length() / f.Weight)))
                .GroupBy(x => x.Source).Select(g => (Source: g.Key, Force: g.Average(x => x.Force))).OrderByDescending(x => x.Force).Take(3);
            Console.WriteLine(FormattableString.Invariant(
                $"{name,-30} {(float.IsNaN(downAt) ? "立っている" : $"{downAt:0.00} 秒に倒れた")} 終わりの骨盤高 {cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:0.00} m  骨盤の最小の高さ {minHeight:0.00} m  床の上向き {Mean(f => f.Ground.Y / f.Weight) * 100:0}%W  外の力 上 {Mean(f => MathF.Abs(f.GhostForce.Y) / f.Weight) * 100:0}% 水平 {Mean(f => new Vector2(f.GhostForce.X, f.GhostForce.Z).Length() / f.Weight) * 100:0}%W  外の回り {Mean(f => f.GhostMoment.Length() / f.Weight):0.0} cm  配った力と床の力の差 {(diff.Count > 0 ? diff.Average() * 100f : double.NaN):0.0}%W（最大 {(diff.Count > 0 ? diff.Max() * 100f : double.NaN):0}、時間平均の差 {(diff.Count > 0 ? (biasSum / diff.Count).Length() * 100f : double.NaN):0.0}%W）  関節の隙間 最大 {maxGap * 100f:0.0} cm  回りの残り {Mean(f => f.ResidualMoment.Length() / f.Weight):0.0} cm  着いた点 {bench.Grounded}"));
            foreach (var (source, force) in top)
            {
                Console.WriteLine(FormattableString.Invariant($"      {source,-34} 合計 {force * 100:0}%W"));
            }
        }
    }
}
