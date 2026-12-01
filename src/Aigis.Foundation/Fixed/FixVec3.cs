namespace Aigis.Foundation.Fixed;

/// <summary>成分を Q16.16 で持つ 3 次元ベクトル。</summary>
public readonly record struct FixVec3(Fix X, Fix Y, Fix Z)
{
    public static FixVec3 operator +(FixVec3 left, FixVec3 right)
        => new(left.X + right.X, left.Y + right.Y, left.Z + right.Z);

    public static FixVec3 operator -(FixVec3 left, FixVec3 right)
        => new(left.X - right.X, left.Y - right.Y, left.Z - right.Z);

    public static FixVec3 operator *(FixVec3 value, Fix scale)
        => new(value.X * scale, value.Y * scale, value.Z * scale);

    public static FixVec3 operator /(FixVec3 value, Fix scale)
        => new(value.X / scale, value.Y / scale, value.Z / scale);

    /// <summary>積を Q32.32 のまま足し、最後に一度だけゼロ方向へ丸める。</summary>
    public static Fix Dot(FixVec3 left, FixVec3 right)
    {
        // 最初の 2 項の和が long を越えた場合、残る 1 項を引いても結果は Q16.16 の範囲外。
        var sum = checked(Fix.MultiplyRaw(left.X, right.X)
            + Fix.MultiplyRaw(left.Y, right.Y)
            + Fix.MultiplyRaw(left.Z, right.Z));
        return new Fix(checked((int)(sum / Fix.Scale)));
    }

    /// <summary>Q32.32 の平方和に平方根を取り、Q16.16 の長さを返す。</summary>
    public Fix Length()
    {
        // 各項は最大 2^62 なので、3 項の和は ulong に収まる。
        var squared = (ulong)Fix.MultiplyRaw(X, X) + (ulong)Fix.MultiplyRaw(Y, Y) + (ulong)Fix.MultiplyRaw(Z, Z);
        return new Fix(checked((int)Fix.IntegerSqrt(squared)));
    }
}
