using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>
/// 起動の暖機（<see cref="GameWarmup"/>）の試合が、温めたい道を本当に通ること。暖機の失敗は試合を止めずに標準エラーへ出るだけなので、
/// 通らなくなっても遊んでいて「最初に受ける・撃つ瞬間だけ引っかかる」としか見えない（docs/PERFORMANCE.md §16 の 10）。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class GameWarmupTests
{
    private const float Dt = 1f / 60f;

    [TestMethod]
    public void TheArmedMatch_HasEveryRosterWeapon_AndTheBladesMeet()
    {
        using var game = GameWarmup.ArmedRosterMatch();
        var held = game.AllFighters.Select(f => game.WeaponOf(f)?.Kind).ToHashSet();
        foreach (var weapon in CharacterRoster.All.Select(c => c.Weapon).OfType<Weapons.WeaponKind>().Distinct())
        {
            Assert.IsTrue(held.Contains(weapon), $"名簿の武器 {weapon} が暖機の試合に無い");
        }

        var met = 0;
        for (var i = 0; i < GameWarmup.ArmedFrames && met == 0; i++)
        {
            game.Step(default, Dt);
            met += game.PlasmaClashes.Count
                + game.RecentContacts.Count(c => c.Pair is Audio.ContactPair.MetalMetal or Audio.ContactPair.MetalWood or Audio.ContactPair.WoodWood);
        }

        Assert.IsTrue(met > 0, "武器で受ける所まで進まない");
    }

    [TestMethod]
    public void TheGunMatch_FiresShots()
    {
        using var game = GameWarmup.GunMatch();
        var shots = 0;
        for (var i = 0; i < GameWarmup.GunFrames && shots == 0; i++)
        {
            game.Step(default, Dt);
            shots += game.Shots.Count;
        }

        Assert.IsTrue(shots > 0, "拳銃の試合で 1 発も撃たない");
    }
}
