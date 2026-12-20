using MiniRing.Characters;
using MiniRing.Studio;

namespace MiniRing.Tests;

/// <summary>Studio の打ち手の姿勢の編集（pose 場面で A）: 構え・振りかぶり・切りつけの 3 つの姿勢を B で順に再生して切りつけ、測りに 1 回の結果が出る。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class StudioAttackEditTests
{
    private static void Pump(StudioGame studio, int ms)
    {
        var end = Environment.TickCount64 + ms;
        while (Environment.TickCount64 < end) { studio.Step(default, 1f / 60f); Thread.Sleep(5); }
    }

    [TestMethod]
    public void EditingTheAttacker_PlaysThreePosesAndMeasuresTheCut()
    {
        var root = Path.Combine(Path.GetTempPath(), "studio_attack_" + Guid.NewGuid().ToString("N"));
        var fighter = CharacterRoster.All.First(c => c.Weapon is not null);
        using var studio = new StudioGame(root, new ActivityLog(), fighter.Id, "pose");
        var deadline = Environment.TickCount64 + 30000;
        while (studio.PoseSceneNow is null && Environment.TickCount64 < deadline) { Pump(studio, 50); }
        Assert.IsNotNull(studio.PoseSceneNow, "pose 場面が読めた");

        studio.ToggleEditTarget();
        while (studio.PoseSceneNow is not { } p0 || p0.Meter.Tally.Shots != 0 || p0.Playing) { Pump(studio, 50); if (Environment.TickCount64 > deadline) { break; } }
        studio.SelectSlot(1);
        studio.SelectSlot(2);
        Pump(studio, 3000); // 立つ間合いへ歩く
        studio.AttackInput(true, false, 0);
        deadline = Environment.TickCount64 + 40000;
        var scene = studio.PoseSceneNow!;
        while (scene.Meter.Tally.Shots == 0 && Environment.TickCount64 < deadline) { Pump(studio, 100); }

        Assert.AreEqual(1, scene.Meter.Tally.Shots, "B 1 回で 3 つの姿勢を再生し、結果が 1 回出る");
        Assert.IsTrue(scene.Meter.LastPeakTip > 2f, $"切りつけの刃先の速さを測っている: {scene.Meter.LastPeakTip} m/s");
        Assert.IsTrue(File.Exists(Path.Combine(root, "attack_poses.txt")), "姿勢を保存した");
    }
}
