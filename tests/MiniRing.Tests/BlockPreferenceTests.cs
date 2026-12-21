using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>武器の守りを受け・払いへ寄せる（docs/WEAPON_DEFENSE.md §21、LogicVersion 129）。種類で分けず、値（<c>BlockMargin</c>・<c>BlockStay</c>）と教科書で決まる。</summary>
[TestClass]
public sealed class BlockPreferenceTests
{
    [TestMethod]
    public void TheBladeTextbooks_ParryAndStep_AndValidate()
    {
        foreach (var kind in new[] { WeaponKind.Katana, WeaponKind.Longsword, WeaponKind.IronSword })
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
        // 受けを作るかは種しだい（2026-12-22、体の版 157 仮: 種 1〜24 のうち受けが 1 度でもあるのは今も前の体 34bd4443 も 11 種。種 1〜3 は今 0・0・0、前の体 1・0・0 で
        // 境の上にいただけ）。種 1〜6 を足して見る（今 0・0・0・8・1・13、前の体 1・0・0・34・0・2）。
        var total = 0;
        foreach (var seed in new[] { 1, 2, 3, 4, 5, 6 })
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

/// <summary>相手の刃の高さで効く構えの重み（<see cref="GuardStance.Weight(float, float)"/>、docs/WEAPON_DEFENSE.md §23）。</summary>
[TestClass]
public sealed class RaisedStanceTests
{
    [TestMethod]
    public void TheWeight_GrowsSmoothlyWithTheOpponentsBladeHeight_AndFallsWithDistance()
    {
        var stance = new GuardStance(Raise: 0.5f, Near: 1f, Far: 2f, HeightFrom: 0.2f, HeightTo: 0.8f);
        Assert.AreEqual(0f, stance.Weight(0.5f, 0.0f), 1e-6f, "刃が低ければ効かない");
        Assert.AreEqual(1f, stance.Weight(0.5f, 1.0f), 1e-6f, "刃が頭の上で近ければ全開");
        var previous = -1f;
        foreach (var h in new[] { 0.1f, 0.3f, 0.5f, 0.7f, 0.9f })
        {
            var w = stance.Weight(0.5f, h);
            Assert.IsTrue(w >= previous, "高いほど重い（連続・単調）");
            previous = w;
        }

        Assert.IsTrue(stance.Weight(1.5f, 1f) < stance.Weight(0.5f, 1f), "遠いほど軽い");
        Assert.AreEqual(new GuardStance(Raise: 0.5f, Near: 1f, Far: 2f).Weight(0.5f), new GuardStance(Raise: 0.5f, Near: 1f, Far: 2f).Weight(0.5f, 5f), "高さを見ない構えは距離だけ（旧）");
    }
}
