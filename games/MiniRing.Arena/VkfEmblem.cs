using System.Numerics;
using Aigis.Render;

namespace MiniRing.Arena;

/// <summary>
/// 全日本撲刀連盟（内部の id は vkf）の紋章: 藍の札の左に、白い輪の中の朱の日輪と交わる 2 本の木刀（家紋風の円形）、右に白いボクセルの「撲刀」、その下の朱の帯に連盟の名。
/// すべて画面の四角形で描く（<see cref="WvcEmblem"/> と同じ描き方・同じ枠）。実在の団体の紋章は写していない（docs/BOKUTO.md §7）。
/// </summary>
internal static class VkfEmblem
{
    private static readonly WvcEmblem.Palette White = new(new Vector3(1f, 1f, 0.98f), new Vector3(0.78f, 0.8f, 0.86f), new Vector3(0.2f, 0.22f, 0.34f));
    private static readonly WvcEmblem.Palette Red = new(new Vector3(0.96f, 0.36f, 0.22f), new Vector3(0.72f, 0.13f, 0.08f), new Vector3(0.3f, 0.04f, 0.03f));
    private static readonly WvcEmblem.Palette Oak = new(new Vector3(0.86f, 0.62f, 0.36f), new Vector3(0.62f, 0.38f, 0.18f), new Vector3(0.28f, 0.16f, 0.07f));
    private static readonly WvcEmblem.Palette DarkOak = new(new Vector3(0.52f, 0.32f, 0.17f), new Vector3(0.36f, 0.2f, 0.1f), new Vector3(0.16f, 0.09f, 0.04f));
    private static readonly Vector3 Ink = new(0.04f, 0.06f, 0.18f);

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

        // 家紋風の円: 白い輪・藍の間・朱の日輪（どれも角の丸い四角）。
        var crest = center - new Vector2(12.6f * u, 0f);
        Disc(shapes, crest, 16.6f * u, White.Top, White.Bottom, alpha);
        Disc(shapes, crest, 15f * u, Ink, Ink, alpha);
        Disc(shapes, crest, 11.4f * u, Red.Top, Red.Bottom, alpha);

        // 交わる木刀: 斜めに並べたボクセル。先へ反らせ、柄だけ濃い色にする（木刀は鍔も革も無い、1 本の木）。
        const int Length = 21;
        var cell = 0.62f * u;
        foreach (var side in new[] { -1f, 1f })
        {
            var blade = new List<Vector2>();
            var handle = new List<Vector2>();
            for (var i = 0; i < Length; i++)
            {
                var bend = (float)(i - (Length / 2)) / (Length / 2);
                (i < 6 ? handle : blade).Add(crest + (new Vector2(side * ((i - (Length / 2)) * 0.85f), ((Length / 2 - i) * 0.72f) - (1.2f * bend * bend) + 0.6f) * cell));
            }

            WvcEmblem.Voxels(shapes, blade, cell, Oak, alpha, float.NaN);
            WvcEmblem.Voxels(shapes, handle, cell, DarkOak, alpha, float.NaN);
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
}
