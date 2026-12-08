namespace MiniRing.Voxels;

/// <summary>
/// 生きた組織の材質の、働きの値（2026-11-25、ユーザーの指定「エイリアンの筋肉・心臓・肺は人間と違う性能を持ってよい。同じ物理で専用の材質で身体を作る」）。
/// 今と同じ式（<see cref="FighterTuning"/>）の値に掛ける倍率。人の組織はどれも 1。種族で分けない: 体の作り（<see cref="AnatomyStyle.Work"/>）の値と、
/// その体の組織の状態（<see cref="BodyBuild.Condition"/>、2026-12-09）の係数の積だけで決まる。
/// </summary>
/// <param name="MuscleStress">筋の断面あたりの力（人の筋肉 = 1）。関節のサーボ・拳を押す力・手首のトルク（<see cref="FighterTuning.TorqueScale"/>）に掛かる。</param>
/// <param name="OxygenStore">筋肉 1 kg あたりの酸素の蓄えと、慢性の疲れに耐える量（<see cref="FighterTuning.OxygenStorePerKg"/>・<see cref="FighterTuning.StaminaEndurance"/>）。</param>
/// <param name="VesselFlow">筋肉 1 kg あたりの血管の太さ（<see cref="FighterTuning.VesselPowerPerKg"/>）。</param>
/// <param name="HeartPower">心臓が送れる酸素の速さ（<see cref="FighterTuning.HeartPower"/>）。</param>
/// <param name="LungPower">肺が取り込める酸素の速さ（<see cref="FighterTuning.LungPower"/>）。</param>
/// <param name="MuscleSpeed">筋の縮む速さ（腕のサーボの角速度の上限 <see cref="FighterTuning.ArmMuscleSpeed"/>）。</param>
/// <param name="BloodStore">血の酸素の蓄え（肺活量、<see cref="FighterTuning.BloodOxygenStore"/>。2026-12-09）。</param>
public sealed record TissuePhysiology(float MuscleStress = 1f, float OxygenStore = 1f, float VesselFlow = 1f, float HeartPower = 1f, float LungPower = 1f, float MuscleSpeed = 1f, float BloodStore = 1f)
{
    public static TissuePhysiology Human { get; } = new();

    /// <summary>
    /// エイリアン（ガルヴァ）の筋肉・心臓・肺の値。<b>仮の極端な値</b>（docs/DEBT.md「エイリアンの材質の値は仮」）: 心肺と酸素は律速にならない大きさ
    /// （1000 倍。無限は数値が壊れる）、筋の断面あたりの力は人の 4 倍、筋の縮む速さ（腕の角速度の上限）は人の 3 倍（huntlab で、これ以上は関節・接触が先に律速になるかを測って決める）。
    /// 2026-12-09 まで材質の名前の表から引いていた値と同じ（<see cref="AlienAnatomyStyle.Work"/>）。
    /// </summary>
    public static TissuePhysiology Alien { get; } = new(MuscleStress: 4f, OxygenStore: 1000f, VesselFlow: 1000f, HeartPower: 1000f, LungPower: 1000f, MuscleSpeed: 3f);

    /// <summary>エイリアンの筋肉・心臓・肺の材質の名前（見た目・記録の名前だけ。働きの値は <see cref="Alien"/>）。</summary>
    public static readonly (string Muscle, string Heart, string Lung) AlienNames = ("alien muscle", "alien heart", "alien lung");

    /// <summary>体 <paramref name="build"/> の働きの値: 体の作りの値 × 組織の状態の係数（状態が無ければ体の作りの値そのもの）。</summary>
    public static TissuePhysiology Of(BodyBuild build)
    {
        ArgumentNullException.ThrowIfNull(build);
        var work = build.Plan.Anatomy.Work;
        var c = build.Condition;
        return c.IsNone ? work : work with
        {
            MuscleStress = work.MuscleStress * c.MuscleForce,
            OxygenStore = work.OxygenStore * c.MuscleOxygen,
            VesselFlow = work.VesselFlow * c.MuscleVessel,
            HeartPower = work.HeartPower * c.HeartPower,
            LungPower = work.LungPower * c.LungPower,
            MuscleSpeed = work.MuscleSpeed * c.MuscleSpeed,
            BloodStore = work.BloodStore * c.LungStore,
        };
    }
}
