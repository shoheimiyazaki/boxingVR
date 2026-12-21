namespace MiniRing.Audio;

/// <summary>
/// ライトセーバーの刃（プラズマ、docs/LIGHTSABER.md）の音（素材ファイルなし・合成。同じ値・同じ種なら同じ音）。3 つ:
/// <list type="bullet">
/// <item><b>刃どうしが触れ合う</b>（<see cref="Clash"/>）: 閉じ込めの場がぶつかって放電する「バヂィッ」。広い帯域の放電の破裂（数 ms）、
/// 細かい放電の弾ける音（バリバリ）が速く減り、低い唸り（110 Hz 前後の鋸歯の波、不規則に震える）が尾を引き、高いところから落ちる短い音（ジュン）が重なる。</item>
/// <item><b>焼き切る</b>（<see cref="Burn"/>）: 熱で物が消える「ジュワッ」。高い帯域のノイズ（沸く・融ける）に、揚げ物のような細かい弾け（パチパチ）が乗り、
/// 低い唸りが少し持ち上がる。消えたセルが多いほど長く大きい。</item>
/// <item><b>振りの唸り</b>（<see cref="Hum"/>）: 速く振った刃の「ヴォン」。低い唸り（85 Hz と倍音）の高さが刃の速さで上がり、山形に膨らんで消える。</item>
/// </list>
/// 打撃音（<see cref="HitSound"/>）と同じ 44.1 kHz・16-bit モノラル。
/// </summary>
public static class PlasmaSound
{
    public const int SampleRate = HitSound.SampleRate;

    /// <summary>刃どうしの音の大きさ（打撃音の大きい側と同じ程度: 試合の中でいちばん目立つ音のひとつ）。</summary>
    public const float ClashLoudness = 1.0f;

    /// <summary>焼き切る音の大きさ（打撃音の中ほど）。</summary>
    public const float BurnLoudness = 0.55f;

    /// <summary>振りの唸りの大きさ（風切り音より大きいが、打撃音の下）。</summary>
    public const float HumLoudness = 0.42f;

    /// <summary>振りの唸りが鳴り始める刃の先の速さ [m/s]（構えの小さな動きでは鳴らさない）。</summary>
    public const float HumSpeed = 3.5f;

    /// <summary>この先の速さで唸りがいちばん高く大きい [m/s]。</summary>
    private const float HumFullSpeed = 14f;

