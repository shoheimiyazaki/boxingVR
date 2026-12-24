using System.Globalization;
using System.Numerics;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>調べもの（通常の実行から外す）: 長椅子に掛けた客の体の時系列（腰の高さ・座面が受ける重さ・支えの余り・足の位置）。SEAT_HURT = 殴られたことにする時刻 [s]（立ち上がりを見る）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class CrowdSeatProbe
{
    [TestMethod]
    public void Timeline()
    {
        var venue = VenueCatalog.Get("restaurant") with
        {
            Id = "flat", Pieces = [new VenuePiece("floor", [0f, -0.5f, 0f], [30f, 0.5f, 30f]), new VenuePiece("seat", [5f, 0.35f, 5.05f], [0.78f, 0.05f, 0.25f])], Props = [],
            Crowd = [new VenueExtra(VenueExtra.Diner, [5f, 0f, 5f], Seat: 0.4f, FacingDegrees: 180f)],
        };
        using var game = new BoxingGame(corners: new BoxingCorners("a", _ => new StandGuard(), _ => new StandGuard(), Venue: venue));
        var npc = game.Crowd[0];
        var floor = game.Ring.SurfaceHeight;
        Console.WriteLine($"half thigh {npc.HalfExtents.Thigh} pelvis {npc.HalfExtents.Pelvis} total {npc.TotalMass}");
        using var ledger = new Diagnostics.BalanceLedger(game, g => g.Crowd[0]);
        var sums = new Dictionary<string, Vector3>();
        var hurt = float.Parse(Environment.GetEnvironmentVariable("SEAT_HURT") ?? "99", CultureInfo.InvariantCulture);
        for (var i = 0; i < 240 * 8; i++)
        {
            if (i < 48 ? i % 6 == 0 : i % (i >= hurt * 240f ? 24 : 120) == 0)
            {
                var p = npc.PelvisPosition;
                float Fwd(Vector3 v) => Vector3.Dot(v - p, npc.Frame.Forward);
                var (l, r) = (game.World.GetState(npc.Parts.LeftFoot).Position, game.World.GetState(npc.Parts.RightFoot).Position);
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"{i / 240f:0.00} {npc.State.ToString()[0]} hip {p.Y - floor:0.000} seat {npc.SeatBearing:0.00} margin {npc.SupportMargin:0.00} bal {npc.Balance:0.00} upright {npc.Uprightness:0.00} feet ({Fwd(l):0.00},{l.Y - floor:0.00}) ({Fwd(r):0.00},{r.Y - floor:0.00}) com {Fwd(npc.CenterOfMass):0.00} moved {p.X - game.Ring.SurfaceCenter.X - 5f:0.00},{p.Z - game.Ring.SurfaceCenter.Z - 5f:0.00} {npc.LastFallCause} plan {Plan(npc, 0)} {Plan(npc, 1)}"));
            }

            if (i == (int)(hurt * 240f))
            {
                var field = typeof(BoxingGame).GetField("_crowdHurt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
                (((float Sum, int By)[])field.GetValue(game)!)[0] = (6f, 0);
            }

            game.Step(default, 1f / 240f);
            if (ledger.Record(i / 240f, 1f / 240f) is { } frame)
            {
                void Add(string name, Vector3 force) => sums[name] = sums.GetValueOrDefault(name) + (new Vector3(Vector3.Dot(force, npc.Frame.Forward), force.Y, Vector3.Dot(force, npc.Frame.Right)) / 240f);
                foreach (var e in frame.Sources)
                {
                    Add(e.Source, e.Force);
                }

                foreach (var k in game.World.ContactForcesOn(npc.AllParts))
                {
                    var own = npc.AllParts.Contains(k.A);
                    var part = npc.KindOf(own ? k.A : k.B);
                    Add($"contact {part}", (own ? 1f : -1f) * 240f * k.Impulse);
                }
            }

            if (i % 240 == 239)
            {
                Console.WriteLine("   forces fwd/up/right N: " + string.Join("  ", sums.Where(p => p.Value.Length() > 4f).Select(p => $"{p.Key} {p.Value:0}")));
                sums.Clear();
            }
        }
    }

    /// <summary>足の運びが決めた母指球の位置（骨盤から前へ、床から上へ）と、踏み出しているか。</summary>
    private static string Plan(Fighter npc, int foot)
    {
        var walk = (Footwork)typeof(Fighter).GetField("_footwork", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(npc)!;
        var pose = walk.Pose(foot);
        return string.Create(CultureInfo.InvariantCulture, $"({Vector3.Dot(pose.Ball - npc.PelvisPosition, npc.Frame.Forward):0.00},{pose.Swinging}) yaw {pose.Yaw - npc.Frame.YawRadians:0.00} heel {pose.HeelRaise:0.00}");
    }
}
