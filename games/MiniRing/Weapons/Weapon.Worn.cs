using System.Numerics;
using Aigis.Foundation.Voxels;
using MiniRing.Voxels;

namespace MiniRing.Weapons;

/// <summary>手にはめる物の形（グローブ・籠手など）。静的な値は互いに順に読むので、このファイルの中でこの順に置く（C# は partial をまたぐ初期化の順を決めない）。</summary>
public sealed partial class Weapon
{
    // ── ボクシンググローブ（本物の形で。形の目標は docs/plans/glove_refs/ のピクセル画: 正面・横・上）。
    // 大きさは前の球（半径 68 mm = 幅 135 mm）に合わせる: 大きいと構えが互いに触れて、すぐ組み合って崩れる（2026-11-19 の動画）。
    // 中に手の格子は持たない（近道: docs/DEBT.md「手の物性を木の値で代用」の「グローブは手のモデルを持たない」）。拳の代わりに、前の球と同じ
    // 骨の芯（密な材質。質量と、詰め物の奥の硬い面）を本体の中に置く。手の格子を入れると、手（約 170 mm）が入る大きさにするしかなく、
    // 前の球の約 2 倍の大きさ・質量になって、体の物理が広く変わった（前の版 56〜58 の作り直しの記録）。
    // 座標は「グローブの座標」: 原点は芯の少し後ろ（手首は GloveWristAt、芯の中心から素手の拳の半分だけ後ろ）、+X が拳を突き出す向き、+Y が手の甲、Z が幅。
    private const float GloveCell = 0.01126f;          // 11 mm のセル（前の球と同じ。5.6 mm は接触が重すぎた）。4 mm × 2.8169 = 0.011268 より少し小さく: X のセル数 15.5 が丸めで 16 のまま残るように
    private const float GloveFront = 0.06761f;         // 打つ面: 手首の 68 mm 前（前の球の中心から前の面までと同じ）
    private const float GloveBodyBack = -0.03944f;     // 本体の後ろの端（ここから後ろはカフ）。本体の長さ 107 mm
    private const float GloveBodyHalfY = 0.06197f;     // 本体の高さの半分（ピクセル画の高さ 13 マス : 幅 14 マス ≒ 0.93）
    private const float GloveBodyHalfZ = 0.06197f;     // 本体の幅の半分（親指の袋まで入れて幅 130〜135 mm = 前の球の直径 135 mm）
    private const float GloveHalfZ = 0.06901f;        // 親指の袋まで入れた幅の半分
    private const float GloveLeather = 0.01268f;      // 革の厚さ（セル 1.1 個ぶん: セルちょうどだと、セルの中心が境に乗って詰め物が表に出る）
    private const float GloveRoundness = 2.6f;       // 超楕円体の指数（2 = 楕円体、大きいほど角ばった箱）。拳の正面・上の輪郭がほぼ丸い角の四角
    private const float GloveCuffInner = 0.04648f;    // カフの内半径（前腕の箱の太さの半分 45 mm のすぐ外）
    private const float GloveCuffOuter = 0.05775f;    // カフの外半径（壁 11 mm = セル 1 個）
    private const float GloveCuffLength = 0.05634f;     // カフの長さ（本体の後ろの端から後ろへ。ピクセル画のカフ 7 マスを縮めた）
    private const float GloveBandWidth = 0.01127f;     // カフの後ろの縁の白い帯
    private const float GloveBlend = 0.01408f;         // 本体とカフ・親指の袋のつなぎ目をなめらかにする幅
    private static readonly Vector3 GloveThumbCenter = new(0.008451f, -0.03803f, -0.04648f); // 親指の袋（拳の下・横、人さし指の側。先は拳頭の横へ付く）
    private static readonly Vector3 GloveThumbHalf = new(0.03803f, 0.02113f, 0.02254f);
    private static readonly Vector3 GloveCoreCenter = new(-0.005634f, 0f, 0f);             // 骨の芯（拳の代わり）。前の球の芯は半径 34 mm
    private static readonly Vector3 GloveCoreHalf = new(0.02817f, 0.02817f, 0.0338f);

    /// <summary>
    /// 手首（腕の先が手を握る点）のグローブの座標の X。芯（拳の代わり）の中心が、素手の拳の真ん中（手首から正拳の拳頭の前の面
    /// <see cref="HandSkeleton.SeikenTip"/> までの中点）に来る所。2026-11-28（体の版 108）まで手首は原点（芯の 6 mm 後ろ）で、グローブの本体が
    /// 手首を挟んで前後に置かれ、拳が素手より約 5 cm 手前にあった（肘→グローブの前の面 0.342 m、素手の拳頭 0.385 m。カフと本体が前腕の先
    /// 9.5 cm を覆い、前腕が短く見えた）。手首は本体の後ろの端より後ろ（カフの空洞の中）にあり、前腕は詰め物に入らない。
    /// </summary>
    private static readonly float GloveWristAt = GloveCoreCenter.X - (0.5f * (HandSkeleton.SeikenTip.X - HandSkeleton.Wrist.X));

