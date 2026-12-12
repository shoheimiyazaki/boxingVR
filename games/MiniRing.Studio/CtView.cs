using System.Numerics;
using Aigis.Render;

namespace MiniRing.Studio;

internal static class CtView
{
    public const float Width = 340f;
    public static float PanelWidth(Vector2 screen) => Math.Clamp(screen.X - FighterCard.Width - FighterCard.Margin * 2, 0f, Width);
    public static float Left(Vector2 screen) => MathF.Max(0, screen.X - FighterCard.Width - FighterCard.Margin * 2 - PanelWidth(screen));
    public static float Top => 60f;
    public static float Height(Vector2 screen) => MathF.Max(1f, MathF.Min(480f, screen.Y - 180f));
    public static bool Contains(Vector2 p, Vector2 screen) => p.X >= Left(screen) && p.X <= Left(screen) + PanelWidth(screen) && p.Y >= Top && p.Y <= Top + Height(screen);

    public static IReadOnlyList<UiShapeDraw> Shapes(CtSection section, CtAxis axis, int index, Vector2 screen)
    {
        var x = Left(screen); var h = Height(screen); var width = PanelWidth(screen);
        if (width < 30f) { return []; }
        var result = new List<UiShapeDraw> { new(new Vector2(x + width / 2, Top + h / 2), new Vector2(width, h), new Vector4(.025f, .035f, .06f, .96f)) };
        var (min, max) = section.ViewBounds(axis, index);
        var size = max - min;
        var scale = MathF.Max(0f, MathF.Min((width - 30f) / MathF.Max(size.X, .01f), (h - 30f) / MathF.Max(size.Y, .01f)));
        foreach (var cell in section.Slice(axis, index))
        {
            var m = cell.Material;
            if (m == 0 && !cell.Damaged) { continue; }
            var p = axis switch { CtAxis.Axial => new Vector2(cell.Position.X, cell.Position.Z), CtAxis.Coronal => new Vector2(cell.Position.X, cell.Position.Y), _ => new Vector2(cell.Position.Z, cell.Position.Y) };
            var center = new Vector2(x + width / 2 + (p.X - (min.X + max.X) / 2) * scale, Top + h / 2 - (p.Y - (min.Y + max.Y) / 2) * scale);
            var extent = MathF.Max(1.5f, MathF.Max(cell.Size.X, MathF.Max(cell.Size.Y, cell.Size.Z)) * scale);
            var color = cell.Damaged ? new Vector4(1f, .15f, .8f, 1f) : cell.Grid.Palette[m].Color with { W = 1f };
            result.Add(new UiShapeDraw(center, new Vector2(extent), color));
        }
        return result;
    }
    public static IReadOnlyList<ScreenTextDraw> Text(CtSection section, CtAxis axis, int index, Vector2 screen)
    {
        var x = Left(screen); var y = Top + Height(screen) + 5;
        if (PanelWidth(screen) < 30f) { return []; }
        var white = Vector4.One;
        var name = axis switch { CtAxis.Axial => "横断", CtAxis.Coronal => "前額", _ => "矢状" };
        var lines = new List<ScreenTextDraw> { new($"CT {name} {index + 1}/{CtSection.SliceCount}  Tab: 方向  [ ]: 位置", new Vector2(x, 32), 15, white),
            new("右ドラッグ: 位置   桃: 損傷・欠損", new Vector2(x, y), 14, white) };
        var materials = section.Slice(axis, index).Where(c => c.Material != 0).GroupBy(c => c.Name).OrderBy(g => g.Key).ToArray();
        foreach (var group in materials.Take(12))
        {
            y += 16;
            var cell = group.First();
            lines.Add(new ScreenTextDraw($"■ {group.Key} {group.Count()}", new Vector2(x, y), 13, cell.Grid.Palette[cell.Material].Color with { W = 1f }));
        }
        return lines;
    }
}
