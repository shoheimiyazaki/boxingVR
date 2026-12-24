using System.Runtime.CompilerServices;

namespace Aigis.Physics.Voxels.Kernels;

#pragma warning disable CA1051 // Kernel structs are plain fields: ILGPU passes them to the GPU by value, field for field.

/// <summary>
/// One contact over a step (VoxelContact's Sweep.Run) in kernel form: <see cref="Blow"/> is the whole sweep (段 A-5: the scan, the contact
/// point and face, the effective masses from the bodies' copies, the heightfield), <see cref="Run"/> its part after the first touching sample
/// (段 A-4: the energy spent sample by sample, CutInto, the stop and its push and separation (Push, Separate, PushOutDepth), and the pressure
/// passed on beneath a face that held (CrushBeneath)); docs/plans/GPU_VOXEL_PLAN.md §7. The overlaps and the patch of each sample are the group's work (<see cref="OverlapKernel"/>,
/// <see cref="PatchKernel"/>); the rest sums floats in order and edits cells one after another, so it is thread 0's (the others wait at the
/// barriers and read its decision from <see cref="RunViews{TI,TF,TB,TE}.State"/>).
/// <para>
/// What the kernel cannot do itself comes in as inputs: the probe's pose at every sample (<see cref="RunViews{TI,TF,TB,TE}.Pose"/>, made on the
/// CPU: sin and cos do not match on the GPU), the bodies' state, masses and inertia as copies (<see cref="KBody"/>), the buffers sized and the marks
/// reserved. What it cannot do itself goes out as outputs: the impulses and the shift the CPU writes to the physics, and the cell edits in order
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

        /// <summary>Diagnostic only (<see cref="PairKernel.Phases{TS,TI,TF,TB,TV,TU,TE,TG}"/>, MINIRING_GPU_TRACE=2): 0 runs the blow; 1 stops after the scan, 2 after the
        /// heightfield, 3 after the first sample's give and patch (before anything is cut). Never set on the real path.</summary>
        public int Diag;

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

        /// <summary>The pair's Coulomb friction coefficient (VoxelContact.PairFriction), and whether the pair is loose (VoxelContact.LoosePair: 1
        /// refines the push-out inside the last sample).</summary>
        public float Friction;
        public int Loose;

        /// <summary>The separation: whether either body can move (1) or neither (0), the field's turn (world), one sample's spacing [m], the most samples to push out.</summary>
        public int Separate;
        public KQuat FieldOrientation;
        public float SampleSpacing;
        public int MaxPushOut;

        /// <summary>Beneath a held face: on (1) or off, the column step and reach [m], a field cell's volume [m³], the stain of a crushed cell's neighbours.</summary>
        public int PressBeneath;

        /// <summary>Mass behind each side that counts only in the energy spent cutting (VoxelContact's blowBehindA).</summary>
        public float BlowBehindProbe, BlowBehindField;

        /// <summary>The probe's edge wedge (VoxelContact's _edge; EdgeSection): on or off, the thin axis, the wedge's tangent and radius, the cell's size along the axis;
        /// and, per blow, the blow's direction across the thin axis (EdgeThin) and along the others (EdgeSide) in the probe's frame.</summary>
        public int EdgeOn, EdgeAxis;

        /// <summary>1: the wedge counts only where the probe is one cell thick along EdgeAxis at the contact (EdgeSection.ThinPartsOnly).</summary>
        public int EdgeThinOnly;

        /// <summary>The axis the edge faces along (−1: not said) and which way along it (0: both), EdgeSection.CutAxis and CutSign.</summary>
        public int EdgeCutAxis, EdgeCutSign;
        public float EdgeTan, EdgeRadius, EdgeCell, EdgeThin, EdgeSide;

        /// <summary>An edge that went in (EdgeSection.Resisted): on (1) for a blow the edge leads, the speed it resists, the mass along that way, the share the edge leads (EdgeSection.Lead) and the way (world).</summary>
        public int CutOn;
        public float CutInto, CutMass, CutLead;
        public KVec3 CutWay;
        public float CrushStep, CrushReach, CellVolume, BruiseStain;

        /// <summary>The commonest materials of the first touching sample (the faces reported if no patch replaces them).</summary>
        public int FaceProbe, FaceField;

        /// <summary>How many edits <see cref="RunViews{TI,TF,TB,TE}.Events"/> holds (the CPU's grows: int.MaxValue). Past it the edits are counted but
        /// not written: a result whose <see cref="Result.EventCount"/> exceeds it ran out (the GPU path must then give the blow back to the CPU).</summary>
        public int EventCapacity;

        // 段 A-5 (Blow): the scan and what the CPU worked out before it. Blow sets First, FirstCount, the stamp of the first sample (StampBase is
        // then sample 0's: sample k's is StampBase + k), Along, ContactOnProbe, FirstRotation, Energy, Drive, BlowEnergy, NormalMass, Approach,
        // Mass, Speed, Normal, Direction, the faces and Patch.Front itself; Run reads them as above.

        /// <summary>The scan looks at every Stride-th sample, then back for the first that touches (1 = every sample).</summary>
        public int Stride;

        /// <summary>The field grid's frame in the world now, and whether the CPU's System.Numerics fuses its multiply-adds (<see cref="KMath.TransformPoint"/>).</summary>
        public KAffine FieldToWorld;
        public int Fused;

        /// <summary>The two bodies as they are before this contact's impulses (copies: the kernel only reports what to write).</summary>
        public KBody ProbeBody, FieldBody;

        /// <summary>The steady force still pushing the probe into the field (world; the probe's drive less the field's).</summary>
        public KVec3 DriveVector;

        /// <summary>The swept box the CPU summed (field frame), and the lazy bricks' part: how many, the four poses they are taken at, the bow.</summary>
        public KVec3 ReachLo, ReachHi;
        public int LazyCount;
        public KQuat LazyQ0, LazyQ1, LazyQ2, LazyQ3;
        public KVec3 LazyT0, LazyT1, LazyT2, LazyT3;
        public float LazyBow;

        /// <summary>How many bins the heightfield, probe-front and patch arrays hold, and how many summed counts (a blow that needs more is given back: <see cref="Grow"/>).</summary>
        public int FrontCapacity, CountCapacity;

        /// <summary>A field-cell mark no cell holds yet (the outward face's).</summary>
        public int NormalMark;
    }

    /// <summary>The blow's outcome after its first touching sample (thread 0's; <see cref="Blow"/> turns the impulse and the shift into what the CPU writes, and the CPU replays <see cref="EventCount"/> edits).</summary>
    public struct Result
    {
        public int StoppedAt, FaceProbe, FaceField, HeldCount, EventCount, HasImpulse, HasShift, Crushing;
        public float Left, PeakPressure, PeakForce, HeldForce;
        public KVec3 Impulse, Shift;

        /// <summary>Diagnostic only (0 on the CPU): thread 0's cycles in the blow's overlaps, give, patch, step and finish, and the samples it ran.</summary>
        public long CycOverlap, CycGive, CycPatch, CycStep, CycFinish, CycCrush;
        public int RunSamples;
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
        public ReachViews<TI, TV> L;
    }

    /// <summary>The candidate bricks whose cells' part of the swept box is summed only when a blow needs the heightfield (VoxelContact's EnsureReach).</summary>
    public struct ReachViews<TI, TV>
        where TI : struct, IKView<int>
        where TV : struct, IKView<KVec3>
    {
        /// <summary>Per lazy brick (<see cref="Consts.LazyCount"/> of them): its first cell and how many, in <see cref="Center"/>.</summary>
        public TI Start, Count;

        /// <summary>The probe's filled cells' centres (probe frame), brick by brick.</summary>
        public TV Center;
    }

    // State slots: thread 0's give and stop, the face and the first sample's commonest materials, the swept box.
    private const int StateGive = 0, StateStop = 1, StateNormal = 2, StateFaces = 5, StateReach = 7, StateStoppedAt = 13;

    /// <summary>The floats <see cref="RunViews{TI,TF,TB,TE}.State"/> holds at least.</summary>
    public const int StateSize = 14;

    /// <summary>What <see cref="Blow"/> found: no touch, a touch that does not come together (the bodies only pushed apart), a blow (the rest is
    /// <see cref="BlowResult.Run"/>), or a blow whose heightfield the buffers cannot hold (nothing written yet: the CPU grows them to
    /// <see cref="BlowResult.NeedBins"/> and <see cref="BlowResult.NeedCounts"/> and runs it again), or a field cell outside the heightfield (a bug).</summary>
    public const int Missed = 0, Rested = 1, Struck = 2, Grow = 3, BadBin = 4;

    /// <summary>A whole contact's outcome (thread 0's): what the CPU reports and writes to the physics (the impulses on each body, the shift of the one
    /// that moves, in this order), and the cell edits (<see cref="Result.EventCount"/> of <see cref="Run"/>) it replays.</summary>
    public struct BlowResult
    {
        public int Kind, First, FaceProbe, FaceField, NeedBins, NeedCounts;

        /// <summary>The scan for the first touching sample: samples looked at, chunks skipped and chunks tested (the step profile's counters).</summary>
        public int ScanSamples, ScanCleared, ScanTested;

        /// <summary>The contact (world): the point, the field's face, the way the probe moves against the field.</summary>
        public KVec3 Point, Normal, Direction;
        public float Approach, Energy, BlowEnergy;

        /// <summary>Which bodies take an impulse (linear and angular, world) and which one moves back, and by how much.</summary>
        public int PushProbe, PushField, MoveProbe, MoveField;
        public KVec3 ProbeImpulse, ProbeAngular, FieldImpulse, FieldAngular, ProbeShift, FieldShift;

        /// <summary>The blow after its first touching sample (<see cref="Kind"/> = <see cref="Struck"/>).</summary>
        public Result Run;
    }

    /// <summary>
    /// A whole contact over the step (VoxelContact's Sweep.Run, bit for bit; docs/plans/GPU_VOXEL_PLAN.md §7 段 A-5): the scan for the first sample
    /// whose probe cells lie inside the field, the contact point and the field's face there, how fast the two come together and their effective
    /// masses (from the bodies' copies, <see cref="Consts.ProbeBody"/>), the separation of a touch that does not come together, the field's
    /// heightfield across the blow, then the rest of the blow (<see cref="Run"/>), and the impulses and the shift for the CPU to write to the physics.
    /// </summary>
    public static BlowResult Blow<TI, TF, TB, TV, TU, TE, TG>(in Consts c, ref Views<TI, TF, TB, TV, TU, TE> v, TG g)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TE : struct, IKView<int>
        where TG : struct, IKGroup
    {
        var b = new BlowResult { Kind = Missed, First = -1 };

        // The scan: every Stride-th sample until one touches, then back for the first that does (VoxelContact's ScanStride).
        int first = -1, count = 0, previous = -1, hitsSample = -1;
        for (var k = 0; ; k = Math.Min(c.Samples, k + c.Stride))
        {
            count = ScanOverlaps(c, ref v, ref b, k, g);
            hitsSample = k;
            if (count > 0)
            {
                first = k;
                for (var back = previous + 1; back < k; back++)
                {
                    var earlier = ScanOverlaps(c, ref v, ref b, back, g);
                    hitsSample = back;
                    if (earlier > 0)
                    {
                        (first, count) = (back, earlier);
                        break;
                    }
                }

                break;
            }

            if (k == c.Samples)
            {
                break;
            }

            previous = k;
        }

        b.ScanSamples = first < 0 ? c.Samples + 1 : first + 1;
        if (first < 0)
        {
            return b;
        }

        if (hitsSample != first)
        {
            count = ScanOverlaps(c, ref v, ref b, first, g); // the back search left a later sample's hits in the arrays
        }

        b.First = first;
        if (c.Diag == 1)
        {
            return b;
        }

        // The field's face where they touch and the commonest materials there (thread 0: marks and counts).
        var hold = c.Hold;
        hold.Count = count;
        if (g.Id == 0)
        {
            var outward = HoldKernel.OutwardNormal(hold, ref v.H, c.NormalMark);
            v.R.State[StateNormal] = outward.X;
            v.R.State[StateNormal + 1] = outward.Y;
            v.R.State[StateNormal + 2] = outward.Z;
            v.R.State[StateFaces] = HoldKernel.CommonestHit(hold, ref v.H, probeSide: true);
            v.R.State[StateFaces + 1] = HoldKernel.CommonestHit(hold, ref v.H, probeSide: false);
        }

        g.Barrier();
        var localNormal = new KVec3(v.R.State[StateNormal], v.R.State[StateNormal + 1], v.R.State[StateNormal + 2]);
        var faceProbe = (int)v.R.State[StateFaces];
        var faceField = (int)v.R.State[StateFaces + 1];
        g.Barrier();
        if (c.Diag == 6)
        {
            return b;
        }

        // The contact in the world and how fast they come together (every thread: reads only).
        var sum = new KVec3(0f, 0f, 0f);
        for (var i = 0; i < count; i++)
        {
            sum = KMath.Add(sum, v.O.HitAt[i]);
        }

        var localPoint = KMath.Divide(sum, count);
        var point = KMath.TransformPoint(c.FieldToWorld, localPoint, c.Fused, g);
        var normal = KMath.Rotate(c.FieldOrientation, localNormal);
        var relative = KMath.Sub(c.ProbeBody.VelocityAt(point), c.FieldBody.VelocityAt(point));
        var speed = KMath.Length(relative.X, relative.Y, relative.Z);
        var approach = -KMath.Dot(relative, normal);
        var normalMass = EffectiveMass(c, point, normal);
        b.Point = point;
        b.Normal = normal;
        if (approach <= 1e-5f || speed <= 1e-5f || normalMass <= 0f)
        {
            // Touching without coming together: nothing breaks; an overlap left from before the step is pushed apart along the face.
            b.Kind = Rested;
            b.Direction = speed > 1e-5f ? KMath.Divide(relative, speed) : KMath.Negate(normal);
            (b.FaceProbe, b.FaceField) = (faceProbe, faceField);
            if (first == 0 && c.Separate != 0)
            {
                var pushOut = PushOutDepth(c, ref v, KMath.Rotate(KMath.Conjugate(c.FieldOrientation), normal), g);
                if (g.Id == 0)
                {
                    Move(c, ref b, Separation(c, ref v, default, normal, 0, pushOut));
                }
            }

            return b;
        }

        var direction = KMath.Divide(relative, speed);
        var localAlong = KMath.Rotate(KMath.Conjugate(c.FieldOrientation), direction);
        var mass = EffectiveMass(c, point, direction);
        var blowEnergy = 0.5f * BlowMass(c, point, normal) * approach * approach;
        var energy = 0.5f * (c.BlowBehindProbe > 0f || c.BlowBehindField > 0f ? BlowMass(c, point, direction, c.BlowBehindProbe, c.BlowBehindField) : mass) * approach * approach; // only the approach across the face presses in (VoxelContact.Run)
        var drive = MathF.Max(0f, KMath.Dot(c.DriveVector, direction));

        // The field's face across the blow (the swept box first: thread 0 sums the lazy bricks' cells).
        if (g.Id == 0)
        {
            Reach(c, ref v.L, out var lo, out var hi, g);
            v.R.State[StateReach] = lo.X;
            v.R.State[StateReach + 1] = lo.Y;
            v.R.State[StateReach + 2] = lo.Z;
            v.R.State[StateReach + 3] = hi.X;
            v.R.State[StateReach + 4] = hi.Y;
            v.R.State[StateReach + 5] = hi.Z;
        }

        g.Barrier();
        var reachLo = new KVec3(v.R.State[StateReach], v.R.State[StateReach + 1], v.R.State[StateReach + 2]);
        var reachHi = new KVec3(v.R.State[StateReach + 3], v.R.State[StateReach + 4], v.R.State[StateReach + 5]);
        g.Barrier();
        if (c.Diag == 7)
        {
            return b;
        }
        var shape = PatchKernel.Shape(c.Hold.Field, reachLo, reachHi, localAlong, c.Hold.Bin);
        var bins = Math.Max(1, shape.BinCount);
        var counts = (shape.Nu + 1) * (shape.Nw + 1);
        if (bins > c.FrontCapacity || counts > c.CountCapacity)
        {
            (b.Kind, b.NeedBins, b.NeedCounts) = (Grow, bins, counts);
            return b;
        }

        var front = new PatchKernel.FrontViews<TI, TF, TB>
        {
            FieldMaterial = v.O.FieldMaterial,
            BrokenWas = v.H.BrokenWas,
            BrokenStamp = v.O.BrokenStamp,
            Front = v.P.Front,
            Material = v.P.FrontMaterial,
            Counts = v.P.Counts,
            KeyDepth = v.P.FrontKeyDepth,
            KeyCell = v.P.FrontKeyCell,
        };
        if (PatchKernel.Fill(shape, c.Hold.Field, c.Overlap.BrokenStamp, c.Patch.Shortcuts, ref front, g) != 0)
        {
            b.Kind = BadBin;
            return b;
        }

        if (c.Diag == 2)
        {
            return b;
        }

        // The rest of the blow, from the first touching sample.
        var qFirst = PoseQ(ref v.R, first);
        var rc = c;
        rc.Patch.Front = shape;
        rc.First = first;
        rc.FirstCount = count;
        rc.StampBase = c.StampBase + first;
        rc.Along = localAlong;
        rc.ContactOnProbe = KMath.Rotate(KMath.Conjugate(qFirst), KMath.Sub(localPoint, PoseT(ref v.R, first)));
        rc.FirstRotation = qFirst;
        if (c.EdgeOn != 0)
        {
            var d = KMath.Rotate(KMath.Conjugate(qFirst), localAlong);
            (rc.EdgeThin, rc.EdgeSide) = c.EdgeAxis switch
            {
                0 => (MathF.Abs(d.X), MathF.Abs(d.Y) + MathF.Abs(d.Z)),
                1 => (MathF.Abs(d.Y), MathF.Abs(d.X) + MathF.Abs(d.Z)),
                _ => (MathF.Abs(d.Z), MathF.Abs(d.X) + MathF.Abs(d.Y)),
            };
            if (c.EdgeThinOnly != 0 && !EdgeIsThin(c, ref v.O.ProbeMaterial, rc.ContactOnProbe))
            {
                (rc.EdgeThin, rc.EdgeSide) = (1f, 0f);
            }
        }

        rc.CutOn = 0;
        if (c.EdgeOn != 0 && c.EdgeCutAxis >= 0 && (c.EdgeThinOnly == 0 || rc.EdgeThin < 1f))
        {
            // EdgeSection.Lead and Resisted, the same arithmetic in the same order (VoxelContact's Run explains it).
            var axis = new KVec3(c.EdgeCutAxis == 0 ? 1f : 0f, c.EdgeCutAxis == 1 ? 1f : 0f, c.EdgeCutAxis == 2 ? 1f : 0f);
            var ahead = KMath.Dot(KMath.Rotate(KMath.Conjugate(qFirst), localAlong), axis);
            var lead = ahead * c.EdgeCutSign < 0f ? 0f : ahead * ahead;
            if (lead > 0f)
            {
                var way = KMath.Rotate(c.FieldOrientation, KMath.Rotate(qFirst, ahead < 0f ? KMath.Negate(axis) : axis));
                var alignment = -KMath.Dot(normal, way);
                var face = 1f - lead;
                var length = MathF.Sqrt((face * face) + (lead * lead) + (2f * face * lead * alignment));
                var into = ((face * approach) + (lead * (speed * MathF.Abs(ahead)))) / length;
                energy = 0.5f * (c.BlowBehindProbe > 0f || c.BlowBehindField > 0f ? BlowMass(c, point, direction, c.BlowBehindProbe, c.BlowBehindField) : mass) * into * into;
                rc.CutOn = 1;
                rc.CutLead = lead;
                rc.CutInto = into;
                rc.CutWay = KMath.Sub(KMath.Scale(normal, face / length), KMath.Scale(way, lead / length));
                rc.CutMass = EffectiveMass(c, point, rc.CutWay);
            }
        }

        rc.Energy = energy;
        rc.Drive = drive;
        rc.BlowEnergy = blowEnergy;
        rc.NormalMass = normalMass;
        rc.Approach = approach;
        rc.Mass = mass;
        rc.Speed = speed;
        rc.Normal = normal;
        rc.Direction = direction;
        rc.FaceProbe = faceProbe;
        rc.FaceField = faceField;
        var r = Run(rc, ref v, g);
        if (r.StoppedAt == first && r.HasImpulse != 0)
        {
            // The push across the face as Finish worked it out (the same product as VoxelContact's, not read back off the impulse: bit for bit).
            var j = rc.NormalMass * (1f + rc.Restitution) * rc.Approach;
            var friction = FrictionImpulse(c, point, normal, relative, j);
            r.Impulse = KMath.Add(r.Impulse, rc.CutOn != 0 && r.Left < rc.Energy ? KMath.Scale(friction, 1f - rc.CutLead) : friction);
        }

        b.Kind = Struck;
        b.Direction = direction;
        b.Approach = approach;
        b.Energy = energy;
        b.BlowEnergy = blowEnergy;
        b.Run = r;
        if (r.HasImpulse != 0)
        {
            Push(c, ref b, point, r.Impulse);
        }

        if (r.HasShift != 0)
        {
            Move(c, ref b, r.Shift);
        }

        return b;
    }

    /// <summary>The overlaps at scan sample <paramref name="k"/> (the group's), counted into the scan's profile.</summary>
    private static int ScanOverlaps<TI, TF, TB, TV, TU, TE, TG>(in Consts c, ref Views<TI, TF, TB, TV, TU, TE> v, ref BlowResult b, int k, TG g)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TE : struct, IKView<int>
        where TG : struct, IKGroup
    {
        if (c.Overlap.CellCount == 0)
        {
            return 0;
        }

        var sample = new OverlapKernel.Sample { Q = PoseQ(ref v.R, k), T = PoseT(ref v.R, k), K = k, Stamp = c.StampBase + k };
        var found = OverlapKernel.Run(c.Overlap, sample, ref v.O, g);
        b.ScanCleared += found.Cleared;
        b.ScanTested += found.Tested;
        return found.Count;
    }

    /// <summary>The two bodies' effective mass for a push along <paramref name="direction"/> at <paramref name="point"/> (0 if neither can move;
    /// VoxelContact's EffectiveMass).</summary>
    private static float EffectiveMass(in Consts c, KVec3 point, KVec3 direction)
    {
        var inverse = c.ProbeBody.InverseMass(point, direction) + c.FieldBody.InverseMass(point, direction);
        return inverse > 1e-12f ? 1f / inverse : 0f;
    }

    /// <summary>As <see cref="EffectiveMass"/>, with the mass joined behind each side added to that side (VoxelContact's BlowMass).</summary>
    private static float BlowMass(in Consts c, KVec3 point, KVec3 direction, float extraProbe = 0f, float extraField = 0f)
    {
        var inverse = Side(c.ProbeBody.InverseMass(point, direction), c.ProbeBody.Behind + extraProbe) + Side(c.FieldBody.InverseMass(point, direction), c.FieldBody.Behind + extraField);
        return inverse > 1e-12f ? 1f / inverse : 0f;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Side(float inverse, float behind) => inverse <= 1e-12f ? 0f : 1f / ((1f / inverse) + behind);

    /// <summary>The Coulomb friction on the probe where the face held at the first touch (VoxelContact.FrictionImpulse): against the slip across the face, as much as stops
    /// it, but no more than the friction coefficient times the push across the face.</summary>
    private static KVec3 FrictionImpulse(in Consts c, KVec3 point, KVec3 normal, KVec3 relative, float normalImpulse)
    {
        var slip = KMath.Add(relative, KMath.Scale(normal, -KMath.Dot(relative, normal)));
        var slipSpeed = KMath.Length(slip.X, slip.Y, slip.Z);
        if (slipSpeed <= 1e-6f || normalImpulse <= 0f)
        {
            return new KVec3(0f, 0f, 0f);
        }

        var across = KMath.Divide(slip, slipSpeed);
        var stop = EffectiveMass(c, point, across) * slipSpeed;
        return KMath.Scale(across, -MathF.Min(stop, c.Friction * normalImpulse));
    }

    /// <summary>The impulse on the probe at <paramref name="point"/> and its opposite on the field (VoxelContact's Push; a kinematic body takes none).</summary>
    private static void Push(in Consts c, ref BlowResult b, KVec3 point, KVec3 impulse)
    {
        if (c.ProbeBody.Kinematic == 0)
        {
            b.PushProbe = 1;
            b.ProbeImpulse = impulse;
            b.ProbeAngular = KMath.Cross(KMath.Sub(point, c.ProbeBody.Position), impulse);
        }

        if (c.FieldBody.Kinematic == 0)
        {
            var opposite = KMath.Negate(impulse);
            b.PushField = 1;
            b.FieldImpulse = opposite;
            b.FieldAngular = KMath.Cross(KMath.Sub(point, c.FieldBody.Position), opposite);
        }
    }

    /// <summary>Moves the lighter movable body by <paramref name="shift"/> (the probe; the field by the opposite). VoxelContact's MoveApart.</summary>
    private static void Move(in Consts c, ref BlowResult b, KVec3 shift)
    {
        if (c.ProbeBody.Kinematic == 0 && (c.FieldBody.Kinematic != 0 || c.ProbeBody.Mass <= c.FieldBody.Mass))
        {
            b.MoveProbe = 1;
            b.ProbeShift = shift;
        }
        else if (c.FieldBody.Kinematic == 0)
        {
            b.MoveField = 1;
            b.FieldShift = KMath.Negate(shift);
        }
    }

    /// <summary>The swept box (field frame): the CPU's part (<see cref="Consts.ReachLo"/>, <see cref="Consts.ReachHi"/>) with the lazy bricks' cells
    /// added, each over the four poses and widened by the bow (VoxelContact's EnsureReach, the same sums in the same order).</summary>
    private static void Reach<TI, TV, TG>(in Consts c, ref ReachViews<TI, TV> v, out KVec3 lo, out KVec3 hi, TG g)
        where TI : struct, IKView<int>
        where TV : struct, IKView<KVec3>
        where TG : struct, IKGroup
    {
        (lo, hi) = (c.ReachLo, c.ReachHi);
        var bow = new KVec3(c.LazyBow, c.LazyBow, c.LazyBow);
        var path = new KPath4 { Q0 = c.LazyQ0, T0 = c.LazyT0, Q1 = c.LazyQ1, T1 = c.LazyT1, Q2 = c.LazyQ2, T2 = c.LazyT2, Q3 = c.LazyQ3, T3 = c.LazyT3 };
        for (var j = 0; j < c.LazyCount; j++)
        {
            var start = v.Start[j];
            var end = start + v.Count[j];
            if (end > start && g.CellReach(path, c.LazyBow, ref v.Center.At(start), end - start, ref lo, ref hi))
            {
                continue; // eight cells at a time, the same bits as below
            }

            for (var i = start; i < end; i++)
            {
                var centre = v.Center[i];
                var p0 = KMath.RotateAdd(c.LazyQ0, centre, c.LazyT0);
                var p1 = KMath.RotateAdd(c.LazyQ1, centre, c.LazyT1);
                var p2 = KMath.RotateAdd(c.LazyQ2, centre, c.LazyT2);
                var p3 = KMath.RotateAdd(c.LazyQ3, centre, c.LazyT3);
                var low = KMath.Min(KMath.Min(p0, p1), KMath.Min(p2, p3));
                var high = KMath.Max(KMath.Max(p0, p1), KMath.Max(p2, p3));
                lo = KMath.Min(lo, KMath.Sub(low, bow));
                hi = KMath.Max(hi, KMath.Add(high, bow));
            }
        }
    }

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
                var tOverlap = g.Clock();
                count = OverlapKernel.Run(c.Overlap, sample, ref v.O, g).Count;
                r.CycOverlap += g.Clock() - tOverlap;
            }

            if (count == 0)
            {
                continue;
            }

            r.RunSamples++;
            hold.Count = count;
            var tGive = g.Clock();
            if (g.Id == 0)
            {
                v.R.State[StateGive] = HoldKernel.Give(hold, ref v.H);
            }

            g.Barrier();
            var give = v.R.State[StateGive];
            g.Barrier();
            r.CycGive += g.Clock() - tGive;
            var patchSample = new PatchKernel.PatchSample
            {
                Q = PoseQ(ref v.R, k),
                T = PoseT(ref v.R, k),
                Stamp = c.StampBase + (k - c.First),
                Give = give,
                LeadMark = c.LeadMarkBase + (k - c.First),
            };
            var tPatch = g.Clock();
            var bins = PatchKernel.Patch(c.Patch, patchSample, ref v.P, g);
            r.CycPatch += g.Clock() - tPatch;
            if (c.Diag == 3)
            {
                return r;
            }

            var tStep = g.Clock();
            if (g.Id == 0)
            {
                var stop = Step(c, ref v, ref r, ref hold, k, count, give, bins, ref binMark, ref cutMark, ref heldGive);
                v.R.State[StateStop] = stop ? 1f : 0f;
            }

            g.Barrier();
            var stopped = v.R.State[StateStop] != 0f;
            g.Barrier();
            r.CycStep += g.Clock() - tStep;
            if (stopped)
            {
                break;
            }
        }

        var tFinish = g.Clock();
        var pushOut = 0f;
        if (g.Id == 0)
        {
            v.R.State[StateStoppedAt] = r.StoppedAt; // only thread 0 ran the steps: the others learn where the blow stopped here
        }

        g.Barrier();
        var stoppedAt = (int)v.R.State[StateStoppedAt];
        g.Barrier();
        if (stoppedAt is >= 0 and <= 1 && c.Separate != 0)
        {
            // Stopped at the first sample (or the one before it): the probe is pushed out of the field by whole samples.
            pushOut = PushOutDepth(c, ref v, KMath.Rotate(KMath.Conjugate(c.FieldOrientation), c.Normal), g);
        }

        if (g.Id == 0)
        {
            Finish(c, ref v, ref r, pushOut);
        }

        g.Barrier();
        r.CycFinish += g.Clock() - tFinish;
        var tCrush = g.Clock();
        if (g.Id == 0 && r.HeldCount >= 0 && c.PressBeneath != 0)
        {
            CrushBeneath(c, ref v, ref r, r.HeldCount, heldGive, r.HeldForce, c.BlowEnergy, cutMark);
        }

        g.Barrier();
        r.CycCrush += g.Clock() - tCrush;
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
        var edgeScale = 1f;
        if (c.EdgeOn != 0)
        {
            // An edge cell touches only the wedge's share of its face (VoxelContact's Run): the area, and strength × area, shrink with it.
            edgeScale = EdgeScaleOf(c, give);
            (probeHold, fieldHold, patchArea) = (probeHold * edgeScale, fieldHold * edgeScale, patchArea * edgeScale);
        }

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
            through = MathF.Max(probeThrough, fieldThrough * edgeScale);
        }
        else
        {
            // The field is parted at the wedge's share of the work; the edge's own cells are lost whole and cost their whole volume (VoxelContact's Run).
            through = HoldKernel.Resistance(hold, ref v.H, c.Along, probeYields, binMark++) * (probeYields ? 1f : edgeScale);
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

    /// <summary>Whether the probe is at most one cell thick along the edge's thin axis at the contact point (EdgeSection.IsThin, the same cells).</summary>
    private static bool EdgeIsThin<TB>(in Consts c, ref TB material, KVec3 at)
        where TB : struct, IKView<byte>
    {
        var cell = c.Probe.CellAt(at);
        if (cell < 0)
        {
            return false;
        }

        var slab = c.Probe.Dx * c.Probe.Dy;
        var count = c.EdgeAxis == 0 ? c.Probe.Dx : c.EdgeAxis == 1 ? c.Probe.Dy : c.Probe.Dz;
        var stride = c.EdgeAxis == 0 ? 1 : c.EdgeAxis == 1 ? c.Probe.Dx : slab;
        var position = c.EdgeAxis == 0 ? cell % c.Probe.Dx : c.EdgeAxis == 1 ? cell / c.Probe.Dx % c.Probe.Dy : cell / slab;
        var filled = 0;
        for (var i = 0; i < count; i++)
        {
            filled += material[cell + ((i - position) * stride)] != 0 ? 1 : 0;
        }

        return filled <= 1;
    }

    /// <summary>The fraction of an edge cell's area touching at this give (EdgeSection.Scale, the same arithmetic).</summary>
    private static float EdgeScaleOf(in Consts c, float give)
    {
        var fill = MathF.Min(1f, 2f * ((give * c.EdgeTan) + c.EdgeRadius) / c.EdgeCell);
        return MathF.Min(1f, c.EdgeThin + (fill * c.EdgeSide));
    }

    /// <summary>After the samples (thread 0): the push and separation (<paramref name="pushOut"/>: how far the group found the probe must move out, when it stopped at its first sample).</summary>
    private static void Finish<TI, TF, TB, TV, TU, TE>(in Consts c, ref Views<TI, TF, TB, TV, TU, TE> v, ref Result r, float pushOut)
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
            // An edge that went in stops along the way the cut resisted it (VoxelContact's Run).
            r.Impulse = c.CutOn != 0 && r.Left < c.Energy ? KMath.Scale(c.CutWay, c.CutMass * (1f + c.Restitution) * c.CutInto) : KMath.Scale(c.Normal, j);
            r.HasImpulse = 1;
            if (c.Separate != 0)
            {
                r.Shift = Separation(c, ref v, c.ContactOnProbe, c.Normal, Math.Max(0, r.StoppedAt - 1), pushOut);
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
    public static KVec3 Separation<TI, TF, TB, TV, TU, TE>(in Consts c, ref Views<TI, TF, TB, TV, TU, TE> v, KVec3 onProbe, KVec3 normal, int k, float pushOut)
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

        return KMath.Scale(normal, pushOut); // at sample 0 there is no earlier place to go back to: the group's PushOutDepth
    }

    /// <summary>
    /// How far [m] the probe, as it is at the last sample, must move out along <paramref name="localNormal"/> (field frame) to touch no filled field
    /// cell (cells broken this sweep still count), in whole samples, up to MaxPushOut (VoxelContact's PushOutDepth).
    /// </summary>
    public static float PushOutDepth<TI, TF, TB, TV, TU, TE, TG>(in Consts c, ref Views<TI, TF, TB, TV, TU, TE> v, KVec3 localNormal, TG g)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TE : struct, IKView<int>
        where TG : struct, IKGroup
    {
        // The group's: every thread calls it with the same arguments and gets the same depth. Each filled cell's place (by slot, not compacted: which
        // cell touches does not matter, only whether any does), then for each push the cells that touch, summed over the group.
        var rotation = PoseQ(ref v.R, c.Samples);
        var translation = PoseT(ref v.R, c.Samples);
        var cells = c.Overlap.CellCount;
        for (var i = g.Id; i < cells; i += g.Size)
        {
            if (v.O.ProbeMaterial[v.O.CellIndex[i]] != 0)
            {
                var p = KMath.RotateAdd(rotation, v.O.CellCenter[i], translation);
                v.R.PushPoints[3 * i] = p.X;
                v.R.PushPoints[(3 * i) + 1] = p.Y;
                v.R.PushPoints[(3 * i) + 2] = p.Z;
            }
        }

        g.Barrier();
        for (var n = 1; n <= c.MaxPushOut; n++)
        {
            if (AnyTouches(c, ref v, localNormal, n * c.SampleSpacing, g) == 0)
            {
                // The overlap ends inside the last sample: halve the step down to the depth where they part (VoxelContact.PushOutRefine).
                var clear = n * c.SampleSpacing;
                var touching = (n - 1) * c.SampleSpacing;
                for (var h = 0; h < (c.Loose != 0 ? VoxelContact.PushOutRefine : 0); h++)
                {
                    var middle = 0.5f * (touching + clear);
                    if (AnyTouches(c, ref v, localNormal, middle, g) != 0)
                    {
                        touching = middle;
                    }
                    else
                    {
                        clear = middle;
                    }
                }

                return clear;
            }
        }

        return c.MaxPushOut * c.SampleSpacing;
    }

    /// <summary>The group's: how many threads found a probe cell (at <see cref="PushOutDepth"/>'s points) moved out by <paramref name="depth"/> along <paramref name="localNormal"/> touching a filled field cell (or one broken this sweep).</summary>
    private static int AnyTouches<TI, TF, TB, TV, TU, TE, TG>(in Consts c, ref Views<TI, TF, TB, TV, TU, TE> v, KVec3 localNormal, float depth, TG g)
        where TI : struct, IKView<int>
        where TF : struct, IKView<float>
        where TB : struct, IKView<byte>
        where TV : struct, IKView<KVec3>
        where TU : struct, IKView<ulong>
        where TE : struct, IKView<int>
        where TG : struct, IKGroup
    {
        var field = c.Overlap.Field;
        var cells = c.Overlap.CellCount;
        var offset = KMath.Scale(localNormal, depth);
        var touches = 0;
        for (var i = g.Id; i < cells && touches == 0; i += g.Size)
        {
            if (v.O.ProbeMaterial[v.O.CellIndex[i]] == 0)
            {
                continue;
            }

            var p = new KVec3(v.R.PushPoints[3 * i] + offset.X, v.R.PushPoints[(3 * i) + 1] + offset.Y, v.R.PushPoints[(3 * i) + 2] + offset.Z);
            var cell = field.CellAt(p);
            touches = cell >= 0 && (v.O.FieldMaterial[cell] != 0 || v.O.BrokenStamp[cell] == c.Overlap.BrokenStamp) ? 1 : 0;
        }

        g.ExclusiveSum(touches, out var any);
        return any;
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
