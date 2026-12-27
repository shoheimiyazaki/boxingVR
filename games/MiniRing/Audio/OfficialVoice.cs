using System.Buffers.Binary;
using System.Collections.Concurrent;

namespace MiniRing.Audio;

/// <summary>
/// 主審の声（<see cref="BoxingGame.RecentOfficialCalls"/> の言葉 → 16-bit モノラルの音）。素材は <c>Assets/Official</c>（作り方は <c>tools/official-voice/make.py</c>）で、会場の響きを足す。
/// </summary>
public static class OfficialVoice
{
    private const string Folder = "MiniRing.Assets.Official.";

    /// <summary>音量（ゴングと同じ大きさ: 観客の上から会場じゅうに聞こえる）。</summary>
    private const float Loudness = GongSound.Loudness;

    private static readonly ConcurrentDictionary<string, byte[]> Clips = new(StringComparer.Ordinal);

    /// <summary>声の素材がある言葉。</summary>
    public static IReadOnlyList<string> Words { get; } =
        [.. typeof(OfficialVoice).Assembly.GetManifestResourceNames().Where(n => n.StartsWith(Folder, StringComparison.Ordinal)).Select(n => n[Folder.Length..^4]).Order(StringComparer.Ordinal)];

    /// <summary>この歩の声の言葉（旗を下ろすだけの、声の無い合図は除く）。</summary>
    public static string[] Gather(BoxingGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        return game.RecentOfficialCalls.Count == 0 ? [] : [.. game.RecentOfficialCalls.Where(c => c.Word.Length > 0).Select(c => c.Word)];
    }

    /// <summary>言葉の声。素材の無い言葉は例外（団体の決まりに足した技の名前の書き忘れを黙らせない）。</summary>
    public static byte[] Synthesize(string word) => Clips.GetOrAdd(word, static w =>
    {
        using var stream = typeof(OfficialVoice).Assembly.GetManifestResourceStream($"{Folder}{w}.wav")
            ?? throw new ArgumentException($"主審の声 '{w}' がありません（tools/official-voice/words.json に足して make.py で作る）。", nameof(word));
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        if (bytes.Length < 48 || BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(24)) != HitSound.SampleRate || BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(22)) != 1)
        {
            throw new InvalidDataException($"主審の声 '{w}' は 44.1 kHz のモノラルではありません（tools/official-voice/make.py で作る）。");
        }

        var samples = new float[((bytes.Length - 44) / 2) + (HitSound.SampleRate / 3)]; // 後ろは響きの尾
        for (var i = 0; i < (bytes.Length - 44) / 2; i++)
        {
            samples[i] = BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(44 + (2 * i))) / 32768f;
        }

        HitSound.AddRoom(samples, 0.25f);
        return HitSound.ToPcm16(samples, Loudness);
    });
}
