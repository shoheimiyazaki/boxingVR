using System.Numerics;
using Aigis.Foundation.Voxels;

namespace MiniRing.Weapons;

/// <summary>
/// 弾の性質（docs/FIREARMS.md）: 1 粒の質量 [kg]・直径 [m]・潰れ始める圧力 [Pa]・詰まった物の中の抵抗係数・空気の抵抗係数。
/// </summary>
/// <param name="Mass">1 粒の質量 [kg]。</param>
/// <param name="Diameter">直径 [m]。</param>
/// <param name="Yield">先端の圧力がこれを越えると、弾が潰れて断面が広がる [Pa]（鉛を銅で覆った弾 約 120 MPa、硬い鉛の球 約 90 MPa）。</param>
/// <param name="DenseDrag">
/// 肉・木などの中の抵抗係数（回って横を向く分の平均を含む）。弾道ゼラチンで止まる深さの公開の値（9 mm の被甲弾 60〜75 cm、8.4 mm の散弾 45〜55 cm）に合う値。
/// </param>
/// <param name="AirDrag">空気の抵抗係数。</param>
public sealed record ProjectileSpec(float Mass, float Diameter, float Yield, float DenseDrag, float AirDrag)
{
    /// <summary>元の断面 [m²]。</summary>
    public float Area => 0.25f * MathF.PI * Diameter * Diameter;
}

/// <summary>
/// 弾が物の中を進む式（純関数）。止める力は F = A (σ + ½ ρ C v²)（Poncelet）: σ は材質が流れる圧力（<see cref="VoxelMechanics.Crush"/> か Strength）、
/// ρ は密度、A は弾の今の断面。種類・部位の分岐も威力の倍率も無い: 貫く・止まる・跳ねる・潰れるは、この力と弾の運動エネルギーから出る。
/// </summary>
public static class Ballistics
{
    /// <summary>空気の密度 [kg/m³]。</summary>
    public const float AirDensity = 1.2f;

    /// <summary>潰れた弾の断面の、元の断面に対する上限（鉛がきのこ状に開ききった、直径 2 倍）。</summary>
    public const float MaxUpset = 4f;

    /// <summary>これより遅くなった弾は止まったとみる [m/s]（残りの運動エネルギーは元の 1 万分の 1 ほど）。</summary>
    public const float RestSpeed = 3f;

    /// <summary>跳ね返るときに法線の向きへ戻る速さの割合（潰れた鉛はほとんど弾まない）。</summary>
    public const float RicochetRestitution = 0.12f;

    /// <summary>跳ねるときに面をこする摩擦係数。</summary>
    public const float RicochetFriction = 0.3f;

    /// <summary>材質が弾に押しのけられる圧力 [Pa]。</summary>
    public static float FlowPressure(VoxelMechanics material)
    {
        ArgumentNullException.ThrowIfNull(material);
        return material.Crush ?? material.Strength;
    }

    /// <summary>
    /// 一瞬の空洞を押し広げるのに要る圧力 [Pa]（空洞の体積あたりの仕事）: 9 mm の弾が 1 m あたり 3.9 kJ を残して直径 10 cm の空洞を作る、という公開の値から 0.5 MPa。
    /// </summary>
    public const float CavityPressure = 0.5e6f;

    /// <summary>
    /// 組織を千切って飛ばす仕事 [J/m³]: 筋肉・皮膚は強さ 0.5〜1 MPa・伸び 1 前後を何か所も断つ分で 5 MPa、伸びない臓器は 2.5 MPa、骨は伸びずに割れるので 1.5 MPa（曲げの強さ 150 MPa・固さ 15 GPa の弾性の仕事 0.75 MPa と、割れた面を離す分。docs/FIREARMS.md §3）。
    /// </summary>
    public static float TearWork(VoxelMaterial material)
    {
        ArgumentNullException.ThrowIfNull(material);
        return material.Tissue switch
        {
            VoxelTissue.Organ => 2.5e6f,
            VoxelTissue.Bone => 1.5e6f,
            _ => 5e6f,
        };
    }

    /// <summary>
    /// 砕けた組織の破片の大きさ [m]: 1 辺 L に割ると体積あたり 6/L の割れ目ができるので、割れ目を作る仕事（肉・臓器 5 kJ/m²、骨 2 kJ/m²）と、千切るのに使ったエネルギーの密度
    /// <paramref name="density"/> [J/m³] のうち割れ目へ回る分（<see cref="CrackShare"/>、残りは伸びと熱）が釣り合う大きさ。強い弾ほど細かく砕ける。
    /// </summary>
    public static float PieceSize(VoxelMaterial material, float density)
    {
        ArgumentNullException.ThrowIfNull(material);
        return 6f * (material.Tissue == VoxelTissue.Bone ? 2e3f : 5e3f) / MathF.Max(1f, CrackShare * density);
    }

    private const float CrackShare = 0.15f;

    /// <summary>止める力 [N]。<paramref name="solidity"/> はセルに残っている割合（前の弾の穴は抵抗しない）。</summary>
    public static float Resistance(ProjectileSpec spec, float area, float speed, VoxelMechanics material, float solidity = 1f)
        => area * solidity * (FlowPressure(material) + Inertial(spec, speed, material));

