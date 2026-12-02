using Aigis.Foundation.Fixed;
using Aigis.Foundation.Voxels;

namespace Aigis.Physics.Voxels.Lite;

/// <summary>The outer voxel and its projected contact width in one of the 16 directions.</summary>
public readonly record struct LiteFront(Fix Width, int CellIndex, byte Material);

/// <summary>A slab along the object's long axis. Mass and bending moment are Q32.32 kg and N·m.</summary>
public sealed record LiteSlice(Fix AxialCenter, IReadOnlyList<LiteFront> Fronts, long MassRaw, long BendMomentRaw,
    IReadOnlyList<int> OrganCells, int BendLayer = -1);

/// <summary>Immutable geometry snapshot for Lite contact. Refresh uses the grid's geometry change log.</summary>
public sealed class LiteProfile
{
    public const int DirectionCount = 16;

    // Q16.16 unit directions around the axis, starting at +U and rotating toward +V.
    private static readonly (int U, int V)[] Directions =
    [
        (65536, 0), (60547, 25080), (46341, 46341), (25080, 60547),
        (0, 65536), (-25080, 60547), (-46341, 46341), (-60547, 25080),
        (-65536, 0), (-60547, -25080), (-46341, -46341), (-25080, -60547),
        (0, -65536), (25080, -60547), (46341, -46341), (60547, -25080),
    ];

    private readonly VoxelGrid _grid;
    private readonly Layout _layout;
    private readonly Material[] _materials;
    private readonly long _changeCount;

    private LiteProfile(VoxelGrid grid, Layout layout, Material[] materials, LiteSlice[] slices)
    {
        _grid = grid;
        _layout = layout;
        _materials = materials;
        _changeCount = grid.ChangeCount;
        Slices = Array.AsReadOnly(slices);
    }

    public int Axis => _layout.Axis;
    public IReadOnlyList<LiteSlice> Slices { get; }

    public int DirectionFor(FixVec3 local)
    {
        var u = Axis == 0 ? local.Y.Raw : local.X.Raw;
        var v = Axis == 2 ? local.Y.Raw : local.Z.Raw;
        var best = long.MinValue;
        var index = 0;
        for (var i = 0; i < Directions.Length; i++)
        {
            var (a, b) = Directions[i];
            var dot = (long)u * a + (long)v * b;
            if (dot > best)
            {
                best = dot;
                index = i;
            }
        }

        return index;
    }
    internal bool IsCurrent(VoxelGrid grid) => ReferenceEquals(_grid, grid) && _changeCount == grid.ChangeCount;
    internal bool CanSplit(int layer, bool takeHigh) => takeHigh
        ? layer >= 0 && layer < _layout.Layers - 1 : layer > 0 && layer < _layout.Layers;

    internal Fix LayerCenter(int layer) => new((int)((2L * layer + 1 - _layout.Layers) * _layout.AxialStep / 2));

    internal Fix FrontDepth(int direction)
    {
        var (u, v) = Directions[direction];
        return new Fix(checked((int)(((long)int.Abs(u) * _layout.UStep + (long)int.Abs(v) * _layout.VStep) / Fix.Scale)));
    }

    internal LiteFront FrontWithout(int slice, int direction, IReadOnlySet<int> excluded)
    {
        var cells = new List<Cell>();
        var to = _layout.FirstLayer(slice + 1);
        for (var layer = _layout.FirstLayer(slice); layer < to; layer++)
        {
            for (var v = 0; v < _layout.Depth; v++)
            {
                for (var u = 0; u < _layout.Width; u++)
                {
                    var index = _layout.GridIndex(_grid, layer, u, v);
                    var material = _grid.MaterialAt(index);
                    if (material != 0 && !excluded.Contains(index))
                    {
                        cells.Add(new Cell(index, material, (long)u * _layout.UStep, (long)v * _layout.VStep));
                    }
                }
            }
        }

        return Front(cells, _layout.UStep, _layout.VStep, Directions[direction]);
    }

