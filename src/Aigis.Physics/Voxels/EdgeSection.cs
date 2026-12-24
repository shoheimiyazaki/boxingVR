namespace Aigis.Physics.Voxels;

/// <summary>
/// The wedge of a blade's edge, finer than its cells: the section is a wedge whose thickness grows by <c>2 · tan(half angle)</c> per metre behind the
/// edge, from the honed edge's own width <c>2 · radius</c>. The contact reads the area a cell touches across the blow; for an edge cell cut off at the
/// cell, that is a whole cell thick, though the wedge is only <c>T(p) = 2 (p tan + r)</c> thick at the depth <c>p</c> the blow has given into the other side.
/// <see cref="Scale"/> gives the fraction of the cell's area that is really touching: the cell is a box whose thickness along <see cref="ThinAxis"/> is
/// that fraction of the cell, so the area across the blow is the box's projection (a blow across the thin axis sees the whole cell: the flat of a blade).
/// </summary>
/// <param name="ThinAxis">The grid axis (0/1/2) along which the blade is thin (its thickness).</param>
/// <param name="TanHalfAngle">The tangent of the wedge's half angle: half the full thickness over the distance from the edge to where it is full.</param>
/// <param name="Radius">The honed edge's radius [m].</param>
/// <param name="Cell">The cells' size along the thin axis [m].</param>
/// <param name="ThinPartsOnly">
/// True when only part of the body is a blade (an axe head on a shaft): the wedge counts only where the body is a single cell thick along
/// <paramref name="ThinAxis"/> at the contact (<see cref="IsThin"/>), so the shaft and the blade's thick middle keep their whole cells. False: the whole body is the blade.
/// </param>
/// <param name="CutAxis">The grid axis (0/1/2) the edge faces along, or −1 when it does not say (then a slanted face turns the blow aside as it does a blunt one).</param>
/// <param name="CutSign">−1 or 1: the edge faces only that way along <paramref name="CutAxis"/> (the other side is the back). 0: both sides are edges.</param>
public readonly record struct EdgeSection(int ThinAxis, float TanHalfAngle, float Radius, float Cell, bool ThinPartsOnly = false, int CutAxis = -1, int CutSign = 0)
{
    /// <summary>
    /// Whether the grid is at most one cell thick along <paramref name="axis"/> through the grid-local point <paramref name="at"/>. A point over no cell counts as thin
    /// (the middle of a contact along a hollow edge, a sickle's, lies off the cells); outside the grid does not. The same as the kernel's (<see cref="Kernels.RunKernel"/>).
    /// </summary>
    public static bool IsThin(Aigis.Foundation.Voxels.VoxelGrid grid, int axis, System.Numerics.Vector3 at)
    {
        ArgumentNullException.ThrowIfNull(grid);
        var cell = grid.CellAt(at);
        if (cell < 0)
        {
            return false;
        }

        var (dx, dy, dz) = grid.Dimensions;
        var (count, stride, position) = axis switch
        {
            0 => (dx, 1, cell % dx),
            1 => (dy, dx, cell / dx % dy),
            _ => (dz, dx * dy, cell / (dx * dy)),
        };
        var filled = 0;
        for (var i = 0; i < count; i++)
        {
            filled += grid.MaterialAt(cell + ((i - position) * stride)) != 0 ? 1 : 0;
        }

        return filled <= 1;
    }

    /// <summary>
    /// The fraction of an edge cell's area that touches, for a blow whose direction in the grid's frame has the components <paramref name="thin"/>
    /// (along the thin axis) and <paramref name="side"/> (the sum of the other two, absolute) when the blow has given <paramref name="depth"/> [m] into the other side.
    /// 1 for a blow across the thin axis (the flat of the blade), the thickness over the cell for a blow along the edge, the box's projection between.
    /// The same arithmetic, in the same order, as the kernel (<see cref="Kernels.RunKernel"/>): the two paths agree bit for bit.
    /// </summary>
    public static float Scale(float thin, float side, float depth, float tanHalfAngle, float radius, float cell)
    {
        var fill = MathF.Min(1f, 2f * ((depth * tanHalfAngle) + radius) / cell);
        return MathF.Min(1f, thin + (fill * side));
    }

    /// <summary>
    /// How much of a blow's motion the edge leads: the square of the unit direction's component along the way the edge faces
    /// (<paramref name="ahead"/>, signed in the grid's frame along <see cref="CutAxis"/>). 1 for an edge that comes in true, 0 for the flat, for a slide along
    /// the blade, for the back of a single-edged blade and for a body that does not say where its edge faces.
    /// </summary>
    public static float Lead(float ahead, int cutSign) => ahead * cutSign < 0f ? 0f : ahead * ahead;

    /// <summary>
    /// The speed a contact with an edge takes out of a blow, and the unit direction it resists along, as shares of the face's outward normal and of the way back
    /// from the edge. A face pushes along its normal. A cut pushes a wedge's two sides alike, and what is left of that opposes the way the edge faces, however the
    /// face slants. The resistance is their mix by <paramref name="lead"/> (<see cref="Lead"/>): with the flat it is the ordinary collision with a face.
    /// <paramref name="approach"/> is the speed across the face, <paramref name="edgeSpeed"/> along the way the edge faces, <paramref name="alignment"/> the cosine
    /// between that way and straight into the face. The same arithmetic, in the same order, as the kernel (<see cref="Kernels.RunKernel"/>).
    /// </summary>
    public static (float Into, float Face, float Way) Resisted(float lead, float approach, float edgeSpeed, float alignment)
    {
        var face = 1f - lead;
        var length = MathF.Sqrt((face * face) + (lead * lead) + (2f * face * lead * alignment));
        return (((face * approach) + (lead * edgeSpeed)) / length, face / length, lead / length);
    }
}
