using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>武器の守りを受け・払いへ寄せる（docs/WEAPON_DEFENSE.md §21、LogicVersion 129）。種類で分けず、値（<c>BlockMargin</c>・<c>BlockStay</c>）と教科書で決まる。</summary>
[TestClass]
public sealed class BlockPreferenceTests
{
    [TestMethod]
    public void TheWeaponTextbooks_ParryAndStep_AndValidate()
    {
        foreach (var kind in new[] { WeaponKind.Katana, WeaponKind.Longsword, WeaponKind.IronSword, WeaponKind.WoodenClub, WeaponKind.Bat })
        {
            var defense = WeaponCatalog.Textbook(kind).Defense;
            Assert.AreEqual(DefenseMode.ParryAndStep, defense.Mode, $"{kind}: 受けと足で外すを併用する");
            Assert.IsTrue(defense.Reach, $"{kind}: 間に合う受けの置き所");
            Assert.IsTrue(defense.BlockMargin > 0f, $"{kind}: 外せる打ちでも余裕が小さければ刃を出す");
            _ = defense.Validated();
        }
    }

    [TestMethod]
    public void TheNewKnobs_AreRangeChecked_AndOldValuesMeanOld()
    {
        Assert.AreEqual(0f, new SwordDefense().BlockMargin, "既定 0 = 旧");
        Assert.AreEqual(0f, new SwordDefense().BlockStay, "既定 0 = 旧");
        Assert.Throws<ArgumentOutOfRangeException>(() => (new SwordDefense() with { BlockStay = 1.5f }).Validated());
        Assert.Throws<ArgumentOutOfRangeException>(() => (new SwordDefense() with { BlockMargin = -0.1f }).Validated());
    }

    [TestMethod]
    [TestCategory("slow")]
    public void ALongswordFighter_NowTriesToBlockWithTheBlade()
    {
        // 前の教科書（足と頭で外すだけ）では、ロングソードは受けの構えを 1 度も作らなかった。
        var total = 0;
        foreach (var seed in new[] { 1, 2, 3 })
        {
            using var game = new BoxingGame(seed: seed, corners: CharacterBout.For(CharacterRoster.Get("konrad"), CharacterRoster.Get("jin"), seed));
            for (var i = 0; i < 20 * 60; i++)
            {
                game.Step(default, 1f / 60f);
                if (game.Player.IsDead || game.Cpu.IsDead)
                {
                    break;
                }
            }

            if ((game.PlayerControl is DisarmedFallback d ? d.Armed : game.PlayerControl) is SwordsmanBot bot)
            {
                total += bot.Blocks;
            }
        }

        Assert.IsTrue(total > 0, "konrad（ロングソード）が刃で受ける試みを出す");
    }
}
