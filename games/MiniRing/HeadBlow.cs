using System.Numerics;

namespace MiniRing;

/// <summary>
/// 頭が受けた撃力（<see cref="Fighter.TwistHead"/>）: 頭の重心まわりの角の力積 <see cref="Twist"/> [N·m·s]・力積 <see cref="Impulse"/> [N·s]（どちらもワールド）、
/// 主に当たった点 <see cref="Point"/>、当たる速さ <see cref="Speed"/> [m/s]（首の筋が接触の間に固めきれるかの上限に使う。0 なら上限なし）。
/// 同じ頭への撃力は足せる（回しと力積は足し、点と速さは力積の大きい方と速い方）。
/// </summary>
internal readonly record struct HeadBlow(Vector3 Twist, Vector3 Impulse, Vector3 Point, float Speed)
{
    /// <summary>重心 <paramref name="headCenter"/> の頭の点 <paramref name="point"/> に力積 <paramref name="impulse"/> が掛かった撃力。</summary>
    public static HeadBlow At(Vector3 headCenter, Vector3 point, Vector3 impulse, float speed)
        => new(Vector3.Cross(point - headCenter, impulse), impulse, point, speed);

    /// <summary>撃力が無い（頭に当たっていない）。</summary>
    public bool IsZero => Twist == Vector3.Zero && Impulse == Vector3.Zero;

    public static HeadBlow operator +(HeadBlow a, HeadBlow b)
    {
        if (a.IsZero)
        {
            return b;
        }

        if (b.IsZero)
        {
            return a;
        }

        var main = a.Impulse.LengthSquared() >= b.Impulse.LengthSquared() ? a : b;
        return new HeadBlow(a.Twist + b.Twist, a.Impulse + b.Impulse, main.Point, MathF.Max(a.Speed, b.Speed));
    }
}
