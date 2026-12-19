namespace MiniRing.Audio;

/// <summary>
/// 一撃が体に残した傷の量（どれも 0..1 の連続量。種類で分けず、物理と材料の結果の量から鳴らす）。
/// </summary>
/// <param name="Concussion">その歩で頭のねじれが飛ばした意識の量（<see cref="Fighter.StepConcussion"/>。1 で意識が全部飛ぶ）。</param>
/// <param name="BoneCells">この一撃で砕けた骨のセルの数。</param>
/// <param name="OrganCells">この一撃で砕けた臓器（心臓・肺・肝臓・腸・脳）のセルの数。</param>
/// <param name="CutCells">刃（圧力を狭い所へ集めた接触）が断ったセルの数（<see cref="WeaponHitEvent.CutCells"/>。打撲で潰したセルは数えない）。</param>
public readonly record struct Injury(float Concussion = 0f, int BoneCells = 0, int OrganCells = 0, int CutCells = 0)
{
    public bool IsNone => !(Concussion > 0f) && BoneCells <= 0 && OrganCells <= 0 && CutCells <= 0;
}

/// <summary>
/// 試合の流れを変える傷の音（素材ファイルなし・決定的）。主音（<see cref="HitSound"/>）に同時に重ね、普通の当たりと聞き分けられるようにする。
/// 形は生成 AI（Woosh）で作ったお手本を測った値に合わせた（お手本は試合に入れない。物差しは Woosh リポジトリの features.py）:
/// <list type="bullet">
/// <item>骨が砕ける（骨折）: 0.3〜0.45 s に、2 kHz より上が多い鋭い割れが 3〜4 個連なる。</item>
/// <item>意識が飛ぶ（あごへのクリーンヒット）: 0.5 s 前後の、250 Hz より下が 8 割の音程の無い低い響き（周期のある「ブーン」は声に聞こえたので使わない）。</item>
/// <item>臓器が潰れる: 0.35〜0.55 s の、重心 300〜600 Hz の湿った音。</item>
/// <item>刃が肉を断つ: 0.15〜0.5 s の、2 kHz より上が 7 割以上・250 Hz より下が 1 割未満の「シュッ」（お手本: 刀で斬る・断ち切る・突く・引き抜く・鎌…）。
/// 断ったセルが多いほど、打撃の低い「ゴッ」を弱める（刃は体を押すより断って通り抜ける）。</item>
/// </list>
/// どの層も量が 0 なら何も足さない（普通の当たりの音は前と同じ）。量が増えるほど大きく・少し長くなるだけで、段差は無い。
/// </summary>
public static class InjurySound
{
    private const int SampleRate = HitSound.SampleRate;

    /// <summary>
    /// 量の半分の点: 意識 0.25（実際の試合の頭への当たりの多くは 0.02〜0.1、試合を変える一撃は 0.4〜0.6: 前者は小さく、後者は 6〜7 割の大きさ）、骨 3 セル・臓器 4 セル（1 つのセルの欠けでは小さく、
    /// 骨が断たれる・臓器が潰れる数になると頭打ち）。音の大きさの割り当てで、発音を切る閾値ではない。
    /// </summary>
    private const float ConcussionHalf = 0.25f;

    private const float BoneHalf = 3f;

    private const float OrganHalf = 4f;

    /// <summary>斬る量の半分の点 [セル]（刃が皮膚をかすめて数セル断つ当たりは小さく、肉を深く断つ当たりで頭打ち）。</summary>
    private const float CutHalf = 8f;

    /// <summary>斬る層の大きさと、斬る量 1 のときに打撃の芯（低い「ゴッ」と鋭い層）を弱める割合（刃が通り抜けても、当たった瞬間の衝撃は少し残る）。</summary>
    private const float SliceGain = 1.0f;

    private const float CoreYield = 0.75f;

