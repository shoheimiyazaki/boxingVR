using System.Numerics;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// 頭の上から降る刃の弧の読み（<see cref="SwordDefense.Overhead"/>）: 背の高い相手が真上へ振りかぶった刃を肩まわりの弧として振り下ろすとき、
/// まっすぐに進めた読みは「頭の上を通り過ぎる」と読んで見つけない。弧の読み（頭の上の領域だけ）は、頭へ来る時間と向きを連続の量で返す。
/// 武器・技の種類は見ず、線の位置・速さ・自分の頭の位置だけから決まる。
/// </summary>
[TestClass]
public sealed class OverheadReadTests
{
    private const float Reach = 0.4789f;

    private static readonly Vector3 Head = new(0f, 0.2254f, 0f);

    /// <summary>相手は自分の 1 m 先、右肩（0, 0.15, 1.0）から刃を真上へ立てて（先が 0.8 m 上）、先を自分の側へ振り出した所。</summary>
    private static FighterSense Raised(float tipSpeed)
    {
        var shoulder = new Vector3(0f, 0.15f, 1f);
        var hilt = shoulder + new Vector3(0f, 0.35f, 0f);
        var tip = hilt + new Vector3(0f, 0.8f, 0f);
        var tipVelocity = new Vector3(0f, 0f, -tipSpeed);
        return new(new BodyFrame(Vector3.Zero, 0f), Reach, new Vector3(0f, 0.2817f, 0.9859f), new Vector3(0f, 0f, 0.9859f), OpponentAlive: true,
            SelfHead: Head, OpponentBlade: new BladeSense(true, hilt, tip, tipVelocity), SelfArmed: true, Ring: RingLayout.Weapons,
            OpponentRight: new GloveSense(hilt, tipVelocity * 0.3f),
            OpponentBody: new BodySense(shoulder + new Vector3(0.28f, 0f, 0f), shoulder, new Vector3(0f, -0.45f, 1f)));
    }

    private static SwordDefense Defense(bool overhead) =>
        new(Mode: DefenseMode.ParryAndStep, ThreatSpeed: 1.5f, Horizon: 0.5f, Overhead: overhead);

    [TestMethod]
    public void AStraightRead_MissesAChopFromAboveTheHead_TheArcReadFindsIt()
    {
        var sense = Raised(6f);
        var lines = WeaponDefense.Lines(sense, watchFists: false);
        Assert.IsNull(WeaponDefense.Read(sense, lines, Defense(overhead: false)), "まっすぐ進めた刃は頭の上を通り過ぎる");
        var threat = WeaponDefense.Read(sense, lines, Defense(overhead: true));
        Assert.IsNotNull(threat, "肩まわりの弧で進めた刃は頭へ降りてくる");
        var t = threat.Value;
        Assert.IsTrue(t.Arc, "弧で読んだ脅威");
        Assert.IsTrue(t.Time > 0f && t.Time <= 0.5f, $"着く時間は Horizon の内: {t.Time}");
        Assert.IsTrue(Vector3.Distance(t.Point, Head) < 0.45f * Reach + 1e-3f, $"頭の近くへ来る: {t.Point}");
    }

    [TestMethod]
    public void AFasterChop_IsReadToArriveSooner()
    {
        var previous = float.MaxValue;
        foreach (var speed in new[] { 4f, 6f, 9f })
        {
            var sense = Raised(speed);
            var threat = WeaponDefense.Read(sense, WeaponDefense.Lines(sense, watchFists: false), Defense(overhead: true) with { Horizon = 0.8f });
            Assert.IsNotNull(threat, $"振りの速さ {speed}");
            Assert.IsTrue(threat.Value.Time <= previous, $"振りの速さ {speed} で {threat.Value.Time} s（前 {previous} s）");
            previous = threat.Value.Time;
        }
    }

    [TestMethod]
    public void ABladeBelowTheHead_IsNotReadByTheOverheadPass()
    {
        // 頭より低い所（腰の高さ）を横へ払う刃は、頭の上の領域ではないので弧の読みは見ない（まっすぐの読みも体へ来ないと読む）。
        var shoulder = new Vector3(0f, -0.4f, 1.2f);
        var hilt = shoulder + new Vector3(0f, 0f, -0.2f);
        var tip = hilt + new Vector3(0.9f, 0f, 0f);
        var tipVelocity = new Vector3(0f, 0f, 6f);
        var sense = new FighterSense(new BodyFrame(Vector3.Zero, 0f), Reach, new Vector3(0f, 0.2817f, 0.9859f), new Vector3(0f, 0f, 0.9859f), OpponentAlive: true,
            SelfHead: Head, OpponentBlade: new BladeSense(true, hilt, tip, tipVelocity), SelfArmed: true, Ring: RingLayout.Weapons,
            OpponentRight: new GloveSense(hilt, tipVelocity * 0.3f),
            OpponentBody: new BodySense(shoulder + new Vector3(0.28f, 0f, 0f), shoulder, new Vector3(0f, -0.9f, 1.2f)));
        var lines = WeaponDefense.Lines(sense, watchFists: false);
        var without = WeaponDefense.Read(sense, lines, Defense(overhead: false));
        var with = WeaponDefense.Read(sense, lines, Defense(overhead: true));
        Assert.AreEqual(without.HasValue, with.HasValue, "頭の上の領域の外の刃は、弧の読みを足しても読みが変わらない");
    }
}
