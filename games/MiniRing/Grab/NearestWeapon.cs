using System.Collections.Concurrent;
using System.Numerics;
using Aigis.Foundation.Voxels;
using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Grab;

/// <summary>
/// 物の見える形の量（掴みの段 G の段 4、docs/GRAB.md）。どれも作った格子と握る所・打つ端から測る（種類の名前は見ない）。
/// </summary>
/// <param name="Length">握る所から打つ端までの距離 [m]。</param>
/// <param name="Mass">質量 [kg]（材質の密度 × 体積の和: <see cref="Weapon.MassOf(WeaponKind)"/>）。</param>
/// <param name="Balance">握る所から重心までの距離 [m]（先が重いほど大きい）。</param>
/// <param name="Width">打つ側の 1/4 の断面の、広い向きの幅 [m]。</param>
/// <param name="Edge">打つ側の断面の、広い向きの両端（外側 1/4）の厚さの薄い方 [m]（刃なら 1 セルほど、丸い棒なら太さの 6〜7 割）。</param>
public readonly record struct ShapeFeatures(float Length, float Mass, float Balance, float Width, float Edge)
{
    /// <summary>対数の差の 2 乗和の平方根（どの量も比で比べる: 2 倍の差はどの大きさでも同じ距離）。</summary>
    public float DistanceTo(ShapeFeatures other) => MathF.Sqrt(
        Sq(MathF.Log(Length / other.Length)) + Sq(MathF.Log(Mass / other.Mass)) + Sq(MathF.Log(Balance / other.Balance))
        + Sq(MathF.Log(Width / other.Width)) + Sq(MathF.Log(Edge / other.Edge)));

    private static float Sq(float x) => x * x;
}

/// <summary>
/// 拾った物を、どの武器の技（型の経路）で振るかを選ぶ（掴みの段 G の段 4、docs/GRAB.md）。物の見える形の量（<see cref="ShapeFeatures"/>）が
/// いちばん近い武器（型を持つ武器: <see cref="FormSwordsman.HasForms"/>）の型を、物の大きさに合わせて伸び縮みさせて使う。
/// 選ぶのは入力の側だけ（CLAUDE.md §1.8）: 威力・壊れ方は物の材料と当たった形の圧力だけから出る（技の名前で何も変えない）。
/// 種類で分けない（§1.3）: 同じ式の連続の距離で、いちばん近い物を取る。
/// </summary>
public static class NearestWeapon
{
    /// <summary>比べる武器（型を持つ武器の全部）。</summary>
    public static IReadOnlyList<WeaponKind> Candidates { get; } =
        [.. Enum.GetValues<WeaponKind>().Where(k => FormSwordsman.HasForms(k))];

    private static readonly ConcurrentDictionary<WeaponKind, ShapeFeatures> Cache = new();

    /// <summary>種類 <paramref name="kind"/> の作った形の量（1 度測って覚える。格子は決まっているので結果は同じ）。</summary>
    public static ShapeFeatures FeaturesOf(WeaponKind kind) =>
        Cache.GetOrAdd(kind, k => Measure(Weapon.Build(k), Weapon.GripOf(k), Weapon.TipOf(k)));

    /// <summary>物 <paramref name="kind"/> にいちばん近い武器と、その距離。</summary>
    public static (WeaponKind Weapon, float Distance) Of(WeaponKind kind)
    {
        var features = FeaturesOf(kind);
        var best = Candidates[0];
        var bestDistance = float.PositiveInfinity;
        foreach (var candidate in Candidates)
        {
            var distance = features.DistanceTo(FeaturesOf(candidate));
            if (distance < bestDistance)
            {
                best = candidate;
                bestDistance = distance;
            }
        }

        return (best, bestDistance);
    }

    /// <summary>物の大きさに合わせる型の伸び縮みの比: 物の長さ ÷ 選んだ武器の長さ（腕が届く幅で止める: <see cref="GrabTuning.FormScaleRange"/>）。</summary>
    public static float ScaleOf(WeaponKind prop, WeaponKind weapon, GrabTuning? tuning = null)
    {
        var range = (tuning ?? GrabTuning.Default).FormScaleRange;
        return Math.Clamp(FeaturesOf(prop).Length / FeaturesOf(weapon).Length, range.Min, range.Max);
    }

