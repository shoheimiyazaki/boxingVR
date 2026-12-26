using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels;
using MiniRing.Voxels;

namespace MiniRing.Weapons;

/// <summary>握る武器の形（剣・こん棒・棒・刀・ロングソード…）: 寸法とボクセルの組み立て。</summary>
public sealed partial class Weapon
{
    // ── 剣（実物の片手剣ほど: 全長 93 cm。人形の単位（〜2026-11）では実物のおよそ 0.36 倍）。刃の薄さを形で表すため、体より細かい 3.5mm のセル。
    private const float SwordCell = 0.003521f;
    private const float SwordHalfLength = 0.4648f;
    private const float BladeFrom = -0.2817f;
    // 刃の幅と厚さは実物の片手剣（Oakeshott の型 XIV〜XVIII ほど: 元幅 5 cm・先へ 2.5 cm、元の鎬 6.5 mm・先 3 mm、菱形。全体で 1.0〜1.5 kg）の値
    // （2026-11-25、docs/plans/FORM_DECAY_STUDY.md。それまでは幅 5.1 cm のまま細らず、鎬 10.6 mm で 1.97 kg あった）。菱形の断面の面積（幅 × 厚さ × 0.5）を
    // 刀と同じく 1 セルと 3 セルの帯で合わせる（SwordThickBand。3.5 mm のセルでは元でも 1 セル）。
    private const float BladeHalfWidth = 0.02535f;
    private const float BladeTipHalfWidth = 0.0125f;
    private const float BladeSpine = 0.0065f;
    private const float BladeTipSpine = 0.003f;
    private const float PointLength = 0.08451f;
    private const float GuardFrom = -0.2986f;
    private const float GuardHalfWidth = 0.05634f;
    private const float GuardHalfThickness = 0.007042f;
    private const float GripRadius = 0.01127f;
    private const float PommelAt = -0.4479f;
    private const float PommelRadius = 0.0169f;

    /// <summary>
    /// 刃（x が <see cref="BladeFrom"/> から先）: 幅は切っ先の手前 <see cref="PointLength"/> から 0 へ細り、断面は菱形
    /// （中央の鎬で <see cref="BladeSpine"/>、刃先へ向かって薄くなる。刃先の 1/3 は 1 セルの薄さ）。
    /// 鍔は鉄の板、握りは木の丸棒、柄頭は鉄の玉。
    /// </summary>
    private static VoxelGrid Sword()
    {
        var half = new Vector3(SwordHalfLength, GuardHalfWidth, 0.01268f);
        return new VoxelGrid(BoxerAnatomy.Palette, half, SwordCell, (p, _) =>
        {
            if (p.X >= BladeFrom)
            {
                var toPoint = SwordHalfLength - p.X;
                var along = (p.X - BladeFrom) / (SwordHalfLength - BladeFrom);
                var width = (BladeHalfWidth + ((BladeTipHalfWidth - BladeHalfWidth) * along)) * MathF.Min(1f, toPoint / PointLength);
                var across = MathF.Abs(p.Y);
                if (across > width)
                {
                    return 0;
                }

                // 菱形: 断面の面積が実物（幅 × 鎬の厚さ × 0.5）と同じになるよう、鎬の側の帯だけ 3 セル、ほかは 1 セル（中央の列）。
                var spine = BladeSpine + ((BladeTipSpine - BladeSpine) * along);
                var band = Math.Clamp(((0.5f * spine / SwordCell) - 1f) / 2f, 0f, 1f);
                var cells = across <= band * width ? 1.5f : 0.5f;
                return MathF.Abs(p.Z) <= cells * SwordCell ? BoxerAnatomy.Iron : (byte)0;
            }

            if (p.X >= GuardFrom)
            {
                return MathF.Abs(p.Y) <= GuardHalfWidth && MathF.Abs(p.Z) <= GuardHalfThickness ? BoxerAnatomy.Iron : (byte)0;
            }

            if (Vector3.Distance(p, new Vector3(PommelAt, 0f, 0f)) <= PommelRadius)
            {
                return BoxerAnatomy.Iron;
            }

            return FlatTang(p, GripRadius) ? BoxerAnatomy.Iron : (p.Y * p.Y) + (p.Z * p.Z) <= GripRadius * GripRadius ? BoxerAnatomy.Wood : (byte)0;
        });
    }