    /// <summary>グローブの形（グローブの座標）を囲む箱の、中心と半分の大きさ（セルの端が形の端に乗るよう半セル足す）。</summary>
    private static (Vector3 Center, Vector3 Half) GloveBounds { get; } = BoundsOfGlove();

    private static (Vector3 Center, Vector3 Half) BoundsOfGlove()
    {
        var from = new Vector3(GloveBodyBack - GloveCuffLength, -GloveBodyHalfY, -GloveHalfZ);
        var to = new Vector3(GloveFront, GloveBodyHalfY, GloveHalfZ);
        return ((from + to) * 0.5f, ((to - from) * 0.5f) + new Vector3(0.5f * GloveCell));
    }

    /// <summary>グローブの親指の袋の革の材質（本体の革より濃い色）。</summary>
    private static byte GloveThumbOf(byte leather) => leather == BoxerAnatomy.BlueGlove ? BoxerAnatomy.BlueGloveThumb : BoxerAnatomy.RedGloveThumb;

    private static float GloveSmoothMin(float a, float b, float k)
    {
        var h = MathF.Max(k - MathF.Abs(a - b), 0f) / k;
        return MathF.Min(a, b) - (h * h * k * 0.25f);
    }

    private static float GloveBody(Vector3 p)
    {
        var center = new Vector3(0.5f * (GloveFront + GloveBodyBack), 0f, 0f);
        var half = new Vector3(0.5f * (GloveFront - GloveBodyBack), GloveBodyHalfY, GloveBodyHalfZ);
        var u = Vector3.Abs((p - center) / half);
        var f = MathF.Pow(MathF.Pow(u.X, GloveRoundness) + MathF.Pow(u.Y, GloveRoundness) + MathF.Pow(u.Z, GloveRoundness), 1f / GloveRoundness);
        return (f - 1f) * MathF.Min(half.X, MathF.Min(half.Y, half.Z));
    }

    private static float GloveThumb(Vector3 p)
    {
        var u = (p - GloveThumbCenter) / GloveThumbHalf;
        return (u.Length() - 1f) * MathF.Min(GloveThumbHalf.X, MathF.Min(GloveThumbHalf.Y, GloveThumbHalf.Z));
    }

    private static float GloveRadial(Vector3 p) => MathF.Sqrt((p.Y * p.Y) + (p.Z * p.Z));

    /// <summary>カフの筒（外半径。後ろの端と、本体へ入る前の端で切る）。</summary>
    private static float GloveCuff(Vector3 p)
        => MathF.Max(GloveRadial(p) - GloveCuffOuter, MathF.Max(GloveBodyBack - GloveCuffLength - p.X, p.X - (GloveBodyBack + GloveCuffLength)));

    /// <summary>
    /// グローブ（グローブの座標）。外形（本体・カフ・親指の袋の滑らかな最小値）の内側を満たす: 外側 <see cref="GloveLeather"/> は革
    /// （親指の袋の出っ張りは濃い色）、その内は詰め物、芯は骨（拳の代わり）。カフは壁全体が革で、前腕が通る空洞を残す。
    /// 後ろの縁に白い帯、上に白い紐の目、親指の袋のまわりに白い縫い目。詰め物は前の面でいちばん厚い（前から芯まで 45 mm、甲・掌は 34 mm）。
    /// </summary>
    private static byte GloveAt(Vector3 p, byte leather)
    {
        var body = GloveBody(p);
        var s = GloveSmoothMin(GloveSmoothMin(body, GloveCuff(p), GloveBlend), GloveThumb(p), GloveBlend);
        if (s > 0f || (GloveRadial(p) < GloveCuffInner && p.X < GloveBodyBack))
        {
            return 0; // 外、または前腕が通る空洞
        }

        if (p.X < GloveBodyBack - GloveCuffLength + GloveBandWidth)
        {
            return BoxerAnatomy.GloveTrim; // カフの後ろの縁の帯
        }

        var inCuff = p.X < GloveBodyBack;
        if (inCuff && p.Y > GloveCuffOuter - 0.0169f && MathF.Abs(p.Z) < 0.01127f
            && (int)MathF.Floor((p.X - (GloveBodyBack - GloveCuffLength)) / 0.02254f) % 2 == 0 && p.X < GloveBodyBack - 0.008451f)
        {
            return BoxerAnatomy.GloveTrim; // 紐の目（カフの上、11 mm おき）
        }

        var thumb = GloveThumb(p);
        if (s > -GloveLeather)
        {
            // 親指の袋のまわりの縫い目（袋の面が本体の面と交わる線）と、袋の外側の濃い革。
            if (!inCuff && MathF.Abs(thumb) < 0.005634f && body < 0.002817f && body > -0.008451f)
            {
                return BoxerAnatomy.GloveTrim;
            }

            return !inCuff && thumb <= 0f ? GloveThumbOf(leather) : leather;
        }

        if (inCuff)
        {
            return leather;
        }

        var c = (p - GloveCoreCenter) / GloveCoreHalf;
        return c.LengthSquared() <= 1f ? BoxerAnatomy.Bone : BoxerAnatomy.Padding;
    }

