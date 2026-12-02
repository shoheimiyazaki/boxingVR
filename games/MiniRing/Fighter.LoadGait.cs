using System.Numerics;

namespace MiniRing;

public sealed partial class Fighter
{
    /// <summary>診断: 直前の歩で、体を運ぶ水平の力（<see cref="FighterTuning.LoadGaitZmpLimit"/> で限る前）に対する、限った後の割合（0〜1）。限っていなければ 1。</summary>
    internal float DiagPushKept { get; private set; } = 1f;

    /// <summary>
    /// 点 <paramref name="p"/> に最も近い、点 <paramref name="points"/> の凸包（1 点・線分・多角形）の中の点。内側ならそのまま。
    /// </summary>
    internal static Vector2 NearestInHull(Vector2 p, ReadOnlySpan<Vector2> points)
    {
        if (points.Length == 0)
        {
            return p;
        }

        // 小さい点の集まり（最大 4 点）なので、凸包の辺は「他の全ての点が同じ側にある点の組」で拾う。
        var best = points[0];
        var bestDistance = Vector2.DistanceSquared(p, best);
        var hasArea = false;
        var outside = false;
        for (var i = 0; i < points.Length; i++)
        {
            for (var j = i + 1; j < points.Length; j++)
            {
                var edge = points[j] - points[i];
                if (edge.LengthSquared() < 1e-12f)
                {
                    continue;
                }

                var positive = false;
                var negative = false;
                for (var k = 0; k < points.Length; k++)
                {
                    var side = (edge.X * (points[k].Y - points[i].Y)) - (edge.Y * (points[k].X - points[i].X));
                    positive |= side > 1e-9f;
                    negative |= side < -1e-9f;
                }

                if (positive && negative)
                {
                    continue; // 凸包の辺ではない
                }

                hasArea |= positive || negative;
                var t = Math.Clamp(Vector2.Dot(p - points[i], edge) / edge.LengthSquared(), 0f, 1f);
                var q = points[i] + (edge * t);
                var d = Vector2.DistanceSquared(p, q);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = q;
                }

                var sideP = (edge.X * (p.Y - points[i].Y)) - (edge.Y * (p.X - points[i].X));
                outside |= (positive && sideP < -1e-9f) || (negative && sideP > 1e-9f);
            }
        }

        // 一直線（面積がない）なら線分への最近点、面積があれば内側はそのまま。
        return hasArea && !outside ? p : best;
    }

    /// <summary>診断: 直前に測った足ごとの荷重の割合（両足の垂直抗力に対する割合）。測っていない・どちらの足も床に着いていなければ null。</summary>
    internal (float Lead, float Rear)? FootLoadShares { get; private set; }

    /// <summary>
    /// 足の荷重を測る（<see cref="FighterTuning.LoadGait"/>）: 直前の物理の歩で、足（かかと・つま先）が床から受けた垂直抗力を、前足・後ろ足ごとに足し合わせ、
    /// 両足の合計に対する割合にする。推定でなく、ソルバーが接触の拘束で出した力積を読む（<c>PhysicsWorld.ContactForcesOn</c>。読むだけで試合は変わらない）。
    /// どちらの足も床に着いていなければ null（荷重の門は使わない）。
    /// </summary>
    private (float Lead, float Rear)? MeasureFootLoads()
    {
        if (_legParts.Length != 2)
        {
            FootLoadShares = null;
            return null;
        }

        var bodies = new List<int>(4);
        foreach (var leg in _legParts)
        {
            bodies.Add(leg.Heel);
            bodies.Add(leg.Toe);
        }

        var normal = new float[2];
        foreach (var contact in _world.ContactForcesOn(bodies))
        {
            if (!contact.StaticB || contact.Normal.Y < 0.5f)
            {
                continue;
            }

            for (var i = 0; i < 2; i++)
            {
                if (contact.A == _legParts[i].Heel || contact.A == _legParts[i].Toe)
                {
                    normal[i] += MathF.Max(0f, Vector3.Dot(contact.Impulse, contact.Normal));
                }
            }
        }

        var total = normal[0] + normal[1];
        if (total <= 1e-6f)
        {
            FootLoadShares = null;
            return null;
        }

        var shares = (normal[Footwork.Lead] / total, normal[Footwork.Rear] / total);
        FootLoadShares = shares;
        return shares;
    }
}
