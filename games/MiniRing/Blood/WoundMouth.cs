using System.Numerics;

namespace MiniRing;

/// <summary>
/// 描画用の、傷の口の形（試合に効かない）: 管の口から見て、肉に遮られずに外へ抜ける向きの一覧（<see cref="Lips"/>）と、
/// 管から出た血が外へ出る前に肉へぶつかる割合（<see cref="Struck"/>）。血は丸い穴の 1 点からでなく、裂けた肉のすき間から出る。
/// </summary>
internal sealed record WoundMouth(WoundLip[] Lips, float Struck)
{
    /// <summary>調べる向きの数（球面にほぼ一様。隣どうしは約 20°）。</summary>
    private const int Directions = 96;

    /// <summary>傷の穴の壁を探す距離（セルの数）。</summary>
    private const int WallReach = 3;

    /// <summary>「管の向いている側」とみなす円錐の半角の余弦（45°）。</summary>
    private const float AheadCosine = 0.7071f;

    /// <summary>
    /// 口の形を数える。<paramref name="center"/> は管の口（セルの単位）、<paramref name="reach"/> は見る範囲（セルの数）、
    /// <paramref name="axis"/> は管の中の流れの向き（部位の局所。ゼロなら読めないので、ぶつからないとみなす）、<paramref name="filled"/> はそのセルを肉が埋めているか。
    /// </summary>
    public static WoundMouth Of(Vector3 center, Vector3 cellSize, int reach, Vector3 axis, Func<int, int, int, bool> filled)
    {
        var lips = new List<WoundLip>();
        var known = new Dictionary<(int, int, int), bool>(); // 同じセルは何度も見る（1 回の見る手間が重い）
        var (ahead, blocked) = (0, 0);
        for (var i = 0; i < Directions; i++)
        {
            // フィボナッチの螺旋: 球面にほぼ一様な向き。
            var up = 1f - ((2f * i + 1f) / Directions);
            var around = i * 2.3999632f;
            var side = MathF.Sqrt(MathF.Max(0f, 1f - (up * up)));
            var direction = new Vector3(side * MathF.Cos(around), up, side * MathF.Sin(around));
            var lip = 0;
            var free = true;
            for (var t = 1; t <= reach && free; t++)
            {
                var at = center + (direction * t);
                var (x, y, z) = ((int)MathF.Round(at.X), (int)MathF.Round(at.Y), (int)MathF.Round(at.Z));
                free = !Flesh(x, y, z);
                // 軸の 6 方向のうち 3 つ以上を近くの肉に囲まれている間は、まだ傷の穴の中（体の表面や、あごの下のくぼみに沿うだけなら 1〜2）。穴を出た所が縁。
                if (free && lip == t - 1 && Walls(x, y, z) >= 3)
                {
                    lip = t;
                }
            }

            if (Vector3.Dot(direction, axis) > AheadCosine)
            {
                ahead++;
                blocked += free ? 0 : 1;
            }

            if (free)
            {
                lips.Add(new WoundLip(direction * lip * cellSize, Vector3.Normalize(direction * cellSize)));
            }
        }

        return new WoundMouth([.. lips], ahead > 0 ? (float)blocked / ahead : 0f);

        int Walls(int x, int y, int z) =>
            Wall(x, y, z, -1, 0, 0) + Wall(x, y, z, 1, 0, 0) + Wall(x, y, z, 0, -1, 0) + Wall(x, y, z, 0, 1, 0) + Wall(x, y, z, 0, 0, -1) + Wall(x, y, z, 0, 0, 1);

        int Wall(int x, int y, int z, int dx, int dy, int dz)
        {
            for (var t = 1; t <= WallReach; t++)
            {
                if (Flesh(x + (dx * t), y + (dy * t), z + (dz * t)))
                {
                    return 1;
                }
            }

            return 0;
        }

        bool Flesh(int x, int y, int z)
        {
            if (!known.TryGetValue((x, y, z), out var solid))
            {
                known[(x, y, z)] = solid = filled(x, y, z);
            }

            return solid;
        }
    }
}

/// <summary>外へ抜ける 1 つの向き: 傷の縁の場所（管の口からのずれ）と向き。どちらも部位の局所。</summary>
internal readonly record struct WoundLip(Vector3 Offset, Vector3 Direction);
