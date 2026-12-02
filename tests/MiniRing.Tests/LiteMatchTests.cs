using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels.Lite;
using MiniRing.Arena;
using MiniRing.Bots;
using MiniRing.Replay;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

[TestClass]
public sealed class LiteMatchTests
{
    [TestMethod]
    public void LiteRecordingReplaysWithTheRecordedModel()
    {
        using var game = new BoxingGame(corners: BotCatalog.Corners("swarmer") with { RedBotStyle = BotCatalog.Swarmer },
            voxelModel: VoxelModel.Lite);
        using var stream = new MemoryStream();
        using (var recorder = new ReplayRecorder(stream, game, "test"))
        {
            for (var i = 0; i < ReplayRecorder.ChecksumInterval * 2; i++)
            {
                recorder.Step(game, default, 1f / 60f);
            }
        }

        var data = ReplayFile.Read(new MemoryStream(stream.ToArray()));
        Assert.AreEqual(VoxelModel.Lite, data.Header.VoxelModel);
        var settings = data.Header.MatchSettings!;
        Assert.AreEqual(LiteVoxel.Version, settings.LiteVersion);
        var result = ReplayPlayer.Verify(data);
        Assert.IsTrue(result.Reproduced);
        Assert.AreEqual(2, result.ChecksumsMatched);
        var wrong = data with { Header = data.Header with { MatchSettings = settings with { LiteVersion = LiteVoxel.Version + 1 } } };
        Assert.ThrowsExactly<InvalidDataException>(() => new ReplayPlayer(wrong));
        using var malformed = WriteHeader(wrong.Header);
        Assert.ThrowsExactly<InvalidDataException>(() => ReplayFile.Read(malformed));
    }

    [TestMethod]
    public void ALaunchedBladeDamagesTheLiveMatch()
    {
        using var game = new BoxingGame(corners: new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()),
            voxelModel: VoxelModel.Lite);
        for (var i = 0; i < 101; i++)
        {
            game.Step(default, 1f / 60f);
        }

        var shot = WeaponDrills.Trials.Single(t => t.Name == "sword-hard").Setup(game);
        var cellLoss = 0;
        for (var i = 0; i < 30; i++)
        {
            game.Step(default, 1f / 60f);
            cellLoss += game.RecentCuts.Where(hit => hit.A == shot.Weapon.Body).Sum(hit => hit.RemovedB.Count);
        }

        Assert.IsGreaterThan(0, cellLoss);
    }

    [TestMethod]
    public async Task AnOldFullRecordingOverridesTheLiteHost()
    {
        await Task.Run(() =>
        {
            string[] args = ["--voxel-model", "lite"];
            VoxelModelSelection.Take(ref args);
            using var game = new BoxingGame(voxelModel: VoxelModel.Full);
            using var recording = new MemoryStream();
            using (var recorder = new ReplayRecorder(recording, game, "test"))
            {
                for (var i = 0; i < ReplayRecorder.ChecksumInterval; i++)
                {
                    recorder.Step(game, default, 1f / 60f);
                }
            }

            var data = ReplayFile.Read(new MemoryStream(recording.ToArray()));
            var settings = data.Header.MatchSettings! with { Model = null };
            using var old = WriteHeader(data.Header with { MatchSettings = settings }, format: 15);
            var legacy = ReplayFile.Read(old);
            Assert.AreEqual(VoxelModel.Full, legacy.Header.VoxelModel);
            var result = ReplayPlayer.Verify(data with { Header = legacy.Header });
            Assert.IsTrue(result.Reproduced);
            Assert.AreEqual(1, result.ChecksumsMatched);
        });
    }

    [TestMethod]
    public void PartialHealthFollowsAnExtractedCellAndAReposedHand()
    {
        var grid = new VoxelGrid(BoxerAnatomy.Palette, new Vector3(0.1f), (4, 2, 2), (_, _) => BoxerAnatomy.HandBone);
        var original = grid.Index(2, 0, 0);
        var health = LiteHealth.Empty.At(grid, original) / 2;
        LiteDamage.ApplyPersistent(grid, 1, [new LiteDamageEvent(0, 1, original, health)], new List<RemovedVoxel>());
        Assert.IsLessThan(grid.Palette[BoxerAnatomy.HandBone].Toughness, grid.HealthAt(original));
        var fragment = grid.Extract([original])!.Value.Piece;
        Assert.AreEqual(0, grid.FixedHealthAt(original));
        Assert.AreEqual(health, fragment.FixedHealthAt(0));

        var hand = new BareHandState().Placed(HandSkeleton.PoseOf(HandShape.Seiken), out var open);
        var parent = Enumerable.Range(0, hand.Placement.Count).First(i => open.MaterialAt(hand.Placement[i]) == BoxerAnatomy.HandBone);
        open.SetFixedHealth(hand.Placement[parent], health);
        var captured = hand.Capture(open).Placed(HandSkeleton.PoseOf(HandShape.KnifeHand), out var reposed);
        Assert.AreEqual(health, reposed.FixedHealthAt(captured.Placement[parent]));
    }

    private static MemoryStream WriteHeader(ReplayHeader header, int format = ReplayFile.Version)
    {
        var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        ReplayFile.WriteHeader(writer, header);
        stream.Position = 4;
        writer.Write(format);
        stream.Position = 0;
        return stream;
    }
}

