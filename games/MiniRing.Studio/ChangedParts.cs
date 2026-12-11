using System.Numerics;
using Aigis.Render;
using MiniRing.Characters;

namespace MiniRing.Studio;

/// <summary>体のどこが変わったか（前の体と今の体を比べる。描画だけの手がかり: 試合の計算には入らない）。</summary>
[Flags]
public enum ChangedPart
{
    None = 0,
    /// <summary>身長・筋肉の太さ（全身の寸法）。</summary>
    Whole = 1,
    Arms = 2,
    Legs = 4,
    /// <summary>はめる物・武器。</summary>
    Hands = 8,
}

public static class ChangedParts
{
    /// <summary>前の体と今の体で違う部位。寸法・はめる物・武器だけを見る（教育・顔の違いは光らせない）。</summary>
    public static ChangedPart Compare(FighterCharacter? before, FighterCharacter after)
    {
        ArgumentNullException.ThrowIfNull(after);
        if (before is null) { return ChangedPart.None; }
        var parts = ChangedPart.None;
        if (before.Build.Height != after.Build.Height || before.Build.Muscle != after.Build.Muscle) { parts |= ChangedPart.Whole; }
        if (before.Build.Arms != after.Build.Arms) { parts |= ChangedPart.Arms; }
        if (before.Build.Legs != after.Build.Legs || before.Build.FourLegged != after.Build.FourLegged || before.Build.ExtraLegPairs != after.Build.ExtraLegPairs) { parts |= ChangedPart.Legs; }
        if (before.Wear != after.Wear || before.Weapon != after.Weapon) { parts |= ChangedPart.Hands; }
        return parts;
    }

    /// <summary>光らせる枠の線（物理の空間の骨組み: <paramref name="origin"/> は腰、<paramref name="head"/> は頭、<paramref name="floorY"/> は床の高さ）。<paramref name="alpha"/> は 1 → 0 で消える。</summary>
    public static IReadOnlyList<DebugLine> Outline(ChangedPart parts, Vector3 origin, Vector3 head, float floorY, float alpha, Func<Vector3, Vector3> display)
    {
        var lines = new List<DebugLine>();
        if (parts == ChangedPart.None || alpha <= 0f) { return lines; }
        var color = new Vector4(1f, 0.85f, 0.2f, Math.Clamp(alpha, 0f, 1f));
        var height = MathF.Max(0.5f, head.Y - floorY);
        void Box(Vector3 center, Vector3 half)
        {
            var c = new Vector3[8];
            for (var i = 0; i < 8; i++)
            {
                c[i] = display(center + new Vector3(((i & 1) == 0 ? -1 : 1) * half.X, ((i & 2) == 0 ? -1 : 1) * half.Y, ((i & 4) == 0 ? -1 : 1) * half.Z));
            }
            foreach (var (a, b) in new[] { (0, 1), (2, 3), (4, 5), (6, 7), (0, 2), (1, 3), (4, 6), (5, 7), (0, 4), (1, 5), (2, 6), (3, 7) })
            {
                lines.Add(new DebugLine(c[a], c[b], color));
            }
        }

        var mid = new Vector3(origin.X, floorY + (height * 0.5f), origin.Z);
        if (parts.HasFlag(ChangedPart.Whole)) { Box(mid, new Vector3(0.45f, height * 0.5f + 0.05f, 0.45f)); }
        if (parts.HasFlag(ChangedPart.Arms)) { Box(new Vector3(origin.X, floorY + (height * 0.72f), origin.Z), new Vector3(0.6f, 0.2f, 0.3f)); }
        if (parts.HasFlag(ChangedPart.Legs)) { Box(new Vector3(origin.X, floorY + (height * 0.25f), origin.Z), new Vector3(0.3f, height * 0.25f, 0.3f)); }
        if (parts.HasFlag(ChangedPart.Hands)) { Box(new Vector3(origin.X, floorY + (height * 0.65f), origin.Z), new Vector3(0.75f, 0.25f, 0.45f)); }
        return lines;
    }
}
