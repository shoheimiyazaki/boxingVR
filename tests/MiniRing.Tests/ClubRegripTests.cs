using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>こん棒の試合中の持ち替え（片手 ↔ 両手、2026-12-13、ラボの W6）。握りの物理（添える手の玉継手）が持ち替えを辿ること。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class ClubRegripTests
{
    private static void Play(BoxingGame game, float seconds)
    {
        for (var t = 0f; t < seconds; t += 1f / 60f)
        {
            game.Step(default, 1f / 60f);
        }
    }

    [TestMethod]
    public void AClubIsSwitchedFromOneHandToTwoHandsAndBack_AndStaysInTheHand()
    {
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("club", _ => new StandGuard(), _ => new StandGuard(), CpuWeapon: WeaponKind.WoodenClub, CpuTwoHanded: false, CpuWear: HandWear.None));
        Play(game, 1f);
        Assert.IsNull(game.Cpu.SupportOf(BoxingGame.WeaponHand), "starts in one hand");

        game.Regrip(game.Cpu, twoHanded: true);
        Play(game, 2f);
        Assert.AreEqual(BoxingGame.SupportHand, game.Cpu.SupportOf(BoxingGame.WeaponHand), "the free hand has reached the handle and gripped it");
        Assert.IsTrue(game.Cpu.Wields(BoxingGame.WeaponHand), "and the club is still in the main hand");

        game.Regrip(game.Cpu, twoHanded: true); // すでに両手: 何もしない
        game.Regrip(game.Cpu, twoHanded: false);
        Play(game, 1f);
        Assert.IsNull(game.Cpu.SupportOf(BoxingGame.WeaponHand), "back to one hand");
        Assert.IsTrue(game.Cpu.Wields(BoxingGame.WeaponHand), "the club is not dropped by the release");
    }

    [TestMethod]
    public void Regrip_NeedsAClubInTheMainHand()
    {
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("none", _ => new StandGuard(), _ => new StandGuard()));
        Assert.ThrowsExactly<InvalidOperationException>(() => game.Regrip(game.Cpu, twoHanded: true));
    }
}
