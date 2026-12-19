using System.Numerics;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// 予備動作の読み（<see cref="SwingForecast"/>）: 体から離れていく武器（振りかぶり・引き）を、止まって返ってくる打ちとして読む。
/// 武器の種類を見ず、線・速さ・体の位置だけから、打ちの来る所・時・向きが連続に出ることを確かめる。
/// </summary>
[TestClass]
public sealed class SwingForecastTests
{
    private const float Reach = 0.4789f;

    private static readonly Vector3 RightShoulder = new(-0.1408f, 0.1408f, 0.8451f);

    private static FighterSense Sense(Vector3 hilt, Vector3 tip, Vector3 hiltVelocity, Vector3 tipVelocity) =>
        new(new BodyFrame(Vector3.Zero, 0f), Reach, new Vector3(0f, 0.2817f, 0.9859f), new Vector3(0f, 0f, 0.9859f), OpponentAlive: true,
            SelfHead: new Vector3(0f, 0.2254f, 0f), OpponentBlade: new BladeSense(true, hilt, tip, tipVelocity), SelfArmed: true, Ring: RingLayout.Weapons,
            OpponentRight: new GloveSense(hilt, hiltVelocity),
            OpponentBody: new BodySense(new Vector3(0.1408f, 0.1408f, 0.8451f), RightShoulder, new Vector3(0f, -0.4225f, 0.9859f)));

    /// <summary>刀を右肩の上へ振りかぶっている途中（先は上・後ろへ、自分から離れていく）。</summary>
    private static FighterSense Windup(float speed)
    {
        var hilt = RightShoulder + new Vector3(0f, 0.25f, 0f);
        var tip = hilt + (Vector3.Normalize(new Vector3(0f, 1f, 0.6f)) * 0.45f);
        var tipVelocity = Vector3.Normalize(new Vector3(0f, 0.3f, 1f)) * speed;
        return Sense(hilt, tip, tipVelocity * 0.3f, tipVelocity);
    }

    private static SwordDefense Defense(bool forecast, float strikeSpeed = 10f) =>
        new(Mode: DefenseMode.ParryAndStep, ThreatSpeed: 1.5f, Forecast: forecast, StrikeSpeed: strikeSpeed);

    [TestMethod]
    public void Windup_IsReadAsAComingBlow_OnlyWithTheForecast()
    {
        var sense = Windup(1.5f);
        var lines = WeaponDefense.Lines(sense, watchFists: false);
        Assert.IsNull(WeaponDefense.Read(sense, lines, Defense(forecast: false) with { Horizon = 1f }), "離れていく刃は今の速度のままでは体へ来ない");
        var threat = WeaponDefense.Read(sense, lines, Defense(forecast: true) with { Horizon = 1f });
        Assert.IsNotNull(threat, "振りかぶりは、止まって返ってくる打ちとして読む");
        var t = threat.Value;
        Assert.IsNotNull(t.Swing);
        Assert.IsTrue(t.Time > t.Swing.Value.TopTime, "打ちは頂きで止まってから来る");
        Assert.IsTrue(t.Velocity.Z < 0f, $"来る向きは自分の側（−Z）: {t.Velocity}");
        Assert.IsTrue(t.BodyPoint.Y > 0f, $"上から振り下ろす打ちは体の上の方へ来る: {t.BodyPoint}");
    }

    [TestMethod]
    public void ForecastReach_LetsAShortHorizonSeeTheWindupEarly_WithoutChangingWhenItArrives()
    {
        var sense = Windup(1.5f);
        var lines = WeaponDefense.Lines(sense, watchFists: false);
        var wide = WeaponDefense.Read(sense, lines, Defense(true) with { Horizon = 1.6f });
        Assert.IsNotNull(wide);
        var arrival = wide.Value.Time;
        Assert.IsTrue(arrival > 0.45f, $"この振りかぶりは 0.45 s より先に着く（{arrival} s）");
        var shortWindow = Defense(true) with { Horizon = 0.42f };
        Assert.IsNull(WeaponDefense.Read(sense, lines, shortWindow), "Horizon の窓（0.42 s）より先に着く打ちは、まだ見えない");
        Assert.IsNull(WeaponDefense.Read(sense, lines, shortWindow with { ForecastReach = 0.3f }), "窓を縮める方へは働かない（Horizon と大きい方）");
        var reached = WeaponDefense.Read(sense, lines, shortWindow with { ForecastReach = 1.6f });
        Assert.IsNotNull(reached, "ForecastReach で窓を延ばせば同じ打ちが見える");
        Assert.AreEqual(arrival, reached.Value.Time, 1.5f / 48f * 1.6f, "着く時間は窓に依らない（読みの刻みの内）");
    }