    /// <summary>断った量 1 のときの「シュッ」の音量（ピーク）。主音の上限 0.95 の半分ほど: 刃が肉を通る音は骨が砕ける・意識が飛ぶ音より小さい（お手本でも静か）。</summary>
    private const float SliceLoudness = 0.4f;

    /// <summary>
    /// 深く断った（量 1）ときの音量の上限。音量は断った量の 2 乗で伸ばす（<see cref="CutLoudness"/>）: 浅い断ち・かすりは小さいまま、
    /// 肉を深く断った一撃は骨が砕ける音と同じほど大きく鳴る（有効打と軽い当たりの差を大きくする。ユーザー 2026-12-19「斬られた重大さが伝わらない」）。
    /// </summary>
    private const float DeepSliceLoudness = 0.9f;

    /// <summary>
    /// 肉の厚み（低中域の濡れた胴）。刃が肉を押し分けて通る重さ: 帯の中心 [Hz]（深いほど下がる 700 → 400）、減衰 [s]（浅い 0.04 → 深い 0.16）、
    /// 層の中の大きさ（断った量の 1.3 乗で伸ばす: かすりにはほぼ無く、深い断ちで「ザクッ」と重い）。峰（断ち量 0）には付かない（打撃のまま）。
    /// </summary>
    private const float FleshBodyShallowHz = 700f;

    private const float FleshBodyDeepHz = 400f;

    private const float FleshBodyShallowDecay = 0.04f;

    private const float FleshBodyDeepDecay = 0.16f;

    private const float FleshBodyGain = 9f;

    /// <summary>
    /// 濡れた「グチュッ」（ユーザー 2026-12-19「もっと湿った音に」）: 肉の厚みに、揺れる 2 極の共鳴（臓器の湿った音と同じ作り）を、
    /// 10〜30 ms の粒で刻んで重ねる。帯の中心 [Hz]（揺れる幅 ±40 %）・大きさ・粒の音量の下限（粒の間で一度ほぼ無音になる = ぬめりの切れ目）・
    /// 尾の長さ（深いほど長い: 肉から刃が抜けるまでぬめる）。大きさは断った量の 1.3 乗（かすりには付かない）。
    /// </summary>
    private const float WetResonanceHz = 650f;

    private const float WetResonanceGain = 0.55f;

    private const float WetGrainFloor = 0.15f;

    private const float WetTailShallowSeconds = 0.05f;

    private const float WetTailDeepSeconds = 0.2f;

    /// <summary>「シュッ」の長さ [s]（浅い 0.15 → 深い 0.45）、高域通過の下端 [Hz]、帯の中心 [Hz]（深く断つほど少し下がる: 4.5 → 2.8 kHz。お手本の重心 3〜5.5 kHz に合わせた）。</summary>
    private const float ShallowSliceSeconds = 0.15f;

    private const float DeepSliceSeconds = 0.45f;

    private const float SliceCutHz = 2000f;

    private const float ShallowSliceHz = 4500f;

    private const float DeepSliceHz = 2800f;

    /// <summary>濡れた肉が裂ける中域の帯 [Hz]（お手本の刀で斬る音は 0.4〜2 kHz にも 4〜9 割）。</summary>
    private const float SliceWetHz = 1200f;

    /// <summary>層の大きさ（主音のピークを 1 としたとき）。主音より目立つ大きさにして、聞き分けられるようにする。</summary>
    private const float BoomGain = 1.4f;

    private const float CrackGain = 2f;

    private const float SquishGain = 1.3f;

    // ── 意識が飛ぶ低い響き（お手本: 0.49 s・250 Hz より下が 85 %・声らしさ 0）──

    /// <summary>低い響きの帯の上端 [Hz]（2 段の低域通過。軽い 220 → 重い 140 Hz）と、響きの長さ（減衰 [s]、軽い 0.08 → 重い 0.14）。</summary>
    private const float LightBoomCutHz = 180f;

    private const float HeavyBoomCutHz = 120f;

    private const float LightBoomDecay = 0.12f;

    private const float HeavyBoomDecay = 0.2f;

