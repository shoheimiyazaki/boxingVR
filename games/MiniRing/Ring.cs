using System.Numerics;
using Aigis.Physics;
using Aigis.Render;

namespace MiniRing;

/// <summary>
/// 卓上サイズのリング（静的ボディ）と、その描画。リング面はテーブル程度の高さにし、
/// 立った大人がファイターを見下ろせる配置にする。
/// </summary>
public sealed class Ring
{
    private const float RopeThickness = 0.0338f;

    /// <summary>ロープの当たりの箱の、ロープの線から内側への半分の厚み [m]（見た目の太さの 2.5 倍: 細い箱をすり抜けないよう太くした当たり）。</summary>
    public const float RopeCollisionHalf = RopeThickness * 2.5f;
    private readonly List<PrimitiveInstance> _visuals = [];

    /// <param name="world">物理のワールド（台・エプロン・コーナーポスト・ロープを静的な箱で置く）。</param>
    /// <param name="center">リングの中心（床の上の位置）。</param>
    /// <param name="size">リングの 1 辺 [m]。</param>
    /// <param name="surfaceHeight">キャンバスの高さ（床から）。</param>
    /// <param name="baseHeight">リングの台が立つ高さ（テーブルに置いた台座の上面）。</param>
    public Ring(PhysicsWorld world, Vector3 center, float size, float surfaceHeight, float baseHeight)
        : this(world, center, size, surfaceHeight, baseHeight, null, null)
    {
    }

    /// <summary>場の形（<see cref="RingLayout.Shape"/>）で作る: 四角いリングは上と同じ、檻は六角形の金網（<see cref="HexCage"/>）。</summary>
    public Ring(PhysicsWorld world, RingLayout layout, float surfaceHeight, float baseHeight)
        : this(world, layout?.Center ?? throw new ArgumentNullException(nameof(layout)), layout.Size, surfaceHeight, baseHeight, layout.IsCage ? layout : null, layout.IsOpenFloor ? layout : null)
    {
    }

    /// <summary>
    /// リングの無い会場（<see cref="Venues.Venue.Ring"/> が偽）の基準だけのリング: 当たりも見た目も作らず、会場の部品の位置の基準（面の中心）だけを持つ。
    /// </summary>
    public static Ring Bare(Vector3 center, float size, float surfaceHeight) => new(center, size, surfaceHeight);

    private Ring(Vector3 center, float size, float surfaceHeight)
    {
        Center = center;
        Size = size;
        SurfaceHeight = surfaceHeight;
    }

