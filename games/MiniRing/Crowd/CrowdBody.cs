using MiniRing.Locomotion;

namespace MiniRing.Crowd;

/// <summary>
/// 会場の NPC（店員・客、docs/plans/STAGES_PLAN.md §5.1）の体の調整値: <b>立つときの近道を使わない、すぐ転ぶ体</b>（2026-12-23、ユーザーの指定）。
/// 選手と同じ <see cref="Fighter"/> の道を通る。元は関節の道の体（<see cref="FighterTuning.SupportPairFight"/>）なので、胴のひねりの幅・腕と骨盤のサーボの値も選手の既定と違う
/// （docs/DEBT.md）。ねらって変えたのは次:
/// <list type="number">
/// <item><b>立つ・歩くのは脚の関節トルクだけ</b>（<see cref="FighterTuning.SupportPairFight"/> の層を <see cref="FootDriveKind.Joint"/> で）。選手の立つ近道（ホバー: 外から体を吊る・起こす力）も、
/// この層に残っていた外の力（仮想の足裏の広げ <see cref="LocomotionTuning.AssistSoleMargin"/>）も 0。踏み出しの間も速さの指令を保つ（<see cref="LocomotionTuning.StepKeepsVelocity"/>）ので、
/// 体が足より先へ流れ、約 0.5 m/s でよろよろ進んでは数秒で転ぶ（指令を保たないと 0.2 m/s で、10 秒以上立つ）。</item>
/// <item><b>倒れている・起き上がる間だけ</b>は選手と同じ接地制限付きの力を借りる（<see cref="FighterTuning.JointRiseAssist"/>。体重を持つ分は選手と同じ満額、姿勢・高さ・移動の分が 0.3 倍）: 関節だけで床から立ち上がる動きはまだ解けておらず、
/// 借りないと 1 度転んだ人は二度と起きない（近道、docs/DEBT.md「会場の NPC と店の物」）。</item>
/// <item><b>粗いボクセル</b>（1 辺 <see cref="VoxelScale"/> 倍）: 当たりの計算はセルの数に比例して重い。質量は体積から出るので、体の重さは選手とほぼ同じ。</item>
/// <item><b>頭を打ったときの効き方</b>は実物の人の値（<see cref="HumanConcussionSpin"/>）: 転ぶたびに床で頭を打つので、選手の値のままだと店員は 3 割以上の時間を気を失って過ごした。</item>
/// </list>
/// </summary>
public static class CrowdBody
{
    /// <summary>
    /// ボクセルの 1 辺の倍率。2 倍でセルの数は 1/8（体 1 つの当たりの費用もほぼそれに比例）。3 倍は指・目・顔の層が 1〜2 セルになって形が崩れる
    /// （顔の層は持たない: <see cref="FighterTuning.ModelSubdivisions"/> は描画の細かさで、当たりには響かない）。
    /// </summary>
    public const float VoxelScale = 2f;

    /// <summary>頭（<see cref="CrowdMind"/>）が出す移動の指令 1 の、歩こうとする速さ [m/s]（人の小走り）。体はこの速さを出せない（<see cref="LayerSpeed"/>）。</summary>
    public const float WalkSpeed = 2.2f;

    /// <summary>
    /// 移動の指令 1 を、立つ層の重心の速さの目標へ写す値 [m/s]。測った値（種 1〜3 × 30 秒、NPC 4 人）: 0.3 で 1 人 5 回転んで 55 % の時間立ち、0.45 で 5〜6 回・51 %。
    /// 実際の速さはどちらも約 0.4 m/s（体が目標より先へ流れる）。
    /// </summary>
    public const float LayerSpeed = 0.3f;

    /// <summary>
    /// 立っていない間だけ借りる、選手の姿勢・高さ・移動の力の割合（体重の打ち消しは 0 でなければ満額: <see cref="FighterTuning.HoverGravityShare"/>）。測った値（選手から離れて歩く 9 人 × 20 秒）: 0 は（体重の打ち消しも無くなり）1 度も起きない、0.2〜0.4 は 22〜27 回起き、0.5 で 20 回、
    /// 1 は 9 回で、胴が 90 rad/s で震え（関節の道の力と起こす力が重なって効きすぎる）、振り回された腕が肩からちぎれた（4 本）。
    /// </summary>
    private const float RiseAssist = 0.3f;

    /// <summary>床から立つまでの時間 [s]。選手の 4.2 s は打たれて倒れたボクサーがためらいながら立つ速さ。滑って転んだ人はすぐ立つ。</summary>
    private const float RiseSeconds = 2f;

    /// <summary>
    /// 脳しんとうを起こす頭の回りの速さ [rad/s]: 実物の人の値（docs/DEBT.md「意識」(1)）。選手の 38 は、この体の拳が実物より遅い分（0.66 倍）の割引が入った値で、
    /// 床へ倒れる頭の速さは実物どおりなので割り引かない。選手の拳が NPC に当たったときの効きも、そのぶん（速さの 2 乗で 0.43 倍）弱くなる。
    /// </summary>
    private const float HumanConcussionSpin = 58f;

    /// <summary>NPC の体の調整値（関節の道の体に、試合の調整値 <paramref name="match"/> のボクセルの大きさと意識の戻り、NPC の立ち方を重ねる）。</summary>
    public static FighterTuning For(FighterTuning match)
    {
        ArgumentNullException.ThrowIfNull(match);
        var stand = FighterTuning.SupportPairFight;
        return stand with
        {
            VoxelSize = match.VoxelSize * VoxelScale,
            WalkSpeed = WalkSpeed,
            Locomotion = stand.Locomotion! with
            {
                FootDrive = FootDriveKind.Joint,
                CommandVelocityMax = LayerSpeed,
                AssistSoleMargin = 0f,
                StepKeepsVelocity = true,
            },
            JointRiseAssist = RiseAssist,
            HoverGravityShare = 1f, // 立っている間は補助そのものが 0 なので効かない。立っていない間は選手と同じ満額
            RiseTime = RiseSeconds,
            ConcussionSpin = HumanConcussionSpin,
            ConcussionRecoveryRate = match.ConcussionRecoveryRate,
        };
    }
}
