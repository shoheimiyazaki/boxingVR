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
        (int Low, int High)? layers = null, Fix? tensileScale = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (pushRaw <= 0 || energyRaw <= 0)
        {
            return null;
        }

        var force = LiteMechanical.ElasticForce(pushRaw, energyRaw, stiffnessKiloNewtons);
        LiteBendFailure? worst = null;
        foreach (var slice in profile.Slices)
        {
            var takeHigh = supports.KeepAnchor ? profile.LayerCenter(slice.BendLayer) >= supports.Anchor : supports.TakeHigh;
            if (!profile.CanSplit(slice.BendLayer, takeHigh)
                || (layers is { } range && (slice.BendLayer < range.Low || slice.BendLayer > range.High))
                || slice.BendMomentRaw <= 0)
            {
                continue;
            }

            var limit = tensileScale is { } scale
                ? (long)Int128.Clamp((Int128)slice.BendMomentRaw * scale.Raw / Fix.Scale, 1, long.MaxValue) : slice.BendMomentRaw;
            var moment = MomentAt(force, load, slice.AxialCenter, supports);
            if (moment > limit && (worst is not { } best || (Int128)moment * best.LimitRaw > (Int128)best.MomentRaw * limit))
            {
                worst = new LiteBendFailure(profile.Axis, slice.BendLayer, takeHigh, moment, limit);
            }
        }

        return worst;
    }
}
