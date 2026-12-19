using MiniRing.Arena;
using MiniRing.Motion;

namespace MiniRing.Tests;

/// <summary>
/// 試し斬りの <c>--tune-set</c>（docs/TAMESHIGIRI.md §6）: 型の値の一部だけを置き換え、残りは名簿の値のまま。範囲外や知らない名前は弾く（壊れた型で振らない）。
/// </summary>
[TestClass]
public sealed class TameshigiriTuneSetTests
{
    [TestMethod]
    public void TuneSet_ReplacesOnlyTheNamedValues()
    {
        var start = new FormTune(Tempo: 1.2f, Twist: 0.8f, Lift: 0.05f, Reach: -0.25f);
        var tune = TameshigiriLab.Overridden(start, "Lift=0.18, reach=-0.30");
        Assert.AreEqual(start with { Lift = 0.18f, Reach = -0.30f }, tune);
        Assert.AreSame(start, TameshigiriLab.Overridden(start, null)); // 無ければ名簿の値のまま
    }

    [TestMethod]
    public void TuneSet_RejectsUnknownNamesAndOutOfRangeValues()
    {
        Assert.ThrowsExactly<ArgumentException>(() => TameshigiriLab.Overridden(FormTune.Identity, "Power=2"));
        Assert.ThrowsExactly<ArgumentException>(() => TameshigiriLab.Overridden(FormTune.Identity, "Lift"));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => TameshigiriLab.Overridden(FormTune.Identity, "Lift=0.9"));
    }
}
