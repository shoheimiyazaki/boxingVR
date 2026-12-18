using System.Numerics;
using Aigis.Foundation.Voxels;
using MiniRing.Voxels;

namespace MiniRing.Weapons;

/// <summary>
/// 拾える物（武器として作られていない、床に落ちている物: 鉄パイプ・椅子・瓶・板。2026-12-12、掴みの段 G、docs/GRAB.md）の形。
/// 武器と同じボクセルの材料のモデル（鋼・樫・ガラス）で作り、武器と同じ握り方（<see cref="Weapon.GripOf"/> ほか）で持つ。
/// どの技で振るかは種類ではなく、作った形の見える量（長さ・質量・握りから重心までの距離・太さ・刃の鋭さ）から近い武器を選ぶ
/// （<c>NearestWeapon</c>）。種類の一覧に足すのは近道（docs/DEBT.md「拾える物は武器の種類の一覧」）。
/// 座標は武器と同じ: ローカル X が長い向き、握りは −X の側、打つ端は +X の側。寸法は実物大。
/// </summary>
internal static class PropShapes
{
    // ── 鉄パイプ（水道の鋼管 3/4 インチほど: 外径 27 mm、長さ 90 cm）。肉厚は 1.75 セル（6 mm、実物は 2.3〜2.9 mm）: 1 セルの輪は斜めの隣でしか
    // つながらず、置いた直後に破片へ分かれた（面で接する隣だけをつながりと数える: VoxelGrid.ConnectedComponents）。近道は docs/DEBT.md「拾える物」。
    private const float PipeCell = 0.003521f;
    internal const float PipeHalfLength = 0.45f;
    internal const float PipeRadius = 0.0135f;
    private const float PipeWall = 1.75f * PipeCell;

    // ── 瓶（ワインの瓶ほど: 長さ 30 cm、胴の直径 7.6 cm、首の直径 2.7 cm、口は開き、底は閉じる）。肉厚はパイプと同じ理由で 1.75 セル（6 mm、実物は 3〜4 mm）。
    private const float BottleCell = 0.003521f;
    internal const float BottleHalfLength = 0.15f;
    private const float BottleBodyRadius = 0.038f;
    internal const float BottleNeckRadius = 0.0135f;
    private const float BottleNeckTo = -0.06f;
    private const float BottleShoulderTo = -0.02f;
    private const float BottleWall = 1.75f * BottleCell;

    // ── 板（樫の板: 長さ 1 m、幅 9 cm、厚さ 2.1 cm）。
    private const float PlankCell = 0.007f;
    internal const float PlankHalfLength = 0.5f;
    private const float PlankHalfWidth = 0.045f;
    private const float PlankHalfThickness = 0.0105f;

    /// <summary>板を握る指が巻く太さ（幅 9 cm・厚さ 2.1 cm の長方形の断面と同じ周の円の半径ほど）。</summary>
    internal const float PlankGripRadius = 0.0176f;

    // ── 椅子（木の椅子: 高さ 85 cm、座面 40 × 40 cm・高さ 45 cm、脚と背の柱は 2.8 cm 角）。ローカル X = 背の上の端（−X）から脚の先（+X）。
    // Y = 奥行き（背が −Y、前が +Y）、Z = 幅。背の柱（後ろの脚がそのまま伸びた物）を握り、脚の先で打つ。
    private const float ChairCell = 0.014f;
    internal const float ChairHalfHeight = 0.425f;
    private const float ChairHalfDepth = 0.2f;
    private const float ChairHalfWidth = 0.2f;
    private const float ChairLeg = 0.028f;
    private const float ChairSeatFrom = 0.43f;
    private const float ChairSeatTo = 0.46f;
    private const float ChairRailFrom = 0.78f;

    /// <summary>椅子の背の柱の芯（ローカル Y・Z）。握る柱は +Z の側（右）。</summary>
    internal static Vector3 ChairPostAxis => new(0f, -ChairHalfDepth + (0.5f * ChairLeg), ChairHalfWidth - (0.5f * ChairLeg));

    /// <summary>椅子の柱を握る指が巻く太さ（2.8 cm 角の柱）。</summary>
    internal const float ChairPostRadius = 0.016f;

    /// <summary>床からの高さ [m] → 椅子のローカル X。</summary>
    private static float ChairX(float height) => ChairHalfHeight - height;

