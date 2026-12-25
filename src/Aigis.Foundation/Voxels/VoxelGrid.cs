using System.Numerics;

namespace Aigis.Foundation.Voxels;

/// <summary>What a voxel is made of, as far as the engine's damage rules care.</summary>
public enum VoxelTissue : byte
{
    /// <summary>Nothing (carved away, or never there).</summary>
    Empty = 0,

    /// <summary>Soft tissue: skin and muscle. Cheap to carve; how much is left is how strong a part still is.</summary>
    Flesh = 1,

    /// <summary>Structural tissue. Tough to carve; a part whose bone no longer spans it falls apart there.</summary>
    Bone = 2,

    /// <summary>An organ. Destroying enough of a <see cref="VoxelMaterial.Vital"/> one kills.</summary>
    Organ = 3,

    /// <summary>Lifeless solid matter (a weapon's iron or wood): breaks, but is neither flesh nor bone to the damage rules.</summary>
    Solid = 4,
}

/// <summary>
/// How a material stands up to being pressed by another voxel body (<c>VoxelContact</c>): what it weighs, the pressure
/// it gives way under, how far it gives before that, and the bending stress that snaps it.
/// </summary>
/// <param name="Density">Mass per volume [kg/m³].</param>
/// <param name="Strength">Contact pressure it yields under [Pa]: above it, the cells pressed are crushed or cut away,
/// each costing <c>Strength × cell volume</c> of energy. Below it, the contact only pushes.</param>
/// <param name="Give">How far [m] the material gives under a blow before it either yields or stops the blow (soft
/// flesh gives far, iron hardly at all). The two sides' give is the stopping distance of a blow, so it sets the force:
/// <c>kinetic energy / give</c>.</param>
/// <param name="Tensile">Bending stress it snaps at [Pa]; null for a material that never snaps as a beam (a body part
/// held together by its joints and bone).</param>
/// <param name="Stiffness">Young's modulus [Pa]: how hard a beam of it is to bend. A slender body flexes under a blow,
/// which caps the force a blow can put on it; null = rigid (the contact's give alone sets the force).</param>
/// <param name="Wear">2026-11-12: the share of a cell's <see cref="VoxelMaterial.Toughness"/> one blow that presses it at its
/// full <paramref name="Strength"/> without breaking it wears away (a blow at a fraction r of it wears r² of that). Repeated
/// blows that each hold still tear it in the end, and the wear shows as a stain on the way (<see cref="VoxelGrid.Wear"/>).
/// Null = never worn (only a blow past its strength breaks it).</param>
/// <param name="PassiveTie">2026-11-20: the tensile stress [Pa] a soft cell that bears no bending of its own (the sheaths and
/// ligaments in flesh, the skin) takes as a tie across a bent beam's section, whatever the body does. The stretched side's ties
/// take the bending up to what they can hold before the load-bearing cells do (see <c>VoxelBending.FindBreak</c>); a tie yields,
/// it never snaps the beam. Null = none.</param>
/// <param name="ActiveTie">2026-11-20: the further tensile stress [Pa] a contractile cell (a muscle) takes as a tie at full
/// activation; it scales with the beam's activation (0 = slack: a fainted or dead body). Null = none.</param>
/// <param name="Friction">2026-12-04: the material's surface friction coefficient (dry, against a typical partner: skin, leather, canvas).
/// A body's friction is the mean over the cells of its original outer surface that state one (<c>VoxelBody</c>, material mode); two
/// bodies in contact take the lower of their two (the world's combine rule). Null = states none (a body with no such cell keeps the
/// world's friction).</param>
/// <param name="Ablation">2026-12-19: the heat [J/kg] that takes a cell of it away when something hot enough touches it (a plasma blade):
/// warming the water in soft tissue to the boil and boiling it off, melting metal and glass, charring wood. Null = states none (the caller's
/// default, that of water-rich tissue). Read only by a heat source; pressure contacts never use it.</param>
/// <param name="Rupture">2026-12-22: the tensile stress [Pa], over the cell's section, at which a soft cell is pulled apart (a joint's flesh
/// under a pull). Skin takes far more pull than the pressure it is crushed or cut under. Null = the same as <paramref name="Strength"/>.
/// Contacts and beams never read it.</param>
/// <param name="Crush">2026-12-23: the pressure [Pa] at which it flows aside for a small fast penetrator (a bullet): the confined crushing
/// strength, for materials whose <paramref name="Strength"/> is their (much lower) tensile or cross-grain value. Null = <paramref name="Strength"/>.
/// Read only by a penetrator; pressure contacts never use it.</param>
/// <param name="Cut">2026-12-24: the pressure [Pa] at which it parts before a blade's edge, for a loose bundle of fibres (hair) that packs together
/// and passes a blunt push on but has nothing to hold it up against an edge. Null = <paramref name="Strength"/>. Read only where a blade's edge
/// (<c>VoxelBody.Edge</c>) is what presses; every blunt contact uses <paramref name="Strength"/>.</param>
public sealed record VoxelMechanics(float Density, float Strength, float Give, float? Tensile = null, float? Stiffness = null, float? Wear = null,
    float? PassiveTie = null, float? ActiveTie = null, float? Friction = null, float? Ablation = null, float? Rupture = null, float? Crush = null, float? Cut = null)
{
    /// <summary>Soft default for a material that states none (yields easily, never snaps). MiniRing real-scale stage 2: the old doll-world default (1000 kg/m³, 0.5 MPa, 4 mm) scaled by the similarity factors (density ×0.4474, stress ×1.260, length ×2.817).</summary>
    public static VoxelMechanics Default { get; } = new(447.4f, 0.6301e6f, 0.01127f);
}

/// <summary>
/// One material a <see cref="VoxelGrid"/> cell can hold. The engine only reads <see cref="Tissue"/>,
/// <see cref="Toughness"/> and <see cref="Vital"/>; the colour is for whoever draws it.
/// </summary>
/// <param name="Name">Human-readable name (logs, tests).</param>
/// <param name="Tissue">How the damage rules treat it.</param>
/// <param name="Toughness">Damage needed to carve one voxel away (flesh ≈ 1). Partial damage is kept per voxel.</param>
/// <param name="Vital">Losing enough of this material kills (brain, heart).</param>
/// <param name="Color">RGBA when the voxel is exposed inside the body.</param>
/// <param name="SurfaceColor">RGBA when the voxel is still the body's original outer surface (skin).</param>
/// <param name="Stainable">How much a stain shows on it (0 = never: an organ keeps its own colour; 1 = fully: skin bloodied).</param>
/// <param name="Mechanics">How it behaves when another voxel body presses on it (null = <see cref="VoxelMechanics.Default"/>).</param>
public sealed record VoxelMaterial(string Name, VoxelTissue Tissue, float Toughness, bool Vital, Vector4 Color, Vector4 SurfaceColor, float Stainable = 1f, VoxelMechanics? Mechanics = null)
{
    /// <summary>Its mechanics, or the soft default.</summary>
    public VoxelMechanics MechanicsOrDefault => Mechanics ?? VoxelMechanics.Default;
}

