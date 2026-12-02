using System.Numerics;
using Aigis.Foundation.Fixed;

namespace Aigis.Physics.Voxels.Lite;

/// <summary>One anchor acts as a cantilever. Two anchors support the beam at both points.</summary>
public readonly record struct LiteSupports(Fix Anchor, Fix? Other, bool TakeHigh = true, bool KeepAnchor = false);

public readonly record struct LiteBendFailure(int Axis, int GridLayer, bool TakeHigh, long MomentRaw, long LimitRaw)
{
    public VoxelBreak ToVoxelBreak() => new(Axis, GridLayer, TakeHigh, (float)((double)MomentRaw / LimitRaw));
}

/// <summary>Beam loading in Q32.32 N and N·m. Body and item sections use the same solver.</summary>
public static class LiteBend
{
    /// <summary>Convert a centred, simply supported beam stiffness to the stiffness at the grips and contact.</summary>
    public static Fix? GripStiffness(Fix? centered, LiteProfile profile, Fix load, LiteSupports supports)
    {
        if (centered is not { } stiffness)
        {
            return null;
        }

        var length = (long)profile.OccupiedLength().Raw;
        ArgumentOutOfRangeException.ThrowIfNegative(stiffness.Raw, nameof(centered));
        if (stiffness.Raw == 0 || length == 0)
        {
            return default(Fix);
        }

        var first = (long)supports.Anchor.Raw;
        var second = supports.Other?.Raw ?? first;
        var low = long.Min(first, second);
        var high = long.Max(first, second);
        var a = load.Raw - low;
        var b = high - load.Raw;
        var gripSpan = high - low;
        // The common length scale cancels in the stiffness ratio.
        var largest = long.Max(long.Max(length, gripSpan), long.Max(long.Abs(a), long.Abs(b)));
        var shift = int.Max(0, BitOperations.Log2((ulong)largest) - 20);
        length >>= shift;
        a >>= shift;
        b >>= shift;
        gripSpan >>= shift;
        var lengthCubed = (Int128)length * length * length;
        Int128 numerator;
        Int128 denominator;
        if (a > 0 && b > 0)
        {
            // Deflection at an interior load is F a² b² / (3 EI L).
            numerator = lengthCubed * gripSpan;
            denominator = 16 * (Int128)a * a * b * b;
        }
        else
        {
            // An overhang has deflection F d² (d + L) / (3 EI). A single grip has L = 0.
            var overhang = long.Max(-a, -b);
            if (overhang == 0)
            {
                return new Fix(int.MaxValue);
            }

            numerator = lengthCubed;
            denominator = 16 * (Int128)overhang * overhang * (overhang + gripSpan);
        }

        return new Fix((int)Int128.Clamp(numerator * stiffness.Raw / denominator, 0, int.MaxValue));
    }

    public static long MomentAt(long forceRaw, Fix load, Fix section, LiteSupports supports)
    {
        var hit = (long)load.Raw;
        var at = (long)section.Raw;
        var anchor = (long)supports.Anchor.Raw;
        if (supports.Other is { } other && other != supports.Anchor)
        {
            var low = long.Min(anchor, other.Raw);
            var high = long.Max(anchor, other.Raw);
            if (hit >= low && hit <= high)
            {
                if (at < low || at > high)
                {
                    return 0;
                }

                var lever = at <= hit ? (at - low) * (Int128)(high - hit) : (high - at) * (Int128)(hit - low);
                return checked((long)(forceRaw * lever / ((high - low) * Fix.Scale)));
            }

            anchor = hit < low ? low : high;
        }

        return at < long.Min(anchor, hit) || at > long.Max(anchor, hit)
            ? 0 : checked((long)((Int128)forceRaw * long.Abs(at - hit) / Fix.Scale));
    }

    public static LiteBendFailure? Find(LiteProfile profile, Fix load, long pushRaw, long energyRaw, LiteSupports supports, Fix? stiffnessKiloNewtons,
        (int Low, int High)? layers = null, Fix? tensileScale = null, FixVec3? pushDirection = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (pushRaw <= 0 || energyRaw <= 0)
        {
            return null;
        }

        var (u, v) = pushDirection is { } direction
            ? (int.Abs((profile.Axis == 0 ? direction.Y : direction.X).Raw), int.Abs((profile.Axis == 2 ? direction.Y : direction.Z).Raw))
            : (0, 0);
        var transverse = (long)Fix.IntegerSqrt((ulong)((long)u * u + (long)v * v));
        if (pushDirection.HasValue && transverse == 0)
        {
            return null;
        }

        var acrossForce = pushDirection.HasValue ? (long)((Int128)pushRaw * long.Min(transverse, Fix.Scale) / Fix.Scale) : pushRaw;
        var force = LiteMechanical.ElasticForce(acrossForce, energyRaw, stiffnessKiloNewtons);
        LiteBendFailure? worst = null;
        foreach (var slice in profile.Slices)
        {
            var (limit, layer) = transverse > 0 ? InDirection(slice, u, v, transverse) : new LiteSectionLimit(slice.BendMomentRaw, slice.BendLayer);
            var section = profile.LayerCenter(layer);
            var takeHigh = supports.KeepAnchor ? section >= supports.Anchor : supports.TakeHigh;
            if (limit <= 0 || !profile.CanSplit(layer, takeHigh)
                || (layers is { } range && (layer < range.Low || layer > range.High)))
            {
                continue;
            }

            if (tensileScale is { } scale)
            {
                limit = (long)Int128.Clamp((Int128)limit * scale.Raw / Fix.Scale, 1, long.MaxValue);
            }

            var moment = MomentAt(force, load, section, supports);
            if (moment > limit && (worst is not { } best || (Int128)moment * best.LimitRaw > (Int128)best.MomentRaw * limit))
            {
                worst = new LiteBendFailure(profile.Axis, layer, takeHigh, moment, limit);
            }
        }

        return worst;
    }

    // Adding the peak stress of both components is an upper bound for oblique loading.
    private static LiteSectionLimit InDirection(LiteSlice slice, int u, int v, long transverse)
    {
        if (u == 0) { return slice.BendV; }
        if (v == 0) { return slice.BendU; }
        if (slice.BendU.MomentRaw == 0 || slice.BendV.MomentRaw == 0) { return default; }
        var stressU = (Int128)u * slice.BendV.MomentRaw;
        var stressV = (Int128)v * slice.BendU.MomentRaw;
        var product = (Int128)slice.BendU.MomentRaw * slice.BendV.MomentRaw;
        var (whole, remainder) = Int128.DivRem(product, stressU + stressV);
        var limit = whole * transverse + remainder * transverse / (stressU + stressV);
        return new LiteSectionLimit((long)Int128.Min(limit, long.MaxValue),
            stressU >= stressV ? slice.BendU.GridLayer : slice.BendV.GridLayer);
    }
}
