using System.Numerics;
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
    public void CutArtery_SpraysDrops_AndTheBloodGathersOnTheBodyAndFloor()
    {
        using var game = WeaponDrills.StillMatch();
        BleedWound.CutArtery(game.Cpu, game.Cpu.Parts.LeftUpperArm, 1f);
        Run(game, 3f);
        Assert.IsTrue(game.Spill.Count > 0 || game.Spill.WetCells > 0, "切れた動脈から血が出ている（空中の血か体の表面の血）");
        Run(game, 12f);
        // 濡れた血は、床では溜まり（乾くまで描く）、体では濡れたセルとして残る。乾いて染みに焼き付くのは後（DryingSeconds）。
        Assert.IsTrue(game.Spill.WetArea > 0f || game.Spill.StainCoverage > 0L, "出血が続けば床に血の溜まりができる");
    }

    [TestMethod]
    public void WeakBleeding_WetsTheBodySurfaceInsteadOfFlying()
    {
        // 勢いの無い出血（静脈・毛細血管の染み出し）は、傷の口の縁を越えられず、体の面を濡らす（体表の血）。
        using var game = WeaponDrills.StillMatch();
        BleedWound.CutArtery(game.Cpu, game.Cpu.Parts.LeftUpperArm, 0.05f);
        Run(game, 6f);
        Assert.IsTrue(game.Spill.WetCells > 0, "弱い出血は傷の周りの面を濡らす");
    }

    /// <summary>
    /// 1 回の打撃で削れた 40 セルの血は、セルごとの粒でなく、つながった数本の舌になって飛び、切れても少数の塊のまま。量は変わらない
    /// （2026-12-27、ユーザーの指摘「粒状にたくさんあるのが気になる」）。
    /// </summary>
    [TestMethod]
    public void TheSplashOfAHit_FliesAsAFewConnectedTongues_NotAsADropPerCell()
    {
        const int cells = 40;
        const float each = 3e-7f;
        var spill = new BloodSpill();
        spill.Place(Vector3.Zero, 5.3f, 0f);
        for (var i = 0; i < cells; i++)
        {
            var scatter = new Vector3(MathF.Sin(i), MathF.Cos(i * 1.7f), MathF.Sin(i * 2.3f));
            spill.Splash(new Vector3(0f, 1.2f, 0f) + (scatter * 0.02f), new Vector3(2f, 0.5f, 0f) + scatter, each);
        }

        var most = 0;
        for (var t = 0f; t < 0.3f; t += 1f / 240f)
        {
            spill.Step([], 1f / 240f);
            most = Math.Max(most, spill.AirbornePieces);
        }

        Assert.AreEqual(cells * each * spill.Look.SplashScale, spill.AirborneVolume, 1e-9f, "まとめても量は変わらない");
        Assert.IsTrue(most is >= 2 and <= cells / 2, $"離れて見える塊は、削れたセルの数よりずっと少ない（最大 {most}）");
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

    [TestMethod]
    public void ABladeThatCutsFlesh_CastsBloodThatLandsOnTheFloor()
    {
        var spill = new BloodSpill();
        spill.Place(System.Numerics.Vector3.Zero, 5.3f, 0f);
        var cut = new WeaponHitEvent(null!, null!, BodyPartKind.Chest, default, new System.Numerics.Vector3(0f, 1.2f, 0f), 20, 8f, 5f, 0f, 15f, Swing: new System.Numerics.Vector3(8f, 0f, 0f));
        spill.Step([], [cut], Step);
        Assert.AreEqual(1, spill.CastOffs, "肉を断った当たりは刃から血を飛ばす");
        for (var t = 0f; t < 1.5f; t += Step)
        {
            spill.Step([], [], Step);
        }

        Assert.IsTrue(spill.WetArea > 0f || spill.StainCoverage > 0L, "飛んだ血は床に跡（濡れた溜まり、乾けば染み）を残す");
        Assert.AreEqual(0, spill.Count, "1.5 秒で全部落ちた");
    }

    [TestMethod]
    public void ABlowThatCutsNothing_CastsNoBlood()
    {
        var spill = new BloodSpill();
        spill.Place(System.Numerics.Vector3.Zero, 5.3f, 0f);
        var block = new WeaponHitEvent(null!, null!, BodyPartKind.Forearm, default, new System.Numerics.Vector3(0f, 1.2f, 0f), 0, 8f, 5f, 0f, 3f, Swing: new System.Numerics.Vector3(8f, 0f, 0f));
        spill.Step([], [block], Step);
        Assert.AreEqual(0, spill.CastOffs, "肉を断っていない当たり（受け）は血を飛ばさない");
        Assert.AreEqual(0, spill.Count);
    }

    private static void Run(BoxingGame game, float seconds)
    {
        for (var t = 0f; t < seconds; t += Step)
        {
            game.Step(default, Step);
        }
    }
}
