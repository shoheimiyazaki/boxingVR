using System.Numerics;
using Aigis.Physics;
using MiniRing.Locomotion;

namespace MiniRing.Tests;

/// <summary>
/// 足裏の部品の測り（FootSole.Read、docs/plans/LOWER_BODY_COMPONENTS_PLAN.md F1）の単体の性能: 接触の一覧から圧力中心・支えの多角形・縁までの余裕を解析の値どおりに出す（純粋な関数）、
/// 立っている体で 2 つの足の荷重の合計が体重に合う。
/// </summary>
[TestClass]
public sealed class FootSoleTests
{
    private const float Dt = 1f / 240f;
    private const int Heel = 1;
    private const int Toe = 2;
    private static readonly Vector3 Forward = Vector3.UnitZ;
    private static readonly Vector3 Left = Vector3.UnitX;

    private static ContactForce At(float x, float z, float load, int body = Heel, int other = -1, Vector3? normal = null, Vector3? tangent = null)
    {
        var n = normal ?? Vector3.UnitY;
        return new ContactForce(body, other, new Vector3(x, 0f, z), n, (n * load * Dt) + ((tangent ?? Vector3.Zero) * Dt), Vector3.Zero);
    }

    private static SoleReading Summarize(params ContactForce[] contacts) =>
        FootSole.Summarize(contacts, [Heel, Toe], Dt, weight: 700f, Forward, Left);

    /// <summary>足の箱の四隅（幅 ±0.04、長さ 0〜0.2）に等しい荷重: 圧力中心は真ん中、縁までの余裕は 荷重 × 縁までの距離。</summary>
    [TestMethod]
    public void UniformPatch_CopIsTheCenterAndTheMarginsAreLoadTimesDistance()
    {
        var r = Summarize(At(-0.04f, 0f, 75f), At(0.04f, 0f, 75f), At(-0.04f, 0.2f, 75f, Toe), At(0.04f, 0.2f, 75f, Toe));
        Assert.AreEqual(300f, r.Load, 1e-2f);
        Assert.IsNotNull(r.Cop);
        Assert.AreEqual(0f, r.Cop!.Value.X, 1e-5f);
        Assert.AreEqual(0.1f, r.Cop!.Value.Y, 1e-5f);
        Assert.AreEqual(300f * 0.1f, r.Margins.Forward, 1e-2f);
        Assert.AreEqual(300f * 0.1f, r.Margins.Backward, 1e-2f);
        Assert.AreEqual(300f * 0.04f, r.Margins.Left, 1e-2f);
        Assert.AreEqual(300f * 0.04f, r.Margins.Right, 1e-2f);
        Assert.AreEqual(4, r.LoadedContacts);
    }

    /// <summary>荷重が前の隅に偏ると圧力中心が前へ動き、前の余裕は減り後ろの余裕は増える。余裕の合計（前 + 後ろ）は 荷重 × 足の長さ で変わらない。</summary>
    [TestMethod]
    public void WeightShiftedForward_MovesCopAndShrinksTheForwardMargin()
    {
        var even = Summarize(At(-0.04f, 0f, 75f), At(0.04f, 0f, 75f), At(-0.04f, 0.2f, 75f, Toe), At(0.04f, 0.2f, 75f, Toe));
        var front = Summarize(At(-0.04f, 0f, 25f), At(0.04f, 0f, 25f), At(-0.04f, 0.2f, 125f, Toe), At(0.04f, 0.2f, 125f, Toe));
        Assert.AreEqual(300f, front.Load, 1e-2f);
        Assert.AreEqual(0.2f * 250f / 300f, front.Cop!.Value.Y, 1e-5f);
        Assert.IsLessThan(even.Margins.Forward, front.Margins.Forward);
        Assert.IsGreaterThan(even.Margins.Backward, front.Margins.Backward);
        Assert.AreEqual(300f * 0.2f, front.Margins.Forward + front.Margins.Backward, 1e-2f, "前 + 後ろ = 荷重 × 足の長さ（圧力中心がどこでも）");
    }

