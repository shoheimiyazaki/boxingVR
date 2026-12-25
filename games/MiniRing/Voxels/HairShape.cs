namespace MiniRing.Voxels;

/// <summary>
/// 髪とひげの形。髪は「頭の土台の面（<see cref="HeadShape.Base"/>）から厚み <see cref="Thickness"/> の殻」で、生える範囲は生え際の線
/// <see cref="Hairline"/>（顔の前から頭の後ろまで、向きの角度に対する 1 本のなめらかな線）より上のすべて。頭のどの向きにも線があるので、
/// 後頭部や側頭部に抜けが出ない（部品の値がどうであっても）。長い髪・結んだ束・団子は、その殻に足す塊。
/// </summary>
public sealed class HairShape
{
    private readonly FaceDesign _d;
    private readonly HeadShape _head;
    private readonly float[] _angles;
    private readonly float[] _rows;
    private readonly float _top, _side, _back, _front, _quiff, _curl, _strip, _flat, _fade, _length, _tail, _bun;

    public HairShape(FaceDesign design, HeadShape head)
    {
        ArgumentNullException.ThrowIfNull(design);
        (_d, _head) = (design, head);
        (_top, _side, _back, _front) = (design.Hair("top"), design.Hair("side"), design.Hair("back"), design.Hair("front"));
        (_quiff, _curl, _strip, _flat) = (design.Hair("quiff"), design.Hair("curl"), design.Hair("strip"), design.Hair("flat"));
        (_fade, FadeRow, _length, _tail, _bun) = (design.Hair("fade"), design.Hair("fadeRow"), design.Hair("length"), design.Hair("tail"), design.Hair("bun"));
        Density = design.Hair("density");
        // 額の生え際は眉より上（前髪は下ろした分だけ眉・目へかぶってよい）。
        var brow = design.BrowY + 1.6f;
        var line = Math.Clamp(design.Hair("hairline") + design.HairlineShift, brow, 10f);
        var fringe = design.Hair("fringe");
        var (corner, temple) = (MathF.Min(10.3f, line + design.Hair("recess")), MathF.Max(2.6f, MathF.Min(4.4f, line - 1.5f)));
        var burn = MathF.Min(design.Hair("sideburn"), 3f);
        var nape = design.Hair("nape");
        // 角度 0 = 顔の前、90 = 真横、180 = 真後ろ [度]。
        _angles = [0f, 22f, 40f, 58f, 68f, 73f, 85f, 91f, 114f, 130f, 145f, 180f];
        _rows = [line - fringe, line - fringe + (0.15f * design.Hair("recess")), MathF.Max(line - fringe, corner - (1.6f * fringe)), temple + 0.8f, MathF.Max(burn, temple - 0.6f), burn, burn,
            2.3f, MathF.Max(1.9f, nape), MathF.Max(-2.2f, nape), MathF.Max(nape, MathF.Min(-2.2f, nape + 1f)), nape];
    }

    /// <summary>毛の量（0.5 未満は地肌の見える短い毛、<see cref="Bare"/> 未満は無し）。</summary>
    public float Density { get; }

    /// <summary>これより少ない毛の量は、毛が無い。</summary>
    public const float Bare = 0.1f;

    /// <summary>刈り上げが終わる高さ（これより下は短い毛）。</summary>
    public float FadeRow { get; }

    /// <summary>頭の軸のまわりの向き [度]（0 = 前、180 = 後ろ）。</summary>
    public static float Angle(float x, float z) => MathF.Atan2(MathF.Abs(x), z + 1.2f) * 180f / MathF.PI;

    /// <summary>向き <paramref name="angle"/> の生え際の高さ（これより上に髪が生える）。</summary>
    public float Hairline(float angle) => HeadShape.Pchip(_angles, _rows, angle);

    /// <summary>点 (x, y, z) に髪があるか（頭の中の点では、皮膚が髪に覆われる所か）。<paramref name="surface"/> は頭の土台の面からの距離（+ = 外）。</summary>
    public bool Covers(float x, float y, float z, float surface)
    {
        if (Density < Bare)
        {
            return false;
        }

        var angle = Angle(x, z);
        var line = Hairline(angle);
        if (y >= line && MathF.Abs(x) <= _strip && surface <= Thickness(x, y, z, angle, line))
        {
            return true;
        }

        return Extra(x, y, z, angle, surface);
    }

    /// <summary>頭の横の、髪を剃り残した所（モヒカンの横）か: 生え際の内側で、帯の外。</summary>
    public bool Shaved(float x, float y, float z) => Density >= Bare && MathF.Abs(x) > _strip && y >= Hairline(Angle(x, z));

