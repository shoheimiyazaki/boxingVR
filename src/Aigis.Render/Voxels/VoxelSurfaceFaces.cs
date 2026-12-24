namespace Aigis.Render.Voxels;

/// <summary>
/// Which faces of a <see cref="VoxelVolume"/> can be seen at all: a face of a filled cell whose neighbour across it is empty or outside.
/// <para>
/// The vertex shaders of the voxel passes decide the same thing for themselves (alpha at least one half = filled) and throw every other
/// face outside the clip volume. Naming only these faces' vertices in an index buffer therefore draws the same picture, without running
/// the vertex stage for the empty cells and the cells buried inside a body: nearly all of them, twice a frame in VR
/// (docs/PERFORMANCE.md §17).
/// </para>
/// </summary>
internal sealed class VoxelSurfaceFaces(int width, int height, int depth)
{
    /// <summary>Vertices the shaders count per cell: 6 faces of 2 triangles (<c>gl_VertexIndex / 36</c> is the cell).</summary>
    public const int VerticesPerCell = 36;

    /// <summary>Indices per face.</summary>
    public const int IndicesPerFace = 6;

    /// <summary>The smallest alpha byte the shaders read as filled (<c>texel.a &gt;= 0.5</c>: 128 / 255 = 0.502, 127 / 255 = 0.498).</summary>
    private const byte FilledAlpha = 128;

    private readonly bool[] _filled = new bool[width * height * depth];
    private bool _known;

    /// <summary>
    /// Takes in the texels of <paramref name="bounds"/>. False when no cell there became filled or empty (a stain, a tint): the faces are
    /// the ones already written. True the first time.
    /// </summary>
    public bool Update(ReadOnlySpan<byte> rgba, VoxelUploadBounds bounds)
    {
        var changed = !_known;
        _known = true;
        for (var z = bounds.Z; z < bounds.Z + bounds.Depth; z++)
        {
            for (var y = bounds.Y; y < bounds.Y + bounds.Height; y++)
            {
                var cell = bounds.X + (width * (y + (height * z)));
                for (var end = cell + bounds.Width; cell < end; cell++)
                {
                    var filled = rgba[(4 * cell) + 3] >= FilledAlpha;
                    changed |= filled != _filled[cell];
                    _filled[cell] = filled;
                }
            }
        }

        return changed;
    }

    /// <summary>
    /// Appends the indices of the visible faces to <paramref name="indices"/> from <paramref name="start"/> on (the array grows as needed) and
    /// returns the position after them. Cells and faces keep the order the shaders count them in, so equal depths resolve as before. The two
    /// triangles of a face name its shared corners once (vertices 3 and 4 of a face are its vertices 0 and 2 again), so the GPU can reuse them.
    /// </summary>
    public int Append(ref uint[] indices, int start)
    {
        var at = start;
        var slice = width * height;
        var filled = _filled;
        var cell = 0;
        for (var z = 0; z < depth; z++)
        {
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++, cell++)
                {
                    if (!filled[cell])
                    {
                        continue;
                    }

                    // The shaders' face order: +x, -x, +y, -y, +z, -z.
                    var seen = (x + 1 == width || !filled[cell + 1] ? 1 : 0)
                        | (x == 0 || !filled[cell - 1] ? 2 : 0)
                        | (y + 1 == height || !filled[cell + width] ? 4 : 0)
                        | (y == 0 || !filled[cell - width] ? 8 : 0)
                        | (z + 1 == depth || !filled[cell + slice] ? 16 : 0)
                        | (z == 0 || !filled[cell - slice] ? 32 : 0);
                    if (seen == 0)
                    {
                        continue;
                    }

                    if (at + VerticesPerCell > indices.Length)
                    {
                        Array.Resize(ref indices, Math.Max(at + VerticesPerCell, 2 * indices.Length));
                    }

                    for (var face = 0; face < 6; face++)
                    {
                        if ((seen & (1 << face)) == 0)
                        {
                            continue;
                        }

                        var first = (uint)((cell * VerticesPerCell) + (face * IndicesPerFace));
                        indices[at] = first;
                        indices[at + 1] = first + 1;
                        indices[at + 2] = first + 2;
                        indices[at + 3] = first;
                        indices[at + 4] = first + 2;
                        indices[at + 5] = first + 5;
                        at += IndicesPerFace;
                    }
                }
            }
        }

        return at;
    }
}