    /// <summary>低い響きの立ち上がり [s] と頭打ちのまま保つ時間 [s]（お手本は 30〜120 ms がいちばん大きい）。</summary>
    private const float BoomAttack = 0.006f;

    private const float BoomHold = 0.12f;

    /// <summary>頭の骨が受けた最初の「ガツッ」（1〜4 kHz の短い破裂）の大きさと減衰 [s]。低い響きだけだと普通の重い当たりに埋もれる。</summary>
    private const float BoomKnockGain = 0.3f;

    private const float BoomKnockDecay = 0.012f;

    // ── 骨が砕ける割れの連なり（お手本: 0.3〜0.45 s・2 kHz より上が多い・3〜4 個）──

    /// <summary>割れの数（軽い 3 → 重い 4）と、割れの間 [s]（40〜120 ms。後ほど開く）。</summary>
    private const float CrackSpacingMin = 0.07f;

    private const float CrackSpacingMax = 0.14f;

    /// <summary>1 つの割れ: 高域通過の下端 [Hz]・破裂の減衰 [s]・割れ離れる木のような共鳴（2〜5 kHz）の減衰 [s]。</summary>
    private const float CrackCutHz = 1800f;

    private const float CrackBurstDecay = 0.004f;

    private const float CrackRingDecay = 0.01f;

    /// <summary>後の割れほど小さい（1 つごとの倍率）。</summary>
    private const float CrackFalloff = 0.85f;

    // ── 臓器が潰れる湿った音（お手本: 0.37〜0.56 s・重心 300〜600 Hz）──

    /// <summary>湿った音の長さ [s]（軽い 0.3 → 重い 0.5）と、帯の中心 [Hz]（揺れる 2 極の共鳴）。</summary>
    private const float LightSquishSeconds = 0.35f;

    private const float HeavySquishSeconds = 0.5f;

    private const float SquishCenterHz = 380f;

    /// <summary>量 0..1（半分の点 <paramref name="half"/>、x/(x+half)）。</summary>
    public static float Amount(float x, float half) => x <= 0f ? 0f : x / (x + half);

    public static float ConcussionAmount(Injury injury) => Amount(injury.Concussion, ConcussionHalf);

    public static float BoneAmount(Injury injury) => Amount(injury.BoneCells, BoneHalf);

    public static float OrganAmount(Injury injury) => Amount(injury.OrganCells, OrganHalf);

    public static float CutAmount(Injury injury) => Amount(injury.CutCells, CutHalf);

    /// <summary>
    /// 主音 <paramref name="core"/>（ピークが 1 前後）に傷の層を足した新しい列を返す（長さは長い方）。傷が無ければ <paramref name="core"/> をそのまま返す。
    /// 乱数は主音とは別の種から（傷が無いときの主音を変えない）。
    /// </summary>
    public static float[] Layer(float[] core, Injury injury, int seed)
    {
        ArgumentNullException.ThrowIfNull(core);
        if (injury.IsNone)
        {
            return core;
        }

        var boom = ConcussionAmount(injury);
        var bone = BoneAmount(injury);
        var organ = OrganAmount(injury);
        var cut = CutAmount(injury);
        var random = new Random(unchecked((seed * 7919) + 104729));
        var layers = new List<float[]>();
        if (boom > 0f)
        {
            layers.Add(Scaled(Boom(boom, random), BoomGain * boom));
        }

        if (bone > 0f)
        {
            layers.Add(Scaled(Cracks(bone, random), CrackGain * bone));
        }

        if (organ > 0f)
        {
            layers.Add(Scaled(Squish(organ, random), SquishGain * organ));
        }

        if (cut > 0f)
        {
            layers.Add(Scaled(Slice(cut, random), SliceGain * cut));
        }

        if (layers.Count == 0)
        {
            return core;
        }

        var length = Math.Max(core.Length, layers.Max(l => l.Length));
        var mixed = new float[length];
        var coreGain = 1f - (CoreYield * cut);
        for (var n = 0; n < core.Length; n++)
        {
            mixed[n] = core[n] * coreGain;
        }

        foreach (var layer in layers)
        {
            for (var n = 0; n < layer.Length; n++)
            {
                mixed[n] += layer[n];
            }
        }

        return mixed;
    }

