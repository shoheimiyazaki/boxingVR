using System.Numerics;
using Aigis.Physics;
using MiniRing.Locomotion;

namespace MiniRing.Tests;

/// <summary>
/// 脚の部品（StanceLeg、docs/plans/LOWER_BODY_COMPONENTS_PLAN.md F3）の単体の性能。試験台: 本物の体の骨盤を動かない台（運動学）にして、内蔵サーボを切った両脚を、
/// 足の作用（FootActuator）と脚の部品（StanceLeg）だけで駆動する。床の力の指令どおりに脚が力を出せるか、荷重を渡しても脚が崩れないかを測る。測りは足裏の測り（FootSole.Read）。
/// 試験台の決まり: 脚は膝を曲げた姿勢で置く（<see cref="LegRig"/>）。骨盤を伸び切る高さに固定すると、膝のてこが 0 で、床の力が関節トルクでなく骨盤の高さで決まる
/// （足が前へ傾いて逃げる。最初の測りはこの試験台の誤りだった）。曲げた膝では、床の力は膝・股のトルクで決まり、骨盤の高さは力を限る（床の沈みの分だけ脚が伸びられる）。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class StanceLegTests
{
    private const float Dt = 1f / 240f;
    private const float Degrees = 180f / MathF.PI;

    private sealed class LegRig : IDisposable
    {
        public PhysicsWorld World { get; } = new();

        public Fighter Fighter { get; }

        public float Weight { get; }

        private readonly FootActuator _foot;
        private readonly StanceLeg _leg;
        private readonly SwingLeg _swing;
        private readonly Vector2[] _copBase = new Vector2[2];

        /// <summary>伸び切った脚で、膝を <paramref name="kneeFlex"/> [rad] 曲げて足を平らに床へ置いたとき、骨盤を下げる量 [m]（腰から足首までが縮む分）。</summary>
        private static float CrouchDrop(float kneeFlex)
        {
            using var scratch = new PhysicsWorld();
            scratch.AddStaticBox(new Vector3(0f, -0.5f, 0f), new Vector3(5f, 0.5f, 5f));
            var f = Fighter.Spawn(scratch, FighterTuning.LocomotionStand, "scratch", Vector3.Zero, 0f);
            var c = f.GetLegChain(0);
            var (qt, qs) = CrouchRotations(kneeFlex);
            var ankle = Vector3.Transform(c.Knee - c.Hip, qt) + Vector3.Transform(c.Ankle - c.Knee, qs);
            return ankle.Y - (c.Ankle.Y - c.Hip.Y);
        }

        /// <summary>膝の曲がり <paramref name="kneeFlex"/> を、腿（膝が前へ）とすね（足が後ろへ）に半分ずつ振る向き（X 軸まわり。足首が腰の真下に来る）。</summary>
        private static (Quaternion Thigh, Quaternion Shin) CrouchRotations(float kneeFlex) =>
            (Quaternion.CreateFromAxisAngle(Vector3.UnitX, -0.5f * kneeFlex), Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.5f * kneeFlex));

        public LegRig(float kneeFlexDegrees = 30f)
        {
            World.AddStaticBox(new Vector3(0f, -0.5f, 0f), new Vector3(5f, 0.5f, 5f));
            var tuning = FighterTuning.LocomotionStand;
            var flex = kneeFlexDegrees / Degrees;
            Fighter = Fighter.Spawn(World, tuning, "rig", new Vector3(0f, -CrouchDrop(flex), 0f), 0f);
            if (flex > 0f)
            {
                for (var foot = 0; foot < 2; foot++)
                {
                    PoseLegBent(foot, flex);
                }
            }

            Fighter.SilenceLegServos(0);
            Fighter.SilenceLegServos(1);
            World.MakeKinematic(Fighter.Parts.Pelvis);
            Weight = Fighter.TotalMass * MathF.Abs(World.Gravity.Y);
            _foot = new FootActuator(Weight, tuning.Locomotion!);
            _leg = new StanceLeg(tuning.Locomotion!);
            _swing = new SwingLeg(tuning.Locomotion!);
            for (var foot = 0; foot < 2; foot++)
            {
                _leg.Capture(Fighter, foot);
                _swing.Capture(Fighter, foot);
                var h = World.GetState(Fighter.HeelId(foot));
                var forward = FootSole.FootFrame(h.Orientation).Forward;
                _copBase[foot] = new Vector2(h.Position.X, h.Position.Z) + (new Vector2(forward.X, forward.Z) * 0.03f);
            }
        }

        /// <summary>脚 <paramref name="foot"/> を、膝を <paramref name="flex"/> 曲げた姿勢へ直接置く（生成直後の 1 度だけ。足は平らのまま、足首が下がった分は骨盤ごと下げて生成済み）。</summary>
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

        /// <summary>両足へ、体重の割合 <paramref name="share0"/>・<paramref name="share1"/> の床の力（縦）を指令して 1 歩進める。圧力中心は、かかとの箱の中心の少し前。</summary>
        public void Step(float share0, float share1, SwingTarget? swing = null)
        {
            Span<float> share = [share0, share1];
            Span<FootActuation> acts = stackalloc FootActuation[2];
            Span<LegTorques> legs = stackalloc LegTorques[2];
            for (var foot = 0; foot < 2; foot++)
            {
                acts[foot] = _foot.Compute(Fighter, foot, new FootCommand(new Vector3(0f, share[foot] * Weight, 0f), _copBase[foot]), 0f, Dt);
                // 遊脚（足 1）: 足の作用は着いた点が無ければ足を平らに保つだけ。股・膝は遊脚の部品が足首を目標へ運ぶ。
                legs[foot] = foot == 1 && swing is { } target
                    ? _swing.Compute(Fighter, foot, target, Dt)
                    : _leg.Compute(Fighter, foot, acts[foot], Dt);
            }

            for (var foot = 0; foot < 2; foot++)
            {
                var c = Fighter.GetLegChain(foot);
                // 関節トルク: 子へ +、親へ −（骨盤は運動学なので股の親側は掛けない）。
                World.ApplyAngularImpulse(c.Thigh, legs[foot].Hip * Dt);
                World.ApplyAngularImpulse(c.Thigh, -legs[foot].Knee * Dt);
                World.ApplyAngularImpulse(c.Shin, legs[foot].Knee * Dt);
                World.ApplyAngularImpulse(c.Shin, -acts[foot].AnkleTorque * Dt);
                World.ApplyAngularImpulse(c.Heel, (acts[foot].AnkleTorque - acts[foot].ToeTorque) * Dt);
                World.ApplyAngularImpulse(c.Toe, acts[foot].ToeTorque * Dt);
            }

            World.Step(Dt);
        }

        public SoleReading Read(int foot) => FootSole.Read(Fighter, foot, Dt, 0f, Weight);

        /// <summary>膝の曲がり [rad]（腿に対するすねの回転の大きさ）。</summary>
        public float KneeFlex(int foot)
        {
            var c = Fighter.GetLegChain(foot);
            var rel = Quaternion.Concatenate(World.GetState(c.Shin).Orientation, Quaternion.Conjugate(World.GetState(c.Thigh).Orientation));
            return 2f * MathF.Acos(Math.Clamp(MathF.Abs(rel.W), 0f, 1f));
        }

        public void Dispose() => World.Dispose();
    }

    private static string Describe(LegRig rig, int foot)
    {
        var r = rig.Read(foot);
        return FormattableString.Invariant(
            $"足{foot}: 床の力 {r.Force.Y / rig.Weight * 100:0.0}%W 水平 ({r.Force.X / rig.Weight * 100:0.0},{r.Force.Z / rig.Weight * 100:0.0})%W 沈み {r.Sink * 1000:0.0} mm かかとの傾き {r.HeelTilt * Degrees:0.0}° つま先の折れ {r.ToeFold * Degrees:0.0}° 膝の曲がり {rig.KneeFlex(foot) * Degrees:0.0}°");
    }

    /// <summary>
    /// B1: 両足へ体重の半分ずつ（縦）を指令して 3 秒。床の力が指令どおり（各足 体重の 3% 以内）、水平の力は出ない（体重の 3% 以内）、膝の曲がりが最後の 0.5 秒で 1° 以上動かない、足は平ら。
    /// </summary>
    [TestMethod]
    public void BothLegsCarryHalfTheWeightEach_AndTheKneesHold()
    {
        using var rig = new LegRig();
        for (var i = 0; i < 480; i++)
        {
            rig.Step(0.5f * Math.Min(1f, i / 120f), 0.5f * Math.Min(1f, i / 120f));
            if (i % 40 == 0)
            {
                Console.WriteLine($"t={i / 240f:0.00} {Describe(rig, 0)}");
            }
        }

        var knee = new[] { rig.KneeFlex(0), rig.KneeFlex(1) };
        for (var i = 0; i < 240; i++)
        {
            rig.Step(0.5f, 0.5f);
        }

        for (var foot = 0; foot < 2; foot++)
        {
            Console.WriteLine(Describe(rig, foot));
            var r = rig.Read(foot);
            Assert.AreEqual(0.5f * rig.Weight, r.Force.Y, 0.03f * rig.Weight, $"足{foot}の床の力");
            Assert.IsLessThan(0.03f * rig.Weight, MathF.Sqrt((r.Force.X * r.Force.X) + (r.Force.Z * r.Force.Z)), $"足{foot}の水平の力");
            Assert.AreEqual(knee[foot], rig.KneeFlex(foot), 1f / Degrees, $"足{foot}の膝が動かない");
            Assert.IsLessThan(4f / Degrees, r.HeelTilt, $"足{foot}の傾き");
        }
    }

    /// <summary>
    /// B2: 荷重の割合を 0.2 秒で 0.5/0.5 → 1/0 に渡し、1 秒保つ。荷重を受けた脚は 体重の 100%（3% 以内）を出し、抜けた脚は 体重の 3% 以内。抜けた脚の膝は 10° 以上動かない（崩れない）。
    /// </summary>
    [TestMethod]
    public void HandingTheLoadToOneLeg_KeepsBothLegsStanding()
    {
        using var rig = new LegRig(45f);
        for (var i = 0; i < 480; i++)
        {
            rig.Step(0.5f * Math.Min(1f, i / 120f), 0.5f * Math.Min(1f, i / 120f));
        }

        var kneeBefore = rig.KneeFlex(1);
        const int Ramp = 48;
        for (var i = 0; i < Ramp + 240; i++)
        {
            var x = Math.Clamp(i / (float)Ramp, 0f, 1f);
            var s = x * x * x * (10f + (x * ((6f * x) - 15f)));
            rig.Step(0.5f + (0.5f * s), 0.5f * (1f - s));
        }

        Console.WriteLine(Describe(rig, 0));
        Console.WriteLine(Describe(rig, 1));
        var loaded = rig.Read(0);
        var unloaded = rig.Read(1);
        Assert.AreEqual(rig.Weight, loaded.Force.Y, 0.03f * rig.Weight, "荷重を受けた脚の床の力");
        Assert.IsLessThan(0.03f * rig.Weight, unloaded.Force.Y, "抜けた脚の床の力");
        Assert.AreEqual(kneeBefore, rig.KneeFlex(1), 10f / Degrees, "抜けた脚の膝");
        Assert.IsLessThan(15f / Degrees, MathF.Abs(loaded.ToeFold), "荷重を受けた足のつま先の折れ");
        Assert.IsGreaterThan(5f / Degrees, rig.KneeFlex(0), "荷重を受けた脚の膝が伸び切らない（5° 以上）");
        Assert.IsLessThan(120f / Degrees, rig.KneeFlex(0), "荷重を受けた脚の膝が曲がり過ぎない（120° 未満）");
    }

    /// <summary>5 次の滑らかな 0 → 1。</summary>
    private static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * x * (10f + (x * ((6f * x) - 15f)));
    }

    /// <summary>
    /// B3: 荷重を片脚へ渡したあと、浮いた脚（足 1）の足首を、3 cm 持ち上げながら前へ 0.3 m/s で 0.6 秒運ぶ（0.2 秒で速さを立ち上げる）。
    /// 動いている間ずっと、足首の位置の誤差が 1 cm 以内、足は平ら（傾き 5° 未満）で、0.5 秒後には床から 2 cm 以上浮く。立脚は体重の 100%（3% 以内）を保つ。
    /// </summary>
    [TestMethod]
    public void TheSwingFootFollowsAMovingTarget()
    {
        using var rig = new LegRig(45f);
        const int Ramp = 48;
        for (var i = 0; i < 480 + Ramp; i++)
        {
            var s = Smooth(Math.Max(0, i - 480) / (float)Ramp);
            rig.Step(0.5f + (0.5f * s), 0.5f * (1f - s));
        }

        var start = rig.Fighter.GetLegChain(1).Ankle;
        const float Speed = 0.3f;
        const float RampTime = 0.2f;
        const float Lift = 0.03f;
        const float LiftTime = 0.3f;
        Vector3 Target(float t)
        {
            // 前（足の向き +Z）へ: 速さが RampTime で 0 → Speed（5 次の速さの積分）、その後は一定。
            t = MathF.Max(t, 0f);
            var z = t < RampTime ? Speed * RampTime * Integral(t / RampTime) : (Speed * RampTime * Integral(1f)) + (Speed * (t - RampTime));
            return start + new Vector3(0f, Lift * Smooth(t / LiftTime), z);
        }

        var maxError = 0f;
        var maxTilt = 0f;
        var minLift = float.MaxValue;
        for (var i = 0; i < 192; i++)
        {
            var t = i * Dt;
            var target = new SwingTarget(
                Target(t),
                (Target(t + Dt) - Target(t - Dt)) / (2f * Dt),
                (Target(t + Dt) - (2f * Target(t)) + Target(t - Dt)) / (Dt * Dt));
            rig.Step(1f, 0f, target);
            var ankle = rig.Fighter.GetLegChain(1).Ankle;
            maxError = MathF.Max(maxError, (Target(t) - ankle).Length());
            maxTilt = MathF.Max(maxTilt, rig.Read(1).HeelTilt);
            if (t >= 0.5f)
            {
                minLift = MathF.Min(minLift, ankle.Y - start.Y);
            }

            if (i % 24 == 0)
            {
                Console.WriteLine(FormattableString.Invariant($"t={t:0.00} 目標 {Target(t)} 足首 {rig.Fighter.GetLegChain(1).Ankle} 誤差 {(Target(t) - rig.Fighter.GetLegChain(1).Ankle).Length() * 1000:0.0} mm 膝の曲がり {rig.KneeFlex(1) * Degrees:0.0}°"));
            }
        }

        var stance = rig.Read(0);
        Console.WriteLine(FormattableString.Invariant($"最大の誤差 {maxError * 1000:0.0} mm 最大の傾き {maxTilt * Degrees:0.0}° 最小の持ち上げ {minLift * 1000:0.0} mm 立脚の床の力 {stance.Force.Y / rig.Weight * 100:0.0}%W"));
        Assert.IsLessThan(0.01f, maxError, "足首の位置の誤差");
        Assert.IsLessThan(5f / Degrees, maxTilt, "浮いた足の傾き");
        Assert.IsGreaterThan(0.02f, minLift, "足が床から浮く");
        Assert.AreEqual(rig.Weight, stance.Force.Y, 0.03f * rig.Weight, "立脚の床の力");
    }

    /// <summary>5 次の滑らかな 0 → 1 の積分 ∫₀ˣ Smooth(u) du（x は 0〜1）。</summary>
    private static float Integral(float x) => x * x * x * x * (2.5f + (x * (-3f + x)));
}
