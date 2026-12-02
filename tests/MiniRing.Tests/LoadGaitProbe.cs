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
        static FighterTuning Make(float time = 1f, float lift = 0.20f, float force = 4f, float heel = 14f, float threshold = 0.09f, float stride = 0.8f, float follow = 0.671f, float kp = 1f, float look = 0.503f, bool zmp = false, float s = 1f, float leg = 0f, float period = 0f)
        {
            var b = FighterTuning.HybridPunch.Footwork;
            return FighterTuning.LoadGaitStep with
            {
                LoadGaitZmpLimit = zmp,
                LegJointHz = leg,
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
                    StepPeriod = period,
                },
            };
        }

        (string Name, FighterTuning Tuning)[] main =
        [
            ("標準", FighterTuning.HybridPunch),
            ("LoadGaitStep", FighterTuning.LoadGaitStep),
            ("BoxingFootwork", FighterTuning.BoxingFootwork),
            ("D4 旧（拍なし・時間.6・脚 既定）", Make(0.6f, 0.16f, 10f, 22f, 0.14f, s: 0.5f)),
        ];
        if (Environment.GetEnvironmentVariable("FOOTWORK_SWEEP") != "1")
        {
            return main;
        }

        return
        [
            .. main,
            ("T1 拍.20 時間.8", Make(0.8f, 0.16f, 10f, 22f, 0.14f, s: 0.5f, period: 0.20f)),
            ("T2 拍.25 時間.8", Make(0.8f, 0.16f, 10f, 22f, 0.14f, s: 0.5f, period: 0.25f)),
            ("T3 拍.25 時間.8 先読.3", Make(0.8f, 0.16f, 10f, 22f, 0.14f, look: 0.3f, s: 0.5f, period: 0.25f)),
            ("T4 拍.22 時間1", Make(1f, 0.16f, 10f, 22f, 0.14f, s: 0.5f, period: 0.22f)),
            ("T5 拍.25 時間.8 先読.3 歩幅.5", Make(0.8f, 0.16f, 10f, 22f, 0.14f, 0.5f, look: 0.3f, s: 0.5f, period: 0.25f)),
            ("T6 拍.30 時間.8 閾.2 先読.3", Make(0.8f, 0.16f, 10f, 22f, 0.2f, look: 0.3f, s: 0.5f, period: 0.30f)),
            ("T5L T5+脚45Hz", Make(0.8f, 0.16f, 10f, 22f, 0.14f, 0.5f, look: 0.3f, s: 0.5f, period: 0.25f, leg: 45f)),
            ("T5f4 T5 力4", Make(0.8f, 0.16f, 4f, 22f, 0.14f, 0.5f, look: 0.3f, s: 0.5f, period: 0.25f)),
            ("T5f6 T5 力6", Make(0.8f, 0.16f, 6f, 22f, 0.14f, 0.5f, look: 0.3f, s: 0.5f, period: 0.25f)),
            ("U1a T1+脚20Hz", Make(0.8f, 0.16f, 10f, 22f, 0.14f, s: 0.5f, period: 0.20f, leg: 20f)),
            ("U1b T1+脚30Hz", Make(0.8f, 0.16f, 10f, 22f, 0.14f, s: 0.5f, period: 0.20f, leg: 30f)),
            ("U5a T5+脚20Hz", Make(0.8f, 0.16f, 10f, 22f, 0.14f, 0.5f, look: 0.3f, s: 0.5f, period: 0.25f, leg: 20f)),
            ("U5b T5+脚30Hz", Make(0.8f, 0.16f, 10f, 22f, 0.14f, 0.5f, look: 0.3f, s: 0.5f, period: 0.25f, leg: 30f)),
            ("T1L T1+脚45Hz", Make(0.8f, 0.16f, 10f, 22f, 0.14f, s: 0.5f, period: 0.20f, leg: 45f)),
        ];
    }

    internal static string MeasureFootwork(string name, FighterTuning tuning, int direction, float speed)
    {
        var m = MeasureFootworkMetrics(tuning, direction, speed);
        var label = direction switch { 1 => "後退", 2 => "横", _ => "前進" };
        return FormattableString.Invariant(
            $"{name,-13} {label} | 踏み出し {m.StepSeconds * 1000f:0} ms  足の最高点 {m.ApexMean * 100f:0.0}/{m.ApexMax * 100f:0.0} cm  歩数 {m.StepsPerSecond:0.0}/秒  着地の構え 前後 {m.LandingLength * 100f:0} 左右 {m.LandingWidth * 100f:0} cm  胴の前傾 {m.LeanMean:0}° (最大 {m.LeanMax:0}°)  骨盤 立ち {m.StandHeight:0.00} → 平均 {m.HeightMean:0.00} 最小 {m.HeightMin:0.00} 上下のぶれ σ {m.HeightSigma * 100f:0.0} cm  進んだ {m.Moved * 100f:0} cm  追従 {m.Follow:0.00}  脚の関節の隙間 最大 {m.MaxLegGap * 100f:0.0} cm  {(m.Fell ? $"倒れた {m.FellAt:0.0}s" : "倒れず")}");
    }

    /// <summary>ボクシングのフットワークの測り（<see cref="MeasureFootworkMetrics"/>）の結果。長さは m、時間は秒。</summary>
    internal sealed record FootworkMetrics(
        float StepSeconds, float ApexMean, float ApexMax, float StepsPerSecond, float LandingLength, float LandingWidth,
        float LeanMean, float LeanMax, float StandHeight, float HeightMean, float HeightMin, float HeightSigma, float Moved, float Follow, bool Fell, float FellAt, float MaxLegGap);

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
        var maxLegGap = 0f;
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

            foreach (var (kind, _) in LegJoints)
            {
                maxLegGap = MathF.Max(maxLegGap, cpu.JointGap(kind) ?? 0f);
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
            new Vector2(moved.X, moved.Z).Length(), (float)(follow / Math.Max(1, followTicks)), down, downTime, maxLegGap);
    }

    private static readonly (Aigis.Physics.HumanoidRagdoll.RagdollJoint Kind, string Name)[] LegJoints =
    [
        (Aigis.Physics.HumanoidRagdoll.RagdollJoint.LeftHip, "左股"), (Aigis.Physics.HumanoidRagdoll.RagdollJoint.RightHip, "右股"),
        (Aigis.Physics.HumanoidRagdoll.RagdollJoint.LeftKnee, "左膝"), (Aigis.Physics.HumanoidRagdoll.RagdollJoint.RightKnee, "右膝"),
        (Aigis.Physics.HumanoidRagdoll.RagdollJoint.LeftAnkle, "左足首"), (Aigis.Physics.HumanoidRagdoll.RagdollJoint.RightAnkle, "右足首"),
    ];

    /// <summary>後退（1〜3.2 秒）→ 前進（3.5〜5.7）→ 左（6〜8）→ 右（8.3〜10.3）を相手を向いたまま（standfootwork の筋書き）。</summary>
    private sealed class Sequence : IFighterControl
    {
        public float Time { get; set; }

        public FighterCommand Read(in FighterSense s, float dt)
        {
            var face = s.OpponentChest - s.Self.Origin;
            face.Y = 0f;
            face = face.LengthSquared() > 1e-6f ? Vector3.Normalize(face) : Vector3.UnitZ;
            var across = Vector3.Cross(Vector3.UnitY, face);
            var way = Time switch
            {
                >= 1f and < 3.2f => -face,
                >= 3.5f and < 5.7f => face,
                >= 6f and < 8f => across,
                >= 8.3f and < 10.3f => -across,
                _ => Vector3.Zero,
            };
            var left = new HandCommand(AiControl.Guard(Hand.Left, s.ArmReach), false);
            var right = new HandCommand(AiControl.Guard(Hand.Right, s.ArmReach), false);
            return new FighterCommand(way * 0.6f, face, left, right);
        }
    }

    /// <summary>
    /// 脚が関節から外れる（骨が断たれる、<c>LegSevered</c>）場面を探す: standfootwork の筋書きを、設定ごとに回し、最初に脚が断たれた時刻・その前後の足の荷重・加速・骨盤の速さ・
    /// 相手との間合いを出す。環境変数 SEVER_ONLY で設定名を絞る。
    /// </summary>
    [TestMethod]
    public void Sever_Hunt()
    {
        var only = Environment.GetEnvironmentVariable("SEVER_ONLY");
        foreach (var (name, tuning) in FootworkConfigs())
        {
            if (!string.IsNullOrEmpty(only) && !name.Contains(only, StringComparison.Ordinal))
            {
                continue;
            }

            var script = new Sequence();
            using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => script, _ => new StandGuard()));
            var cpu = game.Cpu;
            var trail = new Queue<string>();
            string? found = null;
            var maxGap = 0f;
            var maxGapAt = 0f;
            var maxGapJoint = "";
            var firstBig = -1f;
            // 動画（standfootwork）と同じ刻み: ホストの 1/60 秒を 4 つの物理の歩に割る（SEVER_HZ=240 なら 1 歩ずつ）。
            var hz = float.TryParse(Environment.GetEnvironmentVariable("SEVER_HZ"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var h) ? h : 60f;
            var hostDt = 1f / hz;
            for (var t = 0f; t < 11f && found is null; t += hostDt)
            {
                script.Time = t;
                game.Step(default, hostDt);
                var v = game.World.GetState(cpu.Parts.Pelvis).LinearVelocity;
                var gap = Vector3.Distance(cpu.ChestPosition, game.Player.ChestPosition);
                var shares = cpu.FootLoadShares ?? (0f, 0f);
                var line = FormattableString.Invariant(
                    $"  t={t:0.000} 踏み出し足 {cpu.DiagSwingingFoot,2} 荷重 {shares.Lead:0.00}/{shares.Rear:0.00} 加速 {cpu.DiagLocomotionAccel:0.0} 骨盤の速さ {new Vector2(v.X, v.Z).Length():0.00} 骨盤高 {cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:0.00} 間合い(胸と胸) {gap:0.00} 前足かかと {cpu.DiagHeelHeight(0) - BoxingGame.RingSurfaceHeight:0.000} 後ろ足かかと {cpu.DiagHeelHeight(1) - BoxingGame.RingSurfaceHeight:0.000}");
                foreach (var (kind, joint) in LegJoints)
                {
                    var g = t < 1f ? 0f : cpu.JointGap(kind) ?? 0f;
                    if (g > maxGap)
                    {
                        (maxGap, maxGapAt, maxGapJoint) = (g, t, joint);
                    }

                    if (g > 0.02f && firstBig < 0f)
                    {
                        firstBig = t;
                        found = $"{name}: 関節 {joint} の隙間が 2 cm を超えた t={t:0.000} s ({g * 100f:0.0} cm)";
                    }
                }

                if (Environment.GetEnvironmentVariable("SEVER_GAPS") == "1" && t is >= 0.95f and < 1.25f)
                {
                    var gaps = string.Join(" ", LegJoints.Select(j => $"{j.Name} {(cpu.JointGap(j.Kind) ?? 0f) * 100f:0.0}"));
                    Console.WriteLine(FormattableString.Invariant($"  gap t={t:0.000} 隙間cm[{gaps}] 足を引く力 前 {cpu.DiagFootDriveForce(0):0} 後 {cpu.DiagFootDriveForce(1):0} N 踏み出し足 {cpu.DiagSwingingFoot}"));
                }

                trail.Enqueue(line);
                if (trail.Count > 40)
                {
                    trail.Dequeue();
                }

                if (cpu.LegSevered)
                {
                    found = $"{name}: 脚が断たれた t={t:0.000} s";
                }
            }

            Console.WriteLine(found ?? $"{name}: 11 秒の間、脚は断たれず・関節の隙間は 2 cm 以内");
            Console.WriteLine(FormattableString.Invariant($"  脚の関節の隙間の最大 {maxGap * 100f:0.00} cm（{maxGapJoint}、t={maxGapAt:0.00} s）"));
            if (found is not null)
            {
                foreach (var line in trail)
                {
                    Console.WriteLine(line);
                }
            }
        }
    }

    /// <summary>歩きの時系列（240 Hz）の周波数解析の結果。周波数は Hz、割合は 0〜1。</summary>
    internal sealed record GaitSpectrum(
        float StepsPerSecond, float FootHeightPeakHz, float FootHeightCentroidHz, float FootHeightAbove6Hz, float FootSwingAbove6Hz,
        float PelvisHeightPeakHz, float PelvisHeightSigma, float PelvisSpeedPeakHz, float PelvisSpeedAbove4Hz, float FootToPelvisFlutter);

    /// <summary>
    /// 前進（<paramref name="direction"/> 0）・横（2）を 0.6 m/s の指令で歩かせ、定常の 2〜5 秒（240 Hz）の時系列から、足の高さ・骨盤の高さ・骨盤の前後の速さ・足の前後の動きを周波数解析する。
    /// 人の歩き・ステップの目安（一般に知られた値。歩行の運動学の教科書の範囲）: 歩数 1.8〜2.2/秒（歩く）〜 2.5〜3.5/秒（ボクシングのステップ）、足の高さのパワーの大半（9 割以上）が 6 Hz 以下、
    /// 骨盤の上下は歩数と同じ周波数で 2〜5 cm、骨盤の前後の速さは歩数の周波数で ±0.1〜0.2 m/s。
    /// </summary>
    internal static GaitSpectrum AnalyzeGait(FighterTuning tuning, int direction, float speed)
    {
        var script = new Approach { Direction = direction, Speed = speed, From = 1f, To = 6f };
        var corners = new BoxingCorners("stand", _ => script, _ => new StandGuard());
        using var game = new BoxingGame(tuning, 1, direction == 2 ? corners : corners.StartingAtCorners());
        var cpu = game.Cpu;
        var footHeight = new List<float>();
        var footSwing = new List<float>();
        var pelvisHeight = new List<float>();
        var pelvisSpeed = new List<float>();
        var flutter = new List<float>();
        var steps0 = 0;
        var steps1 = 0;
        for (var i = 0; i < 240 * 6; i++)
        {
            var t = (i + 1) * Dt;
            script.Time = t;
            game.Step(default, Dt);
            if (Math.Abs(t - 2f) < Dt / 2f)
            {
                steps0 = cpu.FootworkSteps;
            }

            if (Math.Abs(t - 5f) < Dt / 2f)
            {
                steps1 = cpu.FootworkSteps;
            }

            if (t is < 2f or >= 5f)
            {
                continue;
            }

            var face = game.Player.PelvisPosition - cpu.PelvisPosition;
            face.Y = 0f;
            face = face.LengthSquared() > 1e-6f ? Vector3.Normalize(face) : Vector3.UnitZ;
            var along = direction == 2 ? Vector3.Cross(Vector3.UnitY, face) : face;
            var v = game.World.GetState(cpu.Parts.Pelvis).LinearVelocity;
            // 前足の高さと、両足の高さの差（足を交互に上げる動き）。
            footHeight.Add(cpu.DiagHeelHeight(0) - cpu.DiagHeelHeight(1));
            footSwing.Add(Vector3.Dot(cpu.DiagHeelPosition(0) - cpu.DiagHeelPosition(1), face));
            pelvisHeight.Add(cpu.PelvisPosition.Y);
            pelvisSpeed.Add(Vector3.Dot(v, along));
            // 足先だけの細かい動き: 骨盤を基準にした足首の前後の位置の、ゆっくりした成分（0.1 秒の移動平均）を引いた残り。
            flutter.Add(Vector3.Dot(cpu.DiagHeelPosition(0) - cpu.PelvisPosition, face));
        }

        float[] Detrend(List<float> x, int window)
        {
            var y = new float[x.Count];
            for (var i = 0; i < x.Count; i++)
            {
                var lo = Math.Max(0, i - window);
                var hi = Math.Min(x.Count - 1, i + window);
                var sum = 0f;
                for (var k = lo; k <= hi; k++)
                {
                    sum += x[k];
                }

                y[i] = x[i] - (sum / (hi - lo + 1));
            }

            return y;
        }

        var flutterHigh = Detrend(flutter, 12); // 0.1 秒の移動平均を引く（約 5 Hz より遅い動きを除く）
        var flutterRms = MathF.Sqrt(flutterHigh.Sum(v => v * v) / Math.Max(1, flutterHigh.Length));
        var (footPeak, footCentroid, footAbove6) = Spectrum(footHeight, 0.5f, 12f);
        var (_, _, swingAbove6) = Spectrum(footSwing, 0.5f, 12f);
        var (pelvisPeak, _, _) = Spectrum(pelvisHeight, 0.5f, 12f);
        var (speedPeak, _, speedAbove4) = Spectrum(pelvisSpeed, 0.5f, 12f, 4f);
        var mean = pelvisHeight.Average();
        var sigma = MathF.Sqrt(pelvisHeight.Sum(v => (v - mean) * (v - mean)) / pelvisHeight.Count);
        return new GaitSpectrum((steps1 - steps0) / 3f, footPeak, footCentroid, footAbove6, swingAbove6, pelvisPeak, sigma, speedPeak, speedAbove4, flutterRms);
    }

    /// <summary>
    /// 時系列 <paramref name="x"/>（240 Hz）の平均を引き、ハン窓をかけて離散フーリエ変換し、<paramref name="low"/>〜<paramref name="high"/> Hz の
    /// ピークの周波数・パワー重心の周波数・<paramref name="split"/> Hz（既定 6）より上のパワーの割合（<paramref name="low"/>〜30 Hz に対して）を返す。
    /// </summary>
    internal static (float PeakHz, float CentroidHz, float AboveShare) Spectrum(IReadOnlyList<float> x, float low, float high, float split = 6f)
    {
        var n = x.Count;
        if (n < 16)
        {
            return (0f, 0f, 0f);
        }

        var mean = x.Average();
        var windowed = new double[n];
        for (var i = 0; i < n; i++)
        {
            windowed[i] = (x[i] - mean) * (0.5 - (0.5 * Math.Cos(2 * Math.PI * i / (n - 1))));
        }

        double peak = 0;
        var peakHz = 0f;
        double total = 0;
        double weighted = 0;
        double above = 0;
        double inBand = 0;
        for (var f = low; f <= 30f; f += 0.25f)
        {
            double re = 0;
            double im = 0;
            for (var i = 0; i < n; i++)
            {
                var angle = 2 * Math.PI * f * i * Dt;
                re += windowed[i] * Math.Cos(angle);
                im -= windowed[i] * Math.Sin(angle);
            }

            var power = (re * re) + (im * im);
            inBand += power;
            if (f > split)
            {
                above += power;
            }

            if (f <= high)
            {
                total += power;
                weighted += power * f;
                if (power > peak)
                {
                    (peak, peakHz) = (power, f);
                }
            }
        }

        return (peakHz, total > 0 ? (float)(weighted / total) : 0f, inBand > 0 ? (float)(above / inBand) : 0f);
    }

    /// <summary>
    /// 歩きの周波数解析（足の高さ・骨盤の上下・骨盤の前後の速さ・足先の細かい動き）を、設定ごとに前進・横で出す。人の目安は <see cref="AnalyzeGait"/> の注釈。
    /// 環境変数 FOOTWORK_ONLY で設定名を絞る。
    /// </summary>
    [TestMethod]
    public void Gait_Spectrum()
    {
        Console.WriteLine("人の目安: 歩数 1.8〜2.2/秒（歩く）〜 2.5〜3.5/秒（ボクシングのステップ）、足の高さのパワーの 9 割以上が 6 Hz 以下、骨盤の上下は歩数と同じ周波数で 2〜5 cm");
        var only = Environment.GetEnvironmentVariable("FOOTWORK_ONLY");
        foreach (var (name, tuning) in FootworkConfigs())
        {
            if (!string.IsNullOrEmpty(only) && !name.Contains(only, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var direction in new[] { 0, 2 })
            {
                var s = AnalyzeGait(tuning, direction, 0.6f);
                Console.WriteLine(FormattableString.Invariant(
                    $"{name,-16} {(direction == 0 ? "前進" : "横")} | 歩数 {s.StepsPerSecond:0.0}/秒  足の高さ: ピーク {s.FootHeightPeakHz:0.00} Hz 重心 {s.FootHeightCentroidHz:0.0} Hz 6Hz超 {s.FootHeightAbove6Hz * 100f:0}%  足の前後 6Hz超 {s.FootSwingAbove6Hz * 100f:0}%  骨盤の上下: ピーク {s.PelvisHeightPeakHz:0.00} Hz σ {s.PelvisHeightSigma * 100f:0.0} cm  骨盤の前後の速さ: ピーク {s.PelvisSpeedPeakHz:0.00} Hz 4Hz超 {s.PelvisSpeedAbove4Hz * 100f:0}%  足先の細かい動き RMS {s.FootToPelvisFlutter * 100f:0.0} cm"));
            }
        }
    }

    /// <summary>
    /// 床から受ける垂直抗力を、足（かかと・つま先）と脛に分けて測る（別セッションのレビュー: 脛の下の端が床に着いて体重を受けている、の確かめ）。
    /// 筋書きは standfootwork と同じ（後退 → 前進 → 左 → 右）。体重に対する割合の平均（1 秒以降）。
    /// </summary>
    [TestMethod]
    public void Shin_Load()
    {
        foreach (var (name, tuning) in FootworkConfigs())
        {
            var script = new Sequence();
            using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => script, _ => new StandGuard()));
            var cpu = game.Cpu;
            var foot = new List<int> { cpu.HeelId(0), cpu.ToeId(0), cpu.HeelId(1), cpu.ToeId(1) };
            var shin = new List<int> { cpu.Parts.LeftShin, cpu.Parts.RightShin };
            var all = foot.Concat(shin).ToList();
            double footSum = 0;
            double shinSum = 0;
            var ticks = 0;
            var weight = cpu.TotalMass * 9.81f;
            for (var t = 0f; t < 9f; t += Dt)
            {
                script.Time = t;
                game.Step(default, Dt);
                if (t < 1f)
                {
                    continue;
                }

                foreach (var contact in game.World.ContactForcesOn(all))
                {
                    if (!contact.StaticB || contact.Normal.Y < 0.5f)
                    {
                        continue;
                    }

                    var n = MathF.Max(0f, Vector3.Dot(contact.Impulse, contact.Normal)) / Dt;
                    if (shin.Contains(contact.A))
                    {
                        shinSum += n;
                    }
                    else if (foot.Contains(contact.A))
                    {
                        footSum += n;
                    }
                }

                ticks++;
            }

            Console.WriteLine(FormattableString.Invariant(
                $"{name,-16} 床から受ける垂直抗力（体重比、1〜9 秒の平均）: 足 {footSum / ticks / weight * 100:0}%  脛 {shinSum / ticks / weight * 100:0}%"));
        }
    }

    /// <summary>
    /// 脛が床に届く原因を探る: 前進（コーナーから、0.6 m/s）の 2〜5 秒で、脛が床から受けた力の大きい歩（体重の 5% 超）の、接触の点（脛のローカル）・脛の傾き・
    /// 足首（脛の下の端）の高さ・その足が踏み出しているか・両足の荷重を集計する。
    /// </summary>
    [TestMethod]
    public void Shin_Cause()
    {
        foreach (var (name, tuning) in FootworkConfigs())
        {
            var script = new Approach { Direction = 0, Speed = 0.6f, From = 1f, To = 6f };
            using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => script, _ => new StandGuard()).StartingAtCorners());
            var cpu = game.Cpu;
            var weight = cpu.TotalMass * 9.81f;
            var shinIds = new[] { cpu.Parts.LeftShin, cpu.Parts.RightShin };
            var ticks = 0;
            var hits = 0;
            var swingingHits = 0;
            double sumLocalY = 0;
            double sumLocalZ = 0;
            double sumTilt = 0;
            double sumBottom = 0;
            double sumForce = 0;
            var shinHalf = cpu.HalfExtents.Shin;
            for (var t = 0f; t < 5f; t += Dt)
            {
                script.Time = t;
                game.Step(default, Dt);
                if (t < 2f)
                {
                    continue;
                }

                ticks++;
                foreach (var contact in game.World.ContactForcesOn(shinIds))
                {
                    if (!contact.StaticB || contact.Normal.Y < 0.5f || !shinIds.Contains(contact.A))
                    {
                        continue;
                    }

                    var n = MathF.Max(0f, Vector3.Dot(contact.Impulse, contact.Normal)) / Dt;
                    if (n < 0.05f * weight)
                    {
                        continue;
                    }

                    var s = game.World.GetState(contact.A);
                    var local = Vector3.Transform(contact.Point - s.Position, Quaternion.Conjugate(s.Orientation));
                    var up = Vector3.Transform(Vector3.UnitY, s.Orientation);
                    hits++;
                    var foot = contact.A == cpu.Parts.LeftShin ? 0 : 1;
                    swingingHits += cpu.DiagSwingingFoot == foot ? 1 : 0;
                    sumLocalY += local.Y;
                    sumLocalZ += local.Z;
                    sumTilt += MathF.Acos(Math.Clamp(up.Y, -1f, 1f)) * 180f / MathF.PI;
                    // 脛の下の面の中心の床からの高さ。
                    var bottom = s.Position + Vector3.Transform(new Vector3(0f, -shinHalf.Y, 0f), s.Orientation);
                    sumBottom += bottom.Y - BoxingGame.RingSurfaceHeight;
                    sumForce += n / weight;
                }
            }

            Console.WriteLine(FormattableString.Invariant(
                $"{name,-16} 脛が床を押した歩（体重の 5% 超）{hits * 100f / Math.Max(1, ticks):0}%（2 脛合わせて）  踏み出し中の足の脛 {swingingHits * 100f / Math.Max(1, hits):0}%  接触の点（脛のローカル）Y {sumLocalY / Math.Max(1, hits) * 100:0.0} Z {sumLocalZ / Math.Max(1, hits) * 100:0.0} cm（脛の箱の半分の高さ {shinHalf.Y * 100:0.0} cm）  脛の傾き {sumTilt / Math.Max(1, hits):0}°  脛の下の面の中心の高さ {sumBottom / Math.Max(1, hits) * 100:0.0} cm  1 歩あたりの力 体重の {sumForce / Math.Max(1, hits) * 100:0}%"));
        }
    }

    /// <summary>片足立ちの入力（balance の onefoot 場面と同じ）で、本当に片足が上がるか: 両足のかかとの高さ（床から）と、足ごとの荷重を 0.5 秒ごとに出す。</summary>
    [TestMethod]
    public void OneFoot_Check()
    {
        foreach (var hand in new[] { Hand.Left, Hand.Right })
        {
            var control = new OneFootControl(hand);
            using var game = new BoxingGame(FighterTuning.HybridPunch, 1, new BoxingCorners("stand", _ => control, _ => new StandGuard()));
            var cpu = game.Cpu;
            Console.WriteLine($"  脚 {hand}:");
            for (var i = 0; i < 240 * 4; i++)
            {
                game.Step(default, Dt);
                if (i % 120 == 119)
                {
                    var s = LocomotionStateForProbe(cpu);
                    Console.WriteLine(FormattableString.Invariant(
                        $"    t={(i + 1) * Dt:0.0} かかとの高さ 前 {(cpu.DiagHeelHeight(0) - BoxingGame.RingSurfaceHeight) * 100f:0.0} 後 {(cpu.DiagHeelHeight(1) - BoxingGame.RingSurfaceHeight) * 100f:0.0} cm  荷重 前 {s.FootLoad[0]:0} 後 {s.FootLoad[1]:0}"));
                }
            }
        }
    }

    private static MiniRing.Locomotion.LocomotionState LocomotionStateForProbe(Fighter f) => MiniRing.Locomotion.LocomotionState.Measure(f, BoxingGame.RingSurfaceHeight, MiniRing.Locomotion.LocomotionParameters.Default);

    private sealed class OneFootControl(Hand leg) : IFighterControl
    {
        private readonly StandGuard _guard = new();
        private float _time;

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            _time += dt;
            var command = _guard.Read(sense, dt);
            if (_time < 1f)
            {
                return command;
            }

            var body = sense.SelfLeg(leg);
            var stand = body.Hip + new Vector3(body.RestKnee.X, -(body.Thigh + body.Shin) * 0.97f, 0f);
            var target = stand + new Vector3(0f, (float.TryParse(Environment.GetEnvironmentVariable("ONEFOOT_LIFT"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var lf) ? lf : 0.7f) * sense.ArmReach, 0f);
            var lift = new LegCommand(target);
            return leg == Hand.Left ? command with { LeftLeg = lift } : command with { RightLeg = lift };
        }
    }

    /// <summary>
    /// P0b の下調べ: 外の補助を全部絞った体（JointSupportAssist 0・ホバーの重力の打ち消し 0・脚が体重を持つ）が、静かに 4 秒立てるか、
    /// 残る外の力の出どころ（帳簿の「外から足した力」）と姿勢の時系列を出す。
    /// </summary>
    [TestMethod]
    public void P0b_ExternalAidsOff()
    {
        var configs = new (string Name, FighterTuning Tuning)[]
        {
            ("標準 HybridPunch", FighterTuning.HybridPunch),
            ("脚が体重・補助 0.5（s=1）", S1 with { LegJointHz = 30f }),
            ("補助 0・s=1", S1 with { JointSupportAssist = 0f, LegJointHz = 30f }),
            ("補助 0・s=1・全部 0", S1 with { JointSupportAssist = 0f, JointAssistHover = 0f, JointAssistCarry = 0f, JointAssistUpright = 0f, JointAssistFoot = 0f, LegJointHz = 30f }),
        };
        foreach (var (name, tuning) in configs)
        {
            using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
            using var ledger = new BalanceLedger(game, g => g.Cpu);
            var frames = new List<BalanceFrame>();
            var minHeight = float.MaxValue;
            var downAt = float.NaN;
            for (var i = 0; i < 240 * 4; i++)
            {
                var t = (i + 1) * Dt;
                game.Step(default, Dt);
                if (ledger.Record(t, Dt) is { } frame)
                {
                    frames.Add(frame);
                }

                minHeight = MathF.Min(minHeight, game.Cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight);
                if (float.IsNaN(downAt) && game.Cpu.State != FighterState.Standing)
                {
                    downAt = t;
                }
            }

            var window = frames.Where(f => f.Time > 1f).ToList();
            double Mean(Func<BalanceFrame, float> x) => window.Count == 0 ? double.NaN : window.Average(x);
            var top = window.SelectMany(f => f.Sources.Select(s => (s.Source, Force: s.Force.Length() / f.Weight, Gross: s.Gross / f.Weight)))
                .GroupBy(x => x.Source).Select(g => (Source: g.Key, Force: g.Average(x => x.Force), Gross: g.Average(x => x.Gross))).OrderByDescending(x => x.Gross).Take(4);
            Console.WriteLine(FormattableString.Invariant(
                $"{name,-22} {(float.IsNaN(downAt) ? "立っている" : $"{downAt:0.0} 秒に倒れた")}  骨盤の最小の高さ {minHeight:0.00} m  床の上向き {Mean(f => f.Ground.Y / f.Weight) * 100:0}%W  外の上向き {Mean(f => f.GhostForce.Y / f.Weight) * 100:0}%W  外の水平 {Mean(f => new Vector2(f.GhostForce.X, f.GhostForce.Z).Length() / f.Weight) * 100:0}%W  外の回り {Mean(f => f.GhostMoment.Length() / f.Weight):0.0} cm  回りの残り {Mean(f => f.ResidualMoment.Length() / f.Weight):0.0} cm"));
            foreach (var (source, force, gross) in top)
            {
                Console.WriteLine(FormattableString.Invariant($"      {source,-34} 合計 {force * 100:0}%W  大きさ {gross * 100:0}%W"));
            }
        }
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