/// <summary>A material table: index 0 is always <see cref="VoxelTissue.Empty"/>; a grid cell stores an index.</summary>
public sealed class VoxelPalette
{
    private readonly VoxelMaterial[] _materials;

    public VoxelPalette(IReadOnlyList<VoxelMaterial> materials)
    {
        ArgumentNullException.ThrowIfNull(materials);
        if (materials.Count == 0 || materials[0].Tissue != VoxelTissue.Empty)
        {
            throw new ArgumentException("Material 0 must be the empty material.", nameof(materials));
        }

        if (materials.Count > 256)
        {
            throw new ArgumentException("At most 256 materials (a cell is one byte).", nameof(materials));
        }

        foreach (var m in materials.Skip(1))
        {
            if (m.Tissue == VoxelTissue.Empty || !(m.Toughness > 0f) || !float.IsFinite(m.Toughness))
            {
                throw new ArgumentException($"Material '{m.Name}' needs a non-empty tissue and a positive toughness.", nameof(materials));
            }

            static bool Positive(float v) => v > 0f && float.IsFinite(v);
            if (m.Mechanics is { } k && !(Positive(k.Density) && Positive(k.Strength) && Positive(k.Give)
                && (k.Tensile is null || Positive(k.Tensile.Value)) && (k.Stiffness is null || Positive(k.Stiffness.Value))))
            {
                throw new ArgumentException($"Material '{m.Name}' needs a positive density, strength, give and (if any) tensile strength and stiffness.", nameof(materials));
            }
        }

        _materials = [.. materials];
    }

    public int Count => _materials.Length;

    public VoxelMaterial this[byte index] => _materials[index];
}

/// <summary>One voxel taken away by <see cref="VoxelGrid.Carve"/>: where it was (grid-local, metres) and what it was.</summary>
public readonly record struct RemovedVoxel(Vector3 LocalCenter, byte Material, bool WasSurface);

/// <summary>
/// A box filled with voxels (pure data, no physics): the inside of one rigid part. The grid exactly fills a box of
/// <see cref="HalfExtents"/> centred on the grid's own origin; cell <c>(x, y, z)</c> spans
/// <c>-HalfExtents + (x, y, z) * CellSize</c> to the next corner.
/// <para>
/// Damage carves cells away (<see cref="Carve"/>). Each cell keeps its remaining health so tough tissue (bone) gives way
/// over several blows. The grid tracks what is left per material, and whether its bone still spans it along an axis
/// (<see cref="FindBoneBreak"/>), which is what tells a caller a limb has been broken through.
/// </para>
/// Deterministic: no randomness, and every iteration is in index order.
/// </summary>
public sealed class VoxelGrid
{
    private readonly byte[] _cells;
    private readonly float[] _health;
    private readonly bool[] _surface;
    private readonly float[] _stain;
    private readonly bool[] _sealed;
    private readonly int[] _remaining;
    private readonly int[] _initial;

    public VoxelGrid(VoxelPalette palette, Vector3 halfExtents, float targetCellSize, Func<Vector3, Vector3, byte> fill)
        : this(palette, halfExtents, CellsFor(halfExtents, targetCellSize), fill)
    {
    }

    /// <param name="palette">The materials cells refer to.</param>
    /// <param name="halfExtents">Half the box's size [m].</param>
    /// <param name="dimensions">Cells along x, y, z (each ≥ 1).</param>
    /// <param name="fill">Material of the cell whose centre is at the first argument (grid-local, metres); the second
    /// argument is the centre in normalised box coordinates (−1..1 on each axis).</param>
    public VoxelGrid(VoxelPalette palette, Vector3 halfExtents, (int X, int Y, int Z) dimensions, Func<Vector3, Vector3, byte> fill)
    {
        ArgumentNullException.ThrowIfNull(palette);
        ArgumentNullException.ThrowIfNull(fill);
        if (!(halfExtents.X > 0f && halfExtents.Y > 0f && halfExtents.Z > 0f))
        {
            throw new ArgumentOutOfRangeException(nameof(halfExtents), halfExtents, "Half extents must be positive.");
        }

        if (dimensions.X < 1 || dimensions.Y < 1 || dimensions.Z < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(dimensions), dimensions, "Every dimension needs at least one cell.");
        }

        Palette = palette;
        HalfExtents = halfExtents;
        Dimensions = dimensions;
        CellSize = 2f * halfExtents / new Vector3(dimensions.X, dimensions.Y, dimensions.Z);
        var count = dimensions.X * dimensions.Y * dimensions.Z;
        _cells = new byte[count];
        _health = new float[count];
        _surface = new bool[count];
        _stain = new float[count];
        _sealed = new bool[count];
        _remaining = new int[palette.Count];
        _initial = new int[palette.Count];
        for (var z = 0; z < dimensions.Z; z++)
        {
            for (var y = 0; y < dimensions.Y; y++)
            {
                for (var x = 0; x < dimensions.X; x++)
                {
                    var i = Index(x, y, z);
                    var center = CellCenter(x, y, z);
                    var material = fill(center, center / halfExtents);
                    if (material >= palette.Count)
                    {
                        throw new ArgumentException($"Fill returned material {material}, but the palette has {palette.Count}.", nameof(fill));
                    }

                    _cells[i] = material;
                    _health[i] = material == 0 ? 0f : palette[material].Toughness;
                    _remaining[material]++;
                }
            }
        }

        // The original outer surface (skin): every filled cell that can be seen before any damage — on the box's
        // boundary, or next to a cell the fill left empty (a body shaped by a mesh inside its box).
        for (var i = 0; i < count; i++)
        {
            var (x, y, z) = Coordinates(i);
            _surface[i] = IsExposed(x, y, z);
        }

