namespace MiniRing.Voxels;

/// <summary>
/// 頭と首の形（距離の場のおおよそ、[cm]、負 = 中）。水平に切った断面を縦に積んだもの: 高さごとに半分の幅・前の端・後ろの端をなめらかな曲線で決め、
/// 断面は超楕円でつなぐ。高さ方向の曲線も断面も滑らかなので、頭・あご・首のどこにも段差や張り出しが出ない。
/// あごの角より下は後ろの端が前へ寄り（下顎の下の面）、その後ろに首の柱をなめらかな和でつなぐ。
/// <para>顔の起伏（眉の骨・眼窩・頬骨・口もと・あご先）は、前の面を前後へずらす量 <see cref="Relief"/> として足す。鼻・耳は <see cref="FaceComposer"/> が足す。</para>
/// </summary>
public sealed class HeadShape(FaceDesign d)
{
    /// <summary>頭のてっぺん（皮膚）の高さ。</summary>
    public const float Crown = 10.95f;

    /// <summary>頭のてっぺんへ丸く閉じ始める高さ。</summary>
    private const float DomeRow = 3f;

    /// <summary>断面のいちばん広い所の前後の位置。</summary>
    private const float Middle = -1.2f;

    /// <summary>首の柱: 中心の前後・半分の幅・半分の奥行き・下の端（体の首と重なる段）。</summary>
    private const float NeckZ = -2.1f;

    private const float NeckWidth = 5.7f;

    private const float NeckDepth = 5.8f;

    public const float NeckBottom = -10.45f;

    private readonly float[] _widthRows = [d.ChinRow, d.ChinRow + 1.3f, d.JawRow, -1.6f, DomeRow];
    private readonly float[] _widths = [d.ChinWidth * 0.62f, d.ChinWidth + ((d.JawWidth - d.ChinWidth) * 0.34f), d.JawWidth, d.Cheek, d.Cranium];
    private readonly float[] _frontRows = [d.ChinRow, d.ChinRow + 1.2f, -7.7f, -6f, -3.6f, 0.3f, 2.4f, 5.2f];
    private readonly float[] _fronts = [6.7f + d.ChinForward + (0.6f * d.LowerFace), 7.9f + d.ChinForward + (0.7f * d.LowerFace), 7.75f + (0.5f * d.ChinForward) + d.LowerFace, 8.25f + d.LowerFace, 8.1f + (0.4f * d.LowerFace), 7.95f, 8.2f, 7.9f];
    private readonly float[] _backRows = [d.ChinRow, d.JawRow - 0.4f, d.JawRow + 1.2f, -3.2f, 0f, DomeRow];
    private readonly float[] _backs = [3.6f, -2.4f, -5.8f, -8.2f, -9.7f, -10.1f];

    /// <summary>高さ <paramref name="y"/> の顔の半分の幅。</summary>
    public float Width(float y) => Pchip(_widthRows, _widths, y) * MathF.Pow(1f - MathF.Pow(Rise(y), 2.4f), 1f / 2.4f);

    /// <summary>高さ <paramref name="y"/> の前の端（真ん中、起伏と頭頂の丸みの前）。</summary>
    private float Front(float y) => Pchip(_frontRows, _fronts, y);

    private float Back(float y) => Pchip(_backRows, _backs, y);

    /// <summary>頭のてっぺんへ丸く閉じる割合（0 = まだ縦の壁、1 = てっぺん。その上も続く）。</summary>
    private static float RiseOf(float y) => MathF.Max(0f, (y - DomeRow) / (Crown - DomeRow));

    private static float Rise(float y) => MathF.Min(1f, RiseOf(y));

    /// <summary>頭（髪を除く）と首の距離のおおよそ。</summary>
    public float Distance(float x, float y, float z) => SmoothMin(Skull(x, y, z, relief: true), Neck(x, y, z), 1.2f);

    /// <summary>髪の土台の面: 顔の起伏の無い頭と首（つなぎ目の丸みを含む。頭だけで測ると、襟足で短い髪の殻が首の皮膚の下に隠れて地肌が抜けた）。</summary>
    public float Base(float x, float y, float z) => SmoothMin(Skull(x, y, z, relief: false), Neck(x, y, z), 1.2f);

    /// <summary>首の柱の距離のおおよそ（頭の中では上へ続く）。</summary>
    public static float Neck(float x, float y, float z)
    {
        var (u, v) = (x / NeckWidth, (z - NeckZ) / NeckDepth);
        return MathF.Max(MathF.Max((MathF.Sqrt((u * u) + (v * v)) - 1f) * NeckWidth, NeckBottom - y), y + 2f);
    }