    /// <summary>
    /// 柄の中を通る鉄の芯（茎・タング）の寸法: 握りの半径に対する芯の半幅（刃の幅の向き Y）と半厚（刃の厚みの向き Z）。
    /// 実物のタングは丸棒でなく平たい板で、刃の幅の向きに広く厚みの向きに薄い（長剣で幅 2 cm・厚さ 6〜10 mm ほど）。
    /// 握りの曲げの強さは断面二次モーメントで効く（幅の向きの曲げは幅の 3 乗に比例）ので、半径が握りの 4.5 割の丸棒より、
    /// 刃の縁へ打ち込まれる向き（幅の向き）の曲げに強い。角（半幅・半厚）が握りの円に収まる大きさ。
    /// 指示書 docs/plans/CODEX_BRIEF_WEAPON_TANG_AND_SPLIT.md、docs/VOXEL_WEAPONS.md「柄の芯」。
    /// </summary>
    private const float TangHalfWidthShare = 0.6f;
    private const float TangHalfThickShare = 0.4f;

    /// <summary>握りの平たい芯: 幅（Y）が握りの半径 × <see cref="TangHalfWidthShare"/>、厚み（Z）が × <see cref="TangHalfThickShare"/> 以内の点か。</summary>
    private static bool FlatTang(Vector3 p, float gripRadius)
    {
        return MathF.Abs(p.Y) <= gripRadius * TangHalfWidthShare && MathF.Abs(p.Z) <= gripRadius * TangHalfThickShare;
    }

    // ── 棍棒（長さ 59cm、握りの太さ 3.9cm から頭の太さ 6.8cm。人形の単位では 21cm・1.4cm・2.4cm）。刃がないので 7mm のセル。
    private const float ClubCell = 0.007042f;
    private const float ClubHalfLength = 0.2958f;
    private const float ClubGripRadius = 0.01972f;
    private const float ClubHeadRadius = 0.0338f;

    /// <summary>握り（−X）から頭（+X）へ太くなる丸い木の棒。頭の端は丸い。</summary>
    private static VoxelGrid Club()
    {
        var half = new Vector3(ClubHalfLength, ClubHeadRadius, ClubHeadRadius);
        return new VoxelGrid(BoxerAnatomy.Palette, half, ClubCell, (p, _) =>
        {
            var along = (p.X + ClubHalfLength) / (2f * ClubHalfLength);
            var radius = ClubGripRadius + ((ClubHeadRadius - ClubGripRadius) * along * along);
            // 頭の端を丸める（端から頭の半径ぶんは半球）。
            var fromEnd = ClubHalfLength - p.X;
            if (fromEnd < ClubHeadRadius)
            {
                radius = MathF.Min(radius, MathF.Sqrt(MathF.Max(0f, (ClubHeadRadius * ClubHeadRadius) - ((ClubHeadRadius - fromEnd) * (ClubHeadRadius - fromEnd)))));
            }

            return (p.Y * p.Y) + (p.Z * p.Z) <= radius * radius ? BoxerAnatomy.Wood : (byte)0;
        });
    }

    // ── 棒（六尺棒。実物 1.8 m、太さ 3 cm）。刃がないので棍棒と同じ 7 mm のセル。
    // 棒の寸法の根拠: 長さは基準体格の身長（1.75 m）ほど（六尺棒は背丈ほど。値は人形の単位の 62 cm の換算で 1.746 m: ちょうど 1.75 m にすると
    // セルの数が 248.5 の境に乗る）。太さは実物だと半径 15 mm で、7 mm のセルで丸く見えるよう半径 17 mm（セル 5 個ぶん）にした。
    private const float StaffCell = 0.007042f;
    private const float StaffHalfLength = 0.8732f;
    private const float StaffRadius = 0.0169f;

