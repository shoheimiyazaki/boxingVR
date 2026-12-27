using System.Numerics;
using Aigis.Render;

namespace MiniRing.Arena;

/// <summary>
/// 全日本撲刀連盟（内部の id は vkf）の紋章: 藍の札の左に、輪の中で交わる朱と藍の 2 本の木刀と、打つ者・受ける者の 2 つの形（円形の章）、右に白いボクセルの「撲刀」、その下の朱の帯に連盟の名。
/// すべて画面の四角形で描く（<see cref="WvcEmblem"/> と同じ描き方・同じ枠）。実在の団体の紋章は写していない（docs/BOKUTO.md §7）。
/// </summary>
internal static class VkfEmblem
{
    private static readonly WvcEmblem.Palette White = new(new Vector3(1f, 1f, 0.98f), new Vector3(0.78f, 0.8f, 0.86f), new Vector3(0.2f, 0.22f, 0.34f));
    private static readonly WvcEmblem.Palette Red = new(new Vector3(0.96f, 0.36f, 0.22f), new Vector3(0.72f, 0.13f, 0.08f), new Vector3(0.3f, 0.04f, 0.03f));
    private static readonly Vector3 Vermilion = new(0.816f, 0.11f, 0.016f);
    private static readonly Vector3 Navy = new(0f, 0.08f, 0.28f);

    /// <summary>章の格子（<c>Emblems/vkf.txt</c>。Codex が描いた <c>docs/concept/bokuto/logo-source.png</c> から <c>tools/emblem_grid.py</c> が写す）を、同じ色の四角にまとめた物。白は下地の円が見える。</summary>
    private static readonly Lazy<(int Cells, IReadOnlyList<(int X, int Y, int Wide, int Tall, Vector3 Color)> Boxes)> Crest = new(LoadCrest);

    // 字形は同梱のフォント DotGothic16（SIL OFL 1.1）の 16 ドットの格子。
    private static readonly string[] Boku =
    [
        "...##.....#.#...", "...##..#..#.#..#", "...##...#.#.#.#.", "...##..#########", ".######..#...#..", "...##.....#.#...", "...##..#########",
        "...####....#....", "..####..#######.", ".####......#....", "...##..#########", "...##......#....", "...##.....#.#...", "..###..###...###",
    ];

    private static readonly string[] To =
    [
        "................", "..#############.", "........#.....#.", "........#.....#.", "........#.....#.", "........#.....#.", ".......#......#.",
        ".......#......#.", ".......#......#.", "......#.......#.", "......#.......#.", ".....#.......#..", "...##.....#.##..", ".##........##...",
    ];

    /// <summary>紋章を描く（引数は <see cref="IvfEmblem.Draw"/> と同じ）。</summary>
    public static void Draw(List<ScreenTextDraw> text, List<UiShapeDraw> shapes, Vector2 center, float u, float alpha = 1f, float shine = float.NaN)
    {
        shapes.Add(new UiShapeDraw(center, new Vector2(WvcEmblem.Width, WvcEmblem.Height) * u, new Vector4(0.03f, 0.04f, 0.14f, 0.96f * alpha), UiShapeDraw.Uniform(0.6f * u),
            FillColorEnd: new Vector4(0.05f, 0.08f, 0.24f, 0.96f * alpha), GradientAxis: Vector2.UnitY));

        // 連盟の章: 白い縁を足した円の中に、絵から写した格子（藍の札の上でも輪が沈まない）。
        var crest = center - new Vector2(12.6f * u, 0f);
        Disc(shapes, crest, 17.4f * u, White.Top, White.Top, alpha);
        var cell = 16.4f * u / Crest.Value.Cells;
        foreach (var (x, y, wide, tall, color) in Crest.Value.Boxes)
        {
            // 隣との継ぎ目に下の色が透けないよう、少しだけ重ねる。
            shapes.Add(new UiShapeDraw(crest + (new Vector2(x + (0.5f * wide), y + (0.5f * tall)) * cell) - new Vector2(8.2f * u), (new Vector2(wide, tall) * cell) + new Vector2(0.9f), new Vector4(color, alpha)));
        }

        // 「撲刀」。
        var glyph = 0.74f * u;
        var word = center + new Vector2(8.6f * u, -2.4f * u);
        var cells = new List<Vector2>();
        WvcEmblem.Mask(cells, Boku, word + (new Vector2(-16.5f, -Boku.Length * 0.5f) * glyph), glyph, mirror: false);
        WvcEmblem.Mask(cells, To, word + (new Vector2(0.5f, -To.Length * 0.5f) * glyph), glyph, mirror: false);
        WvcEmblem.Voxels(shapes, cells, glyph, White, alpha, shine);

        // 連盟の名の帯。
        var band = center + new Vector2(8.6f * u, 6.3f * u);
        shapes.Add(new UiShapeDraw(band, new Vector2(24.6f, 3f) * u, new Vector4(Red.Top, alpha), FillColorEnd: new Vector4(Red.Bottom, alpha), GradientAxis: Vector2.UnitY));
        text.Add(new ScreenTextDraw(TvLocale.T("全日本撲刀連盟", "ALL JAPAN BOKUTO FED."), band - new Vector2(0f, 1.3f * u), 2.1f * u, new Vector4(White.Top, alpha), TextAnchor.Center));
    }

    private static void Disc(List<UiShapeDraw> shapes, Vector2 center, float size, Vector3 top, Vector3 bottom, float alpha)
        => shapes.Add(new UiShapeDraw(center, new Vector2(size), new Vector4(top, alpha), UiShapeDraw.Uniform(size * 0.5f), FillColorEnd: new Vector4(bottom, alpha), GradientAxis: Vector2.UnitY));

    private static (int, IReadOnlyList<(int, int, int, int, Vector3)>) LoadCrest()
    {
        using var stream = typeof(VkfEmblem).Assembly.GetManifestResourceStream("MiniRing.Arena.Emblems.vkf.txt")
            ?? throw new InvalidOperationException("紋章の格子 Emblems/vkf.txt が埋め込まれていません。");
        using var reader = new StreamReader(stream);
        var rows = reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(r => r.ToCharArray()).ToArray();
        var boxes = new List<(int, int, int, int, Vector3)>();
        for (var y = 0; y < rows.Length; y++)
        {
            for (var x = 0; x < rows[y].Length; x++)
            {
                var ink = rows[y][x];
                if (ink is not ('R' or 'N'))
                {
                    continue;
                }

                var (wide, tall) = (1, 1);
                while (x + wide < rows[y].Length && rows[y][x + wide] == ink)
                {
                    wide++;
                }

                while (y + tall < rows.Length && rows[y + tall].AsSpan(x, wide).IndexOfAnyExcept(ink) < 0)
                {
                    tall++;
                }

                for (var row = y; row < y + tall; row++)
                {
                    rows[row].AsSpan(x, wide).Fill('.');
                }

                boxes.Add((x, y, wide, tall, ink == 'R' ? Vermilion : Navy));
            }
        }

        return (rows.Length, boxes);
    }
}