    /// <summary>
    /// 傷の層だけの音（16-bit モノラル）。打撃の確定しない砕け（刃が通り抜けた・接触だけで砕けた）に使う。音量は傷の大きさで連続に決める。
    /// </summary>
    public static byte[] Synthesize(Injury injury, int seed) => injury.IsNone
        ? []
        : HitSound.ToPcm16(Layer([], injury, seed), CutLoudness(Severity(injury) > 0f ? 0.35f + (0.6f * Severity(injury)) : 0f, injury)); // 肉だけの断ちは断った量だけで（数セルなら背景ほど）

    /// <summary>
    /// 刃の当たりの音量: 断った量 c で、打撃の大きさ（当たりの速さ・運動量から）を c に比べて弱め、断った量の分を足す
    /// （<c>L·(1 − 0.75c) + 0.4c</c>）。かすった当たりは打撃のまま小さく、深く断つほど断った量で決まる（速く振っても断たなければ大きく鳴らない）。
    /// c = 0 で打撃のまま（連続）。
    /// </summary>
    public static float CutLoudness(float loudness, Injury injury)
    {
        var cut = CutAmount(injury);
        return (loudness * (1f - (CoreYield * cut))) + (Lerp(SliceLoudness, DeepSliceLoudness, cut) * cut * cut);
    }

    /// <summary>傷の層だけの大きさ 0..1（いちばん大きい層の量）。主音の音量を、傷が大きい一撃では軽い当たりでも下げすぎないのに使う。</summary>
    public static float Severity(Injury injury) =>
        MathF.Max(ConcussionAmount(injury), MathF.Max(BoneAmount(injury), OrganAmount(injury)));

    /// <summary>
    /// 音程の無い低い響き: 白色雑音を 2 段の低域通過で絞り、立ち上がって少し保ってから消える。正弦を使わない（周期があると声に聞こえる）。
    /// 頭に「ガツッ」と短い中域の破裂を乗せる。ピークを 1 にそろえて返す。
    /// </summary>
    internal static float[] Boom(float amount, Random random)
    {
        var decay = Lerp(LightBoomDecay, HeavyBoomDecay, amount);
        var samples = new float[(int)(SampleRate * (BoomAttack + BoomHold + (decay * 4.6f)))];
        var cut = HitSound.LogLerp(LightBoomCutHz, HeavyBoomCutHz, amount);
        var low1 = Biquad.LowPass(cut);
        var low2 = Biquad.LowPass(cut);
        var knock = Biquad.BandPass(2000f, 0.6f);
        for (var n = 0; n < samples.Length; n++)
        {
            var t = n / (float)SampleRate;
            var white = (random.NextSingle() * 2f) - 1f;
            var rumble = low2.Process(low1.Process(white)) * StrikeRecipes.Envelope(t, BoomAttack, BoomHold, decay);
            var hit = knock.Process(white) * MathF.Exp(-t / BoomKnockDecay) * BoomKnockGain;
            samples[n] = rumble + hit;
        }

        return Normalized(samples);
    }

