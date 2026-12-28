namespace MiniRing.Audio;

/// <summary>
/// 木と木（木刀と木刀）の「カッ」（素材ファイルなし・合成。2026-12-28、ユーザーが選んだ「B」= 密度が高く、高い音）。
/// <para>両端が自由な棒の曲げの震えを足し合わせる: 高さは棒の長さ・太さ・硬さと密度から、どの震えがどれだけ鳴るかは当たった所から、
/// 高い震えがどこまで出るかは触れている時間から決まる。曲げの山の間は、太さの違う向き（棟と側面）の曲げとねじりの震えが埋める。</para>
/// <para>木刀の寸法（1.015 m・太さ 3 cm）だが、詰まった音にするため材は赤樫でなく黒檀ほど（21 GPa・1150 kg/m³）、高さはさらに
/// <see cref="Raise"/> 倍で、実物の計算より高い（耳で選んだ値。docs/SOUND.md）。音だけで、試合には響かない。</para>
/// </summary>
internal static class WoodClack
{
    private const int SampleRate = HitSound.SampleRate;

    private const double Young = 21e9; // [Pa]
    private const double Density = 1150.0; // [kg/m³]

    /// <summary>計算した高さに掛ける倍率（耳で選んだ値）。</summary>
    private const double Raise = 1.6;

    /// <summary>太い棒のせん断で高い震えが下がる係数（曲げの波数 × 回転半径の 2 乗に掛ける）。</summary>
    private const double Shear = 16.0;

    /// <summary>材の内部の減り方（Q: 大きいほど長く鳴る）と、どの震えにも掛かる減り [1/s]（空気・手）。</summary>
    private const double Quality = 130.0;

    private const double BaseLoss = 14.0;

    /// <summary>握った手が吸う減り [1/s]（握りの所が大きく揺れる震えほど早く止まる）と、握りの所（柄頭 0〜切っ先 1）。</summary>
    private const double GripLoss = 14.0;

    private const double GripAt = 0.08;

    /// <summary>細い棒が空気を押せる下限 [Hz]: これより低い震えは音になりにくい（3 乗で落ちる）。</summary>
    private const double RadiationHz = 1500.0;

    /// <summary>ねじりのいちばん低い震え [Hz]（整数倍で並ぶ）・数・大きさ・減り [1/s]。</summary>
    private const double TorsionHz = 1500.0;

    private const int TorsionModes = 8;

    private const double TorsionGain = 0.55;

    private const double TorsionLoss = 20.0;

    /// <summary>棟と側面の太さの違いで割れる、もう一つの曲げの高さの比と大きさ。</summary>
    private const double SideRatio = 1.21;

    private const double SideGain = 0.75;

    private const int BendModes = 24;

    /// <summary>触れている時間 [s]（強さ 1。ヘルツの接触: 速いほど短く、速さの −0.2 乗）。</summary>
    private const double ContactTime = 1.1e-4;

    /// <summary>音が主に出る所（刃の腹。柄頭 0〜切っ先 1）。</summary>
    private const double RadiatesAt = 0.72;

    private const double HighestHz = 16000.0;

    /// <summary>面が当たる短い「チッ」: 帯域 [Hz]・減衰 [s]・大きさ。</summary>
    private const float ClickLowHz = 2200f;

    private const float ClickHighHz = 11000f;

    private const float ClickDecay = 0.0014f;

    private const float ClickGain = 1.6f;

    /// <summary>しなって離れた棒がもう一度触れる: 遅れ [s] と大きさ。</summary>
    private const float ReboundEarliest = 0.006f;

    private const float ReboundLatest = 0.010f;

    private const float ReboundGain = 0.13f;

    /// <summary>作る長さ [s]。聞こえない尾は切る。</summary>
    private const float Length = 0.3f;

    /// <summary>短い音でも、部屋の響き（<see cref="HitSound.AddRoom"/>）の尾が入る長さは残す [s]。</summary>
    private const float ShortestLength = 0.2f;

    /// <summary>2 本の木刀（長さ・太さ [m]）。少し違うので、同じ高さが重ならずに詰まる。</summary>
    private static readonly (double Length, double Thickness)[] Swords = [(1.015, 0.030), (0.985, 0.0287)];

    /// <summary>1 回の当たり。<paramref name="strength"/> 0..1。軽い触れ合いは切っ先寄り、強い打ち込みは刃の中ほどで当たる。山は約 1。</summary>
    public static float[] Synthesize(float strength, float audibleShare, Random random)
    {
        var samples = new float[(int)(Length * SampleRate)];
        var contact = ContactTime * Math.Pow(Math.Max(strength, 0.12f), -0.2);
        foreach (var (length, thickness) in Swords)
        {
            var at = 0.86 - (0.18 * strength) + (0.04 * ((random.NextDouble() * 2.0) - 1.0));
            AddSword(samples, length, thickness, at, contact, random);
        }

        AddClick(samples, random);
        var delay = (int)((ReboundEarliest + ((ReboundLatest - ReboundEarliest) * random.NextSingle())) * SampleRate);
        for (var n = samples.Length - 1; n >= delay; n--)
        {
            samples[n] += samples[n - delay] * ReboundGain;
        }

        var peak = MathF.Max(samples.Max(MathF.Abs), 1e-9f);
        var last = 0;
        for (var n = 0; n < samples.Length; n++)
        {
            samples[n] /= peak;
            last = MathF.Abs(samples[n]) > audibleShare ? n : last;
        }

        return samples[..Math.Clamp(last + 1, (int)(ShortestLength * SampleRate), samples.Length)];
    }

