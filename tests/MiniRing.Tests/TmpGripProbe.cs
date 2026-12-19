using MiniRing.Weapons;
namespace MiniRing.Tests;
[TestClass]
[TestCategory("Probe")]
public sealed class TmpGripProbe
{
    [TestMethod]
    public void Trace()
    {
        using var game = new BoxingGame(seed: 2, corners: new BoxingCorners("one-hand", _ => new StandGuard(), _ => new StandGuard(), CpuWeapon: WeaponKind.Longsword, CpuTwoHanded: false, UseWeaponBots: true, Referee: false));
        var was = true; var last = "";
        for (var t = 0f; t < 12f; t += 1f / 60f)
        {
            game.Step(default, 1f / 60f);
            var w = game.Cpu.Wields(BoxingGame.WeaponHand);
            var m = game.Message; if (m != "" && m != last) { Console.WriteLine($"t={t:0.00} msg={m}"); last = m; }
            if (w != was || ((int)(t * 60) % 60 == 0 && t < 4))
            {
                Console.WriteLine($"t={t:0.00} wields={w} state={game.Cpu.State} ctl={game.CpuControl.GetType().Name}");
                was = w;
            }
        }
    }
}
