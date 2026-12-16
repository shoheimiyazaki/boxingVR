using System.Globalization;
using MiniRing.Bots;
using MiniRing.Highlights;

namespace MiniRing.Tests;

/// <summary>調べ物: 面白さの床の 6 試合が下がったとき、標準 3 組 × 種 1〜16 の 48 試合で本当に下がったかを見る。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class ExcitementWideProbe
{
    [TestMethod]
    [DataRow("champion", "swarmer", 1)]
    [DataRow("champion", "swarmer", 9)]
    [DataRow("slugger", "outboxer", 1)]
    [DataRow("slugger", "outboxer", 9)]
    [DataRow("counter", "jabber", 1)]
    [DataRow("counter", "jabber", 9)]
    public void Measure(string red, string blue, int from)
    {
        for (var seed = from; seed < from + 8; seed++)
        {
            var s = ExcitementRun.Bout(Contender.Named(red), Contender.Named(blue), seed, 67.14f).Summarize();
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"PROBE {red}-{blue} seed {seed} score {s.Score:F1} pacing {s.Pacing:F2} kd {s.Count(HighlightKind.Knockdown)} ex {s.Count(HighlightKind.Exchange)}"));
        }
    }
}
