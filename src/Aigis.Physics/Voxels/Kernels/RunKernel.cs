using System.Runtime.CompilerServices;

namespace Aigis.Physics.Voxels.Kernels;

#pragma warning disable CA1051 // Kernel structs are plain fields: ILGPU passes them to the GPU by value, field for field.

/// <summary>
/// The part of one contact after the first touching sample (VoxelContact's Sweep.Run: the energy spent sample by sample, CutInto, the stop
/// and its push and separation (Push, Separate, PushOutDepth), and the pressure passed on beneath a face that held (CrushBeneath)), in kernel
/// form (docs/plans/GPU_VOXEL_PLAN.md §7 段 A-4). The overlaps and the patch of each sample are the group's work (<see cref="OverlapKernel"/>,
/// <see cref="PatchKernel"/>); the rest sums floats in order and edits cells one after another, so it is thread 0's (the others wait at the
/// barriers and read its decision from <see cref="RunViews{TI,TF,TB,TE}.State"/>).
/// <para>
/// What the kernel cannot do itself comes in as inputs: the probe's pose at every sample (<see cref="RunViews{TI,TF,TB,TE}.Pose"/>, made on the
/// CPU: sin and cos do not match on the GPU), the effective masses (the bodies' inertia), whether the two bodies can be moved at all. What it
/// cannot do itself goes out as outputs: the impulse and the shift the CPU applies to the bodies, and the cell edits in order
/// (<see cref="RunViews{TI,TF,TB,TE}.Events"/>), from which the CPU replays the grids' bookkeeping (removed cells, counts, change logs, versions).
/// Cells are edited in the grids' own arrays (material, health, stain) exactly as VoxelGrid.Wear, Break and Shift edit them.
/// </para>
/// </summary>
public static class RunKernel
{
    /// <summary>The kind of a cell edit in <see cref="RunViews{TI,TF,TB,TE}.Events"/> (4 ints per edit: kind, list, cell, material or target).</summary>
    public const int Wore = 0, Broke = 1, Shifted = 2;

    /// <summary>Which grid and list an edit belongs to: a probe cell cut, a field cell cut (marked broken this sweep), a field face worn by a
    /// held blow, a field cell crushed beneath it.</summary>
    public const int ProbeCut = 0, FieldCut = 1, FieldFace = 2, FieldCrushed = 3;

    /// <summary>The ints per edit in <see cref="RunViews{TI,TF,TB,TE}.Events"/>.</summary>
    public const int EventSize = 4;

    /// <summary>The floats per sample in <see cref="RunViews{TI,TF,TB,TE}.Pose"/> (rotation x y z w, translation x y z).</summary>
    public const int PoseSize = 7;

    /// <summary>A probe's cell is cut away whole once worn through (VoxelGrid.Break's default stain on the neighbours).</summary>
    public const float CutStain = 0.25f;

    /// <summary>The blow's constants.</summary>
    public struct Consts
    {
        /// <summary>The overlap search, the patch and the hold of each sample (their per-sample fields are set here).</summary>
        public OverlapKernel.Sweep Overlap;
        public PatchKernel.PatchConst Patch;
        public HoldKernel.Consts Hold;

        /// <summary>The probe's grid (its neighbours are stained when a cell breaks).</summary>
        public KGrid Probe;

        /// <summary>The first touching sample, the last sample, and how many overlaps the first one has (already in the hit arrays).</summary>
        public int First, Samples, FirstCount;

        /// <summary>The first unused stamps: positions (the first sample's own), probe-front leads, bin marks (5 per sample), cut and crush marks (one per sample, and 2).</summary>
        public int StampBase, LeadMarkBase, BinMarkBase, CutMarkBase;

        /// <summary>The blow's direction (field frame, unit), the contact point riding on the probe (probe frame), the probe's turn at the first sample.</summary>
        public KVec3 Along, ContactOnProbe;
        public KQuat FirstRotation;

        /// <summary>The blow's energy [J], the steady drive along it [N], the blow with the mass behind across the face [J].</summary>
        public float Energy, Drive, BlowEnergy;

        /// <summary>The cell sizes of the probe and the field (how deep a cell is along the blow).</summary>
        public KVec3 ProbeCell, FieldCell;

        /// <summary>The push at a stop: the effective mass across the face, the approach speed and the face (world); the cut-through loss:
        /// the effective mass along the blow, the speed and the direction (world). Restitution and the flow margin.</summary>
        public float NormalMass, Approach, Mass, Speed, Restitution, FlowMargin;
        public KVec3 Normal, Direction;

