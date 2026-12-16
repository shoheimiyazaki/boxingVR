using System.Numerics;
using System.Text.Json;
using MiniRing.Characters;
using MiniRing.Diagnostics;
using MiniRing.Studio;

namespace MiniRing.Tests;

/// <summary>スタジオのファイターカード: 階級の表が団体のファイルと一致する・基礎性能が体から出る・画面に収まる。</summary>
[TestClass]
public sealed class StudioCardTests
{
    [TestMethod]
    public void WeightClassesMatchTheIvfFile()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "games", "MiniRing.Arena", "Orgs", "ivf.json"))) { dir = Path.GetDirectoryName(dir); }
        Assert.IsNotNull(dir, "ivf.json not found above the test folder");
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "games", "MiniRing.Arena", "Orgs", "ivf.json")),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var divisions = doc.RootElement.GetProperty("divisions").EnumerateArray().ToArray();
        Assert.AreEqual(divisions.Length, WeightClasses.All.Count);
        for (var i = 0; i < divisions.Length; i++)
        {
            var limit = divisions[i].GetProperty("limitKg");
            Assert.AreEqual(limit.ValueKind == JsonValueKind.Null ? null : (float?)limit.GetSingle(), WeightClasses.All[i].LimitKg, $"division {i}");
        }
    }

    [TestMethod]
    public void ClassLookupUsesTheLimitInclusively()
    {
        Assert.AreEqual(0, WeightClasses.IndexOf(61.2f));
        Assert.AreEqual(1, WeightClasses.IndexOf(61.3f));
        Assert.AreEqual(4, WeightClasses.IndexOf(200f));
        Assert.AreEqual(4.3f, WeightClasses.KgToNextClass(68.3f)!.Value, 0.01f);
        Assert.IsNull(WeightClasses.KgToNextClass(120f));
    }

    [TestMethod]
    public void BarsAndRulerStayInRange()
    {
        Assert.AreEqual(0.5f, FighterCard.BarFraction(100f), 1e-4f);
        Assert.AreEqual(1f, FighterCard.BarFraction(999f));
        Assert.AreEqual(0f, FighterCard.BarFraction(-5f));
        foreach (var kg in new[] { 30f, 61.2f, 66f, 72.6f, 85f, 130f, 300f })
        {
            Assert.IsTrue(FighterCard.ClassFraction(kg) is >= 0f and <= 1f, $"{kg}");
        }
        Assert.IsTrue(FighterCard.NameSize("マーカス・\"ザ・ハンマー\"・ブルックス") < FighterCard.NameSize("迅"));
    }

    [TestMethod]
    public void StatsGrowWithTheBodyAndStandardIsHundred()
    {
        var standard = CharacterRoster.All.First(c => c.Build.Height == 1f && c.Build.Arms == 1f && c.Build.Legs == 1f && c.Build.Muscle == 1f);
        var big = standard with { Build = standard.Build with { Height = 1.1f, Muscle = 1.1f } };
        using var gs = new BoxingGame(seed: 1, corners: CharacterBout.For(standard, CharacterRoster.All.First(c => c.Id != standard.Id), 1));
        using var gb = new BoxingGame(seed: 1, corners: CharacterBout.For(big, CharacterRoster.All.First(c => c.Id != standard.Id), 1));
        var s = BaseStats.Of(gs.Player);
        var b = BaseStats.Of(gb.Player);
        Assert.AreEqual(100f, s.Power, 0.5f);
        Assert.AreEqual(100f, s.Reach, 0.5f);
        Assert.IsTrue(b.Power > s.Power && b.Legs > s.Legs && b.Reach > s.Reach && b.Stamina > s.Stamina);
        Assert.IsTrue(gb.Player.TotalMass > gs.Player.TotalMass);
    }

    [TestMethod]
    public void CardFitsInsideTheWindow()
    {
        var model = new CardModel("マーカス・\"ザ・ハンマー\"・ブルックス", "武器を持つ", 137.2f, 198, new BaseStats(166, 186, 123, 186, 0.8f), "追加なし");
        foreach (var screen in new[] { new Vector2(1280, 720), new Vector2(960, 540) })
        {
            var (shapes, texts) = FighterCard.Build(model, screen);
            foreach (var s in shapes)
            {
                Assert.IsTrue(s.CenterPixels.X - (s.SizePixels.X / 2f) >= -0.5f && s.CenterPixels.X + (s.SizePixels.X / 2f) <= screen.X + 0.5f, "shape X");
                Assert.IsTrue(s.CenterPixels.Y - (s.SizePixels.Y / 2f) >= -0.5f && s.CenterPixels.Y + (s.SizePixels.Y / 2f) <= FighterCard.Height + FighterCard.Margin + 0.5f, "shape Y");
            }
            Assert.IsTrue(texts.Any(t => t.Text == "137.2") && texts.Any(t => t.Text == "ヘビー級"));
            Assert.IsFalse(texts.Any(t => t.Text.StartsWith("体質", StringComparison.Ordinal)), "default condition is hidden");
        }
    }
}
