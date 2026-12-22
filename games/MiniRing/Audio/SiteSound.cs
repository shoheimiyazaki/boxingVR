using MiniRing.Materials;
using MiniRing.Voxels;

namespace MiniRing.Audio;

/// <summary>
/// 会場の物が壊れる・落ちる音（素材ファイルなし・合成。同じ値・同じ種なら同じ音。docs/STAGE_LOOK.md「壊れる・落ちる音」）。物の種類で分けず、量から連続に決める:
/// <list type="bullet">
/// <item><b>大きさ</b>はエネルギー（<see cref="LoudnessOf"/>）、<b>床の響き（ドスン）の高さと長さ</b>は質量（重いほど低く長い）。</item>
/// <item><b>物の鳴り</b>は両端の自由な板・棒の曲げの固有振動: 高さは音速 √(E/ρ) × 厚さ / 長さ²、長さは材質の減衰。鉄骨は「ゴォン」と残り、コンクリートはすぐ止まる。</item>
/// <item><b>崩れる粒</b>はもろい材質（引張の強さが小さい）ほど多い。</item>
/// </list>
/// </summary>
public static class SiteSound
{
    public const int SampleRate = HitSound.SampleRate;

    /// <summary>大きさが半分の 2 乗根になるエネルギー [J]（100 kg の版が 1.5 m 落ちた時。150 kg の版が天井から落ちて約 0.85、2 kg の塊が腰から落ちて約 0.1）。</summary>
    public const float ReferenceEnergy = 1500f;

    /// <summary>砕けた質量の大きさの目安 [kg]（鉄球が壁を抜く 1 回で 15〜20 kg、瓦礫がこすれて欠ける 1 セルが約 1 kg）。</summary>
    private const float ReferenceCrumble = 12f;

    /// <summary>崩れかけの大きさの目安 [J]（200 kg の版が支えの上を 10 cm ずれる仕事）。</summary>
    private const float ReferenceStrain = 200f;

    /// <summary>いちばん大きい音のピーク。打撃音の大きい側（約 1）の下に置く: 長く続くので、同じピークだと打ち合いを覆う（動画の平均の音量で確かめた）。</summary>
    private const float FullLoudness = 0.7f;

    /// <summary>鳴りが 1/e になるまでの長さの上限 [s]（床や瓦礫に載って止まる）。</summary>
    private const float MaxRing = 0.45f;

    /// <summary>両端の自由な棒の曲げの固有振動数の比（1 次を 1 として）。</summary>
    private static readonly float[] FreeBarModes = [1f, 2.757f, 5.404f, 8.933f, 13.34f];

    /// <summary>
    /// 鋼の長い物は圧延の形鋼・管で、肉の厚さは幅の 1/19（H 形鋼 125 の腹 6.5 mm）。試合の体は中まで詰まった箱だが、鳴るのはこの薄い壁（DEBT「解体現場の崩れとクレーンの旋回」）。
    /// </summary>
    private const float SteelWall = 1f / 19f;

    /// <summary>薄い壁の鳴りの 2 つに割れた高さの開き（丸くない断面では、縦と横の揺れの高さがずれる）。1 kHz で 10〜50 Hz のうなり = 濁り。</summary>
    private static readonly (float Low, float High) WallSplit = (0.01f, 0.045f);

    /// <summary>備え付けの砕ける材質か（体の砕ける音・斬る音に混ぜない。<see cref="ImpactAudio.Gather"/>）。</summary>
    public static bool IsStructure(byte material) => material is BoxerAnatomy.Concrete or BoxerAnatomy.Brick or BoxerAnatomy.Mortar;

    /// <summary>出来事の音の大きさ 0〜1: 音の圧はエネルギー（砕けた物は質量）の平方根に比例し、大きい側は頭打ち。</summary>
    public static float LoudnessOf(in StructureSound sound) => sound.Kind switch
    {
        StructureSoundKind.Crumble => Saturate(sound.Mass, ReferenceCrumble),
        StructureSoundKind.Strain => Saturate(sound.Energy, ReferenceStrain),
        _ => Saturate(sound.Energy, ReferenceEnergy),
    };

    private static float Saturate(float amount, float reference) => MathF.Sqrt(MathF.Max(0f, amount) / (MathF.Max(0f, amount) + reference));