    /// <summary>打つ所（<see cref="TipOf"/>）を、端の丸みの少し手前に置く距離 [m]（棍棒の頭と同じ 2.8 cm）。</summary>
    private const float StaffTipInset = 0.02817f;

    /// <summary>
    /// 両手の間隔 [m]: 肩幅ほど（基準の体の肩の幅 40 cm。<c>docs/BOJUTSU.md</c>）。棒は両手のてこで回すので、間隔が広いほど向きの指令が楽。
    /// 2026-11-27: 前の体の肩幅 31 cm から。型の両手を今の体の肩から届く深さへずらす式（<see cref="Motion.MotionImitation.FitBack"/>）を入れてから広げた。
    /// </summary>
    public const float StaffHandSpacing = 0.40f;

    /// <summary>六尺棒の両手の間隔 [m]: 基本の構えの右手と左手の距離（0.897 腕 × 基準の体の腕の長さ 0.581 m。<see cref="Motion.StaffForms.BoSpacing"/>）。</summary>
    public const float BoHandSpacing = 0.521f;

    // ── 杖（4 尺 2 寸 ≒ 128 cm、ユーザーの指定で 130 cm（値は人形の単位の 46 cm の換算で 1.296 m）、太さ 2.4 cm）。
    // 実物の半径 12 mm を、7 mm のセルで丸く見えるよう 14 mm（セル 4 個ぶん）にした（六尺棒と同じ丸め方）。
    private const float JoHalfLength = 0.6479f;
    private const float JoRadius = 0.01408f;

    /// <summary>丸い木の棒（六尺棒・杖）。両端は半球で丸める。太さは一定。</summary>
    private static VoxelGrid Rod(WeaponKind kind)
    {
        var (length, rodRadius) = RodOf(kind);
        var half = new Vector3(length, rodRadius, rodRadius);
        return new VoxelGrid(BoxerAnatomy.Palette, half, StaffCell, (p, _) =>
        {
            var radius = rodRadius;
            var fromEnd = length - MathF.Abs(p.X);
            if (fromEnd < rodRadius)
            {
                var back = rodRadius - fromEnd;
                radius = MathF.Sqrt(MathF.Max(0f, (rodRadius * rodRadius) - (back * back)));
            }

            return (p.Y * p.Y) + (p.Z * p.Z) <= radius * radius ? BoxerAnatomy.Wood : (byte)0;
        });
    }

    /// <summary>
    /// 研いだ刃先の半径 [m]。刃の縁は 3.5 mm のセルより細く、研いだ刃先の幅は半径 数十 µm（砥石で研いだ鋼の刃は 20〜100 µm と言われる一般的な値。
    /// 出典は取れていない: docs/DEBT.md「刃先の幅」）。刃先の楔の先の太さ 2r として <see cref="EdgeSection"/> に入る。
    /// </summary>
    internal const float BladeEdgeRadius = 5e-5f;

