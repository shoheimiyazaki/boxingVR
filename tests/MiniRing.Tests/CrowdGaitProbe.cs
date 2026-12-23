using System.Globalization;
using System.Numerics;
using MiniRing.Crowd;
using MiniRing.Diagnostics;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>
/// 調べもの（通常の実行から外す）: 会場の NPC の立つ体（<see cref="CrowdBody"/>）を、同じ場面（選手から離れた平らな床で、トレイを持って 5 m の道を往復する 3 人）で測る。体を変える前と後に回して比べる。
/// 歩く速さ・ひとりでに転ぶ回数・歩いている最中の押しで転ぶ割合と、近道の量（外から足した力 ÷ 体重）・足で出せない動きの割合（要る作用点が足裏の外）・足の上がりと滑り。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class CrowdGaitProbe
{
    internal static BoxingGame Game()
    {
        VenueExtra Walker(float z) => new(VenueExtra.Waiter, [-2.5f, 0f, z], [[-2.5f, z], [1f + (0.2f * z), z]], Pace: 1.2f, Tray: ["plate", "cup"]);
        var venue = VenueCatalog.Get("restaurant") with { Id = "flat", Pieces = [new VenuePiece("floor", [0f, -0.5f, 0f], [30f, 0.5f, 30f])], Props = [], Crowd = [Walker(5f), Walker(7.5f), Walker(10f), Walker(12.5f), Walker(15f)] };
        return new BoxingGame(corners: new BoxingCorners("a", _ => new StandGuard(), _ => new StandGuard(), Venue: venue));
    }

    [TestMethod]
    public void Measure() => Console.WriteLine($"{Walk()} | push {Push()}");

    /// <summary>誰も押さないのに転ぶ所: 60 秒往復させ、転んだ時刻・場所・向きと道の先のずれ・歩きの速さ・いちばん近い選手までを書く。</summary>
    [TestMethod]
    public void Falls()
    {
        using var game = Game();
        var up = Enumerable.Repeat(true, game.Crowd.Count).ToArray();
        var trail = new List<string>();
        for (var i = 0; i < 60 * 60; i++)
        {
            game.Step(default, 1f / 60f);
            for (var k = 0; k < up.Length; k++)
            {
                var npc = game.Crowd[k];
                var stands = npc.State == FighterState.Standing;
                if (up[k] && !stands)
                {
                    var near = MathF.Min(Vector3.Distance(npc.PelvisPosition, game.Player.PelvisPosition), Vector3.Distance(npc.PelvisPosition, game.Cpu.PelvisPosition));
                    trail.Add(string.Create(CultureInfo.InvariantCulture, $"npc{k} t {i / 60f:0.0} at {npc.PelvisPosition.X:0.00},{npc.PelvisPosition.Z:0.00} yaw {npc.Frame.YawRadians * 57.3f:0} v {npc.CenterOfMassVelocity.X:0.00},{npc.CenterOfMassVelocity.Z:0.00} fighter {near:0.0} m tone {npc.Tone:0.00} health {npc.Consciousness:0.00} tray {npc.Wields(BoxingGame.WeaponHand)}"));
                }

                up[k] = stands;
            }
        }

        Console.WriteLine(string.Join('\n', trail.Prepend($"falls {trail.Count} in {up.Length} x 60 s")));
    }

    private static string Walk()
    {
        const int seconds = 20;
        using var game = Game();
        var n = game.Crowd.Count;
        var ledgers = Enumerable.Range(0, n).Select(k => new BalanceLedger(game, g => g.Crowd[k])).ToArray();
        var (falls, standing, speed, ghostUp, ghostFlat, ghostTurn, outside) = (0, 0, 0f, 0f, 0f, 0f, 0);
        var up = Enumerable.Repeat(true, n).ToArray();
        var lifts = new List<float>();
        var peak = new float[n, 2];
        var (slip, slipSteps) = (0f, 0);
        var pitch = new List<float>();
        var pelvis = new List<float>();
        var gaps = new List<float>();
        try
        {
            for (var i = 0; i < seconds * 240; i++)
            {
                game.Step(default, 1f / 240f);
                for (var k = 0; k < n; k++)
                {
                    var npc = game.Crowd[k];
                    var stands = npc.State == FighterState.Standing;
                    falls += up[k] && !stands ? 1 : 0;
                    up[k] = stands;
                    if (ledgers[k].Record(i / 240f, 1f / 240f) is not { } f || !stands || i < 240)
                    {
                        continue;
                    }

                    standing++;
                    speed += (npc.CenterOfMassVelocity with { Y = 0f }).Length();
                    ghostUp += f.GhostForce.Y / f.Weight;
                    ghostFlat += (f.GhostForce with { Y = 0f }).Length() / f.Weight;
                    ghostTurn += (f.GhostMoment with { Y = 0f }).Length() / f.Weight;
                    outside += f.NeededOutside > 0.03f ? 1 : 0;
                    gaps.Add(npc.JointGaps().Where(g => g.Joint.Contains("Hip", StringComparison.Ordinal) || g.Joint.Contains("Knee", StringComparison.Ordinal) || g.Joint.Contains("Ankle", StringComparison.Ordinal)).Max(g => g.Gap) * 100f);
                    var chest = game.World.GetState(npc.Parts.Chest).Orientation;
                    pitch.Add(MathF.Acos(Math.Clamp(Vector3.Transform(Vector3.UnitY, chest).Y, -1f, 1f)) * 57.3f);
                    pelvis.Add(npc.PelvisPosition.Y - game.Ring.SurfaceHeight);
                    var feet = new[] { npc.Parts.LeftFoot, npc.Parts.RightFoot };
                    for (var j = 0; j < 2; j++)
                    {
                        var s = game.World.GetState(feet[j]);
                        var h = s.Position.Y - game.Ring.SurfaceHeight;
                        if (h > 0.075f)
                        {
                            peak[k, j] = MathF.Max(peak[k, j], h);
                        }
                        else
                        {
                            if (peak[k, j] > 0f)
                            {
                                lifts.Add(peak[k, j]);
                                peak[k, j] = 0f;
                            }

                            slip += (s.LinearVelocity with { Y = 0f }).Length();
                            slipSteps++;
                        }
                    }
                }
            }
        }
        finally
        {
            foreach (var l in ledgers)
            {
                l.Dispose();
            }
        }

        gaps.Sort();
        var s1 = MathF.Max(1, standing);
        pitch.Sort();
        pelvis.Sort();
        return string.Create(CultureInfo.InvariantCulture, $"v {speed / s1:0.00} up {standing / (n * (seconds - 1) * 240f):P0} falls {falls} tray {game.Crowd.Count(c => c.Wields(BoxingGame.WeaponHand))}/5 | gap50/95 {gaps[gaps.Count / 2]:0.0}/{gaps[gaps.Count * 95 / 100]:0.0}cm | ghost up {ghostUp / s1:P0} flat {ghostFlat / s1:P0} turn {100f * ghostTurn / s1:0.0}cm out {outside / s1:P0} | steps/s {lifts.Count / (s1 / 240f):0.0} lift {(lifts.Count > 0 ? 100f * lifts.Average() : 0f):0}cm slip {slip / MathF.Max(1, slipSteps):0.00} tilt50/95 {(pitch.Count > 0 ? pitch[pitch.Count / 2] : 0):0}/{(pitch.Count > 0 ? pitch[(int)(0.95f * pitch.Count)] : 0):0} pelvis {(pelvis.Count > 0 ? pelvis[pelvis.Count / 2] : 0):0.00}");
    }

    private static string Push()
    {
        var text = "";
        foreach (var v in new[] { 0.6f, 1.0f, 1.5f, 2.2f })
        {
            using var game = Game();
            var n = game.Crowd.Count;
            for (var i = 0; i < 200; i++)
            {
                game.Step(default, 1f / 60f);
            }

            var alive = game.Crowd.Select(c => c.State == FighterState.Standing).ToArray();
            Vector3[] ways = [new(v, 0f, 0f), new(0f, 0f, v), new(-v, 0f, 0f), new(0f, 0f, -v), new(0.7f * v, 0f, 0.7f * v)];
            for (var k = 0; k < n; k++)
            {
                foreach (var part in game.Crowd[k].AllParts)
                {
                    game.World.SetLinearVelocity(part, game.World.GetState(part).LinearVelocity + ways[k]);
                }
            }

            var fell = new bool[n];
            for (var i = 0; i < 150; i++)
            {
                game.Step(default, 1f / 60f);
                for (var k = 0; k < n; k++)
                {
                    fell[k] |= game.Crowd[k].State != FighterState.Standing;
                }
            }

            text += $"{v.ToString("0.0", CultureInfo.InvariantCulture)}:" + string.Concat(Enumerable.Range(0, n).Select(k => !alive[k] ? "-" : fell[k] ? "X" : "o")) + " ";
        }

        return text;
    }
}
