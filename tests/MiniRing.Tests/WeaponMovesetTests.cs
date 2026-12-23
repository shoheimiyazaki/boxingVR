using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>武器カタログの種類ごとの技（docs/WEAPON_CATALOG.md「種類ごとの技」）: 表の抜け・重なりが無く、どの武器の教科書も作れて、種類の技がそこに入る。</summary>
[TestClass]
public sealed class WeaponMovesetTests
{
    [TestMethod]
    public void EveryFamilyWeaponExistsOnceAndEveryMoveIsNamedAndUsed()
    {
        var weapons = WeaponMovesets.Families.Values.SelectMany(f => f.Weapons).ToList();
        Assert.AreEqual(weapons.Count, weapons.Distinct().Count(), "1 本の武器は 1 つの種類だけ");
        foreach (var id in weapons)
        {
            Assert.IsNotNull(WeaponLibrary.Get(id), id);
        }

        var used = WeaponMovesets.Families.Values.SelectMany(f => f.Moves.Keys).Distinct().Order(StringComparer.Ordinal).ToList();
        CollectionAssert.AreEqual(WeaponMovesets.Names.Keys.Order(StringComparer.Ordinal).ToList(), used, "名前のある技 = どこかの種類が使う技");
    }

    /// <summary>種類の技（竹刀は新しい技を持たず、組み込みの型を竹刀に合わせた物だけ）は、その武器の教科書に重み > 0 で入り、経路のファイルが読める。種類が違えば技の組も違う（単調にならない）。</summary>
    [TestMethod]
    public void EveryCatalogTextbookCarriesItsFamilyMoves()
    {
        foreach (var family in WeaponMovesets.Families.Values)
        {
            Assert.IsGreaterThanOrEqualTo(4, family.Moves.Count + family.Base.Count, $"{family.Ja}: 新しい技と残した型で 4 つ以上の手を持つ");
            foreach (var id in family.Weapons)
            {
                var style = WeaponCatalog.Textbook(WeaponLibrary.Get(id).Kind);
                foreach (var move in family.Moves.Keys)
                {
                    Assert.IsNotNull(WeaponMovesets.Move(move), move);
                    Assert.IsGreaterThan(0f, style.TechniqueWeights!.GetValueOrDefault(move), $"{id}: {move}");
                }
            }
        }

        var sets = WeaponMovesets.Families.Values.Select(f => string.Join(',', f.Moves.Keys.Order(StringComparer.Ordinal))).ToList();
        Assert.AreEqual(sets.Count, sets.Distinct().Count(), "同じ技の組の種類は無い");
    }
}
