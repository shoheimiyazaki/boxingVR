using Aigis.Foundation.Voxels;
using MiniRing.Materials;
using MiniRing.Voxels;

namespace MiniRing.Audio;

/// <summary>
/// 武器が折れる・割れる音（素材ファイルなし・合成。同じ値・同じ種なら同じ音。docs/SOUND.md「武器が壊れる音」）。武器の名前では分けず、折れた所の材質と 2 つに分かれた形から決める:
/// <list type="bullet">
/// <item><b>大きさ</b>は、折れる瞬間までしなりに貯まっていたエネルギー（材質の曲げの強さ² ÷ 硬さ × 体積、<see cref="ReleasedEnergy"/>）。</item>
/// <item><b>割れ方</b>は材質の表 <see cref="Fracture"/>: 木は繊維が次々に裂ける（バキバキッ）、鋼は一度に割れる（バキンッ）、樹脂は短く割れる（パキッ）、真鍮は鈍い。</item>
/// <item><b>鳴り</b>は分かれた 2 つの棒の曲げの震え: 高さは音速 × 厚さ ÷ 長さ²（短く折れたほど高い）、長さは材質の減衰。鋼だけが澄んで残る。</item>
/// </list>
/// 音だけで、試合には響かない。
/// </summary>
public static class WeaponBreakSound
{
    public const int SampleRate = HitSound.SampleRate;

    /// <summary>大きさが半分の 2 乗根になるエネルギー [J]（木刀が真ん中で折れて約 20 J、刀が約 50 J、刃先の 1 cm³ の欠けが 1 J 未満）。</summary>
    public const float ReferenceEnergy = 8f;

    /// <summary>いちばん大きい折れのピーク（部位が断たれる音と同じ、試合でいちばん大きい音の側）。</summary>
    private const float FullLoudness = 0.95f;

    /// <summary>曲げで折れる棒に貯まるエネルギーは、全体が一様に引かれたときの 1/9（四角い断面の両端支え・中央の力）。</summary>
    private const float BendingShare = 1f / 9f;

    /// <summary>鳴りの高さの上限 [Hz] と、細い物が空気を押せる下限 [Hz]（3 乗で落ちる。<see cref="WoodClack"/> と同じ見方）。低い 1 本の鳴りが勝つと「木琴」に聞こえるので、割れる音の下に置く。</summary>
    private const float HighestHz = 15000f;

    private const float RadiationHz = 1300f;

    /// <summary>太い棒のせん断で高い震えが下がる係数。</summary>
    private const float Shear = 16f;

    private const int BendModes = 24;

    /// <summary>落ちていく側・手に残った側の、材質の減衰のほかの減り [1/s]（空気・握った手）。</summary>
    private const float FreeLoss = 7f;

    private const float HeldLoss = 28f;

    /// <summary>聞こえる下限（ピークに対する振幅）。ここで尾を切る。</summary>
    private const float AudibleShare = 0.01f;

    private const float MaxLength = 0.75f;

    /// <summary>
    /// 材質の割れ方と鳴り。割れる瞬間の広帯域の破裂（減衰 [s]・下端 [Hz]）、繊維の裂け（数・続く長さ [s]・帯域 [Hz]・大きさ）、
    /// 折れた反動の低い打ち（高さ [Hz]・減衰 [s]・大きさ）、鳴り（減衰の比 η・大きさ）。鋼の η は握りと拵えの付いた刃の値で、裸の鋼より大きい。
    /// </summary>
    private readonly record struct Fracture(VoxelMechanics Material, float SnapDecay, float SnapLowHz, float SnapGain, int Tears, float TearSeconds, float TearLowHz, float TearHighHz, float TearGain,
        float ThumpHz, float ThumpDecay, float ThumpGain, float Loss, float RingGain);

    private static readonly Fracture Wood = new(MaterialTable.HumanWood, SnapDecay: 0.0035f, SnapLowHz: 500f, SnapGain: 1f, Tears: 30, TearSeconds: 0.14f, TearLowHz: 800f, TearHighHz: 4500f, TearGain: 1.1f,
        ThumpHz: 170f, ThumpDecay: 0.011f, ThumpGain: 0.5f, Loss: 0.06f, RingGain: 0.22f);

    private static readonly Fracture Steel = new(MaterialTable.HumanIron, SnapDecay: 0.0012f, SnapLowHz: 2200f, SnapGain: 1f, Tears: 2, TearSeconds: 0.008f, TearLowHz: 2500f, TearHighHz: 9000f, TearGain: 0.6f,
        ThumpHz: 320f, ThumpDecay: 0.018f, ThumpGain: 0.4f, Loss: 0.0004f, RingGain: 0.9f);

