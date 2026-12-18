using MiniRing.Bots;

namespace MiniRing.Tests;

[TestClass]
public sealed class ComboMoveJsonTests
{
    [TestMethod]
    public void ComboNamesIgnoreCaseAndErrorsIdentifyValueAndIndex()
    {
        var combo = System.Text.Json.JsonSerializer.Deserialize<Combo>("{\"Name\":\"test\",\"Steps\":[\"JaB\",\"CROSS\"]}")!;
        CollectionAssert.AreEqual(new[] { Technique.Jab, Technique.Cross }, combo.Steps.ToArray());
        foreach (var value in new[] { "\"unknown\"", "999" })
        {
            var error = Assert.ThrowsExactly<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize<Combo>("{\"Name\":\"test\",\"Steps\":[\"jab\"," + value + "]}"));
            StringAssert.Contains(error.Message, value);
            StringAssert.Contains(error.Message, "steps[1]");
        }
    }

}