        /// <summary>The separation: whether either body can move (1) or neither (0), the field's turn (world), one sample's spacing [m], the most samples to push out.</summary>
        public int Separate;
        public KQuat FieldOrientation;
        public float SampleSpacing;
        public int MaxPushOut;

        /// <summary>Beneath a held face: on (1) or off, the column step and reach [m], a field cell's volume [m³], the stain of a crushed cell's neighbours.</summary>
        public int PressBeneath;
        public float CrushStep, CrushReach, CellVolume, BruiseStain;

        /// <summary>The commonest materials of the first touching sample (the faces reported if no patch replaces them).</summary>
        public int FaceProbe, FaceField;

        /// <summary>How many edits <see cref="RunViews{TI,TF,TB,TE}.Events"/> holds (the CPU's grows: int.MaxValue). Past it the edits are counted but
        /// not written: a result whose <see cref="Result.EventCount"/> exceeds it ran out (the GPU path must then give the blow back to the CPU).</summary>
        public int EventCapacity;
    }

    /// <summary>The blow's outcome (thread 0's; the CPU applies the impulse and the shift and replays <see cref="EventCount"/> edits).</summary>
    public struct Result
    {
        public int StoppedAt, FaceProbe, FaceField, HeldCount, EventCount, HasImpulse, HasShift, Crushing;
        public float Left, PeakPressure, PeakForce, HeldForce;
        public KVec3 Impulse, Shift;
    }

    /// <summary>The views beyond the overlap, patch and hold kernels' own.</summary>
    public struct RunViews<TI, TF, TB, TE>
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TE : struct, IKView<int>
    {
        /// <summary>The probe's pose at samples 0 … Samples (<see cref="PoseSize"/> floats each).</summary>
        public TF Pose;

        /// <summary>The grids' cells as VoxelGrid holds them (the materials are the overlap kernel's ProbeMaterial and FieldMaterial).</summary>
        public TF ProbeHealth, ProbeStain, FieldHealth, FieldStain;

        /// <summary>By material: toughness (at least 1e-6), and the field's wear per held blow (negative: none) and strength.</summary>
        public TF ProbeToughness, FieldToughness, FieldWear;

        /// <summary>Cut marks per probe cell and per field cell; crush marks per field cell: a face, a depth (and the index of its entry).</summary>
        public TI ProbeCutStamp, FieldCutStamp, FaceStamp, DepthStamp, DepthIndex;

        /// <summary>Crush scratch: the held bins in order, the face cells, the depth entries (cell, the cell in front, depth) and their order.</summary>
        public TI BinOrder, FaceCells, EntryCell, EntryOuter, EntryOrder;
        public TF EntryDepth;

        /// <summary>The probe cells' positions at the last sample (PushOutDepth).</summary>
        public TF PushPoints;

        /// <summary>Thread 0's decisions for the group (a few floats).</summary>
        public TF State;

        /// <summary>The cell edits in order (<see cref="EventSize"/> ints each).</summary>
        public TE Events;
    }

    /// <summary>All the views one blow reads and writes.</summary>
    public struct Views<TI, TF, TB, TV, TU, TE>
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TE : struct, IKView<int>
    {
        public OverlapKernel.Views<TI, TF, TB, TV, TU> O;
        public PatchKernel.PatchViews<TI, TF, TB, TV, TU> P;
        public HoldKernel.Views<TI, TF, TB, TV> H;
        public RunViews<TI, TF, TB, TE> R;
    }

    // State slots.
    private const int StateGive = 0, StateStop = 1;

