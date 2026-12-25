using System.Numerics;
using Aigis.Foundation.Voxels;

namespace Aigis.Render.Voxels;

/// <summary>
/// A voxel volume as a 3D texture, ready to draw with <see cref="VoxelVolumeDraw"/>: one RGBA8 texel per cell, alpha 255
/// where the cell is filled and 0 where it is empty, RGB the cell's colour. The GPU builds the visible surface from this
/// texture alone (a face between every filled cell and an empty or outside neighbour — see <see cref="VoxelVolumePipeline"/>),
/// so the CPU never touches geometry: changing a cell is one texel.
/// <para>Keyed by instance identity on the GPU side, like <see cref="DynamicTexture"/>: build one per volume and keep it;
/// <see cref="Revision"/> tells the renderer when to upload again.</para>
/// </summary>
public sealed class VoxelVolume
{
    private int _sourceVersion = -1;
    private VoxelGrid? _source;

    public VoxelVolume(int width, int height, int depth)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(depth, 1);
        Width = width;
        Height = height;
        Depth = depth;
        Rgba = new byte[width * height * depth * 4];
    }

    public int Width { get; }

    public int Height { get; }

    public int Depth { get; }

    /// <summary>Texels, x fastest then y then z, four bytes each (RGBA).</summary>
    public byte[] Rgba { get; }

    public int CellCount => Width * Height * Depth;

    /// <summary>Bumped by every change; the renderer uploads when the revision it holds differs.</summary>
    public int Revision { get; private set; }

    private VoxelUploadBounds _lastChange;

    /// <summary>Changed texels since a consecutive upload, or the whole volume when revisions were skipped.</summary>
    public VoxelUploadBounds GetUploadBounds(int uploadedRevision) =>
        uploadedRevision >= 0 && uploadedRevision == Revision - 1
            ? _lastChange
            : new(0, 0, 0, Width, Height, Depth);

    /// <summary>
    /// Replaces the texels directly (RGBA, x fastest) for a volume that no grid backs — a cloth layer worn over a body. Only the box of
    /// changed texels is uploaded; identical texels cost nothing.
    /// </summary>
    public void SetTexels(ReadOnlySpan<byte> rgba) => ApplySnapshot(rgba);

    internal void ApplySnapshot(ReadOnlySpan<byte> rgba)
    {
        if (rgba.Length != Rgba.Length)
        {
            throw new ArgumentException("Snapshot dimensions must match the render volume.", nameof(rgba));
        }

        var minX = Width;
        var minY = Height;
        var minZ = Depth;
        var maxX = -1;
        var maxY = -1;
        var maxZ = -1;
        for (var cell = 0; cell < CellCount; cell++)
        {
            var offset = cell * 4;
            var texel = rgba.Slice(offset, 4);
            if (texel.SequenceEqual(Rgba.AsSpan(offset, 4)))
            {
                continue;
            }

            texel.CopyTo(Rgba.AsSpan(offset, 4));
            var x = cell % Width;
            var y = (cell / Width) % Height;
            var z = cell / (Width * Height);
            minX = Math.Min(minX, x);
            minY = Math.Min(minY, y);
            minZ = Math.Min(minZ, z);
            maxX = Math.Max(maxX, x);
            maxY = Math.Max(maxY, y);
            maxZ = Math.Max(maxZ, z);
        }

        if (maxX >= 0)
        {
            _lastChange = new(minX, minY, minZ, maxX - minX + 1, maxY - minY + 1, maxZ - minZ + 1);
            Revision++;
        }

        _snapshot = null; // the texels no longer follow a grid: the next Sync rewrites them all
        _source = null;
    }

    private int _colorKey;

    /// <summary>What a cell sealed by heat looks like (char) — see <see cref="VoxelGrid.IsSealed"/>.</summary>
    public Vector4 ScorchColor { get; init; } = new(0.05f, 0.04f, 0.035f, 1f);

    /// <summary>How far a heat-sealed cell goes from its own colour toward <see cref="ScorchColor"/> (0..1; a trace of the material is left).</summary>
    public float ScorchAmount { get; init; } = 0.85f;

    /// <summary>How dark the blood (<see cref="StainColor"/>, whatever this body bleeds) is in a cut that all but severs a bone cell. A bone keeps its own colour under a stain
    /// (<see cref="VoxelMaterial.Stainable"/> 0), but a blade that stopped partway into it left a notch finer than the cell, and this shows it.</summary>
    public float NotchShade { get; init; } = 0.67f;

    /// <summary>How far a bone cell goes toward that by the time it is cut through (0..1), in proportion to how much of it is cut.</summary>
    public float NotchAmount { get; init; } = 0.9f;

    /// <summary>What a fully stained cell looks like (dried blood by default) — see <see cref="VoxelGrid.Stain"/>.</summary>
    public Vector4 StainColor { get; init; } = new(0.30f, 0.01f, 0.02f, 1f);

    /// <summary>A volume the size of <paramref name="grid"/>, filled from it.</summary>
    public static VoxelVolume For(VoxelGrid grid, Vector4? stainColor = null)
    {
        ArgumentNullException.ThrowIfNull(grid);
        var volume = stainColor is { } stain
            ? new VoxelVolume(grid.Dimensions.X, grid.Dimensions.Y, grid.Dimensions.Z) { StainColor = stain }
            : new VoxelVolume(grid.Dimensions.X, grid.Dimensions.Y, grid.Dimensions.Z);
        volume.Sync(grid);
        return volume;
    }

    /// <summary>
    /// Copies <paramref name="grid"/> into the texels if it changed since the last call (its <see cref="VoxelGrid.Version"/>):
    /// each filled cell in its material's colour — the original outer surface in <see cref="VoxelMaterial.SurfaceColor"/>,
    /// anything exposed by damage in <see cref="VoxelMaterial.Color"/> — tinted toward <see cref="StainColor"/> by its stain.
    /// </summary>
    public void Sync(VoxelGrid grid) => Sync(grid, 0, null);

    /// <summary>
    /// 2026-11-12 (Mini Ring Boxing's cyanosis): as <see cref="Sync(VoxelGrid)"/>, with every filled cell's colour passed through
    /// <paramref name="recolor"/> (material, colour, cell → colour) before it is written. The cell lets a tint vary across the volume
    /// (the cyanosis is a gradient up the face). <paramref name="colorKey"/> names the recolouring:
    /// the texels are rewritten when it changes even if the grid did not, so a caller that quantises a slowly changing tint into
    /// a few keys pays for a rewrite only when the tint crosses a step.
    /// </summary>
    public void Sync(VoxelGrid grid, int colorKey, VoxelRecolor? recolor)
    {
        ArgumentNullException.ThrowIfNull(grid);
        if (grid.Dimensions != (Width, Height, Depth))
        {
            throw new ArgumentException($"Grid {grid.Dimensions} does not match the volume ({Width}, {Height}, {Depth}).", nameof(grid));
        }

        if (ReferenceEquals(grid, _source) && grid.Version == _sourceVersion && colorKey == _colorKey)
        {
            return;
        }

        // The same grid and colouring: only the cells whose material, surface flag or stain changed need new texels (a blow
        // changes a few cells of a part; rewriting the whole part every frame it is hit was most of the frame's CPU in a six-way fight).
        var incremental = _snapshot is not null && ReferenceEquals(grid, _source) && colorKey == _colorKey;
        _source = grid;
        _sourceVersion = grid.Version;
        _colorKey = colorKey;
        var snapshot = _snapshot ??= new Snapshot(CellCount);
        var (minX, minY, minZ, maxX, maxY, maxZ) = (Width, Height, Depth, -1, -1, -1);
        var cell = 0;
        for (var z = 0; z < Depth; z++)
        {
            for (var y = 0; y < Height; y++)
            {
                for (var x = 0; x < Width; x++, cell++)
                {
                    var m = grid.At(x, y, z);
                    var surface = m != 0 && grid.IsOriginalSurface(x, y, z);
                    var stain = m == 0 ? 0f : grid.Stain(x, y, z);
                    var scorched = m != 0 && grid.IsSealed(cell);
                    var notch = m == 0 ? 0f : Notch(grid, m, cell);
                    if (incremental && snapshot.Material[cell] == m && snapshot.Surface[cell] == surface && snapshot.Stain[cell].Equals(stain) && snapshot.Scorched[cell] == scorched
                        && snapshot.Notch[cell].Equals(notch))
                    {
                        continue;
                    }

                    snapshot.Material[cell] = m;
                    snapshot.Surface[cell] = surface;
                    snapshot.Stain[cell] = stain;
                    snapshot.Scorched[cell] = scorched;
                    snapshot.Notch[cell] = notch;
                    WriteTexel(4 * cell, grid, m, surface, stain, scorched, notch, recolor, x, y, z);
                    (minX, minY, minZ) = (Math.Min(minX, x), Math.Min(minY, y), Math.Min(minZ, z));
                    (maxX, maxY, maxZ) = (Math.Max(maxX, x), Math.Max(maxY, y), Math.Max(maxZ, z));
                }
            }
        }

        if (!incremental)
        {
            _lastChange = new(0, 0, 0, Width, Height, Depth);
            Revision++;
        }
        else if (maxX >= 0)
        {
            _lastChange = new(minX, minY, minZ, maxX - minX + 1, maxY - minY + 1, maxZ - minZ + 1);
            Revision++;
        }
    }

    /// <summary>
    /// Rewrites only <paramref name="cells"/> (flat indices) through <paramref name="recolor"/>, for a recolouring whose change since the last
    /// <see cref="Sync(VoxelGrid, int, VoxelRecolor?)"/> touches a few known cells (an iris that moved, an eyelid): a key change there would rewrite the whole volume.
    /// Call it after that Sync, with the same grid and the colour key left as it was.
    /// </summary>
    public void Repaint(VoxelGrid grid, IReadOnlyList<int> cells, VoxelRecolor? recolor)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(cells);
        if (!ReferenceEquals(grid, _source) || _snapshot is not { } snapshot)
        {
            throw new InvalidOperationException("Sync the volume from this grid before repainting some of its cells.");
        }

        if (cells.Count == 0)
        {
            return;
        }

        var (minX, minY, minZ, maxX, maxY, maxZ) = (Width, Height, Depth, -1, -1, -1);
        for (var i = 0; i < cells.Count; i++)
        {
            var cell = cells[i];
            var (x, y, z) = (cell % Width, cell / Width % Height, cell / (Width * Height));
            WriteTexel(4 * cell, grid, snapshot.Material[cell], snapshot.Surface[cell], snapshot.Stain[cell], snapshot.Scorched[cell], snapshot.Notch[cell], recolor, x, y, z);
            (minX, minY, minZ) = (Math.Min(minX, x), Math.Min(minY, y), Math.Min(minZ, z));
            (maxX, maxY, maxZ) = (Math.Max(maxX, x), Math.Max(maxY, y), Math.Max(maxZ, z));
        }

        _lastChange = new(minX, minY, minZ, maxX - minX + 1, maxY - minY + 1, maxZ - minZ + 1);
        Revision++;
    }

    /// <summary>
    /// Overwrites every texel with two flat colours: cells on the grid's original outer surface in <paramref name="surface"/>, every other
    /// filled cell (exposed by damage: cuts, craters, severed faces) in <paramref name="exposed"/>. A plain look for a video model
    /// (tools/vlm): the body reads as one colour and only the damage stands out. The next <see cref="Sync(VoxelGrid, int, VoxelRecolor?)"/>
    /// rewrites the whole volume from the grid again. Rewrites all cells, so it is for offline video, not the per-frame game path.
    /// </summary>
    public void Paint(VoxelGrid grid, Vector4 surface, Vector4 exposed)
    {
        ArgumentNullException.ThrowIfNull(grid);
        if (grid.Dimensions != (Width, Height, Depth))
        {
            throw new ArgumentException($"Grid {grid.Dimensions} does not match the volume ({Width}, {Height}, {Depth}).", nameof(grid));
        }

        var cell = 0;
        for (var z = 0; z < Depth; z++)
        {
            for (var y = 0; y < Height; y++)
            {
                for (var x = 0; x < Width; x++, cell++)
                {
                    var t = 4 * cell;
                    var m = grid.At(x, y, z);
                    if (m == 0)
                    {
                        Rgba[t] = Rgba[t + 1] = Rgba[t + 2] = Rgba[t + 3] = 0;
                        continue;
                    }

                    var c = grid.IsOriginalSurface(x, y, z) ? surface : exposed;
                    Rgba[t] = ToByte(c.X);
                    Rgba[t + 1] = ToByte(c.Y);
                    Rgba[t + 2] = ToByte(c.Z);
                    Rgba[t + 3] = 255;
                }
            }
        }

        _source = null; // the next Sync rewrites everything from the grid
        _snapshot = null;
        _lastChange = new(0, 0, 0, Width, Height, Depth);
        Revision++;
    }

    /// <summary>What each texel was last written from (for <see cref="Sync(VoxelGrid, int, VoxelRecolor?)"/> to rewrite only changed cells).</summary>
    private sealed class Snapshot(int cells)
    {
        public readonly byte[] Material = new byte[cells];
        public readonly bool[] Surface = new bool[cells];
        public readonly float[] Stain = new float[cells];
        public readonly bool[] Scorched = new bool[cells];
        public readonly float[] Notch = new float[cells];
    }

    /// <summary>
    /// 2026-12-23 (a gun's slide and magazine): what a <see cref="VoxelRecolor"/> returns for a cell this volume must not show. Two volumes of one grid,
    /// each hiding the other's cells, draw one damaged body as two parts that move against each other.
    /// </summary>
    public static Vector4 Hidden => Vector4.Zero;

    /// <summary>
    /// The alpha a <see cref="VoxelRecolor"/> gives an ordinary cell that lies under a separately drawn cloth (<see cref="VoxelVolumeDraw.Under"/>).
    /// 252/255: apart from an ordinary cell's 1 and from the bright cells' range, and read by the vertex shaders as the mark alone.
    /// </summary>
    public const float Sheltered = 252f / 255f;

    private Snapshot? _snapshot;

    /// <summary>How much of a bone cell is cut through (0..1; 0 for every other tissue: flesh shows its wear as a stain).</summary>
    private static float Notch(VoxelGrid grid, byte m, int cell)
    {
        var material = grid.Palette[m];
        return material.Tissue == VoxelTissue.Bone ? Math.Clamp(1f - (grid.HealthAt(cell) / MathF.Max(1e-6f, material.Toughness)), 0f, 1f) : 0f;
    }

    /// <summary>
    /// The colour <paramref name="own"/> of a cell of <paramref name="material"/> with its stain and its cut on it: what the texels show, for a caller that needs the
    /// same colour without reading them.
    /// </summary>
    public Vector4 Damaged(Vector4 own, VoxelMaterial material, VoxelGrid grid, int cell, float stain) => Damaged(own, material, stain, Notch(grid, grid.MaterialAt(cell), cell));

    private Vector4 Damaged(Vector4 own, VoxelMaterial material, float stain, float notch)
    {
        var color = Vector4.Lerp(own, StainColor, 0.85f * material.Stainable * stain);
        return Vector4.Lerp(color, StainColor * NotchShade, NotchAmount * notch) with { W = color.W };
    }

    private void WriteTexel(int t, VoxelGrid grid, byte m, bool surface, float stain, bool scorched, float notch, VoxelRecolor? recolor, int x, int y, int z)
    {
        if (m == 0)
        {
            Rgba[t] = Rgba[t + 1] = Rgba[t + 2] = Rgba[t + 3] = 0;
            return;
        }

        var material = grid.Palette[m];
        var color = surface ? material.SurfaceColor : material.Color;
        color = recolor?.Invoke(m, color, x, y, z) ?? color;
        if (color.W <= 0f)
        {
            Rgba[t] = Rgba[t + 1] = Rgba[t + 2] = Rgba[t + 3] = 0; // hidden: this volume shows only some of the grid's cells
            return;
        }

        color = Damaged(color, material, stain, notch);
        if (scorched)
        {
            // A cut sealed by heat (a plasma blade's, VoxelGrid.IsSealed) is charred: look-only, the match never reads it.
            color = Vector4.Lerp(color, ScorchColor, ScorchAmount) with { W = color.W };
        }

        Rgba[t] = ToByte(color.X);
        Rgba[t + 1] = ToByte(color.Y);
        Rgba[t + 2] = ToByte(color.Z);
        // Alpha: 255 for an ordinary filled cell; a recolour may ask for a bright surface (an eye white) with W in [0.5, 1).
        Rgba[t + 3] = color.W is >= 0.5f and < 0.999f ? ToByte(color.W) : (byte)255;
    }

    /// <summary>
    /// Where cell coordinates (cell (x, y, z) spans x..x+1 and so on) land in world space, for a grid placed by
    /// <paramref name="gridToWorld"/> (grid-local metres → world, rotation and translation).
    /// </summary>
    public static Matrix4x4 CellToWorld(VoxelGrid grid, Matrix4x4 gridToWorld)
    {
        ArgumentNullException.ThrowIfNull(grid);
        return Matrix4x4.CreateScale(grid.CellSize) * Matrix4x4.CreateTranslation(-grid.HalfExtents) * gridToWorld;
    }

    private static byte ToByte(float v) => (byte)Math.Clamp((int)MathF.Round(v * 255f), 0, 255);
}