    /// <summary>髪の厚み [cm]。上・横・後ろ・前の値を、高さと向きでなめらかに混ぜる。</summary>
    private float Thickness(float x, float y, float z, float angle, float line)
    {
        var up = HeadShape.Smooth(y, 5f, 9.6f);
        var front = 1f - HeadShape.Smooth(angle, 30f, 62f);
        var back = HeadShape.Smooth(angle, 105f, 150f);
        var around = (_side * (1f - front - back)) + (_front * front) + (_back * back);
        var t = around + ((_top - around) * up);
        t += _quiff * front * HeadShape.Smooth(y, line - 0.2f, line + 1.4f) * (1f - (0.5f * up));
        // 刈り上げ: 下ほど薄い。生え際の縁は必ず薄くして、髪がかつらの縁のように張り出さないようにする。
        t *= 1f - (_fade * (1f - HeadShape.Smooth(y, FadeRow - 2.5f, FadeRow + 1.5f)));
        t *= 0.35f + (0.65f * HeadShape.Smooth(y - line, -0.2f, 1.6f + (0.8f * t)));
        if (_curl > 0f)
        {
            t += _curl * 1.1f * MathF.Min(1f, t + 0.25f) * (Noise(x * 0.62f, y * 0.62f, z * 0.62f) - 0.42f);
        }

        if (_flat > 0f && y > 6.5f)
        {
            // 頭のいちばん広い断面をまっすぐ上へ伸ばした柱の中を埋める（上の面は箱の上の端で平らに切れる。柱の外へは張り出さない）。
            var column = MathF.Pow(MathF.Abs(x) / (_d.Cranium - 0.2f), 2.8f) + MathF.Pow(MathF.Abs(z + 1f) / 8.9f, 2.8f);
            t += _flat * 3f * HeadShape.Smooth(y, 6.5f, 8f) * (1f - HeadShape.Smooth(column, 0.85f, 1.05f));
        }

        return MathF.Max(0f, t); // 縮れのくぼみが頭皮より下へ入ると、そこだけ地肌が抜ける
    }

    /// <summary>後ろへ垂らした髪・結んだ束・団子。</summary>
    private bool Extra(float x, float y, float z, float angle, float surface)
    {
        if (_length < 2.9f && y < 4f && y > _length && z < 0.6f && angle > 84f)
        {
            // 髪の外の面: 頭のいちばん広い所の髪の幅から、下へ少しすぼまる柱。中は首まで埋める。
            var down = HeadShape.Smooth(y, 2f, _length);
            var (w, b) = (_d.Cranium + _side - (1.4f * down), -9.4f - _back + (1.6f * down));
            var (u, v) = (x / w, (z + 1.2f) / (b + 1.2f));
            if (MathF.Pow(MathF.Abs(u), 2.6f) + MathF.Pow(MathF.Abs(v), 2.6f) <= 1f && (surface > -0.8f || y < -2f) && !(angle < 104f && y > _d.EarY - _d.EarHeight && surface < _side))
            {
                return true;
            }
        }

        if (_tail > 0f && y < 2.4f && y > -11.2f)
        {
            // 結び目（後頭部の y = 1.6）から、背中側へ垂れる束。先は細る。細い束は短い（ほかの髪型に少し混ぜても、糸のような線が首に残らない）。
            var t = (1.6f - y) / (12.8f * MathF.Min(1f, _tail / 1.2f));
            if (t > 1f)
            {
                return false;
            }

            var radius = _tail * (0.75f + (0.5f * HeadShape.Smooth(t, 0f, 0.3f))) * (1f - (0.55f * HeadShape.Smooth(t, 0.45f, 1f)));
            var cz = -9.3f + (0.4f * t);
            var (dx, dz) = (x / radius, (z - cz) / (radius * 0.95f));
            if ((dx * dx) + (dz * dz) <= 1f)
            {
                return true;
            }
        }

        if (_bun > 0f)
        {
            var (dx, dy, dz) = (x, y - 7.4f, z + 7.6f);
            return (dx * dx) + (dy * dy) + (dz * dz) <= _bun * _bun;
        }

        return false;
    }

    /// <summary>髪の束の濃淡（0..1）。まっすぐな髪は上下に長い束、縮れた髪は丸い房。</summary>
    public float Strand(float x, float y, float z)
    {
        var along = 0.22f + (0.5f * _curl);
        return Noise((x * 0.8f) + 3.1f, (y * along) + 7.7f, (z * 0.8f) + 1.3f);
    }

