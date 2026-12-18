namespace MiniRing.Studio;

/// <summary>キーボード操作を必要としない断面の見本。</summary>
internal static class StudioDemo
{
    public static (CtAxis Axis, int Index) CtAt(double seconds)
    {
        var step = (int)(Math.Max(0, seconds) / 3d);
        int[] indices = [60, 30, 90, 45, 75];
        return ((CtAxis)(step % 3), indices[step % indices.Length]);
    }
}