[TestClass]
[TestCategory("slow")]
public sealed class LiteMatchStabilityTests
{
    [TestMethod]
    public void InitialJinExchangesDoNotSnapAWholeBlade()
    {
        using var game = LiteSwordProbe.Create(VoxelModel.Lite);
        var blades = game.Weapons.Where(w => w.Kind == WeaponKind.Katana).Select(w => w.Body).ToHashSet();
        var length = blades.First().Grid.OccupiedBounds()!.Value.HalfExtents.X;
        for (var i = 0; i < 6 * 60; i++)
        {
            game.Step(default, 1f / 60f);
            Assert.IsFalse(game.RecentCuts.Any(hit => (blades.Contains(hit.A) && hit.SnappedA is not null)
                || (blades.Contains(hit.B) && hit.SnappedB is not null)), $"Blade bent past its limit at {(i + 1) / 60f:F2} s.");
            foreach (var piece in game.Weapons.Where(w => w.IsPiece && w.Kind == WeaponKind.Katana))
            {
                var pieceLength = piece.Body.Grid.OccupiedBounds()?.HalfExtents.X ?? 0f;
                Assert.IsLessThan(length / 2f, pieceLength, $"Blade broke off at {(i + 1) / 60f:F2} s.");
            }
        }
    }

    [TestMethod]
    public void KickAndElbowReachTheirExistingScorePaths()
    {
        var kick = KickContactTests.Run(KickTechnique.Front, voxelModel: VoxelModel.Lite);
        var elbow = ElbowContactTests.Run(ElbowTechnique.Horizontal, voxelModel: VoxelModel.Lite);
        Assert.IsGreaterThan(0, kick.Hits, $"Closest ankle to aim was {kick.MinAnkleToTarget:F3} m.");
        Assert.IsGreaterThan(0, elbow.Hits, ElbowContactTests.Describe("Lite", elbow));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void BothFistControllersReachTheLiteScorePath(bool voxelGloves)
    {
        var hit = ElbowContactTests.RunPunch(Technique.Cross, 1f, 0.7553f, VoxelModel.Lite, voxelGloves);
        Assert.IsGreaterThan(0, hit.Hits, ElbowContactTests.Describe("Lite", hit));
    }

    [TestMethod]
    [DataRow("katana")]
    [DataRow("fist")]
    [DataRow("royale")]
    public async Task AMinuteOfLiveSimulationStaysFiniteAndInTheArena(string scene)
    {
        await Task.Run(() =>
        {
            string[] args = ["--voxel-model", "lite"];
            VoxelModelSelection.Take(ref args);
            using var game = PerfCommand.Create(scene, seed: 1);
            var touches = 0;
            for (var frame = 0; frame < 60 * 60; frame++)
            {
                game.Step(default, 1f / 60f);
                touches += game.RecentCuts.Count;
                foreach (var body in game.World.SnapshotDynamics())
                {
                    Assert.IsTrue(float.IsFinite(body.Position.LengthSquared()) && float.IsFinite(body.Orientation.LengthSquared())
                        && float.IsFinite(body.LinearVelocity.LengthSquared()) && float.IsFinite(body.AngularVelocity.LengthSquared()),
                        $"{scene}, frame {frame}, body {body.Id}");
                }

                foreach (var fighter in game.AllFighters)
                {
                    Assert.IsLessThan(15f, Vector3.Distance(fighter.PelvisPosition, BoxingGame.RingCenter), $"frame {frame}");
                    Assert.IsLessThan(35f, game.World.GetState(fighter.Parts.Pelvis).LinearVelocity.Length(), $"frame {frame}");
                }
            }

            Assert.IsGreaterThan(0, touches);
        });
    }
}
