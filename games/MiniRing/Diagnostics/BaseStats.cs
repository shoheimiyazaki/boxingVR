namespace MiniRing.Diagnostics;

/// <summary>
/// キャラクターの基礎性能（見えている体から出る 4 つの指数。基準の体 = 100）。強さの倍率ではなく、体の寸法・断面から物理で決まる値を見やすく並べただけ（CLAUDE.md §1.7）:
/// パワー = 腕の力（筋の断面 = 身長² × 筋の太さ²）、脚力 = 脚の関節のトルク（断面 × 身長 × 脚の長さ）、リーチ = 腕の長さ（身長 × 腕の比）、
/// 体力 = 心臓の上限（酸素を送る力。<see cref="Fighter.HeartCapacity"/>）。
/// </summary>
public sealed record BaseStats(float Power, float Legs, float Reach, float Stamina, float ReachMeters)
{
    public static BaseStats Of(Fighter fighter)
    {
        ArgumentNullException.ThrowIfNull(fighter);
        var build = fighter.Tuning.Build;
        // 体力 = 心臓の上限を決める値のうち体で決まる分（筋の質量比 × 組織の心臓の力。基準の体・基準の組織で 1。働き（打たれた後の弱り）は含めない）。
        var stamina = build.MassRatio * fighter.Tuning.Tissue.HeartPower;
        return new BaseStats(
            100f * build.SectionRatio,
            100f * build.LegTorqueRatio,
            100f * build.Height * build.Arms,
            100f * stamina,
            fighter.ArmReach);
    }
}