    /// <summary>
    /// 刃のセルより細い刃先の楔（<see cref="VoxelBody.Edge"/>）: 刃の断面の寸法（作る式に使っている値）から出す。刃先からその厚みになる所までの距離と厚みの比が楔の角。
    /// 刃物でない武器（棒・こん棒・グローブ・ライトセーバーの柄）は null（セルの面がそのまま面）。
    /// </summary>
    internal static EdgeSection? EdgeOf(WeaponKind kind) => kind switch
    {
        // 日本刀: 重ね（元 7 mm）になる鎬筋は、刃の縁から身幅の 2/3（峰から 1/3）の所。厚みの向きは Z。
        WeaponKind.Katana => new EdgeSection(2, 0.5f * KatanaKasaneBase / (KatanaMotohaba * KatanaShinogiFromEdge), BladeEdgeRadius, KatanaCell, CutAxis: 1, CutSign: -1), // 刃は −Y だけ（+Y は峰）
        // 片手剣: 菱形の断面、中央の鎬（厚さ BladeSpine）から縁（半幅 BladeHalfWidth）へ薄くなる。
        WeaponKind.IronSword => new EdgeSection(2, 0.5f * BladeSpine / BladeHalfWidth, BladeEdgeRadius, SwordCell, CutAxis: 1), // 両刃
        // ロングソード: 厚さ LongSpine が縁（根元の半幅 = LongBladeBase）へ線形に 0 へ。
        WeaponKind.Longsword => new EdgeSection(2, 0.5f * LongSpine / LongBladeBase, BladeEdgeRadius, LongCell, CutAxis: 1), // 両刃
        _ => WeaponDesign.Find(kind)?.Edge,
    };

    // ── 日本刀（刃長 66 cm、柄 24 cm、反り 1.7 cm。人形の単位では実物（72・27・1.8 cm）の 0.32 倍で書いていたので、換算すると実物より 1 割短い）。3.5mm のセル。
    private const float KatanaCell = 0.003521f;
    private const float KatanaHalfLength = 0.4479f;
    private const float KatanaGuardAt = -KatanaHalfLength + 0.2394f;
    // 刀身の幅（身幅）と厚さ（重ね）は実物の値（2026-11-25、docs/plans/FORM_DECAY_STUDY.md）: 元幅 3.1 cm・先幅 2.2 cm、元重ね 7 mm・先重ね 5 mm
    // （日本刀の標準的な打刀: 刃長 70 cm 前後、元幅 3.0〜3.2 cm、先幅 2.0〜2.3 cm、元重ね 6.5〜7.5 mm、先重ね 4.5〜5.5 mm。刀身だけで 0.8〜0.9 kg、拵え込み 1.1〜1.3 kg）。
    // 断面は鎬造り: 峰から鎬筋（身幅の 1/3 ほど）までは重ねのまま、鎬筋から刃へ平肉の付いた楔で薄くなるので、面積は 身幅 × 重ね × KatanaSectionShare（約 0.8:
    // 刃長 70 cm・元幅 3.1・先幅 2.2 cm・元重ね 7・先重ね 5 mm で刀身 0.6 kg、茎・鍔・柄を入れて 1.1 kg）。セルが 3.5 mm なので重ね 7 mm を 2 セルにはできない（格子の Z は奇数で中央の列がある）:
    // 断面の面積が同じになるように、刃側は 1 セル、峰の側の帯だけ 3 セルにする（帯の幅は面積から出す: KatanaThickBand）。質量と慣性が実物の断面と合う。
    private const float KatanaMotohaba = 0.031f;
    private const float KatanaSakihaba = 0.022f;
    private const float KatanaKasaneBase = 0.007f;
    private const float KatanaKasaneTip = 0.005f;
    private const float KatanaSectionShare = 0.8f;
    private const float KatanaShinogiFromEdge = 2f / 3f; // 鎬筋の位置: 刃の縁から身幅の 2/3（峰から 1/3）
    private const float KatanaSori = 0.0169f;
    private const float KatanaPoint = 0.05634f;
    private const float KatanaTsubaRadius = 0.03662f;
    // 鍔は厚さ 1 セル（3.5 mm、実物の鉄鍔 4〜6 mm）。直径 7.3 cm で約 0.11 kg（実物の鉄鍔 0.1〜0.15 kg）。2026-11-25 までは 2〜3 セル（7〜10.5 mm）で 0.23〜0.35 kg あった。
    private const float KatanaTsubaHalf = 0.5f * KatanaCell;
    private const float KatanaGripHalfWidth = 0.01268f; // 柄は幅 2.5 cm・厚さ 2.0 cm（実物の打刀の柄は 2.8〜3.0 × 2.2〜2.4 cm。太くすると握る拳が柄のそばで止まり、WeaponGraspReach の内に入れず両手で握り直せなかった: WeaponGraspTests、2026-11-25）
    private const float KatanaGripHalfThick = 0.009859f;

