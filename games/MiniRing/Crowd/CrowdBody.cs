namespace MiniRing.Crowd;

/// <summary>
/// 会場の NPC（店員・客、docs/plans/STAGES_PLAN.md §5.1）の体の調整値: <b>足で支えられる分だけで立つ、歩けるけれど転ぶ体</b>（2026-12-23、ユーザーの指定:
/// ボクサーの近道ありの体と、関節だけで立つ体の間の安定さ）。選手と同じ <see cref="Fighter"/> の道を通り、ねらって変えたのは次だけ:
/// <list type="number">
/// <item><b>立たせる外の力は、足の裏が床から出せる分まで</b>（<see cref="SupportModel.SoftCop"/>）: 起こすねじりは床反力の作用点が足裏の中に収まる分、水平の力は摩擦まで。
/// 捕捉点が足の外へ出ると、脚の長さ × <see cref="CatchShare"/> の所で支えが無くなり、そのまま物理で崩れる。選手の体（外の力の制限なし）は 2.2 m/s で押しても倒れない。</item>
/// <item><b>足を上げて踏み出す</b>（<see cref="FootworkTuning"/>）: 選手の足は床を滑って付いてくる（1.1 m/s）。この体は 1 秒に 3 歩、足を 11〜14 cm 上げて前へ置き、着いた足はあまり滑らない（0.3〜0.4 m/s）。</item>
/// <item><b>脚の関節を固く</b>（<see cref="LegHz"/>）・腰の高さを歩いても落とさない（<see cref="FighterTuning.StandHeightFloor"/>）: ボクサーの構えでなく、伸びた脚で歩く。</item>
/// <item><b>粗いボクセル</b>（1 辺 <see cref="VoxelScale"/> 倍）: 当たりの計算はセルの数に比例して重い。質量は体積から出るので、体の重さは選手とほぼ同じ。</item>
/// <item><b>頭を打ったときの効き方</b>は実物の人の値（<see cref="HumanConcussionSpin"/>）: 転ぶと床で頭を打つので、選手の値のままだと長く気を失う。</item>
/// </list>
/// 残る近道は、腰を吊る縦の力（平均で体重の 16 %）と、足裏が出せる分の中の起こすねじり（docs/DEBT.md「会場の NPC と店の物」）。
/// </summary>
/// <remarks>
/// 測った値（<c>CrowdGaitProbe</c>: 5 人がトレイを持って 20 s 歩く・5 方向へ押す）: 歩く速さ 0.85 m/s・立っている時間 100 %・トレイ 5/5・関節の開き 1 cm まで。押しは 0.6 m/s で 0/5、
/// 1.0 で 2/5、1.5 で 3/5、2.2 で 4/5 が転ぶ。関節だけで立つ前の体は 0.46 m/s・43 %・トレイ 0/3 で、0.6 m/s の押しで転んだ。
/// </remarks>
public static class CrowdBody
{
    /// <summary>ボクセルの 1 辺の倍率。2 倍でセルの数は 1/8（体 1 つの当たりの費用もほぼそれに比例）。3 倍は指・目・顔の層が 1〜2 セルになって形が崩れる。</summary>
    public const float VoxelScale = 2f;

    /// <summary>頭（<see cref="CrowdMind"/>）が出す移動の指令 1 の、歩こうとする速さ [m/s]（人の小走り）。</summary>
    public const float WalkSpeed = 2.2f;

    /// <summary>
    /// 捕捉点が足の外へこの割合 × 脚の長さだけ出ると、立たせる力が無くなる（転びやすさの連続なつまみ）。0.35 は脚の 1/3（約 30 cm）で、1 歩で取り戻せる限りに近い。
    /// 0.6 は 1.5 m/s の押しでもほとんど転ばず、0.2 はトレイを持って曲がるだけで転んだ。
    /// </summary>
    private const float CatchShare = 0.35f;

    /// <summary>股・膝・足首の関節の固さ [Hz]。選手の値では、足を上げて踏み出す脚の関節が 10 cm 以上開いて、膝が外れて見えた。30 で 1 cm まで。</summary>
    private const float LegHz = 30f;

    /// <summary>踏み出す足の高さ [m]・踏み出しの時間 [s]（人の歩きの 1 歩 0.35 s のうち、宙にある時間）。</summary>
    private const float StepLift = 0.16f;
    private const float StepSeconds = 0.285f;

    /// <summary>床から立つまでの時間 [s]。選手の 4.2 s は打たれて倒れたボクサーがためらいながら立つ速さ。滑って転んだ人はすぐ立つ。</summary>
    private const float RiseSeconds = 2f;

    /// <summary>
    /// 脳しんとうを起こす頭の回りの速さ [rad/s]: 実物の人の値（docs/DEBT.md「意識」(1)）。選手の 38 は、この体の拳が実物より遅い分（0.66 倍）の割引が入った値で、
    /// 床へ倒れる頭の速さは実物どおりなので割り引かない。選手の拳が NPC に当たったときの効きも、そのぶん（速さの 2 乗で 0.43 倍）弱くなる。
    /// </summary>
    private const float HumanConcussionSpin = 58f;

    /// <summary>NPC の体の調整値（試合の調整値 <paramref name="match"/> のボクセルの大きさと意識の戻りに、体格 <paramref name="build"/> と NPC の立ち方を重ねる）。</summary>
    public static FighterTuning For(FighterTuning match, BodyBuild? build = null)
    {
        ArgumentNullException.ThrowIfNull(match);
        var body = FighterTuning.Default;
        return body with
        {
            Build = build ?? body.Build,
            VoxelSize = match.VoxelSize * VoxelScale,
            WalkSpeed = WalkSpeed,
            SupportModel = SupportModel.SoftCop,
            SupportRecovery = CatchShare,
            HipJointHz = LegHz,
            KneeJointHz = LegHz,
            AnkleJointHz = LegHz,
            HoverLegHeightTarget = 1f,
            StandHeightFloor = 0.95f,
            Footwork = body.Footwork with
            {
                StepLift = StepLift,
                StepThreshold = 0.2f,
                StepPeriod = 0.35f,
                StepTimeMin = 0.55f * StepSeconds,
                StepTimeMax = StepSeconds,
                MaxLookahead = 0.45f,
                Lookahead = 0.7f,
                KneeBendDegrees = 10f,
            },
            RiseTime = RiseSeconds,
            ConcussionSpin = HumanConcussionSpin,
            ConcussionRecoveryRate = match.ConcussionRecoveryRate,
        };
    }
}
