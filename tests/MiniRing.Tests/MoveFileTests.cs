using MiniRing.Bots;
using MiniRing.Motion;

namespace MiniRing.Tests;

[TestClass]
public sealed class MoveFileTests
{
    [TestMethod]
    public void PunchesRoundTrip()
    {
        var path = Path.GetTempFileName();
        try
        {
            foreach (var technique in Enum.GetValues<Technique>())
            {
                var punch = PunchBook.Default.MoveOf(technique);
                new MoveFile { Id = technique.ToString().ToLowerInvariant(), Kind = "punch", Punch = punch }.Save(path);
                Assert.AreEqual(punch.ToSpec(), MoveFile.Load(path).Punch!.ToSpec());
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void RejectsUnknownAndOutOfRange()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "{\"id\":\"jab\",\"kind\":\"punch\",\"punch\":{},\"unknown\":1}");
            StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => MoveFile.Load(path)).Message, "unknown");
            var move = new MoveFile { Id = "jab", Kind = "punch", Punch = PunchBook.Default.Jab with { Lateral = 5 } };
            Assert.ThrowsExactly<InvalidDataException>(move.Validate);
        }
        finally
        {
            File.Delete(path);
        }
    }
}

