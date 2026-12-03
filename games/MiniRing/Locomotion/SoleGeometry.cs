using System.Numerics;

namespace MiniRing.Locomotion;

/// <summary>足裏の 1 点: どちらの足か（0 = 前足 <see cref="Footwork.Lead"/>、1 = 後ろ足）・どの剛体の底の角か・ワールドの位置。</summary>
public readonly record struct SolePoint(int Foot, int Body, Vector3 Position);

/// <summary>
/// 足裏の点と、支えの多角形（凸包）・押せる範囲（凸包を余裕だけ縮めたもの）の幾何（docs/plans/LOCOMOTION_LAYER_PLAN.md §3.1）。物理を変えない純粋な関数。
/// 足裏の点は、かかとの体とつま先の体それぞれの底の 4 隅（足ごと 8 点）。体の寸法から出す 1 つの関数で、寸法 k 倍なら点の位置も k 倍。
/// ボクシングの構えは母指球に乗ってかかとを浮かせる（<see cref="FootworkTuning.HeelRaiseDegrees"/>）ので、平らな足の四隅を前提にしない:
/// 着いている点は名目でなく、毎歩、各点の高さと、その体が床から受けた接触から決める（<see cref="LocomotionState"/>）。
/// </summary>
public static class SoleGeometry
{
    /// <summary>箱の底の 4 隅（体のローカル: 底の面 y = −半分の高さ、±x、±z）のワールドの位置を <paramref name="into"/>（長さ 4）へ。</summary>
    public static void BottomCorners(Vector3 position, Quaternion orientation, Vector3 half, Span<Vector3> into)
    {
        if (into.Length < 4)
        {
            throw new ArgumentException("底の 4 隅を入れる長さ 4 の領域が要る。", nameof(into));
        }

        var k = 0;
        for (var sx = -1; sx <= 1; sx += 2)
        {
            for (var sz = -1; sz <= 1; sz += 2)
            {
                into[k++] = position + Vector3.Transform(new Vector3(sx * half.X, -half.Y, sz * half.Z), orientation);
            }
        }
    }

    /// <summary>
    /// 1 本の足（かかとの体 <paramref name="heelBody"/> とつま先の体 <paramref name="toeBody"/>）の足裏の点（8 点）。
    /// <paramref name="heelHalf"/> はかかとの箱の半分の大きさ、つま先の箱は <see cref="FootGeometry.ToeHalf"/>。
    /// </summary>
    public static SolePoint[] FootPoints(int foot, int heelBody, Vector3 heelPosition, Quaternion heelOrientation, Vector3 heelHalf,
        int toeBody, Vector3 toePosition, Quaternion toeOrientation, bool pointedToe = false)
    {
        var points = new SolePoint[8];
        Span<Vector3> corners = stackalloc Vector3[4];
        BottomCorners(heelPosition, heelOrientation, heelHalf, corners);
        for (var i = 0; i < 4; i++)
        {
            points[i] = new SolePoint(foot, heelBody, corners[i]);
        }

        BottomCorners(toePosition, toeOrientation, FootGeometry.ToeHalf(heelHalf, pointedToe), corners);
        for (var i = 0; i < 4; i++)
        {
            points[4 + i] = new SolePoint(foot, toeBody, corners[i]);
        }

        return points;
    }