    /// <summary>刃どうしが触れ合った音。<paramref name="strength"/> は 0〜1（近づく速さを 5 m/s で割った物など）。</summary>
    public static byte[] Clash(float strength, int seed)
    {
        var s = Math.Clamp(strength, 0f, 1f);
        var random = new Random(seed);
        var length = (int)(SampleRate * Lerp(0.55f, 0.95f, s));
        var samples = new float[length];
        var buzzHz = 108f * (0.94f + (0.12f * random.NextSingle()));
        var zapFrom = Lerp(1400f, 2200f, s) * (0.9f + (0.2f * random.NextSingle()));
        var crackleCenter = 3200f * (0.85f + (0.3f * random.NextSingle()));
        var bp = new Resonator(crackleCenter, 0.82f);
        var low = 0f;
        var lowAlpha = OnePole(5200f);
        var buzzPhase = 0f;
        var zapPhase = 0f;
        var boomPhase = 0f;
        var jitter = 1f;
        var nextJitter = 0;
        for (var n = 0; n < length; n++)
        {
            var t = n / (float)SampleRate;
            var u = n / (float)length;
            var white = (random.NextSingle() * 2f) - 1f;

            // 破裂: 最初の数 ms の広い帯域のノイズ（低域を少し丸める）。
            low += lowAlpha * (white - low);
            var burst = low * MathF.Exp(-t / 0.006f) * 1.4f;

            // 放電の弾け: まばらな粒が初めは密に、だんだん疎になる（帯域を絞る）。
            var density = Lerp(0.45f, 0.8f, s) * MathF.Exp(-t / 0.14f);
            var grain = random.NextSingle() < density ? white * 2.2f : 0f;
            var crackle = bp.Next(grain) * 0.5f * MathF.Exp(-t / Lerp(0.16f, 0.3f, s));

            // 低い唸り: 鋸歯の波の高さが不規則に震える（場の揺れ）。尾を引く。
            if (n >= nextJitter)
            {
                jitter = 0.8f + (0.4f * random.NextSingle());
                nextJitter = n + (int)(SampleRate * (0.004f + (0.01f * random.NextSingle())));
            }

            buzzPhase += buzzHz * jitter / SampleRate;
            buzzPhase -= MathF.Floor(buzzPhase);
            var saw = (2f * buzzPhase) - 1f;
            var buzzEnv = MathF.Min(1f, t / 0.01f) * MathF.Pow(1f - u, 1.3f);
            var buzz = (saw + (0.5f * MathF.Sin(4f * MathF.PI * buzzPhase))) * 0.45f * buzzEnv * jitter;

            // 落ちる音（ジュン）: 高いところから 1/4 へ指数で下がる正弦の波。
            var zapHz = zapFrom * MathF.Exp(-t / 0.05f) + (zapFrom * 0.2f);
            zapPhase += zapHz / SampleRate;
            var zap = MathF.Sin(2f * MathF.PI * zapPhase) * 0.5f * MathF.Exp(-t / 0.07f);

            // 重い衝撃（ドン）: 160 Hz から 45 Hz へ落ちる正弦の波。閉じ込めの場どうしがぶつかる体への響き。
            var boomHz = 45f + (Lerp(110f, 150f, s) * MathF.Exp(-t / 0.05f));
            boomPhase += boomHz / SampleRate;
            var boom = MathF.Sin(2f * MathF.PI * boomPhase) * Lerp(0.7f, 1.2f, s) * MathF.Exp(-t / 0.16f);

            // 鋭い破裂（バチッ）: 最初の 2 ms の強いノイズ（低域を落とした分）。
            var crack = (white - low) * 2.2f * MathF.Exp(-t / 0.0018f);

            samples[n] = burst + crackle + buzz + zap + boom + crack;
        }

        return HitSound.ToPcm16(samples, ClashLoudness * (0.75f + (0.25f * s)));
    }

    /// <summary>焼き切った音。<paramref name="cells"/> は消えたセルの数、<paramref name="tissueShare"/> はうち肉・臓器の割合（湯気の沸く音が強い）。</summary>
    public static byte[] Burn(int cells, float tissueShare, int seed)
    {
        var s = Math.Clamp(MathF.Log10(1f + Math.Max(0, cells)) / 2.3f, 0f, 1f); // 1 セルで 0.13、200 セルで 1
        var wet = Math.Clamp(tissueShare, 0f, 1f);
        var random = new Random(seed);
        var length = (int)(SampleRate * Lerp(0.18f, 0.55f, s));
        var samples = new float[length];
        var high = 0f;
        var highAlpha = OnePole(Lerp(2600f, 1600f, wet));
        var fry = new Resonator(Lerp(5200f, 3600f, wet), 0.7f);
        var hum = 0f;
        for (var n = 0; n < length; n++)
        {
            var t = n / (float)SampleRate;
            var u = n / (float)length;
            var white = (random.NextSingle() * 2f) - 1f;

            // 沸く・融ける（シュー）: 低域を抜いたノイズ。立ち上がり 8 ms、終わりへなめらかに消える。
            high += highAlpha * (white - high);
            var hiss = (white - high) * 0.55f;
            var env = MathF.Min(1f, t / 0.008f) * MathF.Pow(1f - u, 1.1f);

            // 揚げ物の弾け（パチパチ）: 肉の水が沸いて弾ける粒。濡れた物ほど多い。
            var grain = random.NextSingle() < Lerp(0.02f, 0.09f, wet) ? white * 3f : 0f;
            var pop = fry.Next(grain) * 0.4f;

            // 刃の唸りが負荷で少し持ち上がる（低い正弦の波、震える）。
            hum += 2f * MathF.PI * (96f + (14f * MathF.Sin(2f * MathF.PI * 23f * t))) / SampleRate;
            var tone = MathF.Sin(hum) * 0.25f * s;

            samples[n] = (hiss + pop) * env + (tone * env);
        }

        return HitSound.ToPcm16(samples, BurnLoudness * (0.55f + (0.45f * s)));
    }