    /// <summary>
    /// The blow from the first touching sample on (VoxelContact's Sweep.Run after its scan, bit for bit): sample by sample, what each side bears,
    /// the cut and the energy it costs, until the blow stops or the step ends; then the push, the separation and the pressure beneath a held face.
    /// </summary>
    public static Result Run<TI, TF, TB, TV, TU, TE, TG>(in Consts c, ref Views<TI, TF, TB, TV, TU, TE> v, TG g)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TE : struct, IKView<int>
        where TG : struct, IKGroup
    {
        var r = new Result { StoppedAt = -1, FaceProbe = c.FaceProbe, FaceField = c.FaceField, HeldCount = -1, Left = c.Energy };
        var hold = c.Hold;
        int binMark = c.BinMarkBase, cutMark = c.CutMarkBase;
        float heldGive = 0f;
        for (var k = c.First; k <= c.Samples; k++)
        {
            int count;
            if (k == c.First)
            {
                count = c.FirstCount;
            }
            else
            {
                var sample = new OverlapKernel.Sample { Q = PoseQ(ref v.R, k), T = PoseT(ref v.R, k), K = k, Stamp = c.StampBase + (k - c.First) };
                count = OverlapKernel.Run(c.Overlap, sample, ref v.O, g).Count;
            }

            if (count == 0)
            {
                continue;
            }

            hold.Count = count;
            if (g.Id == 0)
            {
                v.R.State[StateGive] = HoldKernel.Give(hold, ref v.H);
            }

            g.Barrier();
            var give = v.R.State[StateGive];
            g.Barrier();
            var patchSample = new PatchKernel.PatchSample
            {
                Q = PoseQ(ref v.R, k),
                T = PoseT(ref v.R, k),
                Stamp = c.StampBase + (k - c.First),
                Give = give,
                LeadMark = c.LeadMarkBase + (k - c.First),
            };
            var bins = PatchKernel.Patch(c.Patch, patchSample, ref v.P, g);
            if (g.Id == 0)
            {
                var stop = Step(c, ref v, ref r, ref hold, k, count, give, bins, ref binMark, ref cutMark, ref heldGive);
                v.R.State[StateStop] = stop ? 1f : 0f;
            }

            g.Barrier();
            var stopped = v.R.State[StateStop] != 0f;
            g.Barrier();
            if (stopped)
            {
                break;
            }
        }

        if (g.Id == 0)
        {
            Finish(c, ref v, ref r, heldGive, cutMark);
        }

        g.Barrier();
        return r;
    }

    /// <summary>One sample's part of the blow (thread 0). True when the blow stops here.</summary>
    private static bool Step<TI, TF, TB, TV, TU, TE>(in Consts c, ref Views<TI, TF, TB, TV, TU, TE> v, ref Result r, ref HoldKernel.Consts hold,
        int k, int count, float give, int bins, ref int binMark, ref int cutMark, ref float heldGive)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TE : struct, IKView<int>
    {
        // How hard the blow pushes: its energy over the give. What each side can bear (VoxelContact's Run explains each line).
        var push = (r.Left / give) + c.Drive;
        if (k == c.First && bins > 0)
        {
            r.FaceProbe = HoldKernel.CommonestOf(ref v.H, ref v.P.PatchProbe, bins);
            r.FaceField = HoldKernel.CommonestOf(ref v.H, ref v.P.PatchField, bins);
        }

        var probeHold = bins > 0 ? HoldKernel.Hold(hold, ref v.H, ref v.P.PatchProbe, bins, probeSide: true) : HoldKernel.Resistance(hold, ref v.H, c.Along, probeSide: true, binMark++);
        var fieldHold = bins > 0 ? HoldKernel.Hold(hold, ref v.H, ref v.P.PatchField, bins, probeSide: false) : HoldKernel.Resistance(hold, ref v.H, c.Along, probeSide: false, binMark++);
        var patchArea = bins > 0 ? bins * hold.Bin * hold.Bin : HoldKernel.Area(hold, ref v.H, c.Along, binMark++);
        var force = MathF.Min(push, MathF.Min(probeHold, fieldHold) * c.FlowMargin);
        var probeYields = force > probeHold;
        var fieldYields = force > fieldHold;
        r.PeakPressure = patchArea > 0f ? MathF.Max(r.PeakPressure, push / patchArea) : r.PeakPressure;
        r.PeakForce = MathF.Max(r.PeakForce, force);
        if (!probeYields && !fieldYields)
        {
            r.StoppedAt = k;
            if (k == c.First && bins > 0)
            {
                // The held patch stays in the patch arrays: no later sample overwrites them.
                r.HeldCount = bins;
                heldGive = give;
                r.HeldForce = MathF.Min(c.BlowEnergy / give, MathF.Min(probeHold, fieldHold) * c.FlowMargin);
            }

            return true;
        }

        float through;
        if (probeYields && fieldYields)
        {
            var probeThrough = HoldKernel.Resistance(hold, ref v.H, c.Along, probeSide: true, binMark++);
            var fieldThrough = HoldKernel.Resistance(hold, ref v.H, c.Along, probeSide: false, binMark++);
            through = MathF.Max(probeThrough, fieldThrough);
        }
        else
        {
            through = HoldKernel.Resistance(hold, ref v.H, c.Along, probeYields, binMark++);
        }

        var advance = Advance(c, ref v.R, k);
        var cost = through * advance;
        var driven = c.Drive * advance;
        if (push < through)
        {
            r.StoppedAt = k;
            return true;
        }

        if (cost > r.Left + driven)
        {
            var partial = through > c.Drive ? r.Left / (through - c.Drive) : advance;
            CutInto(c, ref v, ref r, count, probeYields, fieldYields, MathF.Min(partial, advance), cutMark++);
            r.Left = 0f;
            r.StoppedAt = k;
            return true;
        }

        r.Left -= MathF.Max(0f, cost - driven);
        CutInto(c, ref v, ref r, count, probeYields, fieldYields, advance, cutMark++);
        return false;
    }

