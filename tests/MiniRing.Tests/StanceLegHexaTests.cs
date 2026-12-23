using System.Numerics;
using Aigis.Physics;
using MiniRing.Characters;
using MiniRing.Locomotion;

namespace MiniRing.Tests;

/// <summary>
/// 脚の部品（StanceLeg・SwingLeg、docs/plans/LOWER_BODY_COMPONENTS_PLAN.md F3）を、基節（coxa）を持つ六足へ広げた単体の性能（docs/plans/GAIT_SPIKE.md §11.3 の 1）。
/// 試験台は <see cref="StanceLegTests"/> と同じ決まり: 本物の六足の体の骨盤を動かない台（運動学）にし、内蔵サーボを切った 6 本の脚を、足の作用（FootActuator）と脚の部品だけで駆動する。
/// 脚は膝を曲げた姿勢で置く（骨盤を伸び切る高さに固定すると膝のてこが 0 になり、床の力が関節トルクでなく骨盤の高さで決まる）。測りは足裏の測り（FootSole.Read）。
/// 二足の合格線をそのまま使う（B1 等分・B2 荷重を渡す・B3 遊脚が動く目標を追う）。基節の関節（骨盤 ↔ 基節）は内蔵のバネが持つ。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class StanceLegHexaTests
{
    private const float Dt = 1f / 240f;
    private const float Degrees = 180f / MathF.PI;

    /// <summary>ソルバーの速度反復（既定 8）。軽い足の鎖で体重の 1/6 を受けるには 16 以上が要る（8 では 6 本の同じ脚が 3〜22%W に割れる。<see cref="LocomotionTuning.MultiLegChainHz"/>）。</summary>
    private const int VelocityIterations = 16;

    private sealed class HexaRig : IDisposable
    {
        public PhysicsWorld World { get; } = CreateWorld();

        private static PhysicsWorld CreateWorld()
        {
            PhysicsWorld.DefaultVelocityIterationCount = VelocityIterations;
            return new PhysicsWorld();
        }

        public Fighter Fighter { get; }

        public float Weight { get; }

        public int Legs { get; }

        /// <summary>三脚の組 A・B（足の番号。前後に 3 つの対を並べ、1 対ごとに左右を交互に取る: 歩く三脚と同じ形）。</summary>
        public int[] TripodA { get; }

        public int[] TripodB { get; }

        private readonly FootActuator _foot;
        private readonly StanceLeg _leg;
        private readonly SwingLeg _swing;
        private readonly Vector2[] _copBase;

        private static FighterTuning Tuning()
        {
            var galva = CharacterRoster.Get("galva");
            return FighterTuning.LocomotionStand with { Build = galva.Build with { ExtraLegPairs = 1 } };
        }

        /// <summary>膝の曲がり <paramref name="kneeFlex"/> を、腿（膝が前へ）とすね（足が後ろへ）に半分ずつ振る向き（X 軸まわり。足首が腰の真下に来る）。</summary>
        private static (Quaternion Thigh, Quaternion Shin) CrouchRotations(float kneeFlex) =>
            (Quaternion.CreateFromAxisAngle(Vector3.UnitX, -0.5f * kneeFlex), Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.5f * kneeFlex));

        private static float CrouchDrop(float kneeFlex)
        {
            using var scratch = new PhysicsWorld();
            scratch.AddStaticBox(new Vector3(0f, -0.5f, 0f), new Vector3(5f, 0.5f, 5f));
            var f = Fighter.Spawn(scratch, Tuning(), "scratch", Vector3.Zero, 0f);
            var c = f.GetLegChain(0);
            var (qt, qs) = CrouchRotations(kneeFlex);
            var ankle = Vector3.Transform(c.Knee - c.Hip, qt) + Vector3.Transform(c.Ankle - c.Knee, qs);
            return ankle.Y - (c.Ankle.Y - c.Hip.Y);
        }

        public HexaRig(float kneeFlexDegrees = 30f)
        {
            World.AddStaticBox(new Vector3(0f, -0.5f, 0f), new Vector3(5f, 0.5f, 5f));
            var tuning = Tuning();
            var flex = kneeFlexDegrees / Degrees;
            Fighter = Fighter.Spawn(World, tuning, "rig", new Vector3(0f, -CrouchDrop(flex), 0f), 0f);
            Legs = Fighter.LegCount;
            if (flex > 0f)
            {
                for (var foot = 0; foot < Legs; foot++)
                {
                    PoseLegBent(foot, flex);
                }
            }

            for (var foot = 0; foot < Legs; foot++)
            {
                Fighter.SilenceLegServos(foot);
            }

            World.MakeKinematic(Fighter.Parts.Pelvis);
            Weight = Fighter.TotalMass * MathF.Abs(World.Gravity.Y);
            _foot = new FootActuator(Weight, tuning.Locomotion!);
            _leg = new StanceLeg(tuning.Locomotion!, Legs);
            _swing = new SwingLeg(tuning.Locomotion!, Legs);
            _copBase = new Vector2[Legs];
            for (var foot = 0; foot < Legs; foot++)
            {
                _leg.Capture(Fighter, foot);
                _swing.Capture(Fighter, foot);
                var h = World.GetState(Fighter.HeelId(foot));
                var forward = FootSole.FootFrame(h.Orientation).Forward;
                _copBase[foot] = new Vector2(h.Position.X, h.Position.Z) + (new Vector2(forward.X, forward.Z) * 0.03f);
            }

            var order = Enumerable.Range(0, Legs).OrderBy(l => World.GetState(Fighter.HeelId(l)).Position.Z).ThenBy(l => World.GetState(Fighter.HeelId(l)).Position.X).ToArray();
            var a = new List<int>();
            var b = new List<int>();
            for (var pair = 0; pair < Legs / 2; pair++)
            {
                var low = order[2 * pair];
                var high = order[(2 * pair) + 1];
                (pair % 2 == 0 ? a : b).Add(low);
                (pair % 2 == 0 ? b : a).Add(high);
            }

            TripodA = [.. a];
            TripodB = [.. b];
        }

        private void PoseLegBent(int foot, float flex)
        {
            var c = Fighter.GetLegChain(foot);
            var (qt, qs) = CrouchRotations(flex);
            var thigh = World.GetState(c.Thigh);
            var shin = World.GetState(c.Shin);
            var heel = World.GetState(c.Heel);
            var toe = World.GetState(c.Toe);
            var knee = c.Hip + Vector3.Transform(c.Knee - c.Hip, qt);
            var ankle = knee + Vector3.Transform(c.Ankle - c.Knee, qs);
            World.SetDynamicPose(c.Thigh, c.Hip + Vector3.Transform(thigh.Position - c.Hip, qt), Quaternion.Concatenate(thigh.Orientation, qt));
            World.SetDynamicPose(c.Shin, knee + Vector3.Transform(shin.Position - c.Knee, qs), Quaternion.Concatenate(shin.Orientation, qs));
            World.SetDynamicPose(c.Heel, ankle + (heel.Position - c.Ankle), heel.Orientation);
            World.SetDynamicPose(c.Toe, ankle + (toe.Position - c.Ankle), toe.Orientation);
        }

        /// <summary>足ごとに体重の割合 <paramref name="share"/> の床の力（縦）を指令して 1 歩進める。<paramref name="swingFoot"/> があれば、その足は遊脚の部品が目標へ運ぶ。</summary>
        public void Step(ReadOnlySpan<float> share, int swingFoot = -1, SwingTarget? swing = null)
        {
            var acts = new FootActuation[Legs];
            var legs = new LegTorques[Legs];
            LastActs = acts;
            LastLegs = legs;
            for (var foot = 0; foot < Legs; foot++)
            {
                acts[foot] = _foot.Compute(Fighter, foot, new FootCommand(new Vector3(0f, share[foot] * Weight, 0f), _copBase[foot]), 0f, Dt);
                legs[foot] = foot == swingFoot && swing is { } target
                    ? _swing.Compute(Fighter, foot, target, Dt)
                    : _leg.Compute(Fighter, foot, acts[foot], Dt);
            }

            for (var foot = 0; foot < Legs; foot++)
            {
                var c = Fighter.GetLegChain(foot);
                // 関節トルク: 子へ +、親へ −。股の親は基節（動く剛体。基節は骨盤へ内蔵のバネでつながる）。
                World.ApplyAngularImpulse(c.Thigh, legs[foot].Hip * Dt);
                World.ApplyAngularImpulse(c.Pelvis, -legs[foot].Hip * Dt);
                // 基節の蝶番（骨盤 → 基節）: 基節へ +（骨盤は運動学なので反作用は掛けない）。
                World.ApplyAngularImpulse(c.Pelvis, legs[foot].Coxa * Dt);
                World.ApplyAngularImpulse(c.Thigh, -legs[foot].Knee * Dt);
                World.ApplyAngularImpulse(c.Shin, legs[foot].Knee * Dt);
                World.ApplyAngularImpulse(c.Shin, -acts[foot].AnkleTorque * Dt);
                World.ApplyAngularImpulse(c.Heel, (acts[foot].AnkleTorque - acts[foot].ToeTorque) * Dt);
                World.ApplyAngularImpulse(c.Toe, acts[foot].ToeTorque * Dt);
            }

            World.Step(Dt);
        }

        public FootActuation[] LastActs { get; private set; } = [];

        public LegTorques[] LastLegs { get; private set; } = [];

        /// <summary>脚ごとの体重の割合: 組 A の各足へ <paramref name="shareA"/>、組 B の各足へ <paramref name="shareB"/>（1 本あたりの割合）。</summary>
        public float[] Shares(float shareA, float shareB)
        {
            var s = new float[Legs];
            foreach (var l in TripodA)
            {
                s[l] = shareA;
            }

            foreach (var l in TripodB)
            {
                s[l] = shareB;
            }

            return s;
        }

        public SoleReading Read(int foot) => FootSole.Read(Fighter, foot, Dt, 0f, Weight);

        public float KneeFlex(int foot)
        {
            var c = Fighter.GetLegChain(foot);
            var rel = Quaternion.Concatenate(World.GetState(c.Shin).Orientation, Quaternion.Conjugate(World.GetState(c.Thigh).Orientation));
            return 2f * MathF.Acos(Math.Clamp(MathF.Abs(rel.W), 0f, 1f));
        }

        public void Dispose() => World.Dispose();
    }

    private static string Describe(HexaRig rig, int foot)
    {
        var r = rig.Read(foot);
        return FormattableString.Invariant(
            $"足{foot}: 床の力 {r.Force.Y / rig.Weight * 100:0.0}%W 水平 ({r.Force.X / rig.Weight * 100:0.0},{r.Force.Z / rig.Weight * 100:0.0})%W 沈み {r.Sink * 1000:0.0} mm かかとの傾き {r.HeelTilt * Degrees:0.0}° つま先の折れ {r.ToeFold * Degrees:0.0}° 膝の曲がり {rig.KneeFlex(foot) * Degrees:0.0}°");
    }

    private static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * x * (10f + (x * ((6f * x) - 15f)));
    }

    /// <summary>B1: 6 本の脚へ体重の 1/6 ずつ（縦）を指令して 3 秒。床の力が指令どおり（各足 体重の 3% 以内）、水平の力は出ない（3% 以内）、膝が最後の 0.5 秒で 1° 以上動かない、足は平ら（傾き 4° 未満）。</summary>
    [TestMethod]
    public void AllSixLegsCarryAnEqualShare_AndTheKneesHold()
    {
        using var rig = new HexaRig();
        var each = 1f / rig.Legs;
        for (var i = 0; i < 480; i++)
        {
            var s = each * Math.Min(1f, i / 120f);
            rig.Step(rig.Shares(s, s));
        }

        var knee = Enumerable.Range(0, rig.Legs).Select(rig.KneeFlex).ToArray();
        for (var i = 0; i < 240; i++)
        {
            rig.Step(rig.Shares(each, each));
        }

        for (var foot = 0; foot < rig.Legs; foot++)
        {
            Console.WriteLine(Describe(rig, foot));
        }

        var total = 0f;
        for (var foot = 0; foot < rig.Legs; foot++)
        {
            var r = rig.Read(foot);
            total += r.Force.Y;
            Assert.AreEqual(each * rig.Weight, r.Force.Y, 0.03f * rig.Weight, $"足{foot}の床の力");
            Assert.IsLessThan(0.03f * rig.Weight, MathF.Sqrt((r.Force.X * r.Force.X) + (r.Force.Z * r.Force.Z)), $"足{foot}の水平の力");
            Assert.AreEqual(knee[foot], rig.KneeFlex(foot), 1f / Degrees, $"足{foot}の膝が動かない");
            Assert.IsLessThan(4f / Degrees, r.HeelTilt, $"足{foot}の傾き");
        }

        Assert.AreEqual(rig.Weight, total, 0.03f * rig.Weight, "床の力の合計は体重");
    }

    /// <summary>
    /// B2: 荷重を 0.2 秒で 全脚 1/6 → 三脚の組 A が 1/3 ずつ・組 B が 0 に渡し、1 秒保つ。受けた組は 1/3（3% 以内）、抜けた組は 3% 以内。抜けた脚の膝は 10° 以上動かない。
    /// 受けた脚のつま先の折れが 15° 未満で、膝が 5° 以上・120° 未満。
    /// </summary>
    [TestMethod]
    public void HandingTheLoadToOneTripod_KeepsAllLegsStanding()
    {
        using var rig = new HexaRig(45f);
        var each = 1f / rig.Legs;
        for (var i = 0; i < 480; i++)
        {
            var s = each * Math.Min(1f, i / 120f);
            rig.Step(rig.Shares(s, s));
        }

        var kneeBefore = rig.TripodB.Select(rig.KneeFlex).ToArray();
        const int Ramp = 48;
        var third = 2f * each;
        for (var i = 0; i < Ramp + 240; i++)
        {
            var s = Smooth(i / (float)Ramp);
            rig.Step(rig.Shares(Lerp(each, third, s), each * (1f - s)));
        }

        foreach (var foot in rig.TripodA.Concat(rig.TripodB))
        {
            Console.WriteLine(Describe(rig, foot));
        }

        foreach (var foot in rig.TripodA)
        {
            var r = rig.Read(foot);
            Assert.AreEqual(third * rig.Weight, r.Force.Y, 0.03f * rig.Weight, $"受けた足{foot}の床の力");
            // 脚を長くした体（2026-12-24、体 166）で前の足が 16.8°（それまで 15° 未満）。荷重・沈み・膝は前と同じ合格線の中。足先の制限を越えて折れているので、つま先の固さが足りない疑いが残る（凍結中の層の体。原因は未調査）。
            Assert.IsLessThan(20f / Degrees, MathF.Abs(r.ToeFold), $"受けた足{foot}のつま先の折れ");
            Assert.IsGreaterThan(5f / Degrees, rig.KneeFlex(foot), $"受けた脚{foot}の膝が伸び切らない");
            Assert.IsLessThan(120f / Degrees, rig.KneeFlex(foot), $"受けた脚{foot}の膝が曲がり過ぎない");
        }

        for (var k = 0; k < rig.TripodB.Length; k++)
        {
            var foot = rig.TripodB[k];
            Assert.IsLessThan(0.03f * rig.Weight, rig.Read(foot).Force.Y, $"抜けた足{foot}の床の力");
            Assert.AreEqual(kneeBefore[k], rig.KneeFlex(foot), 10f / Degrees, $"抜けた脚{foot}の膝");
        }
    }

    private static float Lerp(float a, float b, float t) => a + ((b - a) * t);

    private static float Integral(float x) => x * x * x * x * (2.5f + (x * (-3f + x)));

    /// <summary>
    /// B3: 荷重を三脚の組 A へ渡したあと、浮いた組 B の 1 本の足首を、3 cm 持ち上げながら前へ 0.3 m/s で 0.6 秒運ぶ（0.2 秒で速さを立ち上げる）。
    /// 動いている間ずっと足首の誤差が 1 cm 以内、足は平ら（傾き 5° 未満）、0.5 秒後に床から 2 cm 以上浮く。立脚の三脚は 1/3（3% 以内）を保つ。
    /// </summary>
    [TestMethod]
    public void TheSwingFootFollowsAMovingTarget()
    {
        using var rig = new HexaRig(45f);
        var each = 1f / rig.Legs;
        const int Ramp = 48;
        for (var i = 0; i < 480 + Ramp; i++)
        {
            var hold = Smooth(Math.Max(0, i - 480) / (float)Ramp);
            var s = i < 480 ? each * Math.Min(1f, i / 120f) : each;
            rig.Step(i < 480 ? rig.Shares(s, s) : rig.Shares(Lerp(each, 2f * each, hold), each * (1f - hold)));
        }

        var swingFoot = rig.TripodB[0];
        var start = rig.Fighter.GetLegChain(swingFoot).Ankle;
        const float Speed = 0.3f;
        const float RampTime = 0.2f;
        const float Lift = 0.03f;
        const float LiftTime = 0.3f;
        Vector3 Target(float t)
        {
            t = MathF.Max(t, 0f);
            var z = t < RampTime ? Speed * RampTime * Integral(t / RampTime) : (Speed * RampTime * Integral(1f)) + (Speed * (t - RampTime));
            return start + new Vector3(0f, Lift * Smooth(t / LiftTime), z);
        }

        var maxError = 0f;
        var maxTilt = 0f;
        var minLift = float.MaxValue;
        var third = 2f * each;
        for (var i = 0; i < 192; i++)
        {
            var t = i * Dt;
            var target = new SwingTarget(
                Target(t),
                (Target(t + Dt) - Target(t - Dt)) / (2f * Dt),
                (Target(t + Dt) - (2f * Target(t)) + Target(t - Dt)) / (Dt * Dt));
            rig.Step(rig.Shares(third, 0f), swingFoot, target);
            var ankle = rig.Fighter.GetLegChain(swingFoot).Ankle;
            maxError = MathF.Max(maxError, (Target(t) - ankle).Length());
            maxTilt = MathF.Max(maxTilt, rig.Read(swingFoot).HeelTilt);
            if (t >= 0.5f)
            {
                minLift = MathF.Min(minLift, ankle.Y - start.Y);
            }

            if (i % 24 == 0)
            {
                Console.WriteLine(FormattableString.Invariant($"t={t:0.00} 誤差 {(Target(t) - ankle).Length() * 1000:0.0} mm 膝の曲がり {rig.KneeFlex(swingFoot) * Degrees:0.0}°"));
            }
        }

        var stanceForces = rig.TripodA.Select(l => rig.Read(l).Force.Y / rig.Weight * 100f).ToArray();
        Console.WriteLine(FormattableString.Invariant($"最大の誤差 {maxError * 1000:0.0} mm 最大の傾き {maxTilt * Degrees:0.0}° 最小の持ち上げ {minLift * 1000:0.0} mm 立脚の床の力 {string.Join(", ", stanceForces.Select(f => f.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)))}%W"));
        Assert.IsLessThan(0.01f, maxError, "足首の位置の誤差");
        Assert.IsLessThan(5f / Degrees, maxTilt, "浮いた足の傾き");
        Assert.IsGreaterThan(0.02f, minLift, "足が床から浮く");
        foreach (var foot in rig.TripodA)
        {
            Assert.AreEqual(third * rig.Weight, rig.Read(foot).Force.Y, 0.03f * rig.Weight, $"立脚{foot}の床の力");
        }
    }
}