    // 茎の寸法の根拠（柄の幅 25 mm・厚さ 20 mm に対して）: 実物の刀の茎は刀身の幅を保って柄頭の近くまで通り、
    // 柄木・柄巻きがまわりを覆う。根元は柄の幅の 5〜6 割（0.55）、端は少し細る（0.4）。厚さは柄の厚さ 20 mm の半分ほどの 7.9 mm（セル 2〜3 個。刀身の峰 7 mm より少し厚い）。
    private const float KatanaTangRootShare = 0.55f;
    private const float KatanaTangEndShare = 0.4f;
    private const float KatanaTangHalfThick = 0.003944f;

    /// <summary>
    /// 刀身の断面のうち 3 セルの厚さにする峰の側の帯の割合（身幅に対して）: 1 セルの厚さの断面 KatanaCell × 身幅 に、帯の 2 セル分を足して、実物の断面の面積
    /// 身幅 × 重ね × <see cref="KatanaSectionShare"/> に合わせる。元（重ね 7 mm）で 0.30、先（5 mm）で 0.07。
    /// </summary>
    private static float KatanaThickBand(float width, float kasane)
        => Math.Clamp(((KatanaSectionShare * kasane / KatanaCell) - 1f) / 2f, 0f, 1f);

    /// <summary>
    /// 刀身（鍔から先）: 中心線は鍔から切っ先へ放物線で +Y（峰の側）へ反る。幅（Y）は刃（−Y の縁）から峰まで、厚さ（Z）は峰で
    /// 峰の側の帯（<see cref="KatanaThickBand"/>）で 3 セル、刃の側は 1 セルの楔（断面の面積を実物に合わせる）。切っ先の手前 <see cref="KatanaPoint"/> から刃の側が峰へ向かって
    /// 丸く削られて尖る。鍔は鉄の円盤、柄は木（柄巻き）の楕円の棒。
    /// </summary>
    private static VoxelGrid Katana()
    {
        var half = new Vector3(KatanaHalfLength, KatanaTsubaRadius + KatanaSori, KatanaTsubaRadius);
        return new VoxelGrid(BoxerAnatomy.Palette, half, KatanaCell, (p, _) =>
        {
            if (p.X > KatanaGuardAt + KatanaTsubaHalf)
            {
                var t = (p.X - KatanaGuardAt) / (KatanaHalfLength - KatanaGuardAt);
                var center = KatanaSori * t * t;
                var width = KatanaMotohaba + ((KatanaSakihaba - KatanaMotohaba) * t);
                var back = center + (0.5f * width);
                var edge = center - (0.5f * width);
                // 切っ先: 最後の KatanaPoint で、刃の縁が峰へ向かって弧を描いて上がる。
                var toTip = KatanaHalfLength - p.X;
                if (toTip < KatanaPoint)
                {
                    var u = 1f - (toTip / KatanaPoint);
                    edge += width * (1f - MathF.Sqrt(MathF.Max(0f, 1f - (u * u))));
                }

                if (p.Y < edge || p.Y > back)
                {
                    return 0;
                }

                var fromEdge = (p.Y - edge) / MathF.Max(1e-6f, back - edge);
                var band = KatanaThickBand(width, KatanaKasaneBase + ((KatanaKasaneTip - KatanaKasaneBase) * t));
                var cells = fromEdge >= 1f - band ? 1.5f : 0.5f;
                return MathF.Abs(p.Z) <= cells * KatanaCell ? BoxerAnatomy.Iron : (byte)0;
            }

            if (p.X >= KatanaGuardAt - KatanaTsubaHalf)
            {
                return (p.Y * p.Y) + (p.Z * p.Z) <= KatanaTsubaRadius * KatanaTsubaRadius ? BoxerAnatomy.Iron : (byte)0;
            }

            // 茎（なかご）: 鍔から柄頭の端まで通る鉄の平たい板。根元（鍔側）は柄の幅の KatanaTangRootShare、柄頭の端へ向かって
            // KatanaTangEndShare まで細る。厚さは 2 セル以上（KatanaTangHalfThick）。
            var along = (p.X - (-KatanaHalfLength)) / (KatanaGuardAt - KatanaTsubaHalf + KatanaHalfLength);
            var tangHalfWidth = KatanaGripHalfWidth * (KatanaTangEndShare + ((KatanaTangRootShare - KatanaTangEndShare) * MathF.Min(1f, along)));
            if (MathF.Abs(p.Y) <= tangHalfWidth && MathF.Abs(p.Z) <= KatanaTangHalfThick)
            {
                return BoxerAnatomy.Iron;
            }

            var ey = p.Y / KatanaGripHalfWidth;
            var ez = p.Z / KatanaGripHalfThick;
            return (ey * ey) + (ez * ez) <= 1f ? BoxerAnatomy.Wood : (byte)0;
        });
    }

