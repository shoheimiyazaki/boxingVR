using System.Numerics;
using System.Runtime.CompilerServices;
using Aigis.Foundation.Voxels;

namespace Aigis.Physics.Voxels;

/// <summary>Where a voxel body snaps: across slice <paramref name="Slice"/> of <paramref name="Axis"/>, the
/// <paramref name="TakeHigh"/> side breaking off (the smaller piece). <paramref name="Ratio"/> is the bending stress
/// there over the tensile strength (above 1).</summary>
public readonly record struct VoxelBreak(int Axis, int Slice, bool TakeHigh, float Ratio);

/// <summary>
/// 手の支え（2026-12-19、体の版 154）: 握られた物を、握りの点につながった質量 <paramref name="Mass"/> [kg]（腕と体の有効質量: 関節でつながった体が、その点に横から撃力を受けたときに
/// 持つ質量）として梁に足す。握りは玉継手なので、点の質量（点まわりの回りの慣性なし）= 力は伝えるがモーメントは伝えない支え。
/// 打撃の力と曲げの断面の応力は、物が自由に飛んでいる前提のとき（質量なし）より、手の質量が動きを止める分だけ握りの断面に集まる。
/// </summary>
/// <param name="LocalPoint">握りの点（格子の座標）。</param>
/// <param name="Mass">握りに加わる質量 [kg]（物そのものを除く）。</param>
public readonly record struct BeamHold(Vector3 LocalPoint, float Mass);

/// <summary>
/// A voxel body as a beam: how a blow bends it, and where it snaps. The body is free (nothing holds it but the blow), so
/// the blow both pushes and turns it; every cell's inertia resists that, and the cross-section between the blow and the
/// rest of the body carries the difference as a bending moment. The section's stiffness against bending (its second
/// moment of area) comes straight from the cells in it, so a thin or notched place is where the stress concentrates.
/// Only one axis is checked (a weapon's length, a limb's bone).
/// <para>
/// 2026-11-29（体の版 111、1 次元の梁）: ボクセルの構成から、長さの方向の断面の列（<see cref="BeamModel"/>: 断面ごとの質量・1 次と 2 次のモーメント、
/// 支える断面の中立軸・曲げ剛性 ΣE·(r−o)(r−o)ᵀ、外側の点だけの凸包、引っぱりの紐、剛性の和）を作り、セルが削れた・消えた断面だけを
/// 格子の変化の記録（<see cref="VoxelGrid.ChangedSince"/>）から作り直す。折れるかどうかは前と同じ式（曲げモーメント × 中立軸からの距離 × E / ΣEI と
/// 引張強さの比）で、断面ごとの和を先に持つので、1 回の打撃は断面の数と凸包の点の数だけの計算になる（前は全部のセルを毎回、形が変わるたびに全部を作り直した）。
/// </para>
/// </summary>
public static class VoxelBending
{
    /// <summary>
    /// The cross-section along the longest axis of <paramref name="grid"/> where a force <paramref name="force"/> [N]
    /// pressed at <paramref name="point"/> (both grid-local) bends it past its materials' tensile strength — the worst one
    /// — or null if it holds everywhere (or a material there never snaps).
    /// </summary>
    /// <param name="grid">The body's cells.</param>
    /// <param name="point">Where the blow presses (grid-local).</param>
    /// <param name="force">The blow's force (grid-local) [N].</param>
    /// <param name="beamAxis">The axis the body runs along as a beam (null: its longest axis).</param>
    /// <param name="loadBearingOnly">
    /// Whether only the cells with a tensile strength carry the section (a limb: the bone carries the bending, the flesh
    /// around it only adds its mass and inertia). Without it, every material must have one (a weapon) or nothing snaps.
    /// </param>
    /// <param name="candidates">
    /// The slices (inclusive) where the body may snap (null: any). The rest of the body still carries the load and gives the inertia;
    /// it only never breaks there (a head: the skull is not where it snaps, the neck is).
    /// </param>
    /// <param name="tieActivation">
    /// How hard the soft cells that pull as ties (muscle: <see cref="VoxelMechanics.ActiveTie"/>) pull, 0..1 (only with
    /// <paramref name="loadBearingOnly"/>). The ties on the stretched side of a section take the bending first, each up to its tie stress
    /// (passive + activation × active) × area × its distance from the section's centre; the load-bearing cells take only what is left
    /// (a jointed column such as a spine gives before its bone is strained, so the flesh around it is what holds it first). A tie
    /// yields, it never snaps the beam.
    /// </param>
    /// <param name="tensileScale">Positive multiplier on the section's tensile limit.</param>
    /// <param name="hold">A hand holding the body (null: the body flies free), see <see cref="BeamHold"/>.</param>
    public static VoxelBreak? FindBreak(VoxelGrid grid, Vector3 point, Vector3 force, int? beamAxis = null, bool loadBearingOnly = false, (int Low, int High)? candidates = null, float tieActivation = 0f, float tensileScale = 1f, BeamHold? hold = null)
        => Worst(grid, point, force, beamAxis, loadBearingOnly, candidates, tieActivation, tensileScale, minRatio: 1f, hold);

