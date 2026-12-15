using System.Text.Json.Nodes;
using MiniRing.Arena.Hall;
using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 殿堂で磨く武器の教育の遺伝子（docs/plans/LADDER_PLAN.md の L2）: 教科書の値は範囲の内側にあって行き来で変わらず、範囲の端の値も教科書の検査を通り、
/// 書き出す差分は親の教育のほかの鍵を残す。体・材料には触れない（教育の鍵だけ）。
/// </summary>
[TestClass]
public sealed class HallGenomeTests
{
    [TestMethod]
    public void Textbook_RoundTrips_ThroughTheGenome()
    {
        var genome = new HallGenome(WeaponKind.Katana);
        var textbook = WeaponCatalog.Textbook(WeaponKind.Katana);
        var x = genome.Encode(textbook);
        var off = genome.FormNames.Select((n, i) => (n, i)).Where(p => textbook.TechniqueWeights?.GetValueOrDefault(p.n, 1f) == 0f).Select(p => p.i).ToHashSet();
        Assert.IsTrue(x.Where((_, i) => !off.Contains(i)).All(v => v is > 0d and < 1d), "every textbook value sits strictly inside its range: " + genome.Describe(x));
        Assert.IsTrue(off.All(i => x[i] == 0d), "a form the textbook turns off (weight 0) sits at the low end, which decodes to 0 again");
        var resolved = WeaponEducation.Resolve(WeaponKind.Katana, genome.Decode(x))!;
        Assert.AreEqual(textbook.Rest, resolved.Rest, 1e-3f);
        Assert.AreEqual(textbook.Defense.ThreatSpeed, resolved.Defense.ThreatSpeed, 1e-3f);
        Assert.AreEqual(0.5f, resolved.TechniqueWeights!["flow-kote-men"], 1e-3f);
        Assert.AreEqual(1f, resolved.TechniqueWeights!["flow-men"], 1e-3f, "a form the textbook does not weight is 1");
        Assert.AreEqual(0f, resolved.TechniqueWeights!["flow-kubi-giri"]);
    }

    [TestMethod]
    public void BothEndsOfEveryRange_PassTheTextbookValidation()
    {
        var genome = new HallGenome(WeaponKind.Katana);
        foreach (var end in new[] { 0d, 1d })
        {
            var style = WeaponEducation.Resolve(WeaponKind.Katana, genome.Decode([.. Enumerable.Repeat(end, genome.Dimension)]));
            Assert.IsNotNull(style);
        }
    }

    [TestMethod]
    public void Overlay_KeepsTheParentsOtherKeys_AndReplacesOnlyTheGenes()
    {
        var genome = new HallGenome(WeaponKind.Katana);
        var parent = new JsonObject { ["AutoAim"] = true, ["Defense"] = new JsonObject { ["Counter"] = false, ["Margin"] = 0.2 } };
        var overlay = HallGenome.Overlay(parent, genome.Decode([.. Enumerable.Repeat(0.5d, genome.Dimension)]));
        Assert.IsTrue(overlay["AutoAim"]!.GetValue<bool>());
        Assert.IsFalse(overlay["Defense"]!["Counter"]!.GetValue<bool>(), "a defense key outside the genome stays as the parent had it");
        Assert.AreNotEqual(0.2, overlay["Defense"]!["Margin"]!.GetValue<double>());
        Assert.AreEqual(0.2, parent["Defense"]!["Margin"]!.GetValue<double>(), "the parent is not changed");
        Assert.IsNotNull(WeaponEducation.Resolve(WeaponKind.Katana, overlay));
    }
}