    // ── ライトセーバー（docs/LIGHTSABER.md）: 柄は刀の柄と同じ長さ・太さ（24 cm、幅 2.5 cm・厚さ 2.0 cm の楕円。握る拳・両手の間隔を刀と同じにする）の鋼。
    // 鍔の所に刃を出す口（外径 3.2 cm・長さ 1.4 cm の鋼の筒）。刃（プラズマ）は口から刀の切っ先の所まで（66 cm）。格子は刀と同じ大きさ・同じ 3.5 mm のセル
    // （刀と同じ局所の座標: 握る所・切っ先の値をそのまま使う）。

    /// <summary>刃を出す口の外の半径 [m]。</summary>
    private const float SaberEmitterRadius = 0.016f;

    /// <summary>刃を出す口の長さ [m]（鍔の所から柄の側へ）。</summary>
    private const float SaberEmitterLength = 0.014f;

    /// <summary>プラズマの刃の半径 [m]（太さ 2.1 cm）。</summary>
    internal const float SaberBladeRadius = 0.0105f;

    /// <summary>刃の根元（口の先）の局所 X [m]。</summary>
    internal const float SaberBladeFrom = KatanaGuardAt + KatanaTsubaHalf;

    /// <summary>刃の先の局所 X [m]（刀の切っ先と同じ）。</summary>
    internal const float SaberBladeTo = KatanaHalfLength;

    /// <summary>ライトセーバーの柄（鋼）。刃は別の格子（<see cref="PlasmaBlade"/>）。</summary>
    private static VoxelGrid LightsaberHilt()
    {
        var half = new Vector3(KatanaHalfLength, KatanaTsubaRadius + KatanaSori, KatanaTsubaRadius);
        return new VoxelGrid(BoxerAnatomy.Palette, half, KatanaCell, (p, _) =>
        {
            if (p.X > SaberBladeFrom)
            {
                return 0; // 刃の所（プラズマは別の格子）
            }

            if (p.X >= SaberBladeFrom - SaberEmitterLength)
            {
                return (p.Y * p.Y) + (p.Z * p.Z) <= SaberEmitterRadius * SaberEmitterRadius ? BoxerAnatomy.Iron : (byte)0;
            }

            var ey = p.Y / KatanaGripHalfWidth;
            var ez = p.Z / KatanaGripHalfThick;
            return (ey * ey) + (ez * ez) <= 1f ? BoxerAnatomy.Iron : (byte)0;
        });
    }

