using System.Collections.Frozen;
using System.Numerics;
using MiniRing.Voxels;

namespace MiniRing.Body;

/// <summary>寸法を体格の比のどれに比例させるか（<see cref="One"/> = 体格に依らない）。</summary>
public enum DimensionBasis
{
    One,
    Arms,
    Legs,
    Muscle,
}

/// <summary>
/// 部位の箱の半分の大きさの基準の比: 3 軸それぞれ <c>Coefficient × 身長の比 × 軸ごとの体格の比</c>（<see cref="BodyBuild.ScaleOf"/> が掛ける）。
/// 係数は基準の人の体の箱に対する比。
/// </summary>
public readonly record struct PartDimension(Vector3 Coefficient, DimensionBasis X, DimensionBasis Y, DimensionBasis Z)
{
    /// <summary>3 軸とも体格に依らない（身長の比だけに比例する）。</summary>
    public static PartDimension Uniform(float coefficient = 1f) => new(new Vector3(coefficient), DimensionBasis.One, DimensionBasis.One, DimensionBasis.One);
}

/// <summary>
/// 体の記述（L2、PHYSICS_LAYERS_MAP V2）: 体の種類の違いを<b>値</b>として持つ。生成（寸法・質量・関節・ボクセル）は種類を尋ねず、ここの値だけを読む。
/// 新しい種類の体は、ここへ値の組を足すだけで作れる（生成の側に「四足なら」の分岐を書かない。CLAUDE.md §1.3）。
/// どの記述を使うかは入力の境界（キャラクターファイルの <c>"fourLegged"</c>・<see cref="BodyBuild.FourLegged"/>）で決まる。
/// 足の運び・歩き方（<c>Fighter.Quadruped.cs</c>・<c>Footwork</c>）はこの計画の外で、まだ <see cref="BodyBuild.FourLegged"/> を読む（DEBT）。
/// </summary>
public sealed class BodyPlan
{
    private readonly FrozenDictionary<BodyPartKind, PartDimension> _dimensions;

    private BodyPlan(string name, int baseLegPairs, bool acceptsExtraLegPairs, IReadOnlyDictionary<BodyPartKind, PartDimension> dimensions, AnatomyStyle anatomy,
        bool pointedFeet, bool canSplitTorso, bool rigidThorax, bool tunedLimbJoints, bool footPivotAtFootLength, float stanceHeight = 1f)
    {
        StanceHeight = stanceHeight;
        Name = name;
        BaseLegPairs = baseLegPairs;
        AcceptsExtraLegPairs = acceptsExtraLegPairs;
        _dimensions = dimensions.ToFrozenDictionary();
        Anatomy = anatomy;
        PointedFeet = pointedFeet;
        CanSplitTorso = canSplitTorso;
        RigidThorax = rigidThorax;
        TunedLimbJoints = tunedLimbJoints;
        FootPivotAtFootLength = footPivotAtFootLength;
    }

    public string Name { get; }

    /// <summary>表に無い部位（胴・骨盤など）の寸法: 太さは筋肉の比、長さは身長の比。</summary>
    public static PartDimension OtherParts { get; } = new(Vector3.One, DimensionBasis.Muscle, DimensionBasis.One, DimensionBasis.Muscle);

    /// <summary>脚の対の数（足した対を除く）。2 以上なら、前の対のほかに後ろの対（骨盤と腿の間の基節 coxa を持つ脚: <c>Fighter.AddRearRig</c>）を作る。</summary>
    public int BaseLegPairs { get; }

    /// <summary>前後の対のあいだへ同じ寸法の脚の対を足せる（<see cref="BodyBuild.ExtraLegPairs"/>）。</summary>
    public bool AcceptsExtraLegPairs { get; }

    /// <summary>後ろの脚の対（と基節）を持つ。</summary>
    public bool HasRearLegs => BaseLegPairs > 1;

    /// <summary>体を作る材質・ボクセルの作り方（<see cref="AnatomyStyle"/>）。</summary>
    internal AnatomyStyle Anatomy { get; }

    /// <summary>足先が尖った柱（<see cref="FootGeometry.ToeHalf"/> の <c>pointed</c>）。</summary>
    public bool PointedFeet { get; }

    /// <summary>胴を腰の上で上下に分けられる（<c>FighterTuning.SplitTorso</c> が効く）。</summary>
    public bool CanSplitTorso { get; }

    /// <summary>胸と骨盤のつなぎ目（背骨）を溶接のように 1 つの面で受ける（<c>Fighter.IsThoraxWeld</c>）。</summary>
    public bool RigidThorax { get; }

    /// <summary>背骨・肩・脚の関節に <c>FighterTuning</c> の固さ（Hz）を使う。偽なら、肘と首のほかは既定の固さのまま（測り直すまで）。</summary>
    public bool TunedLimbJoints { get; }

    /// <summary>足の蝶番の前への位置を足の箱の長さから取る（偽なら人の足の定数）。</summary>
    public bool FootPivotAtFootLength { get; }

