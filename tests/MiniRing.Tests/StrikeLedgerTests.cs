using System.Globalization;
using MiniRing.Arena;
using MiniRing.Motion;
using MiniRing.Training;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 打ち込みの出来事の台帳（<see cref="StrikeLedger"/>）: 打ちの結果を「頭 / 外れ…」の 1 語に潰さず、武器が折れた・手の握りを失った・腕が断たれた・刃どうしが触れた、を拾う。
/// 2026-12-21 の打ち込みで、ロングソードが一撃で折れたこと・受け手の腕が断たれて剣を落としたことが、結果の 1 語（受け / 外れ）に隠れていた。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class StrikeLedgerTests
{
    private const float Dt = 1f / 240f;

    /// <summary>上段・切っ先上（u1）と切っ先下（u2d）（docs/WEAPON_DEFENSE.md §26）。</summary>
    private const string UpperGuard = "0.25,0.40,0.53,-1.77,0.81,2.03";

    private const string UpperGuardDown = "0.38,0.67,0.39,-0.65,-0.30,2.85";

    /// <summary>ロングソードで 1 回打ち、受け手が止まって構える（日本刀）。打ちのあと台帳に出来事が出そろうまで進める。</summary>
    private static (StrikeEvents Flags, IReadOnlyList<string> Lines, float SwordShare, BoxingGame Game, int Shots) Shoot(string guard, out PoseStrikeControl attacker)
    {
        attacker = new PoseStrikeControl(WeaponKind.Longsword, StrikePoseSet.Default);
        var holder = attacker;
        var corners = new BoxingCorners("受け手", _ => new HoldControl(guard, SwordForms.KatanaSpacing), _ => holder, CpuWeapon: WeaponKind.Katana, PlayerWeapon: WeaponKind.Longsword,
            CpuTwoHanded: true, PlayerTwoHanded: true, CpuWear: HandWear.Glove);
        var game = new BoxingGame(VersusLab.Tuning, 1, corners);
        attacker.Bind(game, game.Player, game.Cpu);
        var before = game.World.GetMass(game.WeaponOf(game.Player)!.Body.BodyId);
        var settle = 0f;
        for (var t = 0f; t < 14f && settle < 2f; t += Dt)
        {
            game.Step(default, Dt);
            attacker.Observe();
            if (attacker.Idle && attacker.Meter.Tally.Shots == 0 && t > 0.5f)
            {
                attacker.Fire();
            }

            if (attacker.Meter.Tally.Shots > 0)
            {
                settle += Dt;
            }
        }

        var (lines, flags) = attacker.Meter.TakeEvents();
        var after = game.WeaponOf(game.Player) is { } w ? game.World.GetMass(w.Body.BodyId) : 0f;
        return (flags, lines, after / before, game, attacker.Meter.Tally.Shots);
    }

    [TestMethod]
    public void ALongswordClashingWithAnUprightKatana_DoesNotSnap_AndTheLedgerNamesTheContact()
    {
        var (flags, lines, share, game, shots) = Shoot(UpperGuard, out _);
        using var _g = game;
        Assert.AreEqual(1, shots, "1 回打った");
        Assert.IsTrue(flags.HasFlag(StrikeEvents.Clash), $"刃どうしの接触を拾う: {flags}\n{string.Join('\n', lines)}");
        Assert.IsFalse(flags.HasFlag(StrikeEvents.SelfSnapped), $"14 m/s の打ち合い 1 回で打ち手の剣が折れない（武器の鋼・樫の引張は人の値、MaterialVersion 6）: {flags}\n{string.Join('\n', lines)}");
        Assert.IsTrue(share > 0.9f, $"打ち手の剣の質量が残る: {share.ToString("0.00", CultureInfo.InvariantCulture)}");
        Assert.IsTrue(lines.Any(l => l.Contains("Longsword", StringComparison.Ordinal)), "接触の行に武器の名前が出る");
    }

    [TestMethod]
    public void WhenTheVictimsArmIsSevered_TheLedgerSaysTheHandNoLongerDrivesTheSword()
    {
        var (flags, lines, _, game, _) = Shoot(UpperGuardDown, out _);
        using var _g = game;
        if (!game.Cpu.ArmSevered(Hand.Right) && !game.Cpu.ArmSevered(Hand.Left))
        {
            Assert.Inconclusive("この打ちでは受け手の腕が断たれなかった（版や調整で変わる）。");
        }

        Assert.IsTrue(flags.HasFlag(StrikeEvents.Severed), $"断たれたことを拾う: {flags}");
        Assert.IsTrue(flags.HasFlag(StrikeEvents.VictimDisarmed) || flags.HasFlag(StrikeEvents.VictimLost), $"腕が断たれたら剣を駆動する手が無くなったと書く: {flags}\n{string.Join('\n', lines)}");
    }

    [TestMethod]
    public void EventsAreTakenOnce_AndTimeOrdered()
    {
        var (_, lines, _, game, _) = Shoot(UpperGuard, out var attacker);
        using var _g = game;
        var times = lines.Select(l => l.TrimStart().StartsWith("t=", StringComparison.Ordinal) ? float.Parse(l.TrimStart()[2..].Split(' ', '〜')[0], CultureInfo.InvariantCulture) : float.NaN).Where(x => !float.IsNaN(x)).ToList();
        CollectionAssert.AreEqual(times.OrderBy(x => x).ToList(), times, "行は時刻順");
        Assert.AreEqual(0, attacker.Meter.TakeEvents().Lines.Count, "取り出した出来事は空になる");
    }
}
