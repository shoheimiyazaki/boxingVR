using System.Numerics;
using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 鉄棒・薙刀・槍などの長柄を、六尺棒と同じ左手前・右手が後ろの端で持つ（docs/BOJUTSU.md「長柄も左手前」）: 重い物（6〜7 kg）も両手で握れ、柄の重さは両手の
/// てこで支えるので、先が構えの向きから大きく垂れない。重さを先に支えない体では、偃月刀と鉄棒は左手が一度も柄に届かず、槍・ハルバードは先が水平より下で止まっていた。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class PolearmHoldTests
{
    private const float Dt = 1f / 240f;

    private sealed class Guarding(WeaponKind kind) : IFighterControl
    {
        public FighterCommand Read(in FighterSense sense, float dt) => FormSwordsman.GuardCommand(kind, sense, Vector3.UnitZ, 1.007f, 0.5f);
    }

    [TestMethod]
    [DataRow("naginata")]
    [DataRow("su-yari")]
    [DataRow("halberd")]
    [DataRow("guandao")]
    [DataRow("iron-staff")]
    public void EveryPolearm_IsHeldLikeTheStaff_WithBothHandsAndThePointUp(string id)
    {
        var kind = WeaponLibrary.Get(id).Kind;
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("stand", _ => new StandGuard(), _ => new Guarding(kind), PlayerWeapon: kind, PlayerTwoHanded: true).StartingAtCorners());
        var weapon = game.WeaponOf(game.Player)!;
        for (var t = 0f; t < 4f; t += Dt)
        {
            game.Step(default, Dt);
        }

        var me = game.Player;
        Assert.IsTrue(me.GripsWeapon(Hand.Right) && me.GripsWeapon(Hand.Left), "両手で握っている");
        Assert.AreEqual(Weapon.GripOf(kind).X, me.GripX(Hand.Right)!.Value, 0.02f, "右手は柄の後ろの端");
        Assert.AreEqual(Weapon.BoHandSpacing, me.GripX(Hand.Left)!.Value - me.GripX(Hand.Right)!.Value, 0.03f, "左手は六尺棒と同じ間隔だけ前");
        var axis = Vector3.Transform(Vector3.UnitX, game.World.GetState(weapon.Body.BodyId).Orientation);
        Assert.IsGreaterThan(0.1f, MathF.Asin(axis.Y), "先が水平より上（構えの仰角は 0.32 rad）");
    }

    [TestMethod]
    public void BladedPolearms_KnowTheirEdge_AndSpearsDoNot()
    {
        foreach (var id in new[] { "naginata", "guandao", "halberd", "bill-hook" })
        {
            Assert.IsTrue(WeaponDesign.Find(WeaponLibrary.Get(id).Kind)!.OneSided, $"{id} は刃と背が違う");
        }

        // グレイヴの板は背もほとんど同じ形で、縁が全部研いである: どちら側でも斬れるので、手を返さない。
        foreach (var id in new[] { "su-yari", "partisan", "trident", "iron-staff", "cane", "glaive" })
        {
            Assert.IsFalse(WeaponDesign.Find(WeaponLibrary.Get(id).Kind)!.OneSided, $"{id} は両側が同じ");
        }
    }
}