    /// <summary>ボクシンググローブ（<see cref="GloveAt"/>。手の格子は持たない）。</summary>
    public static VoxelGrid Glove(byte leather)
    {
        var (center, half) = GloveBounds;
        return new VoxelGrid(BoxerAnatomy.Palette, half, GloveCell, (p, _) => GloveAt(p + center, leather));
    }

    // ── 手にはめる物（グローブ以外）。形は「手の座標」で書く: 原点は手の格子の中心（掌の真ん中。HandSkeleton と同じ座標）、+X は拳を突き出す向き、
    // Z は拳頭の並ぶ向き（親指の側から小指の側）、Y は手の甲と掌を結ぶ向き。中の手は素手と同じ手のモデル（HandSkeleton・BareHandState）で、
    // 物の格子（5.6 mm、刃の薄いカタールは 3.5 mm）とは別の格子として、同じ剛体に重ねる（AddHand）。物のセルは手のセルを避けて置く（二重に固くならない）。
    // 物の寸法は、中の手の寸法（手の格子から測る）を基準にして書く: 手が大きくなれば物もそれに合わせて大きくなる。
    // 手は人よりおよそ 1.4 倍大きい（人の拳の幅 9 cm → 拳の幅 11〜14 cm。人形の単位で拳を大きくした手の換算）。物の太さ・長さは、人の物を
    // 人形の単位の縮尺（およそ 0.5 倍）にして手の寸法に対する比で決めた値の換算。

    /// <summary>素手の拳の半径 [m]（グローブの半径 6.8 cm × 0.55。<see cref="CoverRadiusOf"/> の素手の拳の広がりの目安。形は <see cref="HandSkeleton"/> が決める）。</summary>
    private const float FistRadius = 0.03662f;

    /// <summary>メリケンサック・籠手・トンファー・盾のセル [m]（5.6 mm: メリケンサックの突起が 1〜2 セルで形になる大きさ）。</summary>
    private const float WornCell = 0.005634f;

    /// <summary>カタールのセル [m]（刃の薄さを形で表すため、剣と同じ 3.5 mm）。</summary>
    private const float KatarCell = 0.003521f;

    /// <summary>指のピッチ [m]（指 1 本の幅 = 2 セル。<see cref="HandSkeleton"/> の指は横に 2 セルおき）。</summary>
    private const float FingerPitch = 0.02817f;

    // メリケンサック（人の: 幅 9 cm、前の棒の高さ 1.3 cm・厚さ 1.2 cm → 手の寸法に対する比）。素手の正拳のまま、拳頭の前の面に棒が接する。
    private const float DusterBar = 0.01127f;         // 前の棒の厚さ（X）
    private const float DusterBarMargin = 0.005634f;   // 棒が拳頭の列の高さの外へ広がる分
    private const float DusterBoss = 0.01127f;        // 拳頭ごとの突起の半径（前の棒から前へ出る）
    private const float DusterEndPlate = 0.008451f;    // 両端の板の厚さ（Z）
    private const float DusterEndGap = 0.002817f;      // 両端の板と拳の幅の間
    private const float DusterEndBack = 0.01408f;     // 両端の板の後ろの端（X。指の付け根の少し手前）

    // カタール（人の: 刃 25 cm・根元の幅 5 cm、枠 15 cm → 刃の長さは今まで通り 20 cm（人形の単位の 7 cm の換算）、根元の幅は手の幅に対する人の比 0.58 × 手の半分）。
    // 手は横木（握り棒）を握り（GripPose）、枠の面は握り棒の高さ（HandSkeleton.GripCenter.Y）。
    private const float KatarGripRadius = 0.01127f;      // 握る横木の半径（直径 23 mm）。手のセルの面の半対角より大きくし、軸の周りのセルを空ける
    private const float KatarBladeGap = 0.0169f;        // 拳頭の前の面から刃の根元まで
    private const float KatarBladeLength = 0.1972f;      // 刃の根元から切っ先まで
    private const float KatarBladeHalfWidth = 0.04085f; // 刃の根元の幅の半分（Z）
    private const float KatarPoint = 0.05634f;            // 切っ先: 最後の 5.6 cm で 0 へ尖る
    private const float KatarSpine = 0.008451f;           // 鎬の厚さ（Y）
    private const float KatarBarGap = 0.005634f;          // 手の幅の外から、両脇の棒の内の面まで
    private const float KatarBarThick = 0.007042f;       // 枠の棒の太さ
    private const float KatarBarBack = 0.06761f;         // 両脇の棒の後ろの端（腕の先の握る所から後ろ。前腕に沿う）

