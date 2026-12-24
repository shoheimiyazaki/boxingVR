using System.Numerics;
using System.Runtime.CompilerServices;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels.Kernels;

namespace Aigis.Physics.Voxels;

/// <summary>What one <see cref="VoxelContact.Resolve"/> did.</summary>
/// <param name="Touched">Whether the two bodies' voxels met during the step.</param>
/// <param name="A">The first body passed.</param>
/// <param name="B">The second body passed.</param>
/// <param name="RemovedA">Cells of <paramref name="A"/> crushed or cut away (its grid-local centres, before any snap).</param>
/// <param name="RemovedB">Cells of <paramref name="B"/> crushed or cut away.</param>
/// <param name="Point">Where they met (world).</param>
/// <param name="Normal">The face of <paramref name="B"/> they met at, pointing out of B toward A (world, unit).</param>
/// <param name="Direction">How A moved relative to B at the contact (world, unit): the way a cut runs.</param>
/// <param name="Pressure">The highest contact pressure the blow reached [Pa] (energy over give, over the area touching).</param>
/// <param name="Force">The highest contact force [N] (capped by the softer side's yield strength over the area).</param>
/// <param name="EnergySpent">Kinetic energy spent breaking cells [J].</param>
/// <param name="Stopped">Whether the blow was stopped (the bodies bounced or came to rest against each other) rather
/// than cutting on through.</param>
/// <param name="SnappedA">If <paramref name="A"/> snapped under the blow, the piece that broke off.</param>
/// <param name="SnappedB">If <paramref name="B"/> snapped, the piece that broke off.</param>
/// <param name="ImpulseOnB">The impulse [N·s] the contact gave <paramref name="B"/> at <paramref name="Point"/> (A got the
/// opposite): how hard the blow knocked it.</param>
/// <param name="CrushedA">Cells of <paramref name="A"/> crushed BENEATH a face that held (the pressure passed on under it; see
/// <see cref="VoxelContact"/>), null if none. Not among <paramref name="RemovedA"/>: nothing flew off, the face dented in.</param>
/// <param name="CrushedB">The same for <paramref name="B"/>.</param>
/// <param name="FaceA">The material of <paramref name="A"/>'s face where the two met (the commonest over the contact patch; 0 if unknown).</param>
/// <param name="FaceB">The same for <paramref name="B"/>.</param>
/// <param name="ApproachSpeed">How fast the two came together along the face at first contact [m/s] (0 if resting, sliding or parting).</param>
/// <param name="BentA">Where the blow bent <paramref name="A"/> past its bone's strength, if it is a beam of load-bearing cells (<see cref="VoxelBody.BeamAxis"/>: a limb). Not split: the caller breaks it.</param>
/// <param name="BentB">The same for <paramref name="B"/>.</param>
/// <param name="PassedForce">The whole blow's force [N] (the mass behind included) that the contact passed on: what pressed beneath a face that held, and what bends a limb.</param>
public sealed record VoxelContactResult(
    bool Touched, VoxelBody A, VoxelBody B, IReadOnlyList<RemovedVoxel> RemovedA, IReadOnlyList<RemovedVoxel> RemovedB,
    Vector3 Point, Vector3 Normal, Vector3 Direction, float Pressure, float Force, float EnergySpent, bool Stopped,
    VoxelBody? SnappedA, VoxelBody? SnappedB, Vector3 ImpulseOnB = default,
    IReadOnlyList<RemovedVoxel>? CrushedA = null, IReadOnlyList<RemovedVoxel>? CrushedB = null, byte FaceA = 0, byte FaceB = 0, float ApproachSpeed = 0f,
    VoxelBreak? BentA = null, VoxelBreak? BentB = null, float PassedForce = 0f)
{
    /// <summary>Where the blow bent a beam of load-bearing cells (<see cref="VoxelBody.BeamAxis"/>: a limb's bone) past its strength, if it did.</summary>
    public VoxelBreak? BentFor(VoxelBody body) => body == A ? BentA : body == B ? BentB : null;

    /// <summary>The cells <paramref name="body"/> lost (empty if it is neither side).</summary>
    public IReadOnlyList<RemovedVoxel> RemovedFor(VoxelBody body) => body == A ? RemovedA : body == B ? RemovedB : [];

    /// <summary>The cells crushed beneath <paramref name="body"/>'s face (empty if none, or it is neither side).</summary>
    public IReadOnlyList<RemovedVoxel> CrushedFor(VoxelBody body) => (body == A ? CrushedA : body == B ? CrushedB : null) ?? [];

    /// <summary>Whether the contact broke nothing on either side (nothing cut, crushed or snapped): a plain bump.</summary>
    public bool BrokeNothing => RemovedA.Count == 0 && RemovedB.Count == 0 && (CrushedA?.Count ?? 0) == 0 && (CrushedB?.Count ?? 0) == 0
        && SnappedA is null && SnappedB is null && BentA is null && BentB is null;

    /// <summary>The piece that snapped off <paramref name="body"/>, if any.</summary>
    public VoxelBody? SnappedFor(VoxelBody body) => body == A ? SnappedA : body == B ? SnappedB : null;

    internal static VoxelContactResult Miss(VoxelBody a, VoxelBody b) =>
        new(false, a, b, [], [], Vector3.Zero, Vector3.Zero, Vector3.Zero, 0f, 0f, 0f, false, null, null);
}

/// <summary>
/// Collision between two voxel bodies, and what it breaks. Nothing here knows what a sword or an arm is: whether a cell
/// breaks follows only from the shape of what touches (how concentrated the blow is) and the materials.
/// <para>
/// <b>The model.</b> Over one physics step the solver sweeps one body's cells through the other's grid (relative motion,
/// finely sampled so a fast blade cannot pass through). At first contact the blow carries the kinetic energy
/// <c>E = ½ m v²</c> of the two bodies' relative motion at the contact (m = their effective mass there, rotation
/// included). It is stopped over the two materials' give δ, so it pushes with force <c>F = E / δ</c>, spread over the area
/// <c>A</c> the two touch once the contact has given way by δ (the area projected across the blow). The pressure is
/// <c>p = F / A</c>:
/// </para>
/// <list type="bullet">
/// <item>An edge or a point touches little, so the same blow makes a high pressure; the flat of a blade touches much, so a low one.</item>
/// <item>If <c>p</c> is above a side's <see cref="VoxelMechanics.Strength"/>, that side yields: its cells in the way are
/// crushed or cut away as the blow advances, and every metre it advances costs <c>strength × area</c> of the energy
/// (plastic work). The pressure at the contact can never be much more than the softer side's strength (it flows first),
/// so only the softer side breaks — iron cuts wood, wood never cuts iron — unless the two are about as strong (both yield).</item>
/// <item>As the blow goes in, the area changes with the shape (a wedge widens, a spike does not) and the energy runs down,
/// so the pressure falls; when it drops below the strength of what is in the way (or the blow hits something stronger,
/// a bone), the blow stops there.</item>
/// <item>A stopped blow is an ordinary inelastic collision: the approach speed along the face is taken out (shared by
/// momentum), and the lighter body is set back to where the blow stopped. A blow that cut on loses only the speed it spent.</item>
/// <item><b>Beneath a face that held</b> (2026-11-12): a blow stopped at the field's face still presses on what lies under it.
/// The force spreads out with depth (a 45 degree cone: over <c>pi (r0 + d)^2</c> at depth d, r0 the radius of the patch), and
/// the field gives way only within the blow's give, so only the cells within the give behind the face feel it. Those weaker
/// than the stress there are crushed (each costs <c>strength x cell volume</c> of the blow's energy) and the cell in front of
/// each is pushed in over it (<see cref="VoxelGrid.Shift"/>). A layer harder than the face (a skull under the scalp) stops it:
/// it bears the load as a plate and spreads it sideways. So a padded fist that cannot break skin still crushes the flesh
/// under it and leaves a dent. The face that held is worn by each such blow (its material's <see cref="VoxelMechanics.Wear"/>,
/// by the square of the pressure over its strength): it reddens blow by blow and tears in the end. Only the field (the coarser grid, the body struck) is crushed this way; the probe (a blade,
/// a glove, a club) is taken as solid behind its face.</item>
/// </list>
/// <para>
/// <b>Snapping.</b> A body made of materials with a <see cref="VoxelMechanics.Tensile"/> strength (a weapon, not a body
/// part) is also checked as a beam: the contact force and the body's own inertia bend it, and the bending stress at
/// every cross-section along its length is read from the cells of that section (<see cref="VoxelBending"/>). Where it
/// exceeds the tensile strength, the body breaks in two there (<see cref="VoxelBody.SplitAt"/>).
/// </para>
/// Call it after a <see cref="PhysicsWorld.Step(float)"/> with both bodies' states from before that step. The two bodies
/// should not also collide in the physics engine (<see cref="PhysicsWorld.SetPairCollisionEnabled"/>): their boxes would
/// keep the voxels from ever meeting. Deterministic: no randomness, every loop in index order.
/// </summary>
public static class VoxelContact
{
    /// <summary>How much more than the softer side's strength the contact pressure can reach (both sides yield only when
    /// they are about this close in strength).</summary>
    public const float FlowMargin = 1.25f;

    /// <summary>How much a cell crushed beneath a face that held stains its neighbours (a bruise showing through the skin: far
    /// fainter than the blood of a cell broken open, so that the redness of a battered face builds up blow by blow).</summary>
    public const float BruiseStain = 0.03f;

    /// <summary>Bounce of a stopped blow (0 = dead stop).</summary>
    public const float Restitution = 0.1f;

    /// <summary>The sweep's sample spacing as a fraction of the smaller cell (default 0.5: half a cell). A coarser value (1.0) halves the samples but lets a thin blade step over more of a cell; it also scales the push-out distance. For measuring only: set before bodies are stepped.
    /// Held per async flow (<see cref="AsyncLocal{T}"/>): a change is seen by the code that made it and by the threads and tasks it starts afterwards, never by matches or tests already running elsewhere.</summary>
    public static float SampleSpacingScale
    {
        get => _sampleSpacingScale.Value ?? DefaultSampleSpacingScale;
        set => _sampleSpacingScale.Value = value;
    }

    /// <summary>掃きの標本の間隔を何のセルで決めるか（<see cref="SampleSpacingBase"/>）。</summary>
    public enum SampleBasis
    {
        /// <summary>掃く側（probe）と掃かれる側（field）の細かい方のセル（今まで通り。刃 3.5 mm なら刃のセルの半分 = 1.75 mm 刻み）。</summary>
        Min,

        /// <summary>
        /// 掃かれる側（field）のセル。重なりは「probe のセルの中心が field の埋まったセルに入るか」で調べるので、1 標本で動く量が field のセルより小さければ、
        /// どの field のセルも飛び越せない（刃 3.5 mm を胴 16.4 mm へ掃くなら 8.2 mm 刻み）。顔の層のように細かくても field になる格子があるので、
        /// 粗い方でなく必ず field のセルで決める。押し戻しの刻み（<c>_sample</c>）は変えない。
        /// </summary>
        Field,
    }

    /// <summary>
    /// 2026-12-01（docs/plans/WEAPON_FRAME_BUDGET_PLAN.md 案 2）: 標本の数を決める間隔の基準（<see cref="SampleBasis"/>）。既定は <see cref="SampleBasis.Min"/>（今まで通り）。
    /// 非同期の流れごと（<see cref="SampleSpacingScale"/> と同じ）。
    /// </summary>
    public static SampleBasis SampleSpacingBase
    {
        get => _sampleSpacingBase.Value ?? SampleBasis.Min;
        set => _sampleSpacingBase.Value = value;
    }

    private static readonly AsyncLocal<SampleBasis?> _sampleSpacingBase = new();

    /// <summary>
    /// 2026-11-29: 答えを変えない近道（距離場で塊を飛ばす・場の面に掛からない塊を飛ばす）を使わず、候補のセルを全部調べる参照の道にする（テストが、近道ありと
    /// なしで同じ試合がビット単位で同じになることを確かめる）。非同期の流れごと（<see cref="SampleSpacingScale"/> と同じ）。
    /// </summary>
    public static bool ReferencePath
    {
        get => _referencePath.Value;
        set => _referencePath.Value = value;
    }

    private static readonly AsyncLocal<bool> _referencePath = new();

    /// <summary>What <see cref="KernelCapture"/> is handed: one sweep's constants and views just before <see cref="RunKernel.Blow"/> runs on them.</summary>
    public delegate void RunKernelCapture(in RunKernel.Consts consts,
        in RunKernel.Views<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>, Vector3KView, ArrayKView<ulong>, GrowKView<int>> views);

    /// <summary>
    /// 2026-11-29（段 A-4、テストの道）: 掃きのカーネル（段 A-5 から掃きの全部: <see cref="RunKernel.Blow"/>）を CPU で回す直前に、その定数と口を渡す（null なら何もしない）。
    /// 触れない掃き（場の格子に候補のセルがある掃きの全部）と、バッファを広げて回し直す前の回（<see cref="RunKernel.Grow"/>）でも呼ばれる。
    /// GPU のテストが本物の試合の打撃を写し取り、同じ入力を CUDA で回して CPU とビット単位で比べる。非同期の流れごと（<see cref="ReferencePath"/> と同じ）。
    /// </summary>
    public static RunKernelCapture? KernelCapture
    {
        get => _kernelCapture.Value;
        set => _kernelCapture.Value = value;
    }

    private static readonly AsyncLocal<RunKernelCapture?> _kernelCapture = new();

    /// <summary>既定の標本の間隔（セルの半分。2026-11-25 に 1 セルを試し、刃の切れ味は保ったが、拳・肘・蹴り・踏みつけの 8 つのテストが崩れたので 0.5 のまま: docs/PERFORMANCE.md §7）。</summary>
    private const float DefaultSampleSpacingScale = 0.5f;

    /// <summary>
    /// 最初の接触を探す走査の間引き（1 = すべての標本を見る。既定は <see cref="DefaultScanStride"/>）。簡素化の測定用（docs/PERFORMANCE.md §7）: k なら k 標本おきに見て、触れたら戻って最初を探す。
    /// 非同期の流れごと（<see cref="SampleSpacingScale"/> と同じ）。
    /// </summary>
    public static int ScanStride
    {
        get => _scanStride.Value ?? DefaultScanStride;
        set => _scanStride.Value = Math.Max(1, value);
    }

    private static readonly AsyncLocal<int?> _scanStride = new();

    /// <summary>既定の走査の間引き（1 = 間引かない。2026-11-25: 刃の切れ味の境目は 64 でも保ったが、16 では細い所を通り抜ける接触を見落として刀・爪の 3 つのテストが、
    /// 2 でも脚の 1 つのテストが崩れた。効きは 6 人の物理で数 % なので入れない: docs/PERFORMANCE.md §7）。</summary>
    private const int DefaultScanStride = 1;
    private static readonly AsyncLocal<float?> _sampleSpacingScale = new();

    /// <summary>Most samples of the sweep in one step.</summary>
    private const int MaxSamples = 400;

    /// <summary>Most samples the give looks ahead.</summary>
    private const int MaxLookahead = 48;

    /// <summary>Most samples an overlap left from before the step is pushed out by in one step (beyond that, the rest on the
    /// next steps). A smaller cap leaves a blade overlapping over several steps, where it drags instead of cutting
    /// (measured: a kesa through the chest cut 6 cells at 16, 17 at 64).</summary>
    private const int MaxPushOut = 64;

    /// <summary>
    /// How many halvings the push-out depth is refined by inside the last sample (to 1/2^this of a sample). Pushing out by whole samples lifted
    /// a resting body by up to a sample (half a cell: 3.5 mm for a plate) when it overlapped by the 0.2 mm gravity sinks it in one step, so
    /// it fell that far again each step: the lift added m g h every step, and the landings off its centre set plates, cups and broken
    /// blades spinning and climbing off the table (2026-12-19). 4 halvings leave at most 1/16 of a sample (0.2 mm for a plate).
    /// </summary>
    internal const int PushOutRefine = 4;

    /// <summary>
    /// Moves the contact point <paramref name="point"/> riding on body <paramref name="id"/> by <paramref name="shift"/>, sharing the move between
    /// the body's travel and its turn as its mass and its inertia take a push there (the position step of an impulse solver: a pseudo-impulse P
    /// along the shift, the body moves P/m and turns I⁻¹(r × P), the point moves by the whole shift to first order). A body leaning on one edge is
    /// turned back level instead of being lifted clear: lifting its centre by the depth its lowest edge sank added m g h every step, so a cup
    /// lying on a table, a plate or a broken blade rocked higher and higher until it spun and climbed off (2026-12-19, the user's report).
    /// </summary>
    internal static void MoveApart(PhysicsWorld world, int id, Vector3 shift, Vector3 point, bool turns)
    {
        var distance = shift.Length();
        if (distance <= 0f)
        {
            return;
        }

        if (!turns)
        {
            // A pair with a jointed body (a ragdoll's part, a worn or held object) is held where it is by its joints, not by its own mass and
            // inertia alone: turning it as if it were free wedged elbows and fists into what they hit (no elbow landed). It is moved apart as
            // before (docs/DEBT.md「ボクセルの接触の摩擦」).
            world.TranslateBody(id, shift);
            return;
        }

        var state = world.GetState(id);
        var along = shift / distance;
        var lever = point - state.Position;
        var inertia = Vector3.Max(world.GetLocalInertiaDiagonal(id), new Vector3(1e-12f));
        var conjugate = Quaternion.Conjugate(state.Orientation);
        var turnPerPush = Vector3.Transform(Vector3.Transform(Vector3.Cross(lever, along), conjugate) / inertia, state.Orientation);
        var inverseMass = 1f / world.GetMass(id);
        var inverse = inverseMass + Vector3.Dot(Vector3.Cross(turnPerPush, lever), along);
        var push = distance / inverse;
        var angle = turnPerPush * push;
        var turnAngle = angle.Length();
        var turn = turnAngle > 1e-9f ? Quaternion.CreateFromAxisAngle(angle / turnAngle, turnAngle) : Quaternion.Identity;
        world.MoveBody(id, along * (push * inverseMass), turn);
    }

    /// <summary>
    /// One pair for <see cref="ResolveFirst"/>: the arguments of <see cref="Resolve"/>.
    /// </summary>
    public readonly record struct Pair(VoxelBody A, BodyState ABefore, VoxelBody B, BodyState BBefore, Vector3 DriveA = default, Vector3 DriveB = default,
        float MassBehindA = 0f, float MassBehindB = 0f, bool PressBeneath = true, float SpacingFactor = 1f, float BlowBehindA = 0f, bool WholeCellEdge = false,
        Grip? GripA = null, Grip? GripB = null);

    /// <summary>A hand holding a body: where (world) and the mass [kg] joined at the grip (the arm and body's effective mass at that point; see <see cref="BeamHold"/>). The body's snapping counts it.</summary>
    public readonly record struct Grip(Vector3 WorldPoint, float Mass);

    /// <summary>
    /// Resolves the pairs from <paramref name="from"/> on, in order, and stops at the first that touches (docs/plans/GPU_VOXEL_PLAN.md §7 段 A-5 の 4):
    /// its index and result, or (−1, null) when none did. A pair that does not touch has no effect (no cell, body or impulse changes: only caches and
    /// marks), so the caller does what follows a touch (its own bookkeeping, which may change the bodies, their masses and how the rest of its pairs
    /// are made) and goes on from the next pair; the touches then come in the same order as resolving every pair one by one. The caller sorts out
    /// the pairs whose grids stay apart first (<see cref="MayTouch"/>: it reads only the bodies' states, which no miss changes).
    /// <para>On the CPU this is the pairs one after another. The GPU path (段 B) runs the same list in one submission and comes back at the first touch;
    /// <paramref name="from"/> lets it go on in the same list (today's callers rebuild the rest after a touch and pass 0).</para>
    /// </summary>
    public static (int Index, VoxelContactResult? Result) ResolveFirst(List<Pair> pairs, int from)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        if (Device is { } device && !ReferencePath && from < pairs.Count)
        {
            return ResolveFirstOn(device, pairs, from);
        }

        for (var p = from; p < pairs.Count; p++)
        {
            if (ResolveTouch(pairs[p]) is { } hit)
            {
                return (p, hit);
            }
        }

