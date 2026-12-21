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
            // 武器を失って拳のボットに替わった後の打ちは "disarmed"（剣士の守りの読みの外。ForecastAudit.Blow.Class）。2026-12-20（足の追従の枝）: 種 101 の 6 秒で刀を落とした打ちが出た。
            Assert.AreEqual(blow.State == "disarmed" ? "disarmed" : blow.LeadForecast < 0f && blow.LeadPlain < 0f ? "unread" : blow.LeadForecast > blow.LeadPlain + 0.05f ? "windup" : "motion", blow.Class);
        }
    }

    /// <summary>
    /// 打ちの競り（<see cref="MiniRing.Bots.SwordDefense.Race"/>）: 既定（切）では技の最中に守りへ移らず、入れた教育では相手の打ちが先に着くと読んだ技を捨てる。
    /// 案のファイルは教育だけが違う（docs/arena/cand/forecast）。
    /// </summary>
    [TestMethod]
    public void TheRace_ConcedesTechniques_OnlyWhenTheEducationTurnsItOn()
    {
        var root = RepoRoot();
        var sean = CharacterRoster.Get("sean");
        // 2026-12-19（体の版 150、手首のトルクの上限 20 → 30）: 種 102 の 1 試合では、相手の打ちの先着が変わって捨てる技が 0 になった。種を 4 つ（102〜105）見て、
        // 競りを入れた教育がどれかで捨てる（入れない教育は 1 つも捨てない）ことを見る（主張は「教育でだけ捨てる」で、1 つの種の 1 試合の数ではない）。
        var offFile = CharacterRoster.LoadFile(Path.Combine(root, "docs", "arena", "cand", "forecast", "jin-fc10"));
        var onFile = CharacterRoster.LoadFile(Path.Combine(root, "docs", "arena", "cand", "forecast", "jin-racefc"));
        var conceded = 0;
        var changed = false;
        foreach (var seed in new[] { 102, 103, 104, 105 })
        {
            var off = ForecastAudit.Audit(offFile, sean, seed, 20f, strikeSpeed: 10f);
            var on = ForecastAudit.Audit(onFile, sean, seed, 20f, strikeSpeed: 10f);
            Assert.AreEqual(0, off.Reads.Conceded, $"競りを入れなければ技は捨てない（種 {seed}）");
            conceded += on.Reads.Conceded;
            changed |= off.Outcome.Checksum != on.Outcome.Checksum;
        }

        Assert.IsTrue(conceded > 0, $"競りを入れると、相手が先に着く技を捨てる（{conceded}）");
        Assert.IsTrue(changed, "捨てた技の分、試合が変わる");
    }

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")) && Directory.Exists(Path.Combine(dir.FullName, "games")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("リポジトリの根が見つからない。");
    }
}
