using MiniRing.Audio;

namespace MiniRing.Arena;

/// <summary>
/// 会場の客の声（<see cref="CrowdSound"/>）を WAV で書き出す（<c>crowdsound --out dir</c>）: ざわめき 1 本と、反応の種類ごとに弱い・中・強い。
/// 番組の組み立て（<c>tools/feature/bout/live.py</c>）が、時計を止めた所では客も止まるように、映像とは別に重ねるため。
/// </summary>
internal static class CrowdSoundCommand
{
    public static readonly string[] OptionNames = ["out", "seconds", "seed"];

    /// <summary>反応の強さの段（0〜1 を 3 等分した真ん中）。</summary>
    private const int Levels = 3;

    public static int Run(Options o)
    {
        var folder = o.Get("out") ?? "";
        if (folder.Length == 0)
        {
            throw new ArgumentException("crowdsound には --out <フォルダ> が要ります。");
        }

        var (seconds, seed) = (o.Float("seconds", 40f), o.Int("seed", 1));
        Directory.CreateDirectory(folder);
        Write("ambience", CrowdSound.Ambience(seconds, seed));
        foreach (var reaction in Enum.GetValues<CrowdReaction>())
        {
            for (var level = 0; level < Levels; level++)
            {
                Write($"{reaction.ToString().ToLowerInvariant()}{level}", CrowdSound.React(reaction, (level + 0.5f) / Levels, seed + level));
            }
        }

        return 0;

        void Write(string name, float[] samples) => VideoMaker.WriteWav(Path.Combine(folder, name + ".wav"), samples, (float)samples.Length / CrowdSound.SampleRate);
    }
}