    /// <summary>形の格子。</summary>
    internal static VoxelGrid Build(WeaponKind kind) => kind switch
    {
        WeaponKind.IronPipe => Pipe(),
        WeaponKind.Bottle => Bottle(),
        WeaponKind.Plank => Plank(),
        WeaponKind.Chair => Chair(),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "拾える物だけ。"),
    };

    /// <summary>拾える物か。</summary>
    internal static bool IsProp(WeaponKind kind) => kind is WeaponKind.IronPipe or WeaponKind.Bottle or WeaponKind.Plank or WeaponKind.Chair;

    /// <summary>
    /// 片手で握る所（ローカル）: 瓶は首。両手で握れる物（パイプ・板・椅子の柱）は、刀と同じく上の手（利き手）の所: 端から 4 cm に下の手、
    /// その 1 拳ぶん先（<see cref="Weapon.HandSpacing"/>）に上の手（<see cref="Weapon.TwoHandGripsOf"/>）。
    /// </summary>
    internal static Vector3 Grip(WeaponKind kind) => kind switch
    {
        WeaponKind.IronPipe => new Vector3(-PipeHalfLength + EndInset + Weapon.HandSpacing, 0f, 0f),
        WeaponKind.Bottle => new Vector3(-BottleHalfLength + 0.04f, 0f, 0f),
        WeaponKind.Plank => new Vector3(-PlankHalfLength + EndInset + Weapon.HandSpacing, 0f, 0f),
        WeaponKind.Chair => ChairPostAxis + new Vector3(-ChairHalfHeight + EndInset + Weapon.HandSpacing, 0f, 0f),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "拾える物だけ。"),
    };

    /// <summary>両手で握る物の、下の手の端からの距離 [m]。</summary>
    private const float EndInset = 0.04f;

    /// <summary>両手で握れるか（瓶の首は片手ぶん）。</summary>
    internal static bool CanTwoHand(WeaponKind kind) => kind is WeaponKind.IronPipe or WeaponKind.Plank or WeaponKind.Chair;

    /// <summary>握る拳が置ける柄の範囲（ローカル X）。</summary>
    internal static (float Min, float Max) HandleSpan(WeaponKind kind) => kind switch
    {
        WeaponKind.IronPipe => (-PipeHalfLength, PipeHalfLength),
        WeaponKind.Bottle => (-BottleHalfLength, BottleNeckTo),
        WeaponKind.Plank => (-PlankHalfLength, PlankHalfLength),
        WeaponKind.Chair => (-ChairHalfHeight, ChairX(ChairSeatTo)),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "拾える物だけ。"),
    };

    /// <summary>握る所の太さ（指が巻く半径）。</summary>
    internal static float HandleRadius(WeaponKind kind) => kind switch
    {
        WeaponKind.IronPipe => PipeRadius,
        WeaponKind.Bottle => BottleNeckRadius,
        WeaponKind.Plank => PlankGripRadius,
        WeaponKind.Chair => ChairPostRadius,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "拾える物だけ。"),
    };

    /// <summary>握る柄の芯がローカル X の軸からずれている量（Y・Z）。椅子の柱だけがずれている。</summary>
    internal static Vector3 HandleAxis(WeaponKind kind) => kind == WeaponKind.Chair ? ChairPostAxis : Vector3.Zero;

    /// <summary>打つ端（ローカル）: パイプ・板の先、瓶の底、椅子の前の脚（握る柱の向かい側）の先。</summary>
    internal static Vector3 Tip(WeaponKind kind) => kind switch
    {
        WeaponKind.IronPipe => new Vector3(PipeHalfLength - 0.02f, 0f, 0f),
        WeaponKind.Bottle => new Vector3(BottleHalfLength - 0.02f, 0f, 0f),
        WeaponKind.Plank => new Vector3(PlankHalfLength - 0.02f, 0f, 0f),
        WeaponKind.Chair => new Vector3(ChairX(0.02f), ChairHalfDepth - (0.5f * ChairLeg), ChairHalfWidth - (0.5f * ChairLeg)),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "拾える物だけ。"),
    };

    private static VoxelGrid Pipe() =>
        new(BoxerAnatomy.Palette, new Vector3(PipeHalfLength, PipeRadius, PipeRadius), PipeCell, (p, _) =>
        {
            var r = MathF.Sqrt((p.Y * p.Y) + (p.Z * p.Z));
            return r <= PipeRadius && r >= PipeRadius - PipeWall ? BoxerAnatomy.Iron : (byte)0;
        });

    private static float BottleRadiusAt(float x) =>
        x <= BottleNeckTo ? BottleNeckRadius
        : x <= BottleShoulderTo ? BottleNeckRadius + ((BottleBodyRadius - BottleNeckRadius) * ((x - BottleNeckTo) / (BottleShoulderTo - BottleNeckTo)))
        : BottleBodyRadius;

    private static VoxelGrid Bottle() =>
        new(BoxerAnatomy.Palette, new Vector3(BottleHalfLength, BottleBodyRadius, BottleBodyRadius), BottleCell, (p, _) =>
        {
            var r = MathF.Sqrt((p.Y * p.Y) + (p.Z * p.Z));
            var outer = BottleRadiusAt(p.X);
            if (r > outer)
            {
                return 0;
            }

            var bottom = p.X >= BottleHalfLength - BottleWall; // 閉じた底
            return bottom || r >= outer - BottleWall ? BoxerAnatomy.Glass : (byte)0;
        });

    private static VoxelGrid Plank() =>
        new(BoxerAnatomy.Palette, new Vector3(PlankHalfLength, PlankHalfWidth, PlankHalfThickness), PlankCell, (_, _) => BoxerAnatomy.Wood);

    private static VoxelGrid Chair() =>
        new(BoxerAnatomy.Palette, new Vector3(ChairHalfHeight, ChairHalfDepth, ChairHalfWidth), ChairCell, (p, _) =>
        {
            var height = ChairHalfHeight - p.X;
            var back = p.Y <= -ChairHalfDepth + ChairLeg;
            var front = p.Y >= ChairHalfDepth - ChairLeg;
            var side = MathF.Abs(p.Z) >= ChairHalfWidth - ChairLeg;
            var leg = side && (back || (front && height <= ChairSeatTo)); // 4 本の脚、後ろの 2 本は背の柱まで伸びる
            var seat = height >= ChairSeatFrom && height <= ChairSeatTo;
            var rail = back && height >= ChairRailFrom; // 背の上の横木
            return leg || seat || rail ? BoxerAnatomy.Wood : (byte)0;
        });
}
