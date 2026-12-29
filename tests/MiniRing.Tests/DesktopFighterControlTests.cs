using MiniRing.Desktop;
using MiniRing.Weapons;

namespace MiniRing.Tests;

[TestClass]
public sealed class DesktopFighterControlTests
{
    [TestMethod]
    [DataRow(WeaponKind.Katana)]
    [DataRow(WeaponKind.Longsword)]
    [DataRow(WeaponKind.WoodenClub)]
    public void EquippedWeaponFollowsAttackPath(WeaponKind weapon)
    {
        var corners = BoxingCorners.Default with
        {
            PlayerWeapon = weapon,
            PlayerTwoHanded = weapon != WeaponKind.WoodenClub,
        };
        using var game = new BoxingGame(corners: corners);
        var control = new DesktopFighterControl(weapon);
        var sense = game.PlayerSense;
        Assert.IsTrue(sense.SelfWeapon.Held);
        var guard = control.Read(default, sense, 1f / 60f);
        _ = control.Read(new FighterIntent(default, Heavy: true), sense, 1f / 60f);
        var swing = control.Read(default, sense, 1f / 60f);
        Assert.IsNotNull(swing.Right.Orientation);
        Assert.AreNotEqual(guard.Right, swing.Right);
    }

    /// <summary>左手で武器を受けた人の操作は、右手の操作の鏡: 武器の向きは左手への指令に入り、押した横の向きは画面のまま。</summary>
    [TestMethod]
    public void ALeftHandedPlayerSteersTheWeaponWithTheLeftHand()
    {
        var corners = BoxingCorners.Default with { PlayerWeapon = WeaponKind.Katana, PlayerTwoHanded = true };
        using var game = new BoxingGame(corners: corners);
        var right = game.PlayerSense;
        var left = Bots.LeftHanded.Sense(right) with { SelfLeftHanded = true }; // 同じ場面の鏡で、左手に持っている
        var a = new DesktopFighterControl(WeaponKind.Katana);
        var b = new DesktopFighterControl(WeaponKind.Katana);
        for (var i = 0; i < 20; i++)
        {
            var heavy = i == 1;
            var usual = a.Read(new FighterIntent(new(1f, 0f), Heavy: heavy), right, 1f / 60f);
            var mirrored = b.Read(new FighterIntent(new(-1f, 0f), Heavy: heavy), left, 1f / 60f);
            Assert.IsNotNull(mirrored.Left.Orientation);
            Assert.IsLessThan(1e-3f, System.Numerics.Vector3.Distance(Bots.LeftHanded.Flip(usual.Right.TargetLocal), mirrored.Left.TargetLocal));
            Assert.IsLessThan(1e-3f, System.Numerics.Vector3.Distance(Bots.LeftHanded.Flip(usual.MoveWorld), mirrored.MoveWorld));
        }
    }

    [TestMethod]
    public void KarateHeavyProducesKickAndReleaseDoesNotCancelIt()
    {
        using var game = new BoxingGame(corners: BoxingCorners.Default with { PlayerWear = HandWear.None });
        var control = new DesktopFighterControl(karate: true);
        var sense = game.PlayerSense;
        Assert.IsNull(control.Read(default, sense, 1f / 60f).RightLeg);
        Assert.IsNotNull(control.Read(new FighterIntent(default, Heavy: true), sense, 1f / 60f).RightLeg);
        Assert.IsNotNull(control.Read(default, sense, 1f / 60f).RightLeg);
    }
}