    private static void AddSword(float[] samples, double length, double thickness, double at, double contact, Random random)
    {
        var speed = Math.Sqrt(Young / Density);
        var gyration = thickness / 4.0; // 丸い断面の回転半径
        for (var mode = 1; mode <= BendModes; mode++)
        {
            var beta = Beta(mode);
            var k = beta / length;
            var hz = speed * gyration * k * k / (2.0 * Math.PI) / Math.Sqrt(1.0 + (Shear * k * k * gyration * gyration)) * Raise;
            var amplitude = Shape(beta, at) * Shape(beta, RadiatesAt);
            var grip = GripLoss * Math.Pow(Shape(beta, GripAt), 2.0);
            AddPartial(samples, hz * Detune(random), amplitude, grip, contact, random);
            AddPartial(samples, hz * SideRatio * Detune(random), amplitude * SideGain, grip, contact, random);
        }

        for (var mode = 1; mode <= TorsionModes; mode++)
        {
            AddPartial(samples, mode * TorsionHz * Detune(random), TorsionGain * Math.Cos(mode * Math.PI * at), TorsionLoss, contact, random);
        }
    }

    private static void AddPartial(float[] samples, double hz, double amplitude, double extraLoss, double contact, Random random)
    {
        if (hz > HighestHz)
        {
            return;
        }

        // 半波の正弦の力（触れている時間 contact）が、この高さの震えをどれだけ起こすか。
        var ratio = 2.0 * hz * contact;
        var pulse = Math.Abs(ratio - 1.0) < 0.03 ? Math.PI / 4.0 : Math.Abs(Math.Cos(Math.PI * hz * contact) / (1.0 - (ratio * ratio)));
        var radiated = 1.0 / (1.0 + Math.Pow(RadiationHz / hz, 3.0));
        var fall = Math.Exp(-((Math.PI * hz / Quality) + BaseLoss + extraLoss) / SampleRate);
        var (stepSin, stepCos) = Math.SinCos(2.0 * Math.PI * hz / SampleRate);
        var (im, re) = Math.SinCos((random.NextDouble() - 0.5) * 0.4);
        var level = amplitude * pulse * radiated;
        im *= level;
        re *= level;
        stepSin *= fall;
        stepCos *= fall;
        for (var n = 0; n < samples.Length; n++)
        {
            samples[n] += (float)im;
            var next = (re * stepCos) - (im * stepSin);
            im = (re * stepSin) + (im * stepCos);
            re = next;
        }
    }

    private static void AddClick(float[] samples, Random random)
    {
        var high = Biquad.HighPass(ClickLowHz);
        var low = Biquad.LowPass(ClickHighHz);
        var count = Math.Min(samples.Length, (int)(ClickDecay * 8f * SampleRate));
        for (var n = 0; n < count; n++)
        {
            samples[n] += low.Process(high.Process(Gaussian(random))) * ClickGain * MathF.Exp(-n / (ClickDecay * SampleRate));
        }
    }

    private static float Gaussian(Random random) =>
        (float)(Math.Sqrt(-2.0 * Math.Log(1.0 - random.NextDouble())) * Math.Cos(2.0 * Math.PI * random.NextDouble()));

    /// <summary>同じ棒でも木目と握りで高さが少し違う。</summary>
    private static double Detune(Random random) => 1.0 + (0.01 * Gaussian(random));

    /// <summary>両端が自由な棒の曲げの震えの番号ごとの値（cos β・cosh β = 1 の解）。</summary>
    private static double Beta(int mode) => mode switch
    {
        1 => 4.7300,
        2 => 7.8532,
        3 => 10.9956,
        _ => ((2 * mode) + 1) * Math.PI / 2.0,
    };

    /// <summary>震えの形: 所 <paramref name="x"/>（0〜1）の揺れの大きさ。大きい指数どうしの引き算を避けて分けて書く。</summary>
    private static double Shape(double beta, double x)
    {
        var s = (Math.Cosh(beta) - Math.Cos(beta)) / (Math.Sinh(beta) - Math.Sin(beta));
        var growing = (Math.Cos(beta) - Math.Sin(beta) - Math.Exp(-beta)) / (Math.Sinh(beta) - Math.Sin(beta)); // = 1 − s（引き算の桁落ちを避けた形）
        return Math.Cos(beta * x) - (s * Math.Sin(beta * x)) + (0.5 * ((growing * Math.Exp(beta * x)) + ((1.0 + s) * Math.Exp(-beta * x))));
    }
}
