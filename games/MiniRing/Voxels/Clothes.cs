using System.Globalization;
using System.Numerics;
using Aigis.Foundation.Voxels;

namespace MiniRing.Voxels;

/// <summary>
/// 会場の人の服の色と小物（見た目だけ）。布の材質は選手のトランクスと同じ（<see cref="Outfit"/>: シャツ・ズボン・靴）で、強さ・重さは変わらない。ここで決めるのは、
/// 材質ごとの染め色（<see cref="Dye"/>: 切り口・破片も同じ色）と、セルごとの模様（<see cref="Paint(BodyPartKind, VoxelGrid, bool)"/>: 上着の合わせ・ネクタイ・前掛け・縞・サングラス・傷あと）だけ。
/// 色は <c>"#rrggbb"</c>。
/// </summary>
/// <param name="Shirt">シャツ（胴と袖）。</param>
/// <param name="Trousers">ズボン。</param>
/// <param name="Shoes">靴。</param>
/// <param name="Jacket">前の開いた上着（合わせからシャツが見える。袖は手首まで）。</param>
/// <param name="Vest">袖の無い上着（チョッキ）。</param>
/// <param name="Stripes">上着（無ければシャツ）とズボンの縦縞。</param>
/// <param name="Tie">ネクタイ。</param>
/// <param name="Bow">蝶ネクタイ。</param>
/// <param name="Chain">首に掛けた太い鎖。</param>
/// <param name="Apron">前掛け（みぞおちから膝の上まで）。</param>
/// <param name="Belt">ベルト。</param>
/// <param name="Shades">サングラス。</param>
/// <param name="Scar">頬の古い傷あと。</param>
/// <param name="LongSleeves">シャツの袖が手首まであるか（上着を着ていればいつも長い）。</param>
public sealed record Clothes(string Shirt = "#f2f2ee", string Trousers = "#1b1b22", string Shoes = "#0e0d0d", string? Jacket = null, string? Vest = null, string? Stripes = null,
    string? Tie = null, string? Bow = null, string? Chain = null, string? Apron = null, string? Belt = null, string? Shades = null, string? Scar = null, bool LongSleeves = false)
{
    /// <summary>色の書き方の検査（読んだ会場のファイルを試合へ渡す前に呼ぶ）。</summary>
    public Clothes Validate()
    {
        if (Shirt is null || Trousers is null || Shoes is null)
        {
            throw new ArgumentException("服の Shirt・Trousers・Shoes は null にできません。");
        }

        foreach (var color in new[] { Shirt, Trousers, Shoes, Jacket, Vest, Stripes, Tie, Bow, Chain, Apron, Belt, Shades, Scar })
        {
            if (color is not null)
            {
                _ = Rgb(color);
            }
        }

        return this;
    }

    /// <summary>この服を着せる身なり（布の材質: 白いシャツ・黒いズボンの材質を染めて使う）。</summary>
    internal Outfit Outfit => LongSleeves || Jacket is not null ? Outfit.WaiterLongSleeved : Outfit.Waiter;

    internal static Vector3 Rgb(string hex)
    {
        if (hex.Length != 7 || hex[0] != '#' || !int.TryParse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var v))
        {
            throw new ArgumentException($"服の色 {hex} は \"#rrggbb\" にしてください。");
        }

        return new Vector3((v >> 16) & 255, (v >> 8) & 255, v & 255) / 255f;
    }

    internal Vector3 TopColor => Rgb(Jacket ?? Vest ?? Shirt);

    /// <summary>色の表の布と革を染める（強さ・密度は元のまま）。</summary>
    internal VoxelPalette Dye(VoxelPalette palette)
    {
        var materials = new List<VoxelMaterial>();
        for (var m = 0; m < palette.Count; m++)
        {
            var material = palette[(byte)m];
            Vector3? color = m switch
            {
                BoxerAnatomy.WhiteShirt => TopColor,
                BoxerAnatomy.DarkTrousers => Rgb(Trousers),
                BoxerAnatomy.Boot => Rgb(Shoes),
                _ => null,
            };
            materials.Add(color is { } c ? material with { Color = new Vector4(c, 1f), SurfaceColor = new Vector4(c, 1f) } : material);
        }

        return new VoxelPalette(materials);
    }

    /// <summary>部位の格子の、布のセルごとの色（模様のあるセルだけ）。<paramref name="distalHigh"/> は腕の手の側が X の正の側か。</summary>
    internal FaceCellColors? Paint(BodyPartKind kind, VoxelGrid grid, bool distalHigh)
    {
        ArgumentNullException.ThrowIfNull(grid);
        var (nx, ny, nz) = grid.Dimensions;
        var colors = new Vector4[nx * ny * nz];
        var materials = new byte[colors.Length];
        var any = false;
        for (var z = 0; z < nz; z++)
        {
            for (var y = 0; y < ny; y++)
            {
                for (var x = 0; x < nx; x++)
                {
                    var i = grid.Index(x, y, z);
                    var material = grid.At(x, y, z);
                    materials[i] = material;
                    if (!BoxerAnatomy.IsClothing(material))
                    {
                        continue;
                    }

                    var n = grid.CellCenter(x, y, z) / grid.HalfExtents;
                    if (Pattern(kind, n, x, distalHigh) is { } color)
                    {
                        colors[i] = new Vector4(color, 1f);
                        any = true;
                    }
                }
            }
        }

        return any ? new FaceCellColors(colors, materials) : null;
    }

    /// <summary>服の模様の場所の決め（部位の箱で測った −1〜1 の座標。Z が前・Y が上）。上に重なる物から順に見る。</summary>
    internal Vector3? Pattern(BodyPartKind kind, Vector3 n, int column, bool distalHigh)
    {
        var front = n.Z > 0.1f;
        var side = MathF.Abs(n.X);
        var stripe = Stripes is { } lines && column % 3 == 0 ? Rgb(lines) : (Vector3?)null;
        switch (kind)
        {
            case BodyPartKind.Chest:
                // 上着の合わせ: 首もとで広く、みぞおちで閉じる V 字。
                var open = Math.Clamp(0.1f + (0.22f * (n.Y + 0.6f)), 0f, 0.42f);
                if (front && Bow is { } bow && side < 0.26f && n.Y > 0.72f)
                {
                    return Rgb(bow);
                }

                if (front && Tie is { } tie && side < 0.12f)
                {
                    return Rgb(tie);
                }

                if (front && Chain is { } chain && n.Y > 0.05f && MathF.Abs(side - (0.42f * (n.Y - 0.05f) / 0.95f)) < 0.09f)
                {
                    return Rgb(chain);
                }

                if (Apron is { } bib && front && n.Y < 0.35f && side < 0.62f)
                {
                    return Rgb(bib);
                }

                if ((Jacket ?? Vest) is null)
                {
                    return stripe;
                }

                return (front && side < open) || (n.Y > 0.88f && side < 0.5f) ? Rgb(Shirt) : stripe;

            case BodyPartKind.Abdomen:
                if (Apron is { } apron && front && side < 0.75f)
                {
                    return Rgb(apron);
                }

                return stripe;

            case BodyPartKind.UpperArm:
                return Vest is not null && Jacket is null ? Rgb(Shirt) : Stripes is not null && Jacket is null ? stripe : null;

            case BodyPartKind.Forearm:
                // 袖口: 上着の袖からシャツが少し出る。
                var distal = distalHigh ? n.X : -n.X;
                return Vest is not null || distal > 0.72f ? Rgb(Shirt) : null;

            case BodyPartKind.Pelvis:
                if (Apron is { } lower && front && side < 0.9f)
                {
                    return Rgb(lower);
                }

                return n.Y > 0.45f && Belt is { } belt ? Rgb(belt) : Jacket is { } hem && n.Y > -0.35f ? Rgb(hem) : stripe;

            case BodyPartKind.Thigh:
                return Apron is { } skirt && front && n.Y > -0.6f ? Rgb(skirt) : stripe;

            case BodyPartKind.Shin:
                return stripe;

            default:
                return null;
        }
    }

    /// <summary>顔の層のセルの色に、サングラスと傷あとを重ねる（目の高さは白目のセルから測る）。</summary>
    internal FaceCellColors Paint(VoxelGrid face, FaceCellColors colors)
    {
        ArgumentNullException.ThrowIfNull(face);
        if (Shades is null && Scar is null)
        {
            return colors;
        }

        var (nx, ny, nz) = face.Dimensions;
        var (low, high) = (new Vector3(float.MaxValue), new Vector3(float.MinValue));
        for (var z = 0; z < nz; z++)
        {
            for (var y = 0; y < ny; y++)
            {
                for (var x = 0; x < nx; x++)
                {
                    if (face.At(x, y, z) is BoxerAnatomy.Eye or BoxerAnatomy.Pupil)
                    {
                        var c = new Vector3(x, y, z);
                        (low, high) = (Vector3.Min(low, c), Vector3.Max(high, c));
                    }
                }
            }
        }

        if (low.X > high.X)
        {
            return colors; // 目の無い顔
        }

        var painted = (Vector4[])colors.Color.Clone();
        var middle = 0.5f * (nx - 1);
        var eyeY = 0.5f * (low.Y + high.Y);
        for (var z = 0; z < nz; z++)
        {
            for (var y = 0; y < ny; y++)
            {
                for (var x = 0; x < nx; x++)
                {
                    var material = face.At(x, y, z);
                    if (material is 0 or BoxerAnatomy.Hair)
                    {
                        continue;
                    }

                    var i = face.Index(x, y, z);
                    var fromMiddle = MathF.Abs(x - middle);
                    if (Shades is { } shades)
                    {
                        // 前: 左右のレンズと鼻の上のつなぎ。横: 目の高さのつる。
                        var lens = z >= low.Z - 3f && y >= low.Y - 2f && y <= high.Y + 1f && x >= low.X - 2f && x <= high.X + 2f && (fromMiddle > 1.6f || y >= high.Y);
                        var temple = MathF.Abs(y - high.Y) < 0.8f && z > 0.35f * nz && (x < low.X || x > high.X);
                        if (lens || temple)
                        {
                            painted[i] = new Vector4(Rgb(shades), 1f);
                            continue;
                        }
                    }

                    // 傷あと: 本人の左の頬を、目の外から口の脇へ斜めに。
                    if (Scar is { } scar && x > middle && z > 0.45f * nz && y < eyeY + 4f && y > eyeY - 11f && MathF.Abs(fromMiddle - (0.72f * (high.X - middle)) - (0.35f * (y - eyeY + 3f))) < 0.9f)
                    {
                        painted[i] = new Vector4(Rgb(scar), 1f);
                    }
                }
            }
        }

        return new FaceCellColors(painted, colors.Material);
    }
}
