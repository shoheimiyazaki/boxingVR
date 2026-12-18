using System.Numerics;
using Aigis.Foundation.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 調査用（スパイク、docs/plans/ELBOW_SEVER_DESIGN.md 案 A）: 肘の関節の面の組（<c>JointHeld</c>）をすべて断ったとき、体の後始末は
/// 今の道（<c>BreakIfSevered</c> → <c>（削除した旧規則: 骨の端の先の 1 スライス）</c> → <c>BreakBone</c>）と同じになるか。通常の実行から外す。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class ElbowJointProbe
{
    private static bool NoWeapon;

    private static BoxingGame TwoHandedClub() => NoWeapon ? new(seed: 1, corners: new BoxingCorners("g", _ => new StandGuard(), _ => new StandGuard())) :
        new(seed: 1, corners: new BoxingCorners("bat", _ => new StandGuard(), _ => new StandGuard(), CpuWeapon: WeaponKind.WoodenClub, CpuTwoHanded: true));

    private static void Play(BoxingGame game, float seconds)
    {
        for (var t = 0f; t < seconds; t += 1f / 60f)
        {
            game.Step(default, 1f / 60f);
        }
    }

    private static string Report(BoxingGame game, string label)
    {
        var cpu = game.Cpu;
        var hand = BoxingGame.WeaponHand;
        var upper = cpu.UpperArmId(hand);
        var fore = cpu.ForearmId(hand);
        var (total, held) = cpu.Voxels!.JointContactCount(upper, fore);
        var shoulder = game.World.GetState(upper).Position;
        var forearm = game.World.GetState(fore).Position;
        return $"{label}: elbow pairs {held}/{total}, hold {cpu.Voxels.JointHold(upper, fore):0} N (of which now),  ArmSevered(weapon)={cpu.ArmSevered(hand)}, Owns(forearm)={cpu.Owns(fore)}, Wields(support)={cpu.Wields(BoxingGame.SupportHand)}, " +
               $"Wields(weapon)={cpu.Wields(hand)}, fragments={cpu.Voxels!.Fragments.Count}, upperFilled={cpu.Voxels.PartOf(upper)!.Body.Grid.FilledCount}, RecentSevers={game.RecentSevers.Count}, BrokenBones={game.BrokenBones.Count}, forearmDistance={Vector3.Distance(forearm, shoulder):0.000}, message='{game.Message}'";
    }

    [TestMethod]
    public void Probe_TheWholeElbowFace_VersusTheOldOneCellSlice()
    {
        Run();
        NoWeapon = true;
        Console.WriteLine("---- no weapon ----");
        Run();
        NoWeapon = false;
    }

    private static void Run()
    {
        // 旧: 骨の端の先の 1 スライスだけを斬り取る（今の （削除した旧規則: 骨の端の先の 1 スライス） の道）。
        using (var game = TwoHandedClub())
        {
            Play(game, 1.678f);
            var upper = game.Cpu.UpperArmId(BoxingGame.WeaponHand);
            var part = game.Cpu.Voxels!.PartOf(upper)!;
            var grid = part.Body.Grid;
            var n = grid.Dimensions.X;
            bool HasBone(int s) => Enumerable.Range(0, grid.CellCount).Any(i => grid.Coordinates(i).X == s && grid.MaterialAt(i) != 0 && grid.Palette[grid.MaterialAt(i)].Tissue == VoxelTissue.Bone);
            var beyond = part.DistalHigh ? Enumerable.Range(0, n).Last(HasBone) + 1 : Enumerable.Range(0, n).First(HasBone) - 1;
            var removed = new List<RemovedVoxel>();
            var cells = Enumerable.Range(0, grid.CellCount).Where(i => grid.Coordinates(i).X == beyond && grid.MaterialAt(i) != 0).ToList();
            foreach (var i in cells) { grid.Break(i, removed); }
            Console.WriteLine($"OLD path: carved slice {beyond} ({cells.Count} cells) of {grid.CellCount - 0} grid cells, distalHigh={part.DistalHigh}");
            Console.WriteLine(Report(game, "  before step"));
            if (game.Cpu.Voxels!.BreakIfSevered(upper) is { } broken) { game.BreakBone(game.Cpu, broken, 1f); }
            Play(game, 1.0f);
            Console.WriteLine(Report(game, "  after 1 s"));
        }

        // 新: 肘の側の端から k 枚の肉のスライス（骨は残す）を削る。BreakIfSevered は呼ばず、毎歩の SplitDisconnected（JointHeld）に任せる。
        foreach (var k in new[] { 1, 3, 6, 10, 16 })
        {
            using var game = TwoHandedClub();
            Play(game, 1.678f);
            var hand = BoxingGame.WeaponHand;
            var upper = game.Cpu.UpperArmId(hand);
            var part = game.Cpu.Voxels!.PartOf(upper)!;
            var grid = part.Body.Grid;
            var n = grid.Dimensions.X;
            var removed = new List<RemovedVoxel>();
            var carvedCells = 0;
            for (var s = 0; s < k; s++)
            {
                var slice = part.DistalHigh ? n - 1 - s : s;
                foreach (var i in Enumerable.Range(0, grid.CellCount).Where(i => grid.Coordinates(i).X == slice && grid.MaterialAt(i) != 0 && grid.Palette[grid.MaterialAt(i)].Tissue != VoxelTissue.Bone).ToList())
                {
                    grid.Break(i, removed);
                    carvedCells++;
                }
            }

            Play(game, 1.0f);
            Console.WriteLine(Report(game, $"NEW elbow-end flesh slices k={k} ({carvedCells} cells)") + $" BreakIfSevered would say: {(game.Cpu.Voxels!.BreakIfSevered(upper) is { } b ? "cut" : "null")}");
        }
    }

    [TestMethod]
    public void Probe_HoldingForce_AsTheElbowFleshIsCarvedOneCellAtATime()
    {
        using var game = TwoHandedClub();
        Play(game, 1.678f);
        var hand = BoxingGame.WeaponHand;
        var upper = game.Cpu.UpperArmId(hand);
        var fore = game.Cpu.ForearmId(hand);
        var body = game.Cpu.Voxels!;
        var part = body.PartOf(upper)!;
        var grid = part.Body.Grid;
        var n = grid.Dimensions.X;
        var f0 = body.JointHold(upper, fore);
        Console.WriteLine($"F0 = {f0:0} N, upper arm cells {grid.FilledCount}, forearm mass {game.World.GetMass(fore):0.00} kg");
        var removed = new List<RemovedVoxel>();
        var count = 0;
        var order = Enumerable.Range(0, grid.CellCount).Where(i => grid.MaterialAt(i) != 0 && grid.Palette[grid.MaterialAt(i)].Tissue == VoxelTissue.Flesh)
            .OrderBy(i => part.DistalHigh ? n - 1 - grid.Coordinates(i).X : grid.Coordinates(i).X).ToList();
        foreach (var i in order)
        {
            if (grid.MaterialAt(i) == 0) { continue; }
            grid.Break(i, removed);
            count++;
            var hold = body.JointHold(upper, fore);
            if (count <= 24 || count % 10 == 0 || hold == 0)
            {
                Console.WriteLine($"  removed {count,3} flesh cells from the elbow end: hold {hold,5:0} N ({hold / f0:P0}), pairs held {body.JointContactCount(upper, fore).Held}/{body.JointContactCount(upper, fore).Total}");
            }

            if (hold == 0) { break; }
        }
    }
}