    /// <summary>ひげの有無。<paramref name="surface"/> は顔の面からの距離（+ = 外）。口の唇の所は呼ぶ側が空ける。</summary>
    public bool Beard(float x, float y, float z, float surface)
    {
        if (_d.Beard("density") < Bare)
        {
            return false;
        }

        var ax = MathF.Abs(x);
        var angle = Angle(x, z);
        var thick = _d.Beard("thickness");
        var mouthLow = _d.MouthY - _d.LipLower;

        // 口ひげ: 鼻の下と上唇の間の帯。端は下がる・上がる（連続の値）。
        var half = _d.Beard("mustache");
        if (half > 0f && ax <= half && z > 0f)
        {
            var drop = _d.Beard("droop") * HeadShape.Smooth(ax, _d.MouthWidth * 0.75f, half);
            var top = _d.NoseBase - 0.1f - (0.9f * (ax / half) * (ax / half)) - MathF.Min(0f, drop);
            var bottom = _d.MouthY + (_d.LipUpper * (1f - HeadShape.Smooth(ax, 0f, _d.MouthWidth))) + 0.05f - drop - (0.25f * (ax / half));
            if (y <= top && y >= bottom && surface <= _d.Beard("mustacheThick"))
            {
                return true;
            }
        }

        // あごの線（向きの角度に対する高さ）: あご先からあごの角へ上がる。
        var jawline = _d.ChinRow + ((_d.JawRow - _d.ChinRow) * HeadShape.Smooth(angle, 15f, 88f));
        var under = -_d.Beard("drop");
        if (angle > 98f || y < _d.ChinRow - 0.2f + under)
        {
            return false;
        }

        var reach = surface <= thick * (0.45f + (0.55f * HeadShape.Smooth(jawline + 4.2f - y, 0f, 2.5f)));

        // あごひげ: 口の下の真ん中から広がる。
        var chin = _d.Beard("chin");
        if (chin > 0f && z > 0f)
        {
            var w = chin * (0.55f + (0.45f * HeadShape.Smooth(y, mouthLow - 0.3f, mouthLow - 1.6f)));
            if (ax <= w && y <= mouthLow - 0.35f)
            {
                return reach;
            }

            // 口の横のつながり（顔の前だけ。横へ回った面まで塗ると、斜めからあごの下へ伸びる帯に見える）。
            var around = _d.Beard("around");
            if (around >= 0.5f && angle < 36f && ax > _d.MouthWidth + 0.1f && ax <= MathF.Max(chin, _d.MouthWidth + 1.2f) && y <= _d.MouthY + 1f && y > mouthLow - 2f)
            {
                return reach;
            }
        }

        // 頬と、あごの線の帯: 上の端は、帯の高さと、もみあげから口もとへ下りる頬の線の間。
        var strap = _d.Beard("strap");
        if (strap <= 0f || (ax < _d.MouthWidth + 0.3f && y > mouthLow - 0.5f))
        {
            return false;
        }

        var cheekLine = _d.MouthY + 0.9f + ((_d.EarY - 0.6f - _d.MouthY - 0.9f) * HeadShape.Smooth(angle, 30f, 84f));
        var band = jawline + strap + (4.5f * HeadShape.Smooth(angle, 70f, 88f)); // 耳の前でもみあげへ上がる
        var upper = band + (MathF.Max(0f, cheekLine - band) * _d.Beard("cheek"));
        return y <= upper && reach;
    }

    /// <summary>なめらかな値のノイズ（0..1）。座標のハッシュだけから決まる（同じ入力は同じ髪）。</summary>
    internal static float Noise(float x, float y, float z)
    {
        var (ix, iy, iz) = ((int)MathF.Floor(x), (int)MathF.Floor(y), (int)MathF.Floor(z));
        var (fx, fy, fz) = (HeadShape.Smooth(x - ix, 0f, 1f), HeadShape.Smooth(y - iy, 0f, 1f), HeadShape.Smooth(z - iz, 0f, 1f));
        float Row(int dy, int dz) => Lerp(Hash(ix, iy + dy, iz + dz), Hash(ix + 1, iy + dy, iz + dz), fx);
        return Lerp(Lerp(Row(0, 0), Row(1, 0), fy), Lerp(Row(0, 1), Row(1, 1), fy), fz);
    }

    private static float Lerp(float a, float b, float t) => a + ((b - a) * t);

    internal static float Hash(int x, int y, int z)
    {
        var h = unchecked((uint)((x * 73856093) ^ (y * 19349663) ^ (z * 83492791)));
        h = unchecked(h * 2654435761u);
        h ^= h >> 15;
        h = unchecked(h * 2246822519u);
        return ((h >> 8) & 0xFFFF) / 65536f;
    }
}