    /// <summary>
    /// The most strained cross-section, as <see cref="FindBreak"/> finds it but whether or not it snaps (<see cref="VoxelBreak.Ratio"/> may be
    /// below 1: how close the blow came to breaking it). Null when nothing carries a section. For diagnostics: the same sums as <see cref="FindBreak"/>,
    /// which returns this result exactly when its ratio is above 1.
    /// </summary>
    public static VoxelBreak? WorstBend(VoxelGrid grid, Vector3 point, Vector3 force, int? beamAxis = null, bool loadBearingOnly = false, (int Low, int High)? candidates = null, float tieActivation = 0f, float tensileScale = 1f, BeamHold? hold = null)
        => Worst(grid, point, force, beamAxis, loadBearingOnly, candidates, tieActivation, tensileScale, minRatio: 0f, hold);

    // Jitted fully optimised from the start (no tiering, so no on-stack replacement): with OSR the old per-cell version of this method
    // crashed with an AccessViolationException in long matches (.NET 10.0.4xx), and with the dynamic PGO under parallel matches
    // (2026-11-24). Kept for the beam version: the arithmetic is the same either way.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static VoxelBreak? Worst(VoxelGrid grid, Vector3 point, Vector3 force, int? beamAxis, bool loadBearingOnly, (int Low, int High)? candidates, float tieActivation, float tensileScale, float minRatio, BeamHold? hold = null)
    {
        ArgumentNullException.ThrowIfNull(grid);
        if (!float.IsFinite(tensileScale) || tensileScale <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(tensileScale));
        }

        var axis = AxisOf(grid, beamAxis);
        var slices = SlicesAlong(grid, axis);
        if (slices < 3 || !(force.LengthSquared() > 0f))
        {
            return null;
        }