    /// <summary>
    /// 振りの唸り（重い「ヴォォン」）。<paramref name="tipSpeed"/> は刃の先の速さ [m/s]（<see cref="HumSpeed"/> 未満でも作れるが、鳴らす側が選ぶ）。
    /// 52 Hz の基音に 1 オクターブ下の重い芯と、わずかにずれた 2 本目（うなりのゆらぎ）・倍音を重ね、低域の風切りのノイズを乗せ、
    /// 軽く飽和させて太くする。立ち上がりはゆっくり、通り過ぎるときに高さが上がって下がる。
    /// </summary>
    public static byte[] Hum(float tipSpeed, int seed)
    {
        var s = Math.Clamp((tipSpeed - HumSpeed) / (HumFullSpeed - HumSpeed), 0f, 1f);
        var random = new Random(seed);
        var length = (int)(SampleRate * Lerp(0.8f, 0.55f, s));
        var samples = new float[length];
        var baseHz = 52f * (0.97f + (0.06f * random.NextSingle()));
        var phase = 0f;
        var phase2 = 0f;
        var noise = 0f;
        var noiseAlpha = OnePole(520f);
        var wobble = 3f + (3f * random.NextSingle());
        for (var n = 0; n < length; n++)
        {
            var t = n / (float)SampleRate;
            var u = n / (float)length;
            // 膨らみ（ゆっくり立ち上がり、通り過ぎてから長く尾を引く）。
            var bell = MathF.Pow(MathF.Sin(MathF.PI * MathF.Pow(u, 0.75f)), 1.4f);
            var hz = baseHz * (1f + ((0.25f + (0.45f * s)) * bell));
            phase += hz / SampleRate;
            phase -= MathF.Floor(phase);
            phase2 += hz * 1.012f / SampleRate;
            phase2 -= MathF.Floor(phase2);
            var p = 2f * MathF.PI * phase;
            var p2 = 2f * MathF.PI * phase2;
            var sub = MathF.Sin(0.5f * p) * 0.9f;
            var tone = MathF.Sin(p) + (0.7f * MathF.Sin(2f * p)) + (0.45f * MathF.Sin(3f * p)) + (0.3f * MathF.Sin(4f * p)) + (0.15f * MathF.Sin(6f * p));
            var beat = MathF.Sin(p2) + (0.6f * MathF.Sin(2f * p2)) + (0.3f * MathF.Sin(3f * p2));
            noise += noiseAlpha * ((random.NextSingle() * 2f) - 1f - noise);
            var shake = 1f + (0.12f * MathF.Sin(2f * MathF.PI * wobble * t));
            var raw = (sub + (0.55f * tone) + (0.35f * beat) + (noise * 2.2f * (0.3f + s))) * shake * bell;
            samples[n] = MathF.Tanh(1.6f * raw) * 0.8f; // 軽い飽和で太く
        }

        return HitSound.ToPcm16(samples, HumLoudness * (0.55f + (0.45f * s)));
    }

    private static float OnePole(float cutoffHz) => 1f - MathF.Exp(-2f * MathF.PI * cutoffHz / SampleRate);

    private static float Lerp(float a, float b, float t) => a + ((b - a) * Math.Clamp(t, 0f, 1f));

    /// <summary>2 極の共鳴の帯域通過（分子の零点で直流を落とす）。</summary>
    private sealed class Resonator(float centerHz, float r)
    {
        private readonly float _a1 = 2f * r * MathF.Cos(2f * MathF.PI * centerHz / SampleRate);
        private readonly float _a2 = -r * r;
        private float _x1, _x2, _y1, _y2;

        public float Next(float x)
        {
            var y = (x - _x2) + (_a1 * _y1) + (_a2 * _y2);
            _x2 = _x1;
            _x1 = x;
            _y2 = _y1;
            _y1 = y;
            return y;
        }
    }
}