    /// <summary>頭（首を除く）の距離のおおよそ。<paramref name="relief"/> が偽なら顔の起伏の無い、髪の土台の面。</summary>
    public float Skull(float x, float y, float z, bool relief)
    {
        x = MathF.Abs(x);
        var (w, front, back) = (MathF.Max(0.2f, Pchip(_widthRows, _widths, y)), Front(y), Back(y));
        // 断面の中心: 頭では <see cref="Middle"/>、あごの下では後ろの端のすぐ前（U 字の下顎）。
        var middle = MathF.Min(MathF.Max(Middle, back + 0.8f), front - 0.8f);
        var along = z - middle;
        if (relief && along > 0f)
        {
            z -= Relief(x, y) * Smooth(along / MathF.Max(0.5f, front - middle), 0.25f, 0.8f);
            along = z - middle;
        }

        var u = x / w;
        var (v, p) = along > 0f ? (along / (front - middle), FrontPower(y)) : (-along / (middle - back), 2.3f);
        // 頭の上は、断面と高さをまとめて 1 つの丸い殻にする（てっぺんまで距離がなめらか: 髪の厚みがどこでも同じに測れる）。
        const float dome = 2.4f;
        var r = MathF.Pow(MathF.Pow(MathF.Pow(u, p) + MathF.Pow(v, p), dome / p) + MathF.Pow(RiseOf(y), dome), 1f / dome);
        var side = (r - 1f) * MathF.Min(w, along > 0f ? front - middle : middle - back + 2f);
        // 上下の端までの距離（丸い頭のてっぺんと、あご先の下の面）。
        return MathF.Max(side, d.ChinRow - y);
    }

    /// <summary>前の断面の指数: 目の高さは平ら（目が横へ回り込まない）、あご先へ向かって丸い。</summary>
    private static float FrontPower(float y) => 2.15f + (0.75f * Smooth(y, -8f, -2f)) - (0.35f * Smooth(y, 3f, 8f));

    /// <summary>顔の前の面の起伏 [cm]（+ = 前）。<paramref name="x"/> は真ん中からの幅（0 以上）。</summary>
    public float Relief(float x, float y)
    {
        var ridge = d.BrowRidge * Bump(y, d.BrowY - 0.5f, 0.75f) * (1f - Smooth(x, 3.4f, 5.6f)) * (0.75f + (0.25f * Smooth(x, 0.3f, 1.6f)));
        var socket = -d.Socket * Bump(x, d.EyeX, 1.5f) * Bump(y, d.EyeY + 0.2f, 0.95f);
        var cheek = 0.45f * d.CheekBone * Bump(x, 4.6f, 1.5f) * Bump(y, -1.9f, 1.1f);
        var hollow = -(d.Hollow * 0.9f) * Bump(x, 4.4f, 1.3f) * Bump(y, -5.2f, 1.5f);
        var full = d.Fullness * 0.8f * Bump(x, 3.8f, 1.8f) * Bump(y, -4.6f, 1.8f);
        var chin = 0.35f * Bump(x, 0f, 1.6f) * Bump(y, d.ChinRow + 1.3f, 0.8f);
        return ridge + socket + cheek + hollow + full + chin;
    }

    internal static float Bump(float v, float center, float sigma) => MathF.Exp(-((v - center) * (v - center)) / (2f * sigma * sigma));

    internal static float Smooth(float v, float a, float b)
    {
        var t = Math.Clamp((v - a) / (b - a), 0f, 1f);
        return t * t * (3f - (2f * t));
    }

    /// <summary>なめらかな最小（多項式の smin）: 2 つの距離の場を、角の代わりに丸みでつなぐ。</summary>
    internal static float SmoothMin(float a, float b, float k)
    {
        var h = MathF.Max(k - MathF.Abs(a - b), 0f) / k;
        return MathF.Min(a, b) - (h * h * k * 0.25f);
    }

    /// <summary>単調な 3 次のエルミート補間（Fritsch–Carlson）: 制御点の間で行き過ぎない（曲線にこぶが出ない）。範囲の外は端の値。</summary>
    internal static float Pchip(float[] xs, float[] ys, float x)
    {
        var n = xs.Length;
        if (x <= xs[0])
        {
            return ys[0];
        }

        if (x >= xs[n - 1])
        {
            return ys[n - 1];
        }

        var k = 0;
        while (x > xs[k + 1])
        {
            k++;
        }

        float Slope(int i) => (ys[i + 1] - ys[i]) / (xs[i + 1] - xs[i]);
        float Tangent(int i)
        {
            if (i == 0)
            {
                return Slope(0);
            }

            if (i == n - 1)
            {
                return 0f; // 上の端（頭の丸みの始まり）は縦の接線でつなぐ
            }

            var (a, b) = (Slope(i - 1), Slope(i));
            if (a * b <= 0f)
            {
                return 0f;
            }

            var (wa, wb) = ((2f * (xs[i + 1] - xs[i])) + (xs[i] - xs[i - 1]), (xs[i + 1] - xs[i]) + (2f * (xs[i] - xs[i - 1])));
            return (wa + wb) / ((wa / a) + (wb / b));
        }

        var h = xs[k + 1] - xs[k];
        var s = (x - xs[k]) / h;
        var (h00, h10, h01, h11) = ((2f * s * s * s) - (3f * s * s) + 1f, (s * s * s) - (2f * s * s) + s, (-2f * s * s * s) + (3f * s * s), (s * s * s) - (s * s));
        return (h00 * ys[k]) + (h10 * h * Tangent(k)) + (h01 * ys[k + 1]) + (h11 * h * Tangent(k + 1));
    }
}