    /// <summary>足が縁だけで立つ（かかとの後ろの縁の 2 点）: 縁に沿う向き（左右）だけ余裕があり、前後へ傾ける余裕は 0（その向きへ傾ければ縁を軸に転がる）。</summary>
    [TestMethod]
    public void EdgeContact_HasMarginOnlyAlongTheEdge()
    {
        var r = Summarize(At(-0.04f, 0f, 100f), At(0.04f, 0f, 100f));
        Assert.AreEqual(0f, r.Cop!.Value.X, 1e-5f);
        Assert.AreEqual(0f, r.Margins.Forward, 1e-6f);
        Assert.AreEqual(0f, r.Margins.Backward, 1e-6f);
        Assert.AreEqual(200f * 0.04f, r.Margins.Left, 1e-2f);
        Assert.AreEqual(200f * 0.04f, r.Margins.Right, 1e-2f);
    }

    /// <summary>世界の座標が大きい（床の上 3 m 先）でも、縁の上の圧力中心から縁に沿う向きの余裕が出る（float の刻みで縁の外と判定されない）。左は 上 × 前（+X）。</summary>
    [TestMethod]
    public void FarFromTheOrigin_TheEdgeMarginAlongTheEdgeSurvives()
    {
        const float Z0 = 3.2860f;
        const float X0 = -0.1123f;
        var r = Summarize(At(X0 - 0.04f, Z0, 100f), At(X0 + 0.04f, Z0, 100f), At(X0, Z0 + 0.2f, 0.4f, Toe));
        Assert.AreEqual(Z0, r.Cop!.Value.Y, 1e-3f);
        Assert.IsGreaterThan(0f, r.Margins.Left, "縁（線）に沿う向きは余裕が残る");
        Assert.IsGreaterThan(0f, r.Margins.Right);
    }

    /// <summary>1 点だけで立つ: 余裕は全部 0。圧力中心はその点。</summary>
    [TestMethod]
    public void SinglePoint_HasNoMargin()
    {
        var r = Summarize(At(0.01f, 0.05f, 200f));
        Assert.AreEqual(0.05f, r.Cop!.Value.Y, 1e-6f);
        Assert.AreEqual(0f, r.Margins.Forward + r.Margins.Backward + r.Margins.Left + r.Margins.Right, 1e-6f);
    }

    /// <summary>荷重が体重の閾値未満・接触が無い: 圧力中心は無し。足の側面・他の体との接触・つま先とかかと以外の体の接触は数えない。</summary>
    [TestMethod]
    public void NoLoad_OrIgnoredContacts_GiveNoCop()
    {
        Assert.IsNull(Summarize().Cop);
        Assert.IsNull(Summarize(At(0f, 0.1f, 0.5f)).Cop, "荷重が体重の 0.2% 未満");
        var ignored = Summarize(
            At(0f, 0.1f, 300f, other: 7),
            At(0f, 0.1f, 300f, Heel, -1, new Vector3(1f, 0f, 0f)),
            At(0f, 0.1f, 300f, body: 99));
        Assert.IsNull(ignored.Cop);
        Assert.AreEqual(0f, ignored.Load);
    }

    /// <summary>摩擦の使用率の目安 = 水平の力 / 垂直抗力。</summary>
    [TestMethod]
    public void TangentialRatio_IsHorizontalForceOverLoad()
    {
        var r = Summarize(At(0f, 0.1f, 200f, tangent: new Vector3(60f, 0f, 0f)));
        Assert.AreEqual(0.3f, r.TangentialRatio, 1e-4f);
    }

    /// <summary>縁までの距離（幾何）: 正方形の中の点から 4 方向と斜めへ。外の点は 0。</summary>
    [TestMethod]
    public void ReachToEdge_MatchesTheGeometry()
    {
        Vector2[] square = [new(-1f, -1f), new(1f, -1f), new(1f, 1f), new(-1f, 1f)];
        Assert.AreEqual(1f, FootSole.ReachToEdge(new Vector2(0f, 0f), new Vector2(1f, 0f), square), 1e-6f);
        Assert.AreEqual(0.5f, FootSole.ReachToEdge(new Vector2(0.5f, 0f), new Vector2(1f, 0f), square), 1e-6f);
        Assert.AreEqual(1.5f, FootSole.ReachToEdge(new Vector2(0.5f, 0f), new Vector2(-1f, 0f), square), 1e-6f);
        var diagonal = Vector2.Normalize(new Vector2(1f, 1f));
        Assert.AreEqual(MathF.Sqrt(2f), FootSole.ReachToEdge(Vector2.Zero, diagonal, square), 1e-5f);
        Assert.AreEqual(0f, FootSole.ReachToEdge(new Vector2(2f, 0f), new Vector2(-1f, 0f), square));
    }

