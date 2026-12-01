using Aigis.Foundation.Fixed;

namespace Aigis.Physics.Voxels.Lite;

/// <summary>Elastic section modulus along the two transverse grid axes, shared by bones and weapons.</summary>
internal struct LiteBeamSection
{
    private AxisMoments _u;
    private AxisMoments _v;
    private int _count;
    private int _tensile;

    public readonly bool HasCells => _count > 0;

    public void Add(int u, int v, int tensile)
    {
        _u.Add(u, _count);
        _v.Add(v, _count);
        _tensile = _count == 0 ? tensile : int.Min(_tensile, tensile);
        _count++;
    }

    public readonly long BendMoment(int uStep, int vStep)
    {
        var area = (long)uStep * vStep;
        var u = Moment(_u, uStep, area);
        var v = Moment(_v, vStep, area);
        return long.Min(u, v);
    }

    private readonly long Moment(AxisMoments axis, int step, long area)
    {
        var numerator = checked(axis.ModulusNumerator(_count) * step * area * _tensile * 1_000_000);
        var denominator = (Int128)axis.ModulusDenominator(_count) * Fix.Scale * Fix.Scale;
        return checked((long)(numerator / denominator));
    }

    private struct AxisMoments
    {
        private int _min;
        private int _max;
        private long _sum;
        private long _squared;

        public void Add(int coordinate, int previousCount)
        {
            _min = previousCount == 0 ? coordinate : int.Min(_min, coordinate);
            _max = previousCount == 0 ? coordinate : int.Max(_max, coordinate);
            _sum += coordinate;
            _squared = checked(_squared + (long)coordinate * coordinate);
        }

        // I/c with the within-cell rectangle inertia included. The common cell area is applied by BendMoment.
        public readonly Int128 ModulusNumerator(int count)
            => 12 * ((Int128)count * _squared - (Int128)_sum * _sum) + (Int128)count * count;

        public readonly long ModulusDenominator(int count)
            => checked(6 * long.Max(2 * _sum - (2L * _min - 1) * count, (2L * _max + 1) * count - 2 * _sum));
    }
}
