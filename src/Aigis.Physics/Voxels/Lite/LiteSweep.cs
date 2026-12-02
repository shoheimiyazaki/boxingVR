using Aigis.Foundation.Fixed;

namespace Aigis.Physics.Voxels.Lite;

/// <summary>Intersection in the target box's local frame. Time and along-axis coordinates are in [0, 1].</summary>
public readonly record struct LiteContact(FixVec3 Entry, Fix Time, Fix FirstAlong, Fix LastAlong);

/// <summary>A segment at the start and end of a physics step, expressed relative to the target at each pose.</summary>
public readonly record struct LiteSweep(FixVec3 BeforeStart, FixVec3 BeforeEnd, FixVec3 AfterStart, FixVec3 AfterEnd)
{
    public bool TryIntersect(FixVec3 half, out LiteContact contact)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(half.X.Raw, nameof(half));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(half.Y.Raw, nameof(half));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(half.Z.Raw, nameof(half));
        contact = default;
        if (!TryGetClipPlanes(half, out var planes))
        {
            return false;
        }

        if (planes == 0)
        {
            contact = new LiteContact(BeforeStart, default, default, new Fix(Fix.Scale));
            return true;
        }

        // A quadrilateral from rotating endpoints can be non-planar. Its two triangles share a fixed diagonal.
        var a = new Vertex(BeforeStart, 0, 0);
        var b = new Vertex(BeforeEnd, Fix.Scale, 0);
        var c = new Vertex(AfterEnd, Fix.Scale, Fix.Scale);
        var d = new Vertex(AfterStart, 0, Fix.Scale);
        var best = new Intersection();
        Clip(a, b, c, half, planes, ref best);
        Clip(a, c, d, half, planes, ref best);
        if (!best.Found)
        {
            return false;
        }

        contact = new LiteContact(best.Entry.Point, new Fix(best.Entry.Time), new Fix(best.First), new Fix(best.Last));
        return true;
    }

    private bool TryGetClipPlanes(FixVec3 half, out int planes)
    {
        planes = 0;
        for (var axis = 0; axis < 3; axis++)
        {
            var a = Raw(BeforeStart, axis);
            var b = Raw(BeforeEnd, axis);
            var c = Raw(AfterStart, axis);
            var d = Raw(AfterEnd, axis);
            var limit = Raw(half, axis);
            var min = int.Min(int.Min(a, b), int.Min(c, d));
            var max = int.Max(int.Max(a, b), int.Max(c, d));
            if (min > limit || max < -limit)
            {
                return false;
            }

            // Intersections rounded to raw integer coordinates still lie between the endpoints.
            // A plane enclosing all four endpoints cannot affect either triangle.
            if (max > limit)
            {
                planes |= 1 << (2 * axis);
            }

            if (min < -limit)
            {
                planes |= 2 << (2 * axis);
            }
        }

        return true;
    }

    private static void Clip(Vertex a, Vertex b, Vertex c, FixVec3 half, int planes, ref Intersection best)
    {
        // Each plane emits at most floor(1.5n) vertices. Allow for rounding at grazing edges.
        Span<Vertex> vertices = stackalloc Vertex[28];
        Span<Vertex> output = stackalloc Vertex[28];
        vertices[0] = a;
        vertices[1] = b;
        vertices[2] = c;
        var count = 3;
        for (var axis = 0; planes != 0 && count > 0; axis++, planes >>= 2)
        {
            var extent = Raw(half, axis);
            if ((planes & 1) != 0)
            {
                count = ClipPlane(vertices[..count], output, axis, extent, upper: true);
                var next = vertices;
                vertices = output;
                output = next;
            }

            if ((planes & 2) != 0)
            {
                count = ClipPlane(vertices[..count], output, axis, -extent, upper: false);
                var next = vertices;
                vertices = output;
                output = next;
            }
        }

        foreach (var vertex in vertices[..count])
        {
            best.Include(vertex);
        }
    }

    private static int ClipPlane(ReadOnlySpan<Vertex> input, Span<Vertex> output, int axis, int limit, bool upper)
    {
        if (input.IsEmpty)
        {
            return 0;
        }

        var count = 0;
        var from = input[^1];
        var fromDistance = Distance(from);
        foreach (var to in input)
        {
            var toDistance = Distance(to);
            if ((fromDistance < 0 && toDistance > 0) || (fromDistance > 0 && toDistance < 0))
            {
                output[count++] = Vertex.Lerp(from, to, fromDistance, fromDistance - toDistance);
            }

            if (toDistance <= 0)
            {
                output[count++] = to;
            }

            from = to;
            fromDistance = toDistance;
        }

        return count;

        long Distance(Vertex vertex)
        {
            var value = (long)Raw(vertex.Point, axis) - limit;
            return upper ? value : -value;
        }
    }

    private static int Raw(FixVec3 position, int axis) => axis == 0 ? position.X.Raw : axis == 1 ? position.Y.Raw : position.Z.Raw;

    private readonly record struct Vertex(FixVec3 Point, int Along, int Time)
    {
        public static Vertex Lerp(Vertex from, Vertex to, long numerator, long denominator)
        {
            // The distances straddle the plane. The two weights have the same sign, and their
            // absolute sum is the distance between int coordinates (at most uint.MaxValue).
            // The weighted int coordinates therefore fit in a long before division.
            // Round the absolute coordinate so both triangles agree on the shared diagonal.
            int At(int a, int b) => (int)(((a * (denominator - numerator)) + (b * numerator)) / denominator);

            return new Vertex(new FixVec3(new Fix(At(from.Point.X.Raw, to.Point.X.Raw)),
                new Fix(At(from.Point.Y.Raw, to.Point.Y.Raw)), new Fix(At(from.Point.Z.Raw, to.Point.Z.Raw))),
                At(from.Along, to.Along), At(from.Time, to.Time));
        }
    }

    private struct Intersection
    {
        public bool Found { get; private set; }
        public Vertex Entry { get; private set; }
        public int First { get; private set; }
        public int Last { get; private set; }

        public void Include(Vertex point)
        {
            if (!Found)
            {
                Found = true;
                Entry = point;
                First = Last = point.Along;
                return;
            }

            if (point.Time < Entry.Time || (point.Time == Entry.Time && point.Along < Entry.Along))
            {
                Entry = point;
            }

            First = int.Min(First, point.Along);
            Last = int.Max(Last, point.Along);
        }
    }
}
