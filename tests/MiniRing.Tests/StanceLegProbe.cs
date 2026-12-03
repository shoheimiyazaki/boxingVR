using System.Numerics;
using Aigis.Physics;
using MiniRing.Locomotion;

namespace MiniRing.Tests;

/// <summary>
/// 脚の部品（StanceLeg、docs/plans/LOWER_BODY_COMPONENTS_PLAN.md F3）の単体の性能（まだ合格線に届かない: 調査用。通常の試験から外す）。試験台: 本物の体の骨盤を動かない台（運動学）にして、内蔵サーボを切った両脚を、
/// 足の作用（FootActuator）と脚の部品（StanceLeg）だけで駆動する。床の力の指令どおりに脚が力を出せるか、荷重を渡しても脚が崩れないかを測る。測りは足裏の測り（FootSole.Read）。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class StanceLegProbe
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
        private readonly Vector2[] _copBase = new Vector2[2];

        public LegRig()
        {
            World.AddStaticBox(new Vector3(0f, -0.5f, 0f), new Vector3(5f, 0.5f, 5f));
            var tuning = FighterTuning.LocomotionStand;
            Fighter = Fighter.Spawn(World, tuning, "rig", Vector3.Zero, 0f);
            Fighter.SilenceLegServos(0);
            Fighter.SilenceLegServos(1);
            World.MakeKinematic(Fighter.Parts.Pelvis);
            Weight = Fighter.TotalMass * MathF.Abs(World.Gravity.Y);
            _foot = new FootActuator(Weight, tuning.Locomotion!);
            _leg = new StanceLeg(tuning.Locomotion!);
            for (var foot = 0; foot < 2; foot++)
            {
                _leg.Capture(Fighter, foot);
                var h = World.GetState(Fighter.HeelId(foot));
                var forward = FootSole.FootFrame(h.Orientation).Forward;
                _copBase[foot] = new Vector2(h.Position.X, h.Position.Z) + (new Vector2(forward.X, forward.Z) * 0.03f);
            }
        }

        /// <summary>両足へ、体重の割合 <paramref name="share0"/>・<paramref name="share1"/> の床の力（縦）を指令して 1 歩進める。圧力中心は、かかとの箱の中心の少し前。</summary>
        public void Step(float share0, float share1)
        {
            Span<float> share = [share0, share1];
            Span<FootActuation> acts = stackalloc FootActuation[2];
            Span<LegTorques> legs = stackalloc LegTorques[2];
            for (var foot = 0; foot < 2; foot++)
            {
                acts[foot] = _foot.Compute(Fighter, foot, new FootCommand(new Vector3(0f, share[foot] * Weight, 0f), _copBase[foot]), 0f, Dt);
                legs[foot] = _leg.Compute(Fighter, foot, acts[foot], Dt);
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
        using var rig = new LegRig();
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
    }
}
