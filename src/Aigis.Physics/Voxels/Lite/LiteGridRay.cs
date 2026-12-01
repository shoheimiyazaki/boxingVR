using Aigis.Foundation.Fixed;

namespace Aigis.Physics.Voxels.Lite;

/// <summary>Quantized lattice centred on the voxel box. Intersections use Q32.32 seconds and the original velocity ratio.</summary>
internal readonly record struct LiteGridRay(FixVec3 Half, (int X, int Y, int Z) Dimensions)
{
    private const long TimeScale = (long)Fix.Scale * Fix.Scale;

    public int SmallestCell => int.Min(int.Min(Cell(Half.X.Raw, Dimensions.X), Cell(Half.Y.Raw, Dimensions.Y)), Cell(Half.Z.Raw, Dimensions.Z));

    public void Trace(FixVec3 origin, FixVec3 velocity, Action<int, long, long> visit)
    {
        var x = new Axis(Half.X.Raw, Dimensions.X, origin.X.Raw, velocity.X.Raw);
        var y = new Axis(Half.Y.Raw, Dimensions.Y, origin.Y.Raw, velocity.Y.Raw);
        var z = new Axis(Half.Z.Raw, Dimensions.Z, origin.Z.Raw, velocity.Z.Raw);
        var at = long.Max(0, long.Max(long.Max(x.Entry, y.Entry), z.Entry));
        var end = long.Min(long.Min(x.Exit, y.Exit), z.Exit);
        if (at >= end)
        {
            return;
        }

        x.Start(at);
        y.Start(at);
        z.Start(at);
        while (x.Inside && y.Inside && z.Inside && at < end)
        {
            var nextX = x.Next;
            var nextY = y.Next;
            var nextZ = z.Next;
            var next = long.Min(end, long.Min(long.Min(nextX, nextY), nextZ));
            if (next > at)
            {
                visit(x.Index + Dimensions.X * (y.Index + Dimensions.Y * z.Index), at, next);
            }

            // A tie crosses an edge or corner, yielding no positive distance in the adjacent cells.
            if (nextX == next) { x.Advance(); }
            if (nextY == next) { y.Advance(); }
            if (nextZ == next) { z.Advance(); }
            at = long.Max(at, next);
        }
    }

    private static int Cell(int half, int count) => checked((int)(2L * half / count));

    private struct Axis(int half, int count, int origin, int direction)
    {
        private readonly int _step = int.Sign(direction);

        public int Index { get; private set; }
        public readonly bool Inside => (uint)Index < (uint)count;
        public readonly long Entry => _step == 0 ? long.MinValue : Distance(_step > 0 ? -half : half);
        public readonly long Exit => _step == 0
            ? (origin < -half || origin > half ? long.MinValue : long.MaxValue)
            : Distance(_step > 0 ? half : -half);
        public readonly long Next => _step == 0 ? long.MaxValue : Distance(Plane(Index + (_step > 0 ? 1 : 0)));

        public void Start(long entry)
        {
            var coordinate = origin + (long)((Int128)direction * entry / TimeScale);
            var offset = long.Clamp(coordinate + half, 0, 2L * half);
            Index = (int)long.Min(offset * count / (2L * half), count - 1);
            // Reconcile the division above with the rounded lattice plane coordinates.
            while (Index + 1 < count && coordinate >= Plane(Index + 1)) { Index++; }
            while (Index > 0 && coordinate < Plane(Index)) { Index--; }
            if (_step < 0 && Index > 0 && coordinate == Plane(Index)) { Index--; }
        }

        public void Advance() => Index += _step;

        private readonly long Plane(int index) => -half + 2L * half * index / count;

        private readonly long Distance(long plane) =>
            (long)Int128.Clamp((Int128)(plane - origin) * TimeScale / direction, long.MinValue, long.MaxValue);
    }
}