    /// <summary>出来事 1 つを合成する。</summary>
    public static byte[] Synthesize(in StructureSound sound, int seed) => sound.Kind switch
    {
        StructureSoundKind.Impact => Impact(sound, seed),
        StructureSoundKind.Crumble => Crumble(sound, seed),
        StructureSoundKind.Strain => Failing(sound, seed),
        _ => Release(sound, seed),
    };

    /// <summary>
    /// 材質の鳴り: 曲げの波の音速 [m/s]（人の寸法の値の √(E/ρ)）・減衰の比（損失係数 η。鋼は床に触れて鳴る値で、宙に吊った鋼より大きい）・
    /// 砕ける粒の多さ（コンクリートの引張の強さ ÷ その材質の引張の強さ、上限 1）。
    /// </summary>
    private static (float Speed, float Loss, float Rubble) VoiceOf(byte material)
    {
        var (m, loss) = material switch
        {
            BoxerAnatomy.Iron => (MaterialTable.HumanIron, 0.002f),
            BoxerAnatomy.Wood => (MaterialTable.HumanWood, 0.03f),
            BoxerAnatomy.Brick => (MaterialTable.HumanBrick, 0.05f),
            BoxerAnatomy.Mortar => (MaterialTable.HumanMortar, 0.07f),
            _ => (MaterialTable.HumanConcrete, 0.04f),
        };
        return (MathF.Sqrt(m.Stiffness!.Value / m.Density), loss, MathF.Min(1f, MaterialTable.HumanConcrete.Tensile!.Value / m.Tensile!.Value));
    }

    /// <summary>両端の自由な棒の曲げの 1 次の固有振動数 [Hz]（1.028 × 厚さ / 長さ² × 音速）。寸法の無い物は 0。</summary>
    public static float BendingHz(byte material, float length, float thickness) =>
        length > 0f ? 1.028f * thickness / (length * length) * VoiceOf(material).Speed : 0f;

    /// <summary>重い物が床を揺らす響きの高さ [Hz]（質量の立方根に反比例 = 同じ形なら寸法に反比例。100 kg で 80 Hz。下限は、小さいスピーカーでも 3 倍音が 150 Hz に来る 50 Hz）。</summary>
    public static float ThudHz(float mass) => Math.Clamp(80f * MathF.Pow(MathF.Max(mass, 0.1f) / 100f, -1f / 3f), 50f, 300f);

    /// <summary>ぶつかった音: 床の響き・当たりの短い音・物の鳴り・その後に続く崩れる粒。</summary>
    private static byte[] Impact(in StructureSound sound, int seed)
    {
        var loud = LoudnessOf(sound);
        var (_, loss, rubble) = VoiceOf(sound.Material);
        var random = new Random(seed);
        var thud = ThudHz(sound.Mass) * (0.95f + (0.1f * random.NextSingle()));
        var thudDecay = Math.Clamp(6f / thud, 0.03f, 0.13f); // 6 周期で 1/e（低いほど長く残る）
        var bending = BendingHz(sound.Material, sound.Length, sound.Thickness);
        var tail = rubble * Lerp(0.1f, 0.6f, loud);
        var ringDecay = bending > 20f ? MathF.Min(MaxRing, 1f / (MathF.PI * bending * loss)) : 0f;
        var hollow = sound.Material == BoxerAnatomy.Iron && sound.Length > 0f ? 1f - (sound.Thickness / sound.Length) : 0f; // 細長いほど形鋼（球は 0）
        var samples = new float[(int)(SampleRate * Math.Clamp(MathF.Max(5f * thudDecay, MathF.Max(3.5f * ringDecay, 3f * tail)), 0.15f, 2.4f))];
        AddThud(samples, thud, thudDecay, Lerp(0.5f, 0.65f, loud));

        // 当たりの面が潰れる短い音（大きい当たりほど明るい）。
        AddBurst(samples, 0, Lerp(700f, 3800f, loud), Lerp(0.008f, 0.035f, loud), 1.1f, random);
        for (var i = 0; i < FreeBarModes.Length && ringDecay > 0f; i++)
        {
            var hz = bending * FreeBarModes[i] * (0.985f + (0.03f * random.NextSingle()));
            if (hz < 9000f)
            {
                AddTone(samples, 0, hz, MathF.Min(MaxRing, 1f / (MathF.PI * hz * loss)), Lerp(0.55f, 0.2f, hollow) / (1f + (0.6f * i * (1f - hollow))), random);
            }
        }

        if (hollow > 0f)
        {
            AddWallRing(samples, sound, loss, hollow, random);
        }

        AddRubble(samples, (int)(rubble * Lerp(3f, 90f, loud * loud)), tail, 0.5f, random);
        return HitSound.ToPcm16(samples, FullLoudness * loud);
    }

