using MiniRing.Arena;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>
/// 予備動作の読みの監査（<c>forecastaudit</c>、docs/WEAPON_DEFENSE.md §20）: 読むだけの道具なので、付けても試合はビット単位で同じ（§1.6）。
/// 受けた打ちは、読みの時間の順（予備動作の読み ≥ 今の読み、のときだけ「予備動作で早く読めた」）で分けられる。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class ForecastAuditTests
{
    [TestMethod]
    public void TheAudit_DoesNotChangeTheBout_AndSortsEveryBlowTaken()
    {
        var jin = CharacterRoster.Get("jin");
        var konrad = CharacterRoster.Get("konrad");
        var plain = RosterLeague.RunBout(jin, konrad, 101, 6f, referee: true);

        var (blows, reads, audited) = ForecastAudit.Audit(jin, konrad, 101, 6f, strikeSpeed: 10f);

        Assert.AreEqual(plain.Checksum, audited.Checksum, "監査は読むだけ: 試合の終わりの状態が同じ");
        Assert.AreEqual(plain.RedTally.TakenPoints, audited.RedTally.TakenPoints);
        Assert.AreEqual(6f * 60f, reads.Steps, 1f, "試合の 1 歩（1/60 s）に 1 つの読み");
        Assert.IsTrue(reads.Plain > 0 && reads.Forecast >= reads.Plain * 0.5f, $"刀どうしなら脅威を読む歩がある（今 {reads.Plain}・予備動作 {reads.Forecast}）");
        Assert.IsTrue(reads.Swing <= reads.Forecast, "振りかぶりの読みは予備動作の読みの一部");
        foreach (var blow in blows)
        {
            Assert.AreEqual(blow.LeadForecast < 0f && blow.LeadPlain < 0f ? "unread" : blow.LeadForecast > blow.LeadPlain + 0.05f ? "windup" : "motion", blow.Class);
        }
    }
}