    /// <summary>
    /// 型の両手の通り道を、構え（最初のフレームの両手の中点）を中心に <paramref name="scale"/> 倍へ伸び縮みさせた型。剣の向き・頭・胴のひねり・腰の速さ・
    /// 時計はそのまま（短い物は小さな弧を同じ時間で振る）。1 なら同じ物を返す。
    /// </summary>
    public static SwordMotion Scaled(SwordMotion motion, float scale)
    {
        ArgumentNullException.ThrowIfNull(motion);
        if (scale == 1f || motion.Frames.Count == 0)
        {
            return motion;
        }

        var pivot = 0.5f * (motion.Frames[0].Right + motion.Frames[0].Left);
        return motion with
        {
            Frames = [.. motion.Frames.Select(f => f with { Right = pivot + ((f.Right - pivot) * scale), Left = pivot + ((f.Left - pivot) * scale) })],
        };
    }

    /// <summary>格子と握る所・打つ端から、見える形の量を測る。</summary>
    internal static ShapeFeatures Measure(VoxelGrid grid, Vector3 grip, Vector3 tip)
    {
        ArgumentNullException.ThrowIfNull(grid);
        var along = tip - grip;
        var length = along.Length();
        var u = along / length;
        // 断面の 2 つの向き: ローカル Y・Z を握り → 先の向きに直交させる。
        var e1 = Vector3.Normalize(Vector3.UnitY - (Vector3.Dot(Vector3.UnitY, u) * u));
        var e2 = Vector3.Cross(u, e1);
        var cell = grid.CellSize.X;
        var band = 0.25f * length;

        var mass = 0f;
        var moment = Vector3.Zero;
        var section = new List<Vector2>();
        var (dx, dy, dz) = grid.Dimensions;
        for (var z = 0; z < dz; z++)
        {
            for (var y = 0; y < dy; y++)
            {
                for (var x = 0; x < dx; x++)
                {
                    var m = grid.MaterialAt(grid.Index(x, y, z));
                    if (m == 0)
                    {
                        continue;
                    }

                    var p = grid.CellCenter(x, y, z);
                    var cellMass = grid.CellVolume * grid.Palette[m].MechanicsOrDefault.Density;
                    mass += cellMass;
                    moment += p * cellMass;
                    var t = Vector3.Dot(p - grip, u);
                    if (t >= length - band && t <= length + band)
                    {
                        var d = p - grip;
                        section.Add(new Vector2(Vector3.Dot(d, e1), Vector3.Dot(d, e2)));
                    }
                }
            }
        }

        var balance = Vector3.Distance(moment / mass, grip);
        var (width, edge) = SectionOf(section, cell);
        return new ShapeFeatures(length, mass, MathF.Max(balance, cell), width, edge);
    }

    /// <summary>断面の点（セルの中心）から、広い向きの幅と、その両端の外側 1/4 の厚さの薄い方。</summary>
    private static (float Width, float Edge) SectionOf(List<Vector2> points, float cell)
    {
        if (points.Count == 0)
        {
            return (cell, cell);
        }

        var minX = points.Min(p => p.X);
        var maxX = points.Max(p => p.X);
        var minY = points.Min(p => p.Y);
        var maxY = points.Max(p => p.Y);
        var wideIsX = maxX - minX >= maxY - minY;
        float Wide(Vector2 p) => wideIsX ? p.X : p.Y;
        float Thin(Vector2 p) => wideIsX ? p.Y : p.X;
        var lo = wideIsX ? minX : minY;
        var hi = wideIsX ? maxX : maxY;
        var width = hi - lo + cell;
        var mid = 0.5f * (lo + hi);
        var quarter = 0.75f * 0.5f * (hi - lo);

        float Thickness(Func<float, bool> outer)
        {
            var thin = points.Where(p => outer(Wide(p) - mid)).Select(Thin).ToList();
            return thin.Count == 0 ? cell : thin.Max() - thin.Min() + cell;
        }

        var edge = MathF.Min(Thickness(w => w >= quarter), Thickness(w => w <= -quarter));
        return (width, edge);
    }
}
