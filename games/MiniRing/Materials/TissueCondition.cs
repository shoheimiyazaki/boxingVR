using System.Text.Json.Serialization;
using Aigis.Foundation.Voxels;

namespace MiniRing.Materials;

/// <summary>
/// 1 つの組織の機械の値の、人の値（<c>MaterialTable.Human*</c>）に対する係数（2026-12-09、docs/plans/BODY_CONDITION_PLAN.md）。省略 = 1（人の値のまま）。
/// 試合の値は「人の値 × これ」に相似の倍率（<see cref="MaterialTable.Doll"/>）を掛けた物（<see cref="MaterialTable.Conditioned"/>）。
/// L1 はこの値を受け取って材質の値を返すだけで、誰の体か・どんな状態かを知らない。
/// </summary>
/// <param name="Density">密度。</param>
/// <param name="Strength">降伏する圧力（潰れる強さ）。</param>
/// <param name="Give">たわむ距離。</param>
/// <param name="Tensile">引張（曲げて折れる強さ）と、紐の応力（受動・能動）。</param>
/// <param name="Stiffness">ヤング率。</param>
/// <param name="Friction">表面の摩擦係数。</param>
public sealed record MaterialFactors(float Density = 1f, float Strength = 1f, float Give = 1f, float Tensile = 1f, float Stiffness = 1f, float Friction = 1f)
{
    public static MaterialFactors Identity { get; } = new();

    /// <summary>どれも 1（人の値のまま）。</summary>
    [JsonIgnore]
    public bool IsIdentity => this == Identity;

    /// <summary>2 つの係数を掛け合わせる（状態の束を重ねる）。</summary>
    public MaterialFactors Times(MaterialFactors other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return new(Density * other.Density, Strength * other.Strength, Give * other.Give, Tensile * other.Tensile, Stiffness * other.Stiffness, Friction * other.Friction);
    }

    /// <summary>人の値 <paramref name="human"/> に係数を掛けた値（相似の倍率は掛けない）。値の無い欄（null）は無いまま。</summary>
    public VoxelMechanics Apply(VoxelMechanics human)
    {
        ArgumentNullException.ThrowIfNull(human);
        return human with
        {
            Density = human.Density * Density,
            Strength = human.Strength * Strength,
            Give = human.Give * Give,
            Tensile = human.Tensile * Tensile,
            Stiffness = human.Stiffness * Stiffness,
            PassiveTie = human.PassiveTie * Tensile,
            ActiveTie = human.ActiveTie * Tensile,
            Rupture = human.Rupture * Tensile,
            Cut = human.Cut * Strength,
            Friction = human.Friction * Friction,
        };
    }

    internal IEnumerable<(string Name, float Value)> Values()
    {
        yield return ("density", Density);
        yield return ("strength", Strength);
        yield return ("give", Give);
        yield return ("tensile", Tensile);
        yield return ("stiffness", Stiffness);
        yield return ("friction", Friction);
    }
}

/// <summary>
/// 体を作る組織の状態（2026-12-09、ユーザーの指定「材料の物性、ボクセルあたりの力や肺活量や心機能は係数をファイターごとに調整できる値として。
/// 骨粗鬆症・心不全のようなデバフ、またはバフのベース」）。組織ごとの、人の基準に対する係数。省略 = 1。
/// <para>
/// ファイターの能力値ではなく、その体の組織の材料の値（CLAUDE.md §1.7・§1.8）。機械の値は材質の表（<see cref="MaterialTable.Conditioned"/>）へ、
/// 働きの値（筋の断面あたりの力・縮む速さ・酸素の蓄え・血管、心臓・肺）は体の働きの倍率（<c>TissuePhysiology</c>）へ、それぞれ 1 か所で入る。
/// 試合の中では変わらない（CLAUDE.md §1.6）。病名・状態の名前はここに無い（状態の束はデータ: <c>games/MiniRing/Characters/conditions/*.json</c>）。
/// </para>
/// </summary>
public sealed record TissueCondition
{
    /// <summary>係数の下限・上限。人の組織から 1 桁より離れた値は人の体ではない（読み込みで理由付きで拒む）。</summary>
    public const float MinFactor = 0.1f;

    /// <summary><see cref="MinFactor"/> を見よ。</summary>
    public const float MaxFactor = 10f;

    public static TissueCondition None { get; } = new();

