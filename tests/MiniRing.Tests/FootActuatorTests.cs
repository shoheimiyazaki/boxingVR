using System.Numerics;
using Aigis.Physics;
using MiniRing.Locomotion;

namespace MiniRing.Tests;

/// <summary>
/// 足の作用の部品（FootActuator、docs/plans/LOWER_BODY_COMPONENTS_PLAN.md F2）の単体の性能。
/// 試験台: 本物の体から足首を外した、自由な足（かかと + つま先、同じ寸法・質量・つま先の蝶番・接触）。すねの代わりに、部品が返した「脚が足首で出すべき力」と
/// トルクをそのまま足へ掛ける（脚の部品が無くても足を単体で試せる）。測りは足裏の測り（FootSole.Read）。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class FootActuatorTests
{
    private const float Dt = 1f / 240f;
    private const float Degrees = 180f / MathF.PI;

    private sealed class FootRig : IDisposable
    {
        public PhysicsWorld World { get; } = new();

        public Fighter Fighter { get; }

        public float Weight { get; }

        public int Heel { get; }

        public int Toe { get; }

        private readonly FootActuator _actuator;

        public FootRig()
        {
            World.AddStaticBox(new Vector3(0f, -0.5f, 0f), new Vector3(5f, 0.5f, 5f));
            // 脚の内蔵サーボは切る（足首・つま先のバネが混ざらない）。骨盤は動かない台（運動学）にして、自由な足だけを試す。ApplyControl は呼ばない（骨盤が運動学のため）。
            var tuning = FighterTuning.LocomotionStand;
            Fighter = Fighter.Spawn(World, tuning, "rig", Vector3.Zero, 0f);
            Fighter.ReleaseAnkle(0);
            Fighter.SilenceLegServos(0);
            Weight = Fighter.TotalMass * MathF.Abs(World.Gravity.Y);
            Heel = Fighter.HeelId(0);
            Toe = Fighter.ToeId(0);
            World.MakeKinematic(Fighter.Parts.Pelvis);
            _actuator = new FootActuator(Weight, tuning.Locomotion!);
        }


        /// <summary>かかとの箱の中心（水平。立ちの圧力中心はこの付近: 母指球より後ろ）と前向き。</summary>
        public (Vector2 Center, Vector3 Forward) Frame()
        {
            var h = World.GetState(Heel);
            return (new Vector2(h.Position.X, h.Position.Z), FootSole.FootFrame(h.Orientation).Forward);
        }

        public FootActuation Step(in FootCommand command)
        {
            // 足の作用が足首の力・トルクを返す（すねの代わりに足へ掛ける。力はかかとへ掛け、つま先へは蝶番を通って届く）。
            var act = _actuator.Compute(Fighter, 0, command, 0f, Dt);
            var chain = Fighter.GetLegChain(0);
            World.ApplyAngularImpulse(Heel, (act.AnkleTorque - act.ToeTorque) * Dt);
            World.ApplyAngularImpulse(Toe, act.ToeTorque * Dt);
            World.ApplyLinearImpulse(Heel, act.AnkleForce * Dt);
            World.ApplyAngularImpulse(Heel, Vector3.Cross(chain.Ankle - World.GetState(Heel).Position, act.AnkleForce) * Dt);
            World.Step(Dt);
            return act;
        }

        public SoleReading Read() => FootSole.Read(Fighter, 0, Dt, 0f, Weight);

        public void Dispose() => World.Dispose();
    }

    private static string Describe(SoleReading r, float weight) => FormattableString.Invariant(
        $"荷重 {r.Load / weight * 100:0.0}%W 圧力中心 {(r.Cop is { } c ? $"({c.X * 100:0.0},{c.Y * 100:0.0})" : "なし")} 沈み {r.Sink * 1000:0.0} mm かかとの傾き {r.HeelTilt * Degrees:0.0}° つま先の折れ {r.ToeFold * Degrees:0.0}° 摩擦の使用率 {r.TangentialRatio:0.00}");

    /// <summary>
    /// A1・A2・A3: 縦の力 0.5 体重で、圧力中心の目標を足裏の中で前後・左右に動かして 1.5 秒置いたとき、実測の圧力中心が目標に合い（8 mm 以内。縁の余裕の外は射影後の点）、
    /// 床の力が指令どおり（体重の 3% 以内）、足は平ら（かかとの傾き 4° 以内。つま先の折れは、圧力中心がかかとの箱の中なら 5° 以内、母指球の手前 3.5 cm なら 15° 以内）。
    /// </summary>
    [TestMethod]
    public void QuasiStatic_CopFollowsTheTarget_AndTheFootStaysFlat()
    {
        foreach (var (along, side) in new[] { (0f, 0f), (-0.06f, 0f), (0.05f, 0f), (0.10f, 0f), (0f, 0.015f), (0f, -0.015f), (0.05f, 0.015f) })
        {
            using var rig = new FootRig();
            for (var i = 0; i < 120; i++)
            {
                rig.Step(new FootCommand(new Vector3(0f, 0.5f * rig.Weight * (i / 120f), 0f), rig.Frame().Center));
            }

            var (center, forward) = rig.Frame();
            var left = Vector3.Cross(Vector3.UnitY, forward);
            var target = center + new Vector2(forward.X * along, forward.Z * along) + new Vector2(left.X * side, left.Z * side);
            FootActuation act = default;
            for (var i = 0; i < 360; i++)
            {
                act = rig.Step(new FootCommand(new Vector3(0f, 0.5f * rig.Weight, 0f), target));
            }

            var r = rig.Read();
            Assert.IsNotNull(r.Cop, "足裏に荷重がある");
            var want = act.Cop!.Value;
            var error = Vector2.Distance(r.Cop!.Value, want);
            Console.WriteLine(FormattableString.Invariant(
                $"前 {along * 100:0.0} 横 {side * 100:0.0} cm: 目標との差 {error * 1000:0.0} mm（射影 {(act.Saturated ? "あり" : "なし")}）力 {r.Force.Y / rig.Weight * 100:0.0}%W（指令 50）{Describe(r, rig.Weight)}"));
            Assert.IsLessThan(0.008f, error, $"圧力中心の誤差 (前 {along}, 横 {side})");
            Assert.AreEqual(0.5f * rig.Weight, r.Force.Y, 0.03f * rig.Weight, "床の力が指令どおり");
            Assert.IsLessThan(4f / Degrees, r.HeelTilt, "かかとの傾き");
            Assert.IsLessThan((along > 0.08f ? 15f : 5f) / Degrees, MathF.Abs(r.ToeFold), "つま先の折れ（圧力中心が母指球に近づくと、つま先が荷重を受けて転がる = 足裏の転がり）");
        }
    }

    /// <summary>
    /// A4: 荷重が 0 から体重まで 0.2 秒（滑らかな立ち上がり）で戻る。つま先の折れ 15° 以内、沈みの超過（立ち上がり中の最大 − 最後）5 mm 以内、かかとの傾き 5° 以内。
    /// </summary>
    [TestMethod]
    public void LoadReturningInTwoTenthsOfASecond_DoesNotBreakTheFoot()
    {
        using var rig = new FootRig();
        var (center, _) = rig.Frame();
        for (var i = 0; i < 240; i++)
        {
            rig.Step(new FootCommand(new Vector3(0f, 0.02f * rig.Weight, 0f), center));
        }

        float maxFold = 0f, maxTilt = 0f, maxSink = 0f;
        const int Ramp = 48;
        for (var i = 0; i < Ramp + 240; i++)
        {
            var x = Math.Clamp(i / (float)Ramp, 0f, 1f);
            var s = x * x * x * (10f + (x * ((6f * x) - 15f)));
            rig.Step(new FootCommand(new Vector3(0f, (0.02f + (0.98f * s)) * rig.Weight, 0f), center));
            var r = rig.Read();
            maxFold = MathF.Max(maxFold, MathF.Abs(r.ToeFold));
            maxTilt = MathF.Max(maxTilt, r.HeelTilt);
            maxSink = MathF.Max(maxSink, r.Sink);
        }

        var end = rig.Read();
        Console.WriteLine(FormattableString.Invariant(
            $"荷重が戻る: つま先の折れ 最大 {maxFold * Degrees:0.0}° かかとの傾き 最大 {maxTilt * Degrees:0.0}° 沈み 最大 {maxSink * 1000:0.0} mm（最後 {end.Sink * 1000:0.0} mm）{Describe(end, rig.Weight)}"));
        Assert.IsLessThan(15f / Degrees, maxFold, "つま先の折れ");
        Assert.IsLessThan(5f / Degrees, maxTilt, "かかとの傾き");
        Assert.IsLessThan(end.Sink + 0.005f, maxSink, "沈みの超過");
    }

    /// <summary>
    /// A7: 圧力中心の目標が足の外（縁の余裕の外）なら、内側へ寄せて Saturated を返す。（かかとの傾き 5° 以内）。
    /// </summary>
    [TestMethod]
    public void CopTargetOutsideTheSole_IsPulledInside_AndReported()
    {
        using var rig = new FootRig();
        var (center, forward) = rig.Frame();
        var far = center + new Vector2(forward.X, forward.Z) * 0.5f;
        FootActuation act = default;
        for (var i = 0; i < 360; i++)
        {
            act = rig.Step(new FootCommand(new Vector3(0f, 0.5f * rig.Weight, 0f), far));
        }

        var r = rig.Read();
        Console.WriteLine(Describe(r, rig.Weight));
        for (var i = 0; i < 120; i++)
        {
            act = rig.Step(new FootCommand(new Vector3(0f, 0.5f * rig.Weight, 0f), far));
        }

        var later = rig.Read();
        Assert.IsTrue(act.Saturated, "足の外の目標は内側へ寄せたと報告する");
        Assert.IsLessThan(Vector2.Distance(center, far), Vector2.Distance(act.Cop!.Value, center), "寄せた先は足の中");
        Assert.AreEqual(r.HeelTilt, later.HeelTilt, 1f / Degrees, "寄せた先でつり合う（0.5 秒でかかとの傾きが 1° 以上動かない = 転がり続けない）");
        Assert.IsLessThan(45f / Degrees, later.HeelTilt, "つま先立ちで止まる（足が転がり切らない）");
    }
}