        return (-1, null);
    }

    /// <summary>
    /// 2026-11-29（段 B-2）: <see cref="ResolveFirst"/> の組の列を解く装置（GPU: Aigis.Compute。null なら CPU）。同じカーネル（<see cref="PairKernel"/>）を
    /// 装置の上で 1 回の送信で回す。非同期の流れごと（<see cref="ReferencePath"/> と同じ。参照の道では使わない）。
    /// </summary>
    public static IContactDevice? Device
    {
        get => _device.Value;
        set => _device.Value = value;
    }

    private static readonly AsyncLocal<IContactDevice?> _device = new();

    [ThreadStatic]
    private static List<Opened>? _openedScratch;

    [ThreadStatic]
    private static List<ContactPairInput>? _deviceInputScratch;

    [ThreadStatic]
    private static float[]? _devicePoses;

    /// <summary>
    /// <see cref="ResolveFirst"/> on a contact device: every pair's sweep made on the CPU (the poses, the far test), the list run on the device up to the
    /// first pair that does not miss, and that pair finished on the CPU as <see cref="Resolve"/> finishes it (the grids' bookkeeping from the device's
    /// cell edits, the impulses, the masses, what snaps and bends). A blow that ran past the device's buffer of edits is resolved again on the CPU
    /// (the device left the CPU's grids as they were).
    /// </summary>
    private static (int Index, VoxelContactResult? Result) ResolveFirstOn(IContactDevice device, List<Pair> pairs, int from)
    {
        var opened = _openedScratch ??= [];
        var inputs = _deviceInputScratch ??= [];
        var poses = _devicePoses ??= new float[4096];
        opened.Clear();
        inputs.Clear();
        var poseFloats = 0;
        var near = false;
        for (var p = from; p < pairs.Count; p++)
        {
            var open = Open(pairs[p]);
            opened.Add(open);
            var setupStart = StepProfile.Begin();
            inputs.Add(open.Sweep.DeviceInput(ref poses, ref poseFloats));
            StepProfile.End(StepProfile.Slot.SweepSetup, setupStart);
            near |= !open.Sweep.Far;
        }

        _devicePoses = poses;
        if (!near)
        {
            for (var i = 0; i < opened.Count; i++)
            {
                StepProfile.CountResolve(false);
            }

            return (-1, null);
        }

        var runStart = StepProfile.Begin();
        ContactDeviceResult result;
        try
        {
            result = device.Run(inputs, poses, poseFloats);
        }
#pragma warning disable CA1031 // a device that fails at run time (lost, driver reset) leaves the CPU's grids as they were: this flow goes on on the CPU, with the reason
        catch (Exception e)
#pragma warning restore CA1031
        {
            Console.Error.WriteLine($"gpu-contact: the device ({device.Name}) failed, the contact goes on on the CPU: {e.GetType().Name}: {e.Message}");
            Device = null;
            StepProfile.End(StepProfile.Slot.SweepRun, runStart);
            for (var p = 0; p < opened.Count; p++)
            {
                var cpuHit = opened[p].Sweep.Run();
                if (cpuHit is not null)
                {
                    return (from + p, Close(opened[p], cpuHit));
                }

                Close(opened[p], null);
            }

            return (-1, null);
        }

        StepProfile.End(StepProfile.Slot.SweepRun, runStart);
        var found = result.Found;
        StepProfile.Count(StepProfile.Counter.NearSweeps, found.Near);
        StepProfile.Count(StepProfile.Counter.Candidates, found.Candidates);
        StepProfile.Count(StepProfile.Counter.ScanSamples, found.ScanSamples);
        StepProfile.Count(StepProfile.Counter.ChunksCleared, found.ScanCleared);
        StepProfile.Count(StepProfile.Counter.ChunksTested, found.ScanTested);
        var misses = found.Index < 0 ? opened.Count : found.Index;
        for (var i = 0; i < misses; i++)
        {
            StepProfile.CountResolve(false);
        }

        if (found.Index < 0)
        {
            return (-1, null);
        }

        var touched = opened[found.Index];
        var finishStart = StepProfile.Begin();
        var hit = result.Overflow ? touched.Sweep.Run() : touched.Sweep.Finish(found.Outcome, result.Events);
        StepProfile.End(StepProfile.Slot.SweepRun, finishStart);
        return (from + found.Index, Close(touched, hit));
    }

    /// <summary>
    /// Whether two bodies' grids can come near each other over the step just taken (the cheap sort before <see cref="Resolve"/>; it changes nothing:
    /// grids whose spheres stay apart do not touch): the spheres around the grids (half diagonal plus the grid's offset from the body), and the
    /// nearer of the two gaps between the bodies (before and now) less how far both moved and <paramref name="slack"/> [m] (<see cref="SetupKernel.MayTouch"/>).
    /// </summary>
    public static bool MayTouch(VoxelBody a, BodyState aBefore, VoxelBody b, BodyState bBefore, float slack)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var profileStart = StepProfile.Begin();
        var aNow = a.World.GetState(a.BodyId);
        var bNow = b.World.GetState(b.BodyId);
        var reach = a.Grid.HalfExtents.Length() + b.Grid.HalfExtents.Length() + a.GridCenterLocal.Length() + b.GridCenterLocal.Length();
        var result = SetupKernel.MayTouch(KVec3.From(aBefore.Position), KVec3.From(aNow.Position), KVec3.From(bBefore.Position), KVec3.From(bNow.Position),
            reach, slack);
        StepProfile.End(StepProfile.Slot.MayTouch, profileStart);
        return result;
    }

    /// <summary>Resolves the contact between <paramref name="a"/> and <paramref name="b"/> over the step just taken.</summary>
    /// <param name="a">One body.</param>
    /// <param name="aBefore">Its state before the step.</param>
    /// <param name="b">The other body (same world).</param>
    /// <param name="bBefore">Its state before the step.</param>
    /// <param name="driveA">
    /// A steady force [N, world] still pushing <paramref name="a"/> besides its momentum (a hand pressing the blade it holds).
    /// Only its part along the blow (pushing A into B) counts. That drive's work over each bit of advance pays for breaking
    /// cells before the blow's own energy does, and it adds to how hard the blow pushes, so a held edge can slice what the
    /// hand alone can push through even when the blow is slow. It does nothing while the two are not coming together.
    /// Zero (the default) is a free blow.
    /// </param>
    /// <param name="driveB">The same for <paramref name="b"/> (pushing B into A).</param>
    /// <param name="massBehindA">
    /// Mass [kg] joined to <paramref name="a"/> through joints that moves on with it into the blow (the arm and the share of
    /// the body behind a fist, 2026-11-12). The physics engine's joints are not seen here, so without it a 45 g glove on a
    /// swinging arm would press with the energy of the glove alone. It counts only for what a face that held passes on beneath
    /// it: the whole blow (A's side with this mass added) over the give, up to what the face carries. Whether a face breaks
    /// stays the two bodies' own blow (the values of every material were set against that), and the bounce impulse goes to the
    /// two bodies alone (the caller hands the arm's momentum on its own way). Zero (the default) is a free body.
    /// </param>
    /// <param name="massBehindB">The same for <paramref name="b"/>.</param>
    /// <param name="pressBeneath">Whether a face that held passes the blow on beneath it (crushing and wearing; see the type's
    /// summary). It acts on the field (the coarser grid); a caller whose two bodies are both solid things (two weapons, two gloves:
    /// which of them is the field is only which grid is coarser) passes false.</param>
    /// <param name="spacingFactor">How many times coarser than usual the sweep's samples are (1 = as always; only the number of samples changes, not the push-out step).</param>
    /// <param name="wholeCellEdge">True keeps the blade's edge the whole cell (no wedge finer than the cells, <see cref="VoxelBody.Edge"/>) for this pair: a holder's blade against the holder's own body keeps the contact it had (docs/DEBT.md).</param>
    /// <param name="gripA">A hand holding <paramref name="a"/> (its grip and the mass joined there): the body's snapping counts it (<see cref="BeamHold"/>).</param>
    /// <param name="gripB">The same for <paramref name="b"/>.</param>
    /// <param name="blowBehindA">
    /// Mass [kg] joined behind <paramref name="a"/> that counts only in the energy the blow spends cutting (0 = as always; the mass of
    /// <paramref name="massBehindA"/> only presses beneath a face that held). A held blade passes the arm and the body behind it (the chain's
    /// effective mass at the point struck, along the blow), which move on with the blade into the cut in place of a steady push (drive). It is kept apart
    /// from <paramref name="massBehindA"/> so that the contact's momentum exchange and its pressing beneath a face stay as they were (the reaction on the
    /// blade is its own). The energy is that of the blade and the chain over the struck side's own mass in series (the sweep's BlowMass), so a light
    /// thing struck (a head) caps what the arm can add.
    /// </param>
    public static VoxelContactResult Resolve(VoxelBody a, BodyState aBefore, VoxelBody b, BodyState bBefore, Vector3 driveA = default, Vector3 driveB = default,
        float massBehindA = 0f, float massBehindB = 0f, bool pressBeneath = true, float spacingFactor = 1f, float blowBehindA = 0f, bool wholeCellEdge = false, Grip? gripA = null, Grip? gripB = null)
    {
        var pair = new Pair(a, aBefore, b, bBefore, driveA, driveB, massBehindA, massBehindB, pressBeneath, spacingFactor, blowBehindA, wholeCellEdge, gripA, gripB);
        return ResolveTouch(pair) ?? VoxelContactResult.Miss(a, b);
    }

    /// <summary>The pair's result, or null when the two do not touch (nothing is allocated for a pair that stays apart: <see cref="Passage.Far"/>).</summary>
    private static VoxelContactResult? ResolveTouch(in Pair pair)
    {
        var setupStart = StepProfile.Begin();
        var shortcuts = !ReferencePath;
        var aFiner = AIsProbe(pair);
        var passage = PassageOf(pair, aFiner, shortcuts);
        if (passage.Far)
        {
            StepProfile.End(StepProfile.Slot.SweepSetup, setupStart);
            StepProfile.CountResolve(false);
            return null;
        }

        var open = new Opened(pair, SweepOf(pair, aFiner, passage, shortcuts), aFiner);
        StepProfile.End(StepProfile.Slot.SweepSetup, setupStart);
        var runStart = StepProfile.Begin();
        var hit = open.Sweep.Run();
        StepProfile.End(StepProfile.Slot.SweepRun, runStart);
        if (hit is null)
        {
            StepProfile.CountResolve(false);
            return null;
        }

        return Close(open, hit);
    }

    /// <summary>A pair's sweep made (<see cref="Open"/>): the sweep, and whether A is the probe (the finer grid).</summary>
    private readonly record struct Opened(Pair Pair, Sweep Sweep, bool AFiner);

    /// <summary>Makes the pair's sweep (the CPU's part before any cell is looked at: which grid is the probe, the poses, the far test), far or not.</summary>
    private static Opened Open(in Pair pair)
    {
        var setupStart = StepProfile.Begin();
        var shortcuts = !ReferencePath;
        var aFiner = AIsProbe(pair);
        var sweep = SweepOf(pair, aFiner, PassageOf(pair, aFiner, shortcuts), shortcuts);
        StepProfile.End(StepProfile.Slot.SweepSetup, setupStart);
        return new Opened(pair, sweep, aFiner);
    }

    /// <summary>
    /// Whether A's cells are swept through B's grid: the finer grid's cells go through the coarser grid (a fine edge sampled into coarse flesh, never the reverse).
    /// A body that prefers to be the field (a face layer: VoxelBody.PreferField) is the field against one that does not, whatever the cells.
    /// </summary>
    private static bool AIsProbe(in Pair pair)
    {
        var (a, b) = (pair.A, pair.B);
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        if (a.World != b.World)
        {
            throw new ArgumentException("Both bodies must live in the same physics world.", nameof(pair));
        }

        return a.PreferField != b.PreferField ? b.PreferField
            : MinCell(a.Grid) < MinCell(b.Grid) - 1e-7f || (MathF.Abs(MinCell(a.Grid) - MinCell(b.Grid)) <= 1e-7f && a.Grid.FilledCount <= b.Grid.FilledCount);
    }

    private static Passage PassageOf(in Pair pair, bool aFiner, bool shortcuts) => aFiner
        ? new Passage(pair.A, pair.ABefore, pair.B, pair.BBefore, pair.SpacingFactor, shortcuts)
        : new Passage(pair.B, pair.BBefore, pair.A, pair.ABefore, pair.SpacingFactor, shortcuts);

    // The sweep moves the probe into the field: what pushes it on is the probe's drive less the field's.
    private static Sweep SweepOf(in Pair pair, bool aFiner, in Passage passage, bool shortcuts) => aFiner
        ? new Sweep(pair.A, pair.B, passage, shortcuts, pair.DriveA - pair.DriveB, pair.MassBehindA, pair.MassBehindB, pair.PressBeneath, pair.BlowBehindA, 0f, pair.WholeCellEdge)
        : new Sweep(pair.B, pair.A, passage, shortcuts, pair.DriveB - pair.DriveA, pair.MassBehindB, pair.MassBehindA, pair.PressBeneath, 0f, pair.BlowBehindA, pair.WholeCellEdge);

    /// <summary>The pair's result from its sweep's <paramref name="hit"/> (null: a miss): what the blow snaps and bends, in A and B's terms.</summary>
    private static VoxelContactResult Close(in Opened open, Hit? hit)
    {
        var (a, b, aFiner, sweep) = (open.Pair.A, open.Pair.B, open.AFiner, open.Sweep);
        var (probe, field) = aFiner ? (a, b) : (b, a);
        if (hit is null)
        {
            StepProfile.CountResolve(false);
            return VoxelContactResult.Miss(a, b);
        }

        StepProfile.CountResolve(true);

        var h = hit.Value;
        var snapStart = StepProfile.Begin();
        var (gripProbe, gripField) = aFiner ? (open.Pair.GripA, open.Pair.GripB) : (open.Pair.GripB, open.Pair.GripA);
        // Both beams are measured before either is split: they carry the same force (action and reaction).
        var flexProbe = h.Force > 0f ? FlexOf(probe, h.Point, -h.Direction, gripProbe) : null;
        var flexField = h.Force > 0f ? FlexOf(field, h.Point, h.Direction, gripField) : null;
        var beamForce = BeamForce(h.Force, h.Energy, flexProbe, flexField);
        var snapProbe = Snap(flexProbe, h.Force, beamForce, h.Energy);
        var snapField = Snap(flexField, h.Force, beamForce, h.Energy);
        StepProfile.End(StepProfile.Slot.Snap, snapStart);
        var bendStart = StepProfile.Begin();
        // A limb is bent by the whole blow, the mass behind it included (the arm behind a glove bends the forearm it lands on),
        // up to what the face could pass on (the same force that presses beneath a face that held).
        var (blowForce, blowEnergy) = (MathF.Max(h.Force, h.BlowForce), MathF.Max(h.Energy, h.BlowEnergy));
        // A layer laid over a beam (a face over the skull and neck: a companion grid) passes the blow on to the beam it rides on.
        // The share of the blow's energy spent breaking cells: how much of the push along the motion was a cut (the cells ahead of a
        // narrow edge yielding) rather than a face pressing (see PressedForce).
        var cutShare = h.Energy > 0f ? Math.Clamp(h.EnergySpent / h.Energy, 0f, 1f) : 0f;
        var bentProbe = blowForce > 0f && BeamOf(probe) is { } probeBeam ? Bend(probeBeam, probe, probeBeam.BeamAxis!.Value, h.Point, PressedForce(-h.Direction, h.Normal, cutShare), blowForce, blowEnergy) : null;
        var bentField = blowForce > 0f && BeamOf(field) is { } fieldBeam ? Bend(fieldBeam, field, fieldBeam.BeamAxis!.Value, h.Point, PressedForce(h.Direction, -h.Normal, cutShare), blowForce, blowEnergy) : null;
        StepProfile.End(StepProfile.Slot.Bend, bendStart);
        // The sweep's normal points out of the field toward the probe; the result's normal points out of B toward A.
        var normal = aFiner ? h.Normal : -h.Normal;
        var direction = aFiner ? h.Direction : -h.Direction;
        return new VoxelContactResult(true, a, b,
            aFiner ? h.RemovedProbe : h.RemovedField, aFiner ? h.RemovedField : h.RemovedProbe,
            h.Point, normal, direction, h.Pressure, h.Force, h.EnergySpent, h.Stopped,
            aFiner ? snapProbe : snapField, aFiner ? snapField : snapProbe,
            aFiner ? -sweep.ImpulseOnProbe : sweep.ImpulseOnProbe,
            aFiner ? null : h.CrushedField, aFiner ? h.CrushedField : null,
            aFiner ? h.FaceProbe : h.FaceField, aFiner ? h.FaceField : h.FaceProbe, h.Approach,
            aFiner ? bentProbe : bentField, aFiner ? bentField : bentProbe, blowForce);
    }

    /// <summary>
    /// Where the blow bends a beam of load-bearing cells (<see cref="VoxelBody.BeamAxis"/>) past their tensile strength, as
    /// <see cref="Snap"/> does for a weapon: the force is capped by what the springy beam takes from the blow's energy
    /// before it has flexed (<c>sqrt(2 E k)</c>). The body is not split (the caller breaks it, and the flesh holds the pieces).
    /// </summary>
    /// <summary>
    /// The force a contact puts on a body per unit of the blow's force (magnitude 1 at most): what a face can pass on is its press
    /// along the face's normal and, across the face, friction up to <see cref="BluntFriction"/> × that press, plus the share of the push
    /// along the motion that went into cutting cells (<paramref name="cutShare"/>: the energy spent breaking cells over the blow's energy;
    /// an edge that cuts through pushes along its cut, a blunt face that holds only presses). A glove sliding up the side of a neck
    /// presses it inward and drags it up only as far as friction holds, not along the whole slide.
    /// </summary>
    /// <param name="motion">The way the blow pushes the body (the other body's motion relative to it, unit).</param>
    /// <param name="inward">The face's normal pointing into the body (unit).</param>
    /// <param name="cutShare">0..1.</param>
    public static Vector3 PressedForce(Vector3 motion, Vector3 inward, float cutShare)
    {
        var along = Vector3.Dot(motion, inward);
        var press = MathF.Max(0f, along);
        var across = motion - (along * inward);
        var acrossLength = across.Length();
        var held = (BluntFriction * press) + (Math.Clamp(cutShare, 0f, 1f) * acrossLength);
        var acrossScale = acrossLength > 1e-6f ? MathF.Min(1f, held / acrossLength) : 0f;
        return (inward * press) + (across * acrossScale); // a face cannot pull: nothing along the normal when the motion leaves it
    }

    /// <summary>
    /// Friction across a face between a blunt object and skin (leather or wood on skin, skin on skin: about 0.4–0.6; the middle).
    /// Caps the drag a sliding face passes on (see <see cref="PressedForce"/>).
    /// </summary>
    public const float BluntFriction = 0.5f;

    private static VoxelBreak? Bend(VoxelBody body, VoxelBody struck, int axis, Vector3 worldPoint, Vector3 worldPush, float contactForce, float energy)
    {
        var grid = body.Grid;
        if (!(worldPush.LengthSquared() > 1e-12f))
        {
            return null;
        }

        var s = body.World.GetState(body.BodyId);
        var localPoint = body.WorldToGrid(worldPoint);
        // The push per unit of the blow's force (PressedForce: at most 1): the force is scaled by it, and the beam's give by its direction.
        // The force on the beam is the blow's force times that share, but no more than the springy beam takes from the blow's energy.
        var share = worldPush.Length();
        var localDirection = Vector3.Transform(worldPush / share, Quaternion.Conjugate(s.Orientation));
        var stiffness = VoxelBending.BeamStiffness(grid, localDirection, axis, loadBearingOnly: true);
        var force = stiffness is { } k ? MathF.Min(contactForce * share, MathF.Sqrt(2f * energy * k)) : contactForce * share;
        if (BendObserved is { } observe)
        {
            // 調べもの: 折れなかった打撃も、折れるまでの近さ（比）を渡す。FindBreak と同じ和で、比が 1 を超えたときだけ同じ結果を返す。
            var worst = VoxelBending.WorstBend(grid, localPoint, localDirection * force, axis, loadBearingOnly: true, body.BeamSlices, body.TieActivation, body.BeamTensileScale);
            observe(new BendSample(body, struck, localPoint, localDirection * force, worst));
            return worst is { Ratio: > 1f } ? worst : null;
        }

        return VoxelBending.FindBreak(grid, localPoint, localDirection * force, axis, loadBearingOnly: true, body.BeamSlices, body.TieActivation, body.BeamTensileScale);
    }

    /// <summary>
    /// 調べもの用（試合の計算には使わない）: 梁を曲げた打撃のたびに呼ぶ。null なら呼ばない（ふだんの経路は <see cref="VoxelBending.FindBreak"/> だけ）。
    /// どのスレッドの接触からも呼ぶ（受け手が並びを守る）。
    /// </summary>
    public static Action<BendSample>? BendObserved { get; set; }

    /// <summary>梁を曲げた 1 回の打撃（<see cref="BendObserved"/>）: 梁・打たれた格子（梁そのものか、梁に重ねた層）・格子の座標の点と力 [N]・いちばん応力の高い断面（比が 1 未満でも）。</summary>
    public readonly record struct BendSample(VoxelBody Beam, VoxelBody Struck, Vector3 LocalPoint, Vector3 LocalForce, VoxelBreak? Worst);

    /// <summary>
    /// 調べもの用（試合の計算には使わない）: 武器の折れを判定した打撃のたびに、分ける前に呼ぶ（<see cref="BendObserved"/> の武器版）。null なら呼ばない。
    /// どのスレッドの接触からも呼ぶ（受け手が並びを守る）。
    /// </summary>
    public static Action<SnapSample>? SnapObserved { get; set; }

    /// <summary>
    /// 武器の折れを判定した 1 回の打撃（<see cref="SnapObserved"/>）: 武器・格子の座標の点と押す向き（単位）・接触の力 [N]・梁が受けた力 [N]（しなりの上限の後）・
    /// 打撃のエネルギー [J]・いちばん応力の高い断面（比が 1 未満でも）。
    /// </summary>
    public readonly record struct SnapSample(VoxelBody Body, Vector3 LocalPoint, Vector3 LocalDirection, float ContactForce, float BeamForce, float Energy, VoxelBreak? Worst);

    /// <summary>The beam a blow on <paramref name="body"/> bends: the body itself if it is one, else the grid that owns its rigid body (a companion layer's owner), if that is one.</summary>
    private static VoxelBody? BeamOf(VoxelBody body) => body.BeamAxis is not null ? body : body.Owner is { BeamAxis: not null } owner ? owner : null;

    private static float MinCell(VoxelGrid grid) => MathF.Min(grid.CellSize.X, MathF.Min(grid.CellSize.Y, grid.CellSize.Z));

    /// <summary>打撃 1 回で曲がる武器: 打たれた点（格子の座標）・押す向き（単位）・たわみやすさ [m/N]・単位の力での最も厳しい断面（比は力に比例する）。</summary>
    private readonly record struct Flex(VoxelBody Body, Vector3 LocalPoint, Vector3 LocalDirection, float Compliance, VoxelBreak Worst);

    /// <summary>
    /// <paramref name="body"/> を梁として、点を押したときのたわみやすさと最も厳しい断面（<see cref="VoxelBending.Compliance"/>）。腕・脚の梁（<see cref="VoxelBody.BeamAxis"/>。
    /// <see cref="Bend"/> が調べる）、引張の強さの無い材料を含む物（体の部位）、曲げを受けない押し方は null。
    /// </summary>
    private static Flex? FlexOf(VoxelBody body, Vector3 worldPoint, Vector3 worldDirection, Grip? grip)
    {
        if (body.BeamAxis is not null)
        {
            return null;
        }

        var grid = body.Grid;
        for (var m = 1; m < grid.Palette.Count; m++)
        {
            if (grid.Remaining((byte)m) > 0 && grid.Palette[(byte)m].MechanicsOrDefault.Tensile is null)
            {
                return null;
            }
        }

        var start = StepProfile.Begin();
        var localPoint = body.WorldToGrid(worldPoint);
        var localDirection = Vector3.Transform(worldDirection, Quaternion.Conjugate(body.World.GetState(body.BodyId).Orientation));
        var held = grip is { Mass: > 0f } g ? new BeamHold(body.WorldToGrid(g.WorldPoint), g.Mass) : (BeamHold?)null;
        var compliance = VoxelBending.Compliance(grid, localPoint, localDirection, out var worst, held);
        StepProfile.End(StepProfile.Slot.SnapFind, start);
        return compliance is { } c && worst is { } w ? new Flex(body, localPoint, localDirection, c, w) : null;
    }

    /// <summary>
    /// The force the blow puts on the beams it flexes: the contact's <paramref name="contactForce"/>, but no more than what the blow's <paramref name="energy"/>
    /// can load the springy beams to. Both sides feel the same force and flex in series, so the energy is shared: <c>½ F² (Cₐ + C_b) = E</c>.
    /// </summary>
    private static float BeamForce(float contactForce, float energy, Flex? a, Flex? b)
    {
        var compliance = (a?.Compliance ?? 0f) + (b?.Compliance ?? 0f);
        return compliance > 0f ? MathF.Min(contactForce, MathF.Sqrt(2f * energy / compliance)) : contactForce;
    }

    /// <summary>
    /// Snaps the flexed body where <paramref name="force"/> bends it past its materials' tensile strength (the most strained section), and returns the piece
    /// that broke off (null: it holds).
    /// </summary>
    private static VoxelBody? Snap(Flex? flex, float contactForce, float force, float energy)
    {
        if (flex is not { } f)
        {
            return null;
        }

        var worst = f.Worst with { Ratio = f.Worst.Ratio * force };
        SnapObserved?.Invoke(new SnapSample(f.Body, f.LocalPoint, f.LocalDirection, contactForce, force, energy, worst));
        if (!(worst.Ratio > 1f))
        {
            return null;
        }

        var splitStart = StepProfile.Begin();
        var piece = f.Body.SplitAt(worst.Axis, worst.Slice, worst.TakeHigh);
        StepProfile.End(StepProfile.Slot.SnapSplit, splitStart);
        return piece;
    }

    private readonly record struct Hit(
        Vector3 Point, Vector3 Normal, Vector3 Direction, float Pressure, float Force, float Energy, float EnergySpent, bool Stopped,
        List<RemovedVoxel> RemovedProbe, List<RemovedVoxel> RemovedField,
        List<RemovedVoxel>? CrushedField = null, byte FaceProbe = 0, byte FaceField = 0, float Approach = 0f, float BlowForce = 0f, float BlowEnergy = 0f);

    /// <summary>Cells per side of a brick: the filled cells are grouped into bricks so whole bricks far from the field are skipped at once.</summary>
    private const int BrickSize = SetupKernel.FilledBrick;

    /// <summary>A brick of filled cells: the sphere around their centres, and where they sit in the cell arrays.</summary>
    private readonly record struct Brick(Vector3 Center, float Radius, int Start, int Count);

    /// <summary>
    /// The filled cells of a grid (index and centre), grouped by brick, and again in cell order (<see cref="RankIndex"/>, <see cref="RankCenter"/>;
    /// <see cref="Rank"/> is where each brick-ordered cell sits in it).
    /// </summary>
    private sealed record FilledSet(int Version, int[] Index, Vector3[] Center, Brick[] Bricks, int[] Rank, int[] RankIndex, Vector3[] RankCenter);

    /// <summary>The filled cells of a grid, cached until the grid changes.</summary>
    private static readonly ConditionalWeakTable<VoxelGrid, StrongBox<FilledSet>> Filled = new();

    /// <summary>
    /// 2026-12-01（性能、結果を変えない）: 武器の格子が最初の接触で作る表（掃く側の埋まったセルの一覧・掃かれる側の距離場・折れの判定の梁の表）を、武器を作るときに
    /// 先に作っておく（ラウンドの暗転・読み込みの間に払う）。どの表も格子の中身だけから決まるキャッシュなので、作る時刻が変わるだけで答えは同じ。
    /// 刃どうしの最初の接触は、距離場の作成だけで 14 ms かかっていた（docs/PERFORMANCE.md §12.10）。
    /// </summary>
    public static void PrimeCaches(VoxelGrid grid)
    {
        ArgumentNullException.ThrowIfNull(grid);
        _ = FilledCellsKernel(grid);
        _ = VoxelDistance.Of(grid);
        VoxelBending.Prime(grid);
    }

    private static FilledSet FilledCells(VoxelGrid grid)
    {
        var box = Filled.GetValue(grid, static _ => new StrongBox<FilledSet>(new FilledSet(-1, [], [], [], [], [], [])));
        if (box.Value!.Version != grid.GeometryVersion)
        {
            StepProfile.Count(StepProfile.Counter.FilledRebuildCells, grid.CellCount);
            // 2 回の走査（割り当てを少なく: 毎歩削れる武器では、この組み立てが歩ごとに走る）。セルを番号の昇順に歩き、箱（BrickSize 角）は
            // 最初に現れた順、箱の中のセルは番号の昇順に並べる（結果は、箱ごとの一覧を作ってから並べ直す前の組み立てと同じ並び）。
            var count = 0;
            for (var i = 0; i < grid.CellCount; i++)
            {
                if (grid.MaterialAt(i) != 0)
                {
                    count++;
                }
            }

            var brickOfCell = new int[count];
            var brickIds = new Dictionary<(int, int, int), int>();
            var brickCounts = new List<int>();
            var n = 0;
            for (var i = 0; i < grid.CellCount; i++)
            {
                if (grid.MaterialAt(i) == 0)
                {
                    continue;
                }

                var (x, y, z) = grid.Coordinates(i);
                var key = (x / BrickSize, y / BrickSize, z / BrickSize);
                if (!brickIds.TryGetValue(key, out var id))
                {
                    brickIds[key] = id = brickCounts.Count;
                    brickCounts.Add(0);
                }

                brickCounts[id]++;
                brickOfCell[n++] = id;
            }

            var starts = new int[brickCounts.Count];
            for (var k = 1; k < starts.Length; k++)
            {
                starts[k] = starts[k - 1] + brickCounts[k - 1];
            }

            var fill = new int[brickCounts.Count];
            var lows = new Vector3[brickCounts.Count];
            var highs = new Vector3[brickCounts.Count];
            Array.Fill(lows, new Vector3(float.MaxValue));
            Array.Fill(highs, new Vector3(float.MinValue));
            var indexArray = new int[count];
            var centerArray = new Vector3[count];
            // Where each cell sits in cell order: the candidates are handed on in that order (which cells are tried first decides what breaks first).
            var rank = new int[count];
            var rankIndex = new int[count];
            var rankCenter = new Vector3[count];
            n = 0;
            for (var i = 0; i < grid.CellCount; i++)
            {
                if (grid.MaterialAt(i) == 0)
                {
                    continue;
                }

                var (x, y, z) = grid.Coordinates(i);
                var c = grid.CellCenter(x, y, z);
                var id = brickOfCell[n];
                var at = starts[id] + fill[id]++;
                indexArray[at] = i;
                centerArray[at] = c;
                rank[at] = n;
                rankIndex[n] = i;
                rankCenter[n] = c;
                lows[id] = Vector3.Min(lows[id], c);
                highs[id] = Vector3.Max(highs[id], c);
                n++;
            }

            var bricks = new Brick[brickCounts.Count];
            for (var k = 0; k < bricks.Length; k++)
            {
                bricks[k] = new Brick((lows[k] + highs[k]) * 0.5f, 0.5f * Vector3.Distance(lows[k], highs[k]), starts[k], brickCounts[k]);
            }

            box.Value = new FilledSet(grid.GeometryVersion, indexArray, centerArray, bricks, rank, rankIndex, rankCenter);
        }

        return box.Value!;
    }

    /// <summary>
    /// <see cref="FilledSet"/> on the kernel path (<see cref="SetupKernel.Fill"/>): the same cells, bricks and orders as flat arrays (the bricks'
    /// first <see cref="Bricks"/> entries).
    /// </summary>
    public sealed record KernelFilled(int Version, int Count, int Bricks, int[] Index, Vector3[] Center, int[] BrickStart, int[] BrickCount,
        Vector3[] BrickCenter, float[] BrickRadius, int[] Rank, int[] RankIndex, Vector3[] RankCenter);

    /// <summary>The kernel path's filled cells of a grid, cached until the grid changes (a grid swept on two threads sees one whole set or the other).</summary>
    private static readonly ConditionalWeakTable<VoxelGrid, StrongBox<KernelFilled?>> KernelFilledCells = new();

    /// <summary>The scratch of <see cref="SetupKernel.Fill"/> (per thread, grown as needed; the lattice is kept all −1 between grids).</summary>
    private sealed class FillBuffers
    {
        public int[] Lattice = [];
        public int[] BrickKey = [];
        public int[] BrickFill = [];
        public int[] BrickOfCell = [];
        public Vector3[] BrickLow = [];
        public Vector3[] BrickHigh = [];
        public readonly int[] Shared = new int[1];

        public void Ensure(int lattice, int bricks, int cells)
        {
            if (Lattice.Length < lattice)
            {
                Lattice = new int[Math.Max(lattice, 2 * Lattice.Length)];
                Array.Fill(Lattice, -1);
            }

            if (BrickKey.Length < bricks)
            {
                var length = Math.Max(bricks, 2 * BrickKey.Length);
                (BrickKey, BrickFill, BrickLow, BrickHigh) = (new int[length], new int[length], new Vector3[length], new Vector3[length]);
            }

            if (BrickOfCell.Length < cells)
            {
                BrickOfCell = new int[Math.Max(cells, 2 * BrickOfCell.Length)];
            }
        }
    }

    [ThreadStatic]
    private static FillBuffers? _fillScratch;

    private static KernelFilled FilledCellsKernel(VoxelGrid grid)
    {
        var box = KernelFilledCells.GetValue(grid, static _ => new StrongBox<KernelFilled?>(null));
        if (box.Value is { } cached && cached.Version == grid.GeometryVersion)
        {
            return cached;
        }

        StepProfile.Count(StepProfile.Counter.FilledRebuildCells, grid.CellCount);
        var cacheStart = StepProfile.Begin();
        var version = grid.GeometryVersion;
        var shape = KGrid.Of(grid);
        var material = KView.Of(grid.Materials);
        var count = SetupKernel.CountFilled(shape, material);
        var lattice = SetupKernel.LatticeSize(shape, SetupKernel.FilledBrick);
        var most = Math.Min(lattice, count);
        var scratch = _fillScratch ??= new FillBuffers();
        scratch.Ensure(lattice, most, count);
        var (index, center, rank, rankIndex, rankCenter) = (new int[count], new Vector3[count], new int[count], new int[count], new Vector3[count]);
        var (start, cells, brickCenter, radius) = (new int[most], new int[most], new Vector3[most], new float[most]);
        var v = new SetupKernel.FillViews<ArrayKView<int>, ArrayKView<byte>, ArrayKView<float>, Vector3KView>
        {
            Material = material,
            Lattice = new(scratch.Lattice),
            BrickKey = new(scratch.BrickKey),
            BrickOfCell = new(scratch.BrickOfCell),
            BrickFill = new(scratch.BrickFill),
            BrickLow = new(scratch.BrickLow),
            BrickHigh = new(scratch.BrickHigh),
            BrickStart = new(start),
            BrickCount = new(cells),
            BrickCenter = new(brickCenter),
            BrickRadius = new(radius),
            Index = new(index),
            Rank = new(rank),
            Center = new(center),
            RankIndex = new(rankIndex),
            RankCenter = new(rankCenter),
        };
        var shared = new ArrayKView<int>(scratch.Shared);
        var bricks = SetupKernel.Fill(shape, ref v, ref shared, default(CpuGroup));
        var built = new KernelFilled(version, count, bricks, index, center, start, cells, brickCenter, radius, rank, rankIndex, rankCenter);
        box.Value = built;
        StepProfile.End(StepProfile.Slot.CacheFilled, cacheStart);
        return built;
    }

    /// <summary>A palette's mechanics as tables by material index (index 0 and past the palette: the default mechanics), for the kernels.</summary>
    public sealed class MechanicsTable
    {
        private static readonly ConditionalWeakTable<VoxelPalette, MechanicsTable> Tables = new();
        private static readonly ConditionalWeakTable<VoxelPalette, MechanicsTable> CutTables = new();

        public float[] Strength { get; } = new float[256];
        public float[] Give { get; } = new float[256];

        /// <summary>Toughness (VoxelMaterial.Toughness, what VoxelGrid.Wear reads) and the wear per held blow (negative: none).</summary>
        public float[] Toughness { get; } = new float[256];
        public float[] Wear { get; } = new float[256];

        private MechanicsTable(VoxelPalette palette, bool cut)
        {
            for (var m = 0; m < 256; m++)
            {
                var k = m == 0 || m >= palette.Count ? VoxelMechanics.Default : palette[(byte)m].MechanicsOrDefault;
                (Strength[m], Give[m]) = (cut ? k.Cut ?? k.Strength : k.Strength, k.Give);
                Toughness[m] = m == 0 || m >= palette.Count ? 1f : palette[(byte)m].Toughness;
                Wear[m] = m == 0 || m >= palette.Count || k.Wear is not { } wear ? -1f : wear;
            }
        }

        /// <summary>The palette's table; with <paramref name="cut"/>, the strengths it has against a blade's edge (<see cref="VoxelMechanics.Cut"/>).</summary>
        public static MechanicsTable Of(VoxelPalette palette, bool cut = false)
            => cut ? CutTables.GetValue(palette, static p => new MechanicsTable(p, true)) : Tables.GetValue(palette, static p => new MechanicsTable(p, false));
    }

    /// <summary>
    /// How the probe passes the field over one step (the field's grid frame at the end of the step), and whether the two stay apart all through it (<see cref="Far"/>).
    /// Most of the pairs that reach a sweep are far, so this is worked out as a value before the <see cref="Sweep"/> is made: a far pair makes no object
    /// (2026-12-25: the sweeps of far pairs were over a third of what a restaurant bout allocated).
    /// </summary>
    private readonly struct Passage
    {
        public readonly BodyState ProbeNow;
        public readonly BodyState FieldNow;
        public readonly Quaternion Q0;
        public readonly Vector3 T0;
        public readonly Vector3 T1;
        public readonly Vector3 Axis;
        public readonly float Angle;
        public readonly float Reach;
        public readonly float Sample;
        public readonly int Samples;
        public readonly float Advance;

        /// <summary>The two never come near each other this step.</summary>
        public readonly bool Far;

        /// <summary>The box (field frame) around the field's filled cells at the start of the sweep, widened by <see cref="OccupiedSlack"/>.
        /// The sweep only removes field cells, so every cell it can touch (or has broken) lies in it.</summary>
        public readonly Vector3 OccupiedLo;
        public readonly Vector3 OccupiedHi;

        public Passage(VoxelBody probe, BodyState probeBefore, VoxelBody field, BodyState fieldBefore, float spacingFactor, bool shortcuts)
        {
            ProbeNow = probe.World.GetState(probe.BodyId);
            FieldNow = field.World.GetState(field.BodyId);
            var relativeStart = StepProfile.Begin();
            var (q0, t0) = Sweep.Relative(probe.GridToWorld(probeBefore), field.GridToWorld(fieldBefore));
            var (q1, t1) = Sweep.Relative(probe.GridToWorld(ProbeNow), field.GridToWorld(FieldNow));
            StepProfile.End(StepProfile.Slot.SetupRelative, relativeStart);
            (Q0, T0, T1) = (q0, t0, t1);
            // The turn from q0 to q1, as an axis and an angle (the shorter way round).
            var dq = q1 * Quaternion.Conjugate(q0);
            if (dq.W < 0f)
            {
                dq = -dq;
            }

            var sinHalf = new Vector3(dq.X, dq.Y, dq.Z).Length();
            Angle = 2f * MathF.Atan2(sinHalf, dq.W);
            Axis = sinHalf > 1e-7f ? new Vector3(dq.X, dq.Y, dq.Z) / sinHalf : Vector3.UnitX;
            Sample = SampleSpacingScale * MathF.Min(MinCell(probe.Grid), MinCell(field.Grid));
            // 標本の数を決める間隔。field のセル基準なら、field が probe より細かいとき（顔の層）は今と同じ（MinCell(field) = 細かい方）、粗いとき（胴）は粗くなる。
            // 押し戻しの刻み（Sample）は今のまま（細かい方）で、標本の数だけを変える。
            // spacingFactor: 標本の数だけを粗くする倍率（押し戻しの刻みは変えない。docs/PERFORMANCE.md §12.14）。1 が今まで通り。
            var sweepSample = (SampleSpacingBase == SampleBasis.Field ? SampleSpacingScale * MinCell(field.Grid) : Sample) * MathF.Max(1f, spacingFactor);
            Reach = probe.Grid.HalfExtents.Length();
            var travel = Vector3.Distance(t0, t1) + (Angle * Reach);
            Samples = Math.Clamp((int)MathF.Ceiling(travel / sweepSample), 1, MaxSamples);
            Advance = travel / Samples;
            // Far apart all step long (the probe's bounding sphere never comes near the field's box): nothing to sample.
            // Then the field's bounding sphere against the probe's box, in the probe's frame (a sword whose sphere reaches
            // every part of a fighter still misses most of them by its thin box).
            var farStart = StepProfile.Begin();
            Far = Sweep.DistanceToSegment(Vector3.Zero, t0, t1) > Reach + field.Grid.HalfExtents.Length()
                || BoxDistance(probe.Grid.HalfExtents, FieldOrigin(q0, t0), FieldOrigin(q1, t1)) > field.Grid.HalfExtents.Length() + Sweep.MaxCell(probe.Grid);
            // The field's filled cells (a body part's grid is mostly empty around the limb): a sample can only touch inside their box.
            // Skipping a sweep that never comes near it changes nothing (it would find no overlap): see MissesOccupied.
            if (field.Grid.OccupiedBounds() is { } occupied)
            {
                var slack = new Vector3(OccupiedSlack);
                (OccupiedLo, OccupiedHi) = (occupied.Center - occupied.HalfExtents - slack, occupied.Center + occupied.HalfExtents + slack);
                Far = Far || MissesOccupied(probe.Grid.HalfExtents, q0, t0, t1) || (shortcuts && MissesOccupiedFine(probe.Grid, q0, t0, t1));
            }
            else
            {
                Far = true; // an empty field: nothing to touch
            }

            StepProfile.End(StepProfile.Slot.SetupFar, farStart);
        }

        /// <summary>Slack [m] on the field's occupied box: far above the float rounding of a sample's position (about 1e-7 m), far below a cell.</summary>
        public const float OccupiedSlack = 1e-4f;

        /// <summary>
        /// Whether no probe cell can be inside the field's occupied box at any sample of the step (a sufficient test: true only when
        /// certain). A cell at <c>c</c> (probe frame, inside the probe's box of <paramref name="half"/>) is at <c>R(s) c + t(s)</c>, with the
        /// angle and the translation both linear in <c>s</c> (<see cref="Sweep.Pose"/>). Between two poses the path leaves the straight line
        /// between its ends by at most <c>|c| φ² / 8</c> (φ the turn between them: the bound on linear interpolation by the second
        /// derivative), so with poses at <c>s</c> = 0, ½, 1 every sample lies in the union of the probe box's world boxes there,
        /// widened by <c>|half| (θ/2)² / 8</c>.
        /// </summary>
        private bool MissesOccupied(Vector3 half, Quaternion q0, Vector3 t0, Vector3 t1)
        {
            var lo = new Vector3(float.MaxValue);
            var hi = new Vector3(float.MinValue);
            for (var i = 0; i <= 2; i++)
            {
                var s = 0.5f * i;
                var q = Angle > 1e-7f ? Quaternion.CreateFromAxisAngle(Axis, Angle * s) * q0 : q0;
                var m = Matrix4x4.CreateFromQuaternion(q);
                var extent = new Vector3(
                    (MathF.Abs(m.M11) * half.X) + (MathF.Abs(m.M21) * half.Y) + (MathF.Abs(m.M31) * half.Z),
                    (MathF.Abs(m.M12) * half.X) + (MathF.Abs(m.M22) * half.Y) + (MathF.Abs(m.M32) * half.Z),
                    (MathF.Abs(m.M13) * half.X) + (MathF.Abs(m.M23) * half.Y) + (MathF.Abs(m.M33) * half.Z));
                var center = Vector3.Lerp(t0, t1, s);
                lo = Vector3.Min(lo, center - extent);
                hi = Vector3.Max(hi, center + extent);
            }

            var bow = (half.Length() * Angle * Angle / 32f) + OccupiedSlack;
            lo -= new Vector3(bow);
            hi += new Vector3(bow);
            return lo.X > OccupiedHi.X || hi.X < OccupiedLo.X || lo.Y > OccupiedHi.Y || hi.Y < OccupiedLo.Y || lo.Z > OccupiedHi.Z || hi.Z < OccupiedLo.Z;
        }

        /// <summary>How many pieces <see cref="MissesOccupiedFine"/> cuts the step into (the bow shrinks with the square of the piece's turn).</summary>
        private const int MissPieces = 8;

        /// <summary>
        /// 2026-11-30（性能、結果を変えない）: <see cref="MissesOccupied"/> の細かい版。同じ「十分条件」（確かに触れないときだけ true）だが、(1) 掃きを
        /// <see cref="MissPieces"/> 個に刻み、それぞれの両端の姿勢の箱の外接箱を、その区間の曲がり（|c| φ² / 8、φ はその区間の回り）だけ広げて調べる
        /// （3 点の粗い版は、速い振りで箱の和が長く膨らみ、相手のそばを通るだけの掃きを落とせなかった）、(2) 箱を、probe の埋まったセルの箱
        /// （<see cref="VoxelGrid.OccupiedBounds"/>。掃きの間、probe のセルは減るだけ）にする。すべての箱が相手の埋まった箱の外なら、どの標本も触れない。
        /// </summary>
        private bool MissesOccupiedFine(VoxelGrid probeGrid, Quaternion q0, Vector3 t0, Vector3 t1)
        {
            if (probeGrid.OccupiedBounds() is not { } own)
            {
                return true; // an empty probe: nothing to touch
            }

            var (c0, h0) = own;
            var corner = Vector3.Abs(c0) + h0; // the farthest a cell lies from the grid's origin, per axis
            var bow = (corner.Length() * Angle * Angle / (8f * MissPieces * MissPieces)) + OccupiedSlack;
            Span<Vector3> lo = stackalloc Vector3[MissPieces + 1];
            Span<Vector3> hi = stackalloc Vector3[MissPieces + 1];
            for (var i = 0; i <= MissPieces; i++)
            {
                var s = (float)i / MissPieces;
                var q = Angle > 1e-7f ? Quaternion.CreateFromAxisAngle(Axis, Angle * s) * q0 : q0;
                var m = Matrix4x4.CreateFromQuaternion(q);
                var extent = new Vector3(
                    (MathF.Abs(m.M11) * h0.X) + (MathF.Abs(m.M21) * h0.Y) + (MathF.Abs(m.M31) * h0.Z),
                    (MathF.Abs(m.M12) * h0.X) + (MathF.Abs(m.M22) * h0.Y) + (MathF.Abs(m.M32) * h0.Z),
                    (MathF.Abs(m.M13) * h0.X) + (MathF.Abs(m.M23) * h0.Y) + (MathF.Abs(m.M33) * h0.Z));
                var center = Vector3.Lerp(t0, t1, s) + Vector3.Transform(c0, q);
                (lo[i], hi[i]) = (center - extent, center + extent);
            }

            var slack = new Vector3(bow);
            for (var i = 0; i < MissPieces; i++)
            {
                var a = Vector3.Min(lo[i], lo[i + 1]) - slack;
                var b = Vector3.Max(hi[i], hi[i + 1]) + slack;
                var outside = a.X > OccupiedHi.X || b.X < OccupiedLo.X || a.Y > OccupiedHi.Y || b.Y < OccupiedLo.Y || a.Z > OccupiedHi.Z || b.Z < OccupiedLo.Z;
                if (!outside)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>The field grid's centre in the probe grid's frame, for the probe's pose (<paramref name="q"/>, <paramref name="t"/>) in the field frame.</summary>
        private static Vector3 FieldOrigin(Quaternion q, Vector3 t) => Vector3.Transform(-t, Quaternion.Conjugate(q));

        /// <summary>The least distance from a box of <paramref name="half"/> (at the origin) to the segment from
        /// <paramref name="a"/> to <paramref name="b"/>, from below: the nearer end's distance, less the segment's length.</summary>
        private static float BoxDistance(Vector3 half, Vector3 a, Vector3 b)
        {
            static float Outside(Vector3 half, Vector3 p) => Vector3.Max(Vector3.Abs(p) - half, Vector3.Zero).Length();
            return MathF.Min(Outside(half, a), Outside(half, b)) - Vector3.Distance(a, b);
        }
    }

    /// <summary>
    /// One step's sweep of the probe's cells through the field's grid. Everything is in the field's grid frame at the end
    /// of the step (the field "stands still"; the probe moves relative to it from its pose before the step to its pose now).
    /// </summary>
    private sealed class Sweep
    {
        private readonly VoxelBody _probe;
        private readonly VoxelBody _field;
        private readonly BodyState _probeNow;
        private readonly BodyState _fieldNow;
        private readonly Quaternion _q0;
        private readonly Vector3 _axis;
        private readonly float _angle;
        private readonly Vector3 _t0;
        private readonly Vector3 _t1;
        // The candidate cells: the first _cellCount entries of these arrays (reused from sweep to sweep on a thread, so they may be longer, and hold stale
        // cells past the count; a sweep is over before the next one begins).
        private int[] _cellIndex;
        private Vector3[] _cellCenter;
        private int _cellCount;
        private readonly float _sample;
        private readonly int _samples;
        private readonly float _advance;
        private readonly Vector3 _drive;

        /// <summary>Whether a face of the field that held passes the blow on beneath it (see <see cref="Resolve"/>'s pressBeneath).</summary>
        private readonly bool _pressBeneath;

        /// <summary>Mass behind each side that counts only in the energy spent cutting (see <see cref="Resolve"/>'s blowBehindA).</summary>
        private readonly float _blowBehindProbe;
        private readonly float _blowBehindField;

        /// <summary>The probe's edge wedge (<see cref="VoxelBody.Edge"/>) when the field is not a blade too (two edges meeting keep the whole-cell contact), else null.</summary>
        private readonly EdgeSection? _edge;

        /// <summary>Mass joined behind the probe / the field through joints (see <see cref="Resolve"/>'s massBehind).</summary>
        private readonly float _probeBehind;
        private readonly float _fieldBehind;

        /// <summary>Field cells broken during this sweep, with what they were. They stay in the way (and cost work) until
        /// the step is over: a fine edge crossing a coarse cell pays for the whole crossing, not only the moment it enters.</summary>
        private Dictionary<int, byte>? _brokenField; // made with the first cell broken

        /// <summary>The same cells as <see cref="_brokenField"/>, as marks the kernels read: a field cell broken during this sweep holds <see cref="_brokenMark"/>.
        /// One array per thread, reused by every sweep (a sweep is over before the next one begins), so a new sweep needs only a new mark.</summary>
        private readonly int[] _brokenStamp;
        private readonly int _brokenMark;

        /// <summary>What a field cell marked in <see cref="_brokenStamp"/> was (read only where the mark is this sweep's), for the kernels.</summary>
        private readonly byte[] _brokenWas;

        [ThreadStatic]
        private static byte[]? _brokenWasScratch;

        [ThreadStatic]
        private static int[]? _brokenStampScratch;

        [ThreadStatic]
        private static int _brokenStampCounter;

        /// <summary>The overlap kernel's constants for this sweep (<see cref="OverlapKernel"/>).</summary>
        private readonly OverlapKernel.Sweep _kernelSweep;

        public Sweep(VoxelBody probe, VoxelBody field, in Passage passage, bool shortcuts, Vector3 drive, float probeBehind, float fieldBehind, bool pressBeneath, float blowBehindProbe, float blowBehindField, bool wholeCellEdge)
        {
            _blowBehindProbe = MathF.Max(0f, blowBehindProbe);
            _blowBehindField = MathF.Max(0f, blowBehindField);
            _edge = wholeCellEdge || field.Edge is not null ? null : probe.Edge;
            _pressBeneath = pressBeneath;
            _drive = drive;
            _probeBehind = MathF.Max(0f, probeBehind);
            _fieldBehind = MathF.Max(0f, fieldBehind);
            _probe = probe;
            _field = field;
            (_probeNow, _fieldNow) = (passage.ProbeNow, passage.FieldNow);
            (_q0, _t0, _t1, _axis, _angle) = (passage.Q0, passage.T0, passage.T1, passage.Axis, passage.Angle);
            (_sample, _samples, _advance) = (passage.Sample, passage.Samples, passage.Advance);
            (_occupiedLo, _occupiedHi, Far) = (passage.OccupiedLo, passage.OccupiedHi, passage.Far);
            _shortcuts = shortcuts;
            var reach = passage.Reach;
            (_brickStart, _brickSlots, _brickCenter, _brickRadius, _brickCount) = ([], [], [], [], 0);
            (_fieldDistance, _brickClearAt, _brickClearSpan) = (null, [], []);
            (_cellIndex, _cellCenter, _cellCount) = ([], [], 0);
            if (!Far && _shortcuts)
            {
                // The kernel path: the candidates and their bricks are the pair kernel's (PairKernel.Prepare, inside the blow's run); here only what
                // the CPU must make for it: the four poses of the candidate search, the probe's filled cells, the field's distance field.
                _kernelFilled = FilledCellsKernel(probe.Grid);
                _candidateConsts = CandidateConstsFor(reach);
                _fieldDistance = VoxelDistance.Of(field.Grid);
                _fieldMinCell = MinCell(field.Grid);
            }
            else if (!Far)
            {
                var candidatesStart = StepProfile.Begin();
                LazyBricks.Clear();
                (_cellIndex, _cellCenter, _cellCount) = Candidates(FilledCells(probe.Grid), reach);
                StepProfile.End(StepProfile.Slot.SetupCandidates, candidatesStart);
                StepProfile.Count(StepProfile.Counter.NearSweeps, 1);
                StepProfile.Count(StepProfile.Counter.Candidates, _cellCount);
                if (_cellCount > 0)
                {
                    (_brickStart, _brickSlots, _brickCenter, _brickRadius, _brickCount) = BuildBricks();
                    (_brickClearAt, _brickClearSpan) = (BrickScratch.ClearAt, BrickScratch.ClearSpan);
                    _fieldDistance = VoxelDistance.Of(field.Grid);
                    _fieldMinCell = MinCell(field.Grid);
                }
            }

            var fieldCells = field.Grid.CellCount;
            if (_brokenStampScratch is null || _brokenStampScratch.Length < fieldCells)
            {
                _brokenStampScratch = new int[Math.Max(fieldCells, 2 * (_brokenStampScratch?.Length ?? 512))];
                _brokenWasScratch = new byte[_brokenStampScratch.Length];
                _brokenStampCounter = 0;
            }

            if (++_brokenStampCounter == int.MaxValue)
            {
                Array.Clear(_brokenStampScratch);
                _brokenStampCounter = 1;
            }

            (_brokenStamp, _brokenMark, _brokenWas) = (_brokenStampScratch, _brokenStampCounter, _brokenWasScratch!);
            _kernelSweep = new OverlapKernel.Sweep
            {
                Field = KGrid.Of(field.Grid),
                OccupiedLo = KVec3.From(_occupiedLo),
                OccupiedHi = KVec3.From(_occupiedHi),
                Advance = _advance,
                FieldMinCell = _fieldMinCell,
                CellCount = _cellCount,
                BrickCount = _brickCount,
                Shortcuts = _shortcuts ? 1 : 0,
                BrokenStamp = _brokenMark,
            };
        }

        /// <summary>
        /// 2026-11-29（性能、結果を変えない）: 塊（とその上の束）が、標本 <c>ClearAt</c> から <c>ClearSpan</c> 標本の間（前後とも）は、どのセルも埋まった場の
        /// セルに入れないと分かっている。1 標本で動く量は <see cref="_advance"/> 以下（どのセルも、回りの弧と平行移動の和が travel / samples を超えない）なので、
        /// 場の埋まったセルまでの下限の距離（<see cref="VoxelDistance"/> と埋まったセルの箱）から塊の半径を引いた残りを、その量で割った数の標本だけ触れない。
        /// 掃きの間、場のセルは減るだけ（壊れたセルも距離場を作ったときには埋まっていた）なので、下限はずっと保たれる。
        /// </summary>
        private int[] _brickClearAt;
        private int[] _brickClearSpan;
        private readonly byte[]? _fieldDistance;
        private readonly float _fieldMinCell;

        /// <summary>Whether the exact shortcuts are on (off on the reference path: <see cref="ReferencePath"/>).</summary>
        private readonly bool _shortcuts;

        /// <summary>Slack [m] on the clearance: far above the float rounding of a rotated point (about 1e-7 m), far below a cell.</summary>
        private const float ClearSlack = 1e-4f;

        /// <summary>Whether a chunk's sphere (field frame) at sample <paramref name="k"/> stays clear of every filled field cell this sample and,
        /// if so, for how many samples either way (<see cref="_brickClearAt"/>).</summary>
        private bool Clear(Vector3 center, float radius, int k, ref int at, ref int span)
        {
            if (!_shortcuts)
            {
                return false;
            }

            var outside = Vector3.Max(Vector3.Max(_occupiedLo - center, center - _occupiedHi), Vector3.Zero).Length();
            var inside = VoxelDistance.LowerDistance(_field.Grid, _fieldDistance!, center, _fieldMinCell);
            var gap = MathF.Max(outside, inside) - radius - ClearSlack;
            if (!(gap > 0f))
            {
                return false;
            }

            at = k;
            span = _advance > 0f ? (int)MathF.Min(gap / _advance, 1 << 20) : 1 << 20;
            return true;
        }

        /// <summary>The box (field frame) around the field's filled cells at the start of the sweep, widened by <see cref="Passage.OccupiedSlack"/>.
        /// The sweep only removes field cells, so every cell it can touch (or has broken) lies in it.</summary>
        private readonly Vector3 _occupiedLo;
        private readonly Vector3 _occupiedHi;

        /// <summary>Whether the sphere (field frame) lies wholly outside the field's occupied box.</summary>
        private bool OutsideOccupied(Vector3 center, float radius) =>
            center.X - radius > _occupiedHi.X || center.X + radius < _occupiedLo.X
            || center.Y - radius > _occupiedHi.Y || center.Y + radius < _occupiedLo.Y
            || center.Z - radius > _occupiedHi.Z || center.Z + radius < _occupiedLo.Z;

        /// <summary>The two never come near each other this step.</summary>
        public bool Far { get; }

        /// <summary>
        /// The probe cells that can come near the field's box at all during the sweep (and the give's look past it): each
        /// cell's path, sampled at the start, middle, end and a half step on, boxed and widened by how far a turning path
        /// bows out between samples, must meet the field's box. Saves sampling the whole probe (a sword) every time.
        /// </summary>
        [ThreadStatic]
        private static ulong[]? FoundBuffer;

        [ThreadStatic]
        private static int[]? CandidateIndexBuffer;

        [ThreadStatic]
        private static Vector3[]? CandidateCenterBuffer;

        private (int[] Index, Vector3[] Center, int Count) Candidates(FilledSet all, float reach)
        {
            var half = _field.Grid.HalfExtents + new Vector3(MaxCell(_field.Grid) + MaxCell(_probe.Grid));
            var bow = (reach * _angle * _angle / 8f) + (0.5f * travelStep());
            var (q0, t0) = Pose(0);
            var (q1, t1) = Pose(_samples / 2);
            var (q2, t2) = Pose(_samples);
            var (q3, t3) = Pose(_samples + (_samples / 2) + MaxLookahead);
            // The cells that meet, as bits in cell order (a buffer reused from sweep to sweep, cleared to the words this grid needs).
            var words = (all.Index.Length + 63) / 64;
            var found = FoundBuffer is { } buffer && buffer.Length >= words ? buffer : (FoundBuffer = new ulong[Math.Max(words, 1024)]);
            Array.Clear(found, 0, words);
            var foundCount = 0;
            bool Meets(Vector3 lo, Vector3 hi, float widen) =>
                lo.X - widen <= half.X && hi.X + widen >= -half.X && lo.Y - widen <= half.Y && hi.Y + widen >= -half.Y && lo.Z - widen <= half.Z && hi.Z + widen >= -half.Z;

            foreach (var brick in all.Bricks)
            {
                // Every cell centre in the brick lies within its sphere, so a brick whose sphere's path misses the field's box
                // has no cell that meets it.
                var blo = new Vector3(float.MaxValue);
                var bhi = new Vector3(float.MinValue);
                var b0 = Vector3.Transform(brick.Center, q0) + t0;
                var b1 = Vector3.Transform(brick.Center, q1) + t1;
                var b2 = Vector3.Transform(brick.Center, q2) + t2;
                var b3 = Vector3.Transform(brick.Center, q3) + t3;
                blo = Vector3.Min(Vector3.Min(Vector3.Min(Vector3.Min(blo, b0), b1), b2), b3);
                bhi = Vector3.Max(Vector3.Max(Vector3.Max(Vector3.Max(bhi, b0), b1), b2), b3);

                if (!Meets(blo, bhi, bow + brick.Radius))
                {
                    continue;
                }

                // A brick whose sphere at the start of the step lies inside the field's box (widened by the bow): every cell's start
                // point is inside it, so every cell meets (TestCell would take them all). Take them without the per-cell transforms; their
                // part of the reach box is summed only if a contact needs it (EnsureReach, the same sums as TestCell).
                var inside = half + new Vector3(bow - brick.Radius - InsideSlack);
                if (MathF.Abs(b0.X) <= inside.X && MathF.Abs(b0.Y) <= inside.Y && MathF.Abs(b0.Z) <= inside.Z)
                {
                    for (var i = brick.Start; i < brick.Start + brick.Count; i++)
                    {
                        var r = all.Rank[i];
                        found[r >> 6] |= 1UL << (r & 63);
                    }

                    foundCount += brick.Count;
                    LazyBricks.Add(brick);
                    continue;
                }

                for (var i = brick.Start; i < brick.Start + brick.Count; i++)
                {
                    TestCell(i);
                }
            }

            if (LazyBricks.Count > 0)
            {
                (_lazyAll, _lazyPoses, _lazyBow) = (all, (q0, t0, q1, t1, q2, t2, q3, t3), bow);
            }

            // In cell order, as without the bricks (which cells are tried first decides what breaks first).
            if (CandidateIndexBuffer is not { } indexArray || indexArray.Length < foundCount)
            {
                indexArray = CandidateIndexBuffer = new int[Math.Max(foundCount, 1024)];
                CandidateCenterBuffer = new Vector3[indexArray.Length];
            }

            var centerArray = CandidateCenterBuffer!;
            var n = 0;
            for (var w = 0; w < words; w++)
            {
                for (var bits = found[w]; bits != 0; bits &= bits - 1)
                {
                    var r = (w * 64) + System.Numerics.BitOperations.TrailingZeroCount(bits);
                    indexArray[n] = all.RankIndex[r];
                    centerArray[n] = all.RankCenter[r];
                    n++;
                }
            }

            return (indexArray, centerArray, foundCount);

            void TestCell(int i)
            {
                var c = all.Center[i];
                var p0 = Vector3.Transform(c, q0) + t0;
                var p1 = Vector3.Transform(c, q1) + t1;
                var p2 = Vector3.Transform(c, q2) + t2;
                var p3 = Vector3.Transform(c, q3) + t3;
                var lo = Vector3.Min(Vector3.Min(p0, p1), Vector3.Min(p2, p3));
                var hi = Vector3.Max(Vector3.Max(p0, p1), Vector3.Max(p2, p3));
                if (Meets(lo, hi, bow))
                {
                    var r = all.Rank[i];
                    found[r >> 6] |= 1UL << (r & 63);
                    foundCount++;
                    _reachLo = Vector3.Min(_reachLo, lo - new Vector3(bow));
                    _reachHi = Vector3.Max(_reachHi, hi + new Vector3(bow));
                }
            }

            float travelStep() => _advance * (MaxLookahead + 1);
        }

        /// <summary>Slack [m] on the test that a brick lies inside the field's box: far above float rounding, far below a cell.</summary>
        private const float InsideSlack = SetupKernel.InsideSlack;

        /// <summary>The bricks Candidates took whole (their cells' part of the reach box not summed yet: <see cref="EnsureReach"/>).
        /// Per thread, cleared by each sweep (a sweep is over before the next one begins).</summary>
        [ThreadStatic]
        private static List<Brick>? _lazyBricks;

        private static List<Brick> LazyBricks => _lazyBricks ??= [];

        private FilledSet? _lazyAll;
        private (Quaternion Q0, Vector3 T0, Quaternion Q1, Vector3 T1, Quaternion Q2, Vector3 T2, Quaternion Q3, Vector3 T3) _lazyPoses;
        private float _lazyBow;

        /// <summary>Adds the cells of the bricks Candidates took whole to the reach box, with the same sums as its TestCell.</summary>
        private void EnsureReach()
        {
            if (_lazyAll is not { } all)
            {
                return;
            }

            var (q0, t0, q1, t1, q2, t2, q3, t3) = _lazyPoses;
            var bow = _lazyBow;
            foreach (var brick in LazyBricks)
            {
                for (var i = brick.Start; i < brick.Start + brick.Count; i++)
                {
                    var c = all.Center[i];
                    var p0 = Vector3.Transform(c, q0) + t0;
                    var p1 = Vector3.Transform(c, q1) + t1;
                    var p2 = Vector3.Transform(c, q2) + t2;
                    var p3 = Vector3.Transform(c, q3) + t3;
                    var lo = Vector3.Min(Vector3.Min(p0, p1), Vector3.Min(p2, p3));
                    var hi = Vector3.Max(Vector3.Max(p0, p1), Vector3.Max(p2, p3));
                    _reachLo = Vector3.Min(_reachLo, lo - new Vector3(bow));
                    _reachHi = Vector3.Max(_reachHi, hi + new Vector3(bow));
                }
            }

            _lazyAll = null;
        }

        /// <summary>Probe cells per side of a spatial brick of candidates (see <see cref="BuildBricks"/>).</summary>
        private const int BrickSide = SetupKernel.CandidateBrick;

        /// <summary>Slack [m] added to a brick's radius so float rounding of the rotated centre can never skip a brick that holds a cell inside the field.</summary>
        private const float ChunkSlack = SetupKernel.ChunkSlack;

        // The candidate cells grouped by place (the first _brickCount entries of arrays reused from sweep to sweep on a thread):
        // brick b holds the slots _brickSlots[_brickStart[b] .. _brickStart[b + 1]), and its cells' centres lie in the sphere
        // (_brickCenter[b], probe frame; _brickRadius[b]).
        private int[] _brickStart;
        private int[] _brickSlots;
        private Vector3[] _brickCenter;
        private float[] _brickRadius;
        private int _brickCount;

        /// <summary>Arrays for the bricks, kept on the thread and grown as needed (a sweep is over before the next begins).</summary>
        private sealed class BrickBuffers
        {
            public int[] Start = new int[64];
            public int[] Slots = new int[64];
            public Vector3[] Center = new Vector3[64];
            public float[] Radius = new float[64];
            public int[] ClearAt = new int[64];
            public int[] ClearSpan = new int[64];
            public int[] CountById = new int[64];
            public int[] IdOfSlot = new int[64];
            public int[] Used = new int[64];
            public ulong[] Live = new ulong[16];
            public int[] BrickLive = new int[64];
            public int[] SlotField = new int[64];
            public int[] HitSlot = new int[64];
            public int[] HitField = new int[64];
            public Vector3[] HitAt = new Vector3[64];
            public int[] GroupCounts = new int[2];
            public int[] Fill = new int[64];
            public readonly int[] Shared = new int[1];
        }

        [ThreadStatic]
        private static BrickBuffers? _brickScratch;

        /// <summary>The candidates kernel's scratch (per thread, reused: a sweep is over before the next begins).</summary>
        private sealed class SetupBuffers
        {
            public int[] BrickState = new int[64];
            public int[] Met = new int[1024];
            public ulong[] Found = new ulong[16];
            public readonly Vector3[] ThreadLo = new Vector3[1];
            public readonly Vector3[] ThreadHi = new Vector3[1];
            public readonly int[] Shared = new int[2];

            public void Ensure(int cells, int bricks)
            {
                if (BrickState.Length < bricks)
                {
                    BrickState = new int[Math.Max(bricks, 2 * BrickState.Length)];
                }

                if (Met.Length < cells)
                {
                    Met = new int[Math.Max(cells, 2 * Met.Length)];
                }

                var words = (cells + 63) >> 6;
                if (Found.Length < words)
                {
                    Found = new ulong[Math.Max(words, 2 * Found.Length)];
                }
            }
        }

        [ThreadStatic]
        private static SetupBuffers? _setupScratch;

        private static SetupBuffers SetupScratch => _setupScratch ??= new SetupBuffers();

        private static BrickBuffers BrickScratch => _brickScratch ??= new BrickBuffers();

        /// <summary>
        /// 2026-11-29（性能、結果を変えない）: 候補のセルを、探りの格子の <see cref="BrickSide"/> 角の箱ごとにまとめる（前は番号の順に 16 個ずつ: 細長い刃では
        /// 塊が刃に沿った線になり、球が大きくて飛ばせなかった）。標本ごとに箱の球で飛ばし、残った箱のセルを番号の順のビットに立ててから番号の順に調べる
        /// ので、触れたセルの並びは全部のセルを順に調べたときと同じ。
        /// </summary>
        private (int[] Start, int[] Slots, Vector3[] Center, float[] Radius, int Count) BuildBricks()
        {
            var buffers = BrickScratch;
            var grid = _probe.Grid;
            var (nx, ny, nz) = grid.Dimensions;
            var (bx, by, bz) = ((nx + BrickSide - 1) / BrickSide, (ny + BrickSide - 1) / BrickSide, (nz + BrickSide - 1) / BrickSide);
            var ids = bx * by * bz;
            if (buffers.CountById.Length < ids)
            {
                buffers.CountById = new int[Math.Max(ids, 2 * buffers.CountById.Length)];
            }

            if (buffers.IdOfSlot.Length < _cellCount)
            {
                var length = Math.Max(_cellCount, 2 * buffers.IdOfSlot.Length);
                buffers.IdOfSlot = new int[length];
                buffers.Slots = new int[length];
            }

            // Count the cells of each brick, and number the bricks in the order they first appear.
            var used = 0;
            for (var s = 0; s < _cellCount; s++)
            {
                var (x, y, z) = grid.Coordinates(_cellIndex[s]);
                var id = (x / BrickSide) + (bx * ((y / BrickSide) + (by * (z / BrickSide))));
                buffers.IdOfSlot[s] = id;
                if (buffers.CountById[id]++ == 0)
                {
                    if (buffers.Used.Length <= used)
                    {
                        Array.Resize(ref buffers.Used, 2 * buffers.Used.Length);
                    }

                    buffers.Used[used++] = id;
                }
            }

            if (buffers.Start.Length < used + 1)
            {
                var length = Math.Max(used + 1, 2 * buffers.Start.Length);
                buffers.Start = new int[length];
                buffers.Center = new Vector3[length];
                buffers.Radius = new float[length];
                buffers.ClearAt = new int[length];
                buffers.ClearSpan = new int[length];
            }

            // Starts in that order; CountById becomes the brick's number (the counts are read back first).
            var start = 0;
            for (var b = 0; b < used; b++)
            {
                var id = buffers.Used[b];
                buffers.Start[b] = start;
                start += buffers.CountById[id];
                buffers.CountById[id] = b;
            }

            buffers.Start[used] = start;
            Span<int> fill = used <= 512 ? stackalloc int[used] : new int[used];
            fill.Clear();
            for (var s = 0; s < _cellCount; s++)
            {
                var b = buffers.CountById[buffers.IdOfSlot[s]];
                buffers.Slots[buffers.Start[b] + fill[b]++] = s;
            }

            for (var b = 0; b < used; b++)
            {
                var lo = new Vector3(float.MaxValue);
                var hi = new Vector3(float.MinValue);
                for (var j = buffers.Start[b]; j < buffers.Start[b + 1]; j++)
                {
                    lo = Vector3.Min(lo, _cellCenter[buffers.Slots[j]]);
                    hi = Vector3.Max(hi, _cellCenter[buffers.Slots[j]]);
                }

                var mid = (lo + hi) * 0.5f;
                var far = 0f;
                for (var j = buffers.Start[b]; j < buffers.Start[b + 1]; j++)
                {
                    far = MathF.Max(far, Vector3.Distance(_cellCenter[buffers.Slots[j]], mid));
                }

                buffers.Center[b] = mid;
                buffers.Radius[b] = far + ChunkSlack;
                buffers.CountById[buffers.Used[b]] = 0; // back to zero for the next sweep
            }

            Array.Fill(buffers.ClearAt, int.MinValue / 2, 0, used);
            return (buffers.Start, buffers.Slots, buffers.Center, buffers.Radius, used);
        }

        /// <summary>The kernel path's probe filled cells (<see cref="FilledCellsKernel"/>) and the candidate search's constants (null / default when far
        /// or on the reference path).</summary>
        private readonly KernelFilled? _kernelFilled;
        private readonly SetupKernel.CandidateConsts _candidateConsts;

        /// <summary>
        /// The constants of <see cref="SetupKernel.Candidates"/> (<see cref="Candidates"/> on the kernel path, bit for bit): the field's box widened by a
        /// cell of each grid, the bow, the probe's poses at the start, the middle, the end and a half step past the look-ahead (sin and cos: the CPU's).
        /// </summary>
        private SetupKernel.CandidateConsts CandidateConstsFor(float reach)
        {
            var bow = (reach * _angle * _angle / 8f) + (0.5f * (_advance * (MaxLookahead + 1)));
            var (q0, t0) = Pose(0);
            var (q1, t1) = Pose(_samples / 2);
            var (q2, t2) = Pose(_samples);
            var (q3, t3) = Pose(_samples + (_samples / 2) + MaxLookahead);
            var all = _kernelFilled!;
            return new SetupKernel.CandidateConsts
            {
                Half = KVec3.From(_field.Grid.HalfExtents + new Vector3(MaxCell(_field.Grid) + MaxCell(_probe.Grid))),
                Bow = bow,
                Path = new KPath4
                {
                    Q0 = KQuat.From(q0),
                    Q1 = KQuat.From(q1),
                    Q2 = KQuat.From(q2),
                    Q3 = KQuat.From(q3),
                    T0 = KVec3.From(t0),
                    T1 = KVec3.From(t1),
                    T2 = KVec3.From(t2),
                    T3 = KVec3.From(t3),
                },
                Bricks = all.Bricks,
                Cells = all.Count,
            };
        }

        /// <summary>
        /// Sizes this thread's candidate, brick, overlap and blow buffers for every filled cell of the probe (the candidates are the pair kernel's: their
        /// count is known only inside it), and points the sweep's cell and brick arrays at them.
        /// </summary>
        private void EnsurePairBuffers()
        {
            var all = _kernelFilled!;
            var cells = all.Count;
            SetupScratch.Ensure(cells, all.Bricks);
            var reach = ReachScratch;
            if (reach.Start.Length < all.Bricks)
            {
                var length = Math.Max(all.Bricks, 2 * reach.Start.Length);
                (reach.Start, reach.Count) = (new int[length], new int[length]);
            }

            if (CandidateIndexBuffer is not { } indexArray || indexArray.Length < cells)
            {
                indexArray = CandidateIndexBuffer = new int[Math.Max(cells, 1024)];
                CandidateCenterBuffer = new Vector3[indexArray.Length];
            }

            var buffers = BrickScratch;
            var ids = SetupKernel.LatticeSize(KGrid.Of(_probe.Grid), SetupKernel.CandidateBrick);
            if (buffers.CountById.Length < ids)
            {
                buffers.CountById = new int[Math.Max(ids, 2 * buffers.CountById.Length)];
            }

            if (buffers.IdOfSlot.Length < cells)
            {
                var length = Math.Max(cells, 2 * buffers.IdOfSlot.Length);
                buffers.IdOfSlot = new int[length];
                buffers.Slots = new int[length];
            }

            var most = Math.Min(ids, cells);
            if (buffers.Used.Length < most)
            {
                var length = Math.Max(most, 2 * buffers.Used.Length);
                (buffers.Used, buffers.Fill) = (new int[length], new int[length]);
            }

            if (buffers.Start.Length < most + 1)
            {
                var length = Math.Max(most + 1, 2 * buffers.Start.Length);
                buffers.Start = new int[length];
                buffers.Center = new Vector3[length];
                buffers.Radius = new float[length];
                buffers.ClearAt = new int[length];
                buffers.ClearSpan = new int[length];
            }

            (_cellIndex, _cellCenter) = (indexArray, CandidateCenterBuffer!);
            (_brickStart, _brickSlots, _brickCenter, _brickRadius) = (buffers.Start, buffers.Slots, buffers.Center, buffers.Radius);
            (_brickClearAt, _brickClearSpan) = (buffers.ClearAt, buffers.ClearSpan);
            (_capacityCells, _capacityBricks) = (cells, most);
        }

        /// <summary>How many candidate cells and bricks this thread's buffers hold for the pair kernel (<see cref="EnsurePairBuffers"/>).</summary>
        private int _capacityCells;
        private int _capacityBricks;

        /// <summary>The candidate search's and the bricks' views (<see cref="SetupKernel.Candidates"/>, <see cref="SetupKernel.Bricks"/>) over the probe's
        /// filled cells and this thread's buffers (sized by <see cref="EnsurePairBuffers"/>).</summary>
        private (SetupKernel.CandidateViews<ArrayKView<int>, ArrayKView<float>, Vector3KView, ArrayKView<ulong>> C,
            SetupKernel.BrickViews<ArrayKView<int>, ArrayKView<float>, Vector3KView> B, ArrayKView<int> Shared) SetupViewsOf()
        {
            var all = _kernelFilled!;
            var s = SetupScratch;
            var reach = ReachScratch;
            var buffers = BrickScratch;
            var c = new SetupKernel.CandidateViews<ArrayKView<int>, ArrayKView<float>, Vector3KView, ArrayKView<ulong>>
            {
                BrickStart = new(all.BrickStart),
                BrickCount = new(all.BrickCount),
                Rank = new(all.Rank),
                RankIndex = new(all.RankIndex),
                BrickCenter = new(all.BrickCenter),
                Center = new(all.Center),
                RankCenter = new(all.RankCenter),
                BrickRadius = new(all.BrickRadius),
                BrickState = new(s.BrickState),
                Met = new(s.Met),
                Found = new(s.Found),
                ThreadLo = new(s.ThreadLo),
                ThreadHi = new(s.ThreadHi),
                Shared = new(s.Shared),
                CellIndex = new(_cellIndex),
                CellCenter = new(_cellCenter),
                LazyStart = new(reach.Start),
                LazyCount = new(reach.Count),
            };
            var b = new SetupKernel.BrickViews<ArrayKView<int>, ArrayKView<float>, Vector3KView>
            {
                CellIndex = new(_cellIndex),
                CellCenter = new(_cellCenter),
                CountById = new(buffers.CountById),
                IdOfSlot = new(buffers.IdOfSlot),
                Used = new(buffers.Used),
                Fill = new(buffers.Fill),
                Start = new(buffers.Start),
                Slots = new(buffers.Slots),
                ClearAt = new(buffers.ClearAt),
                Center = new(buffers.Center),
                Radius = new(buffers.Radius),
            };
            return (c, b, new ArrayKView<int>(buffers.Shared));
        }

        /// <summary>The live-cell bits for one sample (slot order), cleared.</summary>
        private ulong[] LiveBits()
        {
            var buffers = BrickScratch;
            var words = (_cellCount + 63) >> 6;
            if (buffers.Live.Length < words)
            {
                buffers.Live = new ulong[Math.Max(words, 2 * buffers.Live.Length)];
            }
            else
            {
                Array.Clear(buffers.Live, 0, words);
            }

            return buffers.Live;
        }

        /// <summary>Sets the bits of brick <paramref name="b"/>'s slots.</summary>
        private void MarkBrick(ulong[] live, int b)
        {
            for (var j = _brickStart[b]; j < _brickStart[b + 1]; j++)
            {
                var s = _brickSlots[j];
                live[s >> 6] |= 1UL << (s & 63);
            }
        }

        /// <summary>The box (field frame) the candidate probe cells sweep through: only field cells in it can be touched.</summary>
        private Vector3 _reachLo = new(float.MaxValue);
        private Vector3 _reachHi = new(float.MinValue);

        public static float MaxCell(VoxelGrid grid) => MathF.Max(grid.CellSize.X, MathF.Max(grid.CellSize.Y, grid.CellSize.Z));

        public static (Quaternion Rotation, Vector3 Translation) Relative(Matrix4x4 probeToWorld, Matrix4x4 fieldToWorld)
        {
            Matrix4x4.Invert(fieldToWorld, out var worldToField);
            Matrix4x4.Decompose(probeToWorld * worldToField, out _, out var rotation, out var translation);
            return (Quaternion.Normalize(rotation), translation);
        }

        /// <summary>The probe's pose in the field's frame at sample <paramref name="k"/> (0 = before the step,
        /// <see cref="_samples"/> = now; past that, the motion carried on).</summary>
        private (Quaternion Rotation, Vector3 Translation) Pose(int k)
        {
            var t = (float)k / _samples;
            var turn = _angle > 1e-7f ? Quaternion.CreateFromAxisAngle(_axis, _angle * t) : Quaternion.Identity;
            return (turn * _q0, Vector3.Lerp(_t0, _t1, t));
        }

        private static readonly List<(int Slot, int Field, Vector3 At)> NoOverlaps = [];

        // The overlap lists one Run uses (one per sample that touches), lent from a per-thread pool and given back when the next Run
        // starts: a contact makes a list per sample it touches, and a blade resting in a notch touches on every sample of every step.
        // Every list lives only within the Run that leased it (Run is the only caller of Overlaps, and does not nest).
        [ThreadStatic]
        private static List<List<(int Slot, int Field, Vector3 At)>>? _overlapPool;

        private int _leased;

        private List<(int Slot, int Field, Vector3 At)> Lease()
        {
            var pool = _overlapPool ??= [];
            if (_leased == pool.Count)
            {
                pool.Add([]);
            }

            var list = pool[_leased++];
            list.Clear();
            return list;
        }

        /// <summary>The probe cells inside a filled field cell at sample <paramref name="k"/> (field frame): (probe cell slot, field cell
        /// index, probe cell centre in the field frame).</summary>
        private List<(int Slot, int Field, Vector3 At)> OverlapsOrNone(int k) => _cellCount == 0 ? NoOverlaps : OverlapsReference(k);

        /// <summary>The same as the overlap kernel (<see cref="OverlapKernel.Run"/>) on the reference path (<see cref="ReferencePath"/>: no shortcuts, <see cref="Vector3.Transform(Vector3, Quaternion)"/>
        /// itself): the code the kernel replaced, kept as the oracle the tests compare the kernel against.</summary>
        private List<(int Slot, int Field, Vector3 At)> OverlapsReference(int k)
        {
            var (q, t) = Pose(k);
            var stamp = StampFor(k);
            List<(int Slot, int Field, Vector3 At)>? hits = null;
            var grid = _field.Grid;
            var half = grid.HalfExtents;
            var live = LiveBits();
            var any = false;
            for (var b = 0; b < _brickCount; b++)
            {
                // Known clear of the field's filled cells over a span of samples around this one (see Clear).
                if (Math.Abs(k - _brickClearAt[b]) <= _brickClearSpan[b])
                {
                    StepProfile.Count(StepProfile.Counter.ChunksCleared, 1);
                    continue;
                }

                // A brick whose sphere is wholly outside the field's grid (or its filled cells' box) holds no cell that is inside it.
                var middle = Vector3.Transform(_brickCenter[b], q) + t;
                var reach = _brickRadius[b];
                if (MathF.Abs(middle.X) - reach > half.X || MathF.Abs(middle.Y) - reach > half.Y || MathF.Abs(middle.Z) - reach > half.Z
                    || OutsideOccupied(middle, reach))
                {
                    continue;
                }

                if (Clear(middle, reach, k, ref _brickClearAt[b], ref _brickClearSpan[b]))
                {
                    StepProfile.Count(StepProfile.Counter.ChunksCleared, 1);
                    continue;
                }

                StepProfile.Count(StepProfile.Counter.ChunksTested, 1);
                MarkBrick(live, b);
                any = true;
            }

            if (!any)
            {
                return NoOverlaps;
            }

            // In slot order (the order every cell would be tested in without the bricks).
            var slots = LiveSlots(live, out var count);
            Positions(slots, count, q, t, stamp);
            for (var j = 0; j < count; j++)
            {
                var i = slots[j];
                var p = _position[i] + Vector3.Zero;
                var f = grid.CellAt(p);
                if (f >= 0 && (grid.MaterialAt(f) != 0 || _brokenField?.ContainsKey(f) == true))
                {
                    (hits ??= Lease()).Add((i, f, p));
                }
            }

            return hits ?? NoOverlaps;
        }

        /// <summary>The area [m²] the overlapping probe cells cover across the blow (projected on the plane square to
        /// <paramref name="along"/>, field frame, in probe-cell-sized bins).</summary>
        private float AreaReference(List<(int Slot, int Field, Vector3 At)> overlaps, Vector3 along) => Area(overlaps, along, null, 0f);

        /// <summary>The same, over only the overlaps whose strength (<paramref name="strengths"/>, by index) is at least <paramref name="atLeast"/> (all if null).</summary>
        private float Area(List<(int Slot, int Field, Vector3 At)> overlaps, Vector3 along, float[]? strengths, float atLeast)
        {
            if (overlaps.Count == 0)
            {
                return 0f;
            }

            var u = Vector3.Normalize(Vector3.Cross(along, MathF.Abs(along.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY));
            var w = Vector3.Cross(along, u);
            var bin = MinCell(_probe.Grid);
            var bins = _areaBinsScratch ??= [];
            bins.Clear();
            for (var i = 0; i < overlaps.Count; i++)
            {
                if (strengths is not null && strengths[i] < atLeast)
                {
                    continue;
                }

                var at = overlaps[i].At;
                bins.Add(((int)MathF.Floor(Vector3.Dot(at, u) / bin), (int)MathF.Floor(Vector3.Dot(at, w) / bin)));
            }

            return bins.Count * bin * bin;
        }

        [ThreadStatic]
        private static HashSet<(int, int)>? _areaBinsScratch;

        [ThreadStatic]
        private static float[]? _strengthScratch;

        [ThreadStatic]
        private static float[]? _distinctScratch;

        public Hit? Run() => _shortcuts ? RunKernelPath() : RunReference();

        /// <summary>
        /// The contact on the kernel path (docs/plans/GPU_VOXEL_PLAN.md §7 段 A-5): the whole sweep as one kernel (<see cref="RunKernel.Blow"/>, here as
        /// one thread: the scan, the contact and its face, the effective masses from the bodies' copies, the heightfield, the blow), with what only the
        /// CPU can give it made first (the probe's pose at every sample: sin and cos; the bodies' state, masses and inertia; buffers and marks), then
        /// what only the CPU can do: the grids' bookkeeping replayed from the kernel's cell edits, the impulses and the shift written to the physics as
        /// the kernel worked them out, the masses. The same as <see cref="RunReference"/> bit for bit.
        /// </summary>
        private Hit? RunKernelPath()
        {
            if (Far)
            {
                return null;
            }

            // The whole kernel is timed as RunCut (the candidates, their bricks, the scan, overlaps, holds, heightfield, patches and crush are inside
            // it; docs/PERFORMANCE.md §10).
            var kernelStart = StepProfile.Begin();
            var outcome = RunPair();
            StepProfile.End(StepProfile.Slot.RunCut, kernelStart);
            return Finish(outcome, RunScratch.Events.Items);
        }

        /// <summary>
        /// Whether no filled probe cell's centre lies in a filled field cell at any sample: the scan's answer (<see cref="RunKernel.Blow"/>) for a pair
        /// that misses, without gathering and sorting its candidates first (most pairs that come near miss: docs/PERFORMANCE.md §16). The probe's filled
        /// bricks are walked over the samples, skipping the samples a brick needs to cross its gap to the field's filled cells
        /// (<see cref="VoxelDistance"/>); a brick with no gap has its cells looked up one by one, with the scan's own arithmetic. False as soon as one
        /// touches (the kernel then runs as before).
        /// </summary>
        private bool NeverTouches(float[] poses)
        {
            var all = _kernelFilled!;
            var field = _kernelSweep.Field;
            var material = _field.Grid.KernelArrays().Cells;
            var distance = _fieldDistance!;
            var (lo, hi) = (_kernelSweep.OccupiedLo, _kernelSweep.OccupiedHi);
            for (var b = 0; b < all.Bricks; b++)
            {
                var (centre, radius) = (KVec3.From(all.BrickCenter[b]), all.BrickRadius[b]);
                for (var k = 0; k <= _samples;)
                {
                    var o = k * RunKernel.PoseSize;
                    var q = new KQuat(poses[o], poses[o + 1], poses[o + 2], poses[o + 3]);
                    var t = new KVec3(poses[o + 4], poses[o + 5], poses[o + 6]);
                    var gap = Gap(KMath.RotateAdd(q, centre, t), out _) - radius - ClearSlack;
                    if (!(gap > 0f))
                    {
                        gap = LeastGap(q, t, all.BrickStart[b], all.BrickCount[b]);
                        if (gap < 0f)
                        {
                            return false;
                        }

                        gap -= ClearSlack;
                    }

                    k += 1 + (gap > 0f ? _advance > 0f ? (int)MathF.Min(gap / _advance, 1 << 20) : 1 << 20 : 0);
                }
            }

            return true;

            // The least of the cells' gaps at the pose, or -1 when one lies in a filled field cell.
            float LeastGap(in KQuat q, in KVec3 t, int start, int count)
            {
                if (SlotLanes.Supported)
                {
                    ref var centres = ref System.Runtime.CompilerServices.Unsafe.As<Vector3, KVec3>(ref all.Center[start]);
                    return SlotLanes.LeastGap(q, t, field, lo, hi, _fieldMinCell, ref centres, count, ref material[0], ref distance[0]);
                }

                var least = float.MaxValue;
                for (var i = start; i < start + count; i++)
                {
                    least = MathF.Min(least, Gap(KMath.RotateAdd(q, KVec3.From(all.Center[i]), t), out var touches));
                    if (touches)
                    {
                        return -1f;
                    }
                }

                return least;
            }

            // How far (at least) the point is from every filled field cell, and whether it lies in one.
            float Gap(KVec3 p, out bool touches)
            {
                var ox = MathF.Max(MathF.Max(lo.X - p.X, p.X - hi.X), 0f);
                var oy = MathF.Max(MathF.Max(lo.Y - p.Y, p.Y - hi.Y), 0f);
                var oz = MathF.Max(MathF.Max(lo.Z - p.Z, p.Z - hi.Z), 0f);
                var cell = field.CellAt(p);
                touches = cell >= 0 && material[cell] != 0;
                var d = cell < 0 ? 0 : distance[cell];
                return MathF.Max(KMath.Length(ox, oy, oz), d >= 2 ? (d - 1) * _fieldMinCell : 0f);
            }
        }

        /// <summary>
        /// The pair kernel on the CPU (one thread): <see cref="PairKernel.Prepare"/> (the candidates and their bricks), then <see cref="RunKernel.Blow"/>
        /// when there are candidates, with the probe's poses made in between (sin and cos for every sample: only for a pair that has candidates) —
        /// <see cref="PairKernel.One"/> with the CPU's pose table filled lazily. A blow the heightfield's buffers cannot hold grows them and runs again.
        /// </summary>
        private PairKernel.Outcome RunPair()
        {
            EnsurePairBuffers();
            var missStart = StepProfile.Enabled ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            var poses = PoseTable(0);
            var misses = ScanStride == 1 && NeverTouches(poses);
            if (missStart != 0)
            {
                var missTicks = System.Diagnostics.Stopwatch.GetTimestamp() - missStart;
                StepProfile.Add(StepProfile.Slot.KernelPrepare, missTicks);
                StepProfile.Add(StepProfile.Slot.KernelPrepareMiss, misses ? missTicks : 0);
            }

            if (misses)
            {
                var none = default(PairKernel.Outcome);
                none.Near = 1;
                none.Blow.Kind = RunKernel.Missed;
                none.Blow.First = -1;
                none.Blow.ScanSamples = _samples + 1;
                return none;
            }

            while (true)
            {
                var prepareStart = StepProfile.Enabled ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                var pair = KernelPair(out var holdViews);
                var (candidateViews, brickViews, brickShared) = SetupViewsOf();
                var views = new PairKernel.Views<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>, Vector3KView, ArrayKView<ulong>, GrowKView<int>>
                {
                    C = candidateViews,
                    B = brickViews,
                    BrickShared = brickShared,
                    V = new RunKernel.Views<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>, Vector3KView, ArrayKView<ulong>, GrowKView<int>>
                    {
                        O = OverlapViews(),
                        P = PatchViewsOf(),
                        H = holdViews,
                        R = RunViewsOf(RunScratch.Pose),
                        L = ReachViewsOf(),
                    },
                };
                var o = PairKernel.Prepare(pair, ref views, out var blow, default(CpuGroup));
                var prepareTicks = prepareStart == 0 ? 0 : System.Diagnostics.Stopwatch.GetTimestamp() - prepareStart;
                StepProfile.Add(StepProfile.Slot.KernelPrepare, prepareTicks);
                if (o.Candidates == 0)
                {
                    StepProfile.Add(StepProfile.Slot.KernelPrepareMiss, prepareTicks);
                    return o;
                }

                views.V.R.Pose = new ArrayKView<float>(poses);
                KernelCapture?.Invoke(blow, views.V);
                var blowStart = StepProfile.Enabled ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                o.Blow = RunKernel.Blow(blow, ref views.V, default(CpuGroup));
                StepProfile.Count(StepProfile.Counter.SweepSamples, blow.Samples);
                StepProfile.Count(StepProfile.Counter.RunSamples, o.Blow.Kind == RunKernel.Struck ? o.Blow.Run.RunSamples : 0);
                if (StepProfile.Enabled && o.Blow.Kind == RunKernel.Struck)
                {
                    var run = o.Blow.Run;
                    StepProfile.Add(StepProfile.Slot.BlowOverlap, run.CycOverlap);
                    StepProfile.Add(StepProfile.Slot.BlowGive, run.CycGive);
                    StepProfile.Add(StepProfile.Slot.BlowPatch, run.CycPatch);
                    StepProfile.Add(StepProfile.Slot.BlowStep, run.CycStep);
                    StepProfile.Add(StepProfile.Slot.BlowFinish, run.CycFinish + run.CycCrush);
                }
                var blowTicks = blowStart == 0 ? 0 : System.Diagnostics.Stopwatch.GetTimestamp() - blowStart;
                StepProfile.Add(StepProfile.Slot.KernelBlow, blowTicks);
                if (o.Blow.Kind == RunKernel.Missed)
                {
                    StepProfile.Add(StepProfile.Slot.KernelPrepareMiss, prepareTicks);
                    StepProfile.Add(StepProfile.Slot.KernelBlowMiss, blowTicks);
                }

                if (o.Blow.Kind != RunKernel.Grow)
                {
                    return o;
                }

                // Nothing is written before the heightfield: grow its buffers and run the sweep again (once per thread, while the buffers warm up).
                PatchScratch.EnsureBins(o.Blow.NeedBins, o.Blow.NeedCounts);
                RunScratch.EnsureBins(o.Blow.NeedBins);
            }
        }

        /// <summary>
        /// What the CPU does with a pair's outcome (<see cref="RunPair"/>, or the GPU's): the step profile's counts, and for a touch the grids' bookkeeping
        /// replayed from the kernel's cell edits (<paramref name="events"/>), the impulses and the shift written to the physics, the masses.
        /// </summary>
        public Hit? Finish(in PairKernel.Outcome outcome, int[] events)
        {
            (_cellCount, _brickCount) = (outcome.Candidates, outcome.Bricks);
            StepProfile.Count(StepProfile.Counter.NearSweeps, outcome.Near);
            StepProfile.Count(StepProfile.Counter.Candidates, outcome.Candidates);
            var r = outcome.Blow;
            StepProfile.Count(StepProfile.Counter.ScanSamples, r.ScanSamples);
            StepProfile.Count(StepProfile.Counter.ChunksCleared, r.ScanCleared);
            StepProfile.Count(StepProfile.Counter.ChunksTested, r.ScanTested);
            switch (r.Kind)
            {
                case RunKernel.Missed:
                    return null;
                case RunKernel.BadBin:
                    // The bounds cover every bin a cell of the region can reach; reaching past them would silently alias another bin.
                    throw new InvalidOperationException("A field cell's bin lies outside the height field's bounds.");
            }

            var point = r.Point.ToVector3();
            var normal = r.Normal.ToVector3();
            if (r.Kind == RunKernel.Rested)
            {
                WriteMoves(r);
                return new Hit(point, normal, r.Direction.ToVector3(), 0f, 0f, 0f, 0f, true, [], [], null, (byte)r.FaceProbe, (byte)r.FaceField);
            }

            // What only the CPU does: the grids' bookkeeping from the kernel's edits, then the bodies.
            var run = r.Run;
            var removedProbe = new List<RemovedVoxel>();
            var removedField = new List<RemovedVoxel>();
            var crushed = run.Crushing != 0 ? new List<RemovedVoxel>() : null;
            var replayStart = StepProfile.Begin();
            Replay(events, run.EventCount, removedProbe, removedField, crushed);
            if (run.HasImpulse != 0)
            {
                ImpulseOnProbe += run.Impulse.ToVector3();
            }

            WriteImpulses(r);
            WriteMoves(r);
            StepProfile.End(StepProfile.Slot.FinishReplay, replayStart);
            var massStart = StepProfile.Begin();
            if (removedProbe.Count > 0)
            {
                _probe.UpdateMass();
            }

            if (removedField.Count > 0 || crushed is { Count: > 0 })
            {
                _field.UpdateMass();
            }

            StepProfile.End(StepProfile.Slot.RunMass, massStart);
            var held = run.HeldCount >= 0;
            var passed = held ? MathF.Max(run.PeakForce, run.HeldForce) : run.PeakForce;
            return new Hit(point, normal, r.Direction.ToVector3(), run.PeakPressure, run.PeakForce, r.Energy, r.Energy - run.Left, run.StoppedAt >= 0, removedProbe,
                removedField, crushed, (byte)run.FaceProbe, (byte)run.FaceField, r.Approach, passed, r.BlowEnergy);
        }

        /// <summary>Whether neither body can be moved (nothing to separate).</summary>
        private bool BothKinematic => _probe.World.IsKinematic(_probe.BodyId) && _field.World.IsKinematic(_field.BodyId);

        /// <summary>The impulses the kernel worked out (VoxelContact's Push: the probe's, then the field's), written to the physics.</summary>
        private void WriteImpulses(in RunKernel.BlowResult r)
        {
            if (r.PushProbe != 0)
            {
                _probe.World.ApplyLinearImpulse(_probe.BodyId, r.ProbeImpulse.ToVector3());
                _probe.World.ApplyAngularImpulse(_probe.BodyId, r.ProbeAngular.ToVector3());
            }

            if (r.PushField != 0)
            {
                _field.World.ApplyLinearImpulse(_field.BodyId, r.FieldImpulse.ToVector3());
                _field.World.ApplyAngularImpulse(_field.BodyId, r.FieldAngular.ToVector3());
            }
        }

        /// <summary>The shift the kernel worked out (VoxelContact's MoveApart: the lighter movable body), written to the physics.</summary>
        private void WriteMoves(in RunKernel.BlowResult r)
        {
            if (r.MoveProbe == 0 && r.MoveField == 0)
            {
                return;
            }

            var separateStart = StepProfile.Begin();
            if (r.MoveProbe != 0)
            {
                MoveApart(_probe.World, _probe.BodyId, r.ProbeShift.ToVector3(), r.Point.ToVector3(), LoosePair);
            }
            else
            {
                MoveApart(_field.World, _field.BodyId, r.FieldShift.ToVector3(), r.Point.ToVector3(), LoosePair);
            }

            StepProfile.End(StepProfile.Slot.RunSeparate, separateStart);
        }

        /// <summary>A body as the kernel sees it (<see cref="KBody"/>): its state before this contact, its mass and inertia (0 when kinematic), the mass behind it.</summary>
        private static KBody BodyOf(VoxelBody body, in BodyState now, float behind)
        {
            var world = body.World;
            var kinematic = world.IsKinematic(body.BodyId);
            return new KBody
            {
                Position = KVec3.From(now.Position),
                Orientation = KQuat.From(now.Orientation),
                Linear = KVec3.From(now.LinearVelocity),
                Angular = KVec3.From(now.AngularVelocity),
                Kinematic = kinematic ? 1 : 0,
                Mass = kinematic ? 0f : world.GetMass(body.BodyId),
                Inertia = kinematic ? default : KVec3.From(world.GetLocalInertiaDiagonal(body.BodyId)),
                Behind = behind,
            };
        }

        /// <summary>
        /// The pair's constants for <see cref="PairKernel"/>: the candidate search's, and the whole sweep's for <see cref="RunKernel.Blow"/> with the marks
        /// it uses reserved for every sample it might reach and the buffers sized for every probe cell (the heightfield's for the bins they hold now: a
        /// blow that needs more comes back as <see cref="RunKernel.Grow"/>). The cell and brick counts, the swept box and the lazy bricks are the
        /// candidates' (<see cref="PairKernel.Prepare"/> sets them).
        /// </summary>
        private PairKernel.Pair KernelPair(out HoldKernel.Views<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>, Vector3KView> holdViews)
        {
            var probeGrid = _probe.Grid;
            var fieldGrid = _field.Grid;
            var patch = PatchScratch;
            var run = RunScratch;
            var hold = HoldScratch;
            var samples = _samples + 1;
            EnsureOverlapBuffers();
            var normalMark = hold.NextCellMark(fieldGrid.CellCount); // first: it may grow the stamp array the views see
            var (holdConsts, holdV) = HoldViews(0);
            holdViews = holdV;
            var frontCapacity = Math.Min(patch.BinCapacity, run.BinOrder.Length);
            var marks = new PairMarks
            {
                Stamp = ReserveSampleStamps(samples),
                Lead = patch.ReserveLeadMarks(frontCapacity, _capacityCells, samples),
                Bin = hold.ReserveBinMarks(5 * samples),
                Cut = run.Reserve(probeGrid.CellCount, fieldGrid.CellCount, frontCapacity, samples + 1),
                Normal = normalMark,
                FrontCapacity = frontCapacity,
                CountCapacity = patch.Counts.Length,
                EventCapacity = int.MaxValue,
            };
            return PairOf(holdConsts, marks);
        }

        /// <summary>The marks a pair's blow uses (reserved for every sample it might reach) and the capacities of the buffers it runs in.</summary>
        private struct PairMarks
        {
            public int Stamp, Lead, Bin, Cut, Normal, FrontCapacity, CountCapacity, EventCapacity;
        }

        /// <summary>The pair kernel's constants with the given hold constants, marks and capacities (the device's: 0, replaced on the device).</summary>
        private PairKernel.Pair PairOf(in HoldKernel.Consts holdConsts, in PairMarks marks)
        {
            var probeGrid = _probe.Grid;
            var fieldGrid = _field.Grid;
            var path = _candidateConsts.Path;
            var blow = new RunKernel.Consts
            {
                Overlap = _kernelSweep,
                Patch = new PatchKernel.PatchConst { Reach = 0.5f * MaxCell(probeGrid), Shortcuts = 1 },
                Hold = holdConsts,
                Probe = KGrid.Of(probeGrid),
                Samples = _samples,
                StampBase = marks.Stamp,
                LeadMarkBase = marks.Lead,
                BinMarkBase = marks.Bin,
                CutMarkBase = marks.Cut,
                ProbeCell = KVec3.From(probeGrid.CellSize),
                FieldCell = KVec3.From(fieldGrid.CellSize),
                Restitution = Restitution,
                Friction = PairFriction,
                Loose = LoosePair ? 1 : 0,
                FlowMargin = FlowMargin,
                Separate = BothKinematic ? 0 : 1,
                FieldOrientation = KQuat.From(_fieldNow.Orientation),
                SampleSpacing = _sample,
                MaxPushOut = MaxPushOut,
                PressBeneath = _pressBeneath ? 1 : 0,
                BlowBehindProbe = _blowBehindProbe,
                BlowBehindField = _blowBehindField,
                EdgeOn = _edge is null ? 0 : 1,
                EdgeAxis = _edge?.ThinAxis ?? 0,
                EdgeTan = _edge?.TanHalfAngle ?? 0f,
                EdgeRadius = _edge?.Radius ?? 0f,
                EdgeCell = _edge?.Cell ?? 1f,
                EdgeThinOnly = _edge is { ThinPartsOnly: true } ? 1 : 0,
                EdgeCutAxis = _edge?.CutAxis ?? -1,
                EdgeCutSign = _edge?.CutSign ?? 0,
                CrushStep = 0.25f * MinCell(fieldGrid),
                CrushReach = MaxCell(fieldGrid),
                CellVolume = fieldGrid.CellSize.X * fieldGrid.CellSize.Y * fieldGrid.CellSize.Z,
                BruiseStain = BruiseStain,
                EventCapacity = marks.EventCapacity,
                Stride = ScanStride,
                FieldToWorld = KAffine.From(_field.GridToWorld(_fieldNow)),
                Fused = System.Runtime.Intrinsics.X86.Fma.IsSupported || System.Runtime.Intrinsics.Arm.AdvSimd.IsSupported ? 1 : 0,
                ProbeBody = BodyOf(_probe, _probeNow, _probeBehind),
                FieldBody = BodyOf(_field, _fieldNow, _fieldBehind),
                DriveVector = KVec3.From(_drive),
                LazyQ0 = path.Q0,
                LazyQ1 = path.Q1,
                LazyQ2 = path.Q2,
                LazyQ3 = path.Q3,
                LazyT0 = path.T0,
                LazyT1 = path.T1,
                LazyT2 = path.T2,
                LazyT3 = path.T3,
                LazyBow = _candidateConsts.Bow,
                FrontCapacity = marks.FrontCapacity,
                CountCapacity = marks.CountCapacity,
                NormalMark = marks.Normal,
            };
            return new PairKernel.Pair { Far = 0, Candidates = _candidateConsts, Blow = blow };
        }

        /// <summary>
        /// The pair as a contact device takes it (<see cref="IContactDevice"/>): its constants without marks or capacities (the device's own), the grids,
        /// the probe's filled cells, the field's distance field and the palettes' tables, and its poses written into <paramref name="poses"/> from
        /// <paramref name="poseFloats"/> on (grown as needed; <paramref name="poseFloats"/> moves past them). A far pair carries only <c>Far = 1</c>.
        /// </summary>
        public ContactPairInput DeviceInput(ref float[] poses, ref int poseFloats)
        {
            if (Far)
            {
                return new ContactPairInput(new PairKernel.Pair { Far = 1 }, null, null, null, null, null, null, 0);
            }

            var hold = new HoldKernel.Consts
            {
                Count = 0,
                BrokenMark = _brokenMark,
                Bin = MinCell(_probe.Grid),
                DefaultGive = VoxelMechanics.Default.Give,
                BinCapacity = 0,
                Field = KGrid.Of(_field.Grid),
            };
            var pair = PairOf(hold, default);
            var offset = poseFloats;
            var length = (_samples + 1) * RunKernel.PoseSize;
            if (poses.Length < offset + length)
            {
                Array.Resize(ref poses, Math.Max(offset + length, 2 * poses.Length));
            }

            WritePoses(poses, offset);
            poseFloats = offset + length;
            return new ContactPairInput(pair, _probe.Grid, _field.Grid, _kernelFilled, _fieldDistance, MechanicsTable.Of(_probe.Grid.Palette),
                MechanicsTable.Of(_field.Grid.Palette, _edge is not null), offset);
        }
        /// <summary>The kernel's view of the lazy bricks (<see cref="SetupKernel.Candidates"/> writes them to <see cref="ReachScratch"/>) and the probe's filled cells they index.</summary>
        private RunKernel.ReachViews<ArrayKView<int>, Vector3KView> ReachViewsOf()
        {
            var scratch = ReachScratch;
            return new RunKernel.ReachViews<ArrayKView<int>, Vector3KView>
            {
                Start = new(scratch.Start),
                Count = new(scratch.Count),
                Center = new(_kernelFilled!.Center),
            };
        }

        /// <summary>Sizes this thread's overlap buffers (live bits, brick marks, hits) for every candidate cell.</summary>
        private void EnsureOverlapBuffers()
        {
            var buffers = BrickScratch;
            var words = (_capacityCells + 63) >> 6;
            if (buffers.Live.Length < words)
            {
                buffers.Live = new ulong[Math.Max(words, 2 * buffers.Live.Length)];
            }

            if (buffers.BrickLive.Length < _capacityBricks)
            {
                buffers.BrickLive = new int[Math.Max(_capacityBricks, 2 * buffers.BrickLive.Length)];
            }

            if (buffers.SlotField.Length < _capacityCells)
            {
                var length = Math.Max(_capacityCells, 2 * buffers.SlotField.Length);
                (buffers.SlotField, buffers.HitSlot, buffers.HitField, buffers.HitAt) = (new int[length], new int[length], new int[length], new Vector3[length]);
            }
        }

        /// <summary>The lazy bricks' starts and counts (per thread, reused).</summary>
        private sealed class ReachBuffers
        {
            public int[] Start = new int[16];
            public int[] Count = new int[16];
        }

        [ThreadStatic]
        private static ReachBuffers? _reachBuffers;

        private static ReachBuffers ReachScratch => _reachBuffers ??= new ReachBuffers();

        /// <summary>Reserves <paramref name="count"/> position stamps, one per sample from 0 (sample k's is the first + k), and returns the first; the cached
        /// positions are sized for every candidate cell.</summary>
        private int ReserveSampleStamps(int count)
        {
            if (_position.Length < _capacityCells)
            {
                if (_positionScratch is null || _positionScratch.Length < _capacityCells)
                {
                    _positionScratch = new Vector3[Math.Max(_capacityCells, 1024)];
                    _positionStampScratch = new int[_positionScratch.Length];
                }

                (_position, _positionStamp) = (_positionScratch, _positionStampScratch!);
            }

            if (_positionStampCounter > int.MaxValue - count - 1)
            {
                Array.Clear(_positionStamp); // the cached positions are forgotten (they are only a cache)
                _positionStampCounter = 0;
            }

            var first = _positionStampCounter + 1;
            _positionStampCounter += count;
            _stampSample = -1;
            return first;
        }

        /// <summary>The probe's pose at samples <paramref name="from"/> … the last (the rest of the table is left as it was), for the kernel.</summary>
        private float[] PoseTable(int from)
        {
            var buffers = RunScratch;
            var length = (_samples + 1) * RunKernel.PoseSize;
            if (buffers.Pose.Length < length)
            {
                buffers.Pose = new float[Math.Max(length, 2 * buffers.Pose.Length)];
            }

            WritePoses(buffers.Pose, 0, from);
            return buffers.Pose;
        }

        /// <summary>The probe's pose at samples <paramref name="from"/> … the last into <paramref name="pose"/> from <paramref name="offset"/> (sample 0's place).</summary>
        private void WritePoses(float[] pose, int offset, int from = 0)
        {
            for (var k = from; k <= _samples; k++)
            {
                var (q, t) = Pose(k);
                var o = offset + (k * RunKernel.PoseSize);
                (pose[o], pose[o + 1], pose[o + 2], pose[o + 3]) = (q.X, q.Y, q.Z, q.W);
                (pose[o + 4], pose[o + 5], pose[o + 6]) = (t.X, t.Y, t.Z);
            }
        }

        /// <summary>Replays the grids' bookkeeping for the kernel's <paramref name="count"/> cell edits, in order (see <see cref="VoxelGrid.KernelArrays"/>).</summary>
        private void Replay(int[] events, int count, List<RemovedVoxel> removedProbe, List<RemovedVoxel> removedField, List<RemovedVoxel>? crushed)
        {
            for (var e = 0; e < count; e++)
            {
                var o = e * RunKernel.EventSize;
                var (kind, list, cell, aux) = (events[o], events[o + 1], events[o + 2], events[o + 3]);
                var grid = list == RunKernel.ProbeCut ? _probe.Grid : _field.Grid;
                switch (kind)
                {
                    case RunKernel.Wore:
                        grid.ReplayKernelWear();
                        break;
                    case RunKernel.Broke:
                        var into = list switch
                        {
                            RunKernel.ProbeCut => removedProbe,
                            RunKernel.FieldCrushed => crushed ?? throw new InvalidOperationException("A crushed cell without a crush."),
                            _ => removedField,
                        };
                        grid.ReplayKernelBreak(cell, (byte)aux, into);
                        if (list == RunKernel.FieldCut)
                        {
                            (_brokenField ??= [])[cell] = (byte)aux;
                        }

                        break;
                    case RunKernel.Shifted:
                        grid.ReplayKernelShift(cell, aux);
                        break;
                    default:
                        throw new InvalidOperationException($"Unknown cell edit {kind}.");
                }
            }
        }

        /// <summary>The overlap kernel's views over this sweep's arrays and this thread's buffers (sized by <see cref="EnsureOverlapBuffers"/>).</summary>
        private OverlapKernel.Views<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>, Vector3KView, ArrayKView<ulong>> OverlapViews()
        {
            var buffers = BrickScratch;
            return new OverlapKernel.Views<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>, Vector3KView, ArrayKView<ulong>>
            {
                BrickStart = new(_brickStart),
                BrickSlots = new(_brickSlots),
                BrickClearAt = new(_brickClearAt),
                BrickClearSpan = new(_brickClearSpan),
                BrickCenter = new(_brickCenter),
                BrickRadius = new(_brickRadius),
                BrickLive = new(buffers.BrickLive),
                CellIndex = new(_cellIndex),
                CellCenter = new(_cellCenter),
                Position = new(_position),
                PositionStamp = new(_positionStamp),
                SlotField = new(buffers.SlotField),
                Live = new(buffers.Live),
                ProbeMaterial = KView.Of(_probe.Grid.Materials),
                FieldMaterial = KView.Of(_field.Grid.Materials),
                FieldDistance = new(_fieldDistance!),
                BrokenStamp = new(_brokenStamp),
                GroupCounts = new(buffers.GroupCounts),
                HitSlot = new(buffers.HitSlot),
                HitField = new(buffers.HitField),
                HitAt = new(buffers.HitAt),
            };
        }

        /// <summary>The patch kernel's views over this sweep's arrays and this thread's buffers (sized by <see cref="PatchBuffers.ReserveLeadMarks"/>).</summary>
        private PatchKernel.PatchViews<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>, Vector3KView, ArrayKView<ulong>> PatchViewsOf()
        {
            var buffers = PatchScratch;
            var bricks = BrickScratch;
            return new PatchKernel.PatchViews<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>, Vector3KView, ArrayKView<ulong>>
            {
                BrickStart = new(_brickStart),
                BrickSlots = new(_brickSlots),
                BrickLive = new(bricks.BrickLive),
                BrickCenter = new(_brickCenter),
                BrickRadius = new(_brickRadius),
                Live = new(bricks.Live),
                CellIndex = new(_cellIndex),
                PositionStamp = new(_positionStamp),
                CellCenter = new(_cellCenter),
                Position = new(_position),
                ProbeMaterial = KView.Of(_probe.Grid.Materials),
                Front = new(buffers.Front),
                FrontMaterial = new(buffers.Material),
                Counts = new(buffers.Counts),
                FrontKeyDepth = new(buffers.FrontKeyDepth),
                FrontKeyCell = new(buffers.FrontKeyCell),
                Lead = new(buffers.Lead),
                LeadMaterial = new(buffers.LeadMaterial),
                LeadStamp = new(buffers.LeadStamp),
                Order = new(buffers.Order),
                SlotBin = new(buffers.SlotBin),
                SlotLead = new(buffers.SlotLead),
                GroupCounts = new(bricks.GroupCounts),
                PatchBu = new(buffers.PatchBu),
                PatchBw = new(buffers.PatchBw),
                PatchFront = new(buffers.PatchFront),
                PatchProbe = new(buffers.PatchProbe),
                PatchField = new(buffers.PatchField),
            };
        }

        /// <summary>The hold kernel's constants and views over the <paramref name="count"/> hits the overlap kernel left in its arrays (no copy).</summary>
        private (HoldKernel.Consts C, HoldKernel.Views<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>, Vector3KView> V) HoldViews(int count)
        {
            var b = HoldScratch;
            b.EnsureHits(_capacityCells);
            var hits = BrickScratch;
            var probe = MechanicsTable.Of(_probe.Grid.Palette);
            var field = MechanicsTable.Of(_field.Grid.Palette, _edge is not null);
            var c = new HoldKernel.Consts
            {
                Count = count,
                BrokenMark = _brokenMark,
                Bin = MinCell(_probe.Grid),
                DefaultGive = VoxelMechanics.Default.Give,
                BinCapacity = b.BinStamp.Length,
                Field = KGrid.Of(_field.Grid),
            };
            var v = new HoldKernel.Views<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>, Vector3KView>
            {
                HitSlot = new(hits.HitSlot),
                HitField = new(hits.HitField),
                HitAt = new(hits.HitAt),
                CellIndex = new(_cellIndex),
                BrokenStamp = new(_brokenStamp),
                ProbeMaterial = KView.Of(_probe.Grid.Materials),
                FieldMaterial = KView.Of(_field.Grid.Materials),
                BrokenWas = new(_brokenWas),
                ProbeStrength = new(probe.Strength),
                ProbeGive = new(probe.Give),
                FieldStrength = new(field.Strength),
                FieldGive = new(field.Give),
                MaterialCount = new(b.MaterialCount),
                KeyU = new(b.KeyU),
                KeyW = new(b.KeyW),
                BinU = new(b.BinU),
                BinW = new(b.BinW),
                HitStrength = new(b.HitStrength),
                BinStrength = new(b.BinStrength),
                Distinct = new(b.Distinct),
                BinStamp = new(b.BinStamp),
                BinAt = new(b.BinAt),
                CellStamp = new(b.CellStamp),
            };
            return (c, v);
        }

        /// <summary>The run kernel's own views: the pose table, the grids' cells, the materials' tables and this thread's scratch.</summary>
        private RunKernel.RunViews<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>, GrowKView<int>> RunViewsOf(float[] poses)
        {
            var b = RunScratch;
            b.EnsurePoints(_capacityCells);
            var (_, probeHealth, probeStain) = _probe.Grid.KernelArrays();
            var (_, fieldHealth, fieldStain) = _field.Grid.KernelArrays();
            var probe = MechanicsTable.Of(_probe.Grid.Palette);
            var field = MechanicsTable.Of(_field.Grid.Palette, _edge is not null);
            return new RunKernel.RunViews<ArrayKView<int>, ArrayKView<float>, ArrayKView<byte>, GrowKView<int>>
            {
                Pose = new(poses),
                ProbeHealth = new(probeHealth),
                ProbeStain = new(probeStain),
                FieldHealth = new(fieldHealth),
                FieldStain = new(fieldStain),
                ProbeToughness = new(probe.Toughness),
                FieldToughness = new(field.Toughness),
                FieldWear = new(field.Wear),
                ProbeCutStamp = new(b.ProbeCutStamp),
                FieldCutStamp = new(b.FieldCutStamp),
                FaceStamp = new(b.FaceStamp),
                DepthStamp = new(b.DepthStamp),
                DepthIndex = new(b.DepthIndex),
                BinOrder = new(b.BinOrder),
                FaceCells = new(b.FaceCells),
                EntryCell = new(b.EntryCell),
                EntryOuter = new(b.EntryOuter),
                EntryOrder = new(b.EntryOrder),
                EntryDepth = new(b.EntryDepth),
                PushPoints = new(b.PushPoints),
                State = new(b.State),
                Events = new(b.Events),
            };
        }

        /// <summary>The run kernel's scratch (one set per thread, reused: a sweep is over before the next begins).</summary>
        private sealed class RunBuffers
        {
            public float[] Pose = new float[64 * RunKernel.PoseSize];
            public int[] ProbeCutStamp = new int[256];
            public int[] FieldCutStamp = new int[256];
            public int[] FaceStamp = new int[256];
            public int[] DepthStamp = new int[256];
            public int[] DepthIndex = new int[256];
            public int[] BinOrder = new int[256];
            public int[] FaceCells = new int[256];
            public int[] EntryCell = new int[256];
            public int[] EntryOuter = new int[256];
            public int[] EntryOrder = new int[256];
            public float[] EntryDepth = new float[256];
            public float[] PushPoints = new float[3 * 64];
            public readonly float[] State = new float[RunKernel.StateSize];
            public readonly GrowBuffer<int> Events = new(256);
            private int _mark;

            /// <summary>Sizes the stamps and the crush scratch for grids of <paramref name="probeCells"/> and <paramref name="fieldCells"/> cells and a patch of up to
            /// <paramref name="bins"/> bins, and returns the first of <paramref name="count"/> marks none of the stamps holds yet.</summary>
            public int Reserve(int probeCells, int fieldCells, int bins, int count)
            {
                if (ProbeCutStamp.Length < probeCells)
                {
                    ProbeCutStamp = new int[Math.Max(probeCells, 2 * ProbeCutStamp.Length)];
                    _mark = 0;
                    Array.Clear(FieldCutStamp);
                    Array.Clear(FaceStamp);
                    Array.Clear(DepthStamp);
                }

                if (FieldCutStamp.Length < fieldCells)
                {
                    var length = Math.Max(fieldCells, 2 * FieldCutStamp.Length);
                    (FieldCutStamp, FaceStamp, DepthStamp, DepthIndex) = (new int[length], new int[length], new int[length], new int[length]);
                    (FaceCells, EntryCell, EntryOuter, EntryOrder, EntryDepth) = (new int[length], new int[length], new int[length], new int[length], new float[length]);
                    _mark = 0;
                    Array.Clear(ProbeCutStamp);
                }

                if (BinOrder.Length < bins)
                {
                    BinOrder = new int[Math.Max(bins, 2 * BinOrder.Length)];
                }

                if (_mark > int.MaxValue - count - 1)
                {
                    Array.Clear(ProbeCutStamp);
                    Array.Clear(FieldCutStamp);
                    Array.Clear(FaceStamp);
                    Array.Clear(DepthStamp);
                    _mark = 0;
                }

                var first = _mark + 1;
                _mark += count;
                return first;
            }

            /// <summary>Grows the held bins' order to <paramref name="bins"/> bins.</summary>
            public void EnsureBins(int bins)
            {
                if (BinOrder.Length < bins)
                {
                    BinOrder = new int[Math.Max(bins, 2 * BinOrder.Length)];
                }
            }

            /// <summary>Sizes the push-out points for <paramref name="cells"/> probe cells.</summary>
            public void EnsurePoints(int cells)
            {
                if (PushPoints.Length < 3 * cells)
                {
                    PushPoints = new float[Math.Max(3 * cells, 2 * PushPoints.Length)];
                }
            }
        }

        [ThreadStatic]
        private static RunBuffers? _runBuffers;

        private static RunBuffers RunScratch => _runBuffers ??= new RunBuffers();

        /// <summary>The contact on the reference path (<see cref="ReferencePath"/>): the code the kernel path replaced, kept as the oracle the tests compare it against.</summary>
        private Hit? RunReference()
        {
            if (Far)
            {
                return null;
            }

            _leased = 0;

            var first = -1;
            var touching = NoOverlaps;
            var scanStart = StepProfile.Begin();
            // 間引き（ScanStride > 1、簡素化の測定用）: stride おきに見て、触れたら直前の区間を 1 つずつ戻って最初の標本を探す。
            // stride 1（既定）は 1 つずつ（今までと同じ）。間の標本でだけ触れて抜ける薄い接触は見落とす。
            var stride = ScanStride;
            var previous = -1;
            for (var k = 0; ; k = Math.Min(_samples, k + stride))
            {
                touching = OverlapsOrNone(k);
                if (touching.Count > 0)
                {
                    first = k;
                    for (var back = previous + 1; back < k; back++)
                    {
                        if (OverlapsOrNone(back) is { Count: > 0 } earlier)
                        {
                            (first, touching) = (back, earlier);
                            break;
                        }
                    }

                    break;
                }

                if (k == _samples)
                {
                    break;
                }

                previous = k;
            }

            StepProfile.Count(StepProfile.Counter.ScanSamples, first < 0 ? _samples + 1 : first + 1);

            StepProfile.End(StepProfile.Slot.RunScan, scanStart);

            if (first < 0)
            {
                return null;
            }

            // The contact in the world, the face of the field there, and how fast they come together.
            var fieldRotation = _fieldNow.Orientation;
            var fieldToWorld = _field.GridToWorld(_fieldNow);
            var localPoint = touching.Aggregate(Vector3.Zero, (sum, o) => sum + o.At) / touching.Count;
            var point = Vector3.Transform(localPoint, fieldToWorld);
            var normal = Vector3.Transform(OutwardNormal(_field.Grid, touching), fieldRotation);
            var relative = VelocityAt(_probeNow, point) - VelocityAt(_fieldNow, point);
            var speed = relative.Length();
            var approach = -Vector3.Dot(relative, normal);
            var removedProbe = new List<RemovedVoxel>();
            var removedField = new List<RemovedVoxel>();
            var mEffNormal = EffectiveMass(point, normal);
            if (approach <= 1e-5f || speed <= 1e-5f || mEffNormal <= 0f)
            {
                // Resting, sliding or parting: nothing to break. An overlap left from before the step (an arm pressing a blade in
                // that cannot cut) is pushed out: what does not break is pushed aside, it does not pass through.
                if (first == 0)
                {
                    var separateStart = StepProfile.Begin();
                    Separate(Vector3.Zero, normal, 0, point);
                    StepProfile.End(StepProfile.Slot.RunSeparate, separateStart);
                }

                return new Hit(point, normal, speed > 1e-5f ? relative / speed : -normal, 0f, 0f, 0f, 0f, true, removedProbe, removedField,
                    null, CommonestReference(touching, probeSide: true), CommonestReference(touching, probeSide: false));
            }

            var direction = relative / speed;
            var localAlong = Vector3.Transform(direction, Quaternion.Conjugate(fieldRotation));
            var mEff = EffectiveMass(point, direction);
            // The blow with what is joined behind it (massBehind): it does not change whether the face breaks (that is the two bodies'
            // own blow, calibrated so), only how hard a face that held presses on what lies beneath it.
            // Only the part of the blow that comes in across the face presses beneath it (a glancing, sliding touch does not).
            var blowEnergy = 0.5f * BlowMass(point, normal) * approach * approach;
            // Only the part of the motion that comes in across the face pays for pressing into it (cos² of the angle of incidence): a graze or a slide
            // (a held staff brushing an arm, a club dragged over skin at a few m/s with almost no push in) is friction, not a blow: counting its
            // whole kinetic energy through the give made a 0.1 m/s approach at 3 m/s sideways press with hundreds of newtons and shave skin.
            var energy = 0.5f * (_blowBehindProbe > 0f || _blowBehindField > 0f ? BlowMass(point, direction, _blowBehindProbe, _blowBehindField) : mEff) * approach * approach;
            var drive = MathF.Max(0f, Vector3.Dot(_drive, direction)); // only the push along the blow drives it on
            var left = energy;
            var frontStart = StepProfile.Begin();
            var fieldFront = FieldFrontReference(localAlong);
            StepProfile.End(StepProfile.Slot.RunFront, frontStart);
            // The contact point riding on the probe: how far it moves along the blow from sample to sample is how far the cut
            // advances (a turning blade's tip moves further than the place it cuts with).
            var (qFirst, tFirst) = Pose(first);
            // The blow's direction in the probe's own frame, split into what runs across its thin axis and along the rest: how much of a cell's face an edge cell shows (EdgeSection).
            float edgeThin = 1f, edgeSide = 0f;
            if (_edge is { } edgeShape)
            {
                var d = Vector3.Transform(localAlong, Quaternion.Conjugate(qFirst));
                (edgeThin, edgeSide) = edgeShape.ThinAxis switch
                {
                    0 => (MathF.Abs(d.X), MathF.Abs(d.Y) + MathF.Abs(d.Z)),
                    1 => (MathF.Abs(d.Y), MathF.Abs(d.X) + MathF.Abs(d.Z)),
                    _ => (MathF.Abs(d.Z), MathF.Abs(d.X) + MathF.Abs(d.Y)),
                };
            }
            var contactOnProbe = Vector3.Transform(localPoint - tFirst, Quaternion.Conjugate(qFirst));
            if (_edge is { ThinPartsOnly: true } bladePart && !EdgeSection.IsThin(_probe.Grid, bladePart.ThinAxis, contactOnProbe))
            {
                (edgeThin, edgeSide) = (1f, 0f); // not on the blade here: whole cells (EdgeSection.Scale gives 1)
            }

            // 2026-12-24: a face takes only what comes in across it, but an edge led into it is not turned aside by a slanted face (EdgeSection.Resisted):
            // by the share of the motion the edge leads, the contact resists along the way the edge faces instead of along the face's normal.
            var (lead, into, resist) = (0f, approach, normal);
            if (_edge is { CutAxis: >= 0 } blade && (!blade.ThinPartsOnly || edgeThin < 1f))
            {
                var axis = blade.CutAxis switch { 0 => Vector3.UnitX, 1 => Vector3.UnitY, _ => Vector3.UnitZ };
                var ahead = Vector3.Dot(Vector3.Transform(localAlong, Quaternion.Conjugate(qFirst)), axis);
                lead = EdgeSection.Lead(ahead, blade.CutSign);
                if (lead > 0f)
                {
                    var way = Vector3.Transform(Vector3.Transform(ahead < 0f ? -axis : axis, qFirst), fieldRotation);
                    (into, var faceShare, var wayShare) = EdgeSection.Resisted(lead, approach, speed * MathF.Abs(ahead), -Vector3.Dot(normal, way));
                    resist = (normal * faceShare) - (way * wayShare);
                    energy = 0.5f * (_blowBehindProbe > 0f || _blowBehindField > 0f ? BlowMass(point, direction, _blowBehindProbe, _blowBehindField) : mEff) * into * into;
                    left = energy;
                }
            }

            float peakPressure = 0f, peakForce = 0f;
            var stoppedAt = -1;
            // Where a blow stopped at the field's face without breaking it: the patch, its give and force (for what lies beneath).
            List<PatchBin>? heldPatch = null;
            float heldGive = 0f, heldForce = 0f;
            byte faceProbe = CommonestReference(touching, probeSide: true), faceField = CommonestReference(touching, probeSide: false);
            for (var k = first; k <= _samples; k++)
            {
                var ovStart = StepProfile.Begin();
                var now = k == first ? touching : OverlapsOrNone(k);
                StepProfile.End(StepProfile.Slot.RunOverlaps, ovStart);
                if (now.Count == 0)
                {
                    continue;
                }

                // How hard the blow pushes: its energy over the give. What each side can bear: the force it takes to push
                // through the patch the two touch over once the contact has given way by the give (its softer cells give
                // first and leave the load on the harder ones, so a little bone under the blade carries the whole blow).
                var holdStart = StepProfile.Begin();
                var give = GiveReference(now);
                var edgeScale = _edge is { } edgeNow ? EdgeSection.Scale(edgeThin, edgeSide, give, edgeNow.TanHalfAngle, edgeNow.Radius, edgeNow.Cell) : 1f;
                var push = (left / give) + drive;
                StepProfile.End(StepProfile.Slot.RunHold, holdStart);
                var patchStart = StepProfile.Begin();
                var bins = PatchBinsReference(k, fieldFront, give);
                StepProfile.End(StepProfile.Slot.RunPatch, patchStart);

                if (k == first && bins.Count > 0)
                {
                    (faceProbe, faceField) = (Commonest(bins.Select(b => b.Probe)), Commonest(bins.Select(b => b.Field)));
                }

                // A patch that missed the field's heightfield (a corner between bins) falls back to the cells overlapping now.
                var probeHold = bins.Count > 0 ? HoldReference(bins, probeSide: true) : ResistanceReference(now, probeSide: true, localAlong);
                var fieldHold = bins.Count > 0 ? HoldReference(bins, probeSide: false) : ResistanceReference(now, probeSide: false, localAlong);
                var patchArea = bins.Count > 0 ? bins.Count * _bin * _bin : AreaReference(now, localAlong);
                if (_edge is not null)
                {
                    // An edge cell touches only the wedge's share of its face: the area, and the force it takes to push through that area (strength × area), shrink with it.
                    (probeHold, fieldHold, patchArea) = (probeHold * edgeScale, fieldHold * edgeScale, patchArea * edgeScale);
                }
                // At the contact the force cannot go much past what the softer side bears: it flows first.
                var force = MathF.Min(push, MathF.Min(probeHold, fieldHold) * FlowMargin);
                var probeYields = force > probeHold;
                var fieldYields = force > fieldHold;
                peakPressure = patchArea > 0f ? MathF.Max(peakPressure, push / patchArea) : peakPressure;
                peakForce = MathF.Max(peakForce, force);
                if (!probeYields && !fieldYields)
                {
                    stoppedAt = k;
                    if (k == first && bins.Count > 0)
                    {
                        // What the face passes on: the blow (with the mass behind) over the give, but no more than the face carries. A steady
                        // drive (a hand pressing a held blade) is left out: a press is not a blow, and counting it would wear and crush on
                        // every step it is held there (the review measured a pressed flat tearing skin in ~8 steps).
                        (heldPatch, heldGive, heldForce) = ([.. bins], give, MathF.Min(blowEnergy / give, MathF.Min(probeHold, fieldHold) * FlowMargin));
                    }

                    break;
                }

                // Pushing on through costs plastic work: the force it takes to push through the cells in the way now, for
                // this advance. A blow that cannot make that force (a bone it has reached) stops there.
                // An edge parts the field at the wedge's share of the work, but its own cells are lost whole (what the grid can take away is a whole cell):
                // crushing them costs their whole volume. With the discount on both, a blade that struck iron lost cells at a fraction of their work.
                var through = probeYields && fieldYields
                    ? MathF.Max(ResistanceReference(now, probeSide: true, localAlong), ResistanceReference(now, probeSide: false, localAlong) * edgeScale)
                    : probeYields ? ResistanceReference(now, probeSide: true, localAlong) : ResistanceReference(now, probeSide: false, localAlong) * edgeScale;

                // A steady drive pays for its share of the advance first; the blow's own energy pays the rest.
                var advance = Advance(contactOnProbe, k, localAlong);
                var cost = through * advance;
                var driven = drive * advance;
                if (push < through)
                {
                    stoppedAt = k;
                    break;
                }

                if (cost > left + driven)
                {
                    // The blow runs out partway through this advance: it cuts on only as far as its energy (and the drive) pays for,
                    // and stops there. The cells keep how far they were cut (a notch), so the next blow carries on from it.
                    var partial = through > drive ? left / (through - drive) : advance;
                    var partialStart = StepProfile.Begin();
                    CutInto(now, probeYields, fieldYields, MathF.Min(partial, advance), localAlong, qFirst, removedProbe, removedField);
                    StepProfile.End(StepProfile.Slot.RunCut, partialStart);
                    left = 0f;
                    stoppedAt = k;
                    break;
                }

                left -= MathF.Max(0f, cost - driven);
                var cutStart = StepProfile.Begin();
                CutInto(now, probeYields, fieldYields, advance, localAlong, qFirst, removedProbe, removedField);
                StepProfile.End(StepProfile.Slot.RunCut, cutStart);
            }

            var stopped = stoppedAt >= 0;
            if (stopped)
            {
                // An inelastic collision along the face, and back to where the blow stopped.
                var j = mEffNormal * (1f + Restitution) * approach;
                if (lead > 0f && left < energy)
                {
                    // An edge that went in is held by the cut: it stops along the way the cut resisted it (what its energy was counted along).
                    // The part of the motion the edge does not lead still meets a face, which grips where it held at the first touch.
                    var held = resist * (EffectiveMass(point, resist) * (1f + Restitution) * into);
                    Push(point, stoppedAt == first ? held + (FrictionImpulse(point, normal, relative, j) * (1f - lead)) : held);
                }
                else
                {
                    // Friction only where the faces held at the first touch: a face the blow went into gave way, and what it would have
                    // gripped with went into the cut (a drawn edge slices; it does not drag the arm along).
                    Push(point, stoppedAt == first ? (normal * j) + FrictionImpulse(point, normal, relative, j) : normal * j);
                }

                var separateStart = StepProfile.Begin();
                Separate(contactOnProbe, normal, Math.Max(0, stoppedAt - 1), point);
                StepProfile.End(StepProfile.Slot.RunSeparate, separateStart);
            }
            else if (left < energy)
            {
                // Cut on through: only the speed spent breaking cells is lost.
                var after = speed * MathF.Sqrt(left / energy);
                Push(point, -direction * (EffectiveMass(point, direction) * (speed - after))); // the bodies alone (the mass behind is handed on by the caller)
            }

            // The face held: the pressure goes on beneath it, as far as the blow gives.
            var crushStart = StepProfile.Begin();
            var crushed = heldPatch is null || !_pressBeneath ? null : CrushBeneath(heldPatch, localAlong, heldGive, heldForce, blowEnergy, removedField);
            StepProfile.End(StepProfile.Slot.RunCrush, crushStart);

            var massStart = StepProfile.Begin();
            if (removedProbe.Count > 0)
            {
                _probe.UpdateMass();
            }

            if (removedField.Count > 0 || crushed is { Count: > 0 })
            {
                _field.UpdateMass();
            }

            StepProfile.End(StepProfile.Slot.RunMass, massStart);

            // The whole blow (with the mass behind) that the contact passed on: what bends a limb it lands on.
            var passed = heldPatch is null ? peakForce : MathF.Max(peakForce, heldForce);
            return new Hit(point, normal, direction, peakPressure, peakForce, energy, energy - left, stopped, removedProbe, removedField,
                crushed, faceProbe, faceField, approach, passed, blowEnergy);
        }

        /// <summary>Whether two cells share a face.</summary>
        private static bool Neighbours(VoxelGrid grid, int a, int b)
        {
            var (ax, ay, az) = grid.Coordinates(a);
            var (bx, by, bz) = grid.Coordinates(b);
            return Math.Abs(ax - bx) + Math.Abs(ay - by) + Math.Abs(az - bz) == 1;
        }

        private float Strength(VoxelGrid grid, int cell) => FieldStrength(grid.Palette[grid.MaterialAt(cell)].MechanicsOrDefault);

        /// <summary>What a field material bears here: against a blade's edge its <see cref="VoxelMechanics.Cut"/>, else its strength.</summary>
        private float FieldStrength(VoxelMechanics mechanics) => _edge is null ? mechanics.Strength : mechanics.Cut ?? mechanics.Strength;

        /// <summary>The commonest material among one side of <paramref name="overlaps"/> (0 if none).</summary>
        private byte CommonestReference(List<(int Slot, int Field, Vector3 At)> overlaps, bool probeSide) =>
            Commonest(overlaps.Select(o => probeSide ? _probe.Grid.MaterialAt(_cellIndex[o.Slot]) : FieldMaterial(o.Field)));

        private static byte Commonest(IEnumerable<byte> materials)
        {
            Span<int> counts = stackalloc int[256];
            foreach (var m in materials)
            {
                counts[m]++;
            }

            var best = 0;
            for (var m = 1; m < 256; m++)
            {
                if (counts[m] > 0 && (best == 0 || counts[m] > counts[best]))
                {
                    best = m;
                }
            }

            return (byte)best;
        }

        /// <summary>
        /// The pressure passed on beneath a face that held (see the type's summary): under each bin of the contact patch, the
        /// field cells within <paramref name="give"/> behind the face are pressed by the force spread over a 45 degree cone,
        /// <c>F / (pi (r0 + d)^2)</c>. Each one weaker than that is crushed (shallowest first, then in cell order; each costs
        /// its <c>strength x volume</c> out of <paramref name="left"/>), and the cell in front of it is pushed in over it.
        /// Returns the crushed cells (null if none).
        /// </summary>
        private List<RemovedVoxel>? CrushBeneath(List<PatchBin> patch, Vector3 along, float give, float force, float left, List<RemovedVoxel> removedFace)
        {
            var grid = _field.Grid;
            // A quarter cell: a column running at a slant must not step past a thin layer (a skull one cell thick) at a corner.
            var step = 0.25f * MinCell(grid);
            var r0 = MathF.Sqrt(patch.Count * _bin * _bin / MathF.PI);
            var cellVolume = grid.CellSize.X * grid.CellSize.Y * grid.CellSize.Z;
            var faces = new HashSet<int>();
            var depthOf = new Dictionary<int, float>();
            var outerOf = new Dictionary<int, int>();
            foreach (var bin in patch.OrderBy(b => b.Key.Item1).ThenBy(b => b.Key.Item2))
            {
                var across = (_u * ((bin.Key.Item1 + 0.5f) * _bin)) + (_w * ((bin.Key.Item2 + 0.5f) * _bin));
                var face = -1;
                var previous = -1;
                for (var d = 0f; d <= give + MaxCell(grid); d += step)
                {
                    var cell = grid.CellAt(across + (along * (bin.Front + d + (0.5f * step))));
                    if (cell < 0 || grid.MaterialAt(cell) == 0)
                    {
                        if (face >= 0)
                        {
                            break; // a hollow behind the face: the column ends there
                        }

                        continue;
                    }

                    if (face < 0)
                    {
                        face = cell;
                        faces.Add(cell);
                    }
                    else if (Strength(grid, cell) > Strength(grid, face))
                    {
                        break; // a harder layer under a softer face (a skull under the scalp) bears the load as a plate and spreads it sideways
                    }
                    else if (cell != previous && cell != face && d < give && (!depthOf.TryGetValue(cell, out var known) || d < known))
                    {
                        depthOf[cell] = d;
                        outerOf[cell] = previous;
                    }

                    previous = cell;
                }
            }

            // The face itself: each blow that held wears it by (pressure / its strength)² of its material's Wear (squared: the strain
            // energy a blow leaves in the material goes as the stress squared, so light touches wear next to nothing). Worn through, it
            // tears (and is broken away like a cut cell); on the way it stains (VoxelGrid.Wear).
            var facePressure = force / MathF.Max(1e-9f, patch.Count * _bin * _bin);
            foreach (var cell in faces.Order())
            {
                if (grid.MaterialAt(cell) is var material and not 0 && grid.Palette[material].MechanicsOrDefault is { Wear: { } wear } mechanics)
                {
                    var ratio = MathF.Min(1f, facePressure / FieldStrength(mechanics));
                    grid.Wear(cell, wear * ratio * ratio, removedFace);
                }
            }

            List<RemovedVoxel>? crushed = null;
            foreach (var (cell, depth) in depthOf.Where(c => !faces.Contains(c.Key)).OrderBy(c => c.Value).ThenBy(c => c.Key))
            {
                var material = grid.MaterialAt(cell);
                if (material == 0)
                {
                    continue;
                }

                var strength = FieldStrength(grid.Palette[material].MechanicsOrDefault);
                var spread = MathF.PI * (r0 + depth) * (r0 + depth);
                var cost = strength * cellVolume;
                if (force / spread <= strength || cost > left)
                {
                    continue;
                }

                crushed ??= [];
                if (grid.Break(cell, crushed, BruiseStain))
                {
                    left -= cost;
                    // Everything in front of it, up to the face, moves one cell in over it (a dent; no hollow is left under the skin).
                    var into = cell;
                    while (outerOf.TryGetValue(into, out var outer) && outer >= 0 && grid.Shift(outer, into))
                    {
                        into = outer;
                    }

                    if (faces.Contains(into) || into == cell)
                    {
                        continue;
                    }

                    // The chain stopped short of the face (its cell was already moved): the face moves in too if it sits right in front.
                    foreach (var face in faces.Order())
                    {
                        if (grid.MaterialAt(face) != 0 && Neighbours(grid, face, into) && grid.Shift(face, into))
                        {
                            break;
                        }
                    }
                }
            }

            return crushed;
        }

        /// <summary>The side of one bin of the contact heightfield (<see cref="PatchKernel.Patch"/>): a probe cell.</summary>
        private float _bin;

        /// <summary>The same as <see cref="PatchKernel.Fill"/> on the reference path (<see cref="ReferencePath"/>): the code the kernel replaced, kept as
        /// the oracle the tests compare the kernel against.</summary>
        private Heightfield FieldFrontReference(Vector3 along)
        {
            _bin = MinCell(_probe.Grid);
            (_u, _w) = Basis(along);
            _along = along;
            var grid = _field.Grid;
            // A cube seen at a slant covers more than half a cell on either side: its projected half extent along each axis.
            var half = grid.CellSize * 0.5f;
            float Projected(Vector3 axis) => (MathF.Abs(axis.X) * half.X) + (MathF.Abs(axis.Y) * half.Y) + (MathF.Abs(axis.Z) * half.Z);
            var (ru, rw, ra) = (Projected(_u), Projected(_w), Projected(along));
            EnsureReach();
            var lo = _reachLo - half;
            var hi = _reachHi + half;
            // Restrict traversal to the swept bounds while preserving the original index order and depth ties.
            var (x0, x1) = AxisRange(grid.Dimensions.X, lo.X, hi.X, x => grid.CellCenter(x, 0, 0).X);
            var (y0, y1) = AxisRange(grid.Dimensions.Y, lo.Y, hi.Y, y => grid.CellCenter(0, y, 0).Y);
            var (z0, z1) = AxisRange(grid.Dimensions.Z, lo.Z, hi.Z, z => grid.CellCenter(0, 0, z).Z);
            var front = Heightfield.Rent(grid, (x0, x1), (y0, y1), (z0, z1), _u, _w, (ru, rw), _bin);
            for (var z = z0; z < z1; z++)
            {
                for (var y = y0; y < y1; y++)
                {
                    for (var x = x0; x < x1; x++)
                    {
                        var material = FieldMaterial(grid.Index(x, y, z));
                        if (material == 0)
                        {
                            continue;
                        }

                        var c = grid.CellCenter(x, y, z);
                        var depth = Vector3.Dot(c, along) - ra;
                        var cu = Vector3.Dot(c, _u);
                        var cw = Vector3.Dot(c, _w);
                        for (var bu = (int)MathF.Floor((cu - ru) / _bin); bu <= (int)MathF.Floor((cu + ru) / _bin); bu++)
                        {
                            for (var bw = (int)MathF.Floor((cw - rw) / _bin); bw <= (int)MathF.Floor((cw + rw) / _bin); bw++)
                            {
                                front.SetNearer(bu, bw, depth, material);
                            }
                        }
                    }
                }
            }

            return front;
        }

        /// <summary>
        /// The field's face seen from the blow: per bin (<see cref="FieldFrontReference"/>), how far along the blow its nearest cell starts, and that cell's material
        /// (0 = no cell). A flat array over the bins the swept region can reach, reused between sweeps on a thread (each field cell covers a
        /// patch of bins, so a hash map here cost a lookup per bin per cell).
        /// </summary>
        private sealed class Heightfield
        {
            [ThreadStatic]
            private static float[]? _frontBuffer;

            [ThreadStatic]
            private static byte[]? _materialBuffer;

            private readonly int _u0;
            private readonly int _w0;
            private readonly int _nu;
            private readonly int _nw;
            private readonly float[] _front;
            private readonly byte[] _material;

            private Heightfield(int u0, int w0, int nu, int nw)
            {
                (_u0, _w0, _nu, _nw) = (u0, w0, nu, nw);
                var size = Math.Max(1, nu * nw);
                if (_frontBuffer is null || _frontBuffer.Length < size)
                {
                    _frontBuffer = new float[size];
                    _materialBuffer = new byte[size];
                }
                else
                {
                    Array.Clear(_materialBuffer!, 0, size);
                }

                _front = _frontBuffer;
                _material = _materialBuffer!;
            }

            /// <summary>An empty height field over every bin the cells of the given ranges can cover (the box of their centres, projected on the bin axes, with a bin to spare).</summary>
            public static Heightfield Rent(VoxelGrid grid, (int From, int To) x, (int From, int To) y, (int From, int To) z, Vector3 u, Vector3 w, (float U, float W) extent, float bin)
            {
                if (x.To <= x.From || y.To <= y.From || z.To <= z.From)
                {
                    return new Heightfield(0, 0, 0, 0);
                }

                float minU = float.MaxValue, maxU = float.MinValue, minW = float.MaxValue, maxW = float.MinValue;
                foreach (var cx in new[] { x.From, x.To - 1 })
                {
                    foreach (var cy in new[] { y.From, y.To - 1 })
                    {
                        foreach (var cz in new[] { z.From, z.To - 1 })
                        {
                            var c = grid.CellCenter(cx, cy, cz);
                            var cu = Vector3.Dot(c, u);
                            var cw = Vector3.Dot(c, w);
                            minU = MathF.Min(minU, cu);
                            maxU = MathF.Max(maxU, cu);
                            minW = MathF.Min(minW, cw);
                            maxW = MathF.Max(maxW, cw);
                        }
                    }
                }

                var u0 = (int)MathF.Floor((minU - extent.U) / bin) - 2;
                var u1 = (int)MathF.Floor((maxU + extent.U) / bin) + 2;
                var w0 = (int)MathF.Floor((minW - extent.W) / bin) - 2;
                var w1 = (int)MathF.Floor((maxW + extent.W) / bin) + 2;
                return new Heightfield(u0, w0, u1 - u0 + 1, w1 - w0 + 1);
            }

            /// <summary>Records the cell if its bin has none yet or it starts nearer.</summary>
            public void SetNearer(int bu, int bw, float depth, byte material)
            {
                var iu = bu - _u0;
                var iw = bw - _w0;
                if ((uint)iu >= (uint)_nu || (uint)iw >= (uint)_nw)
                {
                    // The bounds cover every bin a cell of the region can reach; reaching past them would silently alias another bin.
                    throw new InvalidOperationException("A field cell's bin lies outside the height field's bounds.");
                }

                var i = (iu * _nw) + iw;
                if (_material[i] == 0 || depth < _front[i])
                {
                    _front[i] = depth;
                    _material[i] = material;
                }
            }

            /// <summary>Whether the bin has a field cell.</summary>
            public bool Has(int bu, int bw) => TryGet(bu, bw, out _);

            /// <summary>How many bins the field spans (flat indices 0 .. this − 1).</summary>
            public int BinCount => _nu * _nw;

            /// <summary>The flat index of the bin if it has a field cell, else −1.</summary>
            public int IndexOf(int bu, int bw)
            {
                var iu = bu - _u0;
                var iw = bw - _w0;
                if ((uint)iu < (uint)_nu && (uint)iw < (uint)_nw)
                {
                    var i = (iu * _nw) + iw;
                    return _material[i] != 0 ? i : -1;
                }

                return -1;
            }

            /// <summary>The bin's key (<see cref="IndexOf"/> backwards).</summary>
            public (int, int) KeyOf(int index) => (_u0 + (index / _nw), _w0 + (index % _nw));

            /// <summary>Where the field's face starts in the bin (a bin with a cell).</summary>
            public float FrontAt(int index) => _front[index];

            /// <summary>The field's material at the bin (a bin with a cell).</summary>
            public byte MaterialAt(int index) => _material[index];

            [ThreadStatic]
            private static int[]? _countBuffer;

            private int[]? _counts;

            /// <summary>Whether any bin in the box of keys (inclusive) has a field cell (summed counts, made on the first ask after the field is filled).</summary>
            public bool AnyIn(int bu0, int bu1, int bw0, int bw1)
            {
                var (iu0, iu1) = (Math.Max(bu0 - _u0, 0), Math.Min(bu1 - _u0, _nu - 1));
                var (iw0, iw1) = (Math.Max(bw0 - _w0, 0), Math.Min(bw1 - _w0, _nw - 1));
                if (iu0 > iu1 || iw0 > iw1)
                {
                    return false;
                }

                var counts = _counts ??= SumCounts();
                var stride = _nw + 1;
                return counts[((iu1 + 1) * stride) + iw1 + 1] - counts[(iu0 * stride) + iw1 + 1] - counts[((iu1 + 1) * stride) + iw0] + counts[(iu0 * stride) + iw0] > 0;
            }

            private int[] SumCounts()
            {
                var stride = _nw + 1;
                var size = (_nu + 1) * stride;
                var counts = _countBuffer is { } b && b.Length >= size ? b : (_countBuffer = new int[Math.Max(size, 1024)]);
                Array.Clear(counts, 0, stride);
                for (var iu = 0; iu < _nu; iu++)
                {
                    var row = (iu + 1) * stride;
                    counts[row] = 0;
                    var run = 0;
                    for (var iw = 0; iw < _nw; iw++)
                    {
                        run += _material[(iu * _nw) + iw] != 0 ? 1 : 0;
                        counts[row + iw + 1] = counts[row - stride + iw + 1] + run;
                    }
                }

                return counts;
            }

            /// <summary>The bin's nearest field cell.</summary>
            public bool TryGet(int bu, int bw, out (float Front, byte Material) cell)
            {
                var iu = bu - _u0;
                var iw = bw - _w0;
                if ((uint)iu < (uint)_nu && (uint)iw < (uint)_nw)
                {
                    var i = (iu * _nw) + iw;
                    if (_material[i] != 0)
                    {
                        cell = (_front[i], _material[i]);
                        return true;
                    }
                }

                cell = default;
                return false;
            }
        }

        private static (int Start, int End) AxisRange(int count, float lo, float hi, Func<int, float> center)
        {
            var start = 0;
            while (start < count && center(start) < lo)
            {
                start++;
            }

            var end = start;
            while (end < count && center(end) <= hi)
            {
                end++;
            }

            return (start, end);
        }

        private Vector3 _u;
        private Vector3 _w;
        private Vector3 _along;

        private static (Vector3 U, Vector3 W) Basis(Vector3 along)
        {
            var u = Vector3.Normalize(Vector3.Cross(along, MathF.Abs(along.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY));
            return (u, Vector3.Cross(along, u));
        }

        /// <summary>The patch <see cref="PatchBinsReference"/> returns: the same list every sample (a caller that keeps it past the next sample copies it).</summary>
        [ThreadStatic]
        private static List<PatchBin>? _patchScratch;

        /// <summary>The heightfields and the patch the kernels fill (one set per thread, reused: a sweep is over before the next begins).</summary>
        private sealed class PatchBuffers
        {
            public float[] Front = new float[256];
            public byte[] Material = new byte[256];
            public int[] Counts = new int[1024];

            /// <summary>The heightfield's scratch for a group of more than one thread (the tests' groups, the device's: <see cref="PatchKernel.FrontViews{TI,TF,TB}.KeyDepth"/>); the one thread's fill does not touch them.</summary>
            public int[] FrontKeyDepth = new int[256];
            public int[] FrontKeyCell = new int[256];
            public float[] Lead = new float[256];
            public byte[] LeadMaterial = new byte[256];
            public int[] LeadStamp = new int[256];
            public int[] Order = new int[256];
            public int[] SlotBin = new int[64];
            public float[] SlotLead = new float[64];
            public int[] PatchBu = new int[256];
            public int[] PatchBw = new int[256];
            public float[] PatchFront = new float[256];
            public byte[] PatchProbe = new byte[256];
            public byte[] PatchField = new byte[256];
            private int _leadMark;

            /// <summary>How many bins the heightfield, probe-front and patch arrays all hold.</summary>
            public int BinCapacity => Math.Min(Front.Length, LeadStamp.Length);

            /// <summary>Grows the heightfield, probe-front and patch arrays to <paramref name="bins"/> bins and the summed counts to <paramref name="counts"/>.</summary>
            public void EnsureBins(int bins, int counts)
            {
                if (Front.Length < bins)
                {
                    var length = Math.Max(bins, 2 * Front.Length);
                    (Front, Material) = (new float[length], new byte[length]);
                    (FrontKeyDepth, FrontKeyCell) = (new int[length], new int[length]);
                }

                if (Counts.Length < counts)
                {
                    Counts = new int[Math.Max(counts, 2 * Counts.Length)];
                }

                if (LeadStamp.Length < bins)
                {
                    var length = Math.Max(bins, 2 * LeadStamp.Length);
                    (Lead, LeadMaterial, LeadStamp, Order) = (new float[length], new byte[length], new int[length], new int[length]);
                    (PatchBu, PatchBw, PatchFront, PatchProbe, PatchField) = (new int[length], new int[length], new float[length], new byte[length], new byte[length]);
                    _leadMark = 0;
                }
            }

            /// <summary>As <see cref="NextLeadMark"/>, for <paramref name="count"/> patches: the first of that many marks no bin of the probe front holds yet.</summary>
            public int ReserveLeadMarks(int bins, int cells, int count)
            {
                var first = NextLeadMark(bins, cells);
                if (first > int.MaxValue - count - 1)
                {
                    Array.Clear(LeadStamp);
                    first = 1;
                }

                _leadMark = first + count - 1;
                return first;
            }

            /// <summary>Makes the probe-front and patch arrays hold <paramref name="bins"/> bins and the slot scratch <paramref name="cells"/> slots, and
            /// returns a mark no bin of the probe front holds yet.</summary>
            public int NextLeadMark(int bins, int cells)
            {
                if (LeadStamp.Length < bins)
                {
                    var length = Math.Max(bins, 2 * LeadStamp.Length);
                    (Lead, LeadMaterial, LeadStamp, Order) = (new float[length], new byte[length], new int[length], new int[length]);
                    (PatchBu, PatchBw, PatchFront, PatchProbe, PatchField) = (new int[length], new int[length], new float[length], new byte[length], new byte[length]);
                    _leadMark = 0;
                }

                if (SlotBin.Length < cells)
                {
                    var length = Math.Max(cells, 2 * SlotBin.Length);
                    (SlotBin, SlotLead) = (new int[length], new float[length]);
                }

                if (++_leadMark == int.MaxValue)
                {
                    Array.Clear(LeadStamp);
                    _leadMark = 1;
                }

                return _leadMark;
            }
        }

        [ThreadStatic]
        private static PatchBuffers? _patchBuffers;

        private static PatchBuffers PatchScratch => _patchBuffers ??= new PatchBuffers();

        /// <summary>The same as <see cref="PatchKernel.Patch"/> on the reference path (<see cref="ReferencePath"/>): the code the kernel replaced,
        /// kept as the oracle the tests compare the kernel against.</summary>
        private List<PatchBin> PatchBinsReference(int k, Heightfield fieldFront, float give)
        {
            var (q, t) = Pose(k);
            var stamp = StampFor(k);
            var reach = 0.5f * MaxCell(_probe.Grid);
            // 2026-11-29（性能、結果を変えない）: 探りの面（bin ごとのいちばん前のセル）を、場の面の bin と同じ平たい配列に持つ（辞書の代わり。bin は場の面に
            // セルがある所だけ使うので、場の面の範囲に収まる）。並びは最初に入った順（辞書を空にして足すだけのときの列挙の順と同じ）。
            // 塊の球が場の面のセルのある bin に 1 つもかからなければ、その塊のセルはどれも入らない（場の面の bin の数の累積和で調べる）。
            var front = ProbeFront.Rent(fieldFront.BinCount);
            var live = LiveBits();
            for (var b = 0; b < _brickCount; b++)
            {
                var middle = Vector3.Transform(_brickCenter[b], q) + t;
                var span = _brickRadius[b];
                var mu = Vector3.Dot(middle, _u);
                var mw = Vector3.Dot(middle, _w);
                if (!_shortcuts || fieldFront.AnyIn((int)MathF.Floor((mu - span) / _bin), (int)MathF.Floor((mu + span) / _bin), (int)MathF.Floor((mw - span) / _bin), (int)MathF.Floor((mw + span) / _bin)))
                {
                    MarkBrick(live, b);
                }
            }

            var slots = LiveSlots(live, out var count);
            Positions(slots, count, q, t, stamp);
            for (var j = 0; j < count; j++)
            {
                var i = slots[j];
                var p = _position[i];
                var bin = fieldFront.IndexOf((int)MathF.Floor(Vector3.Dot(p, _u) / _bin), (int)MathF.Floor(Vector3.Dot(p, _w) / _bin));
                if (bin < 0)
                {
                    continue;
                }

                front.Offer(bin, Vector3.Dot(p, _along) + reach, _probe.Grid.MaterialAt(_cellIndex[i]));
            }

            var deepest = float.MaxValue;
            foreach (var bin in front.Order)
            {
                deepest = MathF.Min(deepest, fieldFront.FrontAt(bin) - front.Lead[bin]);
            }

            var patch = _patchScratch ??= [];
            patch.Clear();
            foreach (var bin in front.Order)
            {
                var ff = fieldFront.FrontAt(bin);
                if (ff - front.Lead[bin] <= deepest + give)
                {
                    patch.Add(new PatchBin(fieldFront.KeyOf(bin), ff, front.Material[bin], fieldFront.MaterialAt(bin)));
                }
            }

            return patch;
        }

        /// <summary>The probe's face per bin of the field's height field (see <see cref="PatchKernel.Patch"/>): one per thread, reused (a sweep is over before the next begins).</summary>
        private sealed class ProbeFront
        {
            [ThreadStatic]
            private static ProbeFront? _scratch;

            public float[] Lead = new float[256];
            public byte[] Material = new byte[256];
            private int[] _stamp = new int[256];
            private int _current;

            /// <summary>The bins in the order they were first offered a cell.</summary>
            public List<int> Order { get; } = [];

            public static ProbeFront Rent(int bins)
            {
                var f = _scratch ??= new ProbeFront();
                if (f._stamp.Length < bins)
                {
                    var length = Math.Max(bins, 2 * f._stamp.Length);
                    (f.Lead, f.Material, f._stamp) = (new float[length], new byte[length], new int[length]);
                    f._current = 0;
                }

                if (++f._current == int.MaxValue)
                {
                    Array.Clear(f._stamp);
                    f._current = 1;
                }

                f.Order.Clear();
                return f;
            }

            /// <summary>Keeps the cell if the bin has none yet this time or the cell leads further.</summary>
            public void Offer(int bin, float lead, byte material)
            {
                if (_stamp[bin] != _current)
                {
                    _stamp[bin] = _current;
                    Order.Add(bin);
                }
                else if (!(lead > Lead[bin]))
                {
                    return;
                }

                Lead[bin] = lead;
                Material[bin] = material;
            }
        }

        // Positions of the candidate cells (field frame) at the sample last asked for: the overlap and patch kernels of one sample rotate the same
        // cells by the same pose one after the other (the same expression, so the same floats).
        [ThreadStatic]
        private static Vector3[]? _positionScratch;

        [ThreadStatic]
        private static int[]? _positionStampScratch;

        [ThreadStatic]
        private static int _positionStampCounter;

        private int _stampSample = -1;
        private int _stampValue;
        private Vector3[] _position = [];
        private int[] _positionStamp = [];

        /// <summary>A number for sample <paramref name="k"/> that no other sample of any sweep on this thread has had (the same number while
        /// the same sample is asked for again in a row).</summary>
        private int StampFor(int k)
        {
            if (k != _stampSample || _stampValue == 0)
            {
                if (_position.Length < _cellCount)
                {
                    if (_positionScratch is null || _positionScratch.Length < _cellCount)
                    {
                        _positionScratch = new Vector3[Math.Max(_cellCount, 1024)];
                        _positionStampScratch = new int[_positionScratch.Length];
                    }

                    (_position, _positionStamp) = (_positionScratch, _positionStampScratch!);
                }

                if (++_positionStampCounter == int.MaxValue)
                {
                    Array.Clear(_positionStamp);
                    _positionStampCounter = 1;
                }

                (_stampSample, _stampValue) = (k, _positionStampCounter);
            }

            return _stampValue;
        }

        [ThreadStatic]
        private static int[]? _liveSlotScratch;

        /// <summary>The live slots (bits set in <paramref name="live"/>) whose probe cell is still filled, in slot order.</summary>
        private int[] LiveSlots(ulong[] live, out int count)
        {
            var slots = _liveSlotScratch is { } s && s.Length >= _cellCount ? s : (_liveSlotScratch = new int[Math.Max(_cellCount, 1024)]);
            count = 0;
            var words = (_cellCount + 63) >> 6;
            for (var w = 0; w < words; w++)
            {
                for (var bits = live[w]; bits != 0; bits &= bits - 1)
                {
                    var i = (w << 6) + System.Numerics.BitOperations.TrailingZeroCount(bits);
                    if (_probe.Grid.MaterialAt(_cellIndex[i]) != 0)
                    {
                        slots[count++] = i;
                    }
                }
            }

            return slots;
        }

        /// <summary>
        /// Puts the positions of the first <paramref name="count"/> <paramref name="slots"/> at the sample stamped <paramref name="stamp"/> (those not there
        /// yet), one by one with <see cref="Vector3.Transform(Vector3, Quaternion)"/> itself: the reference path's (the kernels rotate with <see cref="KMath.RotateAdd"/>,
        /// the same floats).
        /// </summary>
        private void Positions(int[] slots, int count, Quaternion q, Vector3 t, int stamp)
        {
            for (var j = 0; j < count; j++)
            {
                _ = Position(slots[j], q, t, stamp);
            }
        }

        /// <summary>The candidate cell <paramref name="i"/>'s centre in the field frame at the pose (<paramref name="q"/>, <paramref name="t"/>) of the sample stamped <paramref name="stamp"/>.</summary>
        private Vector3 Position(int i, Quaternion q, Vector3 t, int stamp)
        {
            if (_positionStamp[i] == stamp)
            {
                return _position[i];
            }

            var p = Vector3.Transform(_cellCenter[i], q) + t;
            _position[i] = p;
            _positionStamp[i] = stamp;
            return p;
        }

        // 段 A-3 (docs/plans/GPU_VOXEL_PLAN.md §7): what the contact cells bear, in kernel form (HoldKernel, run here as one thread). The reference
        // path (ReferencePath) keeps the code each replaced (…Reference): the oracle the tests compare the kernels against.

        /// <summary>The scratch <see cref="HoldKernel"/> uses (one set per thread, reused; the hits it reads are the overlap kernel's arrays).</summary>
        private sealed class HoldBuffers
        {
            /// <summary>Bins the stamp covers (the overlaps' key box across the blow; a wider box falls back to searching the bins found).</summary>
            private const int BinCapacity = 1 << 16;

            public int[] KeyU = new int[64];
            public int[] KeyW = new int[64];
            public int[] BinU = new int[64];
            public int[] BinW = new int[64];
            public float[] HitStrength = new float[64];
            public float[] BinStrength = new float[64];
            public float[] Distinct = new float[64];
            public readonly int[] MaterialCount = new int[256];
            public readonly int[] BinStamp = new int[BinCapacity];
            public readonly int[] BinAt = new int[BinCapacity];
            public int[] CellStamp = new int[1024];
            private int _binMark;
            private int _cellMark;

            /// <summary>Grows the per-hit scratch to hold <paramref name="n"/> hits (the kernel path reads the hits in the overlap kernel's arrays).</summary>
            public void EnsureHits(int n)
            {
                if (KeyU.Length < n)
                {
                    var length = Math.Max(n, 2 * KeyU.Length);
                    (KeyU, KeyW, BinU, BinW) = (new int[length], new int[length], new int[length], new int[length]);
                    (HitStrength, BinStrength, Distinct) = (new float[length], new float[length], new float[length]);
                }
            }

            /// <summary>The first of <paramref name="count"/> marks no bin of <see cref="BinStamp"/> holds yet (the kernel takes them one per call).</summary>
            public int ReserveBinMarks(int count)
            {
                if (_binMark > int.MaxValue - count - 1)
                {
                    Array.Clear(BinStamp);
                    _binMark = 0;
                }

                var first = _binMark + 1;
                _binMark += count;
                return first;
            }

            /// <summary>A mark no field cell of <see cref="CellStamp"/> holds yet (grown to <paramref name="cells"/>).</summary>
            public int NextCellMark(int cells)
            {
                if (CellStamp.Length < cells)
                {
                    CellStamp = new int[Math.Max(cells, 2 * CellStamp.Length)];
                    _cellMark = 0;
                }

                if (++_cellMark == int.MaxValue)
                {
                    Array.Clear(CellStamp);
                    _cellMark = 1;
                }

                return _cellMark;
            }
        }

        [ThreadStatic]
        private static HoldBuffers? _holdBuffers;

        private static HoldBuffers HoldScratch => _holdBuffers ??= new HoldBuffers();

        /// <summary>One bin of the contact patch: its place across the blow, where the field's face starts along it (field frame), and the two materials there.</summary>
        private readonly record struct PatchBin((int, int) Key, float Front, byte Probe, byte Field);

        /// <summary>The force [N] it takes to push through one side of the <paramref name="patch"/> (as
        /// <see cref="ResistanceReference"/>, over the patch's bins).</summary>
        private float HoldReference(List<PatchBin> patch, bool probeSide)
        {
            var grid = probeSide ? _probe.Grid : _field.Grid;
            Span<float> strengths = patch.Count <= 256 ? stackalloc float[patch.Count] : new float[patch.Count];
            for (var i = 0; i < patch.Count; i++)
            {
                var bin = patch[i];
                var mechanics = grid.Palette[probeSide ? bin.Probe : bin.Field].MechanicsOrDefault;
                strengths[i] = probeSide ? mechanics.Strength : FieldStrength(mechanics);
            }
            strengths.Sort();
            // Strongest first: the i-th weakest has (n − i) bins at least as strong.
            var hold = 0f;
            for (var i = 0; i < strengths.Length; i++)
            {
                hold = MathF.Max(hold, strengths[i] * (strengths.Length - i) * _bin * _bin);
            }

            return hold;
        }

        /// <summary>
        /// The force [N] it takes to push through one side's cells among <paramref name="overlaps"/>: going from its
        /// weakest material to its strongest, the weaker cells give way and leave the load on the stronger ones, so the
        /// side holds until the force passes <c>strength × area</c> for every material (the area of the cells of that
        /// material or stronger, across the blow).
        /// </summary>
        private float ResistanceReference(List<(int Slot, int Field, Vector3 At)> overlaps, bool probeSide, Vector3 along)
        {
            var n = overlaps.Count;
            var strengths = _strengthScratch is { } s0 && s0.Length >= n ? s0 : _strengthScratch = new float[Math.Max(n, 64)];
            var distinct = _distinctScratch is { } d0 && d0.Length >= n ? d0 : _distinctScratch = new float[Math.Max(n, 64)];
            var kinds = 0;
            for (var i = 0; i < n; i++)
            {
                var (slot, field, _) = overlaps[i];
                var grid = probeSide ? _probe.Grid : _field.Grid;
                var material = probeSide ? grid.MaterialAt(_cellIndex[slot]) : FieldMaterial(field);
                var mechanics = material == 0 ? VoxelMechanics.Default : grid.Palette[material].MechanicsOrDefault;
                var strength = probeSide ? mechanics.Strength : FieldStrength(mechanics);
                strengths[i] = strength;
                if (Array.IndexOf(distinct, strength, 0, kinds) < 0)
                {
                    distinct[kinds++] = strength;
                }
            }

            // Area() reads the strengths by index, and its own bin set is a different scratch, so the two may nest.
            var hold = 0f;
            for (var k = 0; k < kinds; k++)
            {
                var strength = distinct[k];
                hold = MathF.Max(hold, strength * Area(overlaps, along, strengths, strength));
            }

            return hold;
        }

        /// <summary>
        /// How far the contact gives [m] where the two touch now: the probe's give there, plus the give of the hardest field material it
        /// touches (what stops a blade is the bone it meets, not the flesh around it).
        /// </summary>
        private float GiveReference(List<(int Slot, int Field, Vector3 At)> overlaps)
        {
            float probeGive = 0f, hardest = -1f, fieldGive = VoxelMechanics.Default.Give;
            var n = 0;
            foreach (var (slot, field, _) in overlaps)
            {
                var pm = _probe.Grid.MaterialAt(_cellIndex[slot]);
                probeGive += (pm == 0 ? VoxelMechanics.Default : _probe.Grid.Palette[pm].MechanicsOrDefault).Give;
                n++;
                var fm = FieldMaterial(field);
                var k = fm == 0 ? VoxelMechanics.Default : _field.Grid.Palette[fm].MechanicsOrDefault;
                if (FieldStrength(k) > hardest)
                {
                    hardest = FieldStrength(k);
                    fieldGive = k.Give;
                }
            }

            return MathF.Max(1e-5f, (n == 0 ? VoxelMechanics.Default.Give : probeGive / n) + fieldGive);
        }

        /// <summary>
        /// 2026-11-24 (PhysicsVersion 93): the yielding side's cells in the way are cut by <paramref name="advance"/> [m] of the blow,
        /// not broken whole the moment they yield. A cell is cut through once the blow has advanced across its whole depth along
        /// the blow (its extent along <paramref name="along"/>): each advance wears that share of its toughness away
        /// (<see cref="VoxelGrid.Wear"/>, the same toughness a pressed face wears), and it breaks when none is left. A blade that
        /// stops partway leaves the cell standing, notched — so a bone a few cells across holds unless the blow has the energy to
        /// cut all the way through it (plastic work: strength × area × depth), rather than snapping the moment the edge bites.
        /// </summary>
        private void CutInto(List<(int Slot, int Field, Vector3 At)> now, bool probeYields, bool fieldYields, float advance, Vector3 along,
            Quaternion probeToField, List<RemovedVoxel> removedProbe, List<RemovedVoxel> removedField)
        {
            if (advance <= 0f)
            {
                return;
            }

            var probeAlong = Vector3.Transform(along, Quaternion.Conjugate(probeToField));
            var probeShare = advance / Extent(_probe.Grid.CellSize, probeAlong);
            var fieldShare = advance / Extent(_field.Grid.CellSize, along);
            var probeCut = _probeCutScratch ??= [];
            var fieldCut = _fieldCutScratch ??= [];
            probeCut.Clear();
            fieldCut.Clear();
            foreach (var (slot, fieldCell, _) in now)
            {
                if (probeYields && probeCut.Add(_cellIndex[slot]))
                {
                    _probe.Grid.Wear(_cellIndex[slot], probeShare, removedProbe);
                }

                var material = _field.Grid.MaterialAt(fieldCell);
                if (fieldYields && material != 0 && fieldCut.Add(fieldCell) && _field.Grid.Wear(fieldCell, fieldShare, removedField))
                {
                    (_brokenField ??= [])[fieldCell] = material;
                    _brokenStamp[fieldCell] = _brokenMark;
                    _brokenWas[fieldCell] = material;
                }
            }
        }

        // One pair of sets per thread, reused by every sweep (a sweep is made per contact; these must not allocate per step).
        [ThreadStatic]
        private static HashSet<int>? _probeCutScratch;
        [ThreadStatic]
        private static HashSet<int>? _fieldCutScratch;

        /// <summary>How deep [m] a box cell of <paramref name="size"/> is along the unit direction <paramref name="along"/> (its own frame).</summary>
        private static float Extent(Vector3 size, Vector3 along)
            => MathF.Max(1e-6f, (MathF.Abs(along.X) * size.X) + (MathF.Abs(along.Y) * size.Y) + (MathF.Abs(along.Z) * size.Z));

        /// <summary>A field cell's material, or what it was if this sweep broke it.</summary>
        private byte FieldMaterial(int cell) => _brokenField is { } broken && broken.TryGetValue(cell, out var was) ? was : _field.Grid.MaterialAt(cell);

        /// <summary>The impulse given to the probe this sweep (the field got the opposite).</summary>
        public Vector3 ImpulseOnProbe { get; private set; }

        /// <summary>Applies <paramref name="impulse"/> to the probe at <paramref name="point"/>, and its opposite to the field.</summary>
        private void Push(Vector3 point, Vector3 impulse)
        {
            ImpulseOnProbe += impulse;
            Apply(_probe.BodyId, _probeNow, point, impulse);
            Apply(_field.BodyId, _fieldNow, point, -impulse);
        }

        private void Apply(int id, BodyState s, Vector3 point, Vector3 impulse)
        {
            var world = _probe.World;
            if (world.IsKinematic(id))
            {
                return;
            }

            world.ApplyLinearImpulse(id, impulse);
            world.ApplyAngularImpulse(id, Vector3.Cross(point - s.Position, impulse));
        }

        /// <summary>How far [m] a point riding on the probe (<paramref name="onProbe"/>, probe frame) moves along
        /// <paramref name="along"/> (field frame) from sample <paramref name="k"/> − 1 to <paramref name="k"/>.</summary>
        private float Advance(Vector3 onProbe, int k, Vector3 along)
        {
            var (q0, t0) = Pose(Math.Max(0, k - 1));
            var (q1, t1) = Pose(k);
            var moved = (Vector3.Transform(onProbe, q1) + t1) - (Vector3.Transform(onProbe, q0) + t0);
            return MathF.Max(0f, Vector3.Dot(moved, along));
        }

        /// <summary>
        /// Moves the lighter body back so the contact point riding on the probe (<paramref name="onProbe"/>, probe frame) sits
        /// where it was at sample <paramref name="k"/> relative to the field (the turn is left as it is). At sample 0 there is no
        /// earlier free place to go back to: pushes them apart along the face by as far as they overlap now (<see cref="PushOutDepth"/>).
        /// </summary>
        private void Separate(Vector3 onProbe, Vector3 normal, int k, Vector3 point)
        {
            var world = _probe.World;
            if (world.IsKinematic(_probe.BodyId) && world.IsKinematic(_field.BodyId))
            {
                return;
            }

            var (qk, tk) = Pose(k);
            var (qEnd, tEnd) = Pose(_samples);
            var shift = k > 0 ? Vector3.Transform((Vector3.Transform(onProbe, qk) + tk) - (Vector3.Transform(onProbe, qEnd) + tEnd), _fieldNow.Orientation)
                : normal * PushOutDepth(Vector3.Transform(normal, Quaternion.Conjugate(_fieldNow.Orientation)));
            var probeMass = world.GetMass(_probe.BodyId);
            var fieldMass = world.GetMass(_field.BodyId);
            var moveProbe = !world.IsKinematic(_probe.BodyId) && (world.IsKinematic(_field.BodyId) || probeMass <= fieldMass);
            if (moveProbe)
            {
                MoveApart(world, _probe.BodyId, shift, point, LoosePair);
            }
            else if (!world.IsKinematic(_field.BodyId))
            {
                MoveApart(world, _field.BodyId, -shift, point, LoosePair);
            }
        }

        /// <summary>
        /// How far [m] the probe, as it is now, must move out along the field's face (<paramref name="localNormal"/>, field frame) to
        /// touch no filled field cell (cells broken during this sweep still count), in whole samples, up to <see cref="MaxPushOut"/>
        /// samples (a deeper overlap is pushed out that far now and the rest on the next steps).
        /// </summary>
        private float PushOutDepth(Vector3 localNormal)
        {
            var (rotation, translation) = Pose(_samples);
            var grid = _field.Grid;
            var points = new List<Vector3>(_cellCount);
            for (var i = 0; i < _cellCount; i++)
            {
                if (_probe.Grid.MaterialAt(_cellIndex[i]) != 0)
                {
                    points.Add(Vector3.Transform(_cellCenter[i], rotation) + translation);
                }
            }

            for (var n = 1; n <= MaxPushOut; n++)
            {
                if (!Touches(localNormal * (n * _sample)))
                {
                    // The overlap ends inside the last sample: halve the step down to the depth where they part (PushOutRefine).
                    var clear = n * _sample;
                    var touching = (n - 1) * _sample;
                    for (var h = 0; h < (LoosePair ? PushOutRefine : 0); h++)
                    {
                        var middle = 0.5f * (touching + clear);
                        if (Touches(localNormal * middle))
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

            return MaxPushOut * _sample;

            bool Touches(Vector3 offset)
            {
                foreach (var point in points)
                {
                    var field = grid.CellAt(point + offset);
                    if (field >= 0 && (grid.MaterialAt(field) != 0 || _brokenField?.ContainsKey(field) == true))
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        private static Vector3 VelocityAt(BodyState s, Vector3 point) => s.LinearVelocity + Vector3.Cross(s.AngularVelocity, point - s.Position);

        /// <summary>
        /// The blow's effective mass along <paramref name="direction"/> at <paramref name="point"/>: as <see cref="EffectiveMass"/>,
        /// with the mass joined behind each side added to that side (a side that cannot move stays immovable).
        /// </summary>
        private float BlowMass(Vector3 point, Vector3 direction, float extraProbe = 0f, float extraField = 0f)
        {
            static float Side(float inverse, float behind) => inverse <= 1e-12f ? 0f : 1f / ((1f / inverse) + behind);
            var inverse = Side(InverseMass(_probe.BodyId, _probeNow, point, direction), _probeBehind + extraProbe)
                + Side(InverseMass(_field.BodyId, _fieldNow, point, direction), _fieldBehind + extraField);
            return inverse > 1e-12f ? 1f / inverse : 0f;
        }

        /// <summary>
        /// The pair's Coulomb friction coefficient: the lower of the two bodies' (their surfaces' materials, VoxelBody), as the physics combines
        /// a pair it touches itself; 0 for a pair the physics does touch itself (its contact already has that friction: one model per pair, §1.5).
        /// The voxel contact is the only contact of a weapon or a prop (their box colliders are kept off every other body). Only between loose
        /// bodies for now: between jointed ones (a ragdoll's parts, worn gloves, a held weapon) the repeated push-out of overlapping soft parts
        /// made the friction far too strong (a downed body could no longer be dragged: 1 m → 0.33 m in 12 s), a shortcut in docs/DEBT.md. Without it two voxel bodies met face to face slid on each other with nothing to stop them: a cup, a plate or a
        /// broken blade left on a table crept a few millimetres a second and walked off the edge (2026-12-19).
        /// </summary>
        private float PairFriction => LoosePair ? MathF.Min(_probe.World.GetFriction(_probe.BodyId), _field.World.GetFriction(_field.BodyId)) : 0f;

        /// <summary>
        /// Whether the voxel contact is this pair's only contact and neither body is jointed: a prop, a dropped weapon or a broken piece against
        /// another (a cup on a table, a blade on the floor's props). Such a pair is pushed apart by turning as well as moving (<see cref="MoveApart"/>),
        /// to the depth inside the last sample (<see cref="PushOutRefine"/>), and has friction; a pair the physics touches itself, or one with a
        /// jointed body (a ragdoll's part, worn gloves, a held weapon), keeps the whole-sample parallel push and no friction (docs/DEBT.md).
        /// </summary>
        private bool LoosePair => !_probe.World.MakesContacts(_probe.BodyId, _field.BodyId)
            && !_probe.World.IsJointed(_probe.BodyId) && !_field.World.IsJointed(_field.BodyId);

        /// <summary>The Coulomb friction on the probe at a stop: against the slip across the face (<paramref name="relative"/>: the probe's
        /// velocity on the field's at the contact), as much as stops it, but no more than the friction coefficient times the push across the face.</summary>
        private Vector3 FrictionImpulse(Vector3 point, Vector3 normal, Vector3 relative, float normalImpulse)
        {
            var slip = relative - (normal * Vector3.Dot(relative, normal));
            var slipSpeed = slip.Length();
            if (slipSpeed <= 1e-6f || normalImpulse <= 0f)
            {
                return Vector3.Zero;
            }

            var across = slip / slipSpeed;
            return -across * MathF.Min(EffectiveMass(point, across) * slipSpeed, PairFriction * normalImpulse);
        }

        /// <summary>The two bodies' effective mass for a push along <paramref name="direction"/> at <paramref name="point"/>
        /// (their masses and turning, a kinematic body counting as immovable). 0 if neither can move.</summary>
        private float EffectiveMass(Vector3 point, Vector3 direction)
        {
            var inverse = InverseMass(_probe.BodyId, _probeNow, point, direction) + InverseMass(_field.BodyId, _fieldNow, point, direction);
            return inverse > 1e-12f ? 1f / inverse : 0f;
        }

        private float InverseMass(int id, BodyState s, Vector3 point, Vector3 direction)
        {
            var world = _probe.World;
            if (world.IsKinematic(id))
            {
                return 0f;
            }

            var r = point - s.Position;
            var torque = Vector3.Cross(r, direction);
            var local = Vector3.Transform(torque, Quaternion.Conjugate(s.Orientation));
            var inertia = world.GetLocalInertiaDiagonal(id);
            var spin = Vector3.Transform(local / Vector3.Max(inertia, new Vector3(1e-12f)), s.Orientation);
            return (1f / world.GetMass(id)) + Vector3.Dot(Vector3.Cross(spin, r), direction);
        }

        public static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            var t = ab.LengthSquared() > 1e-12f ? Math.Clamp(Vector3.Dot(p - a, ab) / ab.LengthSquared(), 0f, 1f) : 0f;
            return Vector3.Distance(p, a + (ab * t));
        }
    }

    /// <summary>
    /// The outward face of the field where the probe touches it (field grid frame, unit): from every touched cell, the
    /// directions to its open neighbours (empty, or off the grid), summed. Falls back to "away from the grid's centre"
    /// (the shortest way out of a deep overlap, when the open sides cancel).
    /// </summary>
    private static Vector3 OutwardNormal(VoxelGrid grid, List<(int Slot, int Field, Vector3 At)> touching)
    {
        var (nx, ny, nz) = grid.Dimensions;
        var sum = Vector3.Zero;
        Span<(int X, int Y, int Z)> steps = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];
        foreach (var f in touching.Select(o => o.Field).Distinct())
        {
            var (x, y, z) = grid.Coordinates(f);
            foreach (var (dx, dy, dz) in steps)
            {
                var (ax, ay, az) = (x + dx, y + dy, z + dz);
                var open = ax < 0 || ay < 0 || az < 0 || ax >= nx || ay >= ny || az >= nz || grid.At(ax, ay, az) == 0;
                if (open)
                {
                    sum += new Vector3(dx, dy, dz);
                }
            }
        }

        if (sum.LengthSquared() > 1e-8f)
        {
            return Vector3.Normalize(sum);
        }

        var away = touching.Aggregate(Vector3.Zero, (s, o) => s + o.At);
        return away.LengthSquared() > 1e-12f ? Vector3.Normalize(away) : Vector3.UnitY;
    }
}
