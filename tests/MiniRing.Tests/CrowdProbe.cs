using System.Diagnostics;
using System.Globalization;
using MiniRing.Bots;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>
/// 調べもの（通常の実行から外す）: レストランの会場（段 S4）の NPC が立つ・歩く・倒れるか、1 秒ごとに状態を出す。
/// <c>CROWD_SECONDS</c>（既定 10）・<c>CROWD_SEED</c>（既定 1）。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class CrowdProbe
{
    [TestMethod]
    public void RestaurantCrowd_Timeline()
    {
        var seconds = float.Parse(Environment.GetEnvironmentVariable("CROWD_SECONDS") ?? "10", CultureInfo.InvariantCulture);
        var seed = int.Parse(Environment.GetEnvironmentVariable("CROWD_SEED") ?? "1", CultureInfo.InvariantCulture);
        var venue = VenueCatalog.Load(Environment.GetEnvironmentVariable("CROWD_VENUE") ?? "restaurant");
        var corners = BotCatalog.Corners("champion") with { RedBotStyle = BotCatalog.Swarmer, Venue = venue };
        var build = Stopwatch.StartNew();
        using var game = new BoxingGame(seed: seed, corners: corners);
        Console.WriteLine($"build {build.ElapsedMilliseconds} ms, crowd {game.Crowd.Count}, weapons {game.Weapons.Count}, mass {string.Join(",", game.Crowd.Select(f => f.TotalMass.ToString("0", CultureInfo.InvariantCulture)))} (player {game.Player.TotalMass:0})");
        var watch = Stopwatch.StartNew();
        var frames = (int)(seconds * 60f);
        for (var i = 1; i <= frames; i++)
        {
            game.Step(default, 1f / 60f);
            if (i % 60 == 0)
            {
                var line = string.Join(" ", game.Crowd.Select((f, k) =>
                    $"{k}:{f.State.ToString()[0]}{(f.IsDead ? "x" : "")} p{f.PelvisPosition.Y - game.Ring.SurfaceHeight:0.00}@({f.PelvisPosition.X - game.Ring.SurfaceCenter.X:0.0},{f.PelvisPosition.Z - game.Ring.SurfaceCenter.Z:0.0}){(f.Wields(Hand.Right) ? "T" : "")}"));
                Console.WriteLine($"t={i / 60f:0} {watch.Elapsed.TotalMilliseconds / i:0.0} ms/frame R{game.Player.State.ToString()[0]} B{game.Cpu.State.ToString()[0]} | {line}");
                var c = game.Ring.SurfaceCenter;
                Console.WriteLine("  props " + string.Join(" ", game.Weapons.Where(w => w.Kind is Weapons.WeaponKind.Table or Weapons.WeaponKind.Chair).Select(w => game.World.GetState(w.Body.BodyId).Position - c).Select(p => $"({p.X:0.0},{p.Y:0.00},{p.Z:0.0})")));
            }
        }
    }
}
