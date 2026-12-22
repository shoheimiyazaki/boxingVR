using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>崩れて落ちる物が立っている人に当たる様子の調べ（通常の実行から外す）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class CollapseProbeTests
{
    private const float Dt = 1f / 240f;

    /// <summary>1 つの物の真下・倒れる先に立たせ、当たりの力積・物の速さ・怪我を時刻ごとに出す。</summary>
    [TestMethod]
    [DataRow("ceiling-2", 0f, 0f)]
    [DataRow("ceiling-2", 0.45f, 0f)]
    [DataRow("girder-1", 0f, 0f)]
    [DataRow("back-wall", 0f, -1.0f)]
    [DataRow("back-wall", 0f, -1.9f)]
    public void Probe_LoadOnAStandingBody(string name, float dx, float dz)
    {
        var baseVenue = VenueCatalog.Get("demolition");
        var load = baseVenue.Collapse!.Loads.First(l => l.Name == name);
        var venue = baseVenue with
        {
            Swings = [], Walls = [], Props = [],
            Collapse = baseVenue.Collapse with { Loads = [load], FirstAt = 2f, Jitter = 0f, Warn = [1f, 1f] },
            Starts = [[load.Center[0] + dx, 0f, load.Center[2] + dz], [2.5f, 0f, 0f]],
        };
        var corners = new BoxingCorners("bout", s => new StationaryControl(Bots.BotCatalog.Create("swarmer", s)), s => new StationaryControl(Bots.BotCatalog.Create("champion", s)), VoxelGloves: true) with { Venue = venue };
        using var game = new BoxingGame(seed: 1, corners: corners);
        var victim = game.Player;
        float impulse = 0f, work = 0f;
        for (var i = 0; i < (int)(9f / Dt); i++)
        {
            game.Step(default, Dt);
            var t = i * Dt;
            var body = game.Loads[0];
            foreach (var h in game.SiteHits)
            {
                impulse += h.Impulse;
                work += h.Energy;
                if (h.Energy > 20f)
                {
                    Console.WriteLine($"t {t:0.000} {h.Part} {h.Speed:0.0} m/s {h.Impulse:0.0} N·s {h.Energy:0} J | load v {body.Velocity.Length():0.0} y {body.Center.Y - game.Ring.SurfaceCenter.Y:0.00} head v {game.World.GetState(victim.Parts.Head).LinearVelocity.Y:0.0}");
                }
            }

            foreach (var b in game.BrokenBones) { Console.WriteLine($"t {t:0.000} BONE {b.Victim.Name} {b.Part} {b.Source}"); }
            foreach (var s in game.RecentSevers) { Console.WriteLine($"t {t:0.000} SEVER {s.Victim?.Name}"); }
            foreach (var c in game.CanvasImpacts) { Console.WriteLine($"t {t:0.000} LAND {c.Fighter.Name} {c.Part} {c.Energy:0} J twist {c.HeadTwist:0}"); }
            if (i % 120 == 0)
            {
                Console.WriteLine($"t {t:0.0} {body.Phase} y {body.Center.Y - game.Ring.SurfaceCenter.Y:0.00} state {victim.State} 意識 {victim.Consciousness:0.00} dead {victim.IsDead} head y {victim.HeadPosition.Y - game.Ring.SurfaceCenter.Y:0.00}");
            }
        }

        Console.WriteLine($"{name}: 力積 {impulse:0} N·s 仕事 {work:0} J 意識 {victim.Consciousness:0.00} dead {victim.IsDead}");
    }
}