    /// <summary>
    /// 点の集まりの凸包（水平 2 成分。反時計回り、始点は最も小さい x（同じなら y））。モノトーンチェーン。同じ入力なら同じ出力（決定的）。
    /// 1 点なら 1 点、全部が一直線なら両端の 2 点を返す。
    /// </summary>
    public static Vector2[] ConvexHull(ReadOnlySpan<Vector2> points)
    {
        var sorted = points.ToArray();
        Array.Sort(sorted, static (a, b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y));
        // 重なった点を除く。
        var unique = new List<Vector2>(sorted.Length);
        foreach (var p in sorted)
        {
            if (unique.Count == 0 || Vector2.DistanceSquared(unique[^1], p) > 1e-12f)
            {
                unique.Add(p);
            }
        }

        if (unique.Count <= 2)
        {
            return [.. unique];
        }

        var hull = new List<Vector2>(unique.Count * 2);
        for (var pass = 0; pass < 2; pass++)
        {
            var start = hull.Count;
            for (var i = 0; i < unique.Count; i++)
            {
                var p = pass == 0 ? unique[i] : unique[unique.Count - 1 - i];
                while (hull.Count >= start + 2 && Cross(hull[^2], hull[^1], p) <= 1e-12f)
                {
                    hull.RemoveAt(hull.Count - 1);
                }

                hull.Add(p);
            }

            hull.RemoveAt(hull.Count - 1);
        }

        // 全部が一直線のとき、上の組み立ては両端の 2 点に潰れる。
        return [.. hull];
    }

    private static float Cross(Vector2 o, Vector2 a, Vector2 b) => ((a.X - o.X) * (b.Y - o.Y)) - ((a.Y - o.Y) * (b.X - o.X));

    /// <summary>多角形（凸包、反時計回り）の面積。1 点・線分は 0。</summary>
    public static float Area(ReadOnlySpan<Vector2> polygon)
    {
        var sum = 0f;
        for (var i = 0; i < polygon.Length; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Length];
            sum += (a.X * b.Y) - (b.X * a.Y);
        }