    // 籠手（人の: 板 2 mm 前後の鋼を拳の上に、その下に詰め物 → 手の表面から 5.6 mm の詰め物、その外 7 mm の鉄・革の殻）。
    // 殻は手の形に沿う（手のセルからの距離で決める）。
    private const float GauntletPadding = 0.005634f;     // 詰め物の厚さ（手の外の面から）
    private const float GauntletShell = 0.007042f;      // 鉄の板・革の厚さ
    private const float GauntletPlateFrom = 0f;       // 鉄の板が覆う所（手の座標の X がこれより前: 拳頭・指・甲の前半。それより後ろは革）
    private const float GauntletCuffLength = 0.04789f;  // 手首の鉄の輪の長さ
    private const float GauntletCuffBack = 0.0507f;    // 輪の後ろの端（腕の先の握る所から後ろ）
    private const float ForearmOuter = 0.04789f;         // 前腕の箱（太さ 90 mm）の外の面（半幅 45 mm + 2.8 mm）。籠手の輪・トンファーの棒はこの外に置く
    private const float GauntletCuffInner = ForearmOuter;   // 輪の内の半径（前腕の箱の太さ 90 mm の外）
    private const float GauntletCuffOuter = 0.05493f;  // 輪の外の半径

    // トンファー（人の: 全長 50 cm 前後・握りの柄 12 cm 前後・棒の太さ 3 cm 前後）。棒は手の外側（Z の正の側）に前腕と平行に置き、
    // 後ろの端は肘を少し越える。前の端は拳の前へ。握りの柄は手が握る（GripPose）。
    private const float TonfaStickRadius = 0.02254f;    // 棒の半径（直径 45 mm = 手の幅 14 cm に対する人の比 0.33）
    private const float TonfaStickGap = 0.002817f;       // 手の幅の外から棒の内の面まで
    private const float TonfaStickLift = 0.0169f;      // 棒の中心の高さ: 握る柄の軸より甲の側へ（柄と棒が重なって一つにつながる）
    private const float TonfaHandleRadius = 0.01127f;   // 握りの柄の半径（直径 23 mm。手のセルの対角の半分より太く）
    private const float TonfaBack = 0.3099f;            // 棒の後ろの端（腕の先の握る所から後ろ。肘を少し越える）
    private const float TonfaFrontBeyond = 0.04789f;    // 棒の前の端（拳の前の面から前へ）

    // 盾（人の: 丸盾の直径 60 cm・板の厚さ 1.5 cm 前後 → 直径 45 cm・板の厚さ 11 mm（人形の単位の 16 cm・4 mm の換算））。椀（ボス）は手の形に沿う殻（手のセルからの
    // 距離）で前半分を覆い、板は手の中心の面（X が ±板の厚さ）に広がる。手は鉄の握り棒を握る（GripPose）。
    private const float ShieldRadius = 0.2254f;         // 板の半径（直径 45 cm）
    private const float ShieldPlateHalf = 0.005634f;     // 板の厚さの半分（厚さ 11 mm）
    private const float ShieldRim = 0.005634f;           // 縁を巻く鉄の輪の幅（1 セル）
    private const float ShieldBossClear = 0.01127f;     // 椀の内側と手の間の隙間
    private const float ShieldBossShell = 0.008451f;     // 椀の殻の厚さ（1.5 セル: 1 セルだと曲面で穴が開く）
    private const float ShieldGripRadius = 0.01127f;    // 握り棒の半径（直径 23 mm。手のセルの対角の半分より太く）

    /// <summary>手にはめる物の中の手: 手の姿勢と、握る棒（素手の正拳なら null）。</summary>
    private readonly record struct WornHandSpec(HandPose Pose, Func<Vector3, bool>? Held);

    private static WornHandSpec? WornHandOf(WeaponKind kind) => kind switch
    {
        WeaponKind.KnuckleDuster or WeaponKind.Gauntlet => new WornHandSpec(HandSkeleton.PoseOf(HandShape.Seiken), null),
        WeaponKind.Katar => new WornHandSpec(HandSkeleton.GripPose, HandSkeleton.HeldBar(KatarGripRadius)),
        WeaponKind.Tonfa => new WornHandSpec(HandSkeleton.GripPose, HandSkeleton.HeldBar(TonfaHandleRadius)),
        WeaponKind.Shield => new WornHandSpec(HandSkeleton.GripPose, HandSkeleton.HeldBar(ShieldGripRadius)),
        _ => null,
    };

    /// <summary>
    /// 手にはめる物の中の手を、手の座標のまま測る鋳型（傷の無い手の格子。物の形を手の寸法・手の形に合わせて書くための物差し）。
    /// </summary>
    private sealed class HandTemplate
    {
        private readonly VoxelGrid _grid;

