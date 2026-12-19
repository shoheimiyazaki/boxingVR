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

    // ── 店の物（段 S4 のレストラン、docs/plans/STAGES_PLAN.md §5.2）。
    // 机（木のカフェの机: 天板 80 × 80 cm・厚さ 4 cm、高さ 75 cm、脚 4 cm 角）。セル 2 cm（天板の厚さ 2 セル: 1 セルの板は面の隣でつながっても、削れ 1 つで割れ目が通る）。
    // ローカル X = 天板の手前の縁に沿う向き、Y = 上（天板が +Y、脚の先が −Y）、Z = 奥行き（手前が −Z）。置くときは回さない（Pitch 0）。手前の縁を両手で握る。
    private const float TableCell = 0.02f;
    internal const float TableHalfWidth = 0.4f;
    internal const float TableHalfHeight = 0.375f;
    private const float TableTop = 0.04f;
    private const float TableLeg = 0.04f;

    /// <summary>机の手前の縁の芯（ローカル Y・Z）。</summary>
    internal static Vector3 TableEdgeAxis => new(0f, TableHalfHeight - (0.5f * TableTop), -TableHalfWidth + (0.5f * TableTop));

    // 皿（陶器: 直径 24 cm、底 7 mm・縁の高さ 14 mm）。ローカル X・Z = 皿の面、Y = 上。縁（−X）を握り、+X の縁で打つ。セルは 7 mm（底 1 セル）: 瓶の 3.5 mm では机に載った皿の
    // 接触が 1 枚で約 1.5 ms/フレームかかった（物どうしの接触はセルの数で重い。docs/plans/STAGES_PLAN.md §11 の S4）。底が実物（3〜5 mm）より厚い近道は docs/DEBT.md「会場の NPC と店の物」。
    private const float PlateCell = 0.007f;
    internal const float PlateRadius = 0.12f;
    private const float PlateRimFrom = 0.1f;
    private const float PlateHalfHeight = PlateCell;

    // コップ（陶器: 直径 8 cm・高さ 9 cm、肉厚 1.75 セル = 12 mm（厚手のマグ。セル 7 mm は皿と同じ理由）、口は開き、底は閉じる）。ローカル X = 軸（口が −X、底が +X）。立てて置くときは Pitch 90。胴を握る。
    private const float CupCell = 0.007f;
    internal const float CupHalfLength = 0.045f;
    private const float CupRadius = 0.04f;
    private const float CupWall = 1.75f * CupCell;

    // トレイ（木: 44 × 32 cm、底 1.4 cm、縁の高さ 2.8 cm・幅 1.4 cm）。ローカル X = 長い辺、Y = 上、Z = 奥行き。+Z の縁を両手で握る（体の前へ持つと、ローカル X・Z が体の右・手前を向く: Y 軸まわりに半回転）。
    private const float TrayCell = 0.007f;
    internal const float TrayHalfLength = 0.22f;
    private const float TrayHalfDepth = 0.16f;
    private const float TrayHalfHeight = 0.014f;
    private const float TrayBottom = 0.014f;
    private const float TrayRim = 0.014f;

    /// <summary>トレイの手前の縁の芯（ローカル Y・Z）。</summary>
    internal static Vector3 TrayEdgeAxis => new(0f, 0f, TrayHalfDepth - (0.5f * TrayRim));

    // ── 試し斬りの竹（docs/TAMESHIGIRI.md）: 木の台（高さ 10 cm・12 cm 角。試し斬り台の柱は高さを伸ばせる）に立てた中空の稈。径 3 cm（孟宗竹の細めの稈、試し斬りの青竹は 3〜5 cm）、
    // 台の上 1 m、肉厚 1.75 セル（6 mm、実物の径 3 cm の稈は 3〜4 mm: パイプ・瓶と同じ理由で、1 セルの輪は斜めでしかつながらない。近道は docs/DEBT.md「竹の的」）、
    // 節は 25 cm ごと（隔壁 2 セル）。ローカル X: −X が台の底、+X が竹の先。台は格子の一部（削れて切り落とされた竹の上の部分が離れても、重い台が元の剛体に残る）。
    private const float BambooCell = 0.003521f;
    internal const float BambooStandHeight = 0.1f;
    internal const float BambooStandHalfWidth = 0.06f;

    /// <summary>既定の竹の台込みの半分の長さ [m]。</summary>
    internal const float BambooHalfLength = 0.5f * (BambooStandHeight + 1.0f);

    /// <summary>台に立てた竹の格子: 径 <paramref name="diameter"/>・台の上の高さ <paramref name="height"/>・節の間隔 <paramref name="nodeSpacing"/>（0 なら節なし）・台（柱）の高さ <paramref name="standHeight"/>。</summary>
    internal static VoxelGrid BambooStalk(float diameter, float height, float nodeSpacing, float standHeight = BambooStandHeight)
    {
        var radius = 0.5f * diameter;
        var wall = MathF.Min(radius, 1.75f * BambooCell);
        var half = 0.5f * (standHeight + height);
        var standTop = -half + standHeight; // 台の上面（ローカル X）
        return new VoxelGrid(BoxerAnatomy.Palette, new Vector3(half, BambooStandHalfWidth, BambooStandHalfWidth), BambooCell, (p, _) =>
        {
            if (p.X <= standTop)
            {
                return BoxerAnatomy.Wood; // 台（竹の根元は台に埋まる）
            }

            var r = MathF.Sqrt((p.Y * p.Y) + (p.Z * p.Z));
            if (r > radius)
            {
                return 0;
            }

            var above = p.X - standTop;
            var node = nodeSpacing > 0f && (above % nodeSpacing) < 2f * BambooCell && above > nodeSpacing * 0.5f; // 隔壁（根元から半間隔より上、間隔ごと）
            return node || r >= radius - wall ? BoxerAnatomy.Bamboo : (byte)0;
        });
    }

    /// <summary>床からの高さ [m] → 椅子のローカル X。</summary>
    private static float ChairX(float height) => ChairHalfHeight - height;

    /// <summary>形の格子。</summary>
    internal static VoxelGrid Build(WeaponKind kind) => kind switch
    {
        WeaponKind.IronPipe => Pipe(),
        WeaponKind.Bottle => Bottle(),
        WeaponKind.Plank => Plank(),
        WeaponKind.Chair => Chair(),
        WeaponKind.Table => Table(),
        WeaponKind.Plate => Plate(),
        WeaponKind.Cup => Cup(),
        WeaponKind.Tray => Tray(),
        WeaponKind.BambooStalk => BambooStalk(0.03f, 1.0f, 0.25f),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "拾える物だけ。"),
    };

    /// <summary>拾える物か。</summary>
    internal static bool IsProp(WeaponKind kind) => kind is WeaponKind.IronPipe or WeaponKind.Bottle or WeaponKind.Plank or WeaponKind.Chair
        or WeaponKind.Table or WeaponKind.Plate or WeaponKind.Cup or WeaponKind.Tray or WeaponKind.BambooStalk;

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
        WeaponKind.Table => TableEdgeAxis + new Vector3(0.5f * TwoHandSpacing(kind), 0f, 0f),
        WeaponKind.Plate => new Vector3(-PlateRadius + 0.02f, 0f, 0f),
        WeaponKind.Cup => Vector3.Zero,
        WeaponKind.Tray => TrayEdgeAxis + new Vector3(0.5f * TwoHandSpacing(kind), 0f, 0f),
        WeaponKind.BambooStalk => new Vector3(-BambooHalfLength + (0.5f * BambooStandHeight), 0f, 0f), // 台（握る物ではない。台を握れば竹ごと持てるだけ）
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "拾える物だけ。"),
    };

    /// <summary>両手で握る物の、下の手の端からの距離 [m]。</summary>
    private const float EndInset = 0.04f;

    /// <summary>両手で握れるか（瓶の首は片手ぶん）。</summary>
    internal static bool CanTwoHand(WeaponKind kind) => kind is WeaponKind.IronPipe or WeaponKind.Plank or WeaponKind.Chair or WeaponKind.Table or WeaponKind.Tray;

    /// <summary>両手で握るときの、上の手から下の手までの柄に沿った距離 [m]: 棒の形は 1 拳ぶん（<see cref="Weapon.HandSpacing"/>）、机とトレイの縁は肩幅ほど（縁の両側を持つ）。</summary>
    internal static float TwoHandSpacing(WeaponKind kind) => kind switch
    {
        WeaponKind.Table => 0.4f,
        WeaponKind.Tray => 0.3f,
        _ => Weapon.HandSpacing,
    };

    /// <summary>握る拳が置ける柄の範囲（ローカル X）。</summary>
    internal static (float Min, float Max) HandleSpan(WeaponKind kind) => kind switch
    {
        WeaponKind.IronPipe => (-PipeHalfLength, PipeHalfLength),
        WeaponKind.Bottle => (-BottleHalfLength, BottleNeckTo),
        WeaponKind.Plank => (-PlankHalfLength, PlankHalfLength),
        WeaponKind.Chair => (-ChairHalfHeight, ChairX(ChairSeatTo)),
        WeaponKind.Table => (-TableHalfWidth, TableHalfWidth),
        WeaponKind.Plate => (-PlateRadius, -PlateRadius + 0.05f),
        WeaponKind.Cup => (-CupHalfLength, CupHalfLength),
        WeaponKind.Tray => (-TrayHalfLength, TrayHalfLength),
        WeaponKind.BambooStalk => (-BambooHalfLength, -BambooHalfLength + BambooStandHeight),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "拾える物だけ。"),
    };

    /// <summary>握る所の太さ（指が巻く半径）。</summary>
    internal static float HandleRadius(WeaponKind kind) => kind switch
    {
        WeaponKind.IronPipe => PipeRadius,
        WeaponKind.Bottle => BottleNeckRadius,
        WeaponKind.Plank => PlankGripRadius,
        WeaponKind.Chair => ChairPostRadius,
        WeaponKind.Table => 0.5f * TableTop,
        WeaponKind.Plate => PlateHalfHeight,
        WeaponKind.Cup => CupRadius,
        WeaponKind.Tray => 0.5f * TrayRim,
        WeaponKind.BambooStalk => BambooStandHalfWidth,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "拾える物だけ。"),
    };

    /// <summary>握る柄の芯がローカル X の軸からずれている量（Y・Z）。椅子の柱だけがずれている。</summary>
    internal static Vector3 HandleAxis(WeaponKind kind) => kind switch
    {
        WeaponKind.Chair => ChairPostAxis,
        WeaponKind.Table => TableEdgeAxis,
        WeaponKind.Tray => TrayEdgeAxis,
        _ => Vector3.Zero,
    };

    /// <summary>打つ端（ローカル）: パイプ・板の先、瓶の底、椅子の前の脚（握る柱の向かい側）の先。</summary>
    internal static Vector3 Tip(WeaponKind kind) => kind switch
    {
        WeaponKind.IronPipe => new Vector3(PipeHalfLength - 0.02f, 0f, 0f),
        WeaponKind.Bottle => new Vector3(BottleHalfLength - 0.02f, 0f, 0f),
        WeaponKind.Plank => new Vector3(PlankHalfLength - 0.02f, 0f, 0f),
        WeaponKind.Chair => new Vector3(ChairX(0.02f), ChairHalfDepth - (0.5f * ChairLeg), ChairHalfWidth - (0.5f * ChairLeg)),
        WeaponKind.Table => new Vector3(TableHalfWidth - (0.5f * TableLeg), -TableHalfHeight + 0.02f, TableHalfWidth - (0.5f * TableLeg)), // 奥の脚の先
        WeaponKind.Plate => new Vector3(PlateRadius - 0.01f, 0f, 0f),
        WeaponKind.Cup => new Vector3(CupHalfLength - 0.01f, 0f, 0f),
        WeaponKind.Tray => new Vector3(TrayHalfLength - 0.01f, 0f, -TrayHalfDepth + 0.01f),
        WeaponKind.BambooStalk => new Vector3(BambooHalfLength - 0.02f, 0f, 0f),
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

    private static VoxelGrid Table() =>
        new(BoxerAnatomy.Palette, new Vector3(TableHalfWidth, TableHalfHeight, TableHalfWidth), TableCell, (p, _) =>
        {
            var top = p.Y >= TableHalfHeight - TableTop;
            var leg = MathF.Abs(p.X) >= TableHalfWidth - TableLeg - 0.04f && MathF.Abs(p.X) <= TableHalfWidth - 0.04f
                && MathF.Abs(p.Z) >= TableHalfWidth - TableLeg - 0.04f && MathF.Abs(p.Z) <= TableHalfWidth - 0.04f; // 4 本の脚（天板の縁から 4 cm 内側）
            return top || leg ? BoxerAnatomy.Wood : (byte)0;
        });

    private static VoxelGrid Plate() =>
        new(BoxerAnatomy.Palette, new Vector3(PlateRadius, PlateHalfHeight, PlateRadius), PlateCell, (p, _) =>
        {
            var r = MathF.Sqrt((p.X * p.X) + (p.Z * p.Z));
            if (r > PlateRadius)
            {
                return 0;
            }

            var floor = p.Y <= -PlateHalfHeight + PlateCell; // 底 1 セル
            var rim = r >= PlateRimFrom; // 縁は高さいっぱい
            return floor || rim ? BoxerAnatomy.Ceramic : (byte)0;
        });

    private static VoxelGrid Cup() =>
        new(BoxerAnatomy.Palette, new Vector3(CupHalfLength, CupRadius, CupRadius), CupCell, (p, _) =>
        {
            var r = MathF.Sqrt((p.Y * p.Y) + (p.Z * p.Z));
            if (r > CupRadius)
            {
                return 0;
            }

            var bottom = p.X >= CupHalfLength - CupWall; // 閉じた底
            return bottom || r >= CupRadius - CupWall ? BoxerAnatomy.Ceramic : (byte)0;
        });

    private static VoxelGrid Tray() =>
        new(BoxerAnatomy.Palette, new Vector3(TrayHalfLength, TrayHalfHeight, TrayHalfDepth), TrayCell, (p, _) =>
        {
            var bottom = p.Y <= -TrayHalfHeight + TrayBottom;
            var rim = MathF.Abs(p.X) >= TrayHalfLength - TrayRim || MathF.Abs(p.Z) >= TrayHalfDepth - TrayRim;
            return bottom || rim ? BoxerAnatomy.Wood : (byte)0;
        });
}
