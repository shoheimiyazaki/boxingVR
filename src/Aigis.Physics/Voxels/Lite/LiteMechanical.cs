using Aigis.Foundation.Fixed;
using Aigis.Foundation.Voxels;

namespace Aigis.Physics.Voxels.Lite;

internal static class LiteMechanical
{
    public const long ScaleSquared = (long)Fix.Scale * Fix.Scale;
    public static readonly Fix FlowMargin = Fix.FromSingle(VoxelContact.FlowMargin);

    public static long Strength(VoxelMaterial material) =>
        1_000_000L * Fix.FromSingle(material.MechanicsOrDefault.Strength / 1_000_000f).Raw;

    public static int Give(VoxelMaterial material) => int.Max(1, Fix.FromSingle(material.MechanicsOrDefault.Give).Raw);

    public static long Kinetic(int massRaw, int speedRaw) =>
        checked((long)((Int128)massRaw * speedRaw * speedRaw / (2 * Fix.Scale)));

    public static long Push(long energyRaw, int giveRaw) =>
        (long)Int128.Min((Int128)energyRaw * Fix.Scale / giveRaw, long.MaxValue);

    public static long Hold(long pressure, int width, int length) =>
        checked((long)((Int128)pressure * width * length / Fix.Scale));

    public static long ElasticForce(long push, long energy, Fix? stiffnessKiloNewtons)
    {
        if (stiffnessKiloNewtons is not { } stiffness)
        {
            return push;
        }

        ArgumentOutOfRangeException.ThrowIfNegative(stiffness.Raw, nameof(stiffnessKiloNewtons));
        // Work = k x² / 2. Scale the radicand for a force in Q32.32 N.
        var squared = (UInt128)energy * (uint)stiffness.Raw * (2_000UL * Fix.Scale);
        if (squared >= (UInt128)push * (ulong)push)
        {
            return push;
        }

        if (squared <= ulong.MaxValue)
        {
            return (long)Fix.IntegerSqrt((ulong)squared);
        }

        var root = (UInt128)Fix.IntegerSqrt((ulong)(squared >> 64)) + 1;
        root <<= 32;
        for (var next = (root + squared / root) >> 1; next < root; next = (root + squared / root) >> 1)
        {
            root = next;
        }

        return (long)root;
    }
}
