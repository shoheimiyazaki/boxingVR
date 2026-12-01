using System.Buffers.Binary;
using Aigis.Foundation.Fixed;

namespace Aigis.Physics.Voxels.Lite;

/// <summary>One step's contact for a striker/target pair. Entry and velocity are in the target-local frame.</summary>
public readonly record struct LiteImpact(int Step, int StrikerId, int PartId, int FirstSlice, int LastSlice,
    FixVec3 Entry, FixVec3 RelativeVelocity, Fix EffectiveMass, Fix StepFraction)
{
    // 13 signed 32-bit integers, little endian; the six components and two scalar measurements store raw Q16.16.
    public const int EncodedSize = 13 * sizeof(int);

    public static IComparer<LiteImpact> Order { get; } = Comparer<LiteImpact>.Create(static (a, b) =>
    {
        var step = a.Step.CompareTo(b.Step);
        if (step != 0)
        {
            return step;
        }

        var striker = a.StrikerId.CompareTo(b.StrikerId);
        return striker != 0 ? striker : a.PartId.CompareTo(b.PartId);
    });

    public static LiteImpact FromContact(int step, int strikerId, int partId, int firstSlice, int lastSlice,
        LiteContact contact, FixVec3 velocity, Fix effectiveMass)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(firstSlice);
        ArgumentOutOfRangeException.ThrowIfLessThan(lastSlice, firstSlice);
        var first = At(contact.FirstAlong);
        var last = At(contact.LastAlong);
        var impact = new LiteImpact(step, strikerId, partId, first, last, contact.Entry, velocity, effectiveMass, contact.Time);
        return impact.Valid ? impact : throw new ArgumentException("Invalid Lite impact.", nameof(contact));

        int At(Fix along)
        {
            if (along.Raw is < 0 or > Fix.Scale)
            {
                throw new ArgumentOutOfRangeException(nameof(contact), "Contact fractions must be between zero and one.");
            }

            return firstSlice + (int)(((long)(lastSlice - firstSlice) * along.Raw + (Fix.Scale / 2)) / Fix.Scale);
        }
    }

    public bool TryWrite(Span<byte> destination)
    {
        if (destination.Length < EncodedSize || !Valid)
        {
            return false;
        }

        ReadOnlySpan<int> fields = stackalloc int[]
        {
            Step, StrikerId, PartId, FirstSlice, LastSlice,
            Entry.X.Raw, Entry.Y.Raw, Entry.Z.Raw,
            RelativeVelocity.X.Raw, RelativeVelocity.Y.Raw, RelativeVelocity.Z.Raw,
            EffectiveMass.Raw, StepFraction.Raw,
        };
        for (var i = 0; i < fields.Length; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(destination[(i * sizeof(int))..], fields[i]);
        }

        return true;
    }

    public static bool TryRead(ReadOnlySpan<byte> source, out LiteImpact impact)
    {
        impact = default;
        if (source.Length < EncodedSize)
        {
            return false;
        }

        Span<int> fields = stackalloc int[EncodedSize / sizeof(int)];
        for (var i = 0; i < fields.Length; i++)
        {
            fields[i] = BinaryPrimitives.ReadInt32LittleEndian(source[(i * sizeof(int))..]);
        }

        var decoded = new LiteImpact(fields[0], fields[1], fields[2], fields[3], fields[4],
            new FixVec3(new Fix(fields[5]), new Fix(fields[6]), new Fix(fields[7])),
            new FixVec3(new Fix(fields[8]), new Fix(fields[9]), new Fix(fields[10])),
            new Fix(fields[11]), new Fix(fields[12]));
        if (!decoded.Valid)
        {
            return false;
        }

        impact = decoded;
        return true;
    }

    private bool Valid => Step >= 0 && StrikerId >= 0 && PartId >= 0 && PartId != StrikerId
        && FirstSlice >= 0 && LastSlice >= FirstSlice && EffectiveMass.Raw > 0 && StepFraction.Raw is >= 0 and <= Fix.Scale;
}
