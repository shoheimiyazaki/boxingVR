using System.Numerics;
using System.Runtime.CompilerServices;
using Aigis.Physics;
using Aigis.Render.Voxels;
using MiniRing.Voxels;

namespace MiniRing;

/// <summary>
/// 休みの応急処置の見た目（描画だけ。<see cref="Fighter.FirstAid"/>）: 包帯は、傷の高さで部位を巻く白い殻（傷の上に血がにじむ）。添え木は、折れ目の両脇の木の板と、板を留める上下の巻き。
/// 当たり判定は無く、体の格子は読むだけ（試合・記録に響かない）。
/// </summary>
internal static class FirstAidLook
{
    /// <summary>包帯の幅の半分 [m]（傷・留める所から両側へ）。</summary>
    private const float WrapHalfWidth = 0.05f;

    /// <summary>添え木を留める巻きの、折れ目からの距離と幅の半分 [m]（間と両端に板が見える細さ）。</summary>
    private const float TieOffset = 0.07f;

    /// <inheritdoc cref="TieOffset"/>
    private const float TieHalfWidth = 0.018f;

    /// <summary>血のにじみの半径 [m]。</summary>
    private const float SoakRadius = 0.055f;

    private static readonly Vector3 Gauze = new(0.93f, 0.91f, 0.85f);
    private static readonly Vector3 Blood = new(0.5f, 0.03f, 0.04f);
    private static readonly ConditionalWeakTable<VoxelPart, Dictionary<bool, Wrap>> Wraps = new();
    private static VoxelVolume? _board;

    public static void AddDraws(PhysicsWorld world, Fighter fighter, float opacity, List<VoxelVolumeDraw> voxels)
    {
        foreach (var (part, wound) in fighter.Dressings)
        {
            if (fighter.Owns(part.Body.BodyId))
            {
                Add(part, wound, bloody: true);
            }
        }

        foreach (var (stub, fragment, cutLocal) in fighter.SplintsOn())
        {
            if (fighter.Voxels?.PartOf(stub) is not { } near || fighter.Voxels.Fragments.FirstOrDefault(p => p.Body.BodyId == fragment) is not { } far)
            {
                continue;
            }

            var state = world.GetState(stub);
            var cut = state.Position + Vector3.Transform(cutLocal, state.Orientation);
            var axis = near.SeverAxis ?? 0;
            var toWorld = near.Body.GridToWorld();
            var along = Vector3.Normalize(Vector3.TransformNormal(Unit(axis), toWorld)) * (near.DistalHigh ? 1f : -1f);
            foreach (var (piece, side) in new[] { (near, -1f), (far, 1f) })
            {
                if (Matrix4x4.Invert(piece.Body.GridToWorld(), out var toGrid))
                {
                    Add(piece, Vector3.Transform(cut + (along * side * TieOffset), toGrid), bloody: false);
                }
            }

            if (near.Body.Grid.OccupiedBounds() is { } bounds)
            {
                var tuning = fighter.Tuning;
                var normal = Unit((axis + 1) % 3);
                var width = Vector3.Normalize(Vector3.TransformNormal(Unit((axis + 2) % 3), toWorld));
                var outward = Vector3.Normalize(Vector3.TransformNormal(normal, toWorld));
                // 板は皮膚のすぐ外（部位の太さの中心から）: 折れ目の点は骨の中心とは限らない。
                var reach = Vector3.Dot(bounds.HalfExtents, normal) + (0.5f * tuning.SplintThickness);
                var middle = Vector3.Transform(bounds.Center, toWorld);
                var center = middle + (along * Vector3.Dot(cut - middle, along));
                var volume = _board ??= Board();
                foreach (var side in new[] { -1f, 1f })
                {
                    var basis = new Matrix4x4(
                        along.X, along.Y, along.Z, 0f,
                        width.X, width.Y, width.Z, 0f,
                        outward.X, outward.Y, outward.Z, 0f,
                        0f, 0f, 0f, 1f);
                    var model = Matrix4x4.CreateTranslation(new Vector3(-0.5f * volume.Width, -0.5f * volume.Height, -0.5f * volume.Depth))
                        * Matrix4x4.CreateScale(tuning.SplintLength / volume.Width, tuning.SplintWidth / volume.Height, tuning.SplintThickness / volume.Depth)
                        * basis * Matrix4x4.CreateTranslation(center + (outward * side * reach));
                    voxels.Add(new VoxelVolumeDraw(volume, model, opacity));
                }
            }
        }

        void Add(VoxelPart part, Vector3 at, bool bloody)
        {
            var kinds = Wraps.GetValue(part, static _ => []);
            if (!kinds.TryGetValue(bloody, out var wrap) || wrap.Version != part.Body.Grid.Version || Vector3.DistanceSquared(wrap.At, at) > 1e-4f)
            {
                kinds[bloody] = wrap = new Wrap(part.Body.Grid.Version, at, Shell(part, at, bloody));
            }

            voxels.Add(new VoxelVolumeDraw(wrap.Volume, Matrix4x4.CreateTranslation(-Vector3.One) * VoxelVolume.CellToWorld(part.Body.Grid, part.Body.GridToWorld()), opacity));
        }
    }

