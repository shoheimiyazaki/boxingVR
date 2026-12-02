using MiniRing.Arena;
using MiniRing.Characters;
using MiniRing.Weapons;

namespace MiniRing.Tests;

[TestClass]
[TestCategory("Probe")]
public sealed class LiteSwordProbe
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(VoxelModel.Full)]
    [DataRow(VoxelModel.Lite)]
    public void SameJinBout(VoxelModel model)
    {
        using var game = Create(model);
        var original = game.Weapons.Where(w => w.Kind == WeaponKind.Katana).ToArray();
        var pieces = new HashSet<int>();
        var before = original.ToDictionary(w => w.Body.BodyId, w => w.Body.Grid.OccupiedBounds()!.Value.HalfExtents.X);
        var removed = 0;
        var snaps = 0;
        var contactCount = 0;
        var bothHeld = 0;
        for (var frame = 0; frame < 40 * 60; frame++)
        {
            game.Step(default, 1f / 60f);
            var time = (frame + 1) / 60f;
            if (original.All(w => game.AllFighters.Any(f => f.WieldedBody(Hand.Right) == w.Body.BodyId || f.WieldedBody(Hand.Left) == w.Body.BodyId)))
            {
                bothHeld++;
            }

            foreach (var hit in game.RecentCuts)
            {
                var swordA = original.Any(w => w.Body == hit.A);
                var swordB = original.Any(w => w.Body == hit.B);
                if (!swordA && !swordB)
                {
                    continue;
                }

                contactCount++;
                var lost = (swordA ? hit.RemovedA.Count : 0) + (swordB ? hit.RemovedB.Count : 0);
                removed += lost;
                var broke = (swordA && hit.SnappedA is not null ? 1 : 0) + (swordB && hit.SnappedB is not null ? 1 : 0);
                snaps += broke;
                if (broke > 0 || lost > 0)
                {
                    TestContext.WriteLine($"{model} {time:F3} s contact {hit.A.BodyId}/{hit.B.BodyId} sword {swordA}/{swordB} snap {broke}, removed {lost}, force {hit.Force:F2} N, approach {hit.ApproachSpeed:F3} m/s, face {hit.FaceA}/{hit.FaceB}");
                }
            }

            foreach (var weapon in game.Weapons.Where(w => w.IsPiece && w.Kind == WeaponKind.Katana))
            {
                if (pieces.Add(weapon.Body.BodyId))
                {
                    var bounds = weapon.Body.Grid.OccupiedBounds()!.Value;
                    TestContext.WriteLine($"{model} {time:F3} s piece {weapon.Body.BodyId}: {weapon.Body.Grid.FilledCount} cells, length {2f * bounds.HalfExtents.X:F3} m");
                }
            }

            foreach (var weapon in original)
            {
                var id = weapon.Body.BodyId;
                var half = weapon.Body.Grid.OccupiedBounds()?.HalfExtents.X ?? 0f;
                if (before[id] - half >= 0.02f)
                {
                    TestContext.WriteLine($"{model} {time:F3} s original {id}: length {2f * before[id]:F3} -> {2f * half:F3} m");
                    before[id] = half;
                }
            }
        }

        TestContext.WriteLine($"{model} totals: {contactCount} contacts, {snaps} beam breaks, {removed} cells removed, {pieces.Count} pieces, both held {bothHeld / 60f:F3} s");
    }

    internal static BoxingGame Create(VoxelModel model)
    {
        var jin = CharacterRoster.Get("jin");
        var boxer = RosterLeague.ContenderOf(jin, jin.Id, null);
        var corners = VideoMaker.Corners(boxer, boxer, 1, jin.Wear, jin.Wear, jin.Weapon, jin.Weapon,
            s => boxer.Create(s), s => boxer.Create(s), referee: false);
        corners = TvShowRules.Stage(VideoMaker.WithCharacters(corners, jin, jin), Organization.Default);
        return new BoxingGame(seed: 1, corners: corners, voxelModel: model);
    }
}