    /// <summary>慣性の圧力 ½ ρ C v² [Pa]（物を横へ押しのけて動かす分）。</summary>
    public static float Inertial(ProjectileSpec spec, float speed, VoxelMechanics material)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(material);
        return 0.5f * material.Density * spec.DenseDrag * speed * speed;
    }

    /// <summary>
    /// 材質の中を長さ <paramref name="length"/> [m] 進んだ後の速さ [m/s] と、実際に進んだ長さ（途中で止まれば短い）。m v dv/ds = −F の正確な解なので、
    /// 刻みの大きさに依らない: v² + c = (v₀² + c) e^(−k s)、k = A ρ C ÷ m、c = 2σ ÷ (ρ C)。
    /// </summary>
    public static (float Speed, float Travelled) Through(ProjectileSpec spec, float area, float speed, VoxelMechanics material, float length, float solidity = 1f)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(material);
        var k = area * solidity * material.Density * spec.DenseDrag / spec.Mass;
        var c = 2f * FlowPressure(material) / (material.Density * spec.DenseDrag);
        if (k <= 0f)
        {
            return (speed, length);
        }

        var left = ((speed * speed) + c) * MathF.Exp(-k * length) - c;
        if (left > RestSpeed * RestSpeed)
        {
            return (MathF.Sqrt(left), length);
        }

        return (0f, MathF.Min(length, MathF.Log(1f + (speed * speed / c)) / k));
    }

    /// <summary>材質の中で止まるまでの深さ [m]（弾は潰れない・材質は一様とみる。テストと文書のための目安）。</summary>
    public static float StoppingDepth(ProjectileSpec spec, float speed, VoxelMechanics material)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(material);
        var k = spec.Area * material.Density * spec.DenseDrag / spec.Mass;
        var c = 2f * FlowPressure(material) / (material.Density * spec.DenseDrag);
        return MathF.Log(1f + (speed * speed / c)) / k;
    }

    /// <summary>
    /// 長さ <paramref name="length"/> 進んで潰れた後の断面: 先端の圧力 p が弾の強さ Y を越えた分だけ、1 口径進むごとに p/Y − 1 の割合で広がる（<see cref="MaxUpset"/> まで）。
    /// </summary>
    public static float Upset(ProjectileSpec spec, float area, float speed, VoxelMechanics material, float length)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(material);
        var pressure = FlowPressure(material) + (0.5f * material.Density * speed * speed);
        var over = (pressure / spec.Yield) - 1f;
        return over <= 0f ? area : MathF.Min(MaxUpset * spec.Area, area * (1f + (over * length / spec.Diameter)));
    }

    /// <summary>
    /// 面に入れずに跳ねるか: 法線の向きの速さ <paramref name="normalSpeed"/> だけで食い込む深さが、弾の半径に届かない。角度の閾値は無い（浅い角度・硬い面ほど起きる）。
    /// </summary>
    public static bool Ricochets(ProjectileSpec spec, float area, float normalSpeed, VoxelMechanics material)
    {
        ArgumentNullException.ThrowIfNull(spec);
        var depth = 0.5f * spec.Mass * normalSpeed * normalSpeed / MathF.Max(1e-9f, Resistance(spec, area, normalSpeed, material));
        return depth < 0.5f * spec.Diameter;
    }

    /// <summary>光線が箱（中心が原点、半分の大きさ <paramref name="half"/>）の外から入る所までの距離と、入る面の外向き。当たらない・中から出るなら null。</summary>
    public static (float Distance, Vector3 Normal)? EnterBox(Vector3 origin, Vector3 direction, Vector3 half)
    {
        var (enter, leave, face) = (float.NegativeInfinity, float.PositiveInfinity, Vector3.Zero);
        for (var axis = 0; axis < 3; axis++)
        {
            if (MathF.Abs(direction[axis]) < 1e-9f)
            {
                if (MathF.Abs(origin[axis]) > half[axis])
                {
                    return null;
                }

                continue;
            }

            var sign = MathF.Sign(direction[axis]);
            var near = ((-sign * half[axis]) - origin[axis]) / direction[axis];
            leave = MathF.Min(leave, ((sign * half[axis]) - origin[axis]) / direction[axis]);
            if (near > enter)
            {
                enter = near;
                face = Vector3.Zero;
                face[axis] = -sign;
            }
        }

        return enter >= 0f && enter <= leave ? (enter, face) : null;
    }

    /// <summary>跳ねた後の速度（<paramref name="normal"/> は面から外への単位の向き）。</summary>
    public static Vector3 Bounce(Vector3 velocity, Vector3 normal)
    {
        var into = -Vector3.Dot(velocity, normal);
        if (into <= 0f)
        {
            return velocity;
        }

        var along = velocity + (normal * into);
        var pace = along.Length();
        var kept = pace > 1e-4f ? MathF.Max(0f, pace - (RicochetFriction * (1f + RicochetRestitution) * into)) / pace : 0f;
        return (along * kept) + (normal * (RicochetRestitution * into));
    }

    /// <summary>
    /// 弾の通った後に残る穴の断面 [m²]: 弾そのものの断面と、慣性で押し広げられて戻らなかった分。押し広げる仕事（慣性の力 × 進んだ長さ）は、材質を σ の圧力で広げた
    /// 体積 πR² になる。そのうち千切れて残るのは <see cref="MiniRing.Materials.MaterialTable.CavityShare"/> の割合（伸びて戻る肉は小さく、割れる骨は大きい）。
    /// </summary>
    public static float HoleArea(ProjectileSpec spec, float area, float speed, VoxelMaterial material)
    {
        ArgumentNullException.ThrowIfNull(material);
        var mechanics = material.MechanicsOrDefault;
        var stretched = area * Inertial(spec, speed, mechanics) / FlowPressure(mechanics);
        return area + (stretched * MiniRing.Materials.MaterialTable.CavityShare(material));
    }
}
