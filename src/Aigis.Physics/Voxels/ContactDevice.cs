using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels.Kernels;

namespace Aigis.Physics.Voxels;

/// <summary>
/// One pair of a list a contact device resolves (docs/plans/GPU_VOXEL_PLAN.md §7 段 B-2): the pair kernel's constants as the CPU made them (the
/// device replaces the marks and the buffers' capacities with its own), and what the kernel reads that lives with the grids: the probe's and the
/// field's cells, the probe's filled cells by brick, the field's distance field, the two palettes' tables, and where the probe's poses sit in the
/// list's pose array. A far pair (<see cref="PairKernel.Pair.Far"/>) carries nothing else.
/// </summary>
public readonly record struct ContactPairInput(
    PairKernel.Pair Pair,
    VoxelGrid? Probe,
    VoxelGrid? Field,
    VoxelContact.KernelFilled? ProbeFilled,
    byte[]? FieldDistance,
    VoxelContact.MechanicsTable? ProbeTable,
    VoxelContact.MechanicsTable? FieldTable,
    int PoseOffset);

/// <summary>
/// What a contact device found: the first pair that did not miss and its outcome (<see cref="PairKernel.Found"/>; index −1: none), the cell edits
/// of a blow (the first <see cref="RunKernel.Result.EventCount"/> × <see cref="RunKernel.EventSize"/> ints), and whether the blow ran past the
/// device's buffer of edits (<see cref="Overflow"/>: the device's copies of the two grids are thrown away, and the CPU resolves that pair itself).
/// On a touch the device has already copied the two grids' cells (material, health, stain) back into the CPU's arrays.
/// </summary>
public readonly record struct ContactDeviceResult(PairKernel.Found Found, int[] Events, bool Overflow);

/// <summary>
/// A device that resolves a list of pairs in one submission (VoxelContact.ResolveFirst; the GPU: Aigis.Compute). It runs the very kernel the CPU
/// path runs (<see cref="PairKernel.Run{TS,TI,TF,TB,TV,TU,TE,TG}"/>), on copies of the grids it keeps (uploaded again when a grid's
/// <see cref="VoxelGrid.Version"/> moves).
/// </summary>
public interface IContactDevice
{
    /// <summary>The device's name (for the log and the record).</summary>
    public string Name { get; }

    /// <summary>
    /// Resolves <paramref name="pairs"/> in order up to the first that does not miss (a blow whose heightfield outgrows the device's buffers is
    /// run again after growing them: it never comes back as <see cref="RunKernel.Grow"/>). <paramref name="poses"/> holds every near pair's poses
    /// (<see cref="RunKernel.PoseSize"/> floats per sample, from its <see cref="ContactPairInput.PoseOffset"/>).
    /// </summary>
    public ContactDeviceResult Run(IReadOnlyList<ContactPairInput> pairs, float[] poses, int poseFloats);
}
