using System.Globalization;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// 調査用（2026-12-20、関節でちぎれた手足の出血）: 標準の体の部位ごとの動脈の管と、手足が外れる道（刃で断つ・肘の肉がちぎれる・骨が折れて肉が後で切れる）ごとの、
/// 出血の源（<see cref="Fighter.BleedSources"/>）・速さ・描画の口（<see cref="Fighter.WriteBleedOutlets"/>）の時系列。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class JointTearBleedProbe
{
    [TestMethod]
    public void ArteryTable()
    {
        using var game = BleedWound.Match();
        var body = game.Cpu.Voxels!;
        var map = Vasculature.Of(body);
        foreach (var part in body.Parts)
        {
            var tubes = map.TubesOf(part).ToList();
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{part.Kind,-10}#{part.Body.BodyId,-4} dims={part.Body.Grid.Dimensions} tubes={tubes.Count} {string.Join(" | ", tubes.Select(t => $"cells={t.Cells} slices={t.Slices} thick={t.Thickest} share={t.Share:F2}"))}"));
        }
    }

    [TestMethod]
    [DataRow("blade-upper")]
    [DataRow("blade-forearm")]
    [DataRow("blade-thigh")]
    [DataRow("tear-elbow")]
    [DataRow("bent-release-upper")]
    [DataRow("bent-release-shin")]
    public void TimeCourse(string how)
    {
        using var game = BleedWound.Match();
        var cpu = game.Cpu;
        var p = cpu.Parts;
        var body = cpu.Voxels!;
        switch (how)
        {
            case "blade-upper":
                BleedWound.Sever(body.PartOf(p.LeftUpperArm)!, 0);
                break;
            case "blade-forearm":
                BleedWound.Sever(body.PartOf(p.LeftForearm)!, 0);
                break;
            case "blade-thigh":
                BleedWound.Sever(body.PartOf(p.LeftThigh)!, 1);
                break;
            case "tear-elbow":
                game.BreakBone(cpu, body.BreakJointTorn(p.LeftUpperArm)!, 1f, "joint-torn");
                break;
            case "bent-release-upper":
            case "bent-release-shin":
            {
                var leg = how.EndsWith("shin", StringComparison.Ordinal);
                var id = leg ? p.LeftShin : p.LeftUpperArm;
                var dims = body.PartOf(id)!.Body.Grid.Dimensions;
                var broken = body.BreakBent(id, new Aigis.Physics.Voxels.VoxelBreak(leg ? 1 : 0, (leg ? dims.Y : dims.X) / 2, true, 2f))!;
                game.BreakBone(cpu, broken, 1f);
                for (var k = 0; k < 60; k++)
                {
                    game.Step(default, 1f / 60f);
                }

                Report(game, "1 s after break (hanging)");
                var removed = new List<Aigis.Foundation.Voxels.RemovedVoxel>();
                foreach (var cell in broken.Bridge!.Cells)
                {
                    broken.Bridge.Stub.Grid.Break(cell.StubIndex, removed);
                }

                break;
            }
            default:
                throw new ArgumentException(how);
        }

        var step = 1f / 60f;
        for (var t = 0f; t < 6f; t += step)
        {
            game.Step(default, step);
            if (MathF.Abs(t % 1f) < step * 0.5f || t < 0.05f)
            {
                Report(game, string.Create(CultureInfo.InvariantCulture, $"t={t:F2}"));
            }
        }
    }

    private static void Report(BoxingGame game, string label)
    {
        var cpu = game.Cpu;
        var outlets = new List<BleedOutlet>();
        cpu.WriteBleedOutlets(outlets);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{label} bleed={cpu.BleedRate * 1e6f:F2} ml/s lost={cpu.BloodLoss:P2} outlets={outlets.Count} [{string.Join(", ", outlets.Select(o => $"{o.Part.Kind}#{o.Part.Body.BodyId} {o.Rate * 1e6f:F2} local=({o.LocalWound.X:F3},{o.LocalWound.Y:F3},{o.LocalWound.Z:F3}) half=({o.Part.Body.Grid.HalfExtents.X:F3},{o.Part.Body.Grid.HalfExtents.Y:F3},{o.Part.Body.Grid.HalfExtents.Z:F3}) filled={NearFilled(o)}"))}]"));
        foreach (var s in cpu.BleedSources().Where(s => s.Open > 0f || s.Rate > 0f))
        {
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"    {s.Name,-16} rate={s.Rate * 1e6f,7:F2} ml/s open={s.Open * 1e6f:F3} mm² plug={s.Plug * 1e6f:F3}"));
        }
    }

    /// <summary>傷の口から 2 セル以内に物質があるか（口が空中に浮いていないか）。</summary>
    private static bool NearFilled(BleedOutlet o)
    {
        var grid = o.Part.Body.Grid;
        var cell = grid.CellSize;
        for (var dz = -2; dz <= 2; dz++)
        {
            for (var dy = -2; dy <= 2; dy++)
            {
                for (var dx = -2; dx <= 2; dx++)
                {
                    var i = grid.CellAt(o.LocalWound + new System.Numerics.Vector3(dx * cell.X, dy * cell.Y, dz * cell.Z));
                    if (i >= 0 && grid.MaterialAt(i) != 0)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }
}