    /// <summary>
    /// F0: 足の箱の接触のばねの上書き（FootContactHz）が、足の沈みを 1/ω² で減らす（17.87 → 40 Hz で 0.2 倍）。上書きなし（0）は世界の値のまま。
    /// 沈みの比は物理の式（質量によらない接触のばねの静的な沈み = 加速度/ω²）の予言に合う。
    /// </summary>
    [TestMethod]
    [TestCategory("slow")]
    public void FootContactSpring_CutsTheSinkByTheFrequencyRatioSquared()
    {
        static float SinkAt(float hz)
        {
            var sink = 0f;
            var tuning = FighterTuning.LocomotionStand with { Locomotion = FighterTuning.LocomotionStand.Locomotion! with { FootContactHz = hz } };
            LocomotionLayerHarness.RunStand(tuning, 3f, observe: (t, cpu, _) =>
            {
                if (t >= 2.9f && cpu.State == FighterState.Standing)
                {
                    var weight = cpu.TotalMass * MathF.Abs(cpu.World.Gravity.Y);
                    sink = MathF.Max(FootSole.Read(cpu, 0, Dt, BoxingGame.RingSurfaceHeight, weight).Sink, FootSole.Read(cpu, 1, Dt, BoxingGame.RingSurfaceHeight, weight).Sink);
                }
            });
            return sink;
        }

        var world = SinkAt(0f);
        var stiff = SinkAt(40f);
        Assert.IsGreaterThan(0.03f, world, "世界の接触のばねでは足が数 cm 沈む");
        Assert.IsLessThan(0.012f, stiff, "40 Hz では足裏の肉の厚み程度");
        var predicted = (PhysicsWorld.ContactFrequencyHz / 40f) * (PhysicsWorld.ContactFrequencyHz / 40f);
        Assert.AreEqual(predicted, stiff / world, 0.1f, "沈みの比 ≈ (17.87/40)² = 0.2");
    }

    /// <summary>
    /// 足裏の柔らかさ（接触のばね）: 関節を増やさず、足の箱が荷重の下で傾くぶんだけ圧力中心が足裏の中を動く（圧力中心 ∝ 傾き）。
    /// 傾きは ω² に反比例する（同じ圧力中心の移動に要る傾き ∝ 1/f²）。線形（圧力中心 25% → 50% で傾きが 2 倍）で、40 Hz なら足の長さの半分まで圧力中心を動かして傾きは約 1°。
    /// </summary>
    [TestMethod]
    public void FootPad_CopShiftIsLinearInTilt_AndTiltFallsWithFrequencySquared()
    {
        static (float Cop, float TiltDegrees) Settle(float hz, float copFraction)
        {
            var half = FighterTuning.StandardHalfExtents.Foot;
            using var world = new PhysicsWorld();
            world.AddStaticBox(new Vector3(0f, -0.5f, 0f), new Vector3(5f, 0.5f, 5f));
            var box = world.AddDynamicBox(new Vector3(0f, half.Y + 0.001f, 0f), half, 1.5f);
            world.SetContactFrequency(box, hz);
            const float Load = 380f;
            var moment = Load * copFraction * half.Z;
            for (var i = 0; i < 480; i++)
            {
                world.ApplyLinearImpulse(box, new Vector3(0f, -Load * Dt, 0f));
                world.ApplyAngularImpulse(box, new Vector3(moment * Dt, 0f, 0f));
                world.Step(Dt);
            }

            var s = world.GetState(box);
            var r = FootSole.Summarize(world.ContactForcesOn([box]), [box], Dt, 700f, Vector3.UnitZ, Vector3.UnitX);
            var tilt = MathF.Asin(Math.Clamp(Vector3.Transform(Vector3.UnitZ, s.Orientation).Y, -1f, 1f)) * 180f / MathF.PI;
            return (r.Cop!.Value.Y - s.Position.Z, MathF.Abs(tilt));
        }

        var half50 = Settle(40f, 0.5f);
        var half25 = Settle(40f, 0.25f);
        var soft50 = Settle(PhysicsWorld.ContactFrequencyHz, 0.5f);
        Assert.AreEqual(0.5f * FighterTuning.StandardHalfExtents.Foot.Z, half50.Cop, 0.006f, "圧力中心は指令どおり（足の長さの半分の半分）に動く");
        Assert.AreEqual(2f, half50.TiltDegrees / half25.TiltDegrees, 0.1f, "圧力中心が 2 倍動くには傾きも 2 倍（線形）");
        Assert.IsLessThan(2f, half50.TiltDegrees, "40 Hz: 圧力中心を半分まで動かしても傾きは 2° 未満");
        var predicted = (40f / PhysicsWorld.ContactFrequencyHz) * (40f / PhysicsWorld.ContactFrequencyHz);
        Assert.AreEqual(predicted, soft50.TiltDegrees / half50.TiltDegrees, 0.3f, "傾き ∝ 1/f²");
    }