        return 0.5f * sum;
    }

    /// <summary>凸多角形（点・線分を含む）の頂点の平均（重心の代わり。決定的）。</summary>
    public static Vector2 Centroid(ReadOnlySpan<Vector2> polygon)
    {
        var sum = Vector2.Zero;
        foreach (var p in polygon)
        {
            sum += p;
        }

        return polygon.Length == 0 ? Vector2.Zero : sum / polygon.Length;
    }

    /// <summary>
    /// 凸多角形（反時計回り）を、全部の辺から内側へ <paramref name="margin"/> [m] 縮めた多角形（押せる範囲: 圧力中心を置いてよい範囲）。
    /// 縮めきれない（余裕が内接円より大きい）ときは重心の 1 点。線分（一直線の支え）は両端を余裕だけ縮める（短ければ真ん中の 1 点）。点はそのまま。
    /// </summary>
    public static Vector2[] Inset(ReadOnlySpan<Vector2> hull, float margin)
    {
        if (margin < 0f || !float.IsFinite(margin))
        {
            throw new ArgumentOutOfRangeException(nameof(margin), margin, "余裕は 0 以上の有限の値。");
        }

        if (hull.Length <= 1 || margin == 0f)
        {
            return hull.ToArray();
        }

        if (hull.Length == 2)
        {
            var d = hull[1] - hull[0];
            var length = d.Length();
            if (length <= 2f * margin)
            {
                return [0.5f * (hull[0] + hull[1])];
            }

            var u = d / length;
            return [hull[0] + (u * margin), hull[1] - (u * margin)];
        }

        // 多角形を、各辺の内側へ margin ずらした半平面で順に切る（Sutherland–Hodgman）。凸なので結果も凸。
        var result = hull.ToArray().ToList();
        for (var i = 0; i < hull.Length && result.Count > 0; i++)
        {
            var a = hull[i];
            var b = hull[(i + 1) % hull.Length];
            var edge = b - a;
            var length = edge.Length();
            if (length < 1e-9f)
            {
                continue;
            }

            // 反時計回りなので、内側は辺の左。左向きの法線 n（内側）。半平面 dot(p − a, n) ≥ margin。
            var n = new Vector2(-edge.Y, edge.X) / length;
            result = Clip(result, a, n, margin);
        }

        return result.Count == 0 ? [Centroid(hull)] : [.. result];
    }

    private static List<Vector2> Clip(List<Vector2> polygon, Vector2 a, Vector2 n, float margin)
    {
        var output = new List<Vector2>(polygon.Count + 2);
        for (var i = 0; i < polygon.Count; i++)
        {
            var p = polygon[i];
            var q = polygon[(i + 1) % polygon.Count];
            var dp = Vector2.Dot(p - a, n) - margin;
            var dq = Vector2.Dot(q - a, n) - margin;
            if (dp >= 0f)
            {
                output.Add(p);
            }

            if ((dp >= 0f) != (dq >= 0f))
            {
                var t = dp / (dp - dq);
                output.Add(p + ((q - p) * t));
            }
        }

        // 縮めきった多角形は面積が無い（1 点・線分に潰れる）: 重ならない点を除いた結果を返す。
        return output;
    }

    /// <summary>
    /// 点 <paramref name="p"/> を向き <paramref name="direction"/> の直線に沿ってだけ動かして凸多角形（反時計回り、<see cref="ConvexHull"/> の形）の中へ入れた点
    /// （動かす量が最も小さい点）。直線が多角形を通らなければ <see cref="NearestInside"/>。圧力中心の 2 つの成分に優先を付けるとき（左右を保ち、前後だけを諦める）に使う。
    /// </summary>
    public static Vector2 ClampAlong(Vector2 p, Vector2 direction, ReadOnlySpan<Vector2> polygon)
    {
        if (polygon.Length < 3 || Area(polygon) <= 1e-12f || direction.LengthSquared() < 1e-18f)
        {
            return NearestInside(p, polygon);
        }

        var low = float.NegativeInfinity;
        var high = float.PositiveInfinity;
        for (var i = 0; i < polygon.Length; i++)
        {
            var a = polygon[i];
            var edge = polygon[(i + 1) % polygon.Length] - a;
            var offset = (edge.X * (p.Y - a.Y)) - (edge.Y * (p.X - a.X));
            var rate = (edge.X * direction.Y) - (edge.Y * direction.X);
            if (MathF.Abs(rate) < 1e-12f)
            {
                if (offset < -1e-9f)
                {
                    return NearestInside(p, polygon);
                }

                continue;
            }

            var t = -offset / rate;
            if (rate > 0f)
            {
                low = MathF.Max(low, t);
            }
            else
            {
                high = MathF.Min(high, t);
            }
        }

        return low <= high ? p + (direction * Math.Clamp(0f, low, high)) : NearestInside(p, polygon);
    }

    /// <summary>
    /// 点 <paramref name="p"/> に最も近い、凸多角形（点・線分を含む）の中の点。内側ならそのまま（圧力中心を押せる範囲へ射影する。§3.4 の 2）。
    /// </summary>
    public static Vector2 NearestInside(Vector2 p, ReadOnlySpan<Vector2> polygon)
    {
        if (polygon.Length == 0)
        {
            return p;
        }

        if (polygon.Length == 1)
        {
            return polygon[0];
        }

        if (polygon.Length >= 3 && Area(polygon) > 1e-12f)
        {
            var inside = true;
            for (var i = 0; i < polygon.Length && inside; i++)
            {
                var a = polygon[i];
                var b = polygon[(i + 1) % polygon.Length];
                inside = Cross(a, b, p) >= -1e-9f;
            }

            if (inside)
            {
                return p;
            }
        }

        var best = polygon[0];
        var bestDistance = float.MaxValue;
        var edges = polygon.Length == 2 ? 1 : polygon.Length;
        for (var i = 0; i < edges; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Length];
            var edge = b - a;
            var t = edge.LengthSquared() < 1e-18f ? 0f : Math.Clamp(Vector2.Dot(p - a, edge) / edge.LengthSquared(), 0f, 1f);
            var q = a + (edge * t);
            var d = Vector2.DistanceSquared(p, q);
            if (d < bestDistance)
            {
                (bestDistance, best) = (d, q);
            }
        }

        return best;
    }
}
