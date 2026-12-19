namespace MiniRing.Crowd;

/// <summary>
/// 会場の NPC（店員・野次馬、docs/plans/STAGES_PLAN.md §5.1）の体の調整値。選手と同じ <see cref="Fighter"/> の道を通り、違いは 2 つだけ:
/// <list type="number">
/// <item><b>脚の関節トルクで立つ・歩く</b>（釣り合いの「関節の道」: 部品を積んだ層 <c>Components</c> の下を <see cref="Locomotion.FootDriveKind.Joint"/>、
/// docs/plans/BALANCE_CAMPAIGN.md §2）。試合の体としては採らなかった（打たれずに倒れる・前の押しに弱い）が、障害物としてはそれが働く
/// （ユーザーの判断、2026-12-11）: 押されれば踏み出し、踏み外せば転び、倒れれば体の張りの許す高さまで起き上がろうとする。上の層の値は
/// <see cref="FighterTuning.SupportPairFight"/> と同じ（踏み出し・捕捉点・指令の速さ）で、床の力の出し方だけを関節の道にした。</item>
/// <item><b>粗いボクセル</b>（<see cref="FighterTuning.VoxelSize"/> を <see cref="VoxelScale"/> 倍）: 当たりの計算はセルの数に比例して重いので、障害物の体は
/// 1 辺 2 倍（セルの数 1/8）にする。質量は今まで通りボクセルの体積から出る（<c>BodyMassTable</c>、CLAUDE.md §1.7）ので、体の重さは選手とほぼ同じ。</item>
/// </list>
/// 暴れる力の上限は選手と同じ筋の断面（関節トルクの上限 <c>GetLegTorqueLimits</c>）で、外から足す力は層の仮想の足裏の広げ（DEBT「仮想の足裏の広げ」）だけ。
/// 近道は docs/DEBT.md「会場の NPC」。
/// </summary>
public static class CrowdBody
{
    /// <summary>
    /// ボクセルの 1 辺の倍率。2 倍でセルの数は 1/8（体 1 つの当たりの費用もほぼそれに比例）。3 倍は指・目・顔の層が 1〜2 セルになって形が崩れる
    /// （顔の層は持たない: <see cref="FighterTuning.ModelSubdivisions"/> は描画の細かさで、当たりには響かない）。
    /// </summary>
    public const float VoxelScale = 2f;

    /// <summary>NPC の体の調整値（試合の調整値 <paramref name="match"/> の物理の世界の値に、立つ層とボクセルの粗さを重ねる）。</summary>
    public static FighterTuning For(FighterTuning match)
    {
        ArgumentNullException.ThrowIfNull(match);
        var stand = FighterTuning.SupportPairFight;
        return stand with
        {
            VoxelSize = match.VoxelSize * VoxelScale,
            Locomotion = stand.Locomotion! with { FootDrive = Locomotion.FootDriveKind.Joint },
            // 疲れは選手と同じ道を通す（NPC も息が上がる）。意識の飛び方も同じ式（体が同じなので同じ一撃で同じだけ効く）。
            ConcussionSpin = match.ConcussionSpin,
        };
    }
}
