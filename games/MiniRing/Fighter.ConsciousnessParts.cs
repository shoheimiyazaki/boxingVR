namespace MiniRing;

/// <summary>
/// 意識の内訳（読むだけ。試合の計算には入らない）: 意識 = clamp(脳の組織 × 脳の酸素の働き − 脳しんとう)（<see cref="Fighter.Consciousness"/>）を、
/// 掛かる量・引かれる量と、それぞれが戻るのに何が要るかに分けたもの。調べもの（<c>video --vitals</c>・<c>tools/consciousplot.py</c>）が読む。
/// </summary>
/// <param name="Consciousness">意識（0..1）。</param>
/// <param name="BrainTissue">脳の組織の残りで決まる働き（0..1、ボクセルの脳が削れると下がり、試合の中では戻らない）。</param>
/// <param name="BrainWork">脳の酸素の蓄えで決まる働き（0..1、<see cref="Fighter.BrainPerfusion"/>）。</param>
/// <param name="Clear">脳しんとうが全部引いたときの意識（脳の組織 × 酸素の働き）。待って届く上限。</param>
/// <param name="Concussion">脳しんとう（意識から引かれる量。一定の速さで抜ける）。</param>
/// <param name="RecoverLine">立ち直れる意識の線（<see cref="FighterTuning.KnockoutConsciousness"/>）。</param>
/// <param name="ConcussionToShed">立ち直りの線へ届くまでに抜けなければならない脳しんとう（0 なら脳しんとうは足かせでない）。</param>
/// <param name="WaitSeconds">それが抜けるまでの秒（<see cref="Clear"/> が線に届かないなら無限大: 待っても戻らない）。</param>
/// <param name="BrainOxygen">脳の組織の酸素の蓄え（0..1）。</param>
/// <param name="BrainSupply">脳へ届く酸素（無傷の脳が使う量を 1 とした割合）。</param>
/// <param name="SupplyNeeded">今の脳の酸素を減らさないのに要る届く酸素（使う量 ÷ 取り込む割合）。<see cref="BrainSupply"/> がこれより大きければ蓄えは増える。</param>
/// <param name="SupplyToWake">脳の酸素が 0 の脳を立ち直りの線まで戻すのに要る届く酸素（蓄えが線の働きの所で釣り合う量）。</param>
/// <param name="Pressure">動脈の圧（無傷に対する割合）。</param>
/// <param name="NeckPatency">頭へ入る流れの通り（首の動脈が切れた分だけ減る）。</param>
/// <param name="BloodOxygen">血の酸素で運べる割合（スタミナの蓄え）。</param>
/// <param name="BloodLoss">失った血の割合。</param>
/// <param name="HeartOxygen">心臓の筋肉の酸素の蓄え（0 で心停止）。</param>
/// <param name="BrainDebt">脳の酸素の借り [s]（<see cref="FighterTuning.BrainDebtSeconds"/> で死ぬ）。</param>
/// <param name="BodyLetsStand">脳しんとうが引けば立てる体か（<see cref="Fighter.BodyLetsStand"/>）。</param>
internal readonly record struct ConsciousnessParts(
    float Consciousness, float BrainTissue, float BrainWork, float Clear, float Concussion, float RecoverLine, float ConcussionToShed, float WaitSeconds,
    float BrainOxygen, float BrainSupply, float SupplyNeeded, float SupplyToWake, float Pressure, float NeckPatency, float BloodOxygen, float BloodLoss,
    float HeartOxygen, float BrainDebt, bool BodyLetsStand)
{
    /// <summary>
    /// 今、意識を立ち直りの線の下に押さえている物: <c>none</c>（線より上）・<c>concussion</c>（待てば抜ける）・<c>oxygen</c>（脳へ届く酸素が足りない）・
    /// <c>tissue</c>（脳の組織が削れた。戻らない）。掛け算の 2 つのうち低い方を足かせとする（同じ式を分けただけで、判断には使わない）。
    /// </summary>
    public string Limiter => Consciousness >= RecoverLine ? "none"
        : Clear >= RecoverLine ? "concussion"
        : BrainWork <= BrainTissue ? "oxygen" : "tissue";
}

public sealed partial class Fighter
{
    /// <summary>意識の内訳（<see cref="ConsciousnessParts"/>）。読むだけ。</summary>
    internal ConsciousnessParts ConsciousnessBreakdown()
    {
        var t = _tuning;
        var tissue = Voxels?.BrainFunction(t.BrainHalvingLoss) ?? 1f;
        var work = BrainPerfusion;
        var clear = Math.Clamp(tissue * work, 0f, 1f);
        var line = t.KnockoutConsciousness;
        var shed = MathF.Max(0f, Concussion - (clear - line));
        var wait = clear < line ? float.PositiveInfinity : shed / MathF.Max(1e-6f, t.ConcussionRecoveryRate);

        // 蓄えの増減の式（UpdateCirculation と同じ）: 入る = 届く × (1 + 余地 × (1 − 蓄え))、使う = 基礎 + (1 − 基礎) × 働き。
        var demand = t.BrainBasalDemand + ((1f - t.BrainBasalDemand) * work);
        var needed = demand / (1f + (t.BrainExtractionReserve * (1f - BrainOxygen)));

        // 立ち直りの線（組織の残りで割った酸素の働き）に要る蓄えで、入る = 使うになる届く量。
        var workToWake = tissue > 0f ? Math.Clamp(line / tissue, 0f, 1f) : 1f;
        var oxygenToWake = OxygenForWork(workToWake, t);
        var wakeDemand = t.BrainBasalDemand + ((1f - t.BrainBasalDemand) * workToWake);
        var toWake = tissue > 0f && line <= tissue ? wakeDemand / (1f + (t.BrainExtractionReserve * (1f - oxygenToWake))) : float.PositiveInfinity;

        return new ConsciousnessParts(
            Consciousness, tissue, work, clear, Concussion, line, shed, wait,
            BrainOxygen, BrainSupply, needed, toWake, ArterialPressure, Voxels is { } body ? NeckPatency(body) : 1f, BrainBloodOxygen, BloodLoss,
            HeartOxygen, BrainDebt, BodyLetsStand);
    }

    /// <summary><see cref="BrainWorkOf"/> の逆（なめらかな段の逆を二分で）: 働き <paramref name="work"/> を出す脳の酸素の蓄え。</summary>
    internal static float OxygenForWork(float work, FighterTuning tuning)
    {
        var lo = 0f;
        var hi = 1f;
        for (var i = 0; i < 30; i++)
        {
            var mid = 0.5f * (lo + hi);
            if (BrainWorkOf(mid, tuning) < work)
            {
                lo = mid;
            }
            else
            {
                hi = mid;
            }
        }

        return hi;
    }
}