    /// <summary>
    /// 骨の割れの連なり: 高域の広い破裂と、割れ離れる短い共鳴を、40〜120 ms ずつ開けて 3〜4 個。後ほど小さい。ピークを 1 にそろえて返す。
    /// </summary>
    internal static float[] Cracks(float amount, Random random)
    {
        var count = 3 + (int)MathF.Round(amount);
        var starts = new float[count];
        for (var c = 1; c < count; c++)
        {
            starts[c] = starts[c - 1] + Lerp(CrackSpacingMin, CrackSpacingMax, (c - 1f) / Math.Max(1f, count - 2f)) * (0.8f + (0.4f * random.NextSingle()));
        }

        var samples = new float[(int)(SampleRate * (starts[^1] + (CrackRingDecay * 6f)))];
        for (var c = 0; c < count; c++)
        {
            var at = (int)(starts[c] * SampleRate);
            var gain = MathF.Pow(CrackFalloff, c);
            var high = Biquad.HighPass(CrackCutHz * (0.8f + (0.4f * random.NextSingle())));
            var ringHz = 2000f + (3000f * random.NextSingle());
            var end = Math.Min(samples.Length, at + (int)(SampleRate * CrackRingDecay * 6f));
            for (var n = at; n < end; n++)
            {
                var t = (n - at) / (float)SampleRate;
                var burst = high.Process((random.NextSingle() * 2f) - 1f) * 2f * MathF.Exp(-t / CrackBurstDecay);
                var ring = MathF.Sin(2f * MathF.PI * ringHz * t) * MathF.Exp(-t / CrackRingDecay) * 0.5f;
                samples[n] += (burst + ring) * gain;
            }
        }

        return Normalized(samples);
    }

    /// <summary>
    /// 臓器が潰れる湿った音: 300〜700 Hz を揺れる 2 極の共鳴に通した雑音を、つぶれる粒（音量の跳ね）で刻み、低い重さを少し足す。
    /// ピークを 1 にそろえて返す。
    /// </summary>
    internal static float[] Squish(float amount, Random random)
    {
        var seconds = Lerp(LightSquishSeconds, HeavySquishSeconds, amount);
        var samples = new float[(int)(SampleRate * seconds)];
        var wobble = 5f + (4f * random.NextSingle());
        var body = Biquad.LowPass(250f);
        float y1 = 0f, y2 = 0f, grain = 0f, grainTarget = 0f;
        var grainAlpha = 1f - MathF.Exp(-2f * MathF.PI * 120f / SampleRate);
        var nextGrain = 0;
        for (var n = 0; n < samples.Length; n++)
        {
            var t = n / (float)samples.Length;
            if (n >= nextGrain)
            {
                grainTarget = random.NextSingle() < 0.7f ? 0.5f + (0.5f * random.NextSingle()) : 0.1f;
                nextGrain = n + (int)(SampleRate * Lerp(0.006f, 0.03f, t) * (0.5f + random.NextSingle()));
            }

            grain += grainAlpha * (grainTarget - grain);
            var envelope = MathF.Min(1f, t / 0.03f) * MathF.Pow(1f - t, 1.6f);
            var frequency = SquishCenterHz * (1f + (0.35f * MathF.Sin(2f * MathF.PI * wobble * t))) * (1.15f - (0.35f * t));
            const float r = 0.9f;
            var a1 = 2f * r * MathF.Cos(2f * MathF.PI * frequency / SampleRate);
            var white = (random.NextSingle() * 2f) - 1f;
            var y = white + (a1 * y1) - (r * r * y2);
            y2 = y1;
            y1 = y;
            samples[n] = ((y * 0.12f) + (body.Process(white) * 1.8f)) * grain * envelope;
        }

        return Normalized(samples);
    }