    [TestMethod]
    public void FasterStrikes_AreReadToArriveSooner()
    {
        var sense = Windup(1.5f);
        var lines = WeaponDefense.Lines(sense, watchFists: false);
        var previous = float.MaxValue;
        foreach (var strike in new[] { 8f, 10f, 13f, 17f })
        {
            var threat = WeaponDefense.Read(sense, lines, Defense(true, strike) with { Horizon = 1.6f });
            Assert.IsNotNull(threat, $"打ちの速さ {strike}");
            Assert.IsTrue(threat.Value.Time < previous, $"打ちの速さ {strike} で {threat.Value.Time} s（前 {previous} s）");
            previous = threat.Value.Time;
        }
    }

    [TestMethod]
    public void FasterWindup_TakesLongerToStop()
    {
        var line = WeaponDefense.Lines(Windup(1f), watchFists: false)[0];
        var (top, bottom) = WeaponDefense.BodyLine(Windup(1f));
        var slow = SwingForecast.Read(line, top, bottom, 10f * Reach)!.Value;
        var fastLine = WeaponDefense.Lines(Windup(2f), watchFists: false)[0];
        var fast = SwingForecast.Read(fastLine, top, bottom, 10f * Reach)!.Value;
        Assert.IsTrue(fast.TopTime > slow.TopTime, "速く振りかぶる重い物ほど、止まって返るまでに時間がかかる");
        Assert.IsTrue(Vector3.Distance(fast.TipTop, fastLine.Tip) > Vector3.Distance(slow.TipTop, line.Tip), "速いほど頂きは遠い");
    }

    [TestMethod]
    public void PulledBackThrust_IsReadAsAStraightExtension()
    {
        // 自分へ向けた刃を、そのまま引いている（突きの溜め）: 回らずに腕を伸ばして来る。
        var hilt = RightShoulder + new Vector3(0f, -0.05f, -0.12f);
        var direction = Vector3.Normalize(new Vector3(0.1408f, 0.05f, -0.8451f));
        var tip = hilt + (direction * 0.45f);
        var velocity = -direction * 1.2f;
        var sense = Sense(hilt, tip, velocity, velocity);
        var line = WeaponDefense.Lines(sense, watchFists: false)[0];
        var (top, bottom) = WeaponDefense.BodyLine(sense);
        var swing = SwingForecast.Read(line, top, bottom, 10f * Reach)!.Value;
        Assert.IsTrue(swing.Turn < 0.35f, $"突きは肩のまわりにほとんど回らない: {swing.Turn} rad");
        Assert.IsTrue(swing.Extend > 0f, "腕を伸ばして来る");
        var arrival = swing.At(1f, swing.Arrival);
        var gap = Vector3.Distance(arrival, WeaponDefense.ClosestOnSegment(arrival, top, bottom));
        Assert.IsTrue(gap < 0.6f * Reach, $"着く時に先は体の線の近く: {gap / Reach:0.00} 腕");
    }

    [TestMethod]
    public void Forecast_IsContinuousInTheWindupSpeed()
    {
        var (top, bottom) = WeaponDefense.BodyLine(Windup(1f));
        SwingForecast? previous = null;
        for (var i = 0; i <= 60; i++)
        {
            var sense = Windup(0.5f + (i * 0.025f));
            var swing = SwingForecast.Read(WeaponDefense.Lines(sense, watchFists: false)[0], top, bottom, 10f * Reach)!.Value;
            if (previous is { } p)
            {
                Assert.IsTrue(MathF.Abs(swing.Arrival - p.Arrival) < 0.03f, $"振りかぶりの速さを少し変えただけで読みが跳ばない（{i}: {p.Arrival} → {swing.Arrival}）");
            }

            previous = swing;
        }
    }
    [TestMethod]
    public void Step_LeavesThePredictedBladePath_WhenStandingStillDoesNot()
    {
        var sense = Windup(1.5f);
        var lines = WeaponDefense.Lines(sense, watchFists: false);
        var defense = Defense(true) with { Horizon = 1f };
        var threat = WeaponDefense.Read(sense, lines, defense)!.Value;
        var still = WeaponDefense.PathShortfall(sense, threat, defense, Vector3.Zero, Vector3.Zero, 1.007f);
        Assert.IsTrue(still.Max > 0f, "動かなければ読んだ刃の通り道にいる");
        var (move, head) = WeaponDefense.BestStep(sense, lines, defense, 1.007f, Vector3.UnitZ, threat: threat);
        var moved = WeaponDefense.PathShortfall(sense, threat, defense, move, head, 1.007f);
        Assert.IsTrue(moved.Mean < still.Mean, $"選んだ足と頭（{move}・{head}）は、読んだ通り道への食い込みを減らす: {still.Mean:0.000} → {moved.Mean:0.000}");
        Assert.AreEqual(moved.Max, WeaponDefense.Exposure(sense, threat, defense, move, head, 1.007f), 1e-6f, "受けるかの決めも同じ見積もり");
    }
}
