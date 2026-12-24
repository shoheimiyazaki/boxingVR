using System.Globalization;
using System.Numerics;
using Aigis.Physics.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 剣が横の打撃で折れる力（2026-12-19、「剣が折れやすすぎる」の調査）。自由な梁として、刃の途中を横（平たい面・刃の筋の向き）に押して、
/// 折れる最小の力と折れる位置を数字にする。実際の試合の打撃（ロングソードへの 3.7〜5.3 kN）と比べる。
/// </summary>
[TestClass]
[TestCategory("Probe")]
public sealed class SwordSnapProbe
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void BreakingForce_AlongTheBlade()
    {
        foreach (var kind in new[] { WeaponKind.Longsword, WeaponKind.IronSword, WeaponKind.Katana })
        {
            var grid = Weapon.Build(kind);
            var half = grid.HalfExtents;
            var iron = grid.Palette[1].MechanicsOrDefault;
            TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{kind}: half {half.X:0.000}/{half.Y:0.000}/{half.Z:0.000} m, cells {grid.FilledCount}, palette1 tensile {iron.Tensile / 1e6f:0} MPa"));
            foreach (var (name, dir) in new[] { ("Y", Vector3.UnitY), ("Z", Vector3.UnitZ) })
            {
                foreach (var frac in Fractions)
                {
                    var at = new Vector3(half.X * frac, 0f, 0f);
                    // 自由な梁（物が飛んでいる前提）と、握りに腕の質量 3 kg をつないだ梁（体の版 154: 手の支え）。
                    var (freeForce, freeAt) = BreakingAt(grid, at, dir, null);
                    var (heldForce, heldAtSlice) = BreakingAt(grid, at, dir, new BeamHold(new Vector3(Weapon.GripOf(kind).X, 0f, 0f), 3f));
                    string Pos(VoxelBreak? w) => w is { } b ? (-half.X + ((b.Slice + 0.5f) * grid.CellSize.X)).ToString("0.000", CultureInfo.InvariantCulture) : "-";
                    TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
                        $"  push {name} at x={at.X:0.00} m: free breaks at {freeForce:0} N (section x={Pos(freeAt)}), held 3 kg {heldForce:0} N (x={Pos(heldAtSlice)})"));
                }
            }
        }
    }

    private static readonly float[] Fractions = [-0.9f, -0.5f, 0f, 0.5f, 0.9f];

    private static (float Force, VoxelBreak? Where) BreakingAt(Aigis.Foundation.Voxels.VoxelGrid grid, Vector3 at, Vector3 dir, BeamHold? hold)
    {
        var lo = 1f;
        var hi = 1e7f;
        VoxelBreak? where = null;
        for (var i = 0; i < 50; i++)
        {
            var f = MathF.Sqrt(lo * hi);
            var worst = VoxelBending.WorstBend(grid, at, dir * f, hold: hold);
            if (worst is { Ratio: >= 1f }) { hi = f; where = worst; } else { lo = f; }
        }

        return (hi, where);
    }

    [TestMethod]
    public void Sections_AlongTheLongsword()
    {
        var grid = Weapon.Build(WeaponKind.Longsword);
        var (nx, ny, nz) = (grid.Dimensions.X, grid.Dimensions.Y, grid.Dimensions.Z);
        TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Longsword cells {nx}x{ny}x{nz}, cell {grid.CellSize.X * 1000f:0.0} mm"));
        for (var x = 0; x < nx; x += 4)
        {
            int n = 0, y0 = int.MaxValue, y1 = -1, z0 = int.MaxValue, z1 = -1;
            for (var y = 0; y < ny; y++)
            {
                for (var z = 0; z < nz; z++)
                {
                    if (grid.MaterialAt(grid.Index(x, y, z)) == 0) { continue; }
                    n++;
                    (y0, y1, z0, z1) = (Math.Min(y0, y), Math.Max(y1, y), Math.Min(z0, z), Math.Max(z1, z));
                }
            }

            TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"  slice {x,3} x={-grid.HalfExtents.X + ((x + 0.5f) * grid.CellSize.X):0.000} m: cells {n,3}  Y {(n > 0 ? (y1 - y0 + 1) : 0)} cells  Z {(n > 0 ? (z1 - z0 + 1) : 0)} cells"));
        }
    }

    /// <summary>
    /// 打撃のエネルギーでしなり切るまでの力（√(2Ek)）の k: 平均の断面から出す式（48 E I / L³）と、折れの判定と同じモーメントの分布から出すたわみやすさを並べる。
    /// 「折れるエネルギー」は、その k で折れる力に届くのに要る打撃のエネルギー。
    /// </summary>
    [TestMethod]
    public void Stiffness_MeanSectionAgainstSectionMoments()
    {
        foreach (var kind in new[] { WeaponKind.Longsword, WeaponKind.IronSword, WeaponKind.Katana, WeaponKind.Staff, WeaponKind.WoodenClub, WeaponKind.Jo,
            WeaponKind.IronPipe, WeaponKind.Bottle, WeaponKind.Plank, WeaponKind.Chair, WeaponKind.Table, WeaponKind.Plate, WeaponKind.Cup, WeaponKind.Tray })
        {
            var grid = Weapon.Build(kind);
            foreach (var (name, dir) in new[] { ("Y", Vector3.UnitY), ("Z", Vector3.UnitZ) })
            {
                foreach (var frac in Fractions)
                {
                    var at = new Vector3(grid.HalfExtents.X * frac, 0f, 0f);
                    var mean = VoxelBending.BeamStiffness(grid, dir)!.Value;
                    var own = 1f / VoxelBending.Compliance(grid, at, dir, out var worst)!.Value;
                    var breaks = 1f / worst!.Value.Ratio;
                    TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture,
                        $"{kind,-10} push {name} x={at.X,5:0.00}: k mean {mean / 1000f,8:0.0} own {own / 1000f,8:0.0} kN/m (x{mean / own:0.00}); breaks at {breaks:0} N; energy to break: mean {breaks * breaks / (2f * mean):0.0} J, own {breaks * breaks / (2f * own):0.0} J"));
                }
            }
        }
    }
}
