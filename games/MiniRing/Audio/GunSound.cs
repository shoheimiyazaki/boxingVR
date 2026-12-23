namespace MiniRing.Audio;

/// <summary>銃の音 1 つぶんの合図: 何の音か・強さ（発射はガスの運動量 [N·s]、仕掛けは 0〜1）・響きの長さ [s]。</summary>
public readonly record struct GunCue(GunCueKind Kind, float Strength, float ReverbSeconds)
{
    public byte[] Synthesize(int seed) => Kind == GunCueKind.Shot ? GunSound.Shot(Strength, ReverbSeconds, seed) : GunSound.Action(Kind, seed);
}

public enum GunCueKind
{
    Shot,
    DryFire,
    MagazineOut,
    MagazineIn,
    RoundIn,
    ActionBack,
    ActionForward,
    Grab,
}

/// <summary>1 歩ぶんの銃の音を選ぶ（動画とゲームのホストで同じ選び方。試合の計算には響かない、§1.6）。</summary>
public static class GunAudio
{
    /// <summary>囲まれた部屋と、開けた会場の響きの長さ [s]。</summary>
    private const float RoomReverb = 0.55f;
    private const float OpenReverb = 1.1f;

    public static IReadOnlyList<GunCue> Gather(BoxingGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (game.Shots.Count == 0 && game.FirearmEvents.Count == 0)
        {
            return [];
        }

        var reverb = game.HasRing ? RoomReverb : OpenReverb;
        var cues = new List<GunCue>();
        foreach (var shot in game.Shots)
        {
            cues.Add(new GunCue(GunCueKind.Shot, shot.Weapon.Firearm!.Spec.GasImpulse, reverb));
        }

        foreach (var e in game.FirearmEvents)
        {
            GunCueKind? kind = e.Kind switch
            {
                FirearmEventKind.DryFire => GunCueKind.DryFire,
                FirearmEventKind.MagazineOut => GunCueKind.MagazineOut,
                FirearmEventKind.MagazineIn => GunCueKind.MagazineIn,
                FirearmEventKind.RoundIn => GunCueKind.RoundIn,
                FirearmEventKind.ActionBack => GunCueKind.ActionBack,
                FirearmEventKind.ActionForward => GunCueKind.ActionForward,
                FirearmEventKind.Grab => GunCueKind.Grab,
                _ => null, // 薬莢は床に落ちた所で破片の音が鳴る
            };
            if (kind is { } k)
            {
                cues.Add(new GunCue(k, 1f, reverb));
            }
        }

        return cues;
    }
}

/// <summary>
/// 銃の音（合成。同じ値・同じ種なら同じ音）。発射は、銃口のガスの破裂（1 ms の圧の山と広い帯域の音）・低い胴鳴り・部屋の返りの 3 つ。ガスが多いほど低く長い。
/// 仕掛けは、金属の部品が当たる短い鳴り（当たる数と高さで部品の違いを出す）。44.1 kHz・16-bit モノラル。
/// </summary>
public static class GunSound
{
    public const int SampleRate = HitSound.SampleRate;

    /// <summary>発射の大きさ（いちばん大きい音）。</summary>
    private const float ShotLoudness = 1f;

    /// <summary>仕掛けの大きさ。</summary>
    private const float ActionLoudness = 0.4f;

    public static byte[] Shot(float gasImpulse, float reverbSeconds, int seed)
    {
        var size = MathF.Cbrt(Math.Clamp(gasImpulse, 0.1f, 5f) / 0.5f); // 破裂の長さは勢いの 1/3 乗（拳銃 = 1）
        var random = new Random(seed);
        var length = (int)(SampleRate * MathF.Max(0.35f, reverbSeconds));
        var samples = new float[length];
        var (low, dark, tail) = (0f, 0f, 0f);
        var lowAlpha = OnePole(5200f / size);
        var darkAlpha = OnePole(900f / size);
        var tailAlpha = OnePole(1500f / size);
        var phase = 0f;
        var vary = 0.94f + (0.12f * random.NextSingle());
        for (var n = 0; n < length; n++)
        {
            var t = n / (float)SampleRate;
            var white = (random.NextSingle() * 2f) - 1f;
            low += lowAlpha * (white - low);
            dark += darkAlpha * (white - dark);
            tail += tailAlpha * (white - tail);
            var x = t / (0.0011f * size);
            var blast = x < 6f ? (1f - x) * MathF.Exp(-x) * 2.4f : 0f; // 爆風の圧の形（正の山 → 負の谷）
            var crack = ((0.6f * white) + (1.6f * low)) * MathF.Exp(-t / (0.011f * size));
            var body = dark * 3.4f * MathF.Exp(-t / (0.05f * size));
            phase += (48f + (95f * MathF.Exp(-t / 0.03f))) * vary / size / SampleRate;
            var thump = MathF.Sin(2f * MathF.PI * phase) * 1.1f * MathF.Exp(-t / (0.06f * size));
            var room = tail * 0.75f * MathF.Min(1f, t / 0.018f) * MathF.Exp(-6.9f * t / reverbSeconds);
            samples[n] = blast + crack + body + thump + room;
        }

        HitSound.Saturate(samples, 1.9f);
        return HitSound.ToPcm16(samples, ShotLoudness);
    }

    /// <summary>仕掛けの音: 当たる時刻・鳴る高さ [Hz]・大きさの並び。</summary>
    public static byte[] Action(GunCueKind kind, int seed)
    {
        (float At, float Hz, float Gain)[] taps = kind switch
        {
            GunCueKind.DryFire => [(0f, 2900f, 0.8f)],
            GunCueKind.MagazineOut => [(0f, 2100f, 0.7f), (0.045f, 1100f, 0.5f)],
            GunCueKind.MagazineIn => [(0f, 950f, 0.7f), (0.035f, 1900f, 1f)],
            GunCueKind.RoundIn => [(0f, 1500f, 0.6f), (0.03f, 2300f, 0.7f)],
            GunCueKind.ActionBack => [(0f, 1700f, 0.8f), (0.02f, 1250f, 0.9f)],
            GunCueKind.ActionForward => [(0f, 1350f, 1f), (0.012f, 2500f, 0.8f)],
            _ => [(0f, 600f, 0.35f)],
        };
        var random = new Random(seed);
        var samples = new float[(int)(SampleRate * 0.2f)];
        foreach (var (at, hz, gain) in taps)
        {
            var from = (int)(at * SampleRate);
            var f = hz * (0.96f + (0.08f * random.NextSingle()));
            for (var n = from; n < samples.Length; n++)
            {
                var t = (n - from) / (float)SampleRate;
                var ring = (MathF.Sin(2f * MathF.PI * f * t) * MathF.Exp(-t / 0.014f)) + (0.6f * MathF.Sin(2f * MathF.PI * f * 2.76f * t) * MathF.Exp(-t / 0.007f));
                var scrape = ((random.NextSingle() * 2f) - 1f) * MathF.Exp(-t / 0.004f);
                samples[n] += gain * ((0.5f * ring) + scrape);
            }
        }

        return HitSound.ToPcm16(samples, ActionLoudness);
    }

    private static float OnePole(float cutoffHz) => 1f - MathF.Exp(-2f * MathF.PI * cutoffHz / SampleRate);
}
