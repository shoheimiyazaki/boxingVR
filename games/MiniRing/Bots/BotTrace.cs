namespace MiniRing.Bots;

/// <summary>
/// ボットの判断の記録の受け口（docs/BOT_TRACE.md）。<see cref="BoxerBot.Trace"/> に付けると、Read のたびに <see cref="Step"/>、
/// 乱数で選ぶ所（確率の関門・重みつきの選択）のたびに <see cref="Choice"/> が呼ばれる。
/// 読むだけ: 付けても外しても、ボットの判断・乱数の消費・数値はビット単位で同じ（BotTraceTests が確かめる）。
/// </summary>
internal interface IBotTraceSink
{
    public void Step(in BotTraceStep step);

    public void Choice(in BotTraceChoice choice);
}

/// <summary>Read 1 回（物理の 1 歩）ごとの、判断の材料。値はボットがすでに持っているものの写し（長さは腕の長さ <see cref="Reach"/> 倍で出すものと [m] で出すものを分ける）。</summary>
/// <param name="Index">ボットが何回目の Read か（0 から）。</param>
/// <param name="Time">ボットが受けた時間の合計 [s]（Read の dt の和）。</param>
/// <param name="Distance">届く間合い [m]（<see cref="ReachGap.ToOpponent"/>、スタイルの間合いの値と同じ測り方）。</param>
/// <param name="Reach">腕の長さ [m]。</param>
/// <param name="Desired">足の運びが最後に目指した距離（腕の長さ倍）。<see cref="Distance"/> / <see cref="Reach"/> と比べる。</param>
/// <param name="RestNeed">休む度合い（0..1）。</param>
/// <param name="Danger">間合いの層の危険度。</param>
/// <param name="Opening">相手の開き（0..1、弱った相手を詰める層）。</param>
/// <param name="Plan">戦略の層のこの歩の答え（層が無ければ null）。</param>
/// <param name="Defending">守りの最中か。</param>
/// <param name="Attacking">打ちに行っている・連打中・拳が出ているか。</param>
/// <param name="Defense">守りの最中ならその技（なければ None）。</param>
/// <param name="Combo">連打の名前（なければ null）。</param>
/// <param name="ComboStep">連打の何発目か（0 から）。</param>
/// <param name="Kick">蹴りの最中ならその技。</param>
/// <param name="Elbow">肘の最中ならその技。</param>
/// <param name="WantAttack">打ちに行くと決めて近づいている最中か。</param>
/// <param name="Cooldown">次の攻めまでの間 [s]（負なら攻められる）。</param>
/// <param name="Stamina">自分のスタミナ（0..1）。</param>
/// <param name="Faintness">自分の意識の薄れ（0..1）。</param>
/// <param name="Forecast">相手の次の拳の読み（<see cref="OpponentRead.Predict"/>）: 確からしさ・体の手がかり・来そうな手と種類。</param>
internal readonly record struct BotTraceStep(
    int Index,
    float Time,
    float Distance,
    float Reach,
    float Desired,
    float RestNeed,
    float Danger,
    float Opening,
    PlanChoice? Plan,
    bool Defending,
    bool Attacking,
    Defense Defense,
    string? Combo,
    int ComboStep,
    KickTechnique? Kick,
    ElbowTechnique? Elbow,
    bool WantAttack,
    float Cooldown,
    float Stamina,
    float Faintness,
    OpponentRead.Forecast Forecast);

/// <summary>
/// 乱数で選ぶ所 1 回の記録。確率の関門（<see cref="Candidates"/> が空）は <see cref="Probability"/> と引いた <see cref="Draw"/> を比べ、
/// 引いた値が確率より小さければ「pass」（コードの <c>draw &lt; p</c>）、以上なら「fail」を <see cref="Chosen"/> に入れる。
/// 重みつきの選択は候補と重み（<see cref="Weights"/>）と、選んだ候補（<see cref="Chosen"/>）を持つ（選んだ候補は必ず <see cref="Candidates"/> の中）。
/// </summary>
/// <param name="Kind">選ぶ所の種類（defense / combo / kick / elbow、関門は gate:defense-rate など）。</param>
/// <param name="Time">ボットが受けた時間の合計 [s]。</param>
/// <param name="Context">選ぶ文脈（守りなら来る拳の種類など）。なければ空。</param>
/// <param name="Probability">関門の確率（重みつきの選択は NaN）。</param>
/// <param name="Draw">引いた乱数（重みつきは合計を掛ける前の 0..1。選ぶ前に合計が 0 で引かなかったときは NaN）。</param>
/// <param name="Candidates">候補の名前（関門は空）。</param>
/// <param name="Weights">候補の重み（<see cref="Candidates"/> と同じ並び）。</param>
/// <param name="Chosen">選んだ候補の名前（関門は pass / fail）。</param>
internal readonly record struct BotTraceChoice(
    string Kind,
    float Time,
    string Context,
    float Probability,
    float Draw,
    string[] Candidates,
    float[] Weights,
    string Chosen)
{
    /// <summary>重みつきの選択か（候補を持つか）。</summary>
    public bool IsWeighted => Candidates.Length > 0;

    /// <summary>選んだ結果の起きやすさ: 重みつきなら選んだ候補の重み / 合計、関門なら結果の側の確率（pass なら p、fail なら 1 − p）。選ぶ所が見つからなければ NaN。</summary>
    public float ChosenLikelihood
    {
        get
        {
            if (!IsWeighted)
            {
                return Chosen == "pass" ? Probability : 1f - Probability;
            }

            var total = 0f;
            var chosen = float.NaN;
            for (var i = 0; i < Candidates.Length; i++)
            {
                total += Weights[i];
                if (Candidates[i] == Chosen)
                {
                    chosen = Weights[i];
                }
            }

            return total > 0f ? chosen / total : float.NaN;
        }
    }
}
