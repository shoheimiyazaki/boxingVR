using Aigis.Foundation.Fixed;

namespace Aigis.Physics.Voxels.Lite;

internal readonly record struct LiteBeamCell(int U, int V, int Stiffness, int Tensile);

/// <summary>Transformed-section bending limits around the two transverse axes.</summary>
internal static class LiteBeamSection
{
    public static (long U, long V) Limits(ReadOnlySpan<LiteBeamCell> cells, int uStep, int vStep)
    {
        if (cells.IsEmpty)
        {
            return default;
        }

        long total = 0, sumU = 0, sumV = 0;
        Int128 squaredU = 0, squaredV = 0;
        foreach (var cell in cells)
        {
            total += cell.Stiffness;
            var eu = (long)cell.Stiffness * cell.U;
            var ev = (long)cell.Stiffness * cell.V;
            sumU += eu;
            sumV += ev;
            squaredU += (Int128)eu * cell.U;
            squaredV += (Int128)ev * cell.V;
        }

        var area = (long)uStep * vStep;
        return (Moment(cells, total, sumU, squaredU, uStep, area, useU: true),
            Moment(cells, total, sumV, squaredV, vStep, area, useU: false));
    }

    private static long Moment(ReadOnlySpan<LiteBeamCell> cells, long total, long sum, Int128 squared, int step, long area, bool useU)
    {
        // Stress rises with E times the distance from the E-weighted neutral axis. Test the outer edge of each cell.
        Int128 worst = 0;
        var tensileAtWorst = 1;
        foreach (var cell in cells)
        {
            var at = useU ? cell.U : cell.V;
            var distance = Int128.Abs(2 * ((Int128)at * total - sum)) + total;
            var stress = distance * cell.Stiffness;
            if (stress * tensileAtWorst > worst * cell.Tensile)
            {
                worst = stress;
                tensileAtWorst = cell.Tensile;
            }
        }

        // Within-cell inertia adds E/12 for each cell. E's common unit cancels when EI is divided by stress.
        var inertia = 12 * (total * squared - (Int128)sum * sum) + (Int128)total * total;
        var modulus = checked(inertia * step * area) / (6 * worst);
        return checked((long)(modulus * tensileAtWorst * 1_000_000 / ((long)Fix.Scale * Fix.Scale)));
    }
}