    private Ring(PhysicsWorld world, Vector3 center, float size, float surfaceHeight, float baseHeight, RingLayout? cage, RingLayout? openFloor)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!(baseHeight >= 0f && baseHeight < surfaceHeight - 0.169f))
        {
            throw new ArgumentOutOfRangeException(nameof(baseHeight), baseHeight, "The ring's stand must start below its canvas.");
        }

        Center = center;
        Size = size;
        SurfaceHeight = surfaceHeight;
        var half = size * 0.5f;
        if (cage is not null)
        {
            HexCage.Build(world, cage, surfaceHeight, baseHeight, _visuals);
            return;
        }

        // 台（箱庭の台座の上から）・エプロン・キャンバス。床とテーブルは部屋（LivingRoom）。
        var stand = surfaceHeight - 0.169f - baseHeight;
        Box(world, new Vector3(center.X, baseHeight + (stand * 0.5f), center.Z), new Vector3(half * 0.9f, stand * 0.5f, half * 0.9f), new Vector4(0.12f, 0.12f, 0.14f, 1f), solid: true);
        Box(world, new Vector3(center.X, surfaceHeight - 0.08451f, center.Z), new Vector3(half + 0.05634f, 0.08451f, half + 0.05634f), new Vector4(0.15f, 0.25f, 0.6f, 1f), solid: true);
        Box(world, new Vector3(center.X, surfaceHeight - 0.00845f, center.Z), new Vector3(half, 0.01127f, half),
            openFloor?.Court is null ? new Vector4(0.64f, 0.63f, 0.61f, 1f) : new Vector4(0.55f, 0.36f, 0.2f, 1f), solid: false); // 試合場は板の間の色

        if (openFloor?.Court is { } court)
        {
            AddCourt(center, court * 0.5f, openFloor.StartGap * 0.5f, surfaceHeight);
            return;
        }

        if (openFloor is not null)
        {
            // 釣り合いの撮影用の床（RingLayout.BalanceStage）: ここまでが床。ポストもロープも置かない。見た目だけの目盛りの線を引く。
            AddGrid(center, half, surfaceHeight);
            return;
        }

        const float postHeight = 1.014f;
        foreach (var x in new[] { -1f, 1f })
        {
            foreach (var z in new[] { -1f, 1f })
            {
                var p = new Vector3(center.X + (x * half), surfaceHeight + (postHeight * 0.5f), center.Z + (z * half));
                Box(world, p, new Vector3(0.04225f, postHeight * 0.5f, 0.04225f), new Vector4(0.75f, 0.75f, 0.78f, 1f), solid: true);
            }
        }

        // ロープ 3 段（当たり判定は見た目より太め）。
        Vector4[] ropeColors = [new(0.85f, 0.15f, 0.15f, 1f), new(0.95f, 0.95f, 0.95f, 1f), new(0.15f, 0.3f, 0.85f, 1f)];
        for (var level = 0; level < 3; level++)
        {
            var y = surfaceHeight + 0.338f + (level * 0.2254f);
            foreach (var sign in new[] { -1f, 1f })
            {
                Rope(world, new Vector3(center.X, y, center.Z + (sign * half)), new Vector3(half, RopeThickness, RopeThickness), ropeColors[level]);
                Rope(world, new Vector3(center.X + (sign * half), y, center.Z), new Vector3(RopeThickness, RopeThickness, half), ropeColors[level]);
            }
        }
    }

    /// <summary>試合場の線の幅の半分 [m]（剣道の試合場の白線は幅 5〜10 cm）。</summary>
    private const float CourtLineHalf = 0.035f;

    /// <summary>剣道の試合場の線（描画だけ）: 境界の四角・真ん中の × 印・2 本の開始線（Z 方向に向き合う）。</summary>
    private void AddCourt(Vector3 center, float half, float startLine, float surfaceHeight)
    {
        var white = new Vector4(0.93f, 0.93f, 0.9f, 1f);
        const float thickness = 0.0005f;
        var y = surfaceHeight + 0.00282f + 0.001f;
        void Line(float x, float z, float halfX, float halfZ, float turn = 0f) => _visuals.Add(new PrimitiveInstance(PrimitiveKind.Cube,
            Matrix4x4.CreateScale(new Vector3(halfX, thickness, halfZ) * 2f) * Matrix4x4.CreateRotationY(turn) * Matrix4x4.CreateTranslation(new Vector3(center.X + x, y, center.Z + z)), Vector3.Zero, white));
        foreach (var side in new[] { -1f, 1f })
        {
            Line(side * half, 0f, CourtLineHalf, half + CourtLineHalf);
            Line(0f, side * half, half - CourtLineHalf, CourtLineHalf);
            Line(0f, side * startLine, 0.25f, CourtLineHalf);
            Line(0f, 0f, 0.15f, CourtLineHalf * 0.7f, side * MathF.PI * 0.25f);
        }
    }

    /// <summary>目盛りの線の間隔 [m]（10 cm。足の滑りと歩幅を絵から読む）。</summary>
    private const float GridMinor = 0.1f;

    /// <summary>太い目盛りの線を引く間隔（5 本ごと = 50 cm）。</summary>
    private const int GridMajorEvery = 5;

    /// <summary>目盛りの線の太さ [m]（細い 1.2 cm、太い 2.4 cm）。足の幅（≈ 10 cm）より十分細く、横から撮っても読める。</summary>
    private const float GridMinorWidth = 0.012f;

    /// <summary>
    /// 床の目盛り（描画だけ。当たりは置かない）。キャンバスの面（上面は <c>surfaceHeight + 0.0028</c>）に薄い箱を浮かせて重ねる（深度の競合を避ける 1 mm）。
    /// 線は床の中心から 10 cm ごと、5 本ごとが 50 cm の太い線。キャンバスの色（灰色）より少し暗く、目立ちすぎない。
    /// </summary>
    private void AddGrid(Vector3 center, float half, float surfaceHeight)
    {
        var minor = new Vector4(0.50f, 0.50f, 0.50f, 1f);
        var major = new Vector4(0.27f, 0.29f, 0.32f, 1f);
        const float thickness = 0.0005f; // 箱の半分の厚み [m]
        // 太い線は細い線より 0.5 mm 上（交わる所で同じ高さの面が重なってちらつかない）。線の長さは床の縁まで（縁からはみ出さない）。
        var y = surfaceHeight + 0.00282f + 0.001f;
        var count = (int)MathF.Round(half / GridMinor); // 浮動小数の割り算の丸めで縁の線が抜けない（8 m の床で ±40 本目が縁）
        var reach = half - (GridMinorWidth * 0.5f);
        for (var k = -count; k <= count; k++)
        {
            var isMajor = k % GridMajorEvery == 0;
            var width = (isMajor ? 2f : 1f) * GridMinorWidth * 0.5f;
            var color = isMajor ? major : minor;
            var lineY = y + (isMajor ? 0.0005f : 0f);
            var offset = Math.Clamp(k * GridMinor, -reach, reach);
            _visuals.Add(Cube(new Vector3(center.X + offset, lineY, center.Z), new Vector3(width, thickness, half), color)); // Z 方向へ走る線
            _visuals.Add(Cube(new Vector3(center.X, lineY, center.Z + offset), new Vector3(half, thickness, width), color)); // X 方向へ走る線
        }
    }

    public Vector3 Center { get; }
    public float Size { get; }
    public float SurfaceHeight { get; }
    public Vector3 SurfaceCenter => new(Center.X, SurfaceHeight, Center.Z);
    public IReadOnlyList<PrimitiveInstance> Visuals => _visuals;

    /// <summary>リング面より下へ落ちたらリングアウト。</summary>
    public bool IsOut(Vector3 pelvis) => pelvis.Y < SurfaceHeight - 0.4225f;

    private void Rope(PhysicsWorld world, Vector3 position, Vector3 visualHalf, Vector4 color)
    {
        world.AddStaticBox(position, new Vector3(visualHalf.X > RopeThickness ? visualHalf.X : RopeCollisionHalf, RopeCollisionHalf, visualHalf.Z > RopeThickness ? visualHalf.Z : RopeCollisionHalf));
        _visuals.Add(Cube(position, visualHalf, color));
    }

    private void Box(PhysicsWorld world, Vector3 position, Vector3 halfExtents, Vector4 color, bool solid)
    {
        if (solid)
        {
            world.AddStaticBox(position, halfExtents);
        }

        _visuals.Add(Cube(position, halfExtents, color));
    }

    private static PrimitiveInstance Cube(Vector3 position, Vector3 halfExtents, Vector4 color)
        => new(PrimitiveKind.Cube, Matrix4x4.CreateScale(halfExtents * 2f) * Matrix4x4.CreateTranslation(position), Vector3.Zero, color);
}
