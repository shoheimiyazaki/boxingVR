using System.Numerics;
using MiniRing.Attire;
using MiniRing.Characters;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>選手の服（docs/CLOTHING.md）: 描画だけで試合を変えない・体が壊れた所で裂ける・揺れる布が発散しない・場ごとに決まる。</summary>
[TestClass]
[TestCategory("slow")]
public class AttireTests
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    public void 服を着ても試合は1ビットも変わらない()
    {
        using var bare = Bout("jin", "konrad", dressed: false);
        using var dressed = Bout("jin", "konrad", dressed: true);
        for (var i = 0; i < 6 * 240; i++)
        {
            bare.Step(default, Dt);
            dressed.Step(default, Dt);
            if (i % 60 == 0)
            {
                Assert.AreEqual(bare.StateChecksum(), dressed.StateChecksum(), $"{i * Dt:0.00} s で服が試合に響いた");
            }
        }

        Assert.AreEqual(0, bare.Costumes.Count);
        Assert.AreEqual(2, dressed.Costumes.Count);
    }

    [TestMethod]
    public void 斬られると布が裂け_裂けた布は戻らず_揺れる布は飛び散らない()
    {
        using var game = Bout("jin", "konrad", dressed: true);
        var layers = game.AllFighters.SelectMany(f => f.Voxels!.Layers).Where(p => p.Cover is not null).ToArray();
        var before = layers.Sum(p => p.Cover!.Whole);
        Assert.IsTrue(before > 2000, $"布のセルが少ない: {before}");
        Assert.IsTrue(game.Panels.Count >= 2, "揺れる布が無い");
        var last = before;
        for (var i = 0; i < 10 * 240; i++)
        {
            game.Step(default, Dt);
            if (i % 120 != 0)
            {
                continue;
            }

            var whole = layers.Sum(p => p.Cover!.Whole);
            Assert.IsTrue(whole <= last, "裂けた布が戻った");
            last = whole;
            foreach (var (wearer, panel) in game.Panels)
            {
                foreach (var p in panel.Positions)
                {
                    Assert.IsTrue(float.IsFinite(p.X + p.Y + p.Z), "布が発散した");
                    Assert.IsTrue(panel.Whole == 0 || Vector3.Distance(p, wearer.PelvisPosition) < 4f, $"布が体から {Vector3.Distance(p, wearer.PelvisPosition):0.0} m 離れた");
                }
            }
        }

        Assert.IsTrue(last < before, "10 秒の斬り合いで布が 1 セルも裂けていない");
    }

    [TestMethod]
    public void 会場の見せ方が服の場を決め_多足の体と防具の人は着ない()
    {
        var wardrobe = Wardrobe.Shipped;
        foreach (var id in new[] { "station", "restaurant", "building", "demolition", "press-factory" })
        {
            Assert.IsTrue(StagingCatalog.For(id)?.Attire is { } occasion && wardrobe.Occasions.Contains(occasion), $"{id} の服の場が無い");
        }

        foreach (var person in wardrobe.People)
        {
            Assert.IsNotNull(CharacterRoster.Get(person), person);
        }

        using var game = Bout("jin", "galva", dressed: true);
        Assert.IsTrue(game.AllFighters[0].Voxels!.Layers.Any(p => p.Cover is not null));
        Assert.IsTrue(game.AllFighters[1].Voxels!.Layers.All(p => p.Cover is null), "多足の体に人の服を着せた");
    }

    [TestMethod]
    public void 同じ場の二人は違う服を着て_選び方は決定的()
    {
        var wardrobe = Wardrobe.Shipped;
        foreach (var occasion in wardrobe.Occasions)
        {
            var people = new[] { "誰か", "別の誰か", "もう一人" };
            var chosen = wardrobe.For(occasion, people).Select(c => c.Name).ToArray();
            Assert.AreEqual(3, chosen.Distinct().Count(), occasion);
            CollectionAssert.AreEqual(chosen, wardrobe.For(occasion, people).Select(c => c.Name).ToArray());
        }
    }

    [TestMethod]
    public void 書き間違えた衣装だんすは読み込みで断る()
    {
        Assert.ThrowsExactly<ArgumentException>(() => Wardrobe.FromJson("""{"costumes": {}, "occasions": {"x": ["無い服"]}, "people": {}}"""));
        Assert.ThrowsExactly<ArgumentException>(() => Wardrobe.FromJson("""{"costumes": {"a": {"Clothes": {"Shirt": "赤"}}}, "occasions": {"x": ["a"]}, "people": {}}"""));
        Assert.ThrowsExactly<ArgumentException>(() => Wardrobe.FromJson("""{"costumes": {"a": {"Panels": [{"Part": "Pelvis", "Length": 9, "Color": "#ffffff"}]}}, "occasions": {"x": ["a"]}, "people": {}}"""));
    }

    private static BoxingGame Bout(string red, string blue, bool dressed)
    {
        var corners = CharacterBout.For(CharacterRoster.Get(red), CharacterRoster.Get(blue), 1, referee: false);
        var game = new BoxingGame(null, 1, corners) { Occasion = "commute" };
        game.Dressed = dressed;
        return game;
    }
}
