using System.Numerics;

namespace MiniRing.Weapons;

/// <summary>
/// 上から添える握り（<see cref="GripHand"/>、<see cref="Weapon.HeldFromAbove"/>）でない握る物（棒・杖・片手剣・こん棒・バット）の握り手の格子の置き方。
/// 体の版 131 の前の握り（拳を柄に沿わせ、手首の点 = 握る所）のまま: 握りの関節（玉継手・止めなし・手首のずらしなし。<c>Fighter.Arm.SocketOn</c>）と
/// 手のボクセルを合わせる。上から添える握りへ移すのは、その武器の型・構えの経路を手首の可動域で測り直してから（DEBT「握る拳の形と向き」）。
/// </summary>
internal static class AlongGripHand
{
    /// <summary>握り手の姿勢（正拳の拳）。</summary>
    public static HandPose Pose { get; } = HandSkeleton.PoseOf(HandShape.Seiken);

    /// <summary>手首の点から拳の先までの長さ（柄に沿う X）。</summary>
    public static float Length { get; } = MeasureLength();

    /// <summary>柄の占める所（手の座標）: 手首の点の高さを通る X に沿う半径 <paramref name="radius"/> の円柱。</summary>
    public static Func<Vector3, bool> Held(float radius)
        => p => ((p.Y - HandSkeleton.Wrist.Y) * (p.Y - HandSkeleton.Wrist.Y)) + (p.Z * p.Z) <= radius * radius;

    /// <summary>手首の点を物のローカル X <paramref name="wristX"/> の柄の軸に置く格子の中心。</summary>
    public static Vector3 CenterLocal(float wristX) => new(wristX - HandSkeleton.Wrist.X, -HandSkeleton.Wrist.Y, -HandSkeleton.Wrist.Z);

    /// <summary>握る所 <paramref name="grips"/> の手首の点（柄の範囲 <paramref name="span"/> に拳が収まり、2 つの拳が重ならない）。</summary>
    public static void Wrists((float Min, float Max) span, ReadOnlySpan<float> grips, Span<float> wrists)
    {
        var length = Length;
        for (var i = 0; i < grips.Length; i++)
        {
            wrists[i] = Fit(grips[i], span, length);
        }

        if (grips.Length == 2)
        {
            var (low, high) = grips[0] <= grips[1] ? (0, 1) : (1, 0);
            var overlap = wrists[low] + length - wrists[high];
            if (overlap > 0f)
            {
                // 下の拳を柄頭の側へ、残りを上の拳の鍔の側へ（どちらも握る所を包む範囲・柄の範囲の中で）。
                var down = MathF.Min(overlap, wrists[low] - MathF.Max(span.Min, grips[low] - length));
                wrists[low] -= MathF.Max(0f, down);
                overlap = wrists[low] + length - wrists[high];
                var up = MathF.Min(MathF.Max(0f, overlap), MathF.Min(span.Max - length, grips[high]) - wrists[high]);
                wrists[high] += MathF.Max(0f, up);
            }
        }
    }

    private static float Fit(float grip, (float Min, float Max) span, float length)
    {
        var wrist = MathF.Min(grip, span.Max - length);
        return MathF.Max(wrist, MathF.Max(span.Min, grip - length));
    }

    private static float MeasureLength()
    {
        _ = new BareHandState().Placed(Pose, out var grid);
        var front = float.MinValue;
        for (var i = 0; i < grid.CellCount; i++)
        {
            if (grid.MaterialAt(i) != 0)
            {
                var (x, y, z) = grid.Coordinates(i);
                front = MathF.Max(front, grid.CellCenter(x, y, z).X + (0.5f * HandSkeleton.Cell));
            }
        }

        return front - HandSkeleton.Wrist.X;
    }
}