        var model = BeamModel.For(grid, axis, loadBearingOnly);
        lock (model)
        {
            model.Sync();
            return model.Worst(point, force, candidates, tieActivation, tensileScale, minRatio, hold, out _);
        }
    }

    /// <summary>
    /// 打撃の点を <paramref name="direction"/>（単位の向き）へ押したときの、曲げのたわみやすさ [m/N]: 折れの判定（<see cref="FindBreak"/>）が使うのと同じ断面ごとの
    /// 曲げモーメント M（単位の力あたり）と曲げの剛性 ΣEI から、Σ M² / ΣEI · Δx。力 F のとき梁に貯まる弾性エネルギーは ½ F² × これ。
    /// 細い断面・モーメントの大きい所がほとんどのたわみを受け持つ（直列のばね）。<paramref name="worst"/> は単位の力での最も厳しい断面（比は力に比例する）。
    /// 何も曲げを受けない・折れない材料があるときは null。
    /// </summary>
    public static float? Compliance(VoxelGrid grid, Vector3 point, Vector3 direction, out VoxelBreak? worst, BeamHold? hold = null)
    {
        ArgumentNullException.ThrowIfNull(grid);
        worst = null;
        var axis = AxisOf(grid, null);
        if (SlicesAlong(grid, axis) < 3 || !(direction.LengthSquared() > 0f))
        {
            return null;
        }

        var model = BeamModel.For(grid, axis, false);
        lock (model)
        {
            model.Sync();
            worst = model.Worst(point, direction, null, 0f, 1f, 0f, hold, out var compliance);
            return compliance > 0.0 ? (float)compliance : null;
        }
    }

    /// <summary>
    /// How stiff the body is against a push along <paramref name="direction"/> (grid-local) in the middle of its longest
    /// axis, as a beam [N/m]: <c>48 E I / L³</c>, with E the mean Young's modulus of its cells, I the mean second moment of
    /// area of its cross-sections about the bending axis, and L its filled length. Null if a material has no stiffness,
    /// or the push runs along the length (no bending). Only for bodies of about the same section all along (a limb's bone): a thick grip in the mean
    /// makes a thin blade many times too stiff, so weapons use <see cref="Compliance"/>.
    /// </summary>
    /// <param name="grid">The body's cells.</param>
    /// <param name="direction">The push (grid-local).</param>
    /// <param name="beamAxis">The axis the body runs along as a beam (null: its longest axis).</param>
    /// <param name="loadBearingOnly">Whether only the cells with a stiffness carry the bending (a limb's bone; see <see cref="FindBreak"/>).</param>
    public static float? BeamStiffness(VoxelGrid grid, Vector3 direction, int? beamAxis = null, bool loadBearingOnly = false)
    {
        ArgumentNullException.ThrowIfNull(grid);
        var axis = AxisOf(grid, beamAxis);
        var lengthAxis = Unit(axis);
        var across = direction - (lengthAxis * Vector3.Dot(direction, lengthAxis));
        if (across.LengthSquared() < 1e-8f)
        {
            return null;
        }

        var model = BeamModel.For(grid, axis, loadBearingOnly);
        lock (model)
        {
            model.Sync();
            return model.Stiffness(Vector3.Normalize(across));
        }
    }

    /// <summary>
    /// 2026-12-01（性能、結果を変えない）: <see cref="BeamStiffness"/> が最初の呼び出しで作る梁の表（その格子の最も長い軸、全部のセルが曲げを担う形）を先に作っておく。
    /// 表は格子の中身だけから決まるので、作る時刻が変わるだけで、後の答えは同じ（格子が変わったときの更新は <see cref="BeamModel.Sync"/> が同じように行う）。
    /// </summary>
    public static void Prime(VoxelGrid grid)
    {
        ArgumentNullException.ThrowIfNull(grid);
        var model = BeamModel.For(grid, AxisOf(grid, null), false);
        lock (model)
        {
            model.Sync();
        }
    }

    private static int AxisOf(VoxelGrid grid, int? beamAxis)
    {
        var (nx, ny, nz) = grid.Dimensions;
        return beamAxis ?? (nx >= ny && nx >= nz ? 0 : ny >= nz ? 1 : 2);
    }

    private static int SlicesAlong(VoxelGrid grid, int axis) => axis == 0 ? grid.Dimensions.X : axis == 1 ? grid.Dimensions.Y : grid.Dimensions.Z;

    private static Vector3 Unit(int axis) => axis == 0 ? Vector3.UnitX : axis == 1 ? Vector3.UnitY : Vector3.UnitZ;

    private static float Square(float v) => v * v;

    /// <summary>The Young's modulus a cell without one counts as when it carries a section (only the ratio between materials matters).</summary>
    private const float DefaultStiffness = 12.60e9f; // 段 2（相似の換算）: 材料のヤング率が ×1.26 になるので、比を保つために同じ倍率

    /// <summary>A symmetric 3×3 sum (Σ w r rᵀ), in doubles.</summary>
    private struct Sym
    {
        public double XX, YY, ZZ, XY, XZ, YZ;

        public void Add(Vector3 r, double w)
        {
            XX += w * r.X * r.X;
            YY += w * r.Y * r.Y;
            ZZ += w * r.Z * r.Z;
            XY += w * r.X * r.Y;
            XZ += w * r.X * r.Z;
            YZ += w * r.Y * r.Z;
        }

        public void Add(in Sym o)
        {
            XX += o.XX;
            YY += o.YY;
            ZZ += o.ZZ;
            XY += o.XY;
            XZ += o.XZ;
            YZ += o.YZ;
        }

        /// <summary>eᵀ S e.</summary>
        public readonly double Quadratic(Vector3 e) =>
            (XX * e.X * e.X) + (YY * e.Y * e.Y) + (ZZ * e.Z * e.Z) + (2.0 * ((XY * e.X * e.Y) + (XZ * e.X * e.Z) + (YZ * e.Y * e.Z)));

        /// <summary>The sum moved from the origin to <paramref name="c"/>: Σ w (r − c)(r − c)ᵀ, given Σ w r (<paramref name="first"/>) and Σ w (<paramref name="weight"/>).</summary>
        public readonly Sym About(Vec first, double weight, Vec c) => new()
        {
            XX = XX - (2.0 * first.X * c.X) + (weight * c.X * c.X),
            YY = YY - (2.0 * first.Y * c.Y) + (weight * c.Y * c.Y),
            ZZ = ZZ - (2.0 * first.Z * c.Z) + (weight * c.Z * c.Z),
            XY = XY - (first.X * c.Y) - (first.Y * c.X) + (weight * c.X * c.Y),
            XZ = XZ - (first.X * c.Z) - (first.Z * c.X) + (weight * c.X * c.Z),
            YZ = YZ - (first.Y * c.Z) - (first.Z * c.Y) + (weight * c.Y * c.Z),
        };

        /// <summary>(tr S · I − S) v: Σ w (ρ × (v × ρ)) for the points the sum is over.</summary>
        public readonly Vec TurnTimes(Vec v)
        {
            var trace = XX + YY + ZZ;
            return new Vec(
                (trace * v.X) - ((XX * v.X) + (XY * v.Y) + (XZ * v.Z)),
                (trace * v.Y) - ((XY * v.X) + (YY * v.Y) + (YZ * v.Z)),
                (trace * v.Z) - ((XZ * v.X) + (YZ * v.Y) + (ZZ * v.Z)));
        }
    }

    /// <summary>A 3-vector in doubles (the beam's sums).</summary>
    private readonly record struct Vec(double X, double Y, double Z)
    {
        public static Vec From(Vector3 v) => new(v.X, v.Y, v.Z);

        public Vector3 ToVector3() => new((float)X, (float)Y, (float)Z);

        public static Vec operator +(Vec a, Vec b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

        public static Vec operator -(Vec a, Vec b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        public static Vec operator *(Vec a, double s) => new(a.X * s, a.Y * s, a.Z * s);

        public static Vec Cross(Vec a, Vec b) => new((a.Y * b.Z) - (a.Z * b.Y), (a.Z * b.X) - (a.X * b.Z), (a.X * b.Y) - (a.Y * b.X));

        public static double Dot(Vec a, Vec b) => (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);
    }

    /// <summary>
    /// One cross-section of the beam (the cells of one slice along the axis), made from those cells alone, so a slice whose cells changed
    /// is made again by itself and gives the same numbers as when the whole beam is made.
    /// </summary>
    private sealed class Section
    {
        /// <summary>Cells in the slice that count (all filled cells: their mass, and whether there is material on a side).</summary>
        public int Count;

        /// <summary>Cells of a material that has no tensile strength (a weapon of such a material never snaps) / no stiffness.</summary>
        public int NoTensile;
        public int NoStiffness;

        /// <summary>Σ m, Σ m r, Σ m r rᵀ over the slice's cells.</summary>
        public double Mass;
        public Vec First;
        public Sym Second;

        /// <summary>Cells that carry the section (with a tensile strength): their count, the stiffness-weighted centre (the neutral axis passes there).</summary>
        public int Carrying;
        public Vector3 Origin;

        /// <summary>Σ E and Σ E (r − o)(r − o)ᵀ over the carrying cells: the section's bending stiffness about any axis across the length is eᵀ Q e (+ the cells' own depth).</summary>
        public double StiffnessSum;
        public Sym Bending;

        /// <summary>
        /// The carrying cells that can be the most strained for some bending direction: per value of E / tensile, the corners of the convex hull of
        /// their places across the section (relative to <see cref="Origin"/>), and that value. The stress at a cell is |y| × E / ΣEI with y its
        /// distance from the neutral axis, so for one value of E / tensile the largest is at a corner of the hull.
        /// </summary>
        public Vector3[] Extreme = [];
        public float[] ExtremeWeight = [];

        /// <summary>The soft cells that pull as ties: their place relative to <see cref="Origin"/>, passive and full active tie stress [Pa].</summary>
        public Vector3[] Tie = [];
        public float[] TiePassive = [];
        public float[] TieActive = [];

        /// <summary>For the stiffness: the cells with a Young's modulus (all, for a body every material of which has one): count, Σ E, Σ r, Σ r rᵀ.</summary>
        public int StiffCount;
        public double StiffModulus;
        public Vec StiffFirst;
        public Sym StiffSecond;
    }

    /// <summary>
    /// The beam of one grid along one axis (loadBearingOnly or not): its sections, and the sums over them. Brought up to date (<see cref="Sync"/>)
    /// from the grid's change log: only the sections whose cells changed are made again.
    /// </summary>
    private sealed class BeamModel
    {
        private static readonly ConditionalWeakTable<VoxelGrid, Dictionary<(int Axis, bool LoadBearingOnly), BeamModel>> Models = new();

        private readonly VoxelGrid _grid;
        private readonly int _axis;
        private readonly bool _loadBearingOnly;
        private readonly Section[] _sections;
        private long _changeCount = -1;
        private int _geometryVersion = -1;

        // The sums over the sections (made again after any section changes).
        private double _total;
        private Vec _sumFirst;
        private Sym _sumSecond;
        private Vec _com;
        private bool _invertible;
        private Matrix4x4 _inverseInertia;
        private int _totalCount;
        private int _totalCarrying;
        private int _noTensile;
        private int _noStiffness;
        private int[] _countBelow = [];

        private readonly HashSet<int> _dirty = [];
        private readonly List<int> _changed = [];

        private BeamModel(VoxelGrid grid, int axis, bool loadBearingOnly)
        {
            (_grid, _axis, _loadBearingOnly) = (grid, axis, loadBearingOnly);
            _sections = new Section[SlicesAlong(grid, axis)];
            for (var s = 0; s < _sections.Length; s++)
            {
                _sections[s] = new Section();
            }
        }

        public static BeamModel For(VoxelGrid grid, int axis, bool loadBearingOnly)
        {
            var models = Models.GetValue(grid, static _ => []);
            lock (models)
            {
                if (!models.TryGetValue((axis, loadBearingOnly), out var model))
                {
                    models[(axis, loadBearingOnly)] = model = new BeamModel(grid, axis, loadBearingOnly);
                }

                return model;
            }
        }

        /// <summary>Makes again the sections whose cells changed since the last time (all of them the first time or when the log cannot name the changes).</summary>
        public void Sync()
        {
            if (_geometryVersion == _grid.GeometryVersion && _changeCount == _grid.ChangeCount)
            {
                return;
            }

            var cacheStart = StepProfile.Begin();
            _changed.Clear();
            _dirty.Clear();
            var all = _changeCount < 0 || !_grid.ChangedSince(_changeCount, _changed);
            if (all)
            {
                for (var s = 0; s < _sections.Length; s++)
                {
                    BuildSection(s);
                }
            }
            else
            {
                foreach (var cell in _changed)
                {
                    var (x, y, z) = _grid.Coordinates(cell);
                    _dirty.Add(_axis == 0 ? x : _axis == 1 ? y : z);
                }

                foreach (var s in _dirty)
                {
                    BuildSection(s);
                }
            }

            _changeCount = _grid.ChangeCount;
            _geometryVersion = _grid.GeometryVersion;
            Combine();
            StepProfile.End(StepProfile.Slot.CacheBeam, cacheStart);
        }

        private void BuildSection(int s)
        {
            var grid = _grid;
            var (nx, ny, nz) = grid.Dimensions;
            var section = _sections[s];
            var volume = grid.CellVolume;
            var count = 0;
            var noTensile = 0;
            var noStiffness = 0;
            double mass = 0;
            var first = default(Vec);
            var second = default(Sym);
            var carrying = new List<(Vector3 At, float Stiffness, float Tensile)>();
            var ties = new List<(Vector3 At, float Passive, float Active)>();
            var stiffCount = 0;
            double stiffModulus = 0;
            var stiffFirst = default(Vec);
            var stiffSecond = default(Sym);
            var (n1, n2) = _axis == 0 ? (ny, nz) : _axis == 1 ? (nx, nz) : (nx, ny);
            StepProfile.Count(StepProfile.Counter.BeamRebuildCells, n1 * n2);
            for (var b = 0; b < n2; b++)
            {
                for (var a = 0; a < n1; a++)
                {
                    var (x, y, z) = _axis == 0 ? (s, a, b) : _axis == 1 ? (a, s, b) : (a, b, s);
                    var m = grid.MaterialAt(grid.Index(x, y, z));
                    if (m == 0)
                    {
                        continue;
                    }

                    var k = grid.Palette[m].MechanicsOrDefault;
                    var at = grid.CellCenter(x, y, z);
                    count++;
                    var cellMass = (double)(k.Density * volume);
                    mass += cellMass;
                    first += Vec.From(at) * cellMass;
                    second.Add(at, cellMass);
                    if (k.Stiffness is { } e)
                    {
                        stiffCount++;
                        stiffModulus += e;
                        stiffFirst += Vec.From(at);
                        stiffSecond.Add(at, 1.0);
                    }
                    else
                    {
                        noStiffness++;
                    }

                    if (k.Tensile is { } tensile)
                    {
                        carrying.Add((at, k.Stiffness ?? DefaultStiffness, tensile));
                    }
                    else
                    {
                        noTensile++;
                        if (_loadBearingOnly && ((k.PassiveTie ?? 0f) > 0f || (k.ActiveTie ?? 0f) > 0f))
                        {
                            ties.Add((at, MathF.Max(0f, k.PassiveTie ?? 0f), MathF.Max(0f, k.ActiveTie ?? 0f)));
                        }
                    }
                }
            }

            (section.Count, section.NoTensile, section.NoStiffness) = (count, noTensile, noStiffness);
            (section.Mass, section.First, section.Second) = (mass, first, second);
            (section.StiffCount, section.StiffModulus, section.StiffFirst, section.StiffSecond) = (stiffCount, stiffModulus, stiffFirst, stiffSecond);
            section.Carrying = carrying.Count;
            // The neutral axis passes through the stiffness-weighted centre of the carrying cells (one material: their centroid).
            var weighted = default(Vec);
            double weight = 0;
            foreach (var (at, e, _) in carrying)
            {
                weighted += Vec.From(at) * e;
                weight += e;
            }

            var origin = weight > 0 ? (weighted * (1.0 / weight)).ToVector3() : Vector3.Zero;
            section.Origin = origin;
            section.StiffnessSum = weight;
            var bending = default(Sym);
            foreach (var (at, e, _) in carrying)
            {
                bending.Add(at - origin, e);
            }

            section.Bending = bending;
            (section.Extreme, section.ExtremeWeight) = Extremes(carrying, origin);
            section.Tie = [.. ties.Select(t => t.At - origin)];
            section.TiePassive = [.. ties.Select(t => t.Passive)];
            section.TieActive = [.. ties.Select(t => t.Active)];
        }

        /// <summary>Per value of E / tensile, the corners of the convex hull of the cells' places across the section (relative to <paramref name="origin"/>).</summary>
        private (Vector3[] Points, float[] Weights) Extremes(List<(Vector3 At, float Stiffness, float Tensile)> carrying, Vector3 origin)
        {
            var points = new List<Vector3>();
            var weights = new List<float>();
            foreach (var group in carrying.GroupBy(c => c.Stiffness / c.Tensile).OrderBy(g => g.Key))
            {
                // The two coordinates across the length.
                var across = group.Select(c => c.At - origin).Distinct().ToList();
                foreach (var p in Hull(across))
                {
                    points.Add(p);
                    weights.Add(group.Key);
                }
            }

            return ([.. points], [.. weights]);
        }

        private (float U, float V) Across(Vector3 p) => _axis == 0 ? (p.Y, p.Z) : _axis == 1 ? (p.X, p.Z) : (p.X, p.Y);

        /// <summary>The corners of the convex hull of the points (all of them when there are 3 or fewer), by the monotone chain.</summary>
        private List<Vector3> Hull(List<Vector3> points)
        {
            if (points.Count <= 3)
            {
                return points;
            }

            var sorted = points.OrderBy(p => Across(p).U).ThenBy(p => Across(p).V).ToList();
            double Turn(Vector3 o, Vector3 a, Vector3 b)
            {
                var (ou, ov) = Across(o);
                var (au, av) = Across(a);
                var (bu, bv) = Across(b);
                return ((double)(au - ou) * (bv - ov)) - ((double)(av - ov) * (bu - ou));
            }

            var hull = new List<Vector3>();
            foreach (var pass in new[] { sorted, Enumerable.Reverse(sorted).ToList() })
            {
                var start = hull.Count;
                foreach (var p in pass)
                {
                    while (hull.Count >= start + 2 && Turn(hull[^2], hull[^1], p) <= 0)
                    {
                        hull.RemoveAt(hull.Count - 1);
                    }

                    hull.Add(p);
                }

                hull.RemoveAt(hull.Count - 1);
            }

            return hull;
        }

        /// <summary>The sums over the sections: mass, centre, inertia (each cell a small box), counts.</summary>
        private void Combine()
        {
            double total = 0;
            var first = default(Vec);
            var second = default(Sym);
            var (count, carryingCells, noTensile, noStiffness) = (0, 0, 0, 0);
            if (_countBelow.Length != _sections.Length + 1)
            {
                _countBelow = new int[_sections.Length + 1];
            }

            for (var s = 0; s < _sections.Length; s++)
            {
                var section = _sections[s];
                _countBelow[s] = count;
                total += section.Mass;
                first += section.First;
                second.Add(section.Second);
                count += section.Count;
                carryingCells += section.Carrying;
                noTensile += section.NoTensile;
                noStiffness += section.NoStiffness;
            }

            _countBelow[_sections.Length] = count;
            (_total, _totalCount, _totalCarrying, _noTensile, _noStiffness) = (total, count, carryingCells, noTensile, noStiffness);
            (_sumFirst, _sumSecond) = (first, second);
            _invertible = false;
            if (count == 0 || total <= 0)
            {
                return;
            }

            _com = first * (1.0 / total);
            _invertible = Matrix4x4.Invert(InertiaOf(second.About(first, total, _com), total), out _inverseInertia);
        }

        /// <summary>The inertia matrix from the sum about the centre of mass (each cell a small box of the body's whole mass <paramref name="ownMass"/>).</summary>
        private Matrix4x4 InertiaOf(Sym p, double ownMass)
        {
            var cell = _grid.CellSize;
            var own = new Vec((cell.Y * cell.Y) + (cell.Z * cell.Z), (cell.X * cell.X) + (cell.Z * cell.Z), (cell.X * cell.X) + (cell.Y * cell.Y)) * (ownMass / 12.0);
            var trace = p.XX + p.YY + p.ZZ;
            return new Matrix4x4(
                (float)(trace - p.XX + own.X), (float)-p.XY, (float)-p.XZ, 0f,
                (float)-p.XY, (float)(trace - p.YY + own.Y), (float)-p.YZ, 0f,
                (float)-p.XZ, (float)-p.YZ, (float)(trace - p.ZZ + own.Z), 0f,
                0f, 0f, 0f, 1f);
        }

        public VoxelBreak? Worst(Vector3 point, Vector3 force, (int Low, int High)? candidates, float tieActivation, float tensileScale, float minRatio, BeamHold? hold, out double compliance)
        {
            compliance = 0.0;
            if (!_invertible || _totalCarrying == 0 || (!_loadBearingOnly && _noTensile > 0))
            {
                return null; // nothing carries a section, or (a weapon) a material that never snaps
            }

            var grid = _grid;
            var slices = _sections.Length;
            var lengthAxis = Unit(_axis);
            var cell = grid.CellSize;
            var cellAlong = _axis == 0 ? cell.X : _axis == 1 ? cell.Y : cell.Z;
            // A hand holding the body (BeamHold): a point mass joined at the grip. It moves the centre of mass and adds to the mass and the inertia,
            // and its load is carried by the slice it sits in (a pin: no moment of its own about the point).
            var (total, com, inverseInertia) = (_total, _com, _inverseInertia);
            var (holdMass, holdFirst, holdSecond, holdSlice) = (0.0, default(Vec), default(Sym), -1);
            if (hold is { Mass: > 0f } grip && float.IsFinite(grip.Mass))
            {
                holdMass = grip.Mass;
                holdFirst = Vec.From(grip.LocalPoint) * holdMass;
                holdSecond.Add(grip.LocalPoint, holdMass);
                holdSlice = Math.Clamp((int)MathF.Floor((Vector3.Dot(grip.LocalPoint, lengthAxis) + Vector3.Dot(grid.HalfExtents, lengthAxis)) / cellAlong), 0, slices - 1);
                total += holdMass;
                var firstAll = _sumFirst + holdFirst;
                var secondAll = _sumSecond;
                secondAll.Add(holdSecond);
                com = firstAll * (1.0 / total);
                if (!Matrix4x4.Invert(InertiaOf(secondAll.About(firstAll, total, com), _total), out inverseInertia))
                {
                    return null;
                }
            }

            var comF = com.ToVector3();
            // The blow's push and turn on the free body.
            var accel = Vec.From(force) * (1.0 / total);
            var spin = Vec.From(Vector3.Transform(Vector3.Cross(point - comF, force), inverseInertia));
            var sectionCellArea = grid.CellVolume / cellAlong;
            var pointSlice = (int)MathF.Floor((Vector3.Dot(point, lengthAxis) + Vector3.Dot(grid.HalfExtents, lengthAxis)) / cellAlong);
            var activation = Math.Clamp(tieActivation, 0f, 1f);

            // Each section's share of the inertial load (force, and moment about the centre of mass), from its sums:
            // Σ m (a + ω × ρ) = M a + ω × Σ m ρ;  Σ m ρ × (a + ω × ρ) = (Σ m ρ) × a + (tr P − P) ω, ρ = r − com, P = Σ m ρ ρᵀ.
            Span<(Vec Force, Vec Moment)> loads = slices <= 512 ? stackalloc (Vec, Vec)[slices] : new (Vec, Vec)[slices];
            for (var s = 0; s < slices; s++)
            {
                var section = _sections[s];
                if (section.Count == 0 && s != holdSlice)
                {
                    loads[s] = default;
                    continue;
                }

                var (sectionMass, sectionFirst, sectionSecond) = (section.Mass, section.First, section.Second);
                if (s == holdSlice)
                {
                    sectionMass += holdMass;
                    sectionFirst += holdFirst;
                    sectionSecond.Add(holdSecond);
                }

                var rho = sectionFirst - (com * sectionMass);
                var p = sectionSecond.About(sectionFirst, sectionMass, com);
                loads[s] = ((accel * sectionMass) + Vec.Cross(spin, rho), Vec.Cross(rho, accel) + p.TurnTimes(spin));
            }

            Span<(Vec Force, Vec Moment)> above = slices <= 512 ? stackalloc (Vec, Vec)[slices] : new (Vec, Vec)[slices];
            above[slices - 1] = default;
            for (var s = slices - 2; s >= 0; s--)
            {
                above[s] = (above[s + 1].Force + loads[s + 1].Force, above[s + 1].Moment + loads[s + 1].Moment);
            }

            var below = loads[0];
            VoxelBreak? worst = null;
            compliance = 0.0;
            for (var s = 1; s < slices - 1; s++)
            {
                var far = pointSlice > s ? above[s] : below;
                below = (below.Force + loads[s].Force, below.Moment + loads[s].Moment);
                var lowerCount = _countBelow[s];
                var higherCount = _totalCount - _countBelow[s + 1];
                if (lowerCount == 0 || higherCount == 0 || (candidates is { } range && (s < range.Low || s > range.High)))
                {
                    continue;
                }

                var section = _sections[s];
                if (section.Carrying == 0)
                {
                    continue; // nothing carries this section (a limb whose bone is already broken here: the caller's joint holds it)
                }

                var high = pointSlice > s;
                var origin = Vec.From(section.Origin);
                // What the section carries: the blow's moment, less what the far piece's own inertia takes.
                var carried = (Vec.Cross(Vec.From(point) - origin, Vec.From(force)) - (far.Moment - Vec.Cross(origin - com, far.Force))).ToVector3();
                var bending = carried - (lengthAxis * Vector3.Dot(carried, lengthAxis));
                var magnitude = bending.Length();
                if (magnitude <= 1e-9f)
                {
                    continue;
                }

                // Stress varies across the section along e (square to the length and to the bending axis).
                var e = Vector3.Normalize(Vector3.Cross(lengthAxis, bending / magnitude));
                var depth = MathF.Sqrt(Square(e.X * cell.X) + Square(e.Y * cell.Y) + Square(e.Z * cell.Z));
                // 引っぱりの紐（筋肉・靭帯・皮膚）: 伸ばされる側（e の向きの側。打撃の点が切れ目より下なら裏返る）のセルが、自分の紐の応力 × 面積 × 中心からの
                // 距離まで曲げを先に受け持つ。骨のセルは残りだけを受ける（関節の連なった柱は骨が歪む前に曲がるので、まず周りの肉が支える）。
                if (section.Tie.Length > 0)
                {
                    var stretched = high ? 1f : -1f;
                    var held = 0f;
                    for (var c = 0; c < section.Tie.Length; c++)
                    {
                        var y = stretched * Vector3.Dot(section.Tie[c], e);
                        if (y > 0f)
                        {
                            held += (section.TiePassive[c] + (activation * section.TieActive[c])) * sectionCellArea * y;
                        }
                    }

                    magnitude -= held;
                    if (magnitude <= 1e-9f)
                    {
                        continue;
                    }
                }

                // 合成断面（換算断面法）: 曲げの剛性は各セルのヤング率 E × 断面二次モーメントの和 ΣEI = a (eᵀ Q e + ΣE d²/12)。曲げ応力は面からの距離 y に比例し、
                // セルごとに σ = M·y·E / ΣEI（ヤング率の高い鉄の芯ほど大きく受け持つ）。どのセルも自分の引張強さを超えたら折れる: 比 = 最大の σ / 引張。
                // 最大は E / 引張 の同じセルの凸包の角にある（Extreme）。
                var flexural = (float)(sectionCellArea * (section.Bending.Quadratic(e) + (section.StiffnessSum * depth * depth / 12.0)));
                compliance += (double)magnitude * magnitude / flexural * cellAlong;
                var ratio = 0f;
                for (var c = 0; c < section.Extreme.Length; c++)
                {
                    var y = MathF.Abs(Vector3.Dot(section.Extreme[c], e)) + (0.5f * depth);
                    ratio = MathF.Max(ratio, magnitude * y * section.ExtremeWeight[c] / flexural / tensileScale);
                }

                if (ratio > minRatio && (worst is null || ratio > worst.Value.Ratio))
                {
                    // The smaller piece breaks off.
                    worst = new VoxelBreak(_axis, s, higherCount <= lowerCount, ratio);
                }
            }

            return worst;
        }

        /// <summary>See <see cref="BeamStiffness"/>; <paramref name="e"/> is the unit push across the length.</summary>
        public float? Stiffness(Vector3 e)
        {
            if ((!_loadBearingOnly && _noStiffness > 0) || _totalCount == 0)
            {
                return null;
            }

            var cell = _grid.CellSize;
            var cellAlong = _axis == 0 ? cell.X : _axis == 1 ? cell.Y : cell.Z;
            var sectionCellArea = _grid.CellVolume / cellAlong;
            var depth = MathF.Sqrt(Square(e.X * cell.X) + Square(e.Y * cell.Y) + Square(e.Z * cell.Z));
            double momentSum = 0;
            double modulus = 0;
            var count = 0;
            var filled = 0;
            var ev = Vec.From(e);
            foreach (var section in _sections)
            {
                var n = section.StiffCount;
                if (n == 0)
                {
                    continue;
                }

                // Each section's second moment about its own centroid: a (Σy² − (Σy)²/n), plus each cell's own depth.
                var sumY = Vec.Dot(section.StiffFirst, ev);
                momentSum += sectionCellArea * ((section.StiffSecond.Quadratic(e) - (sumY * sumY / n)) + (n * depth * depth / 12.0));
                modulus += section.StiffModulus;
                count += n;
                filled++;
            }

            if (count == 0 || filled == 0)
            {
                return null;
            }

            var secondMoment = momentSum / filled;
            var length = filled * (double)cellAlong;
            return (float)(48.0 * (modulus / count) * secondMoment / (length * length * length));
        }
    }
}
