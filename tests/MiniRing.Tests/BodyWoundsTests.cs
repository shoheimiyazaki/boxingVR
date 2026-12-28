using System.Text.Json;
using Aigis.Physics.Voxels;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>勝ち抜きの大会の、試合をまたぐ欠損（<see cref="BodyWounds"/>）: 失ったセルと骨は戻らず、傷みと血は戻る。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class BodyWoundsTests
{
    private const float Dt = 1f / 60f;

    private static BoxingGame Match(BodyWounds? blue = null) => new(seed: 1, corners: new BoxingCorners("still", _ => new StandGuard(), _ => new StandGuard(),
        CpuWeapon: Weapons.WeaponKind.Katana, CpuTwoHanded: true) { CpuWounds = blue }, rules: MatchRules.Tv with { RoundSeconds = 30f });

    private static void Play(BoxingGame game, float seconds)
    {
        for (var t = 0f; t < seconds; t += Dt)
        {
            game.Step(default, Dt);
        }
    }

    /// <summary>1 試合目で <paramref name="hurt"/> を負い、治療して 2 試合目の始めの体を返す。</summary>
    private static BoxingGame NextBout(Action<BoxingGame, Fighter> hurt, out BodyWounds wounds)
    {
        using var first = Match();
        Play(first, 0.5f);
        hurt(first, first.Cpu);
        Play(first, 0.5f);
        wounds = first.WoundsOf(first.Cpu);
        return Match(wounds);
    }

    [TestMethod]
    public void AnUnhurtBody_CarriesNothing()
    {
        using var next = NextBout((_, _) => { }, out var wounds);
        Assert.AreEqual(0, wounds.LostCells);
        Assert.IsEmpty(wounds.Cuts);
        using var whole = Match();
        Play(next, 1f);
        Play(whole, 1f);
        Assert.AreEqual(whole.StateChecksum(), next.StateChecksum(), "欠損の無い体は、無傷の体と同じ試合になる");
    }

    [TestMethod]
    public void LostCellsStayLost_AndWornCellsHeal_AndTheWoundIsClosed()
    {
        using var next = NextBout((_, f) =>
        {
            BleedWound.CutArtery(f, f.Parts.LeftThigh, 0.6f);
            var chest = f.Voxels!.PartOf(f.Parts.Chest)!.Body.Grid;
            var tough = Enumerable.Range(0, chest.CellCount).First(i => chest.AtIndex(i) == BoxerAnatomy.Bone);
            chest.Bruise(tough, 0.5f);
        }, out var wounds);
        Assert.IsGreaterThan(0, wounds.LostCells);
        var f = next.Cpu;
        Assert.AreEqual(wounds.LostCells, next.WoundsOf(f).LostCells, "失ったセルは戻らない");
        Assert.IsTrue(f.Voxels!.Layers.All(p => Enumerable.Range(0, p.Body.Grid.CellCount).All(i => p.Body.Grid.AtIndex(i) == 0
            || p.Body.Grid.HealthAt(i) >= p.Body.Grid.Palette[p.Body.Grid.AtIndex(i)].Toughness)), "残ったセルの傷みは治っている");
        Play(next, 1f);
        Assert.AreEqual(0f, f.BleedRate, 1e-9f, "傷の口は止血してある");
        Assert.AreEqual(0f, f.BloodLoss, 1e-6f, "血は輸血で戻っている");
        BleedWound.CutArtery(f, f.Parts.RightThigh, 0.6f);
        Play(next, 0.3f);
        Assert.IsGreaterThan(0f, f.BleedRate, "新しい傷からは血が出る");
    }

    [TestMethod]
    public void ABrokenForearm_StaysBroken_AndCannotHoldTheWeapon()
    {
        using var next = NextBout((game, f) =>
        {
            var id = f.ForearmId(BoxingGame.WeaponHand);
            var part = f.Voxels!.PartOf(id)!;
            game.BreakBone(f, f.Voxels.BreakBent(id, new VoxelBreak(0, part.Body.Grid.Dimensions.X / 2, part.DistalHigh, 2f))!, 1f);
        }, out var wounds);
        Assert.HasCount(1, wounds.Cuts);
        Assert.AreEqual(0, wounds.LostCells, "折れて肉でぶら下がる先のセルは、失っていない");
        Assert.IsTrue(next.Cpu.ArmSevered(BoxingGame.WeaponHand));
        Assert.AreEqual((true, false), next.Fitness(next.Cpu), "立てるが、武器を持てない: 棄権");
        Play(next, 1f);
        Assert.IsTrue(next.Cpu.Voxels!.Fragments.Any(p => next.Cpu.HangsByFlesh(p.Body.BodyId)), "折れた先はぶら下がったまま");
    }

    [TestMethod]
    public void ALostSupportArm_IsGone_AndTheOtherHandHoldsTheWeapon()
    {
        using var next = NextBout((game, f) => GameWarmup.Sever(game, f, f.UpperArmId(BoxingGame.SupportHand), boneOnly: false), out var wounds);
        var cpu = next.Cpu;
        Assert.IsGreaterThan(0, wounds.LostCells);
        Assert.IsTrue(cpu.ArmSevered(BoxingGame.SupportHand));
        Assert.AreEqual((true, true), next.Fitness(cpu));
        Assert.IsTrue(cpu.Wields(BoxingGame.WeaponHand));
        Play(next, 2f);
        Assert.IsTrue(cpu.Wields(BoxingGame.WeaponHand), "片手で持ち続ける");
        Assert.AreEqual(FighterState.Standing, cpu.State);
        Assert.IsTrue(next.World.GetState(cpu.ForearmId(BoxingGame.SupportHand)).Position.Y < -50f, "落ちた腕は試合場に無い");
        Assert.AreEqual(wounds.LostCells, next.WoundsOf(cpu).LostCells, "次の試合へも同じ欠損を持ち越す");
    }

    [TestMethod]
    public void TheSameWounds_GiveTheSameBout_ThroughJson()
    {
        using var next = NextBout((game, f) => GameWarmup.Sever(game, f, f.UpperArmId(BoxingGame.SupportHand), boneOnly: false), out var wounds);
        using var again = Match(JsonSerializer.Deserialize<BodyWounds>(JsonSerializer.Serialize(wounds)));
        Play(next, 1f);
        Play(again, 1f);
        Assert.AreEqual(next.StateChecksum(), again.StateChecksum());
    }
}