        public HandTemplate(WornHandSpec spec)
        {
            Held = spec.Held;
            _ = new BareHandState().Placed(spec.Pose, out _grid, spec.Held);
            var bounds = _grid.OccupiedBounds()!.Value;
            Min = bounds.Center - bounds.HalfExtents;
            Max = bounds.Center + bounds.HalfExtents;
            // 最も前の層（拳頭の前の面）の高さの範囲。
            var front = float.MinValue;
            for (var i = 0; i < _grid.CellCount; i++)
            {
                if (_grid.MaterialAt(i) != 0)
                {
                    var (x, y, z) = _grid.Coordinates(i);
                    front = MathF.Max(front, _grid.CellCenter(x, y, z).X);
                }
            }

            float low = float.MaxValue, high = float.MinValue;
            for (var i = 0; i < _grid.CellCount; i++)
            {
                if (_grid.MaterialAt(i) != 0)
                {
                    var (x, y, z) = _grid.Coordinates(i);
                    var c = _grid.CellCenter(x, y, z);
                    if (c.X >= front - (0.5f * HandSkeleton.Cell))
                    {
                        low = MathF.Min(low, c.Y - (0.5f * HandSkeleton.Cell));
                        high = MathF.Max(high, c.Y + (0.5f * HandSkeleton.Cell));
                    }
                }
            }

            FrontLow = low;
            FrontHigh = high;
        }

        /// <summary>握る棒（素手の正拳なら null）。</summary>
        public Func<Vector3, bool>? Held { get; }

        /// <summary>手のセルを囲む箱（手の座標の最小・最大の面）。</summary>
        public Vector3 Min { get; }

        public Vector3 Max { get; }

        /// <summary>最も前の層（拳頭の前の面）の、高さ（Y）の下端と上端。</summary>
        public float FrontLow { get; }

        public float FrontHigh { get; }

        public float FrontMiddle => 0.5f * (FrontLow + FrontHigh);

        /// <summary>手の幅の半分（Z の大きい方の端）。</summary>
        public float HalfZ => MathF.Max(-Min.Z, Max.Z);

        public bool Occupies(Vector3 p) => _grid.FilledCellAt(p) >= 0;

        /// <summary>点 <paramref name="p"/> から、手のセルの箱までの最短距離 [m]（手の中は 0。2 セルより遠い所は 1 m）。</summary>
        public float Distance(Vector3 p)
        {
            const float Reach = 0.03099f;
            if (p.X < Min.X - Reach || p.Y < Min.Y - Reach || p.Z < Min.Z - Reach || p.X > Max.X + Reach || p.Y > Max.Y + Reach || p.Z > Max.Z + Reach)
            {
                return 1f;
            }

            var f = (p + _grid.HalfExtents) / _grid.CellSize;
            var (cx, cy, cz) = ((int)MathF.Floor(f.X), (int)MathF.Floor(f.Y), (int)MathF.Floor(f.Z));
            var best = 1f;
            var half = _grid.CellSize * 0.5f;
            for (var dz = -2; dz <= 2; dz++)
            {
                for (var dy = -2; dy <= 2; dy++)
                {
                    for (var dx = -2; dx <= 2; dx++)
                    {
                        var (x, y, z) = (cx + dx, cy + dy, cz + dz);
                        if (x < 0 || y < 0 || z < 0 || x >= _grid.Dimensions.X || y >= _grid.Dimensions.Y || z >= _grid.Dimensions.Z || _grid.MaterialAt(_grid.Index(x, y, z)) == 0)
                        {
                            continue;
                        }

                        var gap = Vector3.Max(Vector3.Abs(p - _grid.CellCenter(x, y, z)) - half, Vector3.Zero);
                        best = MathF.Min(best, gap.Length());
                    }
                }
            }

            return best;
        }
    }

    private static readonly Lazy<HandTemplate?>[] HandTemplates =
        Enum.GetValues<WeaponKind>().Select(k => new Lazy<HandTemplate?>(() => WornHandOf(k) is { } spec ? new HandTemplate(spec) : null)).ToArray();

    private static HandTemplate TemplateOf(WeaponKind kind)
        => HandTemplates[(int)kind].Value ?? throw new ArgumentException($"{kind} は手を中に持つ手にはめる物ではありません。", nameof(kind));

    /// <summary>
    /// その物が手の前に広げる面の半径 [m]（腕の軸に直角な面の、手の中心から見える最大の広がり）。守りの目安: 盾の大きさ。
    /// 手にはめる物は形の箱の Y・Z の広がり、グローブはその球の半径。武器は握りから離れた面を持たないので 0。
    /// </summary>
    public static float CoverRadiusOf(WeaponKind kind) => kind switch
    {
        WeaponKind.Glove => MathF.Max(GloveBodyHalfY, GloveHalfZ),
        WeaponKind.Fist => FistRadius,
        WeaponKind.KnuckleDuster or WeaponKind.Katar or WeaponKind.Gauntlet or WeaponKind.Tonfa or WeaponKind.Shield
            => MathF.Max(WornBoundsOf(kind).Half.Y, WornBoundsOf(kind).Half.Z),
        _ => 0f,
    };