    /// <summary>
    /// 立った構えの骨盤の高さの、脚をまっすぐ伸ばして立ったときの高さに対する比。人は 1（脚を伸ばして立つ）。虫の構えの体は、長い脚を横へ張り出して腰を低く保つ
    /// （脚を伸ばす余りがあるので、広い歩幅で走れて、支えが広い）。
    /// </summary>
    public float StanceHeight { get; }

    /// <summary>部位 <paramref name="kind"/> の寸法の基準。</summary>
    public PartDimension DimensionOf(BodyPartKind kind) => _dimensions.TryGetValue(kind, out var d) ? d : OtherParts;

    private static Dictionary<BodyPartKind, PartDimension> Table(params (BodyPartKind Kind, PartDimension Dimension)[] rows) =>
        rows.ToDictionary(r => r.Kind, r => r.Dimension);

    private static PartDimension Dim(float x, float y, float z, DimensionBasis bx, DimensionBasis by, DimensionBasis bz) => new(new Vector3(x, y, z), bx, by, bz);

    /// <summary>人型（二足）。基準の人の体の箱そのまま。</summary>
    public static BodyPlan Humanoid { get; } = new("humanoid", baseLegPairs: 1, acceptsExtraLegPairs: false,
        Table(
            (BodyPartKind.UpperArm, Dim(1f, 1f, 1f, DimensionBasis.Arms, DimensionBasis.Muscle, DimensionBasis.Muscle)),
            (BodyPartKind.Forearm, Dim(1f, 1f, 1f, DimensionBasis.Arms, DimensionBasis.Muscle, DimensionBasis.Muscle)),
            (BodyPartKind.Thigh, Dim(1f, 1f, 1f, DimensionBasis.Muscle, DimensionBasis.Legs, DimensionBasis.Muscle)),
            (BodyPartKind.Shin, Dim(1f, 1f, 1f, DimensionBasis.Muscle, DimensionBasis.Legs, DimensionBasis.Muscle)),
            // 頭・人の足（かかと・つま先）は骨格の大きさ: 太さ（筋肉・脂肪の厚み）で長さも幅も変えない（細い人の足が短くならない。2026-11-27）。
            (BodyPartKind.Head, PartDimension.Uniform()),
            (BodyPartKind.Foot, PartDimension.Uniform()),
            (BodyPartKind.Toe, PartDimension.Uniform())),
        HumanAnatomyStyle.Instance, pointedFeet: false, canSplitTorso: true, rigidThorax: false, tunedLimbJoints: true, footPivotAtFootLength: false);

    /// <summary>
    /// 四足（前後 2 対の脚。足した対があれば六足・八足）。形の比は基準の人の体の箱に対する比。2026-11-27 に基準の人の体を 175 cm の実物の比へ移したとき、
    /// 四足の体の寸法が変わらないよう前の基準の箱 / 今の基準の箱を掛けて書き直した（前の比: 腕 0.87・0.92、脚 0.72・0.94・0.76、頭 1.22・0.97・1.96、
    /// 骨盤 0.80・0.88・3.2、胴 0.61・1・0.95、足 0.46・1.12・0.32。人の基準の移し替えで大きさが変わる理由が無い）。
    /// </summary>
    public static BodyPlan Quadruped { get; } = new("quadruped", baseLegPairs: 2, acceptsExtraLegPairs: true,
        Table(
            (BodyPartKind.UpperArm, Dim(0.862f, 0.911f, 0.964f, DimensionBasis.Arms, DimensionBasis.Muscle, DimensionBasis.Muscle)),
            (BodyPartKind.Forearm, Dim(0.994f, 0.87f, 0.92f, DimensionBasis.Arms, DimensionBasis.Muscle, DimensionBasis.Muscle)),
            (BodyPartKind.Thigh, Dim(0.566f, 1.062f, 0.629f, DimensionBasis.Muscle, DimensionBasis.Legs, DimensionBasis.Muscle)),
            (BodyPartKind.Shin, Dim(0.732f, 1.151f, 0.80f, DimensionBasis.Muscle, DimensionBasis.Legs, DimensionBasis.Muscle)),
            (BodyPartKind.Head, Dim(1.098f, 0.819f, 1.411f, DimensionBasis.One, DimensionBasis.One, DimensionBasis.One)),
            (BodyPartKind.Pelvis, Dim(0.651f, 0.792f, 2.617f, DimensionBasis.Muscle, DimensionBasis.One, DimensionBasis.Muscle)),
            (BodyPartKind.Chest, Dim(0.4575f, 0.746f, 0.777f, DimensionBasis.Muscle, DimensionBasis.One, DimensionBasis.Muscle)),
            (BodyPartKind.Foot, Dim(0.552f, 1.26f, 0.308f, DimensionBasis.Muscle, DimensionBasis.One, DimensionBasis.Muscle)),
            (BodyPartKind.Toe, PartDimension.Uniform())),
        AlienAnatomyStyle.Instance, pointedFeet: true, canSplitTorso: false, rigidThorax: true, tunedLimbJoints: false, footPivotAtFootLength: true, stanceHeight: 0.72f);
}
