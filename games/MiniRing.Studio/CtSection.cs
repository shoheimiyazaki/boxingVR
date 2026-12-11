using System.Numerics;
using Aigis.Foundation.Voxels;

namespace MiniRing.Studio;

internal enum CtAxis { Axial, Coronal, Sagittal }

/// <summary>生成時の姿勢で各格子のセルを体の共通座標に置く、読み取り専用の断面。</summary>
internal sealed class CtSection
{
    internal const int SliceCount = 120;
    internal readonly record struct Cell(Vector3 Position, Vector3 Size, VoxelGrid Grid, int Index, byte Original)
    {
        public byte Material => Grid.AtIndex(Index);
        public string Name => Grid.Palette[Material].Name;
        public bool Damaged => Original != 0 && (Material == 0 || Grid.HealthAt(Index) < Grid.Palette[Material].Toughness);
    }
    private readonly Cell[] _cells;
    private readonly Vector3 _min;
    private readonly Vector3 _max;
    private CtSection(Cell[] cells, Vector3 min, Vector3 max) => (_cells, _min, _max) = (cells, min, max);

    public static CtSection Capture(Fighter fighter)
    {
        var cells = new List<Cell>();
        var body = fighter.Voxels ?? throw new InvalidOperationException("体のボクセルがありません");
        foreach (var part in body.Face is { } face ? body.Parts.Append(face) : body.Parts)
        {
            var grid = part.Body.Grid;
            var original = body.OriginalMaterials(part).Span;
            var pose = part.Body.World.GetState(part.Body.BodyId);
            for (var i = 0; i < grid.CellCount; i++)
            {
                var initial = original.IsEmpty ? grid.AtIndex(i) : original[i];
                if (initial == 0 && grid.AtIndex(i) == 0) { continue; }
                var (x, y, z) = grid.Coordinates(i);
                var point = pose.Position + Vector3.Transform(grid.CellCenter(x, y, z), pose.Orientation);
                cells.Add(new Cell(point, grid.CellSize, grid, i, initial));
            }
        }
        if (cells.Count == 0) { throw new InvalidOperationException("体のセルがありません"); }
        var min = cells.Select(c => c.Position).Aggregate(Vector3.Min);
        var max = cells.Select(c => c.Position).Aggregate(Vector3.Max);
        return new CtSection([.. cells], min, max);
    }

    private static float Component(Vector3 p, CtAxis axis) => axis switch { CtAxis.Axial => p.Y, CtAxis.Coronal => p.Z, _ => p.X };
    private int Index(Vector3 point, CtAxis axis)
    {
        var lo = Component(_min, axis); var hi = Component(_max, axis);
        var value = (Component(point, axis) - lo) / MathF.Max(hi - lo, 1e-6f);
        if (axis == CtAxis.Axial) { value = 1f - value; }
        return Math.Clamp((int)(value * SliceCount), 0, SliceCount - 1);
    }
    public IEnumerable<Cell> Slice(CtAxis axis, int index) => _cells.Where(c => Index(c.Position, axis) == index);
    public static int DragIndex(float y, float top, float height) => Math.Clamp((int)(((y - top) / MathF.Max(1f, height)) * SliceCount), 0, SliceCount - 1);
    public (Vector2 Min, Vector2 Max) Bounds(CtAxis axis) => axis switch
    {
        CtAxis.Axial => (new(_min.X, _min.Z), new(_max.X, _max.Z)),
        CtAxis.Coronal => (new(_min.X, _min.Y), new(_max.X, _max.Y)),
        _ => (new(_min.Z, _min.Y), new(_max.Z, _max.Y)),
    };
}

