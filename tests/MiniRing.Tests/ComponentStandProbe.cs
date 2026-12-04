using System.Globalization;
using System.Numerics;
using System.Text;
using MiniRing.Locomotion;

namespace MiniRing.Tests;

/// <summary>部品を積んだ立つ制御（<see cref="ComponentStandTests"/>）の調査用（通常の実行から外す）。押し・体重移動・踏み出しの様子を数字と時系列で見る。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class ComponentStandProbe
{
    private const float Dt = ComponentStandTests.Dt;
    private const float Degrees = ComponentStandTests.Degrees;

    /// <summary>押し（方向 × 速さ）への耐性。旧い層との比べと、踏み出しありなしの比べ。</summary>
    [TestMethod]
    public void Probe_Push()
    {
        foreach (var (label, tuning) in new (string, FighterTuning)[]
        {
            ("踏み出し 外挿 0.5", ComponentStandTests.With(ComponentStandTests.Stack with { StepTriggerDeficit = 0.025f })),
            ("踏み出し 外挿 0", ComponentStandTests.With(ComponentStandTests.Stack with { StepTriggerDeficit = 0.025f, StepLandShare = 0f })),
            ("踏み出し 外挿 0 閾値 0.04", ComponentStandTests.With(ComponentStandTests.Stack with { StepTriggerDeficit = 0.04f, StepLandShare = 0f })),
        })
        {
            foreach (var (name, direction) in new (string, Vector3)[] { ("後ろへ", Vector3.UnitZ), ("前へ", -Vector3.UnitZ), ("横へ", Vector3.UnitX) })
            {
                foreach (var speed in new[] { 1.2f, 1.6f, 2.0f })
                {
                    var steps = 0;
                    var o = LocomotionLayerHarness.RunStand(tuning, 7f, direction * speed, pushAt: 3f, observe: (_, cpu, _) => steps = cpu.LocomotionLayer?.Components?.Steps ?? steps);
                    Console.WriteLine($"{label} 押し {name} {speed} m/s: downAt={o.DownAt} 捕捉点の誤差(終) {o.PushEnd:0.000} 高さ {o.EndHeight:0.000} 歩数 {steps}");
                }
            }
        }
    }

    /// <summary>骨盤への乱れ（軸 × 大きさ）への戻り。前後の固さの比べ。</summary>
    [TestMethod]
    public void Probe_TrunkDisturbance()
    {
        foreach (var pitch in new[] { 0f, 3f })
        {
            var tuning = ComponentStandTests.With(ComponentStandTests.Stack with { TrunkPitchHz = pitch });
            foreach (var (name, axis) in new (string, Vector3)[] { ("ピッチ", Vector3.UnitX), ("ロール", Vector3.UnitZ), ("ヨー", Vector3.UnitY) })
            {
                foreach (var torque in new[] { 2f, 10f })
                {
                    var r = ComponentStandTests.Disturb(tuning, axis, torque);
                    Console.WriteLine($"前後 {pitch} Hz {name} {torque} N·m: downAt={r.DownAt} 横の最大 {r.PeakRoll:0.0}° 1 秒後 {r.RollAfter1s:0.0}° 前後の最大 {r.PeakPitch:0.0}° 1 秒後 {r.PitchAfter1s:0.0}° ヨーの最大 {r.PeakYaw:0.0}° 1 秒後 {r.YawAfter1s:0.0}°");
                }
            }
        }
    }

    /// <summary>踏み出しの時系列（後ろへ 0.4 m/s の押し。体は −Z を向く）: 相・捕捉点・足首・荷重・骨盤の傾き。</summary>
    [TestMethod]
    public void Probe_StepTrace()
    {
        var tuning = ComponentStandTests.With(ComponentStandTests.Stack with { StepTriggerDeficit = 0.025f });
        LocomotionLayerHarness.RunStand(tuning, 5f, Vector3.UnitZ * 0.4f, pushAt: 3f, observe: (t, cpu, _) =>
        {
            if (t >= 3f && t % 0.05f < Dt && cpu.LocomotionLayer?.Components is { } c)
            {
                var state = LocomotionState.Measure(cpu, BoxingGame.RingSurfaceHeight, LocomotionParameters.Default);
                var a0 = cpu.GetLegChain(0).Ankle;
                var a1 = cpu.GetLegChain(1).Ankle;
                var sum = Math.Max(1e-6f, state.FootLoad[0] + state.FootLoad[1]);
                var deficit = state.Pushable.Length > 0 ? Vector2.Distance(SoleGeometry.NearestInside(state.Capture, state.Pushable), state.Capture) : float.NaN;
                Console.WriteLine(FormattableString.Invariant($"t={t:0.00} 相 {c.StepPhase} 捕捉点Z {state.Capture.Y:0.000} 重心Z {state.Com.Z:0.000} 不足 {deficit:0.000} 足首0 ({a0.X:0.00},{a0.Y - BoxingGame.RingSurfaceHeight:0.00},{a0.Z:0.00}) 足首1 ({a1.X:0.00},{a1.Y - BoxingGame.RingSurfaceHeight:0.00},{a1.Z:0.00}) 荷重 {state.FootLoad[0] / sum:0.00}/{state.FootLoad[1] / sum:0.00} 接地 {c.Grounded} 骨盤の傾き {ComponentStandTests.PelvisTiltDegrees(cpu):0.0}° 着地 {c.Steps}"));
            }
        });
    }

    /// <summary>片足へ寄せた立ちで、足ごとの指令の縦の力と、足裏の測り（F1）が読む実際の縦の力・水平の力・かかとの傾き・膝（B3: 荷重の割合がずれる所）。</summary>
    [TestMethod]
    public void Probe_FootForceTracking()
    {
        static float? Program(float t) => t < 3f ? null : 0.5f - (0.5f * ComponentStandTests.Smooth((t - 3f) / 0.5f));
        var rows = new List<string>();
        foreach (var blend in new[] { 0.1f, 0.3f, 0.6f, 1.0f })
        {
            rows.Add($"--- 姿勢の投影が全部かかる荷重 {blend} W ---");
            var settled = new List<string>();
            var (outcome, _) = ComponentStandTests.RunShift(ComponentStandTests.With(ComponentStandTests.Stack with { LegPostureBlendLoad = blend }), 8f, Program, (t, cpu) =>
            {
                if (t >= 7f && t % 0.5f < Dt && cpu.LocomotionLayer?.Components is { } c)
                {
                    settled.Add(Describe(cpu, c, t));
                }
            });
            rows.Add($"downAt={outcome.DownAt}");
            rows.AddRange(settled.Take(1));
        }

        foreach (var row in rows)
        {
            Console.WriteLine(row);
        }
    }

    private static string Describe(Fighter cpu, StandController c, float t)
    {
        var w = cpu.TotalMass * 9.81f;
        var sb = new StringBuilder(string.Create(CultureInfo.InvariantCulture, $"t={t:0.0} 総 {c.CommandedForce.Y / w:0.00}W"));
        for (var foot = 0; foot < 2; foot++)
        {
            var r = FootSole.Read(cpu, foot, Dt, BoxingGame.RingSurfaceHeight, w);
            var chain = cpu.GetLegChain(foot);
            var rel = Quaternion.Concatenate(cpu.World.GetState(chain.Shin).Orientation, Quaternion.Conjugate(cpu.World.GetState(chain.Thigh).Orientation));
            var knee = 2f * MathF.Acos(Math.Clamp(MathF.Abs(rel.W), 0f, 1f)) * Degrees;
            sb.Append(CultureInfo.InvariantCulture, $" | 足{foot} 指令 {c.FootForce[foot].Y / w:0.00}W 実際 {r.Force.Y / w:0.00}W 膝 {knee:0}°");
        }

        return sb.ToString();
    }

    /// <summary>前へ歩く指令（B5a）の時系列: 相・歩数・捕捉点の誤差・骨盤の前方の位置と速さ・荷重・傾き。</summary>
    [TestMethod]
    public void Probe_WalkTrace()
    {
        var tuning = ComponentStandTests.With(ComponentStandTests.Stack with { StepTriggerDeficit = 0.025f });
        using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        var cpu = game.Cpu;
        var forward = Vector3.Transform(Vector3.UnitZ, cpu.World.GetState(cpu.Parts.Pelvis).Orientation);
        forward.Y = 0f;
        forward = Vector3.Normalize(forward);
        var velocity = new Vector2(forward.X, forward.Z) * 0.35f;
        var start = Vector3.Zero;
        for (var i = 0; i < 240 * 9; i++)
        {
            var t = (i + 1) * Dt;
            cpu.LocomotionGoal = new LocomotionGoal(null, null, t is >= 3f and < 6f ? velocity : null);
            game.Step(default, Dt);
            if (i == 240 * 3)
            {
                start = cpu.PelvisPosition;
            }

            if (i >= 240 * 3 - 12 && i % 24 == 0 && cpu.LocomotionLayer?.Components is { } c)
            {
                var state = LocomotionState.Measure(cpu, BoxingGame.RingSurfaceHeight, LocomotionParameters.Default);
                var sum = Math.Max(1e-6f, state.FootLoad[0] + state.FootLoad[1]);
                var ahead = (Vector3 p) => Vector3.Dot(p - start, forward);
                Console.WriteLine(FormattableString.Invariant($"t={t - 3f:0.0} 相 {c.StepPhase} 歩 {c.Steps} 足{c.SwingFoot} 捕捉点の誤差 ({c.CaptureError.X:0.00},{c.CaptureError.Y:0.00}) 重心の前方 {ahead(new Vector3(state.Com.X, start.Y, state.Com.Z)):0.00} 速さ {Vector3.Dot(state.ComVelocity, forward):0.00} 足首0 {ahead(new Vector3(cpu.GetLegChain(0).Ankle.X, start.Y, cpu.GetLegChain(0).Ankle.Z)):0.00} 足首1 {ahead(new Vector3(cpu.GetLegChain(1).Ankle.X, start.Y, cpu.GetLegChain(1).Ankle.Z)):0.00} 荷重 {state.FootLoad[0] / sum:0.00}/{state.FootLoad[1] / sum:0.00} 傾き {ComponentStandTests.PelvisTiltDegrees(cpu):0.0}° {cpu.State}"));
            }

            if (cpu.State != FighterState.Standing)
            {
                break;
            }
        }
    }

    /// <summary>
    /// 打たれていないのに倒れる（統括の最優先、S2 の B7）の時系列: 足を動かさない打ち合い（swarmer 対 champion、間合い 1.0 m、種 1）の赤（<c>game.Player</c>）の、層の内側
    /// （高さの参照と実際の高さ、縦の力の指令と配った力、荷重、捕捉点の誤差、踏み出しの相、圧力中心の飽和、骨盤の傾き）。
    /// </summary>
    [TestMethod]
    public void Probe_StumbleTrace()
    {
        var corners = new BoxingCorners("bout", s => new StationaryControl(MiniRing.Bots.BotCatalog.Create("swarmer", s)), s => new StationaryControl(MiniRing.Bots.BotCatalog.Create("champion", s)), VoxelGloves: true)
            with { Ring = RingLayout.BalanceStage with { StartGap = 1.0f } };
        using var game = new BoxingGame(FighterTuning.SupportPairFight with { Locomotion = FighterTuning.SupportPairFight.Locomotion! with { StepTriggerDeficit = float.Parse(Environment.GetEnvironmentVariable("STUMBLE_STEP") ?? "0.025", System.Globalization.CultureInfo.InvariantCulture), HeightForceLimit = float.Parse(Environment.GetEnvironmentVariable("STUMBLE_HFL") ?? "1.05", System.Globalization.CultureInfo.InvariantCulture) } }, 1, corners);
        var red = game.Player;
        for (var i = 0; i < 240 * 7; i++)
        {
            game.Step(default, Dt);
            var t = (i + 1) * Dt;
            if (t >= 4.3f && t <= 5.9f && i % 12 == 0 && red.LocomotionLayer?.Components is { } c)
            {
                var state = LocomotionState.Measure(red, BoxingGame.RingSurfaceHeight, LocomotionParameters.Default);
                var w = state.Mass * 9.81f;
                var sum = Math.Max(1e-6f, state.FootLoad[0] + state.FootLoad[1]);
                Console.WriteLine(FormattableString.Invariant($"t={t:0.00} 骨盤 {red.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:0.00} 重心の高さ {state.Com.Y - state.FloorY:0.000} 参照 {c.HeightReference:0.000} 指令Y {c.CommandedForce.Y / w:0.00}W 配った {c.Achieved.Y / w:0.00}W 荷重 {state.FootLoad[0] / sum:0.00}/{state.FootLoad[1] / sum:0.00} 捕捉点の誤差 ({c.CaptureError.X:0.00},{c.CaptureError.Y:0.00}) 相 {c.StepPhase} 歩 {c.Steps} 飽和 {c.FootSaturated[0]}/{c.FootSaturated[1]} 接地 {c.Grounded} 傾き {ComponentStandTests.PelvisTiltDegrees(red):0.0}° 頭 {red.LastCommand.HeadOffset.Y:0.00}"));
            }
        }
    }

    /// <summary>関節の上限（張り 1・無傷）に対する、立つ・片足へ寄せる・押される間の要るトルクの最大の比（1 を超えると切られて、張り 1 でも結果が変わる）。</summary>
    [TestMethod]
    public void Probe_LimitUse()
    {
        static float? Program(float t) => t < 3f ? null : 0.5f - (0.5f * ComponentStandTests.Smooth((t - 3f) / 0.5f));
        var use = new float[4];
        ComponentStandTests.RunShift(ComponentStandTests.With(ComponentStandTests.Stack), 8f, Program, (_, cpu) =>
        {
            if (cpu.LocomotionLayer?.Components?.JointLimitUse is { } u)
            {
                for (var k = 0; k < 4; k++)
                {
                    use[k] = MathF.Max(use[k], u[k]);
                }
            }
        });
        var limits = ComponentStandTests.With(ComponentStandTests.Stack);
        Console.WriteLine($"片足へ寄せる 8 秒: 上限に対する最大の比 股 {use[0]:0.00} 膝 {use[1]:0.00} 足首 {use[2]:0.00} つま先 {use[3]:0.00}");
        _ = limits;
    }

    /// <summary>"名前=値" の組（カンマ区切り）で <see cref="LocomotionTuning"/> を上書きした写し。</summary>
    private static LocomotionTuning WithOverrides(LocomotionTuning tuning, string? overrides)
    {
        if (string.IsNullOrWhiteSpace(overrides))
        {
            return tuning;
        }

        var copy = (LocomotionTuning)typeof(object).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(tuning, null)!;
        foreach (var item in overrides.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = item.Split('=', 2);
            var property = typeof(LocomotionTuning).GetProperty(parts[0].Trim())!;
            var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            property.SetValue(copy, type.IsEnum ? Enum.Parse(type, parts[1], true) : Convert.ChangeType(parts[1], type, CultureInfo.InvariantCulture));
        }

        return copy;
    }

    /// <summary>
    /// 打たれていないのに倒れる数（足を動かさない打ち合い、種 1〜6、<c>STUMBLE_SECONDS</c> 秒（既定 20）、赤・青の合計）を、調整値の上書き（<c>STUMBLE_SET</c> = "名前=値,..."）ごとに数える。
    /// 倒れた時の意識が 0.9 以上のものだけ数える（ノックアウトは除く）。
    /// </summary>
    [TestMethod]
    public void Probe_StumbleCount()
    {
        var overrides = Environment.GetEnvironmentVariable("STUMBLE_SET");
        var seconds = float.Parse(Environment.GetEnvironmentVariable("STUMBLE_SECONDS") ?? "20", CultureInfo.InvariantCulture);
        var seeds = (Environment.GetEnvironmentVariable("STUMBLE_SEEDS") ?? "1,2,3,4,5,6").Split(',').Select(int.Parse).ToArray();
        var perSeed = new string[seeds.Length];
        Parallel.For(0, seeds.Length, new ParallelOptions { MaxDegreeOfParallelism = 3 }, k =>
        {
            var seed = seeds[k];
            var corners = new BoxingCorners("bout", s => new StationaryControl(MiniRing.Bots.BotCatalog.Create("swarmer", s)), s => new StationaryControl(MiniRing.Bots.BotCatalog.Create("champion", s)), VoxelGloves: true)
                with { Ring = RingLayout.BalanceStage with { StartGap = 1.0f } };
            var tuning = FighterTuning.SupportPairFight with { Locomotion = WithOverrides(FighterTuning.SupportPairFight.Locomotion!, overrides) };
            using var game = new BoxingGame(tuning, seed, corners);
            var falls = new List<string>();
            var wasDown = new bool[2];
            for (var i = 0; i < (int)(240 * seconds); i++)
            {
                game.Step(default, Dt);
                if (game.RoundOver || game.InBreak || game.MatchOver)
                {
                    // ラウンドが終わった（ノックダウン・死・時間切れ）: 世界が作り直される前に打ち切って記録する。
                    falls.Add(FormattableString.Invariant($"ラウンド終了@{(i + 1) * Dt:0.0}"));
                    break;
                }

                var fighters = new[] { game.Player, game.Cpu };
                for (var who = 0; who < 2; who++)
                {
                    var f = fighters[who];
                    var down = f.State != FighterState.Standing || f.PelvisPosition.Y - BoxingGame.RingSurfaceHeight < 0.5f;
                    if (down && !wasDown[who] && f.Consciousness >= 0.9f)
                    {
                        falls.Add(FormattableString.Invariant($"{(who == 0 ? "赤" : "青")}@{(i + 1) * Dt:0.0}"));
                    }

                    wasDown[who] = down;
                }
            }

            perSeed[k] = $"種 {seed}: {falls.Count} {string.Join(" ", falls)}";
        });
        Console.WriteLine($"設定 [{overrides ?? "既定"}] 秒 {seconds}: " + string.Join(" | ", perSeed));
    }

    /// <summary>
    /// 左右の歩きの連続（動画 standmilestone の歩きの場面と同じ: 3〜6 秒左へ、8〜11 秒右へ、14 秒まで）を、相手との始めの間合い（舞台の StartGap）を変えて。
    /// 環境変数 WALK_GAPS（カンマ区切り、既定 1.0,1.3,2.0,3.0）・WALK_SPEED（既定 0.25）・WALK_SET（"名前=値,..." の層の上書き）。倒れた時刻（無ければ立った）と、歩いた量。
    /// </summary>
    [TestMethod]
    public void Probe_WalkGap()
    {
        var gaps = (Environment.GetEnvironmentVariable("WALK_GAPS") ?? "1.0,1.3,2.0,3.0").Split(',').Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        var speed = float.Parse(Environment.GetEnvironmentVariable("WALK_SPEED") ?? "0.25", CultureInfo.InvariantCulture);
        var tuning = FighterTuning.SupportPairFight with { Locomotion = WithOverrides(FighterTuning.SupportPairFight.Locomotion!, Environment.GetEnvironmentVariable("WALK_SET")) };
        var lines = new string[gaps.Length];
        Parallel.For(0, gaps.Length, new ParallelOptions { MaxDegreeOfParallelism = 3 }, k =>
        {
            var corners = new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()) with { Ring = RingLayout.BalanceStage with { StartGap = gaps[k] } };
            using var game = new BoxingGame(tuning, 1, corners);
            var cpu = game.Cpu;
            var forward = Vector3.Transform(Vector3.UnitZ, cpu.World.GetState(cpu.Parts.Pelvis).Orientation);
            forward.Y = 0f;
            forward = Vector3.Normalize(forward);
            var left = Vector3.Cross(Vector3.UnitY, forward);
            var start = cpu.PelvisPosition;
            var downAt = float.NaN;
            var atLeftEnd = 0f;
            for (var i = 0; i < 240 * 14; i++)
            {
                var t = (i + 1) * Dt;
                var sign = t is >= 3f and < 6f ? 1f : t is >= 8f and < 11f ? -1f : 0f;
                var heading = left * sign * speed;
                cpu.LocomotionGoal = new LocomotionGoal(null, null, sign == 0f ? null : new Vector2(heading.X, heading.Z));
                game.Step(default, Dt);
                if (i == (int)(7f / Dt))
                {
                    atLeftEnd = Vector3.Dot(cpu.PelvisPosition - start, left);
                }

                if (cpu.State != FighterState.Standing || cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight < 0.5f)
                {
                    downAt = t;
                    break;
                }
            }

            lines[k] = FormattableString.Invariant($"間合い {gaps[k]:0.0} m: {(float.IsNaN(downAt) ? "立った" : $"倒れた {downAt:0.0} s")}  左へ {atLeftEnd:0.00} m  最後の左右の位置 {Vector3.Dot(cpu.PelvisPosition - start, left):0.00} m");
        });
        Console.WriteLine("左右の歩き（速さ " + speed.ToString("0.00", CultureInfo.InvariantCulture) + " m/s）\n" + string.Join("\n", lines));
    }

    /// <summary>
    /// 速さの目標で 3〜6 秒歩く（Probe_WalkLedger と同じ場）を、向き（WALKD_DIRS、既定 front,back,left,right）× 速さ（WALKD_SPEEDS、既定 0.25）× 始めの間合い（WALKD_GAPS、既定 は既定のリング）で。
    /// 層の上書きは WALKD_SET。10 秒（WALKD_SECONDS）までに倒れた時刻（無ければ「立」）と、止まったあとに歩いた量（命令の向きへ [cm]）。
    /// </summary>
    [TestMethod]
    public void Probe_WalkDirs()
    {
        var dirs = (Environment.GetEnvironmentVariable("WALKD_DIRS") ?? "front,back,left,right").Split(',');
        var speeds = (Environment.GetEnvironmentVariable("WALKD_SPEEDS") ?? "0.25").Split(',').Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        var gaps = (Environment.GetEnvironmentVariable("WALKD_GAPS") ?? "-").Split(',');
        var seconds = float.Parse(Environment.GetEnvironmentVariable("WALKD_SECONDS") ?? "10", CultureInfo.InvariantCulture);
        var tuning = FighterTuning.SupportPairFight with { Locomotion = WithOverrides(FighterTuning.SupportPairFight.Locomotion!, Environment.GetEnvironmentVariable("WALKD_SET")) };
        var hold = float.Parse(Environment.GetEnvironmentVariable("WALKD_HOLD") ?? "3", CultureInfo.InvariantCulture);
        var alt = float.Parse(Environment.GetEnvironmentVariable("WALKD_ALT") ?? "0", CultureInfo.InvariantCulture);
        var seeds = (Environment.GetEnvironmentVariable("WALKD_SEEDS") ?? "1").Split(',').Select(int.Parse).ToArray();
        var jobs = (from d in dirs from s in speeds from g in gaps from e in seeds select (d, s, g, e)).ToArray();
        var lines = new string[jobs.Length];
        Parallel.For(0, jobs.Length, new ParallelOptions { MaxDegreeOfParallelism = 3 }, k =>
        {
            var (dir, speed, gap, seed) = jobs[k];
            var style = MiniRing.Bots.BotCatalog.Style("champion");
            var corners = new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard(), PlayerBody: style.Build, PlayerFace: style.Face);
            if (gap != "-")
            {
                corners = corners with { Ring = RingLayout.Boxing with { StartGap = float.Parse(gap, CultureInfo.InvariantCulture), FromCorners = false } };
            }

            using var game = new BoxingGame(tuning, seed, corners);
            var cpu = game.Cpu;
            var forward = Vector3.Transform(Vector3.UnitZ, cpu.World.GetState(cpu.Parts.Pelvis).Orientation);
            forward.Y = 0f;
            forward = Vector3.Normalize(forward);
            var left = Vector3.Cross(Vector3.UnitY, forward);
            // 向き: front・back・left・right、または a<度>（前から左へ回した角度。a45 = 左前、a-45 = 右前、a135 = 左後ろ）。
            var direction = dir switch { "back" => -forward, "left" => left, "right" => -left, _ when dir.StartsWith('a') => (MathF.Cos(float.Parse(dir[1..], CultureInfo.InvariantCulture) * MathF.PI / 180f) * forward) + (MathF.Sin(float.Parse(dir[1..], CultureInfo.InvariantCulture) * MathF.PI / 180f) * left), _ => forward };
            var start = cpu.PelvisPosition;
            var fell = float.NaN;
            var walked = 0f;
            var cycle = new[] { forward, left, -forward, -left };
            for (var i = 0; i < (int)(240 * seconds); i++)
            {
                var t = (i + 1) * Dt;
                // 指令は 3 秒から hold 秒（既定 3）。alt > 0 なら向きを alt 秒ごとに 前 → 左 → 後ろ → 右 と変える。
                var heading = (alt > 0f ? cycle[(int)(MathF.Max(0f, t - 3f) / alt) % 4] : direction) * speed;
                cpu.LocomotionGoal = new LocomotionGoal(null, null, t >= 3f && t < 3f + hold ? new Vector2(heading.X, heading.Z) : null);
                game.Step(default, Dt);
                if (cpu.State != FighterState.Standing || cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight < 0.6f)
                {
                    fell = t;
                    break;
                }

                walked = Vector3.Dot(cpu.PelvisPosition - start, direction) * 100f;
            }

            lines[k] = FormattableString.Invariant($"{dir} {speed:0.00} 間合い {gap} 種 {seed}: {(float.IsNaN(fell) ? "立" : $"倒{fell:0.0}s")} 歩 {walked:0}cm 比 {walked / (speed * 100f * (alt > 0f ? 1f : hold)):0.00}");
        });
        Console.WriteLine("WALKD [" + (Environment.GetEnvironmentVariable("WALKD_SET") ?? "既定") + "]\n" + string.Join("\n", lines));
    }

    /// <summary>
    /// 試合（`boutstat --cmdlog DIR`）で層へ渡った速さの目標の列（*.cmd.tsv: t, vx, vz。0 の刻みは目標なし）を、空のリング（両者 StandGuard）で再生する。
    /// 試合の倒れが指令の列だけで再現するか（再現するなら、腕・相手・当たりに依らない歩きの問題で、この検査台で速く直せる）、試合特有の要因かを分ける。
    /// CMD_DIR（記録のあるフォルダ）、CMD_SET（層の上書き）、CMD_ONLY（ファイル名に含む文字。省略で全部）。出力: ファイルごとの試合の倒れた時刻と、再生の倒れた時刻。
    /// </summary>
    [TestMethod]
    public void Probe_CommandReplay()
    {
        var dir = Environment.GetEnvironmentVariable("CMD_DIR");
        if (string.IsNullOrEmpty(dir))
        {
            Assert.Inconclusive("CMD_DIR が無い");
            return;
        }

        var only = Environment.GetEnvironmentVariable("CMD_ONLY");
        var tuning = FighterTuning.SupportPairFight with { Locomotion = WithOverrides(FighterTuning.SupportPairFight.Locomotion!, Environment.GetEnvironmentVariable("CMD_SET")) };
        var files = Directory.GetFiles(dir, "*.cmd.tsv").Where(f => string.IsNullOrEmpty(only) || Path.GetFileName(f).Contains(only, StringComparison.Ordinal)).Order().ToArray();
        var lines = new string[files.Length];
        Parallel.For(0, files.Length, new ParallelOptions { MaxDegreeOfParallelism = 3 }, k =>
        {
            var name = Path.GetFileName(files[k]);
            var seed = int.Parse(name[(name.IndexOf("_s", StringComparison.Ordinal) + 2)..name.IndexOf('_', name.IndexOf("_s", StringComparison.Ordinal) + 2)], CultureInfo.InvariantCulture);
            var red = name.Contains("_R.", StringComparison.Ordinal);
            var rows = File.ReadAllLines(files[k]).Select(l => l.Split('\t')).Select(p => new Vector2(float.Parse(p[1], CultureInfo.InvariantCulture), float.Parse(p[2], CultureInfo.InvariantCulture))).ToArray();
            var original = File.ReadAllLines(files[k].Replace(".cmd.tsv", ".falls.txt")).Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();
            var corners = new BoxingCorners("bout", _ => new StandGuard(), _ => new StandGuard(), VoxelGloves: true);
            using var game = new BoxingGame(tuning, seed, corners);
            var fighter = red ? game.Player : game.Cpu;
            var fell = float.NaN;
            var path = 0f;
            var commanded = 0f;
            var last = fighter.PelvisPosition;
            var note = "";
            for (var i = 0; i < rows.Length; i++)
            {
                var t = (i + 1) * Dt;
                fighter.LocomotionGoal = new LocomotionGoal(null, null, rows[i].LengthSquared() > 0f ? rows[i] : null);
                game.Step(default, Dt);
                var other = red ? game.Cpu : game.Player;
                if (!ReferenceEquals(red ? game.Player : game.Cpu, fighter) || other.State != FighterState.Standing)
                {
                    // 動かさない側（StandGuard）が倒れた、または世界が作り直された（ダウンのカウント）。再生を打ち切り、倒れた数には数えない。
                    note = FormattableString.Invariant($" 他方が倒れて打ち切り {t:0.0}s");
                    break;
                }

                var now = fighter.PelvisPosition;
                path += MathF.Sqrt(((now.X - last.X) * (now.X - last.X)) + ((now.Z - last.Z) * (now.Z - last.Z)));
                commanded += rows[i].Length() * Dt;
                last = now;
                if (fighter.State != FighterState.Standing || fighter.PelvisPosition.Y - BoxingGame.RingSurfaceHeight < 0.5f)
                {
                    fell = t;
                    break;
                }
            }

            lines[k] = FormattableString.Invariant($"{name}: 試合の倒れ [{string.Join(' ', original)}]  再生 {(float.IsNaN(fell) ? "立" : $"倒{fell:0.0}s")}  {note} 歩いた道 {path:0.0} m / 指令の道 {commanded:0.0} m = {(commanded > 0f ? path / commanded : 0f):0.00}");
        });
        Console.WriteLine("CMDREPLAY [" + (Environment.GetEnvironmentVariable("CMD_SET") ?? "既定") + "]\n" + string.Join("\n", lines));
    }

    /// <summary>
    /// 速さの目標で歩く（`balance --scene velwalk` と同じ場: champion の体の赤、青を見る、既定のリング、3〜6 秒に 0.25 m/s）の、層の内側の時系列（D1）: 踏み出しの相・遊脚、捕捉点の誤差、足ごとの荷重、
    /// 対の道の配りの上限（張り付いた行の数・τ/上限の最大）、圧力中心が足の縁へ飽和したか、骨盤の傾き。環境変数 WALKL_DIR（front/back/left/right）・WALKL_SPEED・WALKL_FROM・WALKL_TO・WALKL_GAP（始めの間合い、無ければ既定）。
    /// </summary>
    [TestMethod]
    public void Probe_WalkLedger()
    {
        var dir = Environment.GetEnvironmentVariable("WALKL_DIR") ?? "front";
        var speed = float.Parse(Environment.GetEnvironmentVariable("WALKL_SPEED") ?? "0.25", CultureInfo.InvariantCulture);
        var from = float.Parse(Environment.GetEnvironmentVariable("WALKL_FROM") ?? "5.8", CultureInfo.InvariantCulture);
        var holdSeconds = float.Parse(Environment.GetEnvironmentVariable("WALKL_HOLD") ?? "3", CultureInfo.InvariantCulture);
        var ledgerInterval = float.Parse(Environment.GetEnvironmentVariable("WALKL_INTERVAL") ?? "0.05", CultureInfo.InvariantCulture);
        var to = float.Parse(Environment.GetEnvironmentVariable("WALKL_TO") ?? "7.2", CultureInfo.InvariantCulture);
        var style = MiniRing.Bots.BotCatalog.Style("champion");
        var corners = new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard(), PlayerBody: style.Build, PlayerFace: style.Face);
        if (Environment.GetEnvironmentVariable("WALKL_GAP") is { } gap)
        {
            corners = corners with { Ring = RingLayout.Boxing with { StartGap = float.Parse(gap, CultureInfo.InvariantCulture), FromCorners = false } };
        }

        var tuning = FighterTuning.SupportPairFight with { Locomotion = WithOverrides(FighterTuning.SupportPairFight.Locomotion!, Environment.GetEnvironmentVariable("WALKL_SET")) };
        using var game = new BoxingGame(tuning, 1, corners);
        var cpu = game.Cpu;
        var forward = Vector3.Transform(Vector3.UnitZ, cpu.World.GetState(cpu.Parts.Pelvis).Orientation);
        forward.Y = 0f;
        forward = Vector3.Normalize(forward);
        var left = Vector3.Cross(Vector3.UnitY, forward);
        var heading = dir switch { "back" => -forward, "left" => left, "right" => -left, _ => forward } * speed;
        Console.WriteLine($"方向 {dir} 速さ {speed:0.00} m/s（3〜6 秒）");
        Console.WriteLine("t | 相 歩 遊脚 | 捕捉誤差(x,z) cm | 荷重 L/R | 行 L/R (張付) | τ/上限 L/R | COP 飽和 L/R | 傾き° | 高さ cm | 状態");
        var last = -1f;
        for (var i = 0; i < 240 * (int)(to + 1f); i++)
        {
            var t = (i + 1) * Dt;
            cpu.LocomotionGoal = new LocomotionGoal(null, null, t >= 3f && t < 3f + holdSeconds ? new Vector2(heading.X, heading.Z) : null);
            game.Step(default, Dt);
            if (t >= from && t <= to && t - last >= ledgerInterval && cpu.LocomotionLayer?.Components is { } c)
            {
                last = t;
                var d = SupportPairProbe.DriveOf(cpu);
                var state = LocomotionState.Measure(cpu, BoxingGame.RingSurfaceHeight, LocomotionParameters.Default);
                var sum = Math.Max(1e-6f, state.FootLoad[0] + state.FootLoad[1]);
                var d0 = d?.Last[0];
                var d1 = d?.Last[1];
                Console.WriteLine(FormattableString.Invariant($"{t:0.00} | {c.StepPhase} {c.Steps} 足{c.SwingFoot} | ({c.CaptureError.X * 100f:0.0},{c.CaptureError.Y * 100f:0.0}) | {state.FootLoad[0] / sum:0.00}/{state.FootLoad[1] / sum:0.00} | {d0?.SaturatedRows}/{d1?.SaturatedRows} 配 {c.Share[0]:0.00}/{c.Share[1]:0.00} 力Y {c.FootForce[0].Y:0}/{c.FootForce[1].Y:0} 指令Fy {c.CommandedForce.Y:0} Y指令 {d0?.CommandedY:0.00}/{d1?.CommandedY:0.00} 実 {d0?.AppliedY:0.00}/{d1?.AppliedY:0.00} 膝τ {d0?.KneeTorque:0}/{d1?.KneeTorque:0}（上限 {d0?.KneeLimit:0}/{d1?.KneeLimit:0}） | {d0?.WorstUsage:0.00}/{d1?.WorstUsage:0.00} | {(c.FootSaturated[0] ? 1 : 0)}/{(c.FootSaturated[1] ? 1 : 0)} | {ComponentStandTests.PelvisTiltDegrees(cpu):0.0} | {(cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight) * 100f:0} | {cpu.State}"));
            }

            if (cpu.State != FighterState.Standing)
            {
                break;
            }
        }
    }

    /// <summary>釣り合いの舞台（動画の場）で、押さずに立たせたときの様子（試験の場との違いを見る）。</summary>
    [TestMethod]
    public void Probe_StageStand()
    {
        foreach (var (label, ring) in new (string, RingLayout?)[] { ("既定のリング", null), ("釣り合いの舞台", RingLayout.BalanceStage) })
        {
            var corners = new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard());
            if (ring is { } r)
            {
                corners = corners with { Ring = r };
            }

            using var game = new BoxingGame(ComponentStandTests.With(ComponentStandTests.Stack with { StepTriggerDeficit = 0.025f }), 1, corners);
            for (var i = 0; i < 240 * 8; i++)
            {
                if (i == 240 * 3)
                {
                    game.World.ApplyLinearImpulse(game.Cpu.Parts.Chest, Vector3.UnitZ * 1.2f * game.World.GetMass(game.Cpu.Parts.Chest));
                }

                game.Step(default, Dt);
                if (i % 120 == 0 && i >= 240 * 3 && game.Cpu.LocomotionLayer?.Components is { } c)
                {
                    var forward = Vector3.Transform(Vector3.UnitZ, game.Cpu.World.GetState(game.Cpu.Parts.Pelvis).Orientation);
                    Console.WriteLine(FormattableString.Invariant($"{label} t={i * Dt:0.0} 状態 {game.Cpu.State} 接地 {c.Grounded} 骨盤の高さ {game.Cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:0.000} 前向き ({forward.X:0.00},{forward.Z:0.00}) 骨盤の位置 {game.Cpu.PelvisPosition} 傾き {ComponentStandTests.PelvisTiltDegrees(game.Cpu):0.0}°"));
                }
            }
        }
    }

    /// <summary>体重の置き場（0.1）を片足へ寄せたときの荷重の割合（旧い層との比べ）。</summary>
    [TestMethod]
    public void Probe_WeightShift()
    {
        static float? Program(float t) => t < 3f ? null : 0.5f - (0.4f * ComponentStandTests.Smooth((t - 3f) / 0.5f));
        foreach (var (label, tuning) in new (string, FighterTuning)[]
        {
            ("旧い層", FighterTuning.LocomotionStand),
            ("部品", ComponentStandTests.With(ComponentStandTests.Stack)),
        })
        {
            var commanded = new List<float>();
            var (outcome, shares) = ComponentStandTests.RunShift(tuning, 9f, Program, (t, cpu) =>
            {
                if (t > 6f && cpu.LocomotionLayer?.Components is { } c && c.Grounded >= 3)
                {
                    commanded.Add(c.Share[0]);
                }
            });
            double Mean(float from, float to) => shares.Where(x => x.Time >= from && x.Time < to).Select(x => (double)x.Share).DefaultIfEmpty(double.NaN).Average();
            Console.WriteLine($"{label} 置き場 0.1: downAt={outcome.DownAt} 荷重の割合(足 0) 3 秒前 {Mean(2f, 3f):0.00} 5〜6 秒 {Mean(5f, 6f):0.00} 8〜9 秒 {Mean(8f, 9f):0.00}（指令 {(commanded.Count > 0 ? commanded.Average() : double.NaN):0.00}） 高さ {outcome.EndHeight:0.000} 配りと床の差 {outcome.DiffMean:0.000}");
        }
    }
}
