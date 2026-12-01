using System.Numerics;

namespace Aigis.Foundation.Fixed;

/// <summary>
/// 符号付き Q16.16。四則で端数を捨てる場合はゼロ方向、平方根は床。
/// 範囲外の結果は <see cref="OverflowException"/>。ゼロ除算は <see cref="DivideByZeroException"/>。
/// </summary>
/// <param name="Raw">1 が 1/65536 に当たる整数表現。</param>
public readonly record struct Fix(int Raw) : IComparable<Fix>
{
    public const int Scale = 1 << 16;

    public static Fix FromInt32(int value) => new(checked(value * Scale));

    /// <summary>浮動小数点からの入口。最も近い値へ丸め、ちょうど中間なら偶数を選ぶ。</summary>
    public static Fix FromSingle(float value)
    {
        if (!float.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "A finite value is required.");
        }

        // 2 のべき乗での拡大は、float を double に広げてから行えば有限の float 全域で正確。
        return new Fix(checked((int)Math.Round((double)value * Scale, MidpointRounding.ToEven)));
    }

    /// <summary>浮動小数点への出口。上端付近では float の精度により 32768 に丸まる。</summary>
    public float ToSingle() => Raw / (float)Scale;

    public int CompareTo(Fix other) => Raw.CompareTo(other.Raw);

    public static bool operator <(Fix left, Fix right) => left.Raw < right.Raw;
    public static bool operator >(Fix left, Fix right) => left.Raw > right.Raw;
    public static bool operator <=(Fix left, Fix right) => left.Raw <= right.Raw;
    public static bool operator >=(Fix left, Fix right) => left.Raw >= right.Raw;

    public static Fix operator +(Fix left, Fix right) => new(checked(left.Raw + right.Raw));
    public static Fix operator -(Fix left, Fix right) => new(checked(left.Raw - right.Raw));
    public static Fix operator -(Fix value) => new(checked(-value.Raw));
    public static Fix operator *(Fix left, Fix right) => new(checked((int)(MultiplyRaw(left, right) / Scale)));
    public static Fix operator /(Fix left, Fix right) => new(checked((int)((long)left.Raw * Scale / right.Raw)));

    /// <summary>丸める前の積。符号付き Q32.32 の生値を long で返す。</summary>
    public static long MultiplyRaw(Fix left, Fix right) => (long)left.Raw * right.Raw;

    public static Fix Sqrt(Fix value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value.Raw, nameof(value));
        return new Fix((int)IntegerSqrt((ulong)value.Raw * Scale));
    }

    /// <summary>整数平方根。ulong 全域で root² ≤ value &lt; (root + 1)² を満たす。</summary>
    public static ulong IntegerSqrt(ulong value)
    {
        if (value < 2)
        {
            return value;
        }

        // 平方根以上の 2 のべき乗から整数 Newton 法で下り、これ以上縮まない値で止める。
        var root = 1UL << ((BitOperations.Log2(value) + 2) / 2);
        var next = (root + (value / root)) >> 1;
        while (next < root)
        {
            root = next;
            next = (root + (value / root)) >> 1;
        }

        return root;
    }
}
