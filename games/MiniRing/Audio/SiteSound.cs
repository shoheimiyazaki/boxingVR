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

    /// <summary>きしみの大きさの目安 [J]（200 kg の版が支えの上を 10 cm 滑った仕事）。</summary>
    private const float ReferenceCreak = 200f;

    /// <summary>いちばん大きい音のピーク。打撃音の大きい側（約 1）の下に置く: 長く続くので、同じピークだと打ち合いを覆う（動画の平均の音量で確かめた）。</summary>
    private const float FullLoudness = 0.7f;

    /// <summary>鳴りが 1/e になるまでの長さの上限 [s]（床や瓦礫に載って止まる）。</summary>
    private const float MaxRing = 0.7f;

    /// <summary>両端の自由な棒の曲げの固有振動数の比（1 次を 1 として）。</summary>
    private static readonly float[] FreeBarModes = [1f, 2.757f, 5.404f, 8.933f, 13.34f];

    /// <summary>備え付けの砕ける材質か（体の砕ける音・斬る音に混ぜない。<see cref="ImpactAudio.Gather"/>）。</summary>
    public static bool IsStructure(byte material) => material is BoxerAnatomy.Concrete or BoxerAnatomy.Brick or BoxerAnatomy.Mortar;

    /// <summary>出来事の音の大きさ 0〜1: 音の圧はエネルギー（砕けた物は質量）の平方根に比例し、大きい側は頭打ち。</summary>
    public static float LoudnessOf(in StructureSound sound) => sound.Kind switch
    {
        StructureSoundKind.Crumble => Saturate(sound.Mass, ReferenceCrumble),
        StructureSoundKind.Strain => Saturate(sound.Energy, ReferenceCreak),
        _ => Saturate(sound.Energy, ReferenceEnergy),
    };

    private static float Saturate(float amount, float reference) => MathF.Sqrt(MathF.Max(0f, amount) / (MathF.Max(0f, amount) + reference));

    /// <summary>出来事 1 つを合成する。</summary>
    public static byte[] Synthesize(in StructureSound sound, int seed) => sound.Kind switch
    {
        StructureSoundKind.Impact => Impact(sound, seed),
        StructureSoundKind.Crumble => Crumble(sound, seed),
        StructureSoundKind.Strain => Creak(sound, seed),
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
            BoxerAnatomy.Iron => (MaterialTable.HumanIron, 0.004f),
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
        var samples = new float[(int)(SampleRate * Math.Clamp(MathF.Max(5f * thudDecay, MathF.Max(3.5f * ringDecay, 3f * tail)), 0.15f, 2.4f))];
        AddThud(samples, thud, thudDecay, Lerp(0.5f, 0.65f, loud));

        // 当たりの面が潰れる短い音（大きい当たりほど明るい）。
        AddBurst(samples, 0, Lerp(700f, 3800f, loud), Lerp(0.008f, 0.035f, loud), 1.1f, random);
        for (var i = 0; i < FreeBarModes.Length && ringDecay > 0f; i++)
        {
            var hz = bending * FreeBarModes[i] * (0.985f + (0.03f * random.NextSingle()));
            if (hz < 9000f)
            {
                AddTone(samples, 0, hz, MathF.Min(MaxRing, 1f / (MathF.PI * hz * loss)), 0.55f / (1f + (0.6f * i)), random);
            }
        }

        AddRubble(samples, (int)(rubble * Lerp(3f, 90f, loud * loud)), tail, 0.5f, random);
        return HitSound.ToPcm16(samples, FullLoudness * loud);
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
    /// きしみ: 重い物が支えの上で引っかかっては滑る（大きさは 1 回の滑りの仕事）。引っかかりの拍子は重いほど遅く、滑るにつれて速くなり、支えの鋼が鳴る。
    /// </summary>
    private static byte[] Creak(in StructureSound sound, int seed)
    {
        var loud = LoudnessOf(sound);
        var random = new Random(seed);
        var seconds = Lerp(0.18f, 0.55f, loud) * (0.85f + (0.3f * random.NextSingle()));
        var samples = new float[(int)(SampleRate * seconds)];
        var from = Math.Clamp(900f / MathF.Cbrt(MathF.Max(sound.Mass, 1f)), 40f, 260f) * (0.8f + (0.4f * random.NextSingle()));
        var body = 420f * (0.8f + (0.5f * random.NextSingle()));
        var at = 0f;
        while (at < seconds)
        {
            var u = at / seconds;
            var envelope = MathF.Sin(MathF.PI * MathF.Pow(u, 0.6f));
            var start = (int)(at * SampleRate);
            AddTone(samples, start, body * (1f + (0.25f * u)), 0.012f, envelope, random);
            AddTone(samples, start, body * 2.76f * (1f + (0.18f * u)), 0.007f, 0.6f * envelope, random);
            AddTone(samples, start, body * 5.4f, 0.003f, 0.35f * envelope, random);
            at += (0.8f + (0.4f * random.NextSingle())) / (from * (1f + (0.5f * u)));
        }

        return HitSound.ToPcm16(samples, FullLoudness * 0.55f * loud);
    }

    /// <summary>支えが切れた音: 張っていた鋼が切れる「バキン」。大きさは切れるまでに支えがされた仕事から。</summary>
    private static byte[] Release(in StructureSound sound, int seed)
    {
        var loud = LoudnessOf(sound);
        var random = new Random(seed);
        var samples = new float[(int)(SampleRate * 0.6f)];
        AddBurst(samples, 0, 7000f, 0.003f, 1.4f, random);
        AddBurst(samples, 0, 1500f, 0.02f, 0.7f, random);
        AddThud(samples, ThudHz(sound.Mass) * 1.6f, 0.05f, 0.6f);
        for (var i = 0; i < 4; i++)
        {
            AddTone(samples, 0, 760f * FreeBarModes[i] * (0.96f + (0.08f * random.NextSingle())), 0.13f / (1f + (0.5f * i)), 0.4f / (1f + i), random);
        }

        return HitSound.ToPcm16(samples, FullLoudness * 0.8f * loud);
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
            var size = random.NextSingle(); // 0 = 小石（3.5 kHz）、1 = 拳ほどの塊（500 Hz）
            var hz = HitSound.LogLerp(3500f, 500f, size);
            var start = (int)((0.01f + at) * SampleRate);
            if (start >= samples.Length)
            {
                continue;
            }

            var g = gain * Lerp(0.25f, 0.8f, size) * (0.5f + (0.5f * random.NextSingle())) * MathF.Exp(-at / (1.5f * tail));
            AddTone(samples, start, hz, Lerp(0.004f, 0.012f, size), 0.6f * g, random);
            AddBurst(samples, start, 1.5f * hz, Lerp(0.003f, 0.01f, size), 0.7f * g, random);
        }
    }

    private static float Lerp(float a, float b, float t) => a + ((b - a) * Math.Clamp(t, 0f, 1f));
}
