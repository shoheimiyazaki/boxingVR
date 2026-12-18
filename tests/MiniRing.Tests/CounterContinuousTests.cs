using System.Numerics;
using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 受けた後の返しの 3 つの連続量（W3、2026-12-13、docs/plans/W3_DEFENSE_COUNTER_DESIGN.md）: 返しの隙を受けの滑りで緩める・滑りの速さの割合・
/// 届く時刻の早さで返しの技を選ぶ。どれも種類の分岐が無く、0 なら今まで通り。
/// </summary>
[TestClass]
public sealed class CounterContinuousTests
{
    private const float Reach = 0.4789f;

    private static FighterSense Sense(BladeSense blade = default, WeaponSense self = default) =>
        new(new BodyFrame(Vector3.Zero, 0f), Reach, new Vector3(0f, 0.2817f, 0.9859f), new Vector3(0f, 0f, 0.9859f), OpponentAlive: true,
            SelfHead: new Vector3(0f, 0.2254f, 0f), OpponentBlade: blade, SelfArmed: true, Ring: RingLayout.Weapons, SelfWeapon: self,
            OpponentBody: new BodySense(new Vector3(0.1408f, 0.1408f, 0.8451f), new Vector3(-0.1408f, 0.1408f, 0.8451f), new Vector3(0f, -0.4225f, 0.9859f)));

    [TestMethod]
    public void RelaxingTheClearance_OnlyAddsOpenings_AndZeroIsTheOldDecision()
    {
        var away = Vector3.UnitX * 1.678f;
        var defense = SwordDefense.Continuous;
        // 体の線から少しだけ外れた刃の線（必要な離れ 0.6 腕には足りない）
        var blade = new BladeSense(true, new Vector3(0.15f, 0f, 0.1f), new Vector3(0.7f, 0f, 0.2f), away);
        var sense = Sense(blade);
        Assert.AreEqual(WeaponDefense.CounterOpening(sense, defense), WeaponDefense.CounterOpening(sense, defense, 0f), "0 は今までと同じ判断");
        var open = Enumerable.Range(0, 21).Select(i => WeaponDefense.CounterOpening(sense, defense, i / 20f)).ToList();
        for (var i = 1; i < open.Count; i++)
        {
            Assert.IsTrue(!open[i - 1] || open[i], "緩めるほど隙は増えるだけ（一度開いたら閉じない）");
        }

        Assert.IsTrue(open[^1], "ほぼ離れなくてよければ、外へ動いている刃は隙");
        Assert.IsFalse(open[0], "元の必要な離れには足りない");
    }

    [TestMethod]
    public void SlideShare_IsZeroOffTheBlade_AndGrowsWithTheSlidingSpeed_WithoutReachingOne()
    {
        var defense = SwordDefense.Continuous;
        var self = new WeaponSense(true, 1f, 1f, Grip: new Vector3(0f, 0.3f, 0.4f), Blade: Vector3.UnitX);
        var tip = new Vector3(0.5f, 0.3f, 0.4f); // 自分の刃の上
        Assert.AreEqual(0f, WeaponDefense.SlideShare(Sense(new BladeSense(true, tip - Vector3.UnitZ, tip + (Vector3.UnitZ * 3f), Vector3.UnitX * 4f), self), defense), "刃に触れていない（遠い）なら 0");
        var far = new BladeSense(true, Vector3.Zero, new Vector3(0.5f, 0.3f, 3f), Vector3.UnitX * 4f);
        Assert.AreEqual(0f, WeaponDefense.SlideShare(Sense(far, self), defense));

        var previous = 0f;
        foreach (var speed in new[] { 0f, 0.5f, 1f, 2f, 4f, 8f, 16f })
        {
            var share = WeaponDefense.SlideShare(Sense(new BladeSense(true, Vector3.Zero, tip, Vector3.UnitX * speed * Reach), self), defense);
            Assert.IsTrue(share >= previous, $"滑りが速いほど割合は増える（{speed}）");
            Assert.IsLessThan(1f, share);
            previous = share;
        }

        Assert.IsGreaterThan(0.1f, previous, "速く滑れば割合は小さくない");
        // 刃に直角に動くだけ（滑っていない）なら 0
        Assert.AreEqual(0f, WeaponDefense.SlideShare(Sense(new BladeSense(true, Vector3.Zero, tip, Vector3.UnitY * 8f), self), defense), 1e-6f);
    }

    [TestMethod]
    public void TheEarliestReachingCounter_IsChosenByTheTimeTheBladeArrives_NotByTheNearestRange()
    {
        var techniques = FormSwordsman.Techniques(WeaponKind.Katana, Reach);
        var bot = new SwordsmanBot([.. techniques], FormSwordsman.Guard(WeaponKind.Katana), 1, 1.77f, defense: SwordDefense.Continuous with { CounterByReach = true });
        _ = bot.Read(Sense(), 1f / 240f); // 腕の長さを読む
        var picks = new List<string>();
        for (var d = 0.4f; d <= 1.6f; d += 0.1f)
        {
            var pick = bot.EarliestAt(d);
            picks.Add(pick.Name);
        }

        Assert.IsGreaterThan(1, picks.Distinct().Count(), "距離が変われば、いちばん早く届く技も変わる（1 つに決まっていない）");
        // 同じ距離なら同じ答え（乱数を使わない）
        Assert.AreEqual(bot.EarliestAt(0.9f).Name, bot.EarliestAt(0.9f).Name);
    }
}