    /// <summary>皮膚（唇も）の機械の値（素手・握る手の格子にはまだ掛からない: docs/DEBT.md「見えない体の状態」）。</summary>
    public MaterialFactors Skin { get; init; } = MaterialFactors.Identity;

    /// <summary>骨格筋の機械の値。</summary>
    public MaterialFactors Muscle { get; init; } = MaterialFactors.Identity;

    /// <summary>骨の機械の値。</summary>
    public MaterialFactors Bone { get; init; } = MaterialFactors.Identity;

    /// <summary>臓器（心臓・肺・肝臓・腸）の機械の値。</summary>
    public MaterialFactors Organ { get; init; } = MaterialFactors.Identity;

    /// <summary>神経（脳・目・脊髄）の機械の値。</summary>
    public MaterialFactors Nerve { get; init; } = MaterialFactors.Identity;

    /// <summary>筋の断面あたりの力（ボクセルあたりの力）。</summary>
    public float MuscleForce { get; init; } = 1f;

    /// <summary>筋の縮む速さ。</summary>
    public float MuscleSpeed { get; init; } = 1f;

    /// <summary>筋肉 1 kg あたりの酸素の蓄え（と慢性の疲れに耐える量）。</summary>
    public float MuscleOxygen { get; init; } = 1f;

    /// <summary>筋肉 1 kg あたりの血管の太さ。</summary>
    public float MuscleVessel { get; init; } = 1f;

    /// <summary>心臓が送れる酸素の速さ（心機能）。</summary>
    public float HeartPower { get; init; } = 1f;

    /// <summary>肺が取り込める酸素の速さ。</summary>
    public float LungPower { get; init; } = 1f;

    /// <summary>血の酸素の蓄え（肺活量）。</summary>
    public float LungStore { get; init; } = 1f;

    /// <summary>どの係数も 1（今の体）。</summary>
    [JsonIgnore]
    public bool IsNone => this == None;

    /// <summary>2 つの状態を掛け合わせる（状態の束を重ねる・キャラの差分を重ねる）。</summary>
    public TissueCondition Times(TissueCondition other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return new TissueCondition
        {
            Skin = Skin.Times(other.Skin), Muscle = Muscle.Times(other.Muscle), Bone = Bone.Times(other.Bone), Organ = Organ.Times(other.Organ), Nerve = Nerve.Times(other.Nerve),
            MuscleForce = MuscleForce * other.MuscleForce, MuscleSpeed = MuscleSpeed * other.MuscleSpeed, MuscleOxygen = MuscleOxygen * other.MuscleOxygen,
            MuscleVessel = MuscleVessel * other.MuscleVessel, HeartPower = HeartPower * other.HeartPower, LungPower = LungPower * other.LungPower, LungStore = LungStore * other.LungStore,
        };
    }

    /// <summary>どの係数も有限で <see cref="MinFactor"/>〜<see cref="MaxFactor"/> の内。外れたら、どの値がなぜ外れたかを書いた例外。</summary>
    public TissueCondition Validate()
    {
        foreach (var (name, value) in Values())
        {
            if (!float.IsFinite(value) || value < MinFactor || value > MaxFactor)
            {
                throw new ArgumentOutOfRangeException(name, value,
                    $"組織の係数 {name} = {value} は {MinFactor}〜{MaxFactor} の有限値にしてください（人の組織から 1 桁より離れた値は人の体ではありません。0 以下は組織が無いのと同じで、体が作れません）。");
            }
        }

        return this;
    }

    /// <summary>係数の全部（名前は読み込みのファイルの書き方: <c>bone.density</c>・<c>heart.power</c>）。</summary>
    public IEnumerable<(string Name, float Value)> Values()
    {
        foreach (var (tissue, factors) in new[] { ("skin", Skin), ("muscle", Muscle), ("bone", Bone), ("organ", Organ), ("nerve", Nerve) })
        {
            foreach (var (name, value) in factors.Values())
            {
                yield return ($"{tissue}.{name}", value);
            }
        }

        yield return ("muscle.force", MuscleForce);
        yield return ("muscle.speed", MuscleSpeed);
        yield return ("muscle.oxygen", MuscleOxygen);
        yield return ("muscle.vessel", MuscleVessel);
        yield return ("heart.power", HeartPower);
        yield return ("lung.power", LungPower);
        yield return ("lung.store", LungStore);
    }
}
