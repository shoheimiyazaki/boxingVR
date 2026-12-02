using System.Numerics;
using MiniRing.Bots;
using MiniRing.Diagnostics;

namespace MiniRing.Tests;

/// <summary>
/// 出来事の年表（<see cref="HitLog"/>、docs/HIT_LOG.md）が読むだけであること（付けても試合は変わらない）と、
/// 歩ごとのリストの数と年表の行の数が合うこと。打撃の値そのものは固定しない（体の力学を変える作業がこの道具で測る量なので）。
/// </summary>
[TestClass]
[TestCategory("L3c")]
[TestCategory("slow")]
public sealed class HitLogTests
{
    private const float Dt = 1f / 240f;
    private const int Steps = 6 * 240;

    private static BoxingGame Bout()
    {
        var red = BotCatalog.Style("champion");
        return new BoxingGame(seed: 1, corners: (BotCatalog.Corners("swarmer") with { RedBotStyle = red }).StartingAtCorners());
    }

    private static Vector3[] Positions(BoxingGame g) => [g.Player.HeadPosition, g.Player.ChestPosition, g.Cpu.HeadPosition, g.Cpu.ChestPosition];

    [TestMethod]
    public void TheLogChangesNothing_AndItsCountsMatchTheStepLists()
    {
        using var plain = Bout();
        for (var i = 0; i < Steps; i++)
        {
            plain.Step(default, Dt);
        }

        using var logged = Bout();
        var log = new HitLog(logged);
        for (var i = 0; i < Steps; i++)
        {
            logged.Step(default, Dt);
            log.Record((i + 1) * Dt);
        }

        CollectionAssert.AreEqual(Positions(plain), Positions(logged), "年表を付けても最後の位置は同じ（読むだけ）");
        Assert.IsTrue(log.Events.Any(e => e.Kind == HitLogKind.Hit), "6 秒の試合に打撃が 1 つはある");
        Assert.IsTrue(log.Events.All(e => e.Time > 0f && e.Time <= Steps * Dt + 1e-4f), "出来事の時刻は回した区間の中");
        Assert.AreEqual(log.ListedHits, log.Events.Count(e => e.Kind == HitLogKind.Hit));
        Assert.AreEqual(log.ListedWeaponHits, log.Events.Count(e => e.Kind == HitLogKind.WeaponHit));
        Assert.AreEqual(log.ListedSelfWeaponHits, log.Events.Count(e => e.Kind == HitLogKind.SelfWeaponHit));
        Assert.AreEqual(log.ListedTouchedCuts, log.Events.Count(e => e.Kind == HitLogKind.Cut));
        Assert.AreEqual(log.ListedBones, log.Events.Count(e => e.Kind == HitLogKind.Bone));
        Assert.AreEqual(log.ListedSevers, log.Events.Count(e => e.Kind == HitLogKind.Sever));
    }
}
