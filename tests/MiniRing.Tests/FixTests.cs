using Aigis.Foundation.Fixed;

namespace MiniRing.Tests;

[TestClass]
public sealed class FixTests
{
    [TestMethod]
    public void Arithmetic_PreservesSignsAndTruncatesTowardZero()
    {
        var a = Fix.FromSingle(-1.5f);
        var b = Fix.FromInt32(2);
        var zero = default(Fix);
        Assert.AreEqual(Fix.FromSingle(0.5f), a + b);
        Assert.AreEqual(Fix.FromSingle(-3.5f), a - b);
        Assert.AreEqual(Fix.FromSingle(1.5f), -a);
        Assert.AreEqual(Fix.FromInt32(-3), a * b);
        Assert.AreEqual(Fix.FromSingle(-0.75f), a / b);
        Assert.AreEqual(zero, a * zero);
        Assert.AreEqual(default, new Fix(-1) * new Fix(Fix.Scale / 2));
        Assert.AreEqual(default, new Fix(-1) / b);
        Assert.AreEqual((long)int.MinValue * int.MinValue, Fix.MultiplyRaw(new Fix(int.MinValue), new Fix(int.MinValue)));
        Assert.IsTrue(a < b && b > a && a <= a + zero && b >= b + zero);
        Assert.IsLessThan(0, a.CompareTo(b));
    }

    [TestMethod]
    public void Conversion_RoundsTiesToEvenAndRejectsInvalidInputs()
    {
        var ulp = 1f / Fix.Scale;
        foreach (var value in new[] { -32768f, -1.75f, -ulp, 0f, ulp, 1.75f, 32767.5f })
        {
            Assert.AreEqual(value, Fix.FromSingle(value).ToSingle());
        }

        Assert.AreEqual(0, Fix.FromSingle(0.5f * ulp).Raw);
        Assert.AreEqual(0, Fix.FromSingle(-0.5f * ulp).Raw);
        Assert.AreEqual(2, Fix.FromSingle(1.5f * ulp).Raw);
        Assert.AreEqual(-2, Fix.FromSingle(-1.5f * ulp).Raw);
        Assert.AreEqual(32768f, new Fix(int.MaxValue).ToSingle());
        Assert.ThrowsExactly<OverflowException>(() => Fix.FromSingle(32768f));
        Assert.ThrowsExactly<OverflowException>(() => Fix.FromSingle(-32769f));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Fix.FromSingle(float.NaN));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Fix.FromSingle(float.PositiveInfinity));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Fix.FromSingle(float.NegativeInfinity));
    }

    [TestMethod]
    public void Arithmetic_ThrowsOnOverflowAndDivisionByZero()
    {
        var min = new Fix(int.MinValue);
        var max = new Fix(int.MaxValue);
        var ulp = new Fix(1);
        var two = Fix.FromInt32(2);
        var zero = default(Fix);
        Assert.AreEqual(min, Fix.FromInt32(-32768));
        Assert.AreEqual(max, max + zero);
        Assert.ThrowsExactly<OverflowException>(() => Fix.FromInt32(32768));
        Assert.ThrowsExactly<OverflowException>(() => max + ulp);
        Assert.ThrowsExactly<OverflowException>(() => min - ulp);
        Assert.ThrowsExactly<OverflowException>(() => -min);
        Assert.ThrowsExactly<OverflowException>(() => max * two);
        Assert.ThrowsExactly<OverflowException>(() => max / ulp);
        Assert.ThrowsExactly<DivideByZeroException>(() => two / zero);
    }

    [TestMethod]
    public void SquareRoot_FloorsAtIntegerBoundaries()
    {
        Assert.AreEqual(0UL, Fix.IntegerSqrt(0));
        Assert.AreEqual(1UL, Fix.IntegerSqrt(1));
        Assert.AreEqual(3UL, Fix.IntegerSqrt(15));
        Assert.AreEqual(4UL, Fix.IntegerSqrt(16));
        Assert.AreEqual(4UL, Fix.IntegerSqrt(17));
        Assert.AreEqual((ulong)uint.MaxValue, Fix.IntegerSqrt(ulong.MaxValue));
        Assert.AreEqual(default, Fix.Sqrt(default));
        Assert.AreEqual(256, Fix.Sqrt(new Fix(1)).Raw);
        Assert.AreEqual(Fix.FromInt32(2), Fix.Sqrt(Fix.FromInt32(4)));
        AssertFloor((ulong)int.MaxValue * Fix.Scale, (ulong)Fix.Sqrt(new Fix(int.MaxValue)).Raw);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Fix.Sqrt(new Fix(-1)));
    }

    [TestMethod]
    public void Vector_UsesWideProductsAndRetainsTinyLengths()
    {
        var vector = new FixVec3(Fix.FromInt32(3), Fix.FromInt32(-4), default);
        var two = Fix.FromInt32(2);
        Assert.AreEqual(default, vector - vector);
        Assert.AreEqual(vector + vector, vector * two);
        Assert.AreEqual(vector, (vector * two) / two);
        Assert.AreEqual(Fix.FromInt32(25), FixVec3.Dot(vector, vector));
        Assert.AreEqual(Fix.FromInt32(5), vector.Length());
        Assert.AreEqual(new Fix(1), new FixVec3(new Fix(1), default, default).Length());
        var half = Fix.FromSingle(0.5f);
        Assert.AreEqual(new Fix(1), FixVec3.Dot(new FixVec3(half, half, default), new FixVec3(new Fix(1), new Fix(1), default)));

        var min = new Fix(int.MinValue);
        var max = new Fix(int.MaxValue);
        var large = new FixVec3(min, min, min);
        Assert.AreEqual(Fix.FromInt32(1), FixVec3.Dot(large, new FixVec3(min, new Fix(max.Raw - 1), default)));
        Assert.ThrowsExactly<OverflowException>(() => FixVec3.Dot(large, large));
        Assert.ThrowsExactly<OverflowException>(() => large.Length());
    }

    [TestMethod]
    public void Arithmetic_RepeatsForOneHundredThousandSeededPairs()
    {
        var first = new Random(48879);
        var second = new Random(48879);
        for (var i = 0; i < 100_000; i++)
        {
            var expected = Sample(first);
            var actual = Sample(second);
            Assert.AreEqual(expected, actual);
        }
    }

    private static (int A, int B, int Sum, int Difference, int Product, int Quotient, long Wide, int Root, ulong IntegerRoot) Sample(Random random)
    {
        var a = new Fix(random.Next(-64 * Fix.Scale, 64 * Fix.Scale));
        var b = new Fix(random.Next(Fix.Scale, 64 * Fix.Scale));
        var radicand = (ulong)random.NextInt64() * 2 + (uint)random.Next(0, 2);
        var root = Fix.IntegerSqrt(radicand);
        AssertFloor(radicand, root);
        return (a.Raw, b.Raw, (a + b).Raw, (a - b).Raw, (a * b).Raw, (a / b).Raw,
            Fix.MultiplyRaw(a, b), Fix.Sqrt(b).Raw, root);
    }

    private static void AssertFloor(ulong value, ulong root)
    {
        Assert.IsLessThanOrEqualTo((UInt128)value, (UInt128)root * root);
        var next = (UInt128)root + 1;
        Assert.IsGreaterThan((UInt128)value, next * next);
    }
}
