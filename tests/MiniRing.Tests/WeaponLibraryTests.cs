using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>武器カタログ（<see cref="WeaponLibrary"/>）: どのファイルも武器として通り、振り方の教科書があり、名簿のファイルの名前と行き来できる。</summary>
[TestClass]
public class WeaponLibraryTests
{
    [TestMethod]
    public void EveryCatalogWeaponLoadsAndHasABotTextbook()
    {
        Assert.IsTrue(WeaponLibrary.Ids.Count >= 100, $"{WeaponLibrary.Ids.Count} 本");
        foreach (var id in WeaponLibrary.Ids)
        {
            var w = WeaponLibrary.Get(id); // 形・材質・握りの検査はここで通る
            Assert.IsTrue(WeaponCatalog.HasBot(w.Kind), $"{id} の振り方の教科書がありません");
            Assert.AreEqual(w.Kind, CharacterRoster.ParseWeaponName(CharacterFile.WeaponName(w.Kind)), id);
        }
    }

    [TestMethod]
    public void EveryCatalogWeaponHasItsOwnName()
        => Assert.AreEqual(WeaponLibrary.Ids.Count, WeaponLibrary.Ids.Select(id => WeaponLibrary.Get(id).Name).Distinct().Count());

    [TestMethod]
    public void AnUnknownCatalogWeaponIsRefused()
        => Assert.ThrowsExactly<InvalidDataException>(() => CharacterRoster.ParseWeaponName("catalog:no-such-weapon"));
}