    /// <summary>
    /// 薄い壁の鳴り「ガラン」: 管の輪の固有振動 t / (2π√12 r²) · c · n(n² − 1)/√(n² + 1)（n = 2, 3, …。幅 12 cm の梁で 1.0・2.9・5.6 kHz）。
    /// 1 つの揺れが近い 2 つの高さに割れてうなり、強く打つと壁が大きくたわんで倍音が混ざる（ここでは波の頭を丸める）。どちらも音を濁らせる。
    /// </summary>
    private static void AddWallRing(float[] samples, in StructureSound sound, float loss, float gain, Random random)
    {
        var radius = sound.Thickness / 2f;
        var first = SteelWall * sound.Thickness / (2f * MathF.PI * MathF.Sqrt(12f) * radius * radius) * VoiceOf(sound.Material).Speed;
        var ring = new float[samples.Length];
        for (var n = 2; n <= 6; n++)
        {
            var hz = first * n * ((n * n) - 1f) / MathF.Sqrt((n * n) + 1f) * (0.97f + (0.06f * random.NextSingle()));
            if (hz > 9000f)
            {
                break;
            }

            var split = Lerp(WallSplit.Low, WallSplit.High, random.NextSingle());
            var decay = MathF.Min(MaxRing, 1f / (MathF.PI * hz * loss));
            AddTone(ring, 0, hz, decay, 0.6f / (n - 1f), random);
            AddTone(ring, 0, hz * (1f + split), 0.85f * decay, 0.5f / (n - 1f), random);
        }

        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] += gain * 0.7f * MathF.Tanh(1.8f * ring[i]);
        }
    }

    /// <summary>砕けた音: 割れる短い破裂と、砕けた質量に応じた数の粒。</summary>
    private static byte[] Crumble(in StructureSound sound, int seed)
    {
        var loud = LoudnessOf(sound);
        var random = new Random(seed);
        var tail = Lerp(0.06f, 0.4f, loud);
        var samples = new float[(int)(SampleRate * MathF.Max(0.15f, 3f * tail))];
        AddBurst(samples, 0, 5200f, 0.004f, 1.2f, random);                  // 割れ目が走る「バキッ」
        AddBurst(samples, 0, Lerp(1800f, 700f, loud), 0.03f, 0.8f, random); // 塊がこすれ合う「ゴリッ」（多いほど低い）
        AddThud(samples, ThudHz(MathF.Max(1f, sound.Mass) * 4f), 0.05f, 0.5f * loud);
        AddRubble(samples, (int)Lerp(5f, 80f, loud), tail, 0.7f, random);
        return HitSound.ToPcm16(samples, FullLoudness * 0.8f * loud);
    }

    /// <summary>
    /// 崩れかけている音（前触れの長さ <see cref="StructureSound.Seconds"/> の 1 本）: 支えのまわりのひび割れ・こぼれる砂と小石・低いうなりが、離れる瞬間へ向かって増える。
    /// <para>ひび割れの間隔は、壊れる直前の材料と同じに詰まっていく（起きた数が −ln(残りの割合) に比例: 逆大森則）。初めの 1 回は大きく鳴らす（見ていなくても気づく）。</para>
    /// <para>砕けない材質（鋼の梁）ほど砂と小石が減り、代わりに梁が受けの上で擦れてうなる。</para>
    /// </summary>
    private static byte[] Failing(in StructureSound sound, int seed)
    {
        var (_, _, rubble) = VoiceOf(sound.Material);
        var random = new Random(seed);
        var seconds = MathF.Max(0.3f, sound.Seconds);
        var samples = new float[(int)(SampleRate * (seconds + SettleSeconds))];
        AddRumble(samples, seconds, 0.35f, random);
        AddGrit(samples, seconds, 1.9f * Lerp(0.5f, 1f, rubble), random);
        var cracks = (int)MathF.Round(CracksPerSecond * seconds);
        for (var i = 0; i < cracks; i++)
        {
            var at = (1f - MathF.Pow(LastCrackLeft, i / (float)cracks)) / (1f - LastCrackLeft) * seconds;
            var near = at / seconds;
            var size = i == 0 ? 0.9f : MathF.Pow(random.NextSingle(), 1.6f) * Lerp(0.55f, 1f, near);
            AddCrack(samples, (int)((at + (0.02f * random.NextSingle())) * SampleRate), sound, Lerp(0.2f, 1f, size), random);
        }

        if (rubble < 1f)
        {
            AddGroan(samples, seconds, sound, 0.2f * (1f - rubble), random); // 控えめに: 音程のある音が勝つと、崩れる音に聞こえない
        }

        return HitSound.ToPcm16(samples, FullLoudness * 0.9f * LoudnessOf(sound));
    }

    /// <summary>1 秒に走るひび割れの数（平均。初めは 0.3 秒おき、離れる間際は続けざま）と、最後のひび割れの時の残りの割合。</summary>
    private const float CracksPerSecond = 9f;

    private const float LastCrackLeft = 0.06f;

    /// <summary>離れた後も小石が鳴り終わるまでの長さ [s]。</summary>
    private const float SettleSeconds = 0.35f;

    /// <summary>支えが外れた音: 大きいひび割れが続けて走り、砕けた粒が散る「バキバキッ」。大きさは外れるまでに支えがされた仕事から。</summary>
    private static byte[] Release(in StructureSound sound, int seed)
    {
        var loud = LoudnessOf(sound);
        var (_, _, rubble) = VoiceOf(sound.Material);
        var random = new Random(seed);
        var samples = new float[(int)(SampleRate * 0.9f)];
        AddCrack(samples, 0, sound, 1.3f, random);
        AddCrack(samples, (int)(0.045f * SampleRate), sound, 0.8f, random);
        AddCrack(samples, (int)(0.1f * SampleRate), sound, 1f, random);
        AddRubble(samples, (int)Lerp(15f, 60f, rubble), 0.22f, 0.5f, random);
        return HitSound.ToPcm16(samples, FullLoudness * MathF.Sqrt(loud));
    }

    /// <summary>
    /// ひび割れ 1 回（<paramref name="size"/> 1 = 大きい割れ）: 割れ目が進むたびの鋭い破裂が数 ms おきに数回続き、割れた物の体（曲げの固有振動）と床の響きが乗る。
    /// </summary>
    private static void AddCrack(float[] samples, int start, in StructureSound sound, float size, Random random)
    {
        var loss = VoiceOf(BoxerAnatomy.Concrete).Loss; // 割れているのは受け（コンクリート）で、載っている物の鳴りはそこで止められる
        var bending = Math.Clamp(BendingHz(sound.Material, sound.Length, sound.Thickness), 160f, 900f);
        var snaps = 2 + (int)(6f * size * random.NextSingle()) + (size > 0.7f ? 2 : 0);
        var at = start;
        for (var i = 0; i < snaps; i++)
        {
            var g = size * (i == 0 ? 1f : 0.35f + (0.5f * random.NextSingle()));
            AddBurst(samples, at, Lerp(6500f, 3200f, size), 0.0012f + (0.0025f * random.NextSingle()), 1.1f * g, random);
            AddChip(samples, at, Lerp(1400f, 600f, size), Lerp(0.003f, 0.01f, size), 0.9f * g, random);
            AddChip(samples, at, 2500f + (2500f * random.NextSingle()), 0.002f, 0.8f * g, random);
            for (var m = 0; m < 4; m++)
            {
                var hz = bending * FreeBarModes[m] * (0.9f + (0.2f * random.NextSingle()));
                AddTone(samples, at, hz, MathF.Min(0.02f, 1f / (MathF.PI * hz * loss)), 0.1f * g / (1f + (0.5f * m)), random); // 控えめに短く: 割れている物は鳴り続けない
            }

            at += (int)((0.004f + (0.016f * random.NextSingle())) * SampleRate);
        }

        AddChip(samples, start, 1.7f * ThudHz(sound.Mass), 0.03f, 0.8f * size * size, random);
    }

    /// <summary>こぼれる砂（細かく絶え間ない「サラサラ」）と小石（床で 2・3 回跳ねる「パラパラ」）。離れる間際ほど多い。</summary>
    private static void AddGrit(float[] samples, float seconds, float gain, Random random)
    {
        for (var at = 0f; at < seconds + (0.5f * SettleSeconds);)
        {
            var near = MathF.Min(1f, at / seconds);
            AddChip(samples, (int)(at * SampleRate), HitSound.LogLerp(3500f, 11000f, random.NextSingle()), 0.0003f + (0.0007f * random.NextSingle()),
                gain * Lerp(0.05f, 0.16f, near) * MathF.Pow(random.NextSingle(), 2f), random);
            at += -MathF.Log(1f - (0.999f * random.NextSingle())) / Lerp(120f, 900f, near * near);
        }

        for (var at = 0.05f; at < seconds;)
        {
            var near = at / seconds;
            var size = random.NextSingle();
            var (hz, g) = (HitSound.LogLerp(6500f, 1700f, size), gain * Lerp(0.12f, 0.4f, size) * Lerp(0.6f, 1f, near));
            var (land, gap) = (at, 0.05f + (0.07f * random.NextSingle()));
            for (var bounce = 0; bounce < 3; bounce++)
            {
                var start = (int)(land * SampleRate);
                AddChip(samples, start, hz * (0.8f + (0.4f * random.NextSingle())), Lerp(0.0006f, 0.0022f, size), 1.4f * g, random);
                AddBurst(samples, start, 9000f, 0.0003f, 0.8f * g, random);
                (land, gap, g) = (land + gap, 0.55f * gap, 0.45f * g);
            }

            at += -MathF.Log(1f - (0.999f * random.NextSingle())) / Lerp(7f, 45f, near * near);
        }
    }

    /// <summary>建物の低いうなり「ゴゴゴ…」: 60〜250 Hz に絞ったノイズが不規則に揺れながら膨らむ。</summary>
    private static void AddRumble(float[] samples, float seconds, float gain, Random random)
    {
        var (high, low, slow, shake, target) = (0f, 0f, 0f, 1f, 1f);
        var next = 0;
        for (var n = 0; n < samples.Length; n++)
        {
            var t = n / (float)SampleRate;
            if (n >= next)
            {
                target = 0.75f + (0.5f * random.NextSingle()); // 浅く: 深く揺らすと水がごぼごぼ言うように聞こえる
                next = n + (int)(SampleRate * (0.03f + (0.05f * random.NextSingle())));
            }

            shake += 0.0015f * (target - shake);
            var white = (random.NextSingle() * 2f) - 1f;
            high += 0.035f * (white - high);  // 250 Hz より上を落とす
            low += 0.035f * (high - low);
            slow += 0.0085f * (low - slow);   // 60 Hz より下を落とす
            var near = MathF.Min(1f, t / seconds);
            var fade = t < seconds ? MathF.Min(1f, t / 0.08f) : MathF.Exp(-(t - seconds) / 0.08f);
            samples[n] += gain * 7f * Lerp(0.3f, 1f, near * near) * fade * shake * (low - slow);
        }
    }

    /// <summary>鋼の梁が受けの上で擦れるうなり: 引っかかっては滑る低い拍子（重いほど遅い）が梁を鳴らし、離れる間際へ向かって高くなる。</summary>
    private static void AddGroan(float[] samples, float seconds, in StructureSound sound, float gain, Random random)
    {
        var bending = BendingHz(sound.Material, sound.Length, sound.Thickness);
        for (var at = 0f; at < seconds;)
        {
            var near = at / seconds;
            var swell = gain * (0.25f + (0.75f * near)) * MathF.Abs(MathF.Sin((5f + (3f * near)) * at));
            var start = (int)(at * SampleRate);
            for (var m = 0; m < 4; m++)
            {
                AddTone(samples, start, bending * FreeBarModes[m], 0.03f / (1f + m), swell / (1f + (0.7f * m)), random);
            }

            at += (0.93f + (0.14f * random.NextSingle())) / ((0.9f + (0.5f * near)) * ThudHz(sound.Mass));
        }
    }

    /// <summary>床の響き: 高いところから落ち着く低い正弦の波と、その 2・3 倍音（低い音の出ない小さなスピーカーでも重さが分かる）。</summary>
    private static void AddThud(float[] samples, float hz, float decay, float gain)
    {
        var phase = 0f;
        for (var n = 0; n < samples.Length; n++)
        {
            var t = n / (float)SampleRate;
            var envelope = MathF.Exp(-t / decay);
            if (envelope < 1e-4f)
            {
                break;
            }

            phase += hz * (1f + (0.8f * MathF.Exp(-t / 0.02f))) / SampleRate;
            var p = 2f * MathF.PI * phase;
            samples[n] += gain * MathF.Min(1f, t / 0.0015f) * ((envelope * MathF.Sin(p)) + (0.6f * envelope * MathF.Sin(2f * p)) + (0.6f * envelope * envelope * MathF.Sin(3f * p)));
        }
    }

    /// <summary>短いノイズ（高域を <paramref name="cutoffHz"/> で落とす）。</summary>
    private static void AddBurst(float[] samples, int start, float cutoffHz, float decay, float gain, Random random)
    {
        var alpha = 1f - MathF.Exp(-2f * MathF.PI * cutoffHz / SampleRate);
        var makeup = MathF.Min(4f, 1f / MathF.Sqrt(alpha)); // 落とした帯域の分を戻す
        var low = 0f;
        var end = Math.Min(samples.Length, start + (int)(8f * decay * SampleRate));
        for (var n = start; n < end; n++)
        {
            low += alpha * ((random.NextSingle() * 2f) - 1f - low);
            samples[n] += gain * makeup * low * MathF.Exp(-(n - start) / (decay * SampleRate));
        }
    }

    /// <summary>
    /// 乾いた固い粒 1 つ: <paramref name="hz"/> のまわりの広い帯（Q 1.2）のノイズが、立ち上がり無しで始まってすぐ消える。
    /// <para>減っていく正弦の波 1 本で粒を作らない: それは水の中の泡の音の式（van den Doel 2005・Minnaert）そのもので、濡れて聞こえる（2026-12-23 の失敗）。</para>
    /// </summary>
    private static void AddChip(float[] samples, int start, float hz, float decay, float gain, Random random)
    {
        const float Damping = 1f / 1.2f;
        var g = MathF.Tan(MathF.PI * MathF.Min(hz, 0.4f * SampleRate) / SampleRate);
        var a = 1f / (1f + (g * (g + Damping)));
        var makeup = MathF.Min(6f, MathF.Sqrt(SampleRate / (MathF.PI * Damping * hz))); // 帯の外を落とした分を戻す
        var (band, low) = (0f, 0f);
        var end = Math.Min(samples.Length, start + (int)(((8f * decay) + (2f / hz)) * SampleRate));
        for (var n = start; n < end; n++)
        {
            var input = ((random.NextSingle() * 2f) - 1f) * MathF.Exp(-(n - start) / (decay * SampleRate));
            var v = a * (band + (g * (input - low)));
            var l = low + (g * v);
            (band, low) = ((2f * v) - band, (2f * l) - low);
            samples[n] += gain * makeup * Damping * v;
        }
    }

    /// <summary>減っていく正弦の波（位相はばらばら）。</summary>
    private static void AddTone(float[] samples, int start, float hz, float decay, float gain, Random random)
    {
        var phase = 2f * MathF.PI * random.NextSingle();
        var step = 2f * MathF.PI * hz / SampleRate;
        var end = Math.Min(samples.Length, start + (int)(8f * decay * SampleRate));
        for (var n = start; n < end; n++)
        {
            var t = (n - start) / (float)SampleRate;
            samples[n] += gain * MathF.Min(1f, t / 0.0008f) * MathF.Exp(-t / decay) * MathF.Sin(phase + (step * (n - start)));
        }
    }

    /// <summary>崩れて転がる粒: 初めに密で、<paramref name="tail"/> [s] で疎になる。大きい塊ほど低く長い（寸法のばらつきは対数で一様）。</summary>
    private static void AddRubble(float[] samples, int count, float tail, float gain, Random random)
    {
        for (var i = 0; i < count; i++)
        {
            var at = -tail * MathF.Log(1f - (0.95f * random.NextSingle()));
            var size = random.NextSingle(); // 0 = 小石（6 kHz）、1 = 拳ほどの塊（900 Hz）
            var hz = HitSound.LogLerp(6000f, 900f, size);
            var start = (int)((0.01f + at) * SampleRate);
            if (start >= samples.Length)
            {
                continue;
            }

            var g = gain * Lerp(0.25f, 0.8f, size) * (0.5f + (0.5f * random.NextSingle())) * MathF.Exp(-at / (1.5f * tail));
            AddChip(samples, start, hz, Lerp(0.001f, 0.004f, size), 1.2f * g, random);
            AddBurst(samples, start, 9000f, 0.0004f, 0.5f * g, random);
        }
    }

    private static float Lerp(float a, float b, float t) => a + ((b - a) * Math.Clamp(t, 0f, 1f));
}