    internal IEnumerable<int> FrontCells(int slice, int direction, LiteFront front, IReadOnlySet<int> excluded)
    {
        if (front.Material == 0)
        {
            yield break;
        }

        var (u, v) = Directions[direction];
        var (x, y, z) = _grid.Coordinates(front.CellIndex);
        var forward = Projection(_layout.Axis == 0 ? y : x, _layout.Axis == 2 ? y : z);
        var depth = (long)int.Abs(u) * _layout.UStep + (long)int.Abs(v) * _layout.VStep;
        var to = _layout.FirstLayer(slice + 1);
        for (var layer = _layout.FirstLayer(slice); layer < to; layer++)
        {
            for (var b = 0; b < _layout.Depth; b++)
            {
                for (var a = 0; a < _layout.Width; a++)
                {
                    var index = _layout.GridIndex(_grid, layer, a, b);
                    if (forward - Projection(a, b) <= depth && _grid.MaterialAt(index) != 0 && !excluded.Contains(index))
                    {
                        yield return index;
                    }
                }
            }
        }

        long Projection(int a, int b) => (long)a * _layout.UStep * u + (long)b * _layout.VStep * v;
    }

    public static LiteProfile Build(VoxelGrid grid, Fix sliceSize, int? axis = null, bool boneOnly = false)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sliceSize.Raw, nameof(sliceSize));

        var layout = Layout.FromGrid(grid, sliceSize.Raw, axis);
        var materials = new Material[grid.Palette.Count];
        for (var i = 1; i < materials.Length; i++)
        {
            var voxel = grid.Palette[(byte)i];
            var mechanics = voxel.MechanicsOrDefault;
            // MPa keeps tensile strength within Q16.16 while retaining about 15 Pa per raw unit.
            materials[i] = new Material(Fix.FromSingle(mechanics.Density).Raw,
                (!boneOnly || voxel.Tissue == VoxelTissue.Bone) && mechanics.Tensile is { } tensile
                    ? Fix.FromSingle(tensile / 1_000_000f).Raw : 0,
                voxel.Tissue == VoxelTissue.Organ);
        }

        return Rebuild(grid, layout, materials);
    }

    /// <summary>Return a new profile after a grid edit, retaining the unchanged slices.</summary>
    public LiteProfile Refresh()
    {
        if (_changeCount == _grid.ChangeCount)
        {
            return this;
        }

        var changed = new List<int>();
        if (!_grid.ChangedSince(_changeCount, changed))
        {
            return Rebuild(_grid, _layout, _materials);
        }

        var dirty = new bool[Slices.Count];
        foreach (var index in changed)
        {
            var (x, y, z) = _grid.Coordinates(index);
            dirty[_layout.SliceOf(_layout.Axis == 0 ? x : _layout.Axis == 1 ? y : z)] = true;
        }

        var slices = Slices.ToArray();
        for (var i = 0; i < slices.Length; i++)
        {
            if (dirty[i])
            {
                slices[i] = BuildSlice(_grid, _layout, _materials, i);
            }
        }

        return new LiteProfile(_grid, _layout, _materials, slices);
    }

    private static LiteProfile Rebuild(VoxelGrid grid, Layout layout, Material[] materials)
    {
        var slices = new LiteSlice[layout.SliceOf(layout.Layers - 1) + 1];
        for (var i = 0; i < slices.Length; i++)
        {
            slices[i] = BuildSlice(grid, layout, materials, i);
        }

        return new LiteProfile(grid, layout, materials, slices);
    }

    private static LiteSlice BuildSlice(VoxelGrid grid, Layout layout, Material[] materials, int slice)
    {
        var from = layout.FirstLayer(slice);
        var to = layout.FirstLayer(slice + 1);
        var cells = new List<Cell>();
        var organs = new List<int>();
        var density = 0L;
        var bend = long.MaxValue;
        var bendLayer = -1;
        for (var layer = from; layer < to; layer++)
        {
            var section = new LiteBeamSection();
            for (var v = 0; v < layout.Depth; v++)
            {
                for (var u = 0; u < layout.Width; u++)
                {
                    var index = layout.GridIndex(grid, layer, u, v);
                    var id = grid.MaterialAt(index);
                    if (id == 0)
                    {
                        continue;
                    }

                    var material = materials[id];
                    cells.Add(new Cell(index, id, (long)u * layout.UStep, (long)v * layout.VStep));
                    density += material.Density;
                    if (material.Organ)
                    {
                        organs.Add(index);
                    }

                    if (material.Tensile > 0)
                    {
                        section.Add(u, v, material.Tensile);
                    }
                }
            }

            if (section.HasCells)
            {
                var limit = section.BendMoment(layout.UStep, layout.VStep);
                if (limit < bend)
                {
                    bend = limit;
                    bendLayer = layer;
                }
            }
        }

        var fronts = new LiteFront[DirectionCount];
        for (var i = 0; i < DirectionCount; i++)
        {
            fronts[i] = Front(cells, layout.UStep, layout.VStep, Directions[i]);
        }

        organs.Sort();
        var mass = (Int128)density * layout.AxialStep * layout.UStep * layout.VStep / ((long)Fix.Scale * Fix.Scale);
        var center = new Fix(checked((int)(((long)from + to - layout.Layers) * layout.AxialStep / 2)));
        return new LiteSlice(center, Array.AsReadOnly(fronts), checked((long)mass), bend == long.MaxValue ? 0 : bend, organs.AsReadOnly(), bendLayer);
    }

    private static LiteFront Front(List<Cell> cells, int uStep, int vStep, (int U, int V) direction)
    {
        if (cells.Count == 0)
        {
            return new LiteFront(default, -1, 0);
        }

        var (u, v) = direction;
        var depth = (long)int.Abs(u) * uStep + (long)int.Abs(v) * vStep;
        var forward = long.MinValue;
        var tip = cells[0];
        foreach (var cell in cells)
        {
            var along = cell.U * u + cell.V * v;
            if (along > forward || (along == forward && cell.Index < tip.Index))
            {
                forward = along;
                tip = cell;
            }
        }

        var min = long.MaxValue;
        var max = long.MinValue;
        foreach (var cell in cells)
        {
            var along = cell.U * u + cell.V * v;
            // Include cells up to one projected cell behind the front, including its back boundary.
            if (forward - along <= depth)
            {
                var across = cell.V * u - cell.U * v;
                min = long.Min(min, across);
                max = long.Max(max, across);
            }
        }

        var footprint = (long)int.Abs(v) * uStep + (long)int.Abs(u) * vStep;
        return new LiteFront(new Fix(checked((int)((max - min + footprint) / Fix.Scale))), tip.Index, tip.Material);
    }

    private readonly record struct Material(int Density, int Tensile, bool Organ);
    private readonly record struct Cell(int Index, byte Material, long U, long V);

    private readonly record struct Layout(int Axis, int Layers, int Width, int Depth, int AxialStep, int UStep, int VStep, int SliceSize)
    {
        public int GridIndex(VoxelGrid grid, int layer, int u, int v) => Axis switch
        {
            0 => grid.Index(layer, u, v),
            1 => grid.Index(u, layer, v),
            _ => grid.Index(u, v, layer),
        };

        public static Layout FromGrid(VoxelGrid grid, int sliceSize, int? axis)
        {
            var (nx, ny, nz) = grid.Dimensions;
            var dx = Fix.FromSingle(grid.CellSize.X).Raw;
            var dy = Fix.FromSingle(grid.CellSize.Y).Raw;
            var dz = Fix.FromSingle(grid.CellSize.Z).Raw;
            if (dx <= 0 || dy <= 0 || dz <= 0)
            {
                throw new ArgumentException("Grid cells must be representable in Q16.16.", nameof(grid));
            }

            var x = (long)nx * dx;
            var y = (long)ny * dy;
            var z = (long)nz * dz;
            if (long.Max(long.Max(x, y), z) > 2L * int.MaxValue)
            {
                throw new ArgumentException("Grid half extents must be representable in Q16.16.", nameof(grid));
            }
            return (axis ?? (x >= y && x >= z ? 0 : y >= z ? 1 : 2)) switch
            {
                0 => new Layout(0, nx, ny, nz, dx, dy, dz, sliceSize),
                1 => new Layout(1, ny, nx, nz, dy, dx, dz, sliceSize),
                2 => new Layout(2, nz, nx, ny, dz, dx, dy, sliceSize),
                _ => throw new ArgumentOutOfRangeException(nameof(axis)),
            };
        }

        public int SliceOf(int layer) => checked((int)(((2L * layer + 1) * AxialStep) / (2L * SliceSize)));

        public int FirstLayer(int slice)
        {
            // Smallest layer whose center is at or after the slab boundary.
            var offset = 2L * slice * SliceSize - AxialStep;
            return (int)long.Clamp((offset + 2L * AxialStep - 1) / (2L * AxialStep), 0, Layers);
        }
    }
}
