using System.Globalization;
using System.Text;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>調査用（2026-12-25、頸動脈の深さ）: 首の段ごとの横断面（上から見る。上が体の前）を、頭の格子と重ねた顔の層で並べて出す。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class NeckSectionProbe
{
    [TestMethod]
    public void Sections()
    {
        using var game = BleedWound.Match();
        var body = game.Cpu.Voxels!;
        var head = body.PartOf(game.Cpu.Parts.Head)!;
        var grid = head.Body.Grid;
        var face = body.Face!.Body.Grid;
        var walls = Vasculature.Of(body).CellsOf(head).ToHashSet();
        var (nx, ny, nz) = grid.Dimensions;
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"head {grid.Dimensions} cell {grid.CellSize.X * 1000f:F1} mm, face {face.Dimensions} cell {face.CellSize.X * 1000f:F1} mm"));
        for (var y = 0; y < Math.Min(ny, 9); y++)
        {
            Console.WriteLine($"-- row {y}");
            for (var z = nz - 1; z >= 0; z--)
            {
                var line = new StringBuilder();
                for (var x = 0; x < nx; x++)
                {
                    var i = grid.Index(x, y, z);
                    line.Append(walls.Contains(i) ? 'A' : Letter(grid.AtIndex(i)));
                }

                line.Append("   ");
                for (var x = 0; x < nx * 2; x++)
                {
                    line.Append(Letter(face.At(x, y * 2, z * 2)));
                }

                Console.WriteLine($"{z,3} {line}");
            }
        }
    }

    /// <summary>
    /// 首の段の肉のセルごとに、向きごとの深さ [mm]（セルの真ん中から体の外まで。頭の格子・顔の層・胸を合わせ、途中のすき間も通る）。
    /// 水平の角は 0 = 真正面、90 = その側の真横、180 = 真後ろ。下向きは、あごの下から見上げる向きの深さ。A = 頸動脈の壁。
    /// </summary>
    [TestMethod]
    [DataRow("jin")]
    [DataRow("dmitri")]
    [DataRow("albert")]
    public void DepthByDirection(string id)
    {
        var c = Characters.CharacterRoster.Get(id);
        using var game = new BoxingGame(seed: 1, corners: new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard())
        {
            PlayerBody = c.Build, PlayerWear = c.Wear, PlayerLook = c.Look, PlayerFaceSpec = c.Face, Referee = false,
        });
        var body = game.Player.Voxels!;
        var head = body.PartOf(game.Player.Parts.Head)!;
        var chest = body.PartOf(game.Player.Parts.Chest)!;
        var grid = head.Body.Grid;
        var walls = Vasculature.Of(body).CellsOf(head).ToHashSet();
        var layers = body.Layers.Where(l => l.Body.BodyId == head.Body.BodyId || l.Body.BodyId == chest.Body.BodyId)
            .Select(l => { System.Numerics.Matrix4x4.Invert(l.Body.GridToWorld(), out var m); return (l.Body.Grid, Inverse: m); }).ToList();
        bool Filled(System.Numerics.Vector3 w) => layers.Any(l =>
        {
            var p = (System.Numerics.Vector3.Transform(w, l.Inverse) + l.Grid.HalfExtents) / l.Grid.CellSize;
            var (x, y, z) = ((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y), (int)MathF.Floor(p.Z));
            return x >= 0 && y >= 0 && z >= 0 && x < l.Grid.Dimensions.X && y < l.Grid.Dimensions.Y && z < l.Grid.Dimensions.Z && l.Grid.At(x, y, z) != 0;
        });

        var toWorld = head.Body.GridToWorld();
        var angles = new[] { 0, 30, 45, 60, 90, 135 };
        Console.WriteLine($"== {id}  (pitch 0: {string.Join("/", angles)}   pitch -30: 同じ)");
        for (var i = 0; i < grid.CellCount; i++)
        {
            var (x, y, z) = grid.Coordinates(i);
            if (y is < 2 or > 3 || z < grid.Dimensions.Z * 4 / 10 || grid.AtIndex(i) != BoxerAnatomy.Muscle)
            {
                continue;
            }

            var from = System.Numerics.Vector3.Transform(grid.CellCenter(x, y, z), toWorld);
            var side = grid.CellCenter(x, y, z).X < 0f ? -1f : 1f;
            string Row(float pitch) => string.Join("/", angles.Select(a =>
            {
                var (s, co) = MathF.SinCos(a * MathF.PI / 180f);
                var (ps, pc) = MathF.SinCos(pitch * MathF.PI / 180f);
                var d = System.Numerics.Vector3.TransformNormal(new System.Numerics.Vector3(side * s * pc, ps, co * pc), toWorld);
                var last = 0f;
                for (var t = 0.002f; t < 0.25f; t += 0.002f)
                {
                    last = Filled(from + (d * t)) ? t : last;
                }

                return (last * 1000f).ToString("F0", CultureInfo.InvariantCulture);
            }));
            Console.WriteLine($"   {(walls.Contains(i) ? 'A' : ' ')} ({x},{y},{z})  {Row(0f)}   {Row(-30f)}");
        }
    }

    private static char Letter(byte m) => m switch
    {
        0 => '.',
        BoxerAnatomy.Bone => 'B',
        BoxerAnatomy.Cord => 'C',
        BoxerAnatomy.Muscle => 'm',
        BoxerAnatomy.Skin => 's',
        BoxerAnatomy.Brain => 'b',
        _ => '?',
    };
}
