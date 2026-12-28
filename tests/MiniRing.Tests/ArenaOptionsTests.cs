namespace MiniRing.Tests;

/// <summary>Arena のコマンドの引数の読み方（<see cref="Options"/>）。</summary>
[TestClass]
public sealed class ArenaOptionsTests
{
    [TestMethod]
    [DataRow("1,2,5", "1 2 5")]
    [DataRow("101-104", "101 102 103 104")]
    [DataRow("4-6,9", "4 5 6 9")]
    public void Seeds_AreAList_ARange_OrBoth(string text, string seeds) => Assert.AreEqual(seeds, string.Join(' ', Seeds(text)));

    [TestMethod]
    public void Seeds_FallBackWhenNotGiven() => Assert.AreEqual("7 8", string.Join(' ', Options.Parse([], "seeds").Seeds([7, 8])));

    [TestMethod]
    [DataRow("4-1")]
    [DataRow("1-2-3")]
    public void Seeds_RejectABrokenRange(string text) => Assert.ThrowsExactly<ArgumentException>(() => Seeds(text));

    [TestMethod]
    public void WriteOut_MakesTheFolder()
    {
        var root = Path.Combine(Path.GetTempPath(), "miniring-options-" + Guid.NewGuid().ToString("N"));
        try
        {
            var path = Path.Combine(root, "a", "b.md");
            Options.Parse(["--out", path], "out").WriteOut("結果");
            Assert.AreEqual("結果", File.ReadAllText(path));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private static int[] Seeds(string text) => [.. Options.Parse(["--seeds", text], "seeds").Seeds([])];
}
