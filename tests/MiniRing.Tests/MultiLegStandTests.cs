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
    public void TheHexapodSurvivesAPush()
    {
        var outcome = Stand(Hexapod(), 6f, new Vector3(0f, 0f, 0.3f), 2f);
        Console.WriteLine($"六足（押し 0.3 m/s）: 倒れた時刻 {outcome.DownAt} 終わりの高さ {outcome.EndHeight:0.000} 外の力 {outcome.GhostShare:0.000}W");
        Assert.IsTrue(float.IsNaN(outcome.DownAt), $"押されて倒れた: {outcome.DownAt}");
        Assert.IsLessThan(0.02f, outcome.GhostShare, "外から足す力が要る");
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
