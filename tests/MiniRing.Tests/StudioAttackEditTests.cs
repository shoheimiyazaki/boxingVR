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

[TestClass]
[TestCategory("slow")]
public sealed class StudioDefaultAttackTests
{
    [TestMethod]
    public void TheDefaultAttacker_StopsAndStrikesOnB()
    {
        var root = Path.Combine(Path.GetTempPath(), "studio_attack_" + Guid.NewGuid().ToString("N"));
        var fighter = CharacterRoster.All.First(c => c.Weapon is not null);
        using var studio = new StudioGame(root, new ActivityLog(), fighter.Id, "pose");
        void Pump(int ms) { var end = Environment.TickCount64 + ms; while (Environment.TickCount64 < end) { studio.Step(default, 1f / 60f); Thread.Sleep(5); } }
        var deadline = Environment.TickCount64 + 30000;
        while (studio.SceneGame is null && Environment.TickCount64 < deadline) { Pump(50); }
        Pump(6000);
        var game = studio.SceneGame!;
        var before = game.Cpu.PelvisPosition;
        Pump(1000);
        Assert.IsTrue(System.Numerics.Vector3.Distance(before, game.Cpu.PelvisPosition) < 0.05f, "止まっている");
        studio.AttackInput(true, false, 0);
        Pump(4000);
        Assert.IsTrue(studio.AttackShots >= 1, $"B で打った（{studio.AttackShots} 回、間合い {System.Numerics.Vector3.Distance(game.Player.PelvisPosition, game.Cpu.PelvisPosition):0.00} m）");
    }
}

[TestClass]
[TestCategory("slow")]
public sealed class StudioPoseStepsTests
{
    private static int Steps(FighterTuning tuning)
    {
        var fighter = CharacterRoster.All.First(c => c.Weapon is not null);
        var scene = new StudioPoseScene(SwordPose.Default);
        var corners = new BoxingCorners("標的", _ => new StandGuard(), _ => scene, CpuWeapon: fighter.Weapon, PlayerWeapon: fighter.Weapon, CpuTwoHanded: true, PlayerTwoHanded: true);
        using var game = new BoxingGame(tuning: tuning, seed: 1, corners: corners);
        scene.Bind(game);
        var poses = new[] { SwordPose.FromAngles(new System.Numerics.Vector3(0.1f, 0.9f, 0.9f), 0f, 0.2f, 0f), SwordPose.FromAngles(new System.Numerics.Vector3(-0.3f, 0.3f, 0.2f), 1.5f, -0.5f, 0f), SwordPose.Default };
        for (var i = 0; i < 6 * 240; i++)
        {
            if (i % 480 == 0) { scene.SetPose(poses[(i / 480) % poses.Length]); }
            game.Step(default, 1f / 240f);
        }

        return game.Player.FootworkSteps;
    }

    [TestMethod]
    public void MovingTheHandTargets_DoesNotMakeThePosedFighterStep()
    {
        var normal = Steps(FighterTuning.Default);
        var planted = Steps(StudioGame.PoseTuning);
        Assert.AreEqual(0, planted, $"構えを作る間は足踏みしない（通常 {normal} 歩）");
    }
}
