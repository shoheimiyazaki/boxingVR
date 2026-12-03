using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Aigis.Physics;
using MiniRing.Diagnostics;
using MiniRing.Locomotion;

namespace MiniRing.Arena;

/// <summary>
/// 立つ制御の共通の試験（standbench、docs/plans/LOWER_BODY_COMPONENTS_PLAN.md §5.3）: 同じ場面・同じ単位で、立つ制御（旧い一枚岩の層・部品を積んだ制御の足の駆動の道）を表に並べる。
/// 押し: 全身の各体に同じ速さ Δv を足す（重心の速さの変化がちょうど Δv）。体の前・後ろ・左・右の 4 方向で、押された後 4 秒立つ最大の Δv を二分探索で求める（踏み出しを切った場合と入れた場合）。
/// 体重移動: 片足へ 100% 寄せて 10 秒（立てた秒数と、達した荷重の割合）。静かな立ち 10 秒: 外から足す力・床が持つ体重の割合・関節の隙間・骨盤の傾きの最大・1 歩あたりの時間。
/// 読むだけ（体の物理は変えない）。決定的（同じ引数なら同じ表。時間 ms だけは機械による）。
/// </summary>
internal static class StandBench
{
    internal static readonly string[] OptionNames = ["tuning", "drive", "seconds", "out", "video", "stage", "iterations", "max", "jobs", "only", "set", "skip-quiet"];

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, IncludeFields = true };

    private const float Dt = 1f / 240f;
    private const float PushAt = 3f;
    private const float StepDeficit = 0.025f;

    /// <summary>試験する立つ制御 1 つ: 名前、体の調整値、踏み出しを入れた変種があるか。</summary>
    internal sealed record Subject(string Name, FighterTuning Tuning, FighterTuning? WithSteps);

    internal static readonly string[] Directions = ["前", "後ろ", "左", "右"];

    /// <summary>方向の名前 → 体の向きを基準にした (前, 左) の単位。</summary>
    private static (float Forward, float Left) Axis(int direction) => direction switch
    {
        0 => (1f, 0f),
        1 => (-1f, 0f),
        2 => (0f, 1f),
        _ => (0f, -1f),
    };

    /// <summary>
    /// 積み重ねの設定。対の道（docs/plans/SUPPORT_PAIR_PLAN.md B2）は、脚の内蔵サーボを残し（関節トルクで体重を運ばない）、脚の部位の重さを骨盤が持ち（1 = 物理の値）、
    /// 足裏の縁の余裕 0・捕捉の速さ 8・基準は足裏の中心（測って選んだ。SupportPairProbe.Stack_Table）。<paramref name="overrides"/> は "名前=値" の上書き（<see cref="Override"/>）。
    /// </summary>
    private static LocomotionTuning Stack(FootDriveKind drive, IReadOnlyList<string> overrides)
    {
        var tuning = drive == FootDriveKind.Pair
            ? new LocomotionTuning { Components = true, FootDrive = drive, SilenceLegServos = false, LegSelfWeight = 1f, FootFlatStiffness = 0.1f, FootCopMarginRatio = 0f, CaptureRate = 8f, SettledOffsetShare = 0f }
            : new LocomotionTuning { Components = true, FootCopMarginRatio = 0.1f, FootDrive = drive };
        return Override(tuning, overrides);
    }

    private static FighterTuning StackBody(FootDriveKind drive) => drive == FootDriveKind.Pair ? FighterTuning.SupportPairStand : FighterTuning.LocomotionStand;

    /// <summary>"名前=値" の列で <see cref="LocomotionTuning"/> の値を上書きした写しを返す（調整値の掃引用: <c>--set StepSeconds=0.25,StepTransferSeconds=0.15</c>）。</summary>
    internal static LocomotionTuning Override(LocomotionTuning tuning, IReadOnlyList<string> overrides)
    {
        if (overrides.Count == 0)
        {
            return tuning;
        }

        var copy = (LocomotionTuning)typeof(object).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(tuning, null)!;
        foreach (var item in overrides)
        {
            var parts = item.Split('=', 2);
            var property = typeof(LocomotionTuning).GetProperty(parts[0].Trim()) ?? throw new ArgumentException($"--set: LocomotionTuning に {parts[0]} が無い。");
            var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            var value = type.IsEnum ? Enum.Parse(type, parts[1], ignoreCase: true) : Convert.ChangeType(parts[1], type, CultureInfo.InvariantCulture);
            property.SetValue(copy, value);
        }

        return copy;
    }

    /// <summary>名前（"monolith"・"stack"・"supportpair"）から立つ制御を作る。stack は <paramref name="drive"/> の足の駆動を使い、踏み出しを入れた変種を持つ（<paramref name="overrides"/> は stack の調整値の上書き）。supportpair は S2 の今の対（旧い一枚岩の層に対の道、<see cref="FighterTuning.SupportPairStand"/>）。</summary>
    internal static Subject Create(string name, FootDriveKind drive, IReadOnlyList<string> overrides) => name switch
    {
        "monolith" => new Subject("monolith", FighterTuning.LocomotionStand, null),
        "supportpair" => new Subject("supportpair-s2", FighterTuning.SupportPairStand, null),
        "stack" => new Subject($"stack-{drive.ToString().ToLowerInvariant()}",
            StackBody(drive) with { Locomotion = Override(Stack(drive, overrides), ["StepTriggerDeficit=0"]) }, // 踏み出しを切った変種（--set で踏み出しの値を渡しても切る）
            StackBody(drive) with { Locomotion = Override(Stack(drive, overrides), overrides.Any(o => o.StartsWith("StepTriggerDeficit", StringComparison.Ordinal)) ? [] : [$"StepTriggerDeficit={StepDeficit.ToString(CultureInfo.InvariantCulture)}"]) }),
        _ => throw new ArgumentException($"--tuning は monolith・stack・supportpair（{name}）。"),
    };

    private static BoxingGame NewGame(FighterTuning tuning, RingLayout? ring)
    {
        var corners = new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard());
        return new BoxingGame(tuning, 1, ring is { } r ? corners with { Ring = r } : corners);
    }

    private static (Vector3 Forward, Vector3 Left) BodyAxes(Fighter cpu)
    {
        var forward = Vector3.Transform(Vector3.UnitZ, cpu.World.GetState(cpu.Parts.Pelvis).Orientation);
        forward.Y = 0f;
        forward = forward.LengthSquared() > 1e-6f ? Vector3.Normalize(forward) : Vector3.UnitZ;
        return (forward, Vector3.Cross(Vector3.UnitY, forward));
    }

    private static bool IsDown(Fighter cpu) => cpu.State != FighterState.Standing || cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight < 0.5f;

    /// <summary>全身の各体へ同じ速さの変化 <paramref name="dv"/> [m/s]（方向は <paramref name="direction"/>）を足したあと、<paramref name="seconds"/> 秒立っているか。</summary>
    internal static bool SurvivesPush(FighterTuning tuning, int direction, float dv, float seconds = 4f)
    {
        using var game = NewGame(tuning, null);
        var cpu = game.Cpu;
        var (forward, left) = BodyAxes(cpu);
        var (f, l) = Axis(direction);
        var velocity = ((forward * f) + (left * l)) * dv;
        var pushStep = (int)MathF.Round(PushAt / Dt);
        var total = pushStep + (int)MathF.Round(seconds / Dt);
        for (var i = 0; i < total; i++)
        {
            if (i == pushStep)
            {
                foreach (var id in cpu.AllParts)
                {
                    if (cpu.Owns(id))
                    {
                        game.World.ApplyLinearImpulse(id, velocity * game.World.GetMass(id));
                    }
                }
            }

            game.Step(default, Dt);
            if (IsDown(cpu))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>4 秒立つ最大の Δv を二分探索する（0 は立つとみなす）。上限 <paramref name="max"/> でも立つなら max を返す（上限以上）。</summary>
    internal static float MaxPush(FighterTuning tuning, int direction, float max, int iterations)
    {
        if (SurvivesPush(tuning, direction, max))
        {
            return max;
        }

        var lo = 0f;
        var hi = max;
        for (var i = 0; i < iterations; i++)
        {
            var mid = 0.5f * (lo + hi);
            if (SurvivesPush(tuning, direction, mid))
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

    internal sealed record ShiftResult(float StoodSeconds, float Share);

    /// <summary>体重の置き場を 3 秒から 0.5 秒かけて足 0 へ（100%）寄せ、<paramref name="seconds"/> 秒保つ。立てた秒数（寄せ始めから）と、達した荷重の割合（足 0、最後の 2 秒の平均。立っていた間だけ）。</summary>
    internal static ShiftResult WeightShift(FighterTuning tuning, float seconds)
    {
        using var game = NewGame(tuning, null);
        var cpu = game.Cpu;
        const float ShiftAt = 3f;
        var total = (int)MathF.Round((ShiftAt + seconds) / Dt);
        var shares = new List<(float Time, float Share)>();
        var stood = seconds;
        for (var i = 0; i < total; i++)
        {
            var t = (i + 1) * Dt;
            cpu.LocomotionGoal = new LocomotionGoal(t < ShiftAt ? null : 0.5f - (0.5f * Math.Clamp((t - ShiftAt) / 0.5f, 0f, 1f)));
            game.Step(default, Dt);
            if (IsDown(cpu))
            {
                stood = MathF.Max(0f, t - ShiftAt);
                break;
            }

            if (i % 12 == 0 && t >= ShiftAt)
            {
                var s = LocomotionState.Measure(cpu, BoxingGame.RingSurfaceHeight, LocomotionParameters.Default);
                var sum = s.FootLoad[0] + s.FootLoad[1];
                if (sum > 1e-6f)
                {
                    shares.Add((t, s.FootLoad[0] / sum));
                }
            }
        }

        var end = ShiftAt + stood;
        var tail = shares.Where(x => x.Time >= end - 2f).Select(x => x.Share).ToList();
        return new ShiftResult(stood, tail.Count > 0 ? tail.Average() : float.NaN);
    }

    internal sealed record QuietResult(float GhostShare, float GroundShare, float MaxGapCm, float MaxTiltDegrees, float StepMilliseconds, bool Stood, float MaxTiltAfter3Degrees = float.NaN, float SteadyTiltDegrees = float.NaN);

    /// <summary>押さずに <paramref name="seconds"/> 秒立つ。外から足す力（体重の割合）・床が持つ体重の割合・関節の隙間の最大・骨盤の傾きの最大・1 歩あたりの時間。</summary>
    internal static QuietResult Quiet(FighterTuning tuning, float seconds)
    {
        using var game = NewGame(tuning, null);
        var cpu = game.Cpu;
        using var ledger = new BalanceLedger(game, g => g.Cpu);
        var joints = new[]
        {
            HumanoidRagdoll.RagdollJoint.LeftHip, HumanoidRagdoll.RagdollJoint.RightHip, HumanoidRagdoll.RagdollJoint.LeftKnee,
            HumanoidRagdoll.RagdollJoint.RightKnee, HumanoidRagdoll.RagdollJoint.LeftAnkle, HumanoidRagdoll.RagdollJoint.RightAnkle,
        };
        double ghost = 0, ground = 0;
        var n = 0;
        var maxGap = 0f;
        var maxTilt = 0f;
        var maxTiltAfter3 = 0f;
        var tailTilts = new List<float>();
        var stood = true;
        var watch = new Stopwatch();
        var steps = (int)MathF.Round(seconds / Dt);
        for (var i = 0; i < steps; i++)
        {
            var t = (i + 1) * Dt;
            watch.Start();
            game.Step(default, Dt);
            watch.Stop();
            var frame = ledger.Record(t, Dt);
            if (IsDown(cpu))
            {
                stood = false;
                break;
            }

            if (t > 1f)
            {
                if (frame is { } f)
                {
                    ground += f.Ground.Y / f.Weight;
                    ghost += (Math.Abs(f.GhostForce.Y) + new Vector2(f.GhostForce.X, f.GhostForce.Z).Length()) / f.Weight;
                    n++;
                }

                foreach (var kind in joints)
                {
                    maxGap = MathF.Max(maxGap, cpu.JointGap(kind) ?? 0f);
                }

                var up = Vector3.Transform(Vector3.UnitY, cpu.World.GetState(cpu.Parts.Pelvis).Orientation);
                var tilt = MathF.Acos(Math.Clamp(up.Y, -1f, 1f)) * 180f / MathF.PI;
                maxTilt = MathF.Max(maxTilt, tilt);
                if (t > 3f)
                {
                    maxTiltAfter3 = MathF.Max(maxTiltAfter3, tilt);
                }

                if (t > seconds - 2f)
                {
                    tailTilts.Add(tilt);
                }
            }
        }

        var m = Math.Max(1, n);
        return new QuietResult((float)(ghost / m), (float)(ground / m), maxGap * 100f, maxTilt, (float)(watch.Elapsed.TotalMilliseconds / Math.Max(1, steps)), stood, maxTiltAfter3, tailTilts.Count > 0 ? tailTilts.Average() : float.NaN);
    }

    internal sealed record Row(string Subject, bool Steps, float[] MaxPush, bool[] AtLimit, ShiftResult Shift, QuietResult Quiet);

    /// <summary>1 つの立つ制御の表の行（踏み出しを切ったもの、あれば入れたもの）。押しの探索は方向ごとに並べて走らせる。</summary>
    internal static List<Row> Run(Subject subject, float shiftSeconds, float quietSeconds, float max, int iterations, int jobs, bool quick, TextWriter log)
    {
        var variants = new List<(bool Steps, FighterTuning Tuning)> { (false, subject.Tuning) };
        if (subject.WithSteps is { } withSteps)
        {
            variants.Add((true, withSteps));
        }

        var rows = new List<Row>();
        foreach (var (steps, tuning) in variants)
        {
            var push = new float[4];
            Parallel.For(0, 4, new ParallelOptions { MaxDegreeOfParallelism = jobs }, d => push[d] = MaxPush(tuning, d, max, iterations));
            var shift = quick ? new ShiftResult(float.NaN, float.NaN) : WeightShift(tuning, shiftSeconds);
            var quiet = quick ? new QuietResult(float.NaN, float.NaN, float.NaN, float.NaN, float.NaN, true) : Quiet(tuning, quietSeconds);
            rows.Add(new Row(subject.Name, steps, push, push.Select(p => p >= max).ToArray(), shift, quiet));
            log.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{subject.Name}{(steps ? " +踏み出し" : "")}: 押しの限界 前 {push[0]:0.000} 後ろ {push[1]:0.000} 左 {push[2]:0.000} 右 {push[3]:0.000} m/s、体重移動 {shift.StoodSeconds:0.0} s 荷重 {shift.Share:0.00}、静かな立ち {(quiet.Stood ? "立つ" : "倒れた")}"));
        }

        return rows;
    }

    internal static string Markdown(IReadOnlyList<Row> rows, float max, float shiftSeconds, float quietSeconds, int iterations)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# standbench（立つ制御の共通の試験）");
        sb.AppendLine();
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"押し: 全身の各体へ同じ Δv（= 重心の速さの変化）を 3 秒に足し、4 秒立つ最大の Δv [m/s]（二分探索 {iterations} 回、上限 {max:0.0}。上限に達したものは「≥」）。体重移動: 片足（足 0）へ 100% 寄せて {shiftSeconds:0} 秒。静かな立ち: {quietSeconds:0} 秒。"));
        sb.AppendLine();
        sb.AppendLine("| 立つ制御 | 踏み出し | 前 | 後ろ | 左 | 右 | 体重移動で立った秒 | 達した荷重（足 0） | 外から足す力 [W] | 床が持つ体重 | 関節の隙間 [cm] | 骨盤の傾き 1 秒以降の最大 [°] | 3 秒以降の最大 [°] | 定常（最後の 2 秒の平均）[°] | 1 歩 [ms] |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var r in rows)
        {
            string P(int d) => string.Create(CultureInfo.InvariantCulture, $"{(r.AtLimit[d] ? "≥ " : "")}{r.MaxPush[d]:0.00}");
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"| {r.Subject} | {(r.Steps ? "入れる" : "切る")} | {P(0)} | {P(1)} | {P(2)} | {P(3)} | {r.Shift.StoodSeconds:0.0} | {r.Shift.Share:0.00} | {r.Quiet.GhostShare:0.000} | {r.Quiet.GroundShare:0.000} | {r.Quiet.MaxGapCm:0.0} | {r.Quiet.MaxTiltDegrees:0.0} | {r.Quiet.MaxTiltAfter3Degrees:0.0} | {r.Quiet.SteadyTiltDegrees:0.0} | {r.Quiet.StepMilliseconds:0.00} |"));
        }

        return sb.ToString();
    }

    internal static int Command(Options o)
    {
        var names = o.List("tuning", ["monolith", "stack"]);
        var drive = Enum.Parse<FootDriveKind>(o.Get("drive") ?? "Joint", ignoreCase: true);
        var shiftSeconds = o.Float("seconds", 10f, min: 2f);
        var max = o.Float("max", 2f, min: 0.1f);
        var iterations = o.Int("iterations", 8, min: 1);
        var jobs = o.Int("jobs", 3, min: 1);
        var quietSeconds = 10f;
        var stage = BalanceStage.Layout(o);
        var outBase = o.Get("out") ?? Path.Combine("media_tmp", "bench", "standbench");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outBase))!);
        var subjects = names.Select(n => Create(n, drive, o.List("set", []))).ToList();
        var rows = new List<Row>();
        foreach (var subject in subjects)
        {
            rows.AddRange(Run(subject, shiftSeconds, quietSeconds, max, iterations, jobs, o.Get("skip-quiet") is not null, Console.Out));
        }

        File.WriteAllText(outBase + ".bench.json", JsonSerializer.Serialize(rows, JsonOptions));
        var md = Markdown(rows, max, shiftSeconds, quietSeconds, iterations);
        File.WriteAllText(outBase + ".bench.md", md);
        Console.WriteLine(md);
        Console.WriteLine(outBase + ".bench.md");

        if (o.Get("video") is { } video)
        {
            StandDemo.Stage = stage;
            var scenes = new List<StandDemo.Scene>();
            foreach (var row in rows)
            {
                var subject = subjects.First(s => s.Name == row.Subject);
                var tuning = row.Steps ? subject.WithSteps! : subject.Tuning;
                var label = $"{row.Subject}{(row.Steps ? "+踏み出し" : "")}";
                for (var d = 0; d < 4; d++)
                {
                    var (f, l) = Axis(d);
                    var limit = MathF.Max(0.05f, row.MaxPush[d]);
                    scenes.Add(StandDemo.PushScene($"{label}: {Directions[d]}から押す、限界 {limit:0.00} m/s", tuning, f * limit, l * limit));
                    scenes.Add(StandDemo.PushScene($"{label}: {Directions[d]}から押す、限界の 1.3 倍 {1.3f * limit:0.00} m/s", tuning, f * limit * 1.3f, l * limit * 1.3f));
                }

                scenes.Add(StandDemo.ShiftScene($"{label}: 体重を片足へ 100%", tuning));
            }

            if (o.Get("only") is { } only)
            {
                scenes = scenes.Where(s => s.Title.Contains(only, StringComparison.Ordinal)).ToList();
            }

            var path = Path.GetFullPath(video);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            new SparVideo(1280, 720, 30).MakeCustom("standbench（押しの限界・体重移動）", step => StandDemo.Run(scenes, step), StandDemo.Camera, path, Console.Out);
            Console.WriteLine(path);
        }

        return 0;
    }
}