    /// <summary>接触のばねの上書きは、有限で 0 以上の値と、既知の体だけを受け付ける。</summary>
    [TestMethod]
    public void SetContactFrequency_RejectsBadInput()
    {
        using var game = new BoxingGame(FighterTuning.LocomotionStand, 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        var heel = game.Cpu.HeelId(0);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => game.World.SetContactFrequency(heel, -1f));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => game.World.SetContactFrequency(heel, float.NaN));
        Assert.ThrowsExactly<ArgumentException>(() => game.World.SetContactFrequency(int.MaxValue, 40f));
        game.World.SetContactFrequency(heel, 0f);
    }

    /// <summary>
    /// 立っている体（層あり、3 秒）で、両足の荷重の合計が体重に合う（誤差 3% 以内）、各足の圧力中心が自分の支えの多角形の中にある、縁までの余裕が負でない、
    /// つま先の折れが小さい。単体の測りが、物理の世界の値と矛盾しない（体重を受けているものは足だけ）。
    /// </summary>
    [TestMethod]
    [TestCategory("slow")]
    public void StandingBody_SolesCarryTheWeight_AndTheCopIsInsideThePatch()
    {
        SoleReading[]? last = null;
        float weight = 0f;
        LocomotionLayerHarness.RunStand(FighterTuning.LocomotionStand, 3f, observe: (t, cpu, _) =>
        {
            if (t < 2.9f || cpu.State != FighterState.Standing)
            {
                return;
            }

            weight = cpu.TotalMass * MathF.Abs(cpu.World.Gravity.Y);
            last = [FootSole.Read(cpu, 0, Dt, BoxingGame.RingSurfaceHeight, weight), FootSole.Read(cpu, 1, Dt, BoxingGame.RingSurfaceHeight, weight)];
        });

        Assert.IsNotNull(last, "立っているところを読めた");
        var total = last![0].Load + last[1].Load;
        Assert.AreEqual(weight, total, 0.03f * weight, "両足の荷重の合計 ≈ 体重");
        foreach (var r in last)
        {
            Assert.IsNotNull(r.Cop, "体重を受けている足には圧力中心がある");
            Assert.IsGreaterThanOrEqualTo(0f, r.Margins.Forward);
            Assert.IsGreaterThanOrEqualTo(0f, r.Margins.Backward);
            Assert.IsGreaterThanOrEqualTo(0f, r.Margins.Left);
            Assert.IsGreaterThanOrEqualTo(0f, r.Margins.Right);
            Assert.IsGreaterThan(2, r.Patch.Length, "支えは面（点・線ではない）");
            Assert.IsLessThan(15f * MathF.PI / 180f, MathF.Abs(r.ToeFold), "立っているときのつま先の折れは小さい");
            Console.WriteLine(FormattableString.Invariant(
                $"足裏の測り: 荷重 {r.Load / weight * 100:0}%W 圧力中心 ({r.Cop!.Value.X * 100:0.0},{r.Cop!.Value.Y * 100:0.0}) cm 接触 {r.LoadedContacts} 点 余裕 前 {r.Margins.Forward:0.0} 後 {r.Margins.Backward:0.0} 左 {r.Margins.Left:0.0} 右 {r.Margins.Right:0.0} N·m 摩擦の使用率 {r.TangentialRatio:0.00} 沈み {r.Sink * 1000:0.0} mm かかとの傾き {r.HeelTilt * 180f / MathF.PI:0.0}° つま先の折れ {r.ToeFold * 180f / MathF.PI:0.0}°"));
        }
    }
}
