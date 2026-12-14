using System.Text.Json;
using MiniRing.Bots;

namespace MiniRing.Tests;

[TestClass]
public sealed class ComboNameTests
{
    [TestMethod]
    public void DefaultCombosRoundTripFromMoveNames()
    {
        var names = PunchBook.Names.ToDictionary(pair => pair.Value, pair => pair.Key);
        foreach (var combo in Combo.All)
        {
            var json = JsonSerializer.Serialize(new { combo.Name, Steps = combo.Steps.Select(step => names[step]), combo.Gap });
            var parsed = JsonSerializer.Deserialize<Combo>(json)!;
            var constructed = Combo.FromNames(combo.Name, combo.Steps.Select(step => names[step]), combo.Gap);
            Assert.AreEqual(combo.Name, parsed.Name);
            Assert.AreEqual(combo.Gap, parsed.Gap);
            CollectionAssert.AreEqual(combo.Steps.ToArray(), parsed.Steps.ToArray());
            CollectionAssert.AreEqual(combo.Steps.ToArray(), constructed.Steps.ToArray());
        }
    }

    [TestMethod]
    public void UnknownNamesAreRejectedAndNumericStepsStillWork()
    {
        Assert.ThrowsExactly<JsonException>(() => JsonSerializer.Deserialize<Combo>("{\"Name\":\"bad\",\"Steps\":[\"unknown\"]}"));
        Assert.ThrowsExactly<ArgumentException>(() => Combo.FromNames("bad", ["unknown"]));
        var combo = JsonSerializer.Deserialize<Combo>("{\"Name\":\"one\",\"Steps\":[0]}")!;
        Assert.AreEqual(Technique.Jab, combo.Steps[0]);
    }
}