    /// <summary>銃の鋼: 削り出しの塊に部品が付いていて、刃のようには鳴り続けない。</summary>
    private static readonly Fracture GunSteel = Steel with { SnapLowHz = 1400f, Tears = 5, TearSeconds = 0.03f, ThumpHz = 240f, ThumpDecay = 0.012f, ThumpGain = 0.6f, Loss = 0.008f, RingGain = 0.45f };

    private static readonly Fracture Brass = new(MaterialTable.HumanBrass, SnapDecay: 0.002f, SnapLowHz: 1200f, SnapGain: 0.8f, Tears: 3, TearSeconds: 0.015f, TearLowHz: 1500f, TearHighHz: 5000f, TearGain: 0.5f,
        ThumpHz: 260f, ThumpDecay: 0.012f, ThumpGain: 0.45f, Loss: 0.004f, RingGain: 0.6f);

    private static readonly Fracture Polymer = new(MaterialTable.HumanPolymer, SnapDecay: 0.0018f, SnapLowHz: 900f, SnapGain: 1f, Tears: 5, TearSeconds: 0.022f, TearLowHz: 1200f, TearHighHz: 3600f, TearGain: 0.7f,
        ThumpHz: 300f, ThumpDecay: 0.007f, ThumpGain: 0.35f, Loss: 0.09f, RingGain: 0.18f);

    private static Fracture? FractureOf(byte material) => material switch
    {
        BoxerAnatomy.Wood => Wood,
        BoxerAnatomy.Iron => Steel,
        BoxerAnatomy.GunSteel => GunSteel,
        BoxerAnatomy.Brass => Brass,
        BoxerAnatomy.Polymer => Polymer,
        _ => null,
    };

    /// <summary>折れる音を持つ材質か（武器の硬い材質。革・布・体は、砕けたセルの音だけ）。</summary>
    public static bool Breaks(byte material) => FractureOf(material) is not null;

    /// <summary>折れた瞬間に放されたエネルギー [J]: 小さい方の片に貯まっていた曲げのエネルギー（人の寸法の材質の値）。</summary>
    public static float ReleasedEnergy(WeaponBreak broken)
    {
        ArgumentNullException.ThrowIfNull(broken);
        if (FractureOf(broken.Material) is not { Material: { Tensile: { } tensile, Stiffness: { } stiffness } })
        {
            return 0f;
        }

        return tensile * tensile / (2f * stiffness) * BendingShare * MathF.Max(0f, MathF.Min(broken.Piece.Volume, broken.Rest.Volume));
    }

    /// <summary>この折れの音量（PCM のピーク 0〜1。<see cref="Synthesize"/> の音はすでにこの大きさ）。</summary>
    public static float Loudness(WeaponBreak broken)
    {
        var energy = ReleasedEnergy(broken);
        return FullLoudness * MathF.Sqrt(energy / (energy + ReferenceEnergy));
    }

    /// <summary>1 回の折れの音（16-bit モノラル）。折れる音を持たない材質なら空。</summary>
    public static byte[] Synthesize(WeaponBreak broken, int seed)
    {
        ArgumentNullException.ThrowIfNull(broken);
        if (FractureOf(broken.Material) is not { } f)
        {
            return [];
        }

        var random = new Random(seed);
        var pitch = 1f + (0.05f * Spread(random));
        var samples = new float[(int)(MaxLength * SampleRate)];
        AddSnap(samples, 0, f.SnapDecay, f.SnapLowHz * pitch, f.SnapGain, random);
        AddTears(samples, f, pitch, random);
        AddThump(samples, f.ThumpHz * pitch, f.ThumpDecay, f.ThumpGain);
        AddRing(samples, f, broken, pitch, random);

        HitSound.Saturate(samples, 1.6f);
        var peak = MathF.Max(samples.Max(MathF.Abs), 1e-9f);
        var last = Array.FindLastIndex(samples, s => MathF.Abs(s) > AudibleShare * peak);
        samples = samples[..Math.Clamp(last + 1, (int)(0.2f * SampleRate), samples.Length)];
        HitSound.AddRoom(samples, 0.1f);
        return HitSound.ToPcm16(samples, Loudness(broken));
    }

    /// <summary>割れる瞬間の広帯域の破裂。</summary>
    private static void AddSnap(float[] samples, int start, float decay, float lowHz, float gain, Random random)
    {
        var high = Biquad.HighPass(lowHz);
        var count = Math.Min(samples.Length - start, (int)(decay * 8f * SampleRate));
        for (var n = 0; n < count; n++)
        {
            samples[start + n] += high.Process(Spread(random)) * gain * MathF.Exp(-n / (decay * SampleRate));
        }
    }

