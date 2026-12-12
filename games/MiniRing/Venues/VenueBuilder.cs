using System.Numerics;
using Aigis.Physics;
using Aigis.Render;

namespace MiniRing.Venues;

/// <summary>
/// 会場の部品を物理のワールドに置き、見た目を作る（<see cref="BoxingGame"/> がリングの後に呼ぶ）。
/// 部品の位置はリングの面の中心（<c>surface</c>）から測る。
/// </summary>
public static class VenueBuilder
{
    /// <summary>
    /// 当たりを持つ部品を静的な箱として <paramref name="world"/> に足し（並びの順）、全部の部品の見た目（物理の空間、部品と同じ順）を返す。
    /// 部品の無い会場は何もしない（会場を指定しない試合と同じ）。
    /// </summary>
    public static IReadOnlyList<PrimitiveInstance> AddPieces(PhysicsWorld world, Venue venue, Vector3 surface)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(venue);
        var visuals = new List<PrimitiveInstance>(venue.Pieces.Count);
        foreach (var piece in venue.Pieces)
        {
            var center = surface + piece.CenterVector;
            var orientation = piece.Orientation;
            if (piece.Solid)
            {
                world.AddStaticBox(center, orientation, piece.HalfVector);
            }

            visuals.Add(new PrimitiveInstance(PrimitiveKind.Cube,
                Matrix4x4.CreateScale(piece.HalfVector * 2f) * Matrix4x4.CreateFromQuaternion(orientation) * Matrix4x4.CreateTranslation(center),
                Vector3.Zero, piece.ColorVector));
        }

        return visuals;
    }

    /// <summary>
    /// 生む高さを決めるときに見る、足の点のまわりの水平の半径 [m]: 構えの足の幅（両足 ≈ 0.3 m の間）＋ 足の長さ（≈ 0.25 m）の半分 ＋ 胴の半分の幅（≈ 0.2 m）を
    /// 覆う 0.35 m。足の点だけで見ると、片足・胴の下にだけ部品がある所で部品に埋まって生まれ、当たりの押し出しで跳ね飛ばされる（2026-12-12 のレビュー）。
    /// </summary>
    public const float SpawnFootprintRadius = 0.35f;

    /// <summary>
    /// 選手を生む高さ: 点 <paramref name="feet"/>（水平の位置）から <see cref="SpawnFootprintRadius"/> 以内に水平の断面が掛かる当たりの部品のうち、上面がいちばん高いものの上面。
    /// 部品が無ければ床（リングの面）の高さ <paramref name="surface"/>.Y。生成の位置を決めるだけ（CLAUDE.md §1.1: 位置を書くのは生成だけ）。
    /// 回した箱は、上面の 4 つの角の高さは同じなので、箱の向きの座標で、円と長方形が重なるかで決める。
    /// </summary>
    public static float SpawnHeight(Venue venue, Vector3 surface, Vector3 feet)
    {
        ArgumentNullException.ThrowIfNull(venue);
        var height = surface.Y;
        foreach (var piece in venue.Pieces.Where(p => p.Solid))
        {
            var center = surface + piece.CenterVector;
            var local = Vector3.Transform(new Vector3(feet.X - center.X, 0f, feet.Z - center.Z), Quaternion.Conjugate(piece.Orientation));
            var half = piece.HalfVector;
            var nearest = new Vector2(Math.Clamp(local.X, -half.X, half.X), Math.Clamp(local.Z, -half.Z, half.Z));
            if (Vector2.Distance(nearest, new Vector2(local.X, local.Z)) <= SpawnFootprintRadius)
            {
                height = MathF.Max(height, center.Y + half.Y);
            }
        }

        return height;
    }
}
