using MiniRing.Training;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 頭へ振り下ろす打ち手（<see cref="ChopAttacker"/>。Studio の打ち込み）: 合図で 1 回打ち、打っている間の刃先の最大の速さを実測し、
/// 目標の速さがあれば次の振りの時間をそれへ寄せる。標的は止まって立つだけ。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class ChopAttackerTests
{
    private const float Dt = 1f / 240f;

    private static ChopAttacker Fire(float target, float downswing)
    {
        var attacker = new ChopAttacker(WeaponKind.Bat, downswing) { TargetTipSpeed = target };
        var corners = new BoxingCorners("標的", _ => new StandGuard(), _ => attacker, CpuWeapon: WeaponKind.Katana, PlayerWeapon: WeaponKind.Bat,
            CpuTwoHanded: true, PlayerTwoHanded: true);
        using var game = new BoxingGame(seed: 1, corners: corners);
        attacker.Bind(game, game.Player, game.Cpu);
        for (var t = 0f; t < 9f && attacker.Meter.Tally.Shots == 0; t += Dt)
        {
            game.Step(default, Dt);
            attacker.Observe();
            if (attacker.Idle && t > 0.5f)
            {
                attacker.Fire();
            }
        }

        return attacker;
    }

    [TestMethod]
    public void AFiredShot_IsMeasured_AndTheDownswingMovesTowardTheTargetSpeed()
    {
        var attacker = Fire(target: 12f, downswing: 0.15f);
        Assert.AreEqual(1, attacker.Meter.Tally.Shots, "合図 1 回で 1 回打つ");
        Assert.IsTrue(attacker.Meter.LastPeakTip > 3f, $"打っている間の刃先の速さを測っている: {attacker.Meter.LastPeakTip}");
        Assert.AreNotEqual(StrikeOutcome.None, attacker.Meter.Last);
        // 速すぎれば長く、遅すぎれば短く（目標と実測の比で連続に直す。場合分けでなく比の 0.7 乗）。
        Assert.AreEqual(attacker.Meter.LastPeakTip > 12f, attacker.Downswing > 0.15f, $"実測 {attacker.Meter.LastPeakTip} m/s、次の振り {attacker.Downswing} s");
    }

    [TestMethod]
    public void WithoutATarget_TheDownswingStaysTheSame()
    {
        var attacker = Fire(target: 0f, downswing: 0.2f);
        Assert.AreEqual(0.2f, attacker.Downswing, 1e-6f);
    }
}

/// <summary>型で振る打ち手（<see cref="FormAttacker"/>）: 技の間合いで止まって合図を待ち、合図の 1 回だけ打つ。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class FormAttackerTests
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    public void WaitsStillUntilFired_ThenStrikesOnce()
    {
        // 待っている間、構えた刀どうし・刃と相手が触れると、押された分だけ間合いを取り直して歩く。1 つの始め方だけだと、触れるかどうかの偶然で通ったり落ちたりする
        // （2026-12-24 に測った 12 の始め方で、6.0〜6.5 秒に 5 cm より動いたのは体 170 で 5、171 で 3）ので、始める間合いを変えた 15 の中央値で見る
        // （2026-12-26 に同じ幅を 31 の始め方で測ると、5 cm より動いたのは体 176・177 とも 8、中央値 0.3・1.1 cm。7 つでは偶然で落ちた）。
        var moved = new float[15];
        Parallel.For(0, moved.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => moved[i] = WaitThenStrike(2.6f + (0.0257f * i)));
        Array.Sort(moved);
        Assert.IsLessThan(0.05f, moved[7], $"待っている間は歩かない（0.5 s で動いた距離 {string.Join(' ', moved.Select(m => m.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)))} m）");
    }

    /// <summary><paramref name="gap"/> [m] から始めて 6 秒待たせ、その後の 0.5 秒に動いた距離を返す。合図の 1 回だけ打つことも確かめる。</summary>
    private static float WaitThenStrike(float gap)
    {
        using var probe = new BoxingGame(seed: 1);
        var attacker = new FormAttacker(WeaponKind.Longsword, probe.Cpu.ArmReach);
        var corners = new BoxingCorners("標的", _ => new StandGuard(), _ => attacker, CpuWeapon: WeaponKind.Katana, PlayerWeapon: WeaponKind.Longsword,
            CpuTwoHanded: true, PlayerTwoHanded: true, Ring: RingLayout.Boxing with { StartGap = gap, FromCorners = false });
        using var game = new BoxingGame(seed: 1, corners: corners);
        attacker.Bind(game, game.Player, game.Cpu);
        var t = 0f;
        for (; t < 6f; t += Dt)
        {
            game.Step(default, Dt);
            attacker.Observe();
        }

        Assert.AreEqual(0, attacker.Meter.Tally.Shots, $"合図が無ければ打たない（{attacker.Meter.Last} {attacker.Meter.LastPeakTip} m/s）");
        Assert.IsTrue(attacker.Idle, "間合いで止まって待っている");
        var stillAt = game.Player.PelvisPosition;
        for (var i = 0; i < 120; i++)
        {
            game.Step(default, Dt);
            attacker.Observe();
        }

        var moved = System.Numerics.Vector3.Distance(stillAt, game.Player.PelvisPosition);

        attacker.Fire();
        for (var s = 0f; s < 4f && attacker.Meter.Tally.Shots == 0; s += Dt)
        {
            game.Step(default, Dt);
            attacker.Observe();
        }

        Assert.AreEqual(1, attacker.Meter.Tally.Shots, "合図 1 回で 1 回打つ");
        Assert.IsTrue(attacker.Meter.LastPeakTip > 5f, $"型の経路で振っている: {attacker.Meter.LastPeakTip} m/s");
        return moved;
    }
}
