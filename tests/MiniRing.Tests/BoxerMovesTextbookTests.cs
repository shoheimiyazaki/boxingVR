using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// ラボのボクサーの技（飛び込み・溜めない拳の後ろ足の蹴り・回避しながらの返し）を教科書の既定に入れた（2026-12-11、ユーザーの判断）。
/// 値はスタイルごとに違う混ぜ方で、コードの分岐は無い。ここで見るのは、技がボクサーの教科書に入っていること・スタイルごとに混ぜ方が違うこと・
/// 返しだけを足した守りが既定の守りの動きのまま（JSON で守りの技を書くと、書かなかった値は DefenseBook の既定でなく DefenseMove の初期値になる）であること。
/// </summary>
[TestClass]
public sealed class BoxerMovesTextbookTests
{
    private static readonly string[] Boxers = ["boxer", "champion", "counter", "jabber", "outboxer", "slugger", "swarmer"];

    [TestMethod]
    public void BoxerTextbooks_LungeAndDriveEveryPunch()
    {
        foreach (var name in Boxers)
        {
            var style = BotCatalog.Style(name);
            Assert.IsGreaterThan(0f, style.LungeRange, $"{name} lunges");
            Assert.IsGreaterThan(0f, style.PunchDrive, $"{name} drives the rear leg into punches");
        }
    }

    [TestMethod]
    public void BoxerTextbooks_MixTheMovesDifferently()
    {
        var mixes = Boxers.Select(n => BotCatalog.Style(n)).Select(s => (s.LungeRange, s.LungeExit, s.LungeCounter, s.PunchDrive)).ToList();
        Assert.HasCount(Boxers.Length, mixes.Distinct().ToList(), "each style has its own mix");
    }

    [TestMethod]
    public void CounterStyles_StrikeDuringTheEvasion()
    {
        foreach (var name in new[] { "boxer", "champion", "counter", "outboxer" })
        {
            var book = BotCatalog.Style(name).Defenses;
            var during = DefenseBook.Evasions.Select(book.Of)
                .SelectMany(m => new[] { m.CounterFor(PunchKind.Straight), m.CounterFor(PunchKind.Hook), m.CounterFor(PunchKind.Uppercut) })
                .Count(c => c is { At: < 1f });
            Assert.IsGreaterThan(0, during, $"{name} has a counter thrown during an evasion");
        }
    }

    [TestMethod]
    public void CounterOnlyDefenses_KeepTheDefaultMotion()
    {
        // boxer・counter・outboxer は守りの動きを最適化していない（DefenseBook の既定）。返しの値だけを足した技が既定の動きのままか。
        foreach (var name in new[] { "boxer", "counter", "outboxer" })
        {
            var book = BotCatalog.Style(name).Defenses;
            var defaults = DefenseBook.Default.Validated();
            foreach (var defense in DefenseBook.Techniques)
            {
                Assert.AreEqual(WithoutCounters(defaults.Of(defense)), WithoutCounters(book.Of(defense)), $"{name} {defense}");
            }
        }
    }

    private static DefenseMove WithoutCounters(DefenseMove m) => m with
    {
        CounterStraight = "", CounterHook = "", CounterUppercut = "",
        CounterStraightAt = 1f, CounterHookAt = 1f, CounterUppercutAt = 1f,
    };
}
