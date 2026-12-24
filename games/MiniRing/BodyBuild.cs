using System.Numerics;
using System.Text.Json.Serialization;
using MiniRing.Body;
using MiniRing.Materials;

namespace MiniRing;

/// <summary>基準体格に対する寸法。太さは長さと独立、筋力は断面積から求める。</summary>
/// <param name="Height">身長の比（基準体格で 1）。</param>
/// <param name="Arms">腕の長さの比。</param>
/// <param name="Legs">脚の長さの比。</param>
/// <param name="Muscle">筋肉の太さの比。</param>
/// <param name="FourLegged">四足の体（前後 2 対の脚）。体の記述（<see cref="Plan"/>）を選ぶ入力の境界の印で、生成はこの値でなく <see cref="Plan"/> の値を読む。</param>
/// <param name="ExtraLegPairs">
/// 四足の体（<see cref="FourLegged"/>）の前後の対のあいだに足す脚の対の数（0 = 四足、1 = 六足、2 = 八足）。足した対は前の対と同じ寸法の脚
/// （<c>Fighter.AddRearRig</c> が胴の前後の間へ等間隔に置く）。歩き方は <see cref="CpgGait"/>（足の運び <see cref="Footwork"/> は脚の対が 2 つまで）。
/// </param>
public sealed record BodyBuild(float Height = 1f, float Arms = 1f, float Legs = 1f, float Muscle = 1f, bool FourLegged = false, int ExtraLegPairs = 0)
{
    /// <summary>足せる脚の対の数の上限（八足まで: 胴の長さに脚が収まり、<see cref="CpgGait"/> を確かめた範囲）。</summary>
    public const int MaxExtraLegPairs = 2;

    public static BodyBuild Standard { get; } = new();

    /// <summary>
    /// 体を作る組織の状態（2026-12-09、docs/plans/BODY_CONDITION_PLAN.md）: 組織ごとの、人の基準に対する材料と働きの係数（骨粗鬆症・心不全・鍛えた心臓のような
    /// 状態の束を掛け合わせた物）。既定は <see cref="TissueCondition.None"/>（今の体）。寸法ではないので形の選び方（<see cref="SameShape"/>）には入らない。
    /// 試合の中では変わらない。ボットの感覚には出さない（<c>Fighter.SeenBuild</c>）。
    /// </summary>
    public TissueCondition Condition { get; init; } = TissueCondition.None;

    /// <summary>多足の体の形と体色（<see cref="Morphology"/>、2026-12-24）。null は既定の形。人の体は使わない。</summary>
    public Morphology? Form { get; init; }

    /// <summary>この体の形（無ければ既定）。</summary>
    [JsonIgnore]
    public Morphology Shape => Form ?? Morphology.Default;

    /// <summary>寸法（身長・腕・脚・太さ・脚の対・多足の形）が <paramref name="other"/> と同じ（組織の状態は見ない）。</summary>
    public bool SameShape(BodyBuild other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Height == other.Height && Arms == other.Arms && Legs == other.Legs && Muscle == other.Muscle && FourLegged == other.FourLegged && ExtraLegPairs == other.ExtraLegPairs && Shape == other.Shape;
    }

    internal static Vector3 CoxaHalf(Vector3 pelvisHalf) => pelvisHalf * new Vector3(0.45f, 0.50f, 0.10f);

    public BodyBuild Validate()
    {
        foreach (var value in new[] { Height, Arms, Legs, Muscle })
        {
            if (!float.IsFinite(value) || value is < 0.6f or > 1.5f)
            {
                throw new ArgumentOutOfRangeException(nameof(BodyBuild), "体格は基準の0.6〜1.5倍の有限値で指定してください。");
            }
        }

        if (ExtraLegPairs is < 0 or > MaxExtraLegPairs || (ExtraLegPairs > 0 && !Plan.AcceptsExtraLegPairs))
        {
            throw new ArgumentOutOfRangeException(nameof(BodyBuild), $"足す脚の対は四足の体だけ、0〜{MaxExtraLegPairs} 対にしてください。");
        }

        if (Form is not null && !Plan.HasRearLegs)
        {
            throw new ArgumentOutOfRangeException(nameof(Form), "体の形（form）は多足の体だけです。");
        }

        _ = Form?.Validate();
        _ = (Condition ?? throw new ArgumentOutOfRangeException(nameof(Condition), "組織の状態がありません。")).Validate();

        return this;
    }

    /// <summary>
    /// この体の記述（<see cref="BodyPlan"/>）。体の種類の違いは値としてここに集まり、生成（寸法・質量・関節・ボクセル）はここだけを読む。
    /// 記述を選ぶのは入力の境界の印 <see cref="FourLegged"/> だけ（足の運び・歩き方は <see cref="FourLegged"/> を直接読む: DEBT）。
    /// </summary>
    [JsonIgnore]
    public BodyPlan Plan => FourLegged ? BodyPlan.Quadruped : BodyPlan.Humanoid;

    /// <summary>体の記述 <paramref name="plan"/> の基準の体格の体（<see cref="Plan"/> の逆引き）。</summary>
    public static BodyBuild ForPlan(BodyPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return new BodyBuild(FourLegged: plan == BodyPlan.Quadruped);
    }

    /// <summary>部位の箱の半分の大きさの比 = 体の記述の基準（<see cref="BodyPlan.DimensionOf"/>）× この体格の比。</summary>
    public Vector3 ScaleOf(BodyPartKind kind)
    {
        var d = Plan.DimensionOf(kind);
        var scale = new Vector3(d.Coefficient.X * Height * Ratio(d.X), d.Coefficient.Y * Height * Ratio(d.Y), d.Coefficient.Z * Height * Ratio(d.Z));
        return Form is not { } form ? scale : scale * kind switch
        {
            BodyPartKind.Pelvis => new Vector3(form.TrunkWidth, form.TrunkHeight, 1f),
            BodyPartKind.Chest => new Vector3(form.ThoraxWidth, 1f, form.ThoraxDepth),
            BodyPartKind.Head => new Vector3(form.HeadWidth, form.HeadHeight, form.HeadLength),
            _ => Vector3.One,
        };
    }

    private float Ratio(DimensionBasis basis) => basis switch
    {
        DimensionBasis.Arms => Arms,
        DimensionBasis.Legs => Legs,
        DimensionBasis.Muscle => Muscle,
        _ => 1f,
    };

    public float SectionRatio => Height * Height * Muscle * Muscle;

    /// <summary>
    /// 見えている大きさから見積もる体の重さの比 H³ × M²（基準体格で 1）。部位の質量は体積（<see cref="ScaleOf"/> の 3 辺の積）に比例させて
    /// いるので、胴・頭は H³M² / H³、腕・脚は長さの比が 1 つ掛かる。ボットが相手の重さを「見た目の大きさから」見積もるときの 1 つの式で、他で書き直さない。
    /// </summary>
    public float MassRatio => Height * Height * Height * Muscle * Muscle;

    /// <summary>脚の関節トルクの比: 断面積の比 × 脚の長さの比（てこの腕）。基準体格で 1。</summary>
    public float LegTorqueRatio => SectionRatio * Height * Legs;

    /// <summary>脚の対の数（人は前の 1 対、四足は前後の 2 対、足した対があればその分。後ろの対・足した対は前の対と同じ寸法の脚: <c>Fighter.AddRearRig</c>）。</summary>
    public int LegPairs => Plan.BaseLegPairs + (Plan.AcceptsExtraLegPairs ? ExtraLegPairs : 0);
}
