using Aigis.Foundation.Voxels;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 切り離された破片の血（<see cref="BodyBlood.TrackDetached"/>、描画だけ）: 断面から本体と同じ膜へにじみ出し、流れ、滴り、尽きる。断面が無ければ何も出ない。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class DetachedBloodTests
{
    private static VoxelPart ArmWithCutFace(BoxingGame game, bool cut)
    {
        var part = game.Cpu.Voxels!.PartOf(game.Cpu.UpperArmId(Hand.Left))!;
        if (cut)
        {
            var grid = part.Body.Grid;
            var removed = new List<RemovedVoxel>();
            var slice = grid.Dimensions.X / 2;
            for (var i = 0; i < grid.CellCount; i++)
            {
                if (grid.Coordinates(i).X == slice && grid.MaterialAt(i) != 0)
                {
                    grid.Break(i, removed);
                }
            }
        }

        return part;
    }

    private static (int Wet, int Drips, float DripVolume) Run(VoxelPart part, float seconds)
    {
        var blood = new BodyBlood { VolumeScale = BloodLook.Default.VisualBloodVolumeMultiplier };
        var streams = new BloodStreams(new BloodNoise());
        var noise = new BloodNoise();
        var landed = new List<BloodStreams.Parcel>();
        const float dt = 1f / 60f;
        var look = BloodLook.Default;
        var peak = 0;
        for (var t = 0f; t < seconds; t += 1f / 60f)
        {
            blood.Prepare([]);
            blood.TrackDetached([part], look);
            blood.MoveTips(dt);
            blood.Pour(dt, 0f, streams, noise, look);
            streams.Step(dt, -1f, landed, null, look);
            blood.Step(dt, t, look);
            peak = Math.Max(peak, blood.WetCells);
        }

        return (peak, landed.Count, landed.Sum(p => p.Volume) + streams.AirborneVolume());
    }

    [TestMethod]
    public void ACutOffPiece_SeepsBloodFromItsCutFace_ThatFlowsAndDripsLikeTheBody()
    {
        using var game = WeaponDrills.StillMatch();
        var part = ArmWithCutFace(game, cut: true);
        var (wet, drips, volume) = Run(part, 10f);
        Assert.IsTrue(wet > 0, "断面のセルが血で濡れる");
        Assert.IsTrue(drips > 0, "溜まった血は滴になって落ちる");
        var expected = 0f;
        var grid = part.Body.Grid;
        var cell = grid.CellSize.X * grid.CellSize.Y * grid.CellSize.Z;
        for (var i = 0; i < grid.CellCount; i++)
        {
            expected += grid.MaterialAt(i) != 0 ? cell : 0f;
        }

        expected *= BloodLook.Default.FragmentBloodFraction * BloodLook.Default.VisualBloodVolumeMultiplier;
        Assert.IsTrue(volume <= expected * 1.001f, "滴になった血は破片が抱えていた量を超えない（出どころの無い血を作らない）");
    }

    [TestMethod]
    public void AnIntactPiece_HasNoCutFace_AndSeepsNothing()
    {
        using var game = WeaponDrills.StillMatch();
        var part = ArmWithCutFace(game, cut: false);
        var (wet, drips, _) = Run(part, 5f);
        Assert.AreEqual(0, wet, "切られていない面（元の表面）からはにじまない");
        Assert.AreEqual(0, drips);
    }
}
