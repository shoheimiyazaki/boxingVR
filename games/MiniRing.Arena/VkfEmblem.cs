using System.Numerics;
using Aigis.Render;

namespace MiniRing.Arena;

/// <summary>
/// VKF（剣道）の紋章: 藍の地に朱の日輪、その前で交わる 2 本の木刀、白いボクセルの太い「VKF」、下の朱の帯「KENDO」。
/// すべて画面の四角形で描く（<see cref="WvcEmblem"/> と同じ描き方・同じ枠）。
/// </summary>
internal static class VkfEmblem
{
    private static readonly WvcEmblem.Palette White = new(new Vector3(1f, 1f, 0.98f), new Vector3(0.78f, 0.8f, 0.86f), new Vector3(0.2f, 0.22f, 0.34f));
    private static readonly WvcEmblem.Palette Red = new(new Vector3(0.96f, 0.36f, 0.22f), new Vector3(0.72f, 0.13f, 0.08f), new Vector3(0.3f, 0.04f, 0.03f));
    private static readonly WvcEmblem.Palette Oak = new(new Vector3(0.86f, 0.62f, 0.36f), new Vector3(0.62f, 0.38f, 0.18f), new Vector3(0.28f, 0.16f, 0.07f));

    private static readonly WvcEmblem.Palette DarkOak = new(new Vector3(0.52f, 0.32f, 0.17f), new Vector3(0.36f, 0.2f, 0.1f), new Vector3(0.16f, 0.09f, 0.04f));

    private static readonly Dictionary<char, string[]> BoldGlyphs = new()
    {
        ['V'] = ["##...##", "##...##", "##...##", ".##.##.", ".##.##.", "..###..", "...#..."],
        ['K'] = ["##..###", "##.###.", "#####..", "####...", "#####..", "##.###.", "##..###"],
        ['F'] = ["#######", "#######", "##.....", "######.", "######.", "##.....", "##....."],
    };

    private static readonly Dictionary<char, string[]> SmallGlyphs = new()
    {
        ['K'] = ["#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#"],
        ['E'] = ["#####", "#....", "#....", "####.", "#....", "#....", "#####"],
        ['N'] = ["#...#", "##..#", "#.#.#", "#.#.#", "#..##", "#...#", "#...#"],
        ['D'] = ["####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####."],
        ['O'] = [".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###."],
    };

    /// <summary>紋章を描く（引数は <see cref="IvfEmblem.Draw"/> と同じ）。</summary>
    public static void Draw(List<ScreenTextDraw> text, List<UiShapeDraw> shapes, Vector2 center, float u, float alpha = 1f, float shine = float.NaN)
    {
        shapes.Add(new UiShapeDraw(center, new Vector2(WvcEmblem.Width, WvcEmblem.Height) * u, new Vector4(0.03f, 0.04f, 0.14f, 0.96f * alpha), UiShapeDraw.Uniform(0.6f * u),
            FillColorEnd: new Vector4(0.05f, 0.08f, 0.24f, 0.96f * alpha), GradientAxis: Vector2.UnitY));
        // 日輪: 真ん中の朱の円（角の丸い四角）。
        var sun = center - new Vector2(0f, 1.4f * u);
        shapes.Add(new UiShapeDraw(sun, new Vector2(14.5f) * u, new Vector4(Red.Top, alpha), UiShapeDraw.Uniform(7.25f * u), FillColorEnd: new Vector4(Red.Bottom, alpha), GradientAxis: Vector2.UnitY));

        // 交わる木刀: 斜めに並べたボクセル。先へ反らせ、柄だけ濃い色にする（木刀は鍔も革も無い、1 本の木）。
        const int Length = 27;
        var cell = 0.62f * u;
        foreach (var side in new[] { -1f, 1f })
        {
            var blade = new List<Vector2>();
            var handle = new List<Vector2>();
            for (var i = 0; i < Length; i++)
            {
                var bend = (float)(i - (Length / 2)) / (Length / 2);
                (i < 7 ? handle : blade).Add(sun + (new Vector2(side * ((i - (Length / 2)) * 1.15f), ((Length / 2 - i) * 0.5f) - (1.4f * bend * bend)) * cell));
            }

            WvcEmblem.Voxels(shapes, blade, cell, Oak, alpha, float.NaN);
            WvcEmblem.Voxels(shapes, handle, cell, DarkOak, alpha, float.NaN);
        }

        Letters(shapes, "VKF", BoldGlyphs, 8, sun, 1.15f * u, White, alpha, shine);

        var band = center + new Vector2(0f, 7.4f * u);
        var size = new Vector2(20f, 2.8f) * u;
        shapes.Add(new UiShapeDraw(band + new Vector2(0.2f * u), size, new Vector4(Red.Side, alpha)));
        shapes.Add(new UiShapeDraw(band, size, new Vector4(Red.Top, alpha), FillColorEnd: new Vector4(Red.Bottom, alpha), GradientAxis: Vector2.UnitY));
        if (0.26f * u >= 1.4f)
        {
            Letters(shapes, "KENDO", SmallGlyphs, 7, band, 0.26f * u, White, alpha, float.NaN);
        }
        else
        {
            text.Add(new ScreenTextDraw("KENDO", band - new Vector2(0f, 1.1f * u), 1.9f * u, new Vector4(White.Top, alpha), TextAnchor.Center));
        }
    }

    /// <summary>字形を横に並べ、<paramref name="center"/> を中心に描く（<paramref name="pitch"/> は 1 文字の送り）。</summary>
    private static void Letters(List<UiShapeDraw> shapes, string word, Dictionary<char, string[]> glyphs, int pitch, Vector2 center, float cell, WvcEmblem.Palette palette, float alpha, float shine)
    {
        var width = ((word.Length - 1) * pitch) + glyphs[word[0]][0].Length;
        var cells = new List<Vector2>();
        for (var i = 0; i < word.Length; i++)
        {
            WvcEmblem.Mask(cells, glyphs[word[i]], center + (new Vector2((i * pitch) - (width * 0.5f), -3.5f) * cell), cell, mirror: false);
        }

        WvcEmblem.Voxels(shapes, cells, cell, palette, alpha, shine);
    }
}