    /// <summary>ライトセーバーの刃の格子（プラズマ: 口から先の円柱と、丸い先）。柄の格子と同じ局所の座標（格子の中心 = 武器の原点）。</summary>
    internal static VoxelGrid LightsaberBlade()
    {
        var radius = SaberBladeRadius;
        var half = new Vector3(KatanaHalfLength, radius + KatanaCell, radius + KatanaCell);
        return new VoxelGrid(BoxerAnatomy.Palette, half, KatanaCell, (p, _) =>
        {
            if (p.X <= SaberBladeFrom)
            {
                return 0;
            }

            var r2 = (p.Y * p.Y) + (p.Z * p.Z);
            var toTip = SaberBladeTo - radius - p.X;
            var reach = toTip >= 0f ? radius * radius : (radius * radius) - (toTip * toTip); // 先は半球
            return r2 <= reach ? BoxerAnatomy.Plasma : (byte)0;
        });
    }

    // ── ロングソード（刃長 82 cm、鍔 20 cm、握り 18 cm。人形の単位では実物（90・22・20 cm）の 0.32 倍で書いていたので、換算すると実物より 1 割小さい）。
    private const float LongCell = 0.003521f;
    private const float LongHalfLength = 0.5352f;
    private const float LongPommelRadius = 0.02113f;
    private const float LongPommelAt = -LongHalfLength + LongPommelRadius;
    private const float LongGuardAt = LongPommelAt + LongPommelRadius + 0.1831f;
    private const float LongGuardHalfWidth = 0.09859f;
    private const float LongGuardHalfThick = 0.004507f;
    private const float LongBladeBase = 0.02254f;
    private const float LongBladeTip = 0.01127f;
    private const float LongSpine = 0.005634f;
    private const float LongPoint = 0.08451f;
    private const float LongGripRadius = 0.01268f;

    /// <summary>
    /// 刀身（鍔から先）: 幅は根元の <see cref="LongBladeBase"/> から先の <see cref="LongBladeTip"/> へ細り、切っ先の手前 <see cref="LongPoint"/>
    /// から 0 へ尖る。断面は菱形（中央の鎬で <see cref="LongSpine"/>、両刃の縁は 1 セル）。鍔は鉄の棒、握りは木、柄頭は鉄の玉。
    /// </summary>
    private static VoxelGrid Longsword()
    {
        var half = new Vector3(LongHalfLength, LongGuardHalfWidth, 0.01268f);
        return new VoxelGrid(BoxerAnatomy.Palette, half, LongCell, (p, _) =>
        {
            if (p.X > LongGuardAt + LongGuardHalfThick)
            {
                var t = (p.X - LongGuardAt) / (LongHalfLength - LongGuardAt);
                var width = LongBladeBase + ((LongBladeTip - LongBladeBase) * t);
                width *= MathF.Min(1f, (LongHalfLength - p.X) / LongPoint);
                var across = MathF.Abs(p.Y);
                if (across > width)
                {
                    return 0;
                }

                var thickness = LongSpine * (1f - (across / MathF.Max(width, 1e-6f)));
                return MathF.Abs(p.Z) <= MathF.Max(0.5f * thickness, 0.5f * LongCell) ? BoxerAnatomy.Iron : (byte)0;
            }

            if (p.X >= LongGuardAt - LongGuardHalfThick)
            {
                return MathF.Abs(p.Y) <= LongGuardHalfWidth && MathF.Abs(p.Z) <= 0.004507f ? BoxerAnatomy.Iron : (byte)0;
            }

            if (Vector3.Distance(p, new Vector3(LongPommelAt, 0f, 0f)) <= LongPommelRadius)
            {
                return BoxerAnatomy.Iron;
            }

            return FlatTang(p, LongGripRadius) ? BoxerAnatomy.Iron : (p.Y * p.Y) + (p.Z * p.Z) <= LongGripRadius * LongGripRadius ? BoxerAnatomy.Wood : (byte)0;
        });
    }
}