    /// <summary>手にはめる物の形（物の格子）を囲む箱（手の座標）の中心と半分の大きさ。</summary>
    private static (Vector3 Center, Vector3 Half) WornBoundsOf(WeaponKind kind, bool mirrored = false)
    {
        var t = TemplateOf(kind);
        var (from, to) = kind switch
        {
            WeaponKind.KnuckleDuster => (
                new Vector3(DusterEndBack, t.FrontLow - DusterBarMargin, -(t.HalfZ + DusterEndGap + DusterEndPlate)),
                new Vector3(t.Max.X + DusterBar + DusterBoss, t.FrontHigh + DusterBarMargin, t.HalfZ + DusterEndGap + DusterEndPlate)),
            WeaponKind.Katar => (
                new Vector3(HandSkeleton.Wrist.X - KatarBarBack, HandSkeleton.GripCenter.Y - KatarGripRadius, -(t.HalfZ + KatarBarGap + KatarBarThick)),
                new Vector3(t.Max.X + KatarBladeGap + KatarBladeLength, HandSkeleton.GripCenter.Y + KatarGripRadius, t.HalfZ + KatarBarGap + KatarBarThick)),
            WeaponKind.Gauntlet => (
                new Vector3(HandSkeleton.Wrist.X - GauntletCuffBack, MathF.Min(t.Min.Y - GauntletPadding - GauntletShell, HandSkeleton.Wrist.Y - GauntletCuffOuter), t.Min.Z - GauntletPadding - GauntletShell),
                new Vector3(t.Max.X + GauntletPadding + GauntletShell, MathF.Max(t.Max.Y + GauntletPadding + GauntletShell, HandSkeleton.Wrist.Y + GauntletCuffOuter), t.Max.Z + GauntletPadding + GauntletShell)),
            WeaponKind.Tonfa => (
                new Vector3(HandSkeleton.Wrist.X - TonfaBack, MathF.Min(StickY - TonfaStickRadius, HandSkeleton.GripCenter.Y - TonfaHandleRadius), t.Min.Z - TonfaStickGap),
                new Vector3(t.Max.X + TonfaFrontBeyond, MathF.Max(StickY + TonfaStickRadius, HandSkeleton.GripCenter.Y + TonfaHandleRadius), StickZ(t) + TonfaStickRadius)),
            WeaponKind.Shield => (
                new Vector3(-ShieldPlateHalf, PlateY(t) - ShieldRadius, -ShieldRadius),
                new Vector3(t.Max.X + ShieldBossClear + ShieldBossShell, PlateY(t) + ShieldRadius, ShieldRadius)),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "手の座標で書く手にはめる物ではありません。"),
        };
        // 端のセルの中心が形の端に乗るよう、半セル広げる。
        var pad = new Vector3(0.5f * (kind == WeaponKind.Katar ? KatarCell : WornCell));
        var center = (from + to) * 0.5f;
        return (mirrored ? center with { Z = -center.Z } : center, ((to - from) * 0.5f) + pad);
    }

    private static float StickY => HandSkeleton.GripCenter.Y + TonfaStickLift;

    /// <summary>棒の中心の横（Z）。手が前腕より狭い（実寸化: 掌幅 84 mm は前腕 90 mm より狭い）と、手の幅の外では棒が前腕の箱に食い込むので、前腕の外の面を基準にする。</summary>
    private static float StickZ(HandTemplate t) => MathF.Max(t.Max.Z, ForearmOuter) + TonfaStickGap + TonfaStickRadius;

    /// <summary>盾の板の中心の高さ（手の高さの真ん中）。</summary>
    private static float PlateY(HandTemplate t) => 0.5f * (t.Min.Y + t.Max.Y);

    /// <summary>手にはめる物の打つ所（手の座標）。<see cref="TipOf"/> はこれを物の格子の座標へ直す。</summary>
    private static Vector3 WornTipInHand(WeaponKind kind)
    {
        var t = TemplateOf(kind);
        return kind switch
        {
            WeaponKind.KnuckleDuster => new Vector3(t.Max.X + DusterBar + DusterBoss, t.FrontMiddle, -0.5f * FingerPitch), // 中指の拳頭の突起の先
            WeaponKind.Katar => new Vector3(t.Max.X + KatarBladeGap + KatarBladeLength, HandSkeleton.GripCenter.Y, 0f),
            WeaponKind.Gauntlet => new Vector3(t.Max.X + GauntletPadding + GauntletShell, t.FrontMiddle, 0f),
            WeaponKind.Tonfa => new Vector3(t.Max.X + TonfaFrontBeyond, StickY, StickZ(t)), // 棒の前の端の先
            WeaponKind.Shield => new Vector3(t.Max.X + ShieldBossClear + ShieldBossShell, t.FrontMiddle, 0f), // 椀（ボス）の頂き（盾で押す・打つ所）
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "手の座標で書く手にはめる物ではありません。"),
        };
    }

    /// <summary>物の格子の中での、中の手の格子の中心（手の座標の原点が、物の格子のローカルのどこか）。</summary>
    private static Vector3 HandCenterLocal(WeaponKind kind, bool mirrored) => -WornBoundsOf(kind, mirrored).Center;

    /// <summary>手にはめる物の、手の座標の原点（中の手の格子の中心）の、武器のローカルでの位置。物のセルを手の座標で読むときの基準。</summary>
    internal static Vector3 HandOriginOf(WeaponKind kind, bool mirrored = false) => HandCenterLocal(kind, mirrored);

    private static VoxelGrid Worn(WeaponKind kind, float cell, Func<Vector3, byte> fill, bool mirrored = false)
    {
        var (center, half) = WornBoundsOf(kind, mirrored);
        var hand = TemplateOf(kind);
        return new VoxelGrid(BoxerAnatomy.Palette, half, cell, (p, _) =>
        {
            var f = p + center;
            // 手のセルの所は手の格子が持つ（物のセルを重ねない）。
            return hand.Occupies(f) ? (byte)0 : fill(mirrored ? f with { Z = -f.Z } : f);
        });
    }

    /// <summary>
    /// メリケンサック: 素手の正拳の拳頭の前の面に接する鉄の棒（幅は拳の幅 + 両端の板）と、拳頭ごとの 4 つの丸い突起。棒の両端の板が拳の脇を
    /// 後ろへ回り込む。
    /// </summary>
    private static byte KnuckleDusterAt(Vector3 p)
    {
        var t = TemplateOf(WeaponKind.KnuckleDuster);
        var across = MathF.Abs(p.Z);
        var width = t.HalfZ + DusterEndGap + DusterEndPlate;
        var front = t.Max.X;
        var inBar = p.Y >= t.FrontLow - DusterBarMargin && p.Y <= t.FrontHigh + DusterBarMargin;
        // 前の棒。
        if (inBar && p.X >= front && p.X <= front + DusterBar && across <= width)
        {
            return BoxerAnatomy.Iron;
        }

        // 拳頭の前の 4 つの突起（拳頭の間隔は指のピッチ）。
        for (var k = 0; k < 4; k++)
        {
            var z = (k - 1.5f) * FingerPitch;
            if (p.X >= front && Vector3.Distance(p, new Vector3(front + DusterBar, t.FrontMiddle, z)) <= DusterBoss)
            {
                return BoxerAnatomy.Iron;
            }
        }

        // 両端の板（前の棒から後ろへ、拳の脇を回る）。
        return inBar && across >= width - DusterEndPlate && across <= width && p.X >= DusterEndBack && p.X <= front + DusterBar ? BoxerAnatomy.Iron : (byte)0;
    }

    /// <summary>
    /// カタール: 手が握る横木（Z に沿う鉄の棒）、手の両脇から前腕へ沿う 2 本の棒、手の前の横木（刃の根元）、そこから +X へまっすぐ
    /// 伸びる刃。枠・刃は握り棒の高さの面にある。刃の幅（Z）は根元の <see cref="KatarBladeHalfWidth"/> から、切っ先の手前 <see cref="KatarPoint"/> までに半分へ細り、そこから 0 へ
    /// 尖る。断面は剣と同じ菱形（中央の鎬で <see cref="KatarSpine"/>、刃先へ薄く、最も薄い所で 1 セル）。
    /// </summary>
    private static byte KatarAt(Vector3 p)
    {
        var t = TemplateOf(WeaponKind.Katar);
        var bladeFrom = t.Max.X + KatarBladeGap;
        var tip = bladeFrom + KatarBladeLength;
        var barZ = t.HalfZ + KatarBarGap;
        var level = p.Y - HandSkeleton.GripCenter.Y;
        var across = MathF.Abs(p.Z);
        if (p.X > bladeFrom)
        {
            var toTip = tip - p.X;
            var along = (p.X - bladeFrom) / (KatarBladeLength - KatarPoint);
            var width = toTip >= KatarPoint
                ? KatarBladeHalfWidth * (1f - (0.5f * along))
                : 0.5f * KatarBladeHalfWidth * MathF.Max(0f, toTip / KatarPoint);
            if (across > width)
            {
                return 0;
            }

            var thickness = KatarSpine * (1f - (across / MathF.Max(width, 1e-6f)));
            return MathF.Abs(level) <= MathF.Max(0.5f * thickness, 0.5f * KatarCell) ? BoxerAnatomy.Iron : (byte)0;
        }

        var inFrame = MathF.Abs(level) <= KatarBarThick * 0.6f;
        // 手の前の横木（刃の根元）。
        if (inFrame && p.X >= bladeFrom - (2f * KatarBarThick) && across <= barZ + KatarBarThick)
        {
            return BoxerAnatomy.Iron;
        }

        // 手の両脇の棒。
        if (inFrame && across >= barZ && across <= barZ + KatarBarThick && p.X >= HandSkeleton.Wrist.X - KatarBarBack)
        {
            return BoxerAnatomy.Iron;
        }

        // 手が握る横木（手の中を Z に沿って通り、両脇の棒へつながる）。
        return t.Held!(p) && across <= barZ + KatarBarThick ? BoxerAnatomy.Iron : (byte)0;
    }

    /// <summary>
    /// トンファー: 手が握る横の柄（Z に沿い、手の外側の棒へつながる）と、その端から前腕に沿って X に伸びる木の丸い棒
    /// （後ろは肘を少し越え、前は拳の少し前へ出る。両端は丸める）。木の材質は棍棒・棒と同じ。
    /// </summary>
    private static byte TonfaAt(Vector3 p)
    {
        var t = TemplateOf(WeaponKind.Tonfa);
        var stickZ = StickZ(t);
        var back = HandSkeleton.Wrist.X - TonfaBack;
        var front = t.Max.X + TonfaFrontBeyond;
        var dz = p.Z - stickZ;
        var radial = MathF.Sqrt(((p.Y - StickY) * (p.Y - StickY)) + (dz * dz));
        if (p.X >= back && p.X <= front && radial <= TonfaStickRadius)
        {
            // 両端は半球に丸める（角が立つと、受けのたびに端のセルだけが削れる）。
            var overFront = p.X - (front - TonfaStickRadius);
            var overBack = (back + TonfaStickRadius) - p.X;
            var over = MathF.Max(overFront, overBack);
            if (over <= 0f || (radial * radial) + (over * over) <= TonfaStickRadius * TonfaStickRadius)
            {
                return BoxerAnatomy.Wood;
            }
        }

        return p.Z >= t.Min.Z - TonfaStickGap && p.Z <= stickZ && t.Held!(p) ? BoxerAnatomy.Wood : (byte)0;
    }

    /// <summary>
    /// 盾: 手が握る鉄の握り棒（Z に沿う）、手の前半分を覆う鉄の椀（ボス: 手のセルから <see cref="ShieldBossClear"/> 離れた、厚さ
    /// <see cref="ShieldBossShell"/> の殻。手の形に沿う）、手の中心の面（X が ±<see cref="ShieldPlateHalf"/>）に広がる丸い木の板（椀の外から <see cref="ShieldRadius"/> まで）、
    /// 板の縁を巻く鉄の輪。板は椀の中に穴を開けてあり、腕は後ろから椀の中へ入って握りを握る。
    /// </summary>
    private static byte ShieldAt(Vector3 p)
    {
        var t = TemplateOf(WeaponKind.Shield);
        var radial = MathF.Sqrt(((p.Y - PlateY(t)) * (p.Y - PlateY(t))) + (p.Z * p.Z));
        // 握り棒（手が握る。椀の殻の両端へつながる）。
        if (MathF.Abs(p.Z) <= t.HalfZ + ShieldBossClear + (0.5f * ShieldBossShell) && t.Held!(p))
        {
            return BoxerAnatomy.Iron;
        }

        var inPlate = MathF.Abs(p.X) <= ShieldPlateHalf && radial <= ShieldRadius;
        if (!inPlate && p.X < -ShieldPlateHalf)
        {
            return 0;
        }

        var d = t.Distance(p);
        // 椀（前の半球の殻）。
        if (p.X >= -ShieldPlateHalf && d > ShieldBossClear && d <= ShieldBossClear + ShieldBossShell)
        {
            return BoxerAnatomy.Iron;
        }

        // 板と縁の輪（手の中心の面の薄い層。椀の内側は穴）。
        return inPlate && d > ShieldBossClear ? radial >= ShieldRadius - ShieldRim ? BoxerAnatomy.Iron : BoxerAnatomy.Wood : (byte)0;
    }

    /// <summary>
    /// 籠手: 素手の正拳の上に詰め物（手の外の面から <see cref="GauntletPadding"/>）、その上の殻（厚さ <see cref="GauntletShell"/>）は、手の前の側
    /// （X が <see cref="GauntletPlateFrom"/> より前: 拳頭・指・甲の前半）が鉄の板、後ろ（掌の付け根・手首の側）が革。手首に鉄の輪。殻は手の形に沿う。
    /// </summary>
    private static byte GauntletAt(Vector3 p, byte leather)
    {
        var ring = MathF.Sqrt(((p.Y - HandSkeleton.Wrist.Y) * (p.Y - HandSkeleton.Wrist.Y)) + (p.Z * p.Z));
        var cuffBack = HandSkeleton.Wrist.X - GauntletCuffBack;
        if (p.X >= cuffBack && p.X <= cuffBack + GauntletCuffLength && ring >= GauntletCuffInner && ring <= GauntletCuffOuter)
        {
            return BoxerAnatomy.Iron;
        }

        var d = TemplateOf(WeaponKind.Gauntlet).Distance(p);
        if (d <= GauntletPadding)
        {
            return BoxerAnatomy.Padding;
        }

        return d <= GauntletPadding + GauntletShell ? p.X >= GauntletPlateFrom ? BoxerAnatomy.Iron : leather : (byte)0;
    }
}
