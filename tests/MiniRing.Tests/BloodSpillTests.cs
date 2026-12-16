using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 傷口の血と床の染み（<see cref="BloodSpill"/>、描画だけ）: 体のモデルの出血の量から滴が出て床に染みが残ること、傷の無い体は何も残さないこと、
/// 血の見た目が試合の計算へ戻らないこと（滴を毎歩消しても、試合のチェックサムが同じ）。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class BloodSpillTests
{
    private const float Step = 1f / 60f;

    [TestMethod]
    public void UnhurtBodies_LeaveNoStain()
    {
        using var game = WeaponDrills.StillMatch();
        Run(game, 3f);
        Assert.AreEqual(0, game.Spill.Count, "傷の無い体から滴は出ない");
        Assert.AreEqual(0L, game.Spill.StainCoverage, "床に染みは無い");
        Assert.AreEqual(0, game.BuildDecals().Count, "染みの布は、何か落ちるまで描かない");
    }

    [TestMethod]
    public void CutArtery_SpraysDrops_AndTheStainGrowsOverTime()
    {
        using var game = WeaponDrills.StillMatch();
        BleedWound.CutArtery(game.Cpu, game.Cpu.Parts.LeftUpperArm, 1f);
        Run(game, 3f);
        var early = game.Spill.StainCoverage;
        Assert.IsTrue(game.Spill.Count > 0, "切れた動脈から滴が飛んでいる");
        Run(game, 5f);
        var late = game.Spill.StainCoverage;
        Assert.IsTrue(early > 0L, "3 秒で床に血が落ちている");
        Assert.IsTrue(late > early, $"出血が続けば染みは広がる（{early} → {late}）");
        Assert.AreEqual(1, game.BuildDecals().Count, "床の染みの布を 1 枚描く");
    }

    [TestMethod]
    public void TheBloodIsDrawingOnly_TheBoutIsTheSame()
    {
        using var plain = WeaponDrills.StillMatch();
        using var wiped = WeaponDrills.StillMatch();
        BleedWound.CutArtery(plain.Cpu, plain.Cpu.Parts.LeftUpperArm, 1f);
        BleedWound.CutArtery(wiped.Cpu, wiped.Cpu.Parts.LeftUpperArm, 1f);
        for (var t = 0f; t < 4f; t += Step)
        {
            plain.Step(default, Step);
            wiped.Step(default, Step);
            wiped.Spill.ClearDrops(); // 血の見た目の状態を毎歩捨てても
        }

        Assert.AreEqual(plain.StateChecksum(), wiped.StateChecksum(), "血の見た目は試合の計算に戻らない");
    }

    private static void Run(BoxingGame game, float seconds)
    {
        for (var t = 0f; t < seconds; t += Step)
        {
            game.Step(default, Step);
        }
    }
}
