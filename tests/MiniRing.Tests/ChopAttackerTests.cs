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
        for (var t = 0f; t < 9f && attacker.Tally.Shots == 0; t += Dt)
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
        Assert.AreEqual(1, attacker.Tally.Shots, "合図 1 回で 1 回打つ");
        Assert.IsTrue(attacker.LastPeakTip > 3f, $"打っている間の刃先の速さを測っている: {attacker.LastPeakTip}");
        Assert.AreNotEqual(ChopAttacker.Outcome.None, attacker.Last);
        // 速すぎれば長く、遅すぎれば短く（目標と実測の比で連続に直す。場合分けでなく比の 0.7 乗）。
        Assert.AreEqual(attacker.LastPeakTip > 12f, attacker.Downswing > 0.15f, $"実測 {attacker.LastPeakTip} m/s、次の振り {attacker.Downswing} s");
    }

    [TestMethod]
    public void WithoutATarget_TheDownswingStaysTheSame()
    {
        var attacker = Fire(target: 0f, downswing: 0.2f);
        Assert.AreEqual(0.2f, attacker.Downswing, 1e-6f);
    }
}
