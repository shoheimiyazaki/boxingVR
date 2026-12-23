using System.Buffers.Binary;
using System.Collections.Concurrent;
using MiniRing.Weapons;

namespace MiniRing.Audio;

/// <summary>銃の音 1 つぶんの合図: 何の音か・どの銃か。</summary>
public readonly record struct GunCue(GunCueKind Kind, WeaponKind Gun)
{
    public byte[] Synthesize(int seed) => GunSound.Play(Kind, Gun, seed);
}

public enum GunCueKind
{
    Shot,
    DryFire,
    MagazineOut,
    MagazineIn,
    RoundIn,

    /// <summary>遊底・ボルトを引く / 先台を引く。</summary>
    ActionBack,

    /// <summary>遊底・ボルトが前へ戻る / 先台を押す。</summary>
    ActionForward,
    Grab,
}

/// <summary>1 歩ぶんの銃の音を選ぶ（動画とゲームのホストで同じ選び方。試合の計算には響かない、§1.6）。</summary>
public static class GunAudio
{
    public static IReadOnlyList<GunCue> Gather(BoxingGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (game.Shots.Count == 0 && game.FirearmEvents.Count == 0)
        {
            return [];
        }

        var cues = new List<GunCue>();
        foreach (var shot in game.Shots)
        {
            cues.Add(new GunCue(GunCueKind.Shot, shot.Weapon.Kind));
        }

        foreach (var e in game.FirearmEvents)
        {
            var bolt = FirearmSpec.For(e.Weapon.Kind).HasBolt;
            GunCueKind? kind = e.Kind switch
            {
                FirearmEventKind.DryFire => GunCueKind.DryFire,
                FirearmEventKind.MagazineOut => GunCueKind.MagazineOut,
                FirearmEventKind.MagazineIn => GunCueKind.MagazineIn,
                FirearmEventKind.RoundIn => GunCueKind.RoundIn,
                FirearmEventKind.ActionBack when bolt => GunCueKind.ActionBack,
                FirearmEventKind.ActionForward when bolt => GunCueKind.ActionForward,
                // 先台は、手が動かし始めた時に鳴らし始める（録音は、擦れる音から突き当たる音までの 1 続き）。
                FirearmEventKind.PumpBack => GunCueKind.ActionBack,
                FirearmEventKind.PumpForward => GunCueKind.ActionForward,
                FirearmEventKind.Grab => GunCueKind.Grab,
                _ => null, // 薬莢は床に落ちた所で破片の音が鳴る
            };
            if (kind is { } k)
            {
                cues.Add(new GunCue(k, e.Weapon.Kind));
            }
        }

        return cues;
    }
}

/// <summary>
/// 銃の音: 実際の銃の録音（CC0。出典は Assets/CREDITS.md、切り出しは tools/gun-sounds/prepare.py）。弾入れを探る音だけは合成。同じ録音が続いても
/// 同じに聞こえないように、種で高さを 3% 揺らす（同じ種なら同じ音）。44.1 kHz・16-bit モノラル。
/// </summary>
public static class GunSound
{
    public const int SampleRate = HitSound.SampleRate;

    /// <summary>高さの揺らぎの幅（±）。</summary>
    private const float Vary = 0.03f;

    private static readonly ConcurrentDictionary<string, short[]> Clips = new();

    /// <summary>種類ごとの録音の組: 発射・弾倉と遊底・空撃ち。</summary>
    private static (string Shot, string Parts, string Dry) SetOf(WeaponKind gun) => gun switch
    {
        WeaponKind.Pistol => ("pistol", "pistol", "pistol"),
        WeaponKind.Pistol9 => ("pistol9", "pistol", "pistol"),
        WeaponKind.Pistol45 => ("pistol45", "pistol45", "pistol"),
        WeaponKind.Revolver => ("revolver", "revolver", "revolver"),
        WeaponKind.Shotgun => ("shotgun", "pump", "long"),
        WeaponKind.OverUnder => ("overunder", "overunder", "long"),
        WeaponKind.SubmachineGun => ("smg", "smg", "long"),
        WeaponKind.AssaultRifle => ("rifle", "rifle", "long"),
        WeaponKind.AntiMaterielRifle => ("antimateriel", "antimateriel", "long"),
        _ => throw new ArgumentOutOfRangeException(nameof(gun), gun, "銃だけ。"),
    };

    public static byte[] Play(GunCueKind kind, WeaponKind gun, int seed)
    {
        var set = SetOf(gun);
        var name = kind switch
        {
            GunCueKind.Shot => set.Shot + "-shot",
            GunCueKind.DryFire => set.Dry + "-dry",
            GunCueKind.MagazineOut => set.Parts + "-out",
            GunCueKind.MagazineIn => set.Parts + "-in",
            GunCueKind.RoundIn => "shell-in",
            GunCueKind.ActionBack => set.Parts + "-back",
            GunCueKind.ActionForward => set.Parts + "-forward",
            _ => null,
        };
        return name is null ? Rustle(seed) : Varied(Clip(name), seed);
    }

    private static byte[] Varied(short[] clip, int seed)
    {
        var pace = 1f + (Vary * ((2f * new Random(seed).NextSingle()) - 1f));
        var pcm = new byte[2 * (int)((clip.Length - 1) / pace)];
        for (var n = 0; n < pcm.Length / 2; n++)
        {
            var at = n * pace;
            var i = Math.Min((int)at, clip.Length - 2);
            var value = float.Lerp(clip[i], clip[i + 1], at - i);
            BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(2 * n), (short)value);
        }

        return pcm;
    }

    /// <summary>弾入れを探る、布の擦れる小さな音。</summary>
    private static byte[] Rustle(int seed)
    {
        var random = new Random(seed);
        var samples = new float[(int)(SampleRate * 0.12f)];
        var low = 0f;
        for (var n = 0; n < samples.Length; n++)
        {
            low += 0.18f * ((random.NextSingle() * 2f) - 1f - low);
            samples[n] = low * MathF.Sin(MathF.PI * n / samples.Length);
        }

        return HitSound.ToPcm16(samples, 0.12f);
    }

    /// <summary>埋め込みの録音を読む（prepare.py が書く 44 バイトの頭と PCM だけの形）。</summary>
    private static short[] Clip(string name) => Clips.GetOrAdd(name, static n =>
    {
        var resource = $"MiniRing.Assets.Guns.{n}.wav";
        using var stream = typeof(GunSound).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"埋め込みのリソース '{resource}' がありません（games/MiniRing/Assets/Guns と MiniRing.csproj を確かめてください）。");
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        if (bytes.Length < 48 || BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(24)) != SampleRate || BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(22)) != 1)
        {
            throw new InvalidDataException($"{resource} は 44.1 kHz のモノラルではありません（tools/gun-sounds/prepare.py で作る）。");
        }

        var samples = new short[(bytes.Length - 44) / 2];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(44 + (2 * i)));
        }

        return samples;
    });
}