/// <summary>Recolours one filled cell for <see cref="VoxelVolume.Sync(VoxelGrid, int, VoxelRecolor?)"/>: its material, its colour and its cell.</summary>
/// <param name="material">The cell's material id.</param>
/// <param name="color">The colour it would be written with.</param>
/// <param name="x">Cell x.</param>
/// <param name="y">Cell y.</param>
/// <param name="z">Cell z.</param>
/// <returns>The colour to write.</returns>
public delegate Vector4 VoxelRecolor(byte material, Vector4 color, int x, int y, int z);

/// <summary>One voxel volume to draw this frame: the texture and where its cell coordinates land in the world.</summary>
/// <param name="Volume">The volume (uploaded on first use and whenever its revision changes).</param>
/// <param name="CellToWorld">Cell coordinates → world (see <see cref="VoxelVolume.CellToWorld"/>).</param>
/// <param name="Opacity">How much of what lies behind the surface it hides (1 = opaque, the default). Below 1 the volume is drawn
/// after every opaque volume: a depth-only pass first, so only its nearest surface shows, then blended over the scene
/// (<see cref="VoxelVolumePipeline"/>). Clamped to 0..1 when drawn.</param>
/// <param name="Shade">How much of the surface's fixed stage light it gets (1 = as lit; below 1 for a dim room). Bright cells (eye whites, glowing
/// plasma) keep reading near their own colour. Clamped to 0..1 when drawn.</param>
/// <param name="Under">How deep a separately drawn cloth (<see cref="PrimitiveInstance.Covers"/>) may have dipped into this body and still cover it
/// [world units along the line of sight]. A pixel of a cell marked <see cref="VoxelVolume.Sheltered"/> is left out where the cloth's outside lies less than this
/// behind it; unmarked cells (a wound in a tear) always show. 0 = never. Headless rendering only (<see cref="ClothDepth"/>).</param>
/// <param name="Wearer">Which cloth covers this body: only triangles with the same <see cref="PrimitiveInstance.Covers"/> count for <paramref name="Under"/>, so an arm held in front of a coat is not eaten by the coat.</param>
public readonly record struct VoxelVolumeDraw(VoxelVolume Volume, Matrix4x4 CellToWorld, float Opacity = 1f, float Shade = 1f, float Under = 0f, int Wearer = 0)
{
    /// <summary>Drawn in the translucent passes (<see cref="Opacity"/> below 1).</summary>
    public bool IsTranslucent => Opacity < 1f;
}

/// <summary>A rectangular texel region to upload into an existing GPU image.</summary>
public readonly record struct VoxelUploadBounds(int X, int Y, int Z, int Width, int Height, int Depth);