    /// <summary>
    /// 刃が肉を断つ「シュッ」: 白色雑音を高域通過と、深さで下がる帯に通し、肉の繊維が切れていく細かい粒（2〜8 ms の音量の跳ね）で刻む。
    /// 頭は 3 ms で立ち上がり（v7: 当たった瞬間に始める）、断ち終わるまで細くなって消える。ピークを 1 にそろえて返す。
    /// </summary>
    internal static float[] Slice(float amount, Random random)
    {
        var seconds = Lerp(ShallowSliceSeconds, DeepSliceSeconds, amount);
        var samples = new float[(int)(SampleRate * seconds)];
        var high1 = Biquad.HighPass(SliceCutHz);
        var high2 = Biquad.HighPass(SliceCutHz);
        var band = Biquad.BandPass(HitSound.LogLerp(ShallowSliceHz, DeepSliceHz, amount), 0.8f);
        var wet = Biquad.BandPass(SliceWetHz, 0.7f);
        var bodyHz = HitSound.LogLerp(FleshBodyShallowHz, FleshBodyDeepHz, amount);
        var bodyBand = Biquad.BandPass(bodyHz, 0.6f);
        var bodyLow = Biquad.LowPass(bodyHz * 2.2f);
        var bodyDecay = Lerp(FleshBodyShallowDecay, FleshBodyDeepDecay, amount);
        var bodyGain = FleshBodyGain * MathF.Pow(amount, 1.3f);
        var wetGain = WetResonanceGain * bodyGain;
        var wetTail = Lerp(WetTailShallowSeconds, WetTailDeepSeconds, amount);
        var wobble = 6f + (5f * random.NextSingle());
        var squishAlpha = 1f - MathF.Exp(-2f * MathF.PI * 150f / SampleRate);
        float y1 = 0f, y2 = 0f, squish = 1f, squishTarget = 1f;
        var nextSquish = 0;
        var grainAlpha = 1f - MathF.Exp(-2f * MathF.PI * 400f / SampleRate);
        float grain = 0f, grainTarget = 1f;
        var nextGrain = 0;
        for (var n = 0; n < samples.Length; n++)
        {
            var t = n / (float)samples.Length;
            if (n >= nextGrain)
            {
                grainTarget = 0.35f + (0.65f * random.NextSingle());
                nextGrain = n + (int)(SampleRate * (0.002f + (0.006f * random.NextSingle())));
            }

            grain += grainAlpha * (grainTarget - grain);
            var envelope = (1f - MathF.Exp(-n / (0.003f * SampleRate))) * MathF.Pow(1f - t, 1.3f);
            var white = (random.NextSingle() * 2f) - 1f;
            var hiss = high2.Process(high1.Process(white));
            // 肉の厚み: 雑音の低中域を 3 ms で立ち上げ、指数で消す（粒では刻まない: 押し分ける連続した重さ）。
            var elapsed = n / (float)SampleRate;
            var flesh = bodyLow.Process(bodyBand.Process(white)) * (1f - MathF.Exp(-elapsed / 0.003f)) * MathF.Exp(-elapsed / bodyDecay) * bodyGain;
            if (n >= nextSquish)
            {
                squishTarget = random.NextSingle() < 0.65f ? 0.5f + (0.5f * random.NextSingle()) : WetGrainFloor;
                nextSquish = n + (int)(SampleRate * (0.01f + (0.02f * random.NextSingle())));
            }

            squish += squishAlpha * (squishTarget - squish);
            var frequency = WetResonanceHz * (1f + (0.4f * MathF.Sin(2f * MathF.PI * wobble * elapsed))) * (1.15f - (0.35f * t));
            const float r = 0.92f;
            var y = white + (2f * r * MathF.Cos(2f * MathF.PI * frequency / SampleRate) * y1) - (r * r * y2);
            y2 = y1;
            y1 = y;
            flesh += y * 0.1f * wetGain * squish * (1f - MathF.Exp(-elapsed / 0.004f)) * MathF.Exp(-elapsed / wetTail);
            samples[n] = (((hiss * 0.25f) + (band.Process(white) * 1.2f) + (wet.Process(white) * 0.5f)) * grain * envelope) + flesh;
        }

        return Normalized(samples);
    }

    private static float[] Normalized(float[] samples)
    {
        var peak = 1e-6f;
        foreach (var s in samples)
        {
            peak = MathF.Max(peak, MathF.Abs(s));
        }

        for (var n = 0; n < samples.Length; n++)
        {
            samples[n] /= peak;
        }

        return samples;
    }

    private static float[] Scaled(float[] samples, float gain)
    {
        for (var n = 0; n < samples.Length; n++)
        {
            samples[n] *= gain;
        }

        return samples;
    }

    private static float Lerp(float a, float b, float t) => a + ((b - a) * Math.Clamp(t, 0f, 1f));
}
