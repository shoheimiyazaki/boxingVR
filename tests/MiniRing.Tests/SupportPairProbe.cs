using System.Globalization;
using System.Numerics;
using MiniRing.Locomotion;

namespace MiniRing.Tests;

/// <summary>
/// 支えの対（docs/plans/SUPPORT_PAIR_PLAN.md）の調べ: 立たせて時系列を出す。環境変数 PAIR_SECONDS・PAIR_ATTHZ（姿勢の Hz）・PAIR_SERVOHZ（脚の内蔵サーボ）・
/// PAIR_FOOTFLAT・PAIR_CAPRATE・PAIR_FRICTION・PAIR_MARGIN（仮想の足裏の広げ量 m）・PAIR_CONTACTHZ（足の箱の接触のばね Hz。0 = 世界の値）・PAIR_TOTAL（S2_Table: 1 = 押しを重心の速さで）・PAIR_SCENES（S2_Table の絞り込み）・PAIR_PUSHSPEED・PAIR_SHIFTFROM・PAIR_SHIFTTO（Demo_Replica）・
/// PAIR_SILENCE（1 = 脚の内蔵サーボを切る）・PAIR_PUSH（x,z m/s を 3 秒に胸へ）・PAIR_SHIFT（体重の置き場 0..1 を 2 秒から）・PAIR_EVERY（出力の間隔の歩）。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class SupportPairProbe
{
    public TestContext TestContext { get; set; } = null!;

    private static float Env(string name, float fallback) =>
        float.TryParse(Environment.GetEnvironmentVariable(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    /// <summary>足 foot のかかとの横の傾き [度]（上向きの世界の X 成分。+ は +x 側へ上が傾く）。</summary>
    private static float Roll(Fighter f, int foot)
    {
        var up = Vector3.Transform(Vector3.UnitY, f.World.GetState(f.GetLegChain(foot).Heel).Orientation);
        return MathF.Asin(Math.Clamp(up.X, -1f, 1f)) * 180f / MathF.PI;
    }

    /// <summary>
    /// S2 の表: 場面ごとに 1 行（PAIR_ATTHZ・PAIR_CAPRATE・PAIR_FOOTFLAT・PAIR_MARGIN は Stand_Timeline と同じ。PAIR_SCENES = 場面の絞り込み（部分一致の文字列）。
    /// 押しは体の前後左右（前 +、左 +）の速さ。
    /// </summary>
    [TestMethod]
    public void S2_Table()
    {
        var baseTuning = FighterTuning.SupportPairStand;
        var layer = baseTuning.Locomotion! with
        {
            AttitudeHz = Env("PAIR_ATTHZ", baseTuning.Locomotion!.AttitudeHz),
            CaptureRate = Env("PAIR_CAPRATE", baseTuning.Locomotion!.CaptureRate),
            Friction = Env("PAIR_FRICTION", baseTuning.Locomotion!.Friction),
            FootFlatStiffness = Env("PAIR_FOOTFLAT", baseTuning.Locomotion!.FootFlatStiffness),
            SoleMargin = Env("PAIR_MARGIN", baseTuning.Locomotion!.SoleMargin),
            LegSelfWeight = Env("PAIR_LEGWEIGHT", baseTuning.Locomotion!.LegSelfWeight),
            FootContactHz = Env("PAIR_CONTACTHZ", baseTuning.Locomotion!.FootContactHz),
            SettledOffsetShare = Env("PAIR_PERP", baseTuning.Locomotion!.SettledOffsetShare),
            SilenceLegServos = false,
        };
        var tuning = baseTuning with { Locomotion = layer };
        var filter = Environment.GetEnvironmentVariable("PAIR_SCENES") ?? "";
        var seconds = Env("PAIR_SECONDS", 12f);
        var scenes = new List<(string Name, Vector2? Push, float? Shift)>();
        foreach (var share in new[] { 0.75f, 0.85f, 0.9f, 1f })
        {
            scenes.Add(($"shift {share * 100:F0}%", null, 1f - share));
        }

        var byTotal = Env("PAIR_TOTAL", 1f) > 0.5f;
        foreach (var speed in Speeds(byTotal))
        {
            scenes.Add(($"push front {speed}", new Vector2(speed, 0f), null));
            scenes.Add(($"push back {speed}", new Vector2(-speed, 0f), null));
            scenes.Add(($"push left {speed}", new Vector2(0f, speed), null));
            scenes.Add(($"push right {speed}", new Vector2(0f, -speed), null));
        }

        foreach (var (name, push, shift) in scenes)
        {
            if (!name.Contains(filter, StringComparison.Ordinal))
            {
                continue;
            }

            var maxShare = 0f;
            var endShare = 0f;
            var satSteps = 0;
            var steps = 0;
            var maxTilt = 0f;
            var outcome = LocomotionLayerHarness.RunStand(tuning, seconds, observe: (t, f, frame) =>
            {
                if (t < 3f || f.LocomotionLayer is not { } l || frame is null)
                {
                    return;
                }

                var w = f.TotalMass * 9.81f;
                var big = MathF.Max(frame.FootForce[0].Y, frame.FootForce[1].Y) / w;
                maxShare = MathF.Max(maxShare, big);
                endShare = big;
                satSteps += l.SaturatedJoints > 0 ? 1 : 0;
                steps++;
                var up = Vector3.Transform(Vector3.UnitY, f.World.GetState(f.Parts.Pelvis).Orientation);
                maxTilt = MathF.Max(maxTilt, MathF.Acos(Math.Clamp(up.Y, -1f, 1f)) * 180f / MathF.PI);
            }, shift: shift is { } s ? t => t > 2f ? s : null : null, bodyPush: push, pushByTotalMass: byTotal);
            TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"| {name} | {(float.IsNaN(outcome.DownAt) ? $"stands {seconds:F0} s" : $"down {outcome.DownAt:F1} s")} | {maxShare * 100:F0}% / {endShare * 100:F0}% | {(steps > 0 ? satSteps * 100f / steps : 0):F0}% | {maxTilt:F1}° | {outcome.EndHeight:F2} |"));
        }
    }

    /// <summary>S2_Table の押しの速さ。PAIR_SPEEDS（カンマ区切り）で上書き。</summary>
    private static float[] Speeds(bool byTotal)
    {
        var text = Environment.GetEnvironmentVariable("PAIR_SPEEDS");
        return text is { Length: > 0 } ? [.. text.Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture))] : byTotal ? [0.1f, 0.2f, 0.3f] : [0.3f, 0.8f];
    }

    private sealed class DemoControl : IFighterControl
    {
        public FighterCommand Read(in FighterSense sense, float dt)
        {
            var face = sense.OpponentChest - sense.Self.Origin;
            face.Y = 0f;
            face = face.LengthSquared() > 1e-6f ? Vector3.Normalize(face) : Vector3.UnitZ;
            return new FighterCommand(Vector3.Zero, face, new HandCommand(AiControl.Guard(Hand.Left, sense.ArmReach), false), new HandCommand(AiControl.Guard(Hand.Right, sense.ArmReach), false));
        }
    }

    /// <summary>動画 standpair の筋書きの再現（Arena の StandDemo と同じ: 手の構え = AiControl.Guard、1/60 s の歩、2.5 秒に後ろへ PAIR_PUSHSPEED m/s、PAIR_SHIFT 秒から体重を PAIR_SHIFTTO へ）。</summary>
    [TestMethod]
    public void Demo_Replica()
    {
        var baseTuning = FighterTuning.SupportPairStand;
        var layer = baseTuning.Locomotion! with
        {
            FootFlatStiffness = Env("PAIR_FOOTFLAT", baseTuning.Locomotion!.FootFlatStiffness),
            CaptureRate = Env("PAIR_CAPRATE", baseTuning.Locomotion!.CaptureRate),
            AttitudeHz = Env("PAIR_ATTHZ", baseTuning.Locomotion!.AttitudeHz),
        };
        var tuning = baseTuning with { Locomotion = layer };
        using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => new DemoControl(), _ => new StandGuard()));
        const float dt = 1f / 60f;
        var pushed = false;
        var seconds = Env("PAIR_SECONDS", 10f);
        var speed = Env("PAIR_PUSHSPEED", 0.3f);
        var shiftFrom = Env("PAIR_SHIFTFROM", 5f);
        var shiftTo = Env("PAIR_SHIFTTO", 0.15f);
        var n = 0;
        for (var t = 0f; t < seconds; t += dt)
        {
            var cpu = game.Cpu;
            if (!pushed && t >= 2.5f)
            {
                var away = cpu.PelvisPosition - game.Player.PelvisPosition;
                away.Y = 0f;
                away = Vector3.Normalize(away);
                game.World.ApplyLinearImpulse(cpu.Parts.Chest, away * (speed * cpu.TotalMass));
                pushed = true;
            }

            if (t >= shiftFrom)
            {
                cpu.LocomotionGoal = new MiniRing.Locomotion.LocomotionGoal(shiftTo);
            }

            game.Step(default, dt);
            if (n++ % 15 == 0 && cpu.LocomotionLayer is { } l)
            {
                var up = Vector3.Transform(Vector3.UnitY, game.World.GetState(cpu.Parts.Pelvis).Orientation);
                TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"t={t:F2} h={cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:F3} tilt={MathF.Acos(Math.Clamp(up.Y, -1f, 1f)) * 180f / MathF.PI:F1} state={cpu.State} pts={l.Grounded} cap={l.CaptureError.X * 100:F1},{l.CaptureError.Y * 100:F1}cm armed={l.Armed} com={cpu.CenterOfMass.X:F3},{cpu.CenterOfMass.Z:F3} roll=({Roll(cpu, 0):F1},{Roll(cpu, 1):F1}) heels=({cpu.World.GetState(cpu.GetLegChain(0).Heel).Position.X:F3},{cpu.World.GetState(cpu.GetLegChain(0).Heel).Position.Z:F3})/({cpu.World.GetState(cpu.GetLegChain(1).Heel).Position.X:F3},{cpu.World.GetState(cpu.GetLegChain(1).Heel).Position.Z:F3})"));
            }
        }
    }

    /// <summary>
    /// 抜けた足の滑りの測り（S2 の続き (a)）: 足ごとに、着いている点の数・足裏の点の高さ（かかと側 4 点 / つま先側 4 点の最小）・足の傾き（ロール・ピッチ）・
    /// かかとの水平の動き（2 秒からの変位と速さ）・足への床の力（実際 / 配った）・膝と股の曲げを出す。PAIR_SHIFT（既定 0）で片足へ寄せる。
    /// </summary>
    [TestMethod]
    public void Slide_Timeline()
    {
        var baseTuning = FighterTuning.SupportPairStand;
        var layer = baseTuning.Locomotion! with
        {
            FootFlatStiffness = Env("PAIR_FOOTFLAT", baseTuning.Locomotion!.FootFlatStiffness),
            CaptureRate = Env("PAIR_CAPRATE", baseTuning.Locomotion!.CaptureRate),
            Friction = Env("PAIR_FRICTION", baseTuning.Locomotion!.Friction),
            LegSelfWeight = Env("PAIR_LEGWEIGHT", baseTuning.Locomotion!.LegSelfWeight),
            FootContactHz = Env("PAIR_CONTACTHZ", baseTuning.Locomotion!.FootContactHz),
            SettledOffsetShare = Env("PAIR_PERP", baseTuning.Locomotion!.SettledOffsetShare),
        };
        var tuning = baseTuning with { Locomotion = layer, LegServoHz = Env("PAIR_SERVOHZ", baseTuning.LegServoHz) };
        var shift = Env("PAIR_SHIFT", 0f);
        var bodyText = Environment.GetEnvironmentVariable("PAIR_BODY");
        Vector2? bodyPush = bodyText is { Length: > 0 } && bodyText.Split(',') is [var bf, var bl] ? new Vector2(float.Parse(bf, CultureInfo.InvariantCulture), float.Parse(bl, CultureInfo.InvariantCulture)) : null;
        var every = (int)Env("PAIR_EVERY", 24f);
        var step = 0;
        var origin = new Vector3[2];
        var maxSlide = new float[2];
        var carriedSum = 0f;
        var carriedN = 0;
        var captured = false;
        var outcome = LocomotionLayerHarness.RunStand(tuning, Env("PAIR_SECONDS", 6f), shift: float.IsNaN(shift) ? null : t => t > 2f ? shift : null, bodyPush: bodyPush, pushByTotalMass: true, observe: (t, f, frame) =>
        {
            if (t < 2f || f.LocomotionLayer is not { } l)
            {
                return;
            }

            var state = LocomotionState.Measure(f, BoxingGame.RingSurfaceHeight, LocomotionParameters.Default);
            if (!captured)
            {
                origin[0] = f.World.GetState(f.GetLegChain(0).Heel).Position;
                origin[1] = f.World.GetState(f.GetLegChain(1).Heel).Position;
                captured = true;
            }

            for (var q = 0; q < 2; q++)
            {
                maxSlide[q] = MathF.Max(maxSlide[q], (f.World.GetState(f.GetLegChain(q).Heel).Position - origin[q]).Length());
            }

            carriedSum += l.PairCarried / (f.TotalMass * 9.81f);
            carriedN++;
            if (step++ % every != 0)
            {
                return;
            }

            var w = f.TotalMass * 9.81f;
            var pel = f.World.GetState(f.Parts.Pelvis);
            var pelUp = Vector3.Transform(Vector3.UnitY, pel.Orientation);
            var text = new System.Text.StringBuilder(string.Create(CultureInfo.InvariantCulture, $"t={t:F2} tilt={MathF.Acos(Math.Clamp(pelUp.Y, -1f, 1f)) * 57.3f:F1} up=({pelUp.X:F3},{pelUp.Z:F3}) com=({f.CenterOfMass.X:F3},{f.CenterOfMass.Z:F3}) cap={l.CaptureError.X * 100f:F1},{l.CaptureError.Y * 100f:F1}cm Matt={l.AttitudeMomentDiag} Mcap={l.CaptureMoment} h={pel.Position.Y - BoxingGame.RingSurfaceHeight:F3}"));
            for (var foot = 0; foot < 2; foot++)
            {
                var heelState = f.World.GetState(f.GetLegChain(foot).Heel);
                var up = Vector3.Transform(Vector3.UnitY, heelState.Orientation);
                var fwd = Vector3.Transform(Vector3.UnitZ, heelState.Orientation);
                var roll = MathF.Asin(Math.Clamp(up.X, -1f, 1f)) * 180f / MathF.PI;
                var pitch = MathF.Asin(Math.Clamp(up.Z, -1f, 1f)) * 180f / MathF.PI;
                var d = heelState.Position - origin[foot];
                var heelMin = float.MaxValue;
                var toeMin = float.MaxValue;
                var n = 0;
                var mask = new System.Text.StringBuilder();
                for (var i = 0; i < state.Points.Count; i++)
                {
                    var p = state.Points[i];
                    if (p.Foot != foot)
                    {
                        continue;
                    }

                    var h = p.Position.Y - state.FloorY;
                    var k = n % 8;
                    if (k < 4) { heelMin = MathF.Min(heelMin, h); } else { toeMin = MathF.Min(toeMin, h); }
                    mask.Append(state.Grounded[i] ? '#' : '.');
                    n++;
                }

                var footYaw = (MathF.Atan2(fwd.X, fwd.Z) - MathF.Atan2(Vector3.Transform(Vector3.UnitZ, f.World.GetState(f.Parts.Pelvis).Orientation).X, Vector3.Transform(Vector3.UnitZ, f.World.GetState(f.Parts.Pelvis).Orientation).Z)) * 57.3f;
                // 股: 骨盤に対する腿の回転ベクトル [度]（X = 前後の振り、Y = ひねり、Z = 開き）。
                var rel = Quaternion.Concatenate(f.World.GetState(f.GetLegChain(foot).Thigh).Orientation, Quaternion.Conjugate(f.World.GetState(f.Parts.Pelvis).Orientation));
                var relAngle = 2f * MathF.Acos(Math.Clamp(MathF.Abs(rel.W), 0f, 1f));
                var relAxis = rel.W < 0f ? -new Vector3(rel.X, rel.Y, rel.Z) : new Vector3(rel.X, rel.Y, rel.Z);
                var hip = relAxis.LengthSquared() > 1e-12f ? Vector3.Normalize(relAxis) * relAngle * 57.3f : Vector3.Zero;
                // つま先の折れ: かかとの箱に対するつま先の箱の回転（度）。
                var toeRel = Quaternion.Concatenate(f.World.GetState(f.GetLegChain(foot).Toe).Orientation, Quaternion.Conjugate(heelState.Orientation));
                var toeBend = 2f * MathF.Acos(Math.Clamp(MathF.Abs(toeRel.W), 0f, 1f)) * 57.3f;
                var actual = frame is { } fr ? fr.FootForce[foot] / w : Vector3.Zero;
                var dist = foot == 0 ? l.DistributedFootForces.Foot0 / w : l.DistributedFootForces.Foot1 / w;
                text.Append(string.Create(CultureInfo.InvariantCulture,
                    $" | F{foot} pts={mask} hMin={heelMin * 100f:F1}/{toeMin * 100f:F1}cm roll={roll:F1} pitch={pitch:F1} d=({d.X * 100f:F1},{d.Z * 100f:F1})cm v=({heelState.LinearVelocity.X:F2},{heelState.LinearVelocity.Z:F2}) y={heelState.Position.Y * 100f:F1} real=({actual.X:F2},{actual.Y:F2},{actual.Z:F2}) pair=({dist.X:F2},{dist.Y:F2},{dist.Z:F2}) knee={f.KneeBend((Hand)foot) * 57.3f:F0} yaw={footYaw:F1} toe={toeBend:F1} hip=({hip.X:F1},{hip.Y:F1},{hip.Z:F1}) drv=({f.DiagFootDrive(foot).Force.X / w:F3},{f.DiagFootDrive(foot).Force.Z / w:F3}) err=({f.DiagFootDrive(foot).Error.X * 100f:F1},{f.DiagFootDrive(foot).Error.Z * 100f:F1})cm hx={heelState.Position.X:F3} hz={heelState.Position.Z:F3} toez={f.World.GetState(f.GetLegChain(foot).Toe).Position.Z:F3} px={f.World.GetState(f.Parts.Pelvis).Position.X:F3}"));
            }

            TestContext.WriteLine(text.ToString());
        });
        TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"SUMMARY down={outcome.DownAt:F2} slide0={maxSlide[0] * 100f:F1}cm slide1={maxSlide[1] * 100f:F1}cm carried={carriedSum / Math.Max(1, carriedN):F3} ground={outcome.GroundShare:F3} ghost={outcome.GhostShare:F3}"));
    }

    [TestMethod]
    public void Stand_Timeline()
    {
        var baseTuning = FighterTuning.SupportPairStand;
        var layer = baseTuning.Locomotion! with
        {
            AttitudeHz = Env("PAIR_ATTHZ", baseTuning.Locomotion!.AttitudeHz),
            FootFlatStiffness = Env("PAIR_FOOTFLAT", baseTuning.Locomotion!.FootFlatStiffness),
            CaptureRate = Env("PAIR_CAPRATE", baseTuning.Locomotion!.CaptureRate),
            Friction = Env("PAIR_FRICTION", baseTuning.Locomotion!.Friction),
            SoleMargin = Env("PAIR_MARGIN", baseTuning.Locomotion!.SoleMargin),
            LegSelfWeight = Env("PAIR_LEGWEIGHT", baseTuning.Locomotion!.LegSelfWeight),
            FootContactHz = Env("PAIR_CONTACTHZ", baseTuning.Locomotion!.FootContactHz),
            SettledOffsetShare = Env("PAIR_PERP", baseTuning.Locomotion!.SettledOffsetShare),
            SilenceLegServos = Env("PAIR_SILENCE", 0f) > 0.5f,
        };
        var tuning = baseTuning with { Locomotion = layer, LegServoHz = Env("PAIR_SERVOHZ", baseTuning.LegServoHz) };
        var pushText = Environment.GetEnvironmentVariable("PAIR_PUSH");
        var push = Vector3.Zero;
        if (pushText is { } t0 && t0.Split(',') is [var px, var pz])
        {
            push = new Vector3(float.Parse(px, CultureInfo.InvariantCulture), 0f, float.Parse(pz, CultureInfo.InvariantCulture));
        }

        var shift = Env("PAIR_SHIFT", float.NaN);
        var every = (int)Env("PAIR_EVERY", 24f);
        var step = 0;
        var outcome = LocomotionLayerHarness.RunStand(tuning, Env("PAIR_SECONDS", 6f), push, shift: float.IsNaN(shift) ? null : t => t > 2f ? shift : null, observe: (t, f, frame) =>
        {
            if (step++ % every != 0 || f.LocomotionLayer is not { } l)
            {
                return;
            }

            var pelvis = f.World.GetState(f.Parts.Pelvis);
            var up = Vector3.Transform(Vector3.UnitY, pelvis.Orientation);
            var tilt = MathF.Acos(Math.Clamp(up.Y, -1f, 1f)) * 180f / MathF.PI;
            var w = f.TotalMass * 9.81f;
            var foot = frame is { } fr ? string.Join("/", fr.FootForce.Select(v => (v.Y / w).ToString("F2", CultureInfo.InvariantCulture))) : "-";
            TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"t={t:F2} h={pelvis.Position.Y - BoxingGame.RingSurfaceHeight:F3} tilt={tilt:F1} pts={l.Grounded} carried={l.PairCarried / w:F2} sat={l.SaturatedJoints} dist={l.DistributedTotal.Y / w:F2} feet={foot} cap={l.CaptureError.Length() * 100f:F1}cm state={f.State} vx={f.CenterOfMassVelocity.X:F3} pf1=({l.DistributedFootForces.Foot1 / w}) pf0=({l.DistributedFootForces.Foot0 / w}) f1v={f.World.GetState(f.GetLegChain(1).Heel).LinearVelocity.X:F2} dcop=({l.DistributedCops.Foot0.X:F3},{l.DistributedCops.Foot1.X:F3}) roll=({Roll(f, 0):F1},{Roll(f, 1):F1}) fx=({f.World.GetState(f.GetLegChain(0).Heel).Position.X:F3},{f.World.GetState(f.GetLegChain(1).Heel).Position.X:F3}) grd={(frame is { } g ? g.Ground / w : Vector3.Zero)} com=({f.CenterOfMass.X:F3},{f.CenterOfMass.Z:F3}) cop={(frame is { Cop: { } c } ? $"({c.X:F3},{c.Z:F3})" : "-")} ref={l.CaptureReference.X:F3},{l.CaptureReference.Y:F3} cmp={l.CmpCommandDiag.X:F3},{l.CmpCommandDiag.Y:F3} Mcap={l.CaptureMoment} Matt={l.AttitudeMomentDiag} F={l.Demand.Force / w} M={l.Demand.Torque} w={pelvis.AngularVelocity} q={pelvis.Orientation}"));
        });
        TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"down={outcome.DownAt:F2} end={outcome.EndHeight:F3} ground={outcome.GroundShare:F2} ghost={outcome.GhostShare:F3} gap={outcome.MaxGap * 100f:F1}cm diff={outcome.DiffMean:F3} bias={outcome.DiffBias:F3}"));
    }

    /// <summary>
    /// 部品を積んだ制御（LOWER_BODY_COMPONENTS_PLAN の F4〜F7）の下の足の駆動を、関節の道（PAIR_DRIVE=0）と対の道（1）で比べる表: 押しの最大の速さ（重心の速さ = 全質量 × 速さ、前後左右）と体重移動。
    /// PAIR_SCENES・PAIR_SPEEDS は S2_Table と同じ。PAIR_MARGINRATIO（足の圧力中心の縁の余裕）・PAIR_CAPRATE・PAIR_OFFSET（SettledOffsetShare）・PAIR_STEP（踏み出しの閾値。0 で踏み出さない）。
    /// </summary>
    [TestMethod]
    public void Stack_Table()
    {
        var pair = Env("PAIR_DRIVE", 1f) > 0.5f;
        var baseTuning = FighterTuning.SupportPairStand;
        var layer = new LocomotionTuning
        {
            Components = true,
            FootDrive = pair ? FootDriveKind.Pair : FootDriveKind.Joint,
            SilenceLegServos = !pair,
            LegSelfWeight = pair ? 1f : 0f,
            FootFlatStiffness = 0.1f,
            FootCopMarginRatio = Env("PAIR_MARGINRATIO", pair ? 0f : 0.1f),
            CaptureRate = Env("PAIR_CAPRATE", pair ? 8f : 4f),
            SettledOffsetShare = Env("PAIR_OFFSET", pair ? 0f : 0.5f),
            StepTriggerDeficit = Env("PAIR_STEP", 0f),
        };
        var tuning = pair ? baseTuning with { Locomotion = layer } : FighterTuning.LocomotionStand with { Locomotion = layer };
        var filter = Environment.GetEnvironmentVariable("PAIR_SCENES") ?? "";
        var seconds = Env("PAIR_SECONDS", 10f);
        var scenes = new List<(string Name, Vector2? Push, float? Shift)>();
        scenes.Add(("quiet", null, null));
        foreach (var share in new[] { 0.75f, 0.9f, 1f })
        {
            scenes.Add(($"shift {share * 100:F0}%", null, 1f - share));
        }

        foreach (var speed in Speeds(true))
        {
            scenes.Add(($"push front {speed}", new Vector2(speed, 0f), null));
            scenes.Add(($"push back {speed}", new Vector2(-speed, 0f), null));
            scenes.Add(($"push left {speed}", new Vector2(0f, speed), null));
            scenes.Add(($"push right {speed}", new Vector2(0f, -speed), null));
        }

        foreach (var (name, push, shift) in scenes)
        {
            if (!name.Contains(filter, StringComparison.Ordinal))
            {
                continue;
            }

            var steps = 0;
            var maxLoad = 0f;
            var outcome = LocomotionLayerHarness.RunStand(tuning, seconds, observe: (t, f, frame) =>
            {
                steps = f.LocomotionLayer?.Components?.Steps ?? steps;
                if (t > 3f && frame is not null)
                {
                    maxLoad = MathF.Max(maxLoad, MathF.Max(frame.FootForce[0].Y, frame.FootForce[1].Y) / (f.TotalMass * 9.81f));
                }
            }, shift: shift is { } s ? t => t > 2f ? s : null : null, bodyPush: push, pushByTotalMass: true);
            TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"| {(pair ? "pair" : "joint")} | {name} | {(float.IsNaN(outcome.DownAt) ? $"stands {seconds:F0} s" : $"down {outcome.DownAt:F1} s")} | steps {steps} | max load {maxLoad * 100:F0}% | h {outcome.EndHeight:F2} | external {outcome.GhostShare * 100:F1}% |"));
        }
    }

    /// <summary>
    /// 積み重ねで、全身の各体へ同じ Δv を足す押し（standbench と同じ）の限界を、環境変数で変えた設定ごとに出す（左右が弱い原因の調べ、SUPPORT_PAIR_PLAN B2 の続き）。
    /// PAIR_DRIVE（1 = 対、0 = 関節）・PAIR_DIRS（"0,1,2,3" = 前・後ろ・左・右）・PAIR_FLAT（足を平らに保つ剛さ）・PAIR_MARGINRATIO・PAIR_CAPRATE・PAIR_OFFSET・PAIR_FRICTION・PAIR_STEP・PAIR_ITER（二分探索の回数、既定 6）。
    /// </summary>
    [TestMethod]
    public void Stack_Uniform()
    {
        var pair = Env("PAIR_DRIVE", 1f) > 0.5f;
        var layer = new LocomotionTuning
        {
            Components = true,
            FootDrive = pair ? FootDriveKind.Pair : FootDriveKind.Joint,
            SilenceLegServos = !pair,
            LegSelfWeight = pair ? 1f : 0f,
            FootFlatStiffness = Env("PAIR_FLAT", 0.1f),
            FootCopMarginRatio = Env("PAIR_MARGINRATIO", pair ? 0f : 0.1f),
            CaptureRate = Env("PAIR_CAPRATE", pair ? 8f : 4f),
            SettledOffsetShare = Env("PAIR_OFFSET", pair ? 0f : 0.5f),
            StepTriggerDeficit = Env("PAIR_STEP", 0f),
            Friction = Env("PAIR_FRICTION", 0.5f),
            WrenchEpsilon = Env("PAIR_EPS", 0.2f),
        };
        var tuning = pair ? FighterTuning.SupportPairStand with { Locomotion = layer } : FighterTuning.LocomotionStand with { Locomotion = layer };
        var dirs = (Environment.GetEnvironmentVariable("PAIR_DIRS") ?? "2,3").Split(',').Select(int.Parse).ToArray();
        var iterations = (int)Env("PAIR_ITER", 6f);
        var label = Environment.GetEnvironmentVariable("PAIR_LABEL") ?? "";
        var holdConcussion = Env("PAIR_CONC", 0f);
        var names = new[] { "front", "back", "left", "right" };
        var axes = new (float F, float L)[] { (1f, 0f), (-1f, 0f), (0f, 1f), (0f, -1f) };
        foreach (var dir in dirs)
        {
            bool Survives(float dv)
            {
                using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
                var cpu = game.Cpu;
                if (Env("PAIR_ERODE", 0f) > 0f)
                {
                    var erodeChain = cpu.GetLegChain((int)Env("PAIR_FOOT", 0f));
                    ErodeFlesh(cpu, erodeChain.Thigh, Env("PAIR_ERODE", 0f));
                    ErodeFlesh(cpu, erodeChain.Shin, Env("PAIR_ERODE", 0f));
                }

                var forward = Vector3.Transform(Vector3.UnitZ, game.World.GetState(cpu.Parts.Pelvis).Orientation);
                forward.Y = 0f;
                forward = Vector3.Normalize(forward);
                var left = Vector3.Cross(Vector3.UnitY, forward);
                var velocity = ((forward * axes[dir].F) + (left * axes[dir].L)) * dv;
                for (var i = 0; i < 240 * 7; i++)
                {
                    if (i == 240 * 3)
                    {
                        foreach (var id in cpu.AllParts)
                        {
                            if (cpu.Owns(id))
                            {
                                game.World.ApplyLinearImpulse(id, velocity * game.World.GetMass(id));
                            }
                        }
                    }

                    if (holdConcussion > 0f && i >= 240 * 2)
                    {
                        cpu.Concussion = holdConcussion;
                    }

                    game.Step(default, 1f / 240f);
                    if (cpu.State != FighterState.Standing || cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight < 0.5f)
                    {
                        return false;
                    }
                }

                return true;
            }

            var lo = 0.1f;
            var hi = 0.9f;
            for (var i = 0; i < iterations; i++)
            {
                var mid = 0.5f * (lo + hi);
                if (Survives(mid))
                {
                    lo = mid;
                }
                else
                {
                    hi = mid;
                }
            }

            TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture, $"| {label} | {names[dir]} | {lo:F3} |"));
        }
    }

    /// <summary>
    /// 左押し（全身の Δv、PAIR_DV 既定 0.45）の時系列: 3 秒から 0.05 秒ごとに、重心と足の横の位置（体の左向き）・足ごとの床の力（上向き・横）・足ごとの圧力中心の横・捕捉誤差の横・体の状態。
    /// PAIR_DRIVE・PAIR_DIR（0..3）は Stack_Uniform と同じ。
    /// </summary>
    [TestMethod]
    public void Stack_LeftTimeline()
    {
        var pair = Env("PAIR_DRIVE", 1f) > 0.5f;
        var layer = new LocomotionTuning
        {
            Components = true,
            FootDrive = pair ? FootDriveKind.Pair : FootDriveKind.Joint,
            SilenceLegServos = !pair,
            LegSelfWeight = pair ? 1f : 0f,
            FootFlatStiffness = 0.1f,
            FootCopMarginRatio = pair ? 0f : 0.1f,
            CaptureRate = pair ? 8f : 4f,
            SettledOffsetShare = pair ? 0f : 0.5f,
        };
        var tuning = pair ? FighterTuning.SupportPairStand with { Locomotion = layer } : FighterTuning.LocomotionStand with { Locomotion = layer };
        var dir = (int)Env("PAIR_DIR", 2f);
        var axes = new (float F, float L)[] { (1f, 0f), (-1f, 0f), (0f, 1f), (0f, -1f) };
        var dv = Env("PAIR_DV", 0.45f);
        using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        using var ledger = new MiniRing.Diagnostics.BalanceLedger(game, g => g.Cpu);
        var cpu = game.Cpu;
        var forward = Vector3.Transform(Vector3.UnitZ, game.World.GetState(cpu.Parts.Pelvis).Orientation);
        forward.Y = 0f;
        forward = Vector3.Normalize(forward);
        var left = Vector3.Cross(Vector3.UnitY, forward);
        var velocity = ((forward * axes[dir].F) + (left * axes[dir].L)) * dv;
        var along = axes[dir].L != 0f ? left * axes[dir].L : forward * axes[dir].F; // 押す向き（以降の「横」はこの向きの成分）
        var heel00 = game.World.GetState(cpu.HeelId(0)).Position;
        var heel10 = game.World.GetState(cpu.HeelId(1)).Position;
        var com0 = Vector3.Zero;
        TestContext.WriteLine("t  | com-footmid [cm] | footForce0 up/side [W] | footForce1 up/side [W] | cop0 cop1 side-footmid [cm] | capErr [cm] | pelvisY | state");
        for (var i = 0; i < 240 * 6; i++)
        {
            var t = (i + 1) / 240f;
            if (i == 240 * 3)
            {
                foreach (var id in cpu.AllParts)
                {
                    if (cpu.Owns(id))
                    {
                        game.World.ApplyLinearImpulse(id, velocity * game.World.GetMass(id));
                    }
                }
            }

            game.Step(default, 1f / 240f);
            var frame = ledger.Record(t, 1f / 240f);
            if (i == 0 && frame is { } fz)
            {
                com0 = fz.Com;
            }

            if (i == (240 * 3) + 1 && frame is { } f0)
            {
                TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture, $"push dv {dv} along=({along.X:F2},{along.Z:F2}) comV·along={Vector3.Dot(f0.ComVelocity, along):F2} pelvisFwd=({forward.X:F2},{forward.Z:F2})"));
            }

            if (i % 12 == 0 && t >= 2.9f && frame is { } f)
            {
                var weight = f.Weight;
                float Side(Vector3 v) => Vector3.Dot(v, along);
                var footMid = 0.5f * (game.World.GetState(cpu.HeelId(0)).Position + game.World.GetState(cpu.HeelId(1)).Position);
                var cop0 = f.FootCop[0] is { } c0 ? Side(c0 - footMid) * 100f : float.NaN;
                var cop1 = f.FootCop[1] is { } c1 ? Side(c1 - footMid) * 100f : float.NaN;
                var capture = cpu.LocomotionLayer?.Components is { } comp ? comp.CaptureError : default;
                TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"{t:F2} | {Side(f.Com - com0) * 100f:F1} h0 {Side(game.World.GetState(cpu.HeelId(0)).Position - heel00) * 100f:F1} h1 {Side(game.World.GetState(cpu.HeelId(1)).Position - heel10) * 100f:F1} | {f.FootForce[0].Y / weight:F2}/{Side(f.FootForce[0]) / weight:F2} | {f.FootForce[1].Y / weight:F2}/{Side(f.FootForce[1]) / weight:F2} | {cop0:F1} {cop1:F1} | {capture.Length() * 100f:F1} | {cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:F2} | {cpu.State}"));
            }
        }
    }

    /// <summary>
    /// 片足へ寄せる（体重の置き場 PAIR_TO 既定 0 = 足 0 へ 100%、2 秒から）の時系列: 0.5 秒ごとに足ごとの荷重・足 0 と足 1 の中心を基準にした重心の横（足 0→足 1 の向き、cm）・足ごとの圧力中心（足の中心から、同じ向き、cm）・捕捉誤差。
    /// PAIR_DRIVE・PAIR_OFFSET・PAIR_CAPRATE は Stack_Uniform と同じ。
    /// </summary>
    [TestMethod]
    public void Stack_ShiftTimeline()
    {
        var pair = Env("PAIR_DRIVE", 1f) > 0.5f;
        var layer = new LocomotionTuning
        {
            Components = true,
            FootDrive = pair ? FootDriveKind.Pair : FootDriveKind.Joint,
            SilenceLegServos = !pair,
            LegSelfWeight = pair ? 1f : 0f,
            FootFlatStiffness = Env("PAIR_FLAT", 0.1f),
            FootCopMarginRatio = Env("PAIR_MARGINRATIO", pair ? 0f : 0.1f),
            CaptureRate = Env("PAIR_CAPRATE", pair ? 8f : 4f),
            SettledOffsetShare = Env("PAIR_OFFSET", pair ? 0f : 0.5f),
            WrenchEpsilon = Env("PAIR_EPS", 0.2f),
        };
        var tuning = pair ? FighterTuning.SupportPairStand with { Locomotion = layer } : FighterTuning.LocomotionStand with { Locomotion = layer };
        var to = Env("PAIR_TO", 0f);
        using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        using var ledger = new MiniRing.Diagnostics.BalanceLedger(game, g => g.Cpu);
        var cpu = game.Cpu;
        TestContext.WriteLine("t | load0 load1 [W] | com-c0 com-c1 (axis c0->c1, cm) | cop0 cop1 (from own centre, cm) | capErr [cm] | feet separation [cm]");
        for (var i = 0; i < 240 * 10; i++)
        {
            var t = (i + 1) / 240f;
            cpu.LocomotionGoal = new LocomotionGoal(t > 2f ? to : null);
            game.Step(default, 1f / 240f);
            var frame = ledger.Record(t, 1f / 240f);
            if (i % 120 == 119 && frame is { } f)
            {
                var c0 = game.World.GetState(cpu.HeelId(0)).Position + (game.World.GetState(cpu.ToeId(0)).Position - game.World.GetState(cpu.HeelId(0)).Position) * 0.5f;
                var c1 = game.World.GetState(cpu.HeelId(1)).Position + (game.World.GetState(cpu.ToeId(1)).Position - game.World.GetState(cpu.HeelId(1)).Position) * 0.5f;
                var axis = c1 - c0;
                axis.Y = 0f;
                var sep = axis.Length();
                axis = sep > 1e-4f ? axis / sep : Vector3.UnitX;
                float Along(Vector3 v) => Vector3.Dot(v, axis);
                var cop0 = f.FootCop[0] is { } p0 ? Along(p0 - c0) * 100f : float.NaN;
                var cop1 = f.FootCop[1] is { } p1 ? Along(p1 - c1) * 100f : float.NaN;
                var capture = cpu.LocomotionLayer?.Components is { } comp ? comp.CaptureError : default;
                TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"{t:F1} | {f.FootForce[0].Y / f.Weight:F2} {f.FootForce[1].Y / f.Weight:F2} | {Along(f.Com - c0) * 100f:F1} {Along(f.Com - c1) * 100f:F1} | {cop0:F1} {cop1:F1} | {capture.Length() * 100f:F1} | {sep * 100f:F1}"));
            }
        }
    }

    /// <summary>
    /// 張りの掃引: 3 秒に立たせてから、Concussion を PAIR_CONC に保つ（毎歩入れ直す = 張りを一定に）。9 秒までの骨盤の高さと状態。
    /// PAIR_DRIVE（1 = 対の道、0 = 関節の道）。PAIR_CONCS = "0,0.3,..." のカンマ区切りの値ごとに 1 行。
    /// </summary>
    [TestMethod]
    public void Stack_ToneSweep()
    {
        var pair = Env("PAIR_DRIVE", 1f) > 0.5f;
        var layer = new LocomotionTuning
        {
            Components = true,
            FootDrive = pair ? FootDriveKind.Pair : FootDriveKind.Joint,
            SilenceLegServos = !pair,
            LegSelfWeight = pair ? 1f : 0f,
            FootFlatStiffness = 0.1f,
            FootCopMarginRatio = pair ? 0f : 0.1f,
            CaptureRate = pair ? 8f : 4f,
            SettledOffsetShare = pair ? 0f : 0.5f,
        };
        var tuning = pair ? FighterTuning.SupportPairStand with { Locomotion = layer } : FighterTuning.LocomotionStand with { Locomotion = layer };
        var values = (Environment.GetEnvironmentVariable("PAIR_CONCS") ?? "0,0.2,0.4,0.5,0.6,0.7,0.8").Split(',').Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        foreach (var c in values)
        {
            using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => new StandGuard(Environment.GetEnvironmentVariable("PAIR_CROUCH") == "1" ? GuardPosture.Crouched : null), _ => new StandGuard()));
            var cpu = game.Cpu;
            var minHeight = 9f;
            var downAt = float.NaN;
            var tone = 1f;
            for (var i = 0; i < 240 * 9; i++)
            {
                if (i >= 240 * 3)
                {
                    cpu.Concussion = c;
                }

                game.Step(default, 1f / 240f);
                if (Environment.GetEnvironmentVariable("PAIR_TRACE") == "1" && i % 12 == 0 && i >= 240 * 3 && i < 240 * 5)
                {
                    var lim = cpu.GetLegTorqueLimits(0);
                    var d = DriveOf(cpu);
                    var d0 = d?.Last[0];
                    var d1 = d?.Last[1];
                    TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  t {(i + 1) / 240f:F2} h {cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:F3} tone {cpu.Tone:F2} scale {cpu.ControlScale:F3} kneeLimit {lim.Knee:F1} hipLimit {lim.Hip:F1} {cpu.State} | foot0 cmdY {d0?.CommandedY:F0} appliedY {d0?.AppliedY:F0} sat {d0?.SaturatedRows} usage {d0?.WorstUsage:F2} kneeTau {d0?.KneeTorque:F1}/{d0?.KneeLimit:F1} | foot1 cmdY {d1?.CommandedY:F0} appliedY {d1?.AppliedY:F0} sat {d1?.SaturatedRows} usage {d1?.WorstUsage:F2}"));
                }

                if (i >= 240 * 3)
                {
                    minHeight = MathF.Min(minHeight, cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight);
                    tone = cpu.Tone;
                }

                if (float.IsNaN(downAt) && cpu.State != FighterState.Standing)
                {
                    downAt = (i + 1) / 240f;
                }
            }

            TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"| {(pair ? "pair" : "joint")} | conc {c:F2} | tone {tone:F2} | h end {cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:F2} min {minHeight:F2} | state {cpu.State} | not-standing at {downAt:F1} |"));
        }
    }

    /// <summary>
    /// 張りをゆっくり下げる掃引（B7 の続き）: 3 秒から PAIR_RAMPSECONDS（既定 24）秒かけて、脳しんとうを PAIR_C0（既定 0.6）から PAIR_C1（既定 0.95）へ直線で上げる（張りは連続に下がる）。
    /// 0.5 秒ごとに、張り・骨盤の高さ・膝の曲がり（前の脚、度）・上限の使い切り・指令と配った縦の力・状態を出す。PAIR_DRIVE: 1 = 対の道（既定）、0 = 関節の道。
    /// </summary>
    [TestMethod]
    public void Stack_ToneRamp()
    {
        var pair = Env("PAIR_DRIVE", 1f) > 0.5f;
        var tuning = pair ? FighterTuning.SupportPairFight with { Locomotion = FighterTuning.SupportPairFight.Locomotion! with { StepTriggerDeficit = 0f } } : FighterTuning.LocomotionStand with { Locomotion = new LocomotionTuning { Components = true, FootCopMarginRatio = 0.1f } };
        var ramp = Env("PAIR_RAMPSECONDS", 24f);
        var c0 = Env("PAIR_C0", 0.6f);
        var c1 = Env("PAIR_C1", 0.95f);
        using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        var cpu = game.Cpu;
        for (var i = 0; i < 240 * (3 + (int)ramp + 4); i++)
        {
            var t = (i + 1) / 240f;
            cpu.Concussion = t < 3f ? 0f : c0 + ((c1 - c0) * Math.Clamp((t - 3f) / ramp, 0f, 1f));
            game.Step(default, 1f / 240f);
            if (i % Math.Max(1, (int)Env("PAIR_EVERY", 120f)) == 0 && t >= 3f)
            {
                var chain = cpu.GetLegChain(0);
                var thigh = cpu.World.GetState(chain.Thigh);
                var shin = cpu.World.GetState(chain.Shin);
                var up = Vector3.Normalize(Vector3.Transform(-Vector3.UnitY, thigh.Orientation));
                var low = Vector3.Normalize(Vector3.Transform(-Vector3.UnitY, shin.Orientation));
                var knee = MathF.Acos(Math.Clamp(Vector3.Dot(up, low), -1f, 1f)) * 180f / MathF.PI;
                var d = DriveOf(cpu)?.Last[0];
                TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"  t {t:F1} conc {cpu.Concussion:F2} tone {cpu.Tone:F2} h {cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:F2} knee {knee:F0} deg | usage {d?.WorstUsage:F2} sat {d?.SaturatedRows} cmdY {d?.CommandedY:F0} appliedY {d?.AppliedY:F0} | bearing {cpu.NonFootBearing:F2} {cpu.State} {cpu.LastFallCause}"));
            }
        }
    }

    /// <summary>
    /// 足の裏以外が体重を持ったら倒れる規則（<c>DownBearingShare</c>）の見え方（B7 のダウン）: 場面ごとに、立っている間の <see cref="Fighter.NonFootBearing"/> の最大、倒れた時刻と原因、倒れた時の値を出す。
    /// 場面: quiet = 静かに立つ、pushF/pushB/pushL = 全身 Δv の押し（PAIR_PUSH [m/s]、前・後ろ・左）、blow = あごの撃力（運動量つき、PAIR_RATIO 倍）、tone = 張りを 3 秒で 0.5 → 0。
    /// </summary>
    [TestMethod]
    public void Down_Bearing()
    {
        var scenes = (Environment.GetEnvironmentVariable("PAIR_SCENES") ?? "quiet,pushF,pushB,pushL,blow,tone").Split(',');
        var push = Env("PAIR_PUSH", 0.6f);
        var ratio = Env("PAIR_RATIO", 0.5f);
        foreach (var scene in scenes)
        {
            var corners = new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()) with { Ring = RingLayout.BalanceStage with { StartGap = 1.1f } };
            using var game = new BoxingGame(FighterTuning.SupportPairFight, 1, corners);
            var cpu = game.Cpu;
            var forward = Vector3.Transform(Vector3.UnitZ, game.World.GetState(cpu.Parts.Pelvis).Orientation);
            forward.Y = 0f;
            forward = Vector3.Normalize(forward);
            var left = Vector3.Cross(Vector3.UnitY, forward);
            var maxStanding = 0f;
            var downAt = float.NaN;
            var atDown = 0f;
            var parts = "";
            for (var i = 0; i < 240 * 10; i++)
            {
                var t = (i + 1) / 240f;
                if (i == 240 * 3)
                {
                    var v = scene switch { "pushF" => forward * push, "pushB" => -forward * push, "pushL" => left * push, _ => Vector3.Zero };
                    if (v != Vector3.Zero)
                    {
                        foreach (var id in cpu.AllParts)
                        {
                            if (cpu.Owns(id))
                            {
                                game.World.ApplyLinearImpulse(id, v * game.World.GetMass(id));
                            }
                        }
                    }

                    if (scene == "blow")
                    {
                        MiniRing.Arena.StandDemo.HeadStrike(game, ratio, FighterTuning.SupportPairFight.ConcussionSpin, momentum: true);
                    }
                }

                if (scene == "tone" && t >= 3f)
                {
                    cpu.Concussion = 0.7f + (0.3f * Math.Clamp((t - 3f) / 3f, 0f, 1f));
                }

                game.Step(default, 1f / 240f);
                if (cpu.State == FighterState.Standing)
                {
                    maxStanding = MathF.Max(maxStanding, cpu.NonFootBearing);
                }
                else if (float.IsNaN(downAt))
                {
                    downAt = t;
                    atDown = cpu.NonFootBearing;
                    var byPart = new SortedDictionary<string, float>();
                    foreach (var c in game.World.ContactForcesOn(cpu.AllParts.Where(cpu.Owns).ToList()))
                    {
                        if (c.StaticB && c.Normal.Y >= 0.5f)
                        {
                            var name = cpu.KindOf(c.A).ToString();
                            byPart[name] = byPart.GetValueOrDefault(name) + (MathF.Max(0f, Vector3.Dot(c.Impulse, c.Normal)) * 240f / (cpu.TotalMass * 9.81f));
                        }
                    }

                    parts = string.Join(" ", byPart.Select(kv => string.Create(CultureInfo.InvariantCulture, $"{kv.Key}:{kv.Value:F2}")));
                }
            }

            TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"| {scene} | max bearing while standing {maxStanding:F3} | down at {downAt:F2} s | bearing at down {atDown:F2} | cause {cpu.LastFallCause} | end state {cpu.State} h {cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:F2} | at down by part (share of weight): {parts} |"));
        }
    }

    /// <summary>対の道の足の駆動（診断の読み出し用。層の中の足の駆動を反射で取る。対の道でなければ null）。</summary>
    internal static PairFootDrive? DriveOf(Fighter fighter)
    {
        var components = fighter.LocomotionLayer?.Components;
        return components?.GetType().GetField("_drive", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(components) as PairFootDrive;
    }

    /// <summary>脚の部位の肉（筋肉の組織）を、決まった並びで割合 <paramref name="fraction"/> だけ削る（残りが一様に近い）。</summary>
    internal static void ErodeFlesh(Fighter fighter, int body, float fraction)
    {
        var grid = fighter.Voxels!.PartOf(body)!.Body.Grid;
        var removed = new List<Aigis.Foundation.Voxels.RemovedVoxel>();
        for (var i = 0; i < grid.CellCount; i++)
        {
            var material = grid.MaterialAt(i);
            if (material == 0 || grid.Palette[material].Tissue != Aigis.Foundation.Voxels.VoxelTissue.Flesh)
            {
                continue;
            }

            var hash = (uint)(i * 2654435761u) / (float)uint.MaxValue;
            if (hash < fraction)
            {
                grid.Break(i, removed);
            }
        }
    }

    /// <summary>
    /// 片脚の肉を削り（PAIR_ERODES = "0,0.2,..."、足 PAIR_FOOT 既定 0 の腿とすね）、3 秒に体重をその足へ 100% 寄せて 10 秒（PAIR_SHIFTSECONDS）。
    /// 立っていた秒、その脚の股・膝の上限、脚の状態（残った筋の強さ）を 1 行ずつ。
    /// </summary>
    [TestMethod]
    public void Stack_Erode()
    {
        var pair = Env("PAIR_DRIVE", 1f) > 0.5f;
        var foot = (int)Env("PAIR_FOOT", 0f);
        var layer = new LocomotionTuning
        {
            Components = true,
            FootDrive = pair ? FootDriveKind.Pair : FootDriveKind.Joint,
            SilenceLegServos = !pair,
            LegSelfWeight = pair ? 1f : 0f,
            FootFlatStiffness = 0.1f,
            FootCopMarginRatio = pair ? 0f : 0.1f,
            CaptureRate = pair ? 8f : 4f,
            SettledOffsetShare = pair ? 0f : 0.5f,
        };
        var tuning = pair ? FighterTuning.SupportPairStand with { Locomotion = layer } : FighterTuning.LocomotionStand with { Locomotion = layer };
        var values = (Environment.GetEnvironmentVariable("PAIR_ERODES") ?? "0,0.2,0.4,0.6,0.8").Split(',').Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        var seconds = Env("PAIR_SHIFTSECONDS", 10f);
        foreach (var p in values)
        {
            using var game = new BoxingGame(tuning, 1, new BoxingCorners("stand", _ => new StandGuard(Environment.GetEnvironmentVariable("PAIR_CROUCH") == "1" ? GuardPosture.Crouched : null), _ => new StandGuard()));
            var cpu = game.Cpu;
            var chain = cpu.GetLegChain(foot);
            ErodeFlesh(cpu, chain.Thigh, p);
            ErodeFlesh(cpu, chain.Shin, p);
            var condition = cpu.LegCondition(chain.Thigh == cpu.Parts.LeftThigh);
            var downAt = float.NaN;
            var minHeight = 9f;
            for (var i = 0; i < (int)(240 * (3 + seconds)); i++)
            {
                var t = (i + 1) / 240f;
                cpu.LocomotionGoal = new LocomotionGoal(t > 3f ? (foot == 0 ? 0f : 1f) : null);
                game.Step(default, 1f / 240f);
                minHeight = MathF.Min(minHeight, cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight);
                if (float.IsNaN(downAt) && (cpu.State != FighterState.Standing || cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight < 0.5f))
                {
                    downAt = t;
                }
            }

            var lim = cpu.GetLegTorqueLimits(foot);
            TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"| {(pair ? "pair" : "joint")} | erode {p:F2} | leg condition {condition:F2} strength {cpu.LegStrength(chain.Thigh == cpu.Parts.LeftThigh):F2} | knee limit {lim.Knee:F1} hip {lim.Hip:F1} | down at {downAt:F1} | min h {minHeight:F2} | end h {cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:F2} |"));
        }
    }

    /// <summary>
    /// あごへの撃力の強さの掃引（B7）: 構えて立つ 2 人（足を動かさない）の青へ、3 秒に頭のねじられる速さが意識を全部飛ばす速さの PAIR_RATIOS 倍の撃力（<c>StandDemo.HeadStrike</c> と同じ）を 1 回。
    /// 撃力の大きさと、意識・張り・倒れるまでの時間・骨盤の高さの最低が連続につながるか（段差が無いか）を見る。PAIR_DRIVE: 1 = 対の道（既定）、0 = 関節の道。PAIR_TORQUEMASS: 頭の力積だけ（意識は変えない）を 0 にして力学だけの影響を見る。
    /// </summary>
    [TestMethod]
    public void Blow_Sweep()
    {
        var ratios = (Environment.GetEnvironmentVariable("PAIR_RATIOS") ?? "0.2,0.4,0.6,0.8,1.0").Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        var tuning = Env("PAIR_DRIVE", 1f) == 1f ? FighterTuning.SupportPairFight : FighterTuning.LocomotionStand with { Locomotion = new LocomotionTuning { Components = true, FootCopMarginRatio = 0.1f, StepTriggerDeficit = 0.025f } };
        foreach (var ratio in ratios)
        {
            var corners = new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()) with { Ring = RingLayout.BalanceStage with { StartGap = 1.1f } };
            using var game = new BoxingGame(tuning, 1, corners);
            var downAt = float.NaN;
            var minTone = 1f;
            var minCons = 1f;
            var minHeight = 9f;
            var impulse = 0f;
            for (var i = 0; i < 240 * 12; i++)
            {
                var t = (i + 1) / 240f;
                if (i == 240 * 3)
                {
                    impulse = MiniRing.Arena.StandDemo.HeadStrike(game, ratio, tuning.ConcussionSpin, Environment.GetEnvironmentVariable("PAIR_TWISTONLY") != "1");
                }

                game.Step(default, 1f / 240f);
                var cpu = game.Cpu;
                minTone = MathF.Min(minTone, cpu.Tone);
                minCons = MathF.Min(minCons, cpu.Consciousness);
                var h = cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight;
                minHeight = MathF.Min(minHeight, h);
                if (float.IsNaN(downAt) && (cpu.State != FighterState.Standing || h < 0.5f))
                {
                    downAt = t;
                }
            }

            TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"| ratio {ratio:F2} | head impulse {impulse:F1} N·s | concussion {ratio * ratio:F2} | min cons {minCons:F2} tone {minTone:F2} | min pelvis h {minHeight:F2} | down at {downAt:F1} s |"));
        }
    }

    /// <summary>
    /// 打ち合いの調べ（B7 の下準備）: 標準のボット同士（swarmer 対 champion）を、足の運びなし・近い間合い（PAIR_GAP 既定 1.1 m）で PAIR_BOUTSECONDS（既定 60）秒、PAIR_SEEDS（既定 "4"）の種ごとに回し、
    /// 倒れた（立っている → 立っていない、または骨盤が 0.5 m 未満）瞬間の意識と張りを出す（意識が高いまま倒れたら、打撃で意識が飛んだのでなく釣り合いを失った倒れ）。
    /// PAIR_DRIVE: 1 = 対の道、0 = 関節の道の積み重ね、2 = 標準の試合の体（HybridPunch、層なし）。PAIR_STEP: 踏み出しの引き金（0 = 切る、既定 0.025）。
    /// </summary>
    [TestMethod]
    public void Bout_Pair()
    {
        var mode = (int)Env("PAIR_DRIVE", 1f);
        var pair = mode == 1;
        var layer = new LocomotionTuning
        {
            Components = true,
            FootDrive = pair ? FootDriveKind.Pair : FootDriveKind.Joint,
            SilenceLegServos = !pair,
            LegSelfWeight = pair ? 1f : 0f,
            FootFlatStiffness = 0.1f,
            FootCopMarginRatio = pair ? 0f : 0.1f,
            CaptureRate = pair ? 8f : 4f,
            SettledOffsetShare = pair ? 0f : 0.5f,
            StepTriggerDeficit = Env("PAIR_STEP", 0.025f),
            HeightForceLimit = Env("PAIR_HFL", 1.05f),
            HeightReferenceSeconds = Env("PAIR_HREF", 0f),
        };
        var tuning = mode == 2 ? FighterTuning.HybridPunch : pair ? FighterTuning.SupportPairStand with { Locomotion = layer } : FighterTuning.LocomotionStand with { Locomotion = layer };
        var tq = Env("PAIR_TORQUE", 1f);
        tuning = tuning with { HipMaxTorque = tuning.HipMaxTorque * tq, KneeMaxTorque = tuning.KneeMaxTorque * tq, AnkleMaxTorque = tuning.AnkleMaxTorque * tq };
        var seconds = (int)Env("PAIR_BOUTSECONDS", 60f);
        var seeds = (Environment.GetEnvironmentVariable("PAIR_SEEDS") ?? "4").Split(',').Select(int.Parse).ToArray();
        var name = mode == 2 ? "standard" : pair ? "pair" : "joint";
        foreach (var seed in seeds)
        {
            var stay = Environment.GetEnvironmentVariable("PAIR_STAY") == "1"; // 足を動かさない打ち合い（歩く指令を 0 にする）
            IFighterControl Make(string bot, int s) => stay ? new StationaryControl(MiniRing.Bots.BotCatalog.Create(bot, s)) : MiniRing.Bots.BotCatalog.Create(bot, s);
            var corners = new BoxingCorners("bout", s => Make(Environment.GetEnvironmentVariable("PAIR_RED") ?? "swarmer", s), s => Make(Environment.GetEnvironmentVariable("PAIR_BLUE") ?? "champion", s), VoxelGloves: true)
                with { Ring = RingLayout.BalanceStage with { StartGap = Env("PAIR_GAP", 1.1f) } };
            using var game = new BoxingGame(tuning, seed, corners);
            using var ledgerRed = new MiniRing.Diagnostics.BalanceLedger(game, g => g.Player);
            using var ledgerBlue = new MiniRing.Diagnostics.BalanceLedger(game, g => g.Cpu);
            double ghost = 0;
            var n = 0;
            var wasDown = new bool[2];
            var falls = new List<string>();
            var colours = new[] { "red", "blue" };
            var recentCons = new float[2] { 1f, 1f };
            var lastHit = new string?[2];
            var lastHitAt = new float[2] { -9f, -9f };
            var hitCount = new int[2];
            var minCons = new float[2] { 1f, 1f };
            var maxTwist = new float[2];
            var maxTwistHit = new string[2] { "-", "-" };
            var minTone = new float[2] { 1f, 1f };
            var traceEnv = Environment.GetEnvironmentVariable("PAIR_TRACE"); // "who:from:to"
            (int who, float from, float to)? trace = traceEnv is null ? null : (int.Parse(traceEnv.Split(':')[0], CultureInfo.InvariantCulture), float.Parse(traceEnv.Split(':')[1], CultureInfo.InvariantCulture), float.Parse(traceEnv.Split(':')[2], CultureInfo.InvariantCulture));
            for (var i = 0; i < 240 * seconds; i++)
            {
                var t = (i + 1) / 240f;
                game.Step(default, 1f / 240f);
                foreach (var h in game.RecentHits)
                {
                    var v = ReferenceEquals(h.Victim, game.Player) ? 0 : 1;
                    hitCount[v]++;
                    lastHitAt[v] = t;
                    lastHit[v] = string.Create(CultureInfo.InvariantCulture, $"{h.Zone} {h.Energy:F1} J v {h.Speed:F1}");
                }
                foreach (var (ledger, k) in new[] { (ledgerRed, 0), (ledgerBlue, 1) })
                {
                    if (ledger.Record(t, 1f / 240f) is { } fr)
                    {
                        ghost += (Math.Abs(fr.GhostForce.Y) + new Vector2(fr.GhostForce.X, fr.GhostForce.Z).Length()) / fr.Weight;
                        n++;
                    }
                }

                var fighters = new[] { game.Player, game.Cpu };
                if (trace is { } tr && t >= tr.from && t <= tr.to && i % 12 == 0)
                {
                    var f = fighters[tr.who];
                    var v = f.CenterOfMassVelocity;
                    var mv = f.LastCommand.ClampedMove;
                    TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
                        $"  t {t:F2} {colours[tr.who]} {f.State} pelvisY {f.PelvisPosition.Y - BoxingGame.RingSurfaceHeight:F2} comV ({v.X:F2},{v.Z:F2}) |{new Vector2(v.X, v.Z).Length():F2}| move ({mv.X:F2},{mv.Z:F2}) tone {f.Tone:F2} stamina {f.Stamina:F2} head ({f.LastCommand.HeadOffset.X:F2},{f.LastCommand.HeadOffset.Y:F2},{f.LastCommand.HeadOffset.Z:F2}) ctrlScale {f.ControlScale:F2} kneeLim {f.GetLegTorqueLimits(0).Knee:F0}/{f.GetLegTorqueLimits(1).Knee:F0} lastHit {(lastHit[tr.who] is null ? "none" : $"{t - lastHitAt[tr.who]:F2}s ago {lastHit[tr.who]}")}"));
                }

                // // ラウンドが変わるとワールドごと作り直す（選手も新しい）
                for (var k = 0; k < 2; k++)
                {
                    var f = fighters[k];
                    if (f.LastHeadTwist > maxTwist[k])
                    {
                        maxTwist[k] = f.LastHeadTwist;
                        maxTwistHit[k] = string.Create(CultureInfo.InvariantCulture, $"@{t:F1}s {(lastHit[k] is null ? "none" : $"{t - lastHitAt[k]:F2}s after {lastHit[k]}")}");
                    }

                    minCons[k] = MathF.Min(minCons[k], f.Consciousness);
                    minTone[k] = MathF.Min(minTone[k], f.Tone);
                    var down = f.State != FighterState.Standing || f.PelvisPosition.Y - BoxingGame.RingSurfaceHeight < 0.5f;
                    recentCons[k] = (0.99f * recentCons[k]) + (0.01f * f.Consciousness); // 約 0.4 秒の平均（倒れた瞬間は意識がもう落ちていることがある）
                    if (down && !wasDown[k])
                    {
                        falls.Add(string.Create(CultureInfo.InvariantCulture, $"{colours[k]}@{t:F1}s cons {f.Consciousness:F2} tone {f.Tone:F2} {(f.Consciousness >= 0.9f ? "BALANCE-LOSS" : "knocked-out")} lastHit {(lastHit[k] is null ? "none" : $"{t - lastHitAt[k]:F2}s ago {lastHit[k]}")}"));
                    }

                    wasDown[k] = down;
                }
            }

            TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"| {name} | seed {seed} | external force {ghost / Math.Max(1, n):F4} W | hits red {hitCount[0]} blue {hitCount[1]} | min cons/tone red {minCons[0]:F2}/{minTone[0]:F2} blue {minCons[1]:F2}/{minTone[1]:F2} | max head twist red {maxTwist[0]:F1} blue {maxTwist[1]:F1} rad/s (knockout {tuning.ConcussionSpin:F0}) [{maxTwistHit[0]} / {maxTwistHit[1]}] | falls {falls.Count}: {string.Join("; ", falls)} |"));
        }
    }

    private sealed class SideStepProbe(float amount, float angle) : IFighterControl
    {
        private readonly StandGuard _guard = new();

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            var c = _guard.Read(sense, dt);
            var left = Vector3.Cross(Vector3.UnitY, c.FaceDirection);
            var dir = (left * MathF.Cos(angle)) + (c.FaceDirection * MathF.Sin(angle));
            return c with { MoveWorld = dir * amount };
        }
    }

    /// <summary>移動の指令の量（0.1〜1）を横・前・後ろへ一定に出し続けたときの、倒れるまでの時間と平均の速さ（B7 の準備: 指令→速さの目標の写しの安定域）。PAIR_SECONDS（既定 12）。</summary>
    [TestMethod]
    public void CommandSpeedSweep()
    {
        var seconds = (int)Env("PAIR_SECONDS", 12f);
        foreach (var (label, angle) in new[] { ("left", 0f), ("forward", MathF.PI / 2f), ("back", -MathF.PI / 2f) })
        {
            foreach (var amount in new[] { 0.1f, 0.2f, 0.3f, 0.4f, 0.5f, 0.6f, 0.8f, 1f })
            {
                var results = new List<string>();
                foreach (var gap in new[] { 1.3f, 3.0f })
                {
                    var corners = new BoxingCorners("side", _ => new SideStepProbe(amount, angle), _ => new StandGuard()) with { Ring = RingLayout.BalanceStage with { StartGap = gap } };
                    using var game = new BoxingGame(FighterTuning.SupportPairFight, 1, corners);
                    var downAt = float.NaN;
                    var start = Vector3.Zero;
                    for (var i = 0; i < 240 * seconds && float.IsNaN(downAt); i++)
                    {
                        game.Step(default, 1f / 240f);
                        if (i == 240 * 2)
                        {
                            start = game.Cpu.CenterOfMass;
                        }

                        if (game.Cpu.State != FighterState.Standing || game.Cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight < 0.5f)
                        {
                            downAt = (i + 1) / 240f;
                        }
                    }

                    var moved = game.Cpu.CenterOfMass - start;
                    moved.Y = 0f;
                    results.Add(string.Create(CultureInfo.InvariantCulture, $"gap {gap:0.0}: {(float.IsNaN(downAt) ? "stood" : $"DOWN {downAt:0.0}s")} speed {moved.Length() / Math.Max(0.1f, (float.IsNaN(downAt) ? seconds : downAt) - 2f):0.000}"));
                }

                TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture, $"| {label} | amount {amount:0.0} ({amount * 0.3f:0.00} m/s) | {string.Join(" | ", results)} |"));
            }
        }
    }

    /// <summary>歩いて止まる指令（forward 秒だけ前へ、その後 0）。</summary>
    private sealed class WalkStopProbe(float amount, float walkSeconds) : IFighterControl
    {
        private readonly StandGuard _guard = new();
        private float _t;

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            _t += dt;
            var c = _guard.Read(sense, dt);
            return c with { MoveWorld = _t < walkSeconds ? c.FaceDirection * amount : Vector3.Zero };
        }
    }

    /// <summary>
    /// 遊脚の反作用で胴が前後に振れるのを、指令の無い手（構えのまま）で測る（B5b の前向きの項・胴の姿勢の係数の物差し）。
    /// 前へ 3 秒歩いて止まる（指令 0.5 = 0.15 m/s）を 10 秒、骨盤・胸の傾き（度）の、歩き始めから 1 秒後以降の振れ（最大 − 最小）と、踏み出しの数・倒れた時刻を出す。
    /// 変える値: PAIR_TS = 名前=値,名前=値（LocomotionTuning の数値）。
    /// </summary>
    [TestMethod]
    public void TrunkSwingProbe()
    {
        var variants = new List<(string Label, FighterTuning Tuning)>();
        var baseLoc = FighterTuning.SupportPairFight.Locomotion!;
        foreach (var spec in (Environment.GetEnvironmentVariable("PAIR_TS") ?? "base").Split(';'))
        {
            var loc = baseLoc with { };
            var body = FighterTuning.SupportPairFight with { Locomotion = loc };
            if (spec != "base")
            {
                foreach (var pair in spec.Split(','))
                {
                    var kv = pair.Split('=');
                    var fighter = kv[0].StartsWith("F.", StringComparison.Ordinal);
                    var name = fighter ? kv[0][2..] : kv[0];
                    var target = fighter ? (object)body : loc;
                    var prop = target.GetType().GetProperty(name) ?? throw new ArgumentException(kv[0]);
                    prop.SetValue(target, Convert.ChangeType(kv[1], prop.PropertyType, CultureInfo.InvariantCulture));
                }
            }

            variants.Add((spec, body));
        }

        foreach (var (label, body) in variants)
        {
            var results = new List<string>();
            foreach (var (name, amount, walk) in new[] { ("fwd0.5/8s", 0.5f, 8f), ("fwd0.33/3s", 0.33f, 3f), ("still", 0f, 0f) })
            {
                var corners = new BoxingCorners("ws", _ => new WalkStopProbe(amount, walk), _ => new StandGuard()) with { Ring = RingLayout.BalanceStage with { StartGap = 3f } };
                using var game = new BoxingGame(body, 1, corners);
                float chestMin = 999f, chestMax = -999f, pelvMin = 999f, pelvMax = -999f;
                var steps = 0;
                var last = StepPhase.Stand;
                var downAt = float.NaN;
                for (var i = 0; i < 240 * 10 && float.IsNaN(downAt); i++)
                {
                    game.Step(default, 1f / 240f);
                    var f = game.Cpu;
                    var phase = f.LocomotionLayer?.Components?.StepPhase ?? StepPhase.Stand;
                    if (phase == StepPhase.Swing && last != StepPhase.Swing)
                    {
                        steps++;
                    }

                    last = phase;
                    if (i > 240)
                    {
                        float Tilt(int id) => MathF.Acos(Math.Clamp(Vector3.Transform(Vector3.UnitY, f.World.GetState(id).Orientation).Y, -1f, 1f)) * 180f / MathF.PI;
                        var c = Tilt(f.Parts.Chest);
                        var pv = Tilt(f.Parts.Pelvis);
                        chestMin = MathF.Min(chestMin, c);
                        chestMax = MathF.Max(chestMax, c);
                        pelvMin = MathF.Min(pelvMin, pv);
                        pelvMax = MathF.Max(pelvMax, pv);
                    }

                    if (f.State != FighterState.Standing || f.PelvisPosition.Y - BoxingGame.RingSurfaceHeight < 0.5f)
                    {
                        downAt = (i + 1) / 240f;
                    }
                }

                results.Add(string.Create(CultureInfo.InvariantCulture, $"{name}: steps {steps} chest {chestMax - chestMin:0.0}° pelvis {pelvMax - pelvMin:0.0}° {(float.IsNaN(downAt) ? "stood" : $"DOWN {downAt:0.0}s")}"));
            }

            TestContext.WriteLine($"| {label} | {string.Join(" | ", results)} |");
        }
    }
}
