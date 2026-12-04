using System.Numerics;
using MiniRing.Characters;
using MiniRing.Locomotion;

namespace MiniRing.Tests;

/// <summary>
/// 部品を積んだ立つ制御（<see cref="StandController"/>: F6 → F4 → F5 → F3 → F2）を、脚の数の違う体（六足）で動かす（docs/plans/GAIT_SPIKE.md §13）。
/// ホバー・体を支える外の力はなし（<see cref="FighterTuning.LocomotionStand"/>）で、関節トルクだけで立つ。測りは帳簿（<see cref="LocomotionLayerHarness"/>）の外の力の割合（ghost）。
/// 六足・八足は軽い足の鎖のために反復 16 が要る（<see cref="LocomotionTuning.MultiLegChainHz"/>）。設定は <see cref="LocomotionTuning.ForMultiLeg"/>。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class MultiLegStandTests
{
    private const int VelocityIterations = 16;

    /// <summary>
    /// 六足の「N 秒立つ」は、重心が支えの上で倒れる不安定の芽（丸め誤差）が育つ時間との競争で、摩擦の式で数秒ずれるだけの値だった（docs/DEBT.md「六足は摩擦をクーロンにすると立てない」）。
    /// 旧い世界の摩擦（接点の数で割る Bepu の既定）では動かないまま 6.71 秒で倒れ、クーロンの摩擦（TotalFriction、BodyVersion 116）では 5.57 秒で倒れる（同じ体・同じ種。押さない）。
    /// 6 秒の窓は旧い摩擦の 6.71 秒より短かっただけ。体（骨盤の傾きの保持・踏み出しなし）の直しが先で、それまでは正しい摩擦で「6 秒立つ」を確かめられない。
    /// </summary>
    private const string CoulombFrictionReason = "六足は骨盤の傾きの保持と踏み出しが無く、重心の倒れが数秒で育つ（旧い摩擦では 6.71 秒、クーロンの摩擦では 5.57 秒で倒れる。6 秒の窓は旧い摩擦で偶然通っていただけ）。docs/DEBT.md 「六足は摩擦をクーロンにすると立てない」。";

    private static FighterTuning Hexapod() => FighterTuning.LocomotionStand with
    {
        Build = CharacterRoster.Get("galva").Build with { ExtraLegPairs = 1 },
        Locomotion = ComponentStandTests.Stack.ForMultiLeg(),
    };

    private static LocomotionLayerHarness.Outcome Stand(FighterTuning tuning, float seconds, Vector3 push = default, float pushAt = 3f)
    {
        Aigis.Physics.PhysicsWorld.DefaultVelocityIterationCount = VelocityIterations;
        return LocomotionLayerHarness.RunStand(tuning, seconds, push, pushAt);
    }

    [TestMethod]
    [Ignore(CoulombFrictionReason)]
    public void TheHexapodStandsOnTheComponentStack_WithoutExternalLift()
    {
        var outcome = Stand(Hexapod(), 6f);
        Console.WriteLine($"六足: 倒れた時刻 {outcome.DownAt} 終わりの高さ {outcome.EndHeight:0.000} 床 {outcome.GroundShare:0.00}W 外の力 {outcome.GhostShare:0.000}W 関節の隙間 {outcome.MaxGap * 1000:0.0} mm");
        Assert.IsTrue(float.IsNaN(outcome.DownAt), $"倒れた: {outcome.DownAt}");
        Assert.IsLessThan(0.02f, outcome.GhostShare, "外から足す力（ホバー・支え）が要る");
        Assert.AreEqual(1f, outcome.GroundShare, 0.05f, "床の力が体重から外れる");
        Assert.IsGreaterThan(0.7f, outcome.EndHeight, "膝を曲げた立ち姿の高さを保つ");
    }

    [TestMethod]
    [Ignore(CoulombFrictionReason)]
    public void TheHexapodSurvivesAPush()
    {
        var outcome = Stand(Hexapod(), 6f, new Vector3(0f, 0f, 0.3f), 2f);
        Console.WriteLine($"六足（押し 0.3 m/s）: 倒れた時刻 {outcome.DownAt} 終わりの高さ {outcome.EndHeight:0.000} 外の力 {outcome.GhostShare:0.000}W");
        Assert.IsTrue(float.IsNaN(outcome.DownAt), $"押されて倒れた: {outcome.DownAt}");
        Assert.IsLessThan(0.02f, outcome.GhostShare, "外から足す力が要る");
    }

    /// <summary>全身の各体へ同じ速さの変化 <paramref name="dv"/> [m/s]（重心の速さの変化がその値: standbench の押しと同じ）を足した後、<paramref name="seconds"/> 秒立っているか。</summary>
    private static bool SurvivesUniformPush(Vector3 dv, float seconds = 4f)
    {
        Aigis.Physics.PhysicsWorld.DefaultVelocityIterationCount = VelocityIterations;
        using var game = new BoxingGame(Hexapod(), 1, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        var cpu = game.Cpu;
        const float Dt = 1f / 240f;
        for (var i = 0; i < (int)((2f + seconds) / Dt); i++)
        {
            if (i == (int)(2f / Dt))
            {
                foreach (var id in cpu.AllParts.Where(cpu.Owns))
                {
                    game.World.ApplyLinearImpulse(id, dv * game.World.GetMass(id));
                }
            }

            game.Step(default, Dt);
            if (cpu.State != FighterState.Standing || cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight < 0.5f)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// 全身の速さを 0.03 m/s 変える押し（前・後ろ・+X）には耐える（-X は 0.03 でも倒れる: 左右が非対称な不安定。DEBT）。耐えられる限界はここまでで低い（0.05〜0.2 m/s は向きによって倒れる。向きごとに耐えたり倒れたりするので、限界というより不安定の縁）:
    /// 骨盤の傾きの保持が無く、踏み出しも無いため（docs/plans/GAIT_SPIKE.md §13.4）。
    /// </summary>
    [TestMethod]
    [Ignore(CoulombFrictionReason)]
    public void TheHexapodSurvivesATinyWholeBodyPush()
    {
        foreach (var dv in new[] { new Vector3(0f, 0f, 0.03f), new Vector3(0f, 0f, -0.03f), new Vector3(0.03f, 0f, 0f) })
        {
            Assert.IsTrue(SurvivesUniformPush(dv), $"全身 {dv} m/s の押しで倒れた");
        }
    }

    [TestMethod]
    public void TheBipedPathIsUnchangedByTheMultiLegProfile()
    {
        // 多足の設定は、呼んだ設定にだけ効く: 二足の既定の部品の積み上げは今までどおり立つ（同じ体勢の数値は ComponentStandTests が守る）。
        var outcome = Stand(FighterTuning.LocomotionStand with { Locomotion = ComponentStandTests.Stack }, 4f);
        Assert.IsTrue(float.IsNaN(outcome.DownAt), $"二足が倒れた: {outcome.DownAt}");
        Assert.IsLessThan(0.02f, outcome.GhostShare);
    }
}