    /// <summary>繊維・欠けが次々に裂ける細かい割れ: 初めに固まり、間はふぞろいで、後ほど小さい。</summary>
    private static void AddTears(float[] samples, Fracture f, float pitch, Random random)
    {
        for (var i = 0; i < f.Tears; i++)
        {
            var when = random.NextSingle();
            when *= when;
            var start = (int)(when * f.TearSeconds * SampleRate);
            var hz = f.TearLowHz * MathF.Pow(f.TearHighHz / f.TearLowHz, random.NextSingle()) * pitch;
            var band = Biquad.BandPass(hz, 2.2f);
            var decay = 0.0012f + (0.0035f * random.NextSingle());
            var gain = f.TearGain * (1f - (0.75f * when)) * (0.35f + (0.65f * random.NextSingle())) * 2.6f; // 帯域を絞った分の持ち上げ
            var count = Math.Min(samples.Length - start, (int)(decay * 7f * SampleRate));
            for (var n = 0; n < count; n++)
            {
                samples[start + n] += band.Process(Spread(random)) * gain * MathF.Exp(-n / (decay * SampleRate));
            }
        }
    }

    private static void AddThump(float[] samples, float hz, float decay, float gain)
    {
        var phase = 0f;
        var count = Math.Min(samples.Length, (int)(decay * 8f * SampleRate));
        for (var n = 0; n < count; n++)
        {
            var t = n / (float)SampleRate;
            phase += 2f * MathF.PI * hz * (1f + (0.6f * MathF.Exp(-t / 0.008f))) / SampleRate;
            samples[n] += MathF.Sin(phase) * MathF.Exp(-t / decay) * MathF.Min(1f, t / 0.0005f) * gain;
        }
    }

    /// <summary>分かれた 2 つの棒の曲げの震え（厚さの向きと幅の向き）。折れた端は自由に跳ねるので、どの震えも鳴る。</summary>
    private static void AddRing(float[] samples, Fracture f, WeaponBreak broken, float pitch, Random random)
    {
        var speed = MathF.Sqrt(f.Material.Stiffness!.Value / f.Material.Density);
        var partials = new List<(float Hz, float Amplitude, float Loss)>();
        foreach (var (half, held) in new[] { (broken.Piece, HeldLoss: FreeLoss), (broken.Rest, HeldLoss) })
        {
            foreach (var (depth, share) in new[] { (half.Thickness, 1f), (half.Width, 0.6f) })
            {
                var gyration = MathF.Max(depth, 1e-3f) / MathF.Sqrt(12f);
                for (var mode = 1; mode <= BendModes; mode++)
                {
                    var k = ((2 * mode) + 1) * MathF.PI / 2f / MathF.Max(half.Length, 0.02f);
                    var hz = speed * gyration * k * k / (2f * MathF.PI) / MathF.Sqrt(1f + (Shear * k * k * gyration * gyration)) * pitch * (1f + (0.01f * Spread(random)));
                    if (hz > HighestHz)
                    {
                        break;
                    }

                    var radiated = 1f / (1f + MathF.Pow(RadiationHz / hz, 3f));
                    partials.Add((hz, share * radiated * (0.5f + (0.5f * random.NextSingle())), (MathF.PI * hz * f.Loss) + held));
                }
            }
        }

        var norm = f.RingGain / MathF.Sqrt(MathF.Max(partials.Sum(p => p.Amplitude * p.Amplitude), 1e-9f));
        foreach (var (hz, amplitude, loss) in partials)
        {
            // 位相の回転（複素数の掛け算）で進める: 部分音ごとに毎回 sin・exp を呼ばない。
            var fall = Math.Exp(-loss / SampleRate);
            var (stepSin, stepCos) = Math.SinCos(2.0 * Math.PI * hz / SampleRate);
            var (im, re) = Math.SinCos(2.0 * Math.PI * random.NextDouble());
            (im, re, stepSin, stepCos) = (im * amplitude * norm, re * amplitude * norm, stepSin * fall, stepCos * fall);
            for (var n = 0; n < samples.Length; n++)
            {
                samples[n] += (float)im * MathF.Min(1f, n / (0.0004f * SampleRate));
                (re, im) = ((re * stepCos) - (im * stepSin), (re * stepSin) + (im * stepCos));
            }
        }
    }

    private static float Spread(Random random) => (random.NextSingle() * 2f) - 1f;
}