    /// <summary>After the samples (thread 0): the push and separation, then the pressure beneath a held face.</summary>
    private static void Finish<TI, TF, TB, TV, TU, TE>(in Consts c, ref Views<TI, TF, TB, TV, TU, TE> v, ref Result r, float heldGive, int cutMark)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TE : struct, IKView<int>
    {
        if (r.StoppedAt >= 0)
        {
            // An inelastic collision along the face, and back to where the blow stopped.
            var j = c.NormalMass * (1f + c.Restitution) * c.Approach;
            r.Impulse = KMath.Scale(c.Normal, j);
            r.HasImpulse = 1;
            if (c.Separate != 0)
            {
                r.Shift = Separation(c, ref v, c.ContactOnProbe, c.Normal, Math.Max(0, r.StoppedAt - 1));
                r.HasShift = 1;
            }
        }
        else if (r.Left < c.Energy)
        {
            // Cut on through: only the speed spent breaking cells is lost.
            var after = c.Speed * MathF.Sqrt(r.Left / c.Energy);
            var minus = new KVec3(-c.Direction.X, -c.Direction.Y, -c.Direction.Z);
            r.Impulse = KMath.Scale(minus, c.Mass * (c.Speed - after));
            r.HasImpulse = 1;
        }

        if (r.HeldCount >= 0 && c.PressBeneath != 0)
        {
            CrushBeneath(c, ref v, ref r, r.HeldCount, heldGive, r.HeldForce, c.BlowEnergy, cutMark);
        }
    }

    /// <summary>The probe's rotation at sample <paramref name="k"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static KQuat PoseQ<TI, TF, TB, TE>(ref RunViews<TI, TF, TB, TE> v, int k)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TE : struct, IKView<int>
    {
        var o = k * PoseSize;
        return new KQuat(v.Pose[o], v.Pose[o + 1], v.Pose[o + 2], v.Pose[o + 3]);
    }

    /// <summary>The probe's translation at sample <paramref name="k"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static KVec3 PoseT<TI, TF, TB, TE>(ref RunViews<TI, TF, TB, TE> v, int k)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TE : struct, IKView<int>
    {
        var o = (k * PoseSize) + 4;
        return new KVec3(v.Pose[o], v.Pose[o + 1], v.Pose[o + 2]);
    }

    /// <summary>How far [m] the contact point riding on the probe moves along the blow from sample k − 1 to k (VoxelContact's Advance).</summary>
    private static float Advance<TI, TF, TB, TE>(in Consts c, ref RunViews<TI, TF, TB, TE> v, int k)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TE : struct, IKView<int>
    {
        var previous = Math.Max(0, k - 1);
        var now = KMath.RotateAdd(PoseQ(ref v, k), c.ContactOnProbe, PoseT(ref v, k));
        var before = KMath.RotateAdd(PoseQ(ref v, previous), c.ContactOnProbe, PoseT(ref v, previous));
        return MathF.Max(0f, KMath.Dot(KMath.Sub(now, before), c.Along));
    }

    /// <summary>How deep [m] a box cell of <paramref name="size"/> is along the unit direction <paramref name="along"/> (VoxelContact's Extent).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Extent(KVec3 size, KVec3 along)
        => MathF.Max(1e-6f, (MathF.Abs(along.X) * size.X) + (MathF.Abs(along.Y) * size.Y) + (MathF.Abs(along.Z) * size.Z));

