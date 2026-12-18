using System.Numerics;
using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 武器を手放す（<see cref="HandCommand.LetGo"/>、2026-11-13）と、折れた武器を短いまま使うか捨てて素手で戦うかのボットの判断
/// （<see cref="DisarmedFallback"/>）。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class WeaponDropTests
{
    private sealed class Scripted(Func<FighterSense, FighterCommand> read) : IFighterControl
    {
        public FighterCommand Read(in FighterSense sense, float dt) => read(sense);
    }

    private static FighterCommand Guard(in FighterSense s, bool letGo = false)
    {
        var face = s.OpponentChest - s.Self.Origin;
        face.Y = 0f;
        var reach = s.ArmReach;
        var left = new HandCommand(new Vector3(0.15f * reach, 0.1f * reach, 0.45f * reach), false);
        var right = new HandCommand(new Vector3(-0.15f * reach, 0.1f * reach, 0.45f * reach), false, LetGo: letGo);
        return new FighterCommand(Vector3.Zero, Vector3.Normalize(face), left, right);
    }

    private static void Play(BoxingGame game, float seconds)
    {
        for (var t = 0f; t < seconds; t += 1f / 60f)
        {
            game.Step(default, 1f / 60f);
        }
    }

    [TestMethod]
    public void LettingGo_DropsTheClub_AndTheEmptyHandBecomesABareFist()
    {
        var drop = false;
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("club", _ => new Scripted(s => Guard(s, drop)), _ => new StandGuard(), CpuWeapon: WeaponKind.WoodenClub));
        Play(game, 1.678f);
        Assert.IsTrue(game.Cpu.Wields(BoxingGame.WeaponHand));
        Assert.IsTrue(game.CpuSense.SelfArmed);

        var club = game.WeaponOf(game.Cpu)!;
        var held = game.World.GetState(club.Body.BodyId).Position.Y;
        drop = true;
        Play(game, 1f / 60f);
        Assert.IsFalse(game.Cpu.Wields(BoxingGame.WeaponHand), "the hand let go");
        // 2026-12-16（体の版 135）から、空いた手は握る拳の組織が戻った次の歩に素手の拳になる（前は棍棒から離れるまで待ち、その間は手が無かった）。
        // 拳は落とした棍棒に重なって始まるので、離れるまで棍棒と打ち合わない: 拳は削れず、棍棒は拳に引っかからずに落ちる。
        Assert.IsTrue(game.Cpu.WearsGlove(BoxingGame.WeaponHand), "the empty hand is a bare voxel fist at once");
        var fist = game.GloveOf(game.Cpu, BoxingGame.WeaponHand)!;
        Assert.AreEqual(MiniRing.Weapons.HandWear.None.Kind(), fist.Kind);
        var cells = fist.Body.Grid.FilledCount;
        Play(game, 1.007f);
        Assert.AreEqual(cells, fist.Body.Grid.FilledCount, "the fist that starts inside the dropped club is not cut by it");
        Assert.IsFalse(game.CpuSense.SelfArmed);

        Assert.IsLessThan(held - 0.1408f, game.World.GetState(club.Body.BodyId).Position.Y, "the club fell");
    }

    private static FighterSense Sense(float reach, float fullReach) =>
        new(default, 0.4789f, new Vector3(0f, 2.817f, 1.408f), new Vector3(0f, 2.535f, 1.408f), true, SelfArmed: true, SelfWeapon: new WeaponSense(true, reach, fullReach));

    [TestMethod]
    public void ABrokenWeapon_IsKeptWhileItStillReaches_AndThrownAwayWhenOnlyTheHiltIsLeft()
    {
        var armed = new Scripted(s => Guard(s));
        var keep = new DisarmedFallback(armed, new StandGuard());
        var kept = keep.Read(Sense(reach: 0.5634f, fullReach: 0.8451f), 1f / 240f);
        Assert.IsFalse(kept.Right.LetGo, "two thirds of the blade still reach well past the fist");
        Assert.IsTrue(keep.FightsWithBrokenWeapon);

        var whole = new DisarmedFallback(armed, new StandGuard());
        Assert.IsFalse(whole.Read(Sense(reach: 0.8451f, fullReach: 0.8451f), 1f / 240f).Right.LetGo);
        Assert.IsFalse(whole.FightsWithBrokenWeapon, "a whole weapon is just a weapon");

        var stub = new DisarmedFallback(armed, new StandGuard());
        var thrown = stub.Read(Sense(reach: 0.0845f, fullReach: 0.8451f), 1f / 240f);
        Assert.IsTrue(thrown.Right.LetGo && thrown.Left.LetGo, "only the hilt is left: let go with both hands");
        Assert.IsTrue(stub.Discarded);

        var fists = stub.Read(new FighterSense(default, 0.4789f, new Vector3(0f, 2.817f, 1.408f), new Vector3(0f, 2.535f, 1.408f), true, SelfArmed: false), 1f / 240f);
        Assert.IsTrue(stub.Disarmed, "once it is gone, the fists take over");
        Assert.IsFalse(fists.Right.LetGo);
    }

    [TestMethod]
    public void InAMatch_AClubSnappedAtTheHandle_IsThrownAway_AndTheBotBoxesBareFisted()
    {
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("club",
            s => new DisarmedFallback(new Scripted(x => Guard(x)), new StandGuard()), _ => new StandGuard(), CpuWeapon: WeaponKind.WoodenClub));
        Play(game, 1.678f);
        var club = game.WeaponOf(game.Cpu)!;
        var full = game.CpuSense.SelfWeapon;
        Assert.IsTrue(full.Held);
        Assert.AreEqual(0f, full.Lost, 1e-3f, "a whole club");

        // 握りのすぐ先で折る（握りから 2.8 cm ほどしか残らない）。
        var grid = club.Body.Grid;
        var grip = game.Cpu.WieldedGrip(BoxingGame.WeaponHand)!.Value.X;
        var slice = (int)MathF.Floor((grip + 0.02817f - club.Body.GridCenterLocal.X + grid.HalfExtents.X) / grid.CellSize.X);
        Assert.IsNotNull(club.Body.SplitAt(0, slice, takeHigh: true));
        Assert.IsLessThan(DisarmedFallback.DefaultKeepReach * game.Cpu.ArmReach, game.CpuSense.SelfWeapon.Reach, "only the handle is left");

        Play(game, 1.678f);
        Assert.IsFalse(game.Cpu.Wields(BoxingGame.WeaponHand), "the bot threw the useless handle away");
        Assert.IsTrue(game.Cpu.WearsGlove(BoxingGame.WeaponHand), "and boxes with a bare fist");
    }

    [TestMethod]
    public void AWholePointedBlade_HasLostNothing()
    {
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("katana", _ => new Scripted(s => Guard(s)), _ => new StandGuard(), CpuWeapon: WeaponKind.Katana));
        Play(game, 0.8392f);
        var sense = game.CpuSense.SelfWeapon;
        Assert.IsTrue(sense.Held);
        Assert.AreEqual(0f, sense.Lost, "the point's last millimetres are no cells, but nothing broke off");
    }

    [TestMethod]
    public void InAMatch_AClubThatLostOnlyItsTip_IsKept_AndTheBotStandsCloser()
    {
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("club",
            s => new DisarmedFallback(new Scripted(x => Guard(x)), new StandGuard()), _ => new StandGuard(), CpuWeapon: WeaponKind.WoodenClub));
        Play(game, 1.678f);
        var club = game.WeaponOf(game.Cpu)!;
        var full = game.CpuSense.SelfWeapon.Reach;
        var grid = club.Body.Grid;
        var grip = game.Cpu.WieldedGrip(BoxingGame.WeaponHand)!.Value.X;
        var slice = (int)MathF.Floor((grip + (0.7f * full) - club.Body.GridCenterLocal.X + grid.HalfExtents.X) / grid.CellSize.X);
        Assert.IsNotNull(club.Body.SplitAt(0, slice, takeHigh: true));
        var broken = game.CpuSense.SelfWeapon;
        Assert.IsGreaterThan(0.2f * full, broken.Lost, "the tip is gone");

        Play(game, 0.8392f);
        Assert.IsTrue(game.Cpu.Wields(BoxingGame.WeaponHand), "still worth holding");
    }
}