        _remaining[0] = 0;
        Array.Copy(_remaining, _initial, _remaining.Length);
    }

    private VoxelGrid(VoxelPalette palette, Vector3 halfExtents, (int X, int Y, int Z) dimensions)
    {
        Palette = palette;
        HalfExtents = halfExtents;
        Dimensions = dimensions;
        CellSize = 2f * halfExtents / new Vector3(dimensions.X, dimensions.Y, dimensions.Z);
        var count = dimensions.X * dimensions.Y * dimensions.Z;
        _cells = new byte[count];
        _health = new float[count];
        _surface = new bool[count];
        _stain = new float[count];
        _sealed = new bool[count];
        _remaining = new int[palette.Count];
        _initial = new int[palette.Count];
    }

    public VoxelPalette Palette { get; }

    public Vector3 HalfExtents { get; }

    public (int X, int Y, int Z) Dimensions { get; }

    public Vector3 CellSize { get; }

    /// <summary>Bumped on every change, so a renderer can cache what it built from the grid.</summary>
    public int Version { get; private set; }

    /// <summary>Revision of cell occupancy and materials, independent of surface wear and stain.</summary>
    public int GeometryVersion { get; private set; }

    /// <summary>
    /// Bumped whenever an empty cell becomes filled (a cell set, put back or shifted into). Between two equal values the filled
    /// cells only ever went away, so anything built from an older shape that says "no filled cell nearer than this" stays a safe
    /// lower bound (the contact sweep's distance field, <c>VoxelDistance</c>).
    /// </summary>
    public int GrowthVersion { get; private set; }

    /// <summary>How many cell writes that may change the shape there have been (each cell emptied, filled or changed in material
    /// counts once; a change of many cells at once counts as more than <see cref="ChangeLogCapacity"/>, so readers rebuild).</summary>
    public long ChangeCount { get; private set; }

    /// <summary>How many of the latest changed cells <see cref="ChangedSince"/> can still name.</summary>
    public const int ChangeLogCapacity = 4096;

    private int[]? _changeLog;

    /// <summary>
    /// 2026-11-29: adds to <paramref name="into"/> the cells changed since <see cref="ChangeCount"/> was <paramref name="since"/> (a cell may
    /// appear more than once), so what was built from the cells (a beam's sections) is brought up to date where they changed only. False
    /// (nothing added) if too many changed since to name them: rebuild from all the cells.
    /// </summary>
    public bool ChangedSince(long since, ICollection<int> into)
    {
        ArgumentNullException.ThrowIfNull(into);
        if (since > ChangeCount || ChangeCount - since > ChangeLogCapacity || (since < ChangeCount && _changeLog is null))
        {
            return false;
        }

        for (var s = since; s < ChangeCount; s++)
        {
            into.Add(_changeLog![(int)(s % ChangeLogCapacity)]);
        }

        return true;
    }

    private void LogChange(int index)
    {
        (_changeLog ??= new int[ChangeLogCapacity])[(int)(ChangeCount % ChangeLogCapacity)] = index;
        ChangeCount++;
    }

    private void LogBulkChange() => ChangeCount += ChangeLogCapacity + 1;

    public int CellCount => _cells.Length;

    /// <summary>The material of every cell by index (read-only; the same values as <see cref="MaterialAt"/>). For the contact kernels
    /// (docs/plans/GPU_VOXEL_PLAN.md §7), which read the grid through a flat view instead of a call per cell.</summary>
    public ReadOnlyMemory<byte> Materials => _cells;

    public float TotalHealth => _health.Sum();

    public (byte Material, float Health, bool Surface, float Stain) CellState(int index)
        => (_cells[index], _health[index], _surface[index], _stain[index]);

    /// <summary>Transfers complete tissue state when a contact shape is rearranged.</summary>
    public void SetCellState(int index, (byte Material, float Health, bool Surface, float Stain) state)
    {
        if (state.Material >= Palette.Count || !float.IsFinite(state.Health) || state.Health < 0f || !float.IsFinite(state.Stain))
        {
            throw new ArgumentOutOfRangeException(nameof(state));
        }

        if (_cells[index] != 0)
        {
            _remaining[_cells[index]]--;
        }
        else if (state.Material != 0)
        {
            GrowthVersion++;
        }

        LogChange(index);
        _cells[index] = state.Material;
        _health[index] = state.Material == 0 ? 0f : state.Health;
        _surface[index] = state.Surface;
        _stain[index] = state.Stain;
        _sealed[index] = false;
        if (state.Material != 0)
        {
            _remaining[state.Material]++;
        }

        Version++;
        GeometryVersion++;
    }

    /// <summary>Cells of this material left now.</summary>
    public int Remaining(byte material) => _remaining[material];

    /// <summary>Cells of this material the grid started with (after a split, what the piece started with).</summary>
    public int Initial(byte material) => _initial[material];

    /// <summary>Fraction of a tissue left, over every material of that tissue (1 if the grid never had any).</summary>
    public float Fraction(VoxelTissue tissue)
    {
        int left = 0, start = 0;
        for (var m = 1; m < Palette.Count; m++)
        {
            if (Palette[(byte)m].Tissue == tissue)
            {
                left += _remaining[m];
                start += _initial[m];
            }
        }

        return start == 0 ? 1f : (float)left / start;
    }

    /// <summary>Fraction of one material left (1 if the grid never had any).</summary>
    public float Fraction(byte material) => _initial[material] == 0 ? 1f : (float)_remaining[material] / _initial[material];

    public int Index(int x, int y, int z) => x + (Dimensions.X * (y + (Dimensions.Y * z)));

    public byte At(int x, int y, int z) => _cells[Index(x, y, z)];

    /// <summary>Whether the cell is still part of the original outer surface (skin) — drawn in its surface colour.</summary>
    public bool IsOriginalSurface(int x, int y, int z) => _surface[Index(x, y, z)];

    /// <summary>Whether the cell at flat <paramref name="index"/> is part of the original outer surface (see <see cref="IsOriginalSurface"/>).</summary>
    public bool IsOriginalSurfaceAt(int index) => _surface[index];

    /// <summary>How much the cell is stained by the blows around it (0 = clean … 1 = soaked). For drawing (blood, scorch).</summary>
    public float Stain(int x, int y, int z) => _stain[Index(x, y, z)];

    /// <summary>
    /// Whether the cell's exposed face was sealed by heat (a plasma blade's cut: the tissue and blood at the cut set at once,
    /// so nothing seeps from it). Carried with the cell when it moves or splits off; cleared when the cell is emptied or refilled.
    /// Look-only: the match never reads it.
    /// </summary>
    public bool IsSealed(int index) => _sealed[index];

    /// <summary>Marks a filled cell's face as sealed by heat (<see cref="IsSealed"/>). An empty cell is left as it is.</summary>
    public void Seal(int index)
    {
        if (_cells[index] != 0)
        {
            _sealed[index] = true;
        }
    }

    public Vector3 CellCenter(int x, int y, int z) => -HalfExtents + (new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) * CellSize);

    /// <summary>Whether a filled cell can be seen: on the grid's boundary, or next to an empty cell.</summary>
    public bool IsExposed(int x, int y, int z)
    {
        if (At(x, y, z) == 0)
        {
            return false;
        }

        var (nx, ny, nz) = Dimensions;
        return x == 0 || y == 0 || z == 0 || x == nx - 1 || y == ny - 1 || z == nz - 1
            || At(x - 1, y, z) == 0 || At(x + 1, y, z) == 0
            || At(x, y - 1, z) == 0 || At(x, y + 1, z) == 0
            || At(x, y, z - 1) == 0 || At(x, y, z + 1) == 0;
    }

    /// <summary>
    /// Changes the material of cells before any damage (a skin layer over the original surface, say):
    /// <paramref name="remap"/> gets each filled cell's coordinates, material and whether it is on the original surface,
    /// and returns the material it should be. Health, counts and the starting counts follow the new materials.
    /// </summary>
    public void Remap(Func<(int X, int Y, int Z), byte, bool, byte> remap)
    {
        ArgumentNullException.ThrowIfNull(remap);
        for (var i = 0; i < _cells.Length; i++)
        {
            var current = _cells[i];
            if (current == 0)
            {
                continue;
            }

            var next = remap(Coordinates(i), current, _surface[i]);
            if (next == current)
            {
                continue;
            }

            if (next == 0 || next >= Palette.Count)
            {
                throw new ArgumentException($"Remap returned material {next}; it must be a filled material of the palette.", nameof(remap));
            }

            _remaining[current]--;
            _initial[current]--;
            _remaining[next]++;
            _initial[next]++;
            _cells[i] = next;
            _health[i] = Palette[next].Toughness;
        }

        LogBulkChange();
        Version++;
        GeometryVersion++;
    }

    /// <summary>
    /// Carves a blow into the grid. The blow lands at <paramref name="localPoint"/> heading along
    /// <paramref name="localDirection"/> and carries <paramref name="energy"/> units of damage (one unit carves one
    /// flesh voxel). Cells are hit nearest-first along a short drill line from the contact point inward, so a blow
    /// digs a crater through skin before it reaches bone, and bone's toughness stops a weak blow at the bone.
    /// </summary>
    /// <param name="localPoint">Where the blow landed (grid-local, metres).</param>
    /// <param name="localDirection">Direction the blow travels (grid-local; normalised here).</param>
    /// <param name="energy">Damage to spend.</param>
    /// <param name="removed">Receives every cell carved away.</param>
    /// <returns>Damage actually spent (less than <paramref name="energy"/> only if the reachable cells ran out).</returns>
    public float Carve(Vector3 localPoint, Vector3 localDirection, float energy, ICollection<RemovedVoxel> removed)
    {
        ArgumentNullException.ThrowIfNull(removed);
        if (!(energy > 0f) || !float.IsFinite(energy))
        {
            return 0f;
        }

        var dir = localDirection.LengthSquared() > 1e-12f ? Vector3.Normalize(localDirection) : -Vector3.Normalize(localPoint + new Vector3(1e-6f));
        var cell = MathF.Max(CellSize.X, MathF.Max(CellSize.Y, CellSize.Z));
        // Reach grows with the energy: a light touch scuffs, a heavy blow digs (about the cube root of the cells it pays for).
        var reach = cell * (1.5f + (1.2f * MathF.Cbrt(energy)));
        var start = Vector3.Clamp(localPoint, -HalfExtents, HalfExtents);
        var end = start + (dir * reach);
        var candidates = new List<(float Score, int Index)>();
        ForEachCellNear(start, end, reach, (i, center) =>
        {
            var along = Math.Clamp(Vector3.Dot(center - start, dir), 0f, reach);
            var off = Vector3.Distance(center, start + (dir * along));
            if (off > reach * 0.75f)
            {
                return;
            }

            // Nearest to the drill line first, and shallower before deeper.
            candidates.Add((off + (0.6f * along), i));
        });
        candidates.Sort((a, b) => a.Score != b.Score ? a.Score.CompareTo(b.Score) : a.Index.CompareTo(b.Index));

        var spent = 0f;
        foreach (var (_, i) in candidates)
        {
            if (energy - spent <= 1e-4f)
            {
                break;
            }

            var hit = MathF.Min(_health[i], energy - spent);
            _health[i] -= hit;
            spent += hit;
            if (_health[i] <= 1e-4f)
            {
                var (x, y, z) = Coordinates(i);
                removed.Add(new RemovedVoxel(CellCenter(x, y, z), _cells[i], _surface[i]));
                Clear(i);
            }
        }

        // The cells around the crater are stained (a blow leaves more mark than the hole it digs): strongest at the
        // contact, fading out a little past the crater (kept tight so the colours of what lies beneath still read).
        var stainReach = reach * 1.4f;
        ForEachCellNear(start, start, stainReach, (i, center) =>
        {
            var d = Vector3.Distance(center, start);
            if (d < stainReach)
            {
                _stain[i] = MathF.Min(1f, _stain[i] + (0.35f * (1f - (d / stainReach))));
            }
        });

        Version++;
        GeometryVersion++;
        return spent;
    }

    /// <summary>The volume of one cell [m³].</summary>
    public float CellVolume => CellSize.X * CellSize.Y * CellSize.Z;

    /// <summary>The index of the filled cell whose box holds <paramref name="local"/> (grid-local, metres), or −1 if the
    /// point is outside the grid or in an empty cell.</summary>
    public int FilledCellAt(Vector3 local)
    {
        var i = CellAt(local);
        return i >= 0 && _cells[i] != 0 ? i : -1;
    }

    /// <summary>The index of the cell (filled or not) whose box holds <paramref name="local"/>, or −1 outside the grid.</summary>
    public int CellAt(Vector3 local)
    {
        var f = (local + HalfExtents) / CellSize;
        if (!(f.X >= 0f && f.Y >= 0f && f.Z >= 0f))
        {
            return -1;
        }

        var (x, y, z) = ((int)f.X, (int)f.Y, (int)f.Z);
        if (x >= Dimensions.X || y >= Dimensions.Y || z >= Dimensions.Z)
        {
            return -1;
        }

        return Index(x, y, z);
    }

    /// <summary>The material at a cell index.</summary>
    public byte MaterialAt(int index) => _cells[index];

    /// <summary>Remaining tissue health in a cell (zero after removal).</summary>
    public float HealthAt(int index) => _health[index];

    /// <summary>
    /// Breaks one filled cell away whole (crushed or cut by a contact, not worn down like <see cref="Carve"/>), adds it to
    /// <paramref name="removed"/>, and stains the cells next to it a little (<paramref name="neighbourStain"/> each: blood from
    /// the break). False if the cell was already empty.
    /// </summary>
    public bool Break(int index, ICollection<RemovedVoxel> removed, float neighbourStain = 0.25f)
    {
        ArgumentNullException.ThrowIfNull(removed);
        if (_cells[index] == 0)
        {
            return false;
        }

        var (x, y, z) = Coordinates(index);
        removed.Add(new RemovedVoxel(CellCenter(x, y, z), _cells[index], _surface[index]));
        Clear(index);
        var (nx, ny, nz) = Dimensions;
        foreach (var (dx, dy, dz) in Neighbours)
        {
            var (ax, ay, az) = (x + dx, y + dy, z + dz);
            if (ax >= 0 && ay >= 0 && az >= 0 && ax < nx && ay < ny && az < nz)
            {
                var j = Index(ax, ay, az);
                _stain[j] = MathF.Min(1f, _stain[j] + neighbourStain);
            }
        }

        Version++;
        GeometryVersion++;
        return true;
    }

    private static readonly (int X, int Y, int Z)[] Neighbours = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];

    /// <summary>
    /// Along <paramref name="axis"/> (0 = x, 1 = y, 2 = z), the first slice (counted from the <paramref name="fromHigh"/>
    /// end) that has no bone left while both of its sides still do — i.e. where the bone has been broken through.
    /// Null if the bone still spans the grid, or the grid never had bone along that axis.
    /// <para>
    /// A joint at an end carries the bone on into the next body, so it counts as bone: <paramref name="lowJoint"/> /
    /// <paramref name="highJoint"/> are the slices (usually just outside the grid, −1 or the slice count) where a joint
    /// holds the bone's end. With them, bone carved away right at its end — the elbow end of an upper arm — is a break
    /// between the joint and what is left, not a bone that merely got shorter.
    /// </para>
    /// <para>
    /// <paramref name="searchLow"/> / <paramref name="searchHigh"/> limit which slices may be reported (inclusive; a body whose bone
    /// is a long column but that only breaks in one short stretch, like a head on its neck). The bone on both sides still counts.
    /// </para>
    /// </summary>
    public int? FindBoneBreak(int axis, bool fromHigh, int? lowJoint = null, int? highJoint = null, int? searchLow = null, int? searchHigh = null)
    {
        var slices = Slices(axis);
        var bone = new int[slices];
        int first = -1, last = -1;
        for (var i = 0; i < _cells.Length; i++)
        {
            if (_cells[i] != 0 && Palette[_cells[i]].Tissue == VoxelTissue.Bone)
            {
                var c = Coordinates(i);
                var s = axis == 0 ? c.X : axis == 1 ? c.Y : c.Z;
                bone[s]++;
                first = first < 0 || s < first ? s : first;
                last = Math.Max(last, s);
            }
        }

        if (first < 0)
        {
            // No bone left at all: broken only if a joint holds each end (the whole span between them is gone).
            first = lowJoint ?? int.MaxValue;
            last = highJoint ?? int.MinValue;
        }
        else
        {
            first = lowJoint is { } low ? Math.Min(low, first) : first;
            last = highJoint is { } high ? Math.Max(high, last) : last;
        }

        if (first >= last)
        {
            return null;
        }

        bool Empty(int s) => s >= 0 && s < slices && s != lowJoint && s != highJoint && bone[s] == 0
            && s >= (searchLow ?? 0) && s <= (searchHigh ?? int.MaxValue);
        if (fromHigh)
        {
            for (var s = last; s > first; s--)
            {
                if (Empty(s))
                {
                    return s;
                }
            }
        }
        else
        {
            for (var s = first; s < last; s++)
            {
                if (Empty(s))
                {
                    return s;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// What still holds the two sides of slice <paramref name="slice"/> of <paramref name="axis"/> together: the filled
    /// cells of that slice that a path of face-touching filled cells joins to both sides (flesh left across a broken bone).
    /// The slice's bone does not count (the bone is what broke there, whether carved away or snapped by bending).
    /// Empty if nothing joins them (cut clean through, or one side is empty). The cells' indices are returned so a caller
    /// can weigh, from their materials, how much the bridge can carry.
    /// </summary>
    public IReadOnlyList<int> Bridge(int axis, int slice)
    {
        var slices = Slices(axis);
        if (slice <= 0 || slice >= slices - 1)
        {
            return [];
        }

        int SliceOf(int i)
        {
            var c = Coordinates(i);
            return axis == 0 ? c.X : axis == 1 ? c.Y : c.Z;
        }

        // Flood from every filled cell below the slice; the slice's cells reached that also touch a reached cell above it
        // (or lead on to one) are the bridge. One flood finds both: anything above the slice it reaches came through the slice.
        var reached = new bool[_cells.Length];
        var queue = new Queue<int>();
        for (var i = 0; i < _cells.Length; i++)
        {
            if (_cells[i] != 0 && SliceOf(i) < slice)
            {
                reached[i] = true;
                queue.Enqueue(i);
            }
        }

        var (nx, ny, nz) = Dimensions;
        while (queue.Count > 0)
        {
            var i = queue.Dequeue();
            var (x, y, z) = Coordinates(i);
            foreach (var (dx, dy, dz) in Neighbours)
            {
                var (ax, ay, az) = (x + dx, y + dy, z + dz);
                if (ax < 0 || ay < 0 || az < 0 || ax >= nx || ay >= ny || az >= nz)
                {
                    continue;
                }

                var j = Index(ax, ay, az);
                if (_cells[j] != 0 && !reached[j] && !(SliceOf(j) == slice && Palette[_cells[j]].Tissue == VoxelTissue.Bone))
                {
                    reached[j] = true;
                    queue.Enqueue(j);
                }
            }
        }

        // The slice's reached cells that a reached cell above the slice touches, flooded back within the slice (a bridge cell
        // need not sit right under one that continues upward).
        var bridge = new List<int>();
        var onBridge = new bool[_cells.Length];
        var within = new Queue<int>();
        for (var i = 0; i < _cells.Length; i++)
        {
            if (!reached[i] || SliceOf(i) != slice)
            {
                continue;
            }

            var (x, y, z) = Coordinates(i);
            var above = axis == 0 ? Index(x + 1, y, z) : axis == 1 ? Index(x, y + 1, z) : Index(x, y, z + 1);
            if (reached[above])
            {
                onBridge[i] = true;
                within.Enqueue(i);
            }
        }

        while (within.Count > 0)
        {
            var i = within.Dequeue();
            bridge.Add(i);
            var (x, y, z) = Coordinates(i);
            foreach (var (dx, dy, dz) in Neighbours)
            {
                var (ax, ay, az) = (x + dx, y + dy, z + dz);
                if (ax < 0 || ay < 0 || az < 0 || ax >= nx || ay >= ny || az >= nz)
                {
                    continue;
                }

                var j = Index(ax, ay, az);
                if (reached[j] && !onBridge[j] && SliceOf(j) == slice)
                {
                    onBridge[j] = true;
                    within.Enqueue(j);
                }
            }
        }

        bridge.Sort();
        return bridge;
    }

    /// <summary>
    /// Cuts the grid at slice <paramref name="slice"/> of <paramref name="axis"/>: every cell on the
    /// <paramref name="takeHigh"/> side of the slice (the slice itself excluded) moves into a new grid, which is returned
    /// with the offset of its centre from this grid's centre. The cells left behind are unchanged; this grid keeps its
    /// size (the moved cells are simply empty now). Null if nothing would move.
    /// </summary>
    public (VoxelGrid Piece, Vector3 CenterOffset)? Split(int axis, int slice, bool takeHigh)
    {
        var slices = Slices(axis);
        var from = takeHigh ? slice + 1 : 0;
        var to = takeHigh ? slices : slice; // exclusive
        if (to - from <= 0)
        {
            return null;
        }

        var dims = axis switch
        {
            0 => (to - from, Dimensions.Y, Dimensions.Z),
            1 => (Dimensions.X, to - from, Dimensions.Z),
            _ => (Dimensions.X, Dimensions.Y, to - from),
        };
        var half = HalfExtents;
        var axisHalf = 0.5f * (to - from) * Component(CellSize, axis);
        half = axis == 0 ? half with { X = axisHalf } : axis == 1 ? half with { Y = axisHalf } : half with { Z = axisHalf };
        var piece = new VoxelGrid(Palette, half, dims);
        var moved = 0;
        // Only the slices that move, in cell order (x fastest, then y, then z): the same cells in the same order as a pass over the
        // whole grid that skips the rest, without dividing every index back into coordinates.
        var (xFrom, xTo) = axis == 0 ? (from, to) : (0, Dimensions.X);
        var (yFrom, yTo) = axis == 1 ? (from, to) : (0, Dimensions.Y);
        var (zFrom, zTo) = axis == 2 ? (from, to) : (0, Dimensions.Z);
        for (var z = zFrom; z < zTo; z++)
        {
            for (var y = yFrom; y < yTo; y++)
            {
                for (var x = xFrom; x < xTo; x++)
                {
                    var i = Index(x, y, z);
                    var j = piece.Index(axis == 0 ? x - from : x, axis == 1 ? y - from : y, axis == 2 ? z - from : z);
                    var m = _cells[i];
                    piece._cells[j] = m;
                    piece._health[j] = _health[i];
                    piece._surface[j] = _surface[i];
                    piece._stain[j] = _stain[i];
                    piece._sealed[j] = _sealed[i];
                    piece._remaining[m] += m == 0 ? 0 : 1;
                    piece._initial[m] += m == 0 ? 0 : 1;
                    if (m != 0)
                    {
                        moved++;
                        Clear(i);
                    }
                }
            }
        }

        if (moved == 0)
        {
            return null;
        }

        Version++;
        GeometryVersion++;
        var centerAxis = -Component(HalfExtents, axis) + (0.5f * (from + to) * Component(CellSize, axis));
        var offset = axis == 0 ? new Vector3(centerAxis, 0f, 0f) : axis == 1 ? new Vector3(0f, centerAxis, 0f) : new Vector3(0f, 0f, centerAxis);
        return (piece, offset);
    }

    [ThreadStatic]
    private static bool[]? _seenScratch;

    [ThreadStatic]
    private static int[]? _stackScratch;

    /// <summary>
    /// Whether the filled cells are one connected piece (6-neighbour). Allocation-free (thread-local scratch buffers): the cheap
    /// question to ask every step a body was carved, before <see cref="ConnectedComponents"/> splits it up. An empty grid is connected.
    /// </summary>
    public bool IsConnected()
    {
        var (nx, ny, nz) = Dimensions;
        var total = FilledCount;
        if (total <= 1)
        {
            return true;
        }

        var start = Array.FindIndex(_cells, c => c != 0);
        var seen = _seenScratch is { } s && s.Length >= _cells.Length ? s : (_seenScratch = new bool[_cells.Length]);
        var stack = _stackScratch is { } t && t.Length >= _cells.Length ? t : (_stackScratch = new int[_cells.Length]);
        Array.Clear(seen, 0, _cells.Length);
        var top = 0;
        var reached = 1;
        seen[start] = true;
        stack[top++] = start;
        var layer = nx * ny;
        while (top > 0)
        {
            var i = stack[--top];
            var x = i % nx;
            var y = i / nx % ny;
            var z = i / layer;
            // Neighbours in the same order as ConnectedComponents (the order does not change the result, only how it is walked).
            for (var d = 0; d < 6; d++)
            {
                var j = d switch
                {
                    0 => x > 0 ? i - 1 : -1,
                    1 => x < nx - 1 ? i + 1 : -1,
                    2 => y > 0 ? i - nx : -1,
                    3 => y < ny - 1 ? i + nx : -1,
                    4 => z > 0 ? i - layer : -1,
                    _ => z < nz - 1 ? i + layer : -1,
                };
                if (j >= 0 && !seen[j] && _cells[j] != 0)
                {
                    seen[j] = true;
                    reached++;
                    stack[top++] = j;
                }
            }
        }

        return reached == total;
    }

    /// <summary>
    /// The filled cells grouped into connected components (6-neighbour: cells that share a face). Each component is its cells'
    /// indices; components come in the order of their lowest cell index, and the cells of one in the order they were reached
    /// (deterministic). <paramref name="include"/> limits it to the cells whose material it accepts (null: every filled cell).
    /// </summary>
    public IReadOnlyList<int[]> ConnectedComponents(Func<byte, bool>? include = null)
    {
        var (nx, ny, nz) = Dimensions;
        var seen = new bool[_cells.Length];
        var result = new List<int[]>();
        var stack = new Stack<int>();
        var members = new List<int>();
        for (var start = 0; start < _cells.Length; start++)
        {
            if (seen[start] || _cells[start] == 0 || (include is not null && !include(_cells[start])))
            {
                continue;
            }

            members.Clear();
            seen[start] = true;
            stack.Push(start);
            while (stack.Count > 0)
            {
                var i = stack.Pop();
                members.Add(i);
                var x = i % nx;
                var y = i / nx % ny;
                var z = i / (nx * ny);
                void Visit(int j)
                {
                    if (!seen[j] && _cells[j] != 0 && (include is null || include(_cells[j])))
                    {
                        seen[j] = true;
                        stack.Push(j);
                    }
                }

                if (x > 0) { Visit(i - 1); }
                if (x < nx - 1) { Visit(i + 1); }
                if (y > 0) { Visit(i - nx); }
                if (y < ny - 1) { Visit(i + nx); }
                if (z > 0) { Visit(i - (nx * ny)); }
                if (z < nz - 1) { Visit(i + (nx * ny)); }
            }

            result.Add([.. members]);
        }

        return result;
    }

    /// <summary>
    /// Moves the cells <paramref name="cells"/> (indices of filled cells of this grid) into a new grid that is just their bounding
    /// box, returned with the offset of its centre from this grid's centre. The cells left behind are unchanged; this grid keeps its
    /// size. Null if there are none. The cells keep their health, surface flag and stain (as <see cref="Split"/>).
    /// </summary>
    public (VoxelGrid Piece, Vector3 CenterOffset)? Extract(IReadOnlyList<int> cells)
    {
        if (cells.Count == 0)
        {
            return null;
        }

        var (lx, ly, lz) = (int.MaxValue, int.MaxValue, int.MaxValue);
        var (hx, hy, hz) = (-1, -1, -1);
        foreach (var i in cells)
        {
            var (x, y, z) = Coordinates(i);
            (lx, ly, lz) = (Math.Min(lx, x), Math.Min(ly, y), Math.Min(lz, z));
            (hx, hy, hz) = (Math.Max(hx, x), Math.Max(hy, y), Math.Max(hz, z));
        }

        var dims = (hx - lx + 1, hy - ly + 1, hz - lz + 1);
        var half = 0.5f * new Vector3(dims.Item1, dims.Item2, dims.Item3) * CellSize;
        var piece = new VoxelGrid(Palette, half, dims);
        foreach (var i in cells)
        {
            var (x, y, z) = Coordinates(i);
            var j = piece.Index(x - lx, y - ly, z - lz);
            var m = _cells[i];
            piece._cells[j] = m;
            piece._health[j] = _health[i];
            piece._surface[j] = _surface[i];
            piece._stain[j] = _stain[i];
            piece._sealed[j] = _sealed[i];
            piece._remaining[m]++;
            piece._initial[m]++;
            Clear(i);
        }

        Version++;
        GeometryVersion++;
        var center = (-HalfExtents) + ((new Vector3(lx + hx + 1, ly + hy + 1, lz + hz + 1)) * 0.5f * CellSize);
        return (piece, center);
    }

    /// <summary>The box (grid-local) around every filled cell, or null if the grid is empty. Cached until the cells change
    /// (<see cref="GeometryVersion"/>): the contact sweep asks for it on every pair it tests, and the mass fit on every cut.</summary>
    public (Vector3 Center, Vector3 HalfExtents)? OccupiedBounds()
    {
        // One immutable box per version, swapped in whole (a grid read from two threads never sees a box from another version).
        if (_occupied is { } cached && cached.Version == GeometryVersion)
        {
            return cached.Bounds;
        }

        var bounds = ComputeOccupiedBounds();
        _occupied = new OccupiedCache(GeometryVersion, bounds);
        return bounds;
    }

    private sealed record OccupiedCache(int Version, (Vector3 Center, Vector3 HalfExtents)? Bounds);

    private OccupiedCache? _occupied;

    private (Vector3 Center, Vector3 HalfExtents)? ComputeOccupiedBounds()
    {
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        // Cell order without dividing each index back into coordinates (min and max do not depend on the order anyway).
        var i = 0;
        for (var z = 0; z < Dimensions.Z; z++)
        {
            for (var y = 0; y < Dimensions.Y; y++)
            {
                for (var x = 0; x < Dimensions.X; x++, i++)
                {
                    if (_cells[i] == 0)
                    {
                        continue;
                    }

                    var c = CellCenter(x, y, z);
                    min = Vector3.Min(min, c - (CellSize * 0.5f));
                    max = Vector3.Max(max, c + (CellSize * 0.5f));
                }
            }
        }

        return min.X > max.X ? null : ((min + max) * 0.5f, (max - min) * 0.5f);
    }

    /// <summary>Filled cells in total.</summary>
    public int FilledCount => _remaining.Sum();

    public (int X, int Y, int Z) Coordinates(int index)
    {
        var x = index % Dimensions.X;
        var rest = index / Dimensions.X;
        return (x, rest % Dimensions.Y, rest / Dimensions.Y);
    }

    /// <summary>The material in the cell at <paramref name="index"/> (0 = empty).</summary>
    public byte AtIndex(int index) => _cells[index];

    /// <summary>
    /// 2026-11-12 (Mini Ring Boxing's healing between rounds): puts a carved-away cell back, with full health and no stain,
    /// as <paramref name="material"/> (the material it had before it was carved). Counts follow; the starting counts do not
    /// change, so <see cref="Fraction(byte)"/> climbs back towards 1. Returns false (and changes nothing) if the cell is
    /// already filled or the material is not a filled material of the palette.
    /// </summary>
    public bool Restore(int index, byte material, bool originalSurface)
    {
        if (_cells[index] != 0 || material == 0 || material >= Palette.Count)
        {
            return false;
        }

        _cells[index] = material;
        _health[index] = Palette[material].Toughness;
        _surface[index] = originalSurface;
        _stain[index] = 0f;
        _sealed[index] = false;
        _remaining[material]++;
        GrowthVersion++;
        LogChange(index);
        Version++;
        GeometryVersion++;
        return true;
    }

    /// <summary>
    /// 2026-11-12 (Mini Ring Boxing's healing between rounds, with dents and wear): sets the cell at <paramref name="index"/> back
    /// to <paramref name="material"/> whole — full health, no stain — whatever is there now (empty, worn, stained, or another
    /// material pushed in over it by a dent). Counts follow. Returns false (and changes nothing) if it already is exactly that.
    /// </summary>
    public bool Reset(int index, byte material, bool originalSurface)
    {
        if (material >= Palette.Count)
        {
            return false;
        }

        var toughness = material == 0 ? 0f : Palette[material].Toughness;
        if (_cells[index] == material && _surface[index] == originalSurface && _stain[index] == 0f && _health[index] >= toughness)
        {
            return false;
        }

        if (_cells[index] != 0)
        {
            _remaining[_cells[index]]--;
        }
        else if (material != 0)
        {
            GrowthVersion++;
        }

        LogChange(index);
        _cells[index] = material;
        _health[index] = toughness;
        _surface[index] = material != 0 && originalSurface;
        _stain[index] = 0f;
        _sealed[index] = false;
        if (material != 0)
        {
            _remaining[material]++;
        }

        Version++;
        GeometryVersion++;
        return true;
    }

    /// <summary>
    /// 2026-11-12 (a face pressed again and again, <c>VoxelContact</c>): wears <paramref name="fraction"/> of the cell's
    /// <see cref="VoxelMaterial.Toughness"/> away. The cell is stained as far as it is worn (a battered skin reddens), and once
    /// it is worn through it breaks away (<see cref="Break"/>, added to <paramref name="removed"/>). Returns true if it broke.
    /// </summary>
    public bool Wear(int index, float fraction, ICollection<RemovedVoxel> removed)
    {
        ArgumentNullException.ThrowIfNull(removed);
        if (_cells[index] == 0 || fraction <= 0f)
        {
            return false;
        }

        var toughness = MathF.Max(1e-6f, Palette[_cells[index]].Toughness);
        _health[index] -= fraction * toughness;
        if (_health[index] <= 1e-4f)
        {
            return Break(index, removed);
        }

        _stain[index] = MathF.Max(_stain[index], 1f - (_health[index] / toughness));
        Version++;
        return false;
    }

    /// <summary>
    /// 2026-12-25 (tissue pressed deep inside by a blow that did not open it): takes <paramref name="fraction"/> of the cell's
    /// <see cref="VoxelMaterial.Toughness"/> away and leaves the cell where it is, down to nothing left (crushed tissue still fills the body and
    /// still weighs; it no longer works). Neither the shape nor the counts change. Returns the share of its toughness still left (0..1).
    /// </summary>
    public float Bruise(int index, float fraction)
    {
        if (_cells[index] == 0)
        {
            return 0f;
        }

        var toughness = MathF.Max(1e-6f, Palette[_cells[index]].Toughness);
        if (fraction > 0f)
        {
            _health[index] = MathF.Max(0f, _health[index] - (fraction * toughness));
            Version++;
        }

        return MathF.Min(1f, _health[index] / toughness);
    }

    /// <summary>
    /// 2026-11-12 (pressure passed on beneath a face that held, <c>VoxelContact</c>): moves the filled cell at
    /// <paramref name="from"/> into the empty cell <paramref name="to"/> whole (material, health, original-surface flag and stain
    /// go with it) and leaves <paramref name="from"/> empty — a skin cell pushed in over the flesh crushed under it, so the
    /// surface dents instead of floating over a hole. Counts do not change. False (nothing moves) unless <paramref name="from"/>
    /// is filled and <paramref name="to"/> empty.
    /// </summary>
    public bool Shift(int from, int to)
    {
        if (from == to || _cells[from] == 0 || _cells[to] != 0)
        {
            return false;
        }

        GrowthVersion++;
        LogChange(to);
        LogChange(from);
        _cells[to] = _cells[from];
        _health[to] = _health[from];
        _surface[to] = _surface[from];
        _stain[to] = _stain[from];
        _sealed[to] = _sealed[from];
        _cells[from] = 0;
        _health[from] = 0f;
        _surface[from] = false;
        _stain[from] = 0f;
        _sealed[from] = false;
        Version++;
        GeometryVersion++;
        return true;
    }

    /// <summary>
    /// 2026-11-29 (docs/plans/GPU_VOXEL_PLAN.md §7 段 A-4): the arrays a contact kernel writes directly (material, health and stain per cell),
    /// as <see cref="Wear"/>, <see cref="Break"/> and <see cref="Shift"/> would. The kernel reports each edit in order, and the caller then
    /// replays the rest of the grid's bookkeeping (<see cref="ReplayKernelWear"/>, <see cref="ReplayKernelBreak"/>, <see cref="ReplayKernelShift"/>),
    /// so the grid ends as if the methods themselves had run.
    /// </summary>
    public (byte[] Cells, float[] Health, float[] Stain) KernelArrays() => (_cells, _health, _stain);

    /// <summary>The bookkeeping of a <see cref="Wear"/> that a kernel ran and that left the cell standing.</summary>
    public void ReplayKernelWear() => Version++;

    /// <summary>
    /// The bookkeeping of a <see cref="Break"/> that a kernel ran on cell <paramref name="index"/> (which held <paramref name="material"/>; the kernel
    /// has already emptied it and stained its neighbours): the removed cell into <paramref name="removed"/>, the change log, the counts, the
    /// surface flag and the versions.
    /// </summary>
    public void ReplayKernelBreak(int index, byte material, ICollection<RemovedVoxel> removed)
    {
        ArgumentNullException.ThrowIfNull(removed);
        var (x, y, z) = Coordinates(index);
        removed.Add(new RemovedVoxel(CellCenter(x, y, z), material, _surface[index]));
        LogChange(index);
        _remaining[material]--;
        _surface[index] = false;
        Version++;
        GeometryVersion++;
    }

    /// <summary>The bookkeeping of a <see cref="Shift"/> that a kernel ran (it has already moved the material, health and stain): the
    /// surface flag, the change log and the versions.</summary>
    public void ReplayKernelShift(int from, int to)
    {
        GrowthVersion++;
        LogChange(to);
        LogChange(from);
        _surface[to] = _surface[from];
        _surface[from] = false;
        Version++;
        GeometryVersion++;
    }

    private void Clear(int i)
    {
        LogChange(i);
        _remaining[_cells[i]]--;
        _cells[i] = 0;
        _health[i] = 0f;
        _surface[i] = false;
        _stain[i] = 0f;
        _sealed[i] = false;
    }

    private void ForEachCellNear(Vector3 a, Vector3 b, float radius, Action<int, Vector3> visit)
    {
        var lo = Vector3.Min(a, b) - new Vector3(radius);
        var hi = Vector3.Max(a, b) + new Vector3(radius);
        var (x0, y0, z0) = CellOf(lo);
        var (x1, y1, z1) = CellOf(hi);
        for (var z = z0; z <= z1; z++)
        {
            for (var y = y0; y <= y1; y++)
            {
                for (var x = x0; x <= x1; x++)
                {
                    var i = Index(x, y, z);
                    if (_cells[i] != 0)
                    {
                        visit(i, CellCenter(x, y, z));
                    }
                }
            }
        }
    }

    private (int X, int Y, int Z) CellOf(Vector3 local)
    {
        var f = (local + HalfExtents) / CellSize;
        return (Math.Clamp((int)MathF.Floor(f.X), 0, Dimensions.X - 1),
            Math.Clamp((int)MathF.Floor(f.Y), 0, Dimensions.Y - 1),
            Math.Clamp((int)MathF.Floor(f.Z), 0, Dimensions.Z - 1));
    }

    private int Slices(int axis) => axis switch
    {
        0 => Dimensions.X,
        1 => Dimensions.Y,
        2 => Dimensions.Z,
        _ => throw new ArgumentOutOfRangeException(nameof(axis), axis, "Axis is 0, 1 or 2."),
    };

    private static float Component(Vector3 v, int axis) => axis == 0 ? v.X : axis == 1 ? v.Y : v.Z;

    /// <summary>How many cells a box of <paramref name="halfExtents"/> gets for a target cell size (what the
    /// cell-size constructor uses).</summary>
    public static (int X, int Y, int Z) CellsFor(Vector3 halfExtents, float cellSize)
    {
        if (!(cellSize > 0f) || !float.IsFinite(cellSize))
        {
            throw new ArgumentOutOfRangeException(nameof(cellSize), cellSize, "Cell size must be positive.");
        }

        static int N(float half, float size) => Math.Max(1, (int)MathF.Round(2f * half / size));
        return (N(halfExtents.X, cellSize), N(halfExtents.Y, cellSize), N(halfExtents.Z, cellSize));
    }
}