    private sealed record Wrap(int Version, Vector3 At, VoxelVolume Volume);

    private static Vector3 Unit(int axis) => axis switch { 0 => Vector3.UnitX, 1 => Vector3.UnitY, _ => Vector3.UnitZ };

    /// <summary>部位の表のすぐ外の空いたセルのうち、骨の軸（胴は縦）に沿って <paramref name="at"/> から包帯の幅に入るもの。</summary>
    private static VoxelVolume Shell(VoxelPart part, Vector3 at, bool bloody)
    {
        var grid = part.Body.Grid;
        var axis = Unit(part.SeverAxis ?? 1);
        var (nx, ny, nz) = grid.Dimensions;
        var volume = new VoxelVolume(nx + 2, ny + 2, nz + 2);
        var rgba = new byte[4 * (nx + 2) * (ny + 2) * (nz + 2)];
        for (var z = -1; z <= nz; z++)
        {
            for (var y = -1; y <= ny; y++)
            {
                for (var x = -1; x <= nx; x++)
                {
                    if (Filled(x, y, z) || !(Filled(x - 1, y, z) || Filled(x + 1, y, z) || Filled(x, y - 1, z) || Filled(x, y + 1, z) || Filled(x, y, z - 1) || Filled(x, y, z + 1)))
                    {
                        continue;
                    }

                    var center = grid.CellCenter(x, y, z);
                    var along = Vector3.Dot(center - at, axis);
                    if (MathF.Abs(along) > (bloody ? WrapHalfWidth : TieHalfWidth))
                    {
                        continue;
                    }

                    // 1 巻きごとの重なり（1 セルおきに少し暗い）と、傷の上のにじみ。
                    var slice = (int)MathF.Floor(Vector3.Dot(center + grid.HalfExtents, axis) / Vector3.Dot(grid.CellSize, axis));
                    var soak = bloody ? Math.Clamp(1.2f * (1f - (Vector3.Distance(center, at) / (SoakRadius + (0.5f * Vector3.Dot(grid.HalfExtents, Vector3.One - axis))))), 0f, 0.9f) : 0f;
                    var color = Vector3.Lerp(Gauze * (slice % 2 == 0 ? 1f : 0.88f), Blood, soak);
                    var t = 4 * (x + 1 + ((nx + 2) * (y + 1 + ((ny + 2) * (z + 1)))));
                    (rgba[t], rgba[t + 1], rgba[t + 2], rgba[t + 3]) = ((byte)(255f * color.X), (byte)(255f * color.Y), (byte)(255f * color.Z), 255);
                }
            }
        }

        volume.SetTexels(rgba);
        return volume;

        bool Filled(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < nx && y < ny && z < nz && grid.At(x, y, z) != 0;
    }

    /// <summary>木の板（木目の縞）。</summary>
    private static VoxelVolume Board()
    {
        var volume = new VoxelVolume(24, 6, 1);
        var rgba = new byte[4 * 24 * 6];
        for (var i = 0; i < 24 * 6; i++)
        {
            var shade = (i / 24) % 2 == 0 ? 1f : 0.86f;
            (rgba[4 * i], rgba[(4 * i) + 1], rgba[(4 * i) + 2], rgba[(4 * i) + 3]) = ((byte)(186f * shade), (byte)(140f * shade), (byte)(84f * shade), 255);
        }

        volume.SetTexels(rgba);
        return volume;
    }
}
