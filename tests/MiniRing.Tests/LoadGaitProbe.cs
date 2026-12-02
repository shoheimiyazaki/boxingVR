using System.Numerics;
using MiniRing.Diagnostics;

namespace MiniRing.Tests;

/// <summary>
/// 足の荷重を感じて運ぶ低い層（<see cref="FighterTuning.LoadGait"/>、docs/plans/PHYSICS_FOUNDATION_PLAN.md §11）の調査。
/// 決まった入力（相手の方へ歩く）を、同じ体・同じ場面で設定ごとに回し、進む速さ・外から足す水平の力・足の荷重・踏み出しの順を数にする。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class LoadGaitProbe
{
    private const float Dt = 1f / 240f;

    /// <summary>環境変数 LOADGAIT_TIMELINE=1 で、荷重・踏み出し・足の位置の時系列（0.1 秒ごと）を出す。</summary>
    private static readonly int Interval = int.TryParse(Environment.GetEnvironmentVariable("LOADGAIT_INTERVAL"), out var n) ? n : 24;

    private static readonly float FromTime = float.TryParse(Environment.GetEnvironmentVariable("LOADGAIT_FROM"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f) ? f : 1.5f;

    private static readonly float Length = float.TryParse(Environment.GetEnvironmentVariable("LOADGAIT_LENGTH"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var l) ? l : 3f;

    private static readonly bool ShowTimeline = Environment.GetEnvironmentVariable("LOADGAIT_TIMELINE") == "1";

    /// <summary>From 秒から To 秒の間、相手の方へ Speed m/s で歩く指令（構えは守り）。</summary>
    private sealed class Approach : IFighterControl
    {
        public float Time { get; set; }

        public float Speed { get; init; } = 0.6f;

        public float From { get; init; } = 1f;

        public float To { get; init; } = 7f;

        /// <summary>0 = 相手の方、1 = 相手から離れる、2 = 相手に対して左へ回る。</summary>
        public int Direction { get; init; }

        /// <summary>Direction が 1（後退）のとき、この秒までは相手の方へ進む（コーナー始まりで後ろに余地を作る）。</summary>
        public float TurnAt { get; init; }

        public FighterCommand Read(in FighterSense s, float dt)
        {
            var face = s.OpponentChest - s.Self.Origin;
            face.Y = 0f;
            face = face.LengthSquared() > 1e-6f ? Vector3.Normalize(face) : Vector3.UnitZ;
            var left = new HandCommand(AiControl.Guard(Hand.Left, s.ArmReach), false);
            var right = new HandCommand(AiControl.Guard(Hand.Right, s.ArmReach), false);
            var way = Direction switch { 1 => Time < TurnAt ? face : -face, 2 => Vector3.Cross(Vector3.UnitY, face), _ => face };
            return new FighterCommand(Time >= From && Time < To ? way * Speed : Vector3.Zero, face, left, right);
        }
    }

    private static FighterTuning Base => FighterTuning.HybridPunch with { HoverLegHeightTarget = 1f };

    private static FighterTuning S1 => Base with { HoverGravityShare = 0f, JointGravityTorqueShare = 1f };

    private static (string Name, FighterTuning Tuning)[] Configs() =>
    [
        ("標準", FighterTuning.HybridPunch),
        ("s=1", S1),
        ("s=1 + LoadGait", S1 with { LoadGait = true }),
        ("s=1 + LoadGait + 測った荷重で配る", S1 with { LoadGait = true, LoadGaitMeasuredWeights = true }),
        ("s=0.5 + LoadGait", Base with { HoverGravityShare = 0.5f, JointGravityTorqueShare = 0.5f, LoadGait = true }),
        ("s=0 + LoadGait", Base with { LoadGait = true }),
    ];

    /// <summary>
    /// ボクシングのフットワークの見え方（軽さ）を数にする: 前進・後退・横へ 0.6 m/s の指令を 1〜5 秒、構えのままで。
    /// 踏み出しの時間・足の最高点・歩数・着地での構えの幅（前後・左右）・胴の前傾・骨盤の高さ（立っているときとの差）・追従。
    /// </summary>
    [TestMethod]
    public void Footwork_Metrics()
    {
        var only = Environment.GetEnvironmentVariable("FOOTWORK_ONLY");
        var directions = (Environment.GetEnvironmentVariable("FOOTWORK_DIRS") ?? "012").Select(c => c - '0').ToArray();
        foreach (var (name, tuning) in FootworkConfigs())
        {
            if (!string.IsNullOrEmpty(only) && !name.Contains(only, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var direction in directions)
            {
                Console.WriteLine(MeasureFootwork(name, tuning, direction, 0.6f));
            }
        }
    }

    internal static (string Name, FighterTuning Tuning)[] FootworkConfigs()
    {
        // 足の運びの調整値の組。LoadGaitStep を基にして、1 歩の時間・上げる高さ・足を引く力・かかとを上げる角度・踏み直しの閾値・歩幅などを振る。
        static FighterTuning Make(float time = 1f, float lift = 0.20f, float force = 4f, float heel = 14f, float threshold = 0.09f, float stride = 0.8f, float follow = 0.671f, float kp = 1f, float look = 0.503f, bool zmp = false, float s = 1f)
        {
            var b = FighterTuning.HybridPunch.Footwork;
            return FighterTuning.LoadGaitStep with
            {
                LoadGaitZmpLimit = zmp,
                HoverGravityShare = 1f - s,
                JointGravityTorqueShare = s,
                Footwork = b with
                {
                    StepLift = lift,
                    StepTimeMin = b.StepTimeMin * time,
                    StepTimeMax = b.StepTimeMax * time,
                    MaxFootForce = b.MaxFootForce * force,
                    HeelRaiseDegrees = heel,
                    StepThreshold = threshold,
                    MaxStride = stride,
                    FollowTime = follow,
                    FootKp = b.FootKp * kp,
                    FootKd = b.FootKd * MathF.Sqrt(kp),
                    Lookahead = look,
                },
            };
        }

        return
        [
            ("標準", FighterTuning.HybridPunch),
            ("LoadGaitStep", FighterTuning.LoadGaitStep),
            ("BoxingFootwork", FighterTuning.BoxingFootwork),
            ("同じで s=1", Make(0.6f, 0.16f, 10f, 22f, 0.14f, s: 1f)),
        ];
    }

    internal static string MeasureFootwork(string name, FighterTuning tuning, int direction, float speed)
    {
        var m = MeasureFootworkMetrics(tuning, direction, speed);
        var label = direction switch { 1 => "後退", 2 => "横", _ => "前進" };
        return FormattableString.Invariant(
            $"{name,-13} {label} | 踏み出し {m.StepSeconds * 1000f:0} ms  足の最高点 {m.ApexMean * 100f:0.0}/{m.ApexMax * 100f:0.0} cm  歩数 {m.StepsPerSecond:0.0}/秒  着地の構え 前後 {m.LandingLength * 100f:0} 左右 {m.LandingWidth * 100f:0} cm  胴の前傾 {m.LeanMean:0}° (最大 {m.LeanMax:0}°)  骨盤 立ち {m.StandHeight:0.00} → 平均 {m.HeightMean:0.00} 最小 {m.HeightMin:0.00} 上下のぶれ σ {m.HeightSigma * 100f:0.0} cm  進んだ {m.Moved * 100f:0} cm  追従 {m.Follow:0.00}  {(m.Fell ? $"倒れた {m.FellAt:0.0}s" : "倒れず")}");
    }

    /// <summary>ボクシングのフットワークの測り（<see cref="MeasureFootworkMetrics"/>）の結果。長さは m、時間は秒。</summary>
    internal sealed record FootworkMetrics(
        float StepSeconds, float ApexMean, float ApexMax, float StepsPerSecond, float LandingLength, float LandingWidth,
        float LeanMean, float LeanMax, float StandHeight, float HeightMean, float HeightMin, float HeightSigma, float Moved, float Follow, bool Fell, float FellAt);

    /// <summary>
    /// 相手の方（0）・相手から離れる（1）・相手に対して左（2）へ、<paramref name="speed"/> m/s の指令を出し、踏み出し・足の高さ・構え・胴の前傾・骨盤の高さ・追従を測る。
    /// 前進と後退はコーナー始まり（後退は、4 秒まで前へ進んでから 6.5 秒まで下がる）、横は 1 m の間合いの始まり。
    /// </summary>
    internal static FootworkMetrics MeasureFootworkMetrics(FighterTuning tuning, int direction, float speed)
    {
        // 前進と後退はコーナー始まり（相手まで 3.6 m。後退は、4 秒まで前へ進んでから 6.5 秒まで下がる: コーナーの壁・ロープに阻まれない）。横は 1 m の間合いの始まり。
        var script = new Approach { Direction = direction, Speed = speed, From = 1f, To = direction == 0 ? 5f : direction == 1 ? 6.5f : 4f, TurnAt = direction == 1 ? 4f : 0f };
        var corners = new BoxingCorners("stand", _ => script, _ => new StandGuard());
        using var game = new BoxingGame(tuning, 1, direction == 2 ? corners : corners.StartingAtCorners());
        var cpu = game.Cpu;
        var baseline = new float[2];
        var apex = new float[2];
        var previous = new[] { -1, -1 };
        var apexes = new List<float>();
        var durations = new List<float>();
        var starts = new float[2];
        var lengths = new List<float>();
        var widths = new List<float>();
        var standHeight = 0f;
        var heights = new List<float>();
        var leans = new List<float>();
        var down = false;
        var downTime = 0f;
        var follow = 0.0;
        var followTicks = 0;
        var start = cpu.PelvisPosition;
        var steps0 = 0;
        for (var i = 0; i < (int)(240 * script.To); i++)
        {
            var t = (i + 1) * Dt;
            script.Time = t;
            game.Step(default, Dt);
            if (Math.Abs(t - 0.9f) < Dt / 2f)
            {
                baseline[0] = cpu.DiagHeelHeight(0);
                baseline[1] = cpu.DiagHeelHeight(1);
                standHeight = cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight;
                steps0 = cpu.FootworkSteps;
            }

            if (t < 1f)
            {
                continue;
            }

            var swinging = cpu.DiagSwingingFoot;
            for (var f = 0; f < 2; f++)
            {
                var isSwing = swinging == f;
                if (isSwing)
                {
                    if (previous[f] != f)
                    {
                        apex[f] = 0f;
                        starts[f] = t;
                    }

                    apex[f] = MathF.Max(apex[f], cpu.DiagHeelHeight(f) - baseline[f]);
                }
                else if (previous[f] == f)
                {
                    apexes.Add(apex[f]);
                    durations.Add(t - starts[f]);
                    var face0 = game.Player.PelvisPosition - cpu.PelvisPosition;
                    face0.Y = 0f;
                    face0 = face0.LengthSquared() > 1e-6f ? Vector3.Normalize(face0) : Vector3.UnitZ;
                    var across = Vector3.Cross(Vector3.UnitY, face0);
                    var gap = cpu.DiagHeelPosition(0) - cpu.DiagHeelPosition(1);
                    lengths.Add(MathF.Abs(Vector3.Dot(gap, face0)));
                    widths.Add(MathF.Abs(Vector3.Dot(gap, across)));
                }

                previous[f] = isSwing ? f : -1;
            }

            if (ShowTimeline && i % Interval == 0 && t >= FromTime && t < FromTime + Length)
            {
                var fc = game.Player.PelvisPosition - cpu.PelvisPosition;
                fc.Y = 0f;
                fc = fc.LengthSquared() > 1e-6f ? Vector3.Normalize(fc) : Vector3.UnitZ;
                var ac = Vector3.Cross(Vector3.UnitY, fc);
                var pv = game.World.GetState(cpu.Parts.Pelvis).LinearVelocity;
                var sp = cpu.ChestPosition - cpu.PelvisPosition;
                var lead = cpu.DiagHeelPosition(0) - cpu.PelvisPosition;
                var rear = cpu.DiagHeelPosition(1) - cpu.PelvisPosition;
                var shares = cpu.FootLoadShares ?? (0f, 0f);
                Console.WriteLine(FormattableString.Invariant(
                    $"  t={t:0.00} 踏み出し足 {cpu.DiagSwingingFoot,2} 骨盤高 {cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:0.00} 速度(前,横) {Vector3.Dot(pv, fc):0.00},{Vector3.Dot(pv, ac):0.00} 胴(前,横,上) {Vector3.Dot(sp, fc) * 100f:0},{Vector3.Dot(sp, ac) * 100f:0},{sp.Y * 100f:0} 前足の足首(前,横,高) {Vector3.Dot(lead, fc) * 100f:0},{Vector3.Dot(lead, ac) * 100f:0},{cpu.DiagHeelHeight(0) * 100f:0} 後ろ足 {Vector3.Dot(rear, fc) * 100f:0},{Vector3.Dot(rear, ac) * 100f:0},{cpu.DiagHeelHeight(1) * 100f:0} 荷重 {shares.Lead:0.00}/{shares.Rear:0.00} 目標速度 {cpu.DiagLocomotionDesired:0.00} 加速 {cpu.DiagLocomotionAccel:0.0} 綱 {cpu.DiagTetherDistance:0.0}/{cpu.DiagTetherCut:0.0} 残す {cpu.DiagPushKept:0.00}"));
            }

            if (!down && cpu.State != FighterState.Standing)
            {
                downTime = t;
            }

            down |= cpu.State != FighterState.Standing;
            if (t > (direction == 1 ? 4.4f : 1.5f) && t < script.To)
            {
                var face = game.Player.PelvisPosition - cpu.PelvisPosition;
                face.Y = 0f;
                face = face.LengthSquared() > 1e-6f ? Vector3.Normalize(face) : Vector3.UnitZ;
                var way = direction switch { 1 => -face, 2 => Vector3.Cross(Vector3.UnitY, face), _ => face };
                var v = game.World.GetState(cpu.Parts.Pelvis).LinearVelocity;
                follow += Vector3.Dot(new Vector3(v.X, 0f, v.Z), way) / speed;
                followTicks++;
                heights.Add(cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight);
                var spine = cpu.ChestPosition - cpu.PelvisPosition;
                leans.Add(MathF.Atan2(new Vector2(spine.X, spine.Z).Length(), spine.Y) * 180f / MathF.PI);
            }
        }

        var moved = cpu.PelvisPosition - start;
        var steps = cpu.FootworkSteps - steps0;
        float Avg(List<float> x) => x.Count > 0 ? x.Average() : 0f;
        float Sigma(List<float> x) => x.Count > 1 ? MathF.Sqrt(x.Sum(v => (v - x.Average()) * (v - x.Average())) / x.Count) : 0f;
        return new FootworkMetrics(
            Avg(durations), Avg(apexes), apexes.Count > 0 ? apexes.Max() : 0f, steps / (script.To - 0.9f), Avg(lengths), Avg(widths),
            Avg(leans), leans.Count > 0 ? leans.Max() : 0f, standHeight, Avg(heights), heights.Count > 0 ? heights.Min() : 0f, Sigma(heights),
            new Vector2(moved.X, moved.Z).Length(), (float)(follow / Math.Max(1, followTicks)), down, downTime);
    }

    /// <summary>足を上げる計画（StepLift）と足を引く力・歩く速さを振り、足が実際にどれだけ上がるか（踏み出しごとのかかとの最高点）・歩幅・歩く頻度・進みを測る。</summary>
    [TestMethod]
    public void Lift_Sweep()
    {
        var s1 = S1 with { LoadGait = true };
        FighterTuning Lift(float lift, float timeMax = -1f, float kp = 1f, float force = 1f, float heel = -1f)
        {
            var f = s1.Footwork;
            return s1 with
            {
                Footwork = f with
                {
                    StepLift = lift,
                    StepTimeMax = timeMax > 0f ? timeMax : f.StepTimeMax,
                    StepTimeMin = timeMax > 0f ? f.StepTimeMin * timeMax / f.StepTimeMax : f.StepTimeMin,
                    FootKp = f.FootKp * kp,
                    MaxFootForce = f.MaxFootForce * force,
                    HeelRaiseDegrees = heel >= 0f ? heel : f.HeelRaiseDegrees,
                },
            };
        }

        var configs = new (string Name, FighterTuning Tuning)[]
        {
            ("lift .15 力×4", Lift(0.15f, force: 4f)),
            ("lift .20 力×4", Lift(0.20f, force: 4f)),
            ("lift .20 力×6", Lift(0.20f, force: 6f)),
            ("lift .25 力×6", Lift(0.25f, force: 6f)),
            ("lift .20 力×4 時間×1.2", Lift(0.20f, timeMax: 0.285f * 1.2f, force: 4f)),
            ("lift .20 力×4 時間×0.8", Lift(0.20f, timeMax: 0.285f * 0.8f, force: 4f)),
            ("lift .20 力×4 かかと 0", Lift(0.20f, force: 4f, heel: 0f)),
            ("lift .20 力×4 Kp×2", Lift(0.20f, kp: 2f, force: 4f)),
        };
        foreach (var (name, tuning) in configs)
        {
            var script = new Approach();
            using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => script, _ => new StandGuard()).StartingAtCorners());
            var cpu = game.Cpu;
            var baseline = new float[2];
            var apex = new float[2];
            var apexes = new List<float>();
            var swingStart = new Vector3[2];
            var strides = new List<float>();
            var previous = new[] { -1, -1 };
            var minHeight = float.MaxValue;
            var down = false;
            var start = cpu.PelvisPosition;
            var follow = 0.0;
            var followTicks = 0;
            var steps0 = 0;
            for (var i = 0; i < 240 * 7; i++)
            {
                var t = (i + 1) * Dt;
                script.Time = t;
                game.Step(default, Dt);
                if (Math.Abs(t - 0.9f) < Dt / 2f)
                {
                    baseline[0] = cpu.DiagHeelHeight(0);
                    baseline[1] = cpu.DiagHeelHeight(1);
                    steps0 = cpu.FootworkSteps;
                }

                if (t < 1f)
                {
                    continue;
                }

                var swinging = cpu.DiagSwingingFoot;
                for (var f = 0; f < 2; f++)
                {
                    var isSwing = swinging == f;
                    if (isSwing)
                    {
                        if (previous[f] != f)
                        {
                            apex[f] = 0f;
                            swingStart[f] = cpu.DiagHeelPosition(f);
                        }

                        apex[f] = MathF.Max(apex[f], cpu.DiagHeelHeight(f) - baseline[f]);
                    }
                    else if (previous[f] == f)
                    {
                        apexes.Add(apex[f]);
                        var d = cpu.DiagHeelPosition(f) - swingStart[f];
                        strides.Add(new Vector2(d.X, d.Z).Length());
                    }

                    previous[f] = isSwing ? f : -1;
                }

                down |= cpu.State != FighterState.Standing;
                if (t is > 2f and < 6f)
                {
                    var face = game.Player.PelvisPosition - cpu.PelvisPosition;
                    face.Y = 0f;
                    face = face.LengthSquared() > 1e-6f ? Vector3.Normalize(face) : Vector3.UnitZ;
                    var v = game.World.GetState(cpu.Parts.Pelvis).LinearVelocity;
                    follow += Vector3.Dot(new Vector3(v.X, 0f, v.Z), face) / script.Speed;
                    followTicks++;
                    minHeight = MathF.Min(minHeight, cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight);
                }
            }

            var moved = cpu.PelvisPosition - start;
            var swings = cpu.FootworkSteps - steps0;
            Console.WriteLine(FormattableString.Invariant(
                $"{name,-22} | 足の最高点 平均 {(apexes.Count > 0 ? apexes.Average() * 100f : 0f):0.0} cm 最大 {(apexes.Count > 0 ? apexes.Max() * 100f : 0f):0.0} cm  歩幅 {(strides.Count > 0 ? strides.Average() * 100f : 0f):0} cm  歩数 {swings / 6f:0.0}/秒  進んだ {new Vector2(moved.X, moved.Z).Length() * 100f:0} cm  追従 {follow / Math.Max(1, followTicks):0.00}  最小の骨盤 {minHeight:0.00} m  {(down ? "倒れた" : "倒れず")}"));
        }
    }

    [TestMethod]
    public void Walk_Configs()
    {
        // 歩く指令に体が付いていくか（骨盤の指令の向きの速さ ÷ 指令）、外から足す水平の力（帳簿の ApplyBodyOverFeet の水平）、足ごとの床の力。
        foreach (var (name, tuning) in Configs())
        {
            var script = new Approach();
            var corners = new BoxingCorners("stand", _ => script, _ => new StandGuard()).StartingAtCorners();
            using var game = new BoxingGame(tuning, 1, corners);
            using var ledger = new BalanceLedger(game, g => g.Cpu);
            var frames = new List<BalanceFrame>();
            var start = game.Cpu.PelvisPosition;
            var follow = 0.0;
            var followTicks = 0;
            var down = float.NaN;
            var minHeight = float.MaxValue;
            var timeline = new System.Text.StringBuilder();
            var steps0 = game.Cpu.FootworkSteps;
            for (var i = 0; i < 240 * 8; i++)
            {
                var t = (i + 1) * Dt;
                script.Time = t;
                game.Step(default, Dt);
                if (ledger.Record(t, Dt) is { } frame)
                {
                    frames.Add(frame);
                }

                var cpu = game.Cpu;
                if (i % Interval == 0 && t > FromTime && t < FromTime + Length)
                {
                    var loads = cpu.FootLoadShares;
                    var speed = game.World.GetState(cpu.Parts.Pelvis).LinearVelocity;
                    var axis = game.Player.PelvisPosition - cpu.PelvisPosition;
                    axis.Y = 0f;
                    axis = axis.LengthSquared() > 1e-6f ? Vector3.Normalize(axis) : Vector3.UnitZ;
                    float Along(Vector3 p) => Vector3.Dot(p - start, axis) * 100f;
                    timeline.AppendLine(FormattableString.Invariant(
                        $"    前後の位置 骨盤 {Along(cpu.PelvisPosition):0} 重心 {Along(cpu.CenterOfMass):0} 前足 {Along(cpu.DiagHeelPosition(0)):0} 後足 {Along(cpu.DiagHeelPosition(1)):0} cm"));
                    timeline.AppendLine(FormattableString.Invariant(
                        $"    t {t:0.0}  荷重 前 {(loads is { } l ? l.Lead * 100f : float.NaN):0}% 後 {(loads is { } r ? r.Rear * 100f : float.NaN):0}%  踏み出し {cpu.DiagSwingingFoot}  待ち {cpu.DiagWaitingFoot}  かかと高 前 {(cpu.DiagHeelHeight(0) - BoxingGame.RingSurfaceHeight) * 100f:0.0} 後 {(cpu.DiagHeelHeight(1) - BoxingGame.RingSurfaceHeight) * 100f:0.0} cm  骨盤の速さ {new Vector2(speed.X, speed.Z).Length():0.00}"));
                }

                if (float.IsNaN(down) && cpu.State != FighterState.Standing)
                {
                    down = t;
                }

                if (t is > 2.5f and < 6.5f)
                {
                    var face = game.Player.PelvisPosition - cpu.PelvisPosition;
                    face.Y = 0f;
                    face = face.LengthSquared() > 1e-6f ? Vector3.Normalize(face) : Vector3.UnitZ;
                    var v = game.World.GetState(cpu.Parts.Pelvis).LinearVelocity;
                    follow += Vector3.Dot(new Vector3(v.X, 0f, v.Z), face) / script.Speed;
                    followTicks++;
                    minHeight = MathF.Min(minHeight, cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight);
                }
            }

            var moved = game.Cpu.PelvisPosition - start;
            var window = frames.Where(f => f.Time is > 2.5f and < 6.5f).ToList();
            double Mean(Func<BalanceFrame, float> x) => window.Count == 0 ? double.NaN : window.Average(f => x(f));
            var bodyOverFeet = window.Count == 0 ? double.NaN : window.Average(f => f.Sources.Where(s => s.Source.Contains("ApplyBodyOverFeet", StringComparison.Ordinal)).Sum(s => new Vector2(s.Force.X, s.Force.Z).Length()) / f.Weight);
            Console.WriteLine(FormattableString.Invariant(
                $"{name,-24} | 進んだ {new Vector2(moved.X, moved.Z).Length() * 100f:0} cm  追従 {follow / Math.Max(1, followTicks):0.00}  最小の骨盤 {minHeight:0.00} m  {(float.IsNaN(down) ? "倒れず" : $"倒れ {down:0.0}s")}  外の水平(ApplyBodyOverFeet) {bodyOverFeet * 100:0}%W  床の水平 {Mean(f => new Vector2(f.Ground.X, f.Ground.Z).Length() / f.Weight) * 100:0}%W  床の上 {Mean(f => f.Ground.Y / f.Weight) * 100:0}%W  外の上 {Mean(f => (f.GhostForce.Y) / f.Weight) * 100:0}%W  帳簿の回りの残り {Mean(f => f.ResidualMoment.Length() / f.Weight):0.0}cm  歩数 {(game.Cpu.FootworkSteps - steps0) / 8f:0.0}/秒"));
            if (ShowTimeline)
            {
                Console.Write(timeline.ToString());
            }
        }
    }
}