    /// <summary>The yielding side's cells in the way are cut by <paramref name="advance"/> [m] of the blow (VoxelContact's CutInto).</summary>
    private static void CutInto<TI, TF, TB, TV, TU, TE>(in Consts c, ref Views<TI, TF, TB, TV, TU, TE> v, ref Result r, int count,
        bool probeYields, bool fieldYields, float advance, int mark)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TE : struct, IKView<int>
    {
        if (advance <= 0f)
        {
            return;
        }

        var probeAlong = KMath.Rotate(KMath.Conjugate(c.FirstRotation), c.Along);
        var probeShare = advance / Extent(c.ProbeCell, probeAlong);
        var fieldShare = advance / Extent(c.FieldCell, c.Along);
        for (var i = 0; i < count; i++)
        {
            var slot = v.O.HitSlot[i];
            var fieldCell = v.O.HitField[i];
            if (probeYields)
            {
                var probeCell = v.O.CellIndex[slot];
                if (v.R.ProbeCutStamp[probeCell] != mark)
                {
                    v.R.ProbeCutStamp[probeCell] = mark;
                    Wear(c, ref v, ref r, probeSide: true, probeCell, probeShare, ProbeCut);
                }
            }

            var material = v.O.FieldMaterial[fieldCell];
            if (fieldYields && material != 0 && v.R.FieldCutStamp[fieldCell] != mark)
            {
                v.R.FieldCutStamp[fieldCell] = mark;
                if (Wear(c, ref v, ref r, probeSide: false, fieldCell, fieldShare, FieldCut))
                {
                    v.O.BrokenStamp[fieldCell] = c.Overlap.BrokenStamp;
                    v.H.BrokenWas[fieldCell] = material;
                }
            }
        }
    }

    /// <summary>VoxelGrid.Wear on one grid's arrays: wears <paramref name="fraction"/> of the cell's toughness away, stains it as far as it is worn,
    /// breaks it once worn through. True if it broke.</summary>
    private static bool Wear<TI, TF, TB, TV, TU, TE>(in Consts c, ref Views<TI, TF, TB, TV, TU, TE> v, ref Result r, bool probeSide, int index, float fraction, int list)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TE : struct, IKView<int>
    {
        var material = probeSide ? v.O.ProbeMaterial[index] : v.O.FieldMaterial[index];
        if (material == 0 || fraction <= 0f)
        {
            return false;
        }

        var toughness = MathF.Max(1e-6f, probeSide ? v.R.ProbeToughness[material] : v.R.FieldToughness[material]);
        var health = (probeSide ? v.R.ProbeHealth[index] : v.R.FieldHealth[index]) - (fraction * toughness);
        if (probeSide)
        {
            v.R.ProbeHealth[index] = health;
        }
        else
        {
            v.R.FieldHealth[index] = health;
        }

        if (health <= 1e-4f)
        {
            return Break(c, ref v, ref r, probeSide, index, CutStain, list);
        }

        if (probeSide)
        {
            v.R.ProbeStain[index] = MathF.Max(v.R.ProbeStain[index], 1f - (health / toughness));
        }
        else
        {
            v.R.FieldStain[index] = MathF.Max(v.R.FieldStain[index], 1f - (health / toughness));
        }

        Emit(c, ref v.R, ref r, Wore, list, index, material);
        return false;
    }

    /// <summary>VoxelGrid.Break on one grid's arrays: empties a filled cell and stains its six neighbours. False if it was empty.</summary>
    private static bool Break<TI, TF, TB, TV, TU, TE>(in Consts c, ref Views<TI, TF, TB, TV, TU, TE> v, ref Result r, bool probeSide, int index, float neighbourStain, int list)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TE : struct, IKView<int>
    {
        var material = probeSide ? v.O.ProbeMaterial[index] : v.O.FieldMaterial[index];
        if (material == 0)
        {
            return false;
        }

        Emit(c, ref v.R, ref r, Broke, list, index, material);
        var grid = probeSide ? c.Probe : c.Hold.Field;
        if (probeSide)
        {
            v.O.ProbeMaterial[index] = 0;
            v.R.ProbeHealth[index] = 0f;
            v.R.ProbeStain[index] = 0f;
        }
        else
        {
            v.O.FieldMaterial[index] = 0;
            v.R.FieldHealth[index] = 0f;
            v.R.FieldStain[index] = 0f;
        }

        var plane = grid.Dx * grid.Dy;
        var z = index / plane;
        var rest = index - (z * plane);
        var y = rest / grid.Dx;
        var x = rest - (y * grid.Dx);
        for (var n = 0; n < 6; n++)
        {
            var (ax, ay, az) = (x + StepX(n), y + StepY(n), z + StepZ(n));
            if (ax >= 0 && ay >= 0 && az >= 0 && ax < grid.Dx && ay < grid.Dy && az < grid.Dz)
            {
                var j = grid.Index(ax, ay, az);
                if (probeSide)
                {
                    v.R.ProbeStain[j] = MathF.Min(1f, v.R.ProbeStain[j] + neighbourStain);
                }
                else
                {
                    v.R.FieldStain[j] = MathF.Min(1f, v.R.FieldStain[j] + neighbourStain);
                }
            }
        }

        return true;
    }

