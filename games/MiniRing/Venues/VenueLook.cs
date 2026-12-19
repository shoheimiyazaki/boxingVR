using System.Collections.Concurrent;
using System.Numerics;
using Aigis.Render;

namespace MiniRing.Venues;

/// <summary>
/// 会場の見た目（描画だけ。試合に響かない）: 部品の箱へ材質の面（<see cref="VenuePiece.SurfaceLook"/>）を貼り、当たりの無い景色のモデル（<see cref="Venue.Scenery"/>）を置く。
/// 遠い物ほど空の色へ寄せる（空気の遠近: エンジンに霧が無いので色で。遠景のビルが手前の足場と同じ濃さだと、高さと広さが読めない）。
/// 会場は試合の間に変わらないので、会場とリングの面の位置ごとに 1 度だけ作る。物理の空間で返す（呼ぶ側が部品と同じく表示の空間へ移す）。
/// </summary>
public static class VenueLook
{
    /// <summary>空気の遠近の距離の尺度 [m]: この距離で色の 63% が空の色になるのではなく、<see cref="HazeMax"/> の 63% まで寄る。遠景のビル（100〜300 m）が淡く、足場（〜20 m）はほぼそのまま。</summary>
    public const float HazeDistance = 260f;

    /// <summary>空気の遠近で空の色へ寄せる割合の上限（遠すぎても形が消えないように）。</summary>
    public const float HazeMax = 0.75f;

    private static readonly ConcurrentDictionary<(Venue, Vector3), PrimitiveInstance[]> Cache = new();

    /// <summary>
    /// 部品の見た目 <paramref name="pieces"/>（<see cref="VenueBuilder.AddPieces"/> の返り値、部品と同じ順）に面を貼り、景色を足した並び。
    /// <paramref name="surface"/> はリングの面の中心（物理の空間）、<paramref name="sky"/> は空気の遠近で寄せる空の色。
    /// </summary>
    public static IReadOnlyList<PrimitiveInstance> Dress(Venue venue, IReadOnlyList<PrimitiveInstance> pieces, Vector3 surface, Vector4 sky)
    {
        ArgumentNullException.ThrowIfNull(venue);
        ArgumentNullException.ThrowIfNull(pieces);
        if (pieces.Count != venue.Pieces.Count)
        {
            throw new ArgumentException($"会場 {venue.Id} の部品の見た目が {pieces.Count} 個で、部品の {venue.Pieces.Count} 個と合いません。", nameof(pieces));
        }

        return Cache.GetOrAdd((venue, surface), _ => Build(venue, pieces, surface, sky, RoomAssets.Instance));
    }

    private static PrimitiveInstance[] Build(Venue venue, IReadOnlyList<PrimitiveInstance> pieces, Vector3 surface, Vector4 sky, RoomAssets assets)
    {
        var dressed = new List<PrimitiveInstance>(pieces.Count + ((venue.Scenery?.Count ?? 0) * 32));
        for (var i = 0; i < pieces.Count; i++)
        {
            var piece = venue.Pieces[i];
            var instance = Hazed(pieces[i], surface + piece.CenterVector, surface, sky);
            dressed.Add(piece.SurfaceLook is { } look ? assets.Surface(look).Over(instance, piece.Tile) : instance);
        }

        foreach (var item in venue.Scenery ?? [])
        {
            var model = assets.Scenery(item.Model);
            var (min, max) = model.Bounds;
            var height = max.Y - min.Y;
            if (height <= 0f)
            {
                throw new InvalidOperationException($"景色のモデル {item.Model} に高さがありません。");
            }

            var bottom = surface + item.PositionVector;
            var pivot = new Vector3((min.X + max.X) * 0.5f, min.Y, (min.Z + max.Z) * 0.5f);
            var transform = Matrix4x4.CreateTranslation(-pivot)
                * Matrix4x4.CreateScale(item.Height / height)
                * Matrix4x4.CreateRotationY(item.YawDegrees * (MathF.PI / 180f))
                * Matrix4x4.CreateTranslation(bottom);
            var middle = bottom + new Vector3(0f, item.Height * 0.5f, 0f);
            foreach (var part in model.Parts)
            {
                dressed.Add(Hazed(new PrimitiveInstance(PrimitiveKind.Cube, transform, Vector3.Zero, part.Color, Mesh: part.Mesh), middle, surface, sky));
            }
        }

        return [.. dressed];
    }

    /// <summary>リングの面の中心から <paramref name="at"/> までの水平の距離で、色を空の色へ寄せる。</summary>
    private static PrimitiveInstance Hazed(PrimitiveInstance instance, Vector3 at, Vector3 surface, Vector4 sky)
    {
        var offset = at - surface;
        var distance = MathF.Sqrt((offset.X * offset.X) + (offset.Z * offset.Z));
        var haze = HazeMax * (1f - MathF.Exp(-distance / HazeDistance));
        var colour = Vector4.Lerp(instance.Color, sky with { W = instance.Color.W }, haze);
        return instance with { Color = colour };
    }
}