    /// <summary>VoxelGrid.Shift on the field's arrays: moves a filled cell into an empty one whole. False (nothing moves) otherwise.</summary>
    private static bool Shift<TI, TF, TB, TV, TU, TE>(in Consts c, ref Views<TI, TF, TB, TV, TU, TE> v, ref Result r, int from, int to)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TE : struct, IKView<int>
    {
        if (from == to || v.O.FieldMaterial[from] == 0 || v.O.FieldMaterial[to] != 0)
        {
            return false;
        }

        Emit(c, ref v.R, ref r, Shifted, FieldCrushed, from, to);
        v.O.FieldMaterial[to] = v.O.FieldMaterial[from];
        v.R.FieldHealth[to] = v.R.FieldHealth[from];
        v.R.FieldStain[to] = v.R.FieldStain[from];
        v.O.FieldMaterial[from] = 0;
        v.R.FieldHealth[from] = 0f;
        v.R.FieldStain[from] = 0f;
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Emit<TI, TF, TB, TE>(in Consts c, ref RunViews<TI, TF, TB, TE> v, ref Result r, int kind, int list, int cell, int aux)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TE : struct, IKView<int>
    {
        if (r.EventCount < c.EventCapacity)
        {
            var o = r.EventCount * EventSize;
            v.Events[o] = kind;
            v.Events[o + 1] = list;
            v.Events[o + 2] = cell;
            v.Events[o + 3] = aux;
        }

        r.EventCount++;
    }

    // The six face neighbours in VoxelGrid's order: +x, −x, +y, −y, +z, −z.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int StepX(int n) => n == 0 ? 1 : n == 1 ? -1 : 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int StepY(int n) => n == 2 ? 1 : n == 3 ? -1 : 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int StepZ(int n) => n == 4 ? 1 : n == 5 ? -1 : 0;

    /// <summary>
    /// How the lighter body moves back (VoxelContact's Separate, the shift only; the CPU picks the body): so the contact point riding on the
    /// probe sits where it was at sample <paramref name="k"/>, or at sample 0 out along the face by <see cref="PushOutDepth"/>.
    /// </summary>
    public static KVec3 Separation<TI, TF, TB, TV, TU, TE>(in Consts c, ref Views<TI, TF, TB, TV, TU, TE> v, KVec3 onProbe, KVec3 normal, int k)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TE : struct, IKView<int>
    {
        if (k > 0)
        {
            var then = KMath.RotateAdd(PoseQ(ref v.R, k), onProbe, PoseT(ref v.R, k));
            var end = KMath.RotateAdd(PoseQ(ref v.R, c.Samples), onProbe, PoseT(ref v.R, c.Samples));
            return KMath.Rotate(c.FieldOrientation, KMath.Sub(then, end));
        }

        var localNormal = KMath.Rotate(KMath.Conjugate(c.FieldOrientation), normal);
        return KMath.Scale(normal, PushOutDepth(c, ref v, localNormal));
    }

    /// <summary>
    /// How far [m] the probe, as it is at the last sample, must move out along <paramref name="localNormal"/> (field frame) to touch no filled field
    /// cell (cells broken this sweep still count), in whole samples, up to MaxPushOut (VoxelContact's PushOutDepth).
    /// </summary>
    public static float PushOutDepth<TI, TF, TB, TV, TU, TE>(in Consts c, ref Views<TI, TF, TB, TV, TU, TE> v, KVec3 localNormal)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TE : struct, IKView<int>
    {
        var rotation = PoseQ(ref v.R, c.Samples);
        var translation = PoseT(ref v.R, c.Samples);
        var points = 0;
        for (var i = 0; i < c.Overlap.CellCount; i++)
        {
            if (v.O.ProbeMaterial[v.O.CellIndex[i]] != 0)
            {
                var p = KMath.RotateAdd(rotation, v.O.CellCenter[i], translation);
                v.R.PushPoints[3 * points] = p.X;
                v.R.PushPoints[(3 * points) + 1] = p.Y;
                v.R.PushPoints[(3 * points) + 2] = p.Z;
                points++;
            }
        }

        var field = c.Overlap.Field;
        for (var n = 1; n <= c.MaxPushOut; n++)
        {
            var offset = KMath.Scale(localNormal, n * c.SampleSpacing);
            var touches = false;
            for (var i = 0; i < points && !touches; i++)
            {
                var p = new KVec3(v.R.PushPoints[3 * i] + offset.X, v.R.PushPoints[(3 * i) + 1] + offset.Y, v.R.PushPoints[(3 * i) + 2] + offset.Z);
                var cell = field.CellAt(p);
                touches = cell >= 0 && (v.O.FieldMaterial[cell] != 0 || v.O.BrokenStamp[cell] == c.Overlap.BrokenStamp);
            }

            if (!touches)
            {
                return n * c.SampleSpacing;
            }
        }

        return c.MaxPushOut * c.SampleSpacing;
    }

    /// <summary>
    /// The pressure passed on beneath a face that held (VoxelContact's CrushBeneath, bit for bit): under each held bin (in bin order), the field
    /// cells within <paramref name="give"/> behind the face; the face cells worn; the cells beneath weaker than the spread force crushed
    /// (shallowest first, then by cell), each costing its strength × volume of <paramref name="left"/>, with the cells in front moved in over them.
    /// </summary>
    private static void CrushBeneath<TI, TF, TB, TV, TU, TE>(in Consts c, ref Views<TI, TF, TB, TV, TU, TE> v, ref Result r, int heldCount, float give, float force, float left, int mark)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TE : struct, IKView<int>
    {
        var bin = c.Patch.Front.Bin;
        var u = c.Patch.Front.U;
        var w = c.Patch.Front.W;
        var field = c.Hold.Field;
        var r0 = MathF.Sqrt(heldCount * bin * bin / MathF.PI);

        // The held bins in key order (the keys are distinct).
        for (var i = 0; i < heldCount; i++)
        {
            var j = i;
            while (j > 0 && BinAfter(ref v.P, v.R.BinOrder[j - 1], i))
            {
                v.R.BinOrder[j] = v.R.BinOrder[j - 1];
                j--;
            }

            v.R.BinOrder[j] = i;
        }

        int faces = 0, entries = 0;
        for (var o = 0; o < heldCount; o++)
        {
            var b = v.R.BinOrder[o];
            var across = KMath.Add(KMath.Scale(u, (v.P.PatchBu[b] + 0.5f) * bin), KMath.Scale(w, (v.P.PatchBw[b] + 0.5f) * bin));
            var front = v.P.PatchFront[b];
            var face = -1;
            var previous = -1;
            for (var d = 0f; d <= give + c.CrushReach; d += c.CrushStep)
            {
                var cell = field.CellAt(KMath.Add(across, KMath.Scale(c.Along, front + d + (0.5f * c.CrushStep))));
                if (cell < 0 || v.O.FieldMaterial[cell] == 0)
                {
                    if (face >= 0)
                    {
                        break;
                    }

                    continue;
                }

                if (face < 0)
                {
                    face = cell;
                    if (v.R.FaceStamp[cell] != mark)
                    {
                        v.R.FaceStamp[cell] = mark;
                        v.R.FaceCells[faces++] = cell;
                    }
                }
                else if (v.H.FieldStrength[v.O.FieldMaterial[cell]] > v.H.FieldStrength[v.O.FieldMaterial[face]])
                {
                    break;
                }
                else if (cell != previous && cell != face && d < give && (v.R.DepthStamp[cell] != mark || d < v.R.EntryDepth[v.R.DepthIndex[cell]]))
                {
                    if (v.R.DepthStamp[cell] != mark)
                    {
                        v.R.DepthStamp[cell] = mark;
                        v.R.DepthIndex[cell] = entries;
                        v.R.EntryCell[entries] = cell;
                        entries++;
                    }

                    var e = v.R.DepthIndex[cell];
                    v.R.EntryDepth[e] = d;
                    v.R.EntryOuter[e] = previous;
                }

                previous = cell;
            }
        }

        // The faces in cell order (a set's Order()).
        for (var i = 1; i < faces; i++)
        {
            var cell = v.R.FaceCells[i];
            var j = i;
            while (j > 0 && v.R.FaceCells[j - 1] > cell)
            {
                v.R.FaceCells[j] = v.R.FaceCells[j - 1];
                j--;
            }

            v.R.FaceCells[j] = cell;
        }

        // The face itself wears by (pressure / its strength)² of its material's wear.
        var facePressure = force / MathF.Max(1e-9f, heldCount * bin * bin);
        for (var i = 0; i < faces; i++)
        {
            var cell = v.R.FaceCells[i];
            var material = v.O.FieldMaterial[cell];
            if (material != 0 && v.R.FieldWear[material] >= 0f)
            {
                var ratio = MathF.Min(1f, facePressure / v.H.FieldStrength[material]);
                Wear(c, ref v, ref r, probeSide: false, cell, v.R.FieldWear[material] * ratio * ratio, FieldFace);
            }
        }

        // The cells beneath (not faces), shallowest first, then by cell.
        var candidates = 0;
        for (var e = 0; e < entries; e++)
        {
            if (v.R.FaceStamp[v.R.EntryCell[e]] != mark)
            {
                v.R.EntryOrder[candidates++] = e;
            }
        }

        SortEntries(ref v.R, candidates);
        var cellVolume = c.CellVolume;
        for (var o = 0; o < candidates; o++)
        {
            var e = v.R.EntryOrder[o];
            var cell = v.R.EntryCell[e];
            var material = v.O.FieldMaterial[cell];
            if (material == 0)
            {
                continue;
            }

            var depth = v.R.EntryDepth[e];
            var strength = v.H.FieldStrength[material];
            var spread = MathF.PI * (r0 + depth) * (r0 + depth);
            var cost = strength * cellVolume;
            if (force / spread <= strength || cost > left)
            {
                continue;
            }

            r.Crushing = 1;
            if (!Break(c, ref v, ref r, probeSide: false, cell, c.BruiseStain, FieldCrushed))
            {
                continue;
            }

            left -= cost;
            var into = cell;
            while (v.R.DepthStamp[into] == mark)
            {
                var outer = v.R.EntryOuter[v.R.DepthIndex[into]];
                if (outer < 0 || !Shift(c, ref v, ref r, outer, into))
                {
                    break;
                }

                into = outer;
            }

            if (v.R.FaceStamp[into] == mark || into == cell)
            {
                continue;
            }

            // The chain stopped short of the face: the face moves in too if it sits right in front.
            for (var i = 0; i < faces; i++)
            {
                var face = v.R.FaceCells[i];
                if (v.O.FieldMaterial[face] != 0 && Neighbours(field, face, into) && Shift(c, ref v, ref r, face, into))
                {
                    break;
                }
            }
        }
    }

    /// <summary>Whether held bin <paramref name="a"/> comes after bin <paramref name="b"/> in key order (u, then w).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool BinAfter<TI, TF, TB, TV, TU>(ref PatchKernel.PatchViews<TI, TF, TB, TV, TU> p, int a, int b)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        => p.PatchBu[a] > p.PatchBu[b] || (p.PatchBu[a] == p.PatchBu[b] && p.PatchBw[a] > p.PatchBw[b]);

    /// <summary>Sorts the first <paramref name="count"/> entry indices in EntryOrder by (depth, cell): a heap sort (the keys are distinct, so any sort gives the one order).</summary>
    private static void SortEntries<TI, TF, TB, TE>(ref RunViews<TI, TF, TB, TE> v, int count)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TE : struct, IKView<int>
    {
        for (var start = (count / 2) - 1; start >= 0; start--)
        {
            SiftDown(ref v, start, count);
        }

        for (var end = count - 1; end > 0; end--)
        {
            (v.EntryOrder[0], v.EntryOrder[end]) = (v.EntryOrder[end], v.EntryOrder[0]);
            SiftDown(ref v, 0, end);
        }
    }

    private static void SiftDown<TI, TF, TB, TE>(ref RunViews<TI, TF, TB, TE> v, int root, int count)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TE : struct, IKView<int>
    {
        while (true)
        {
            var child = (2 * root) + 1;
            if (child >= count)
            {
                return;
            }

            if (child + 1 < count && EntryBefore(ref v, v.EntryOrder[child], v.EntryOrder[child + 1]))
            {
                child++;
            }

            if (!EntryBefore(ref v, v.EntryOrder[root], v.EntryOrder[child]))
            {
                return;
            }

            (v.EntryOrder[root], v.EntryOrder[child]) = (v.EntryOrder[child], v.EntryOrder[root]);
            root = child;
        }
    }

    /// <summary>Whether entry <paramref name="a"/> sorts before entry <paramref name="b"/>: shallower, or as deep and a lower cell.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool EntryBefore<TI, TF, TB, TE>(ref RunViews<TI, TF, TB, TE> v, int a, int b)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TE : struct, IKView<int>
        => v.EntryDepth[a] < v.EntryDepth[b] || (v.EntryDepth[a] == v.EntryDepth[b] && v.EntryCell[a] < v.EntryCell[b]);

    /// <summary>Whether two cells of <paramref name="grid"/> share a face.</summary>
    private static bool Neighbours(in KGrid grid, int a, int b)
    {
        var plane = grid.Dx * grid.Dy;
        int az = a / plane, bz = b / plane;
        int ay = (a - (az * plane)) / grid.Dx, by = (b - (bz * plane)) / grid.Dx;
        int ax = a - (az * plane) - (ay * grid.Dx), bx = b - (bz * plane) - (by * grid.Dx);
        return Math.Abs(ax - bx) + Math.Abs(ay - by) + Math.Abs(az - bz) == 1;
    }
}
