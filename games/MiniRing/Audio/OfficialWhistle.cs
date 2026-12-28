namespace MiniRing.Audio;

/// <summary>
/// 主審の笛（素材ファイルなし・合成）: 学校の体育で使う、玉の入ったホイッスル。<see cref="BoxingGame.RecentOfficialCalls"/> の言葉を、吹く長さと回数だけで言い分ける。
/// 始め・やめ・一本は短く 1 回（ピッ）、反則は続けて 2 回（ピピ）、試合の終わりは長く 1 回（ピーッ）、ダウンの数えはごく短く 1 回。相打ちは誰の一本でもなく試合も止まらないので吹かない。
/// <para>音の作り: 息で鳴る筒の高さ（約 2.9 kHz）を、中で回る玉が 1 秒に 36 回ふさぎ、そのたびに大きさと高さが揺れる（ピリリ）。吹き始めは息の圧が上がるまで少し低い。</para>
/// </summary>
public static class OfficialWhistle
{
    /// <summary>筒の高さ [Hz] と、玉がふさぐ速さ [1/s]・そのときの大きさと高さの揺れ（割合）。</summary>
    private const float Pipe = 2900f;
    private const float PeaRate = 36f;
    private const float PeaDepth = 0.45f;
    private const float PeaBend = 0.022f;

    /// <summary>息の立ち上がりと止む時間 [s]（舌で切る）。</summary>
    private const float Attack = 0.012f;
    private const float Release = 0.025f;

    /// <summary>音量。3 kHz は耳がいちばん敏い高さなので、ゴング（<see cref="GongSound.Loudness"/>）より下げる。</summary>
    private const float Loudness = 0.3f;

    /// <summary>短い 1 回・反則の 1 回・その間・数え・終わりの長さ [s]。</summary>
    private const float Short = 0.2f;
    private const float Foul = 0.13f;
    private const float FoulGap = 0.09f;
    private const float Tick = 0.09f;
    private const float Long = 1.1f;

    /// <summary>この歩の合図の言葉（旗を下ろすだけの合図は除く）。</summary>
    public static string[] Gather(BoxingGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        return game.RecentOfficialCalls.Count == 0 ? [] : [.. game.RecentOfficialCalls.Where(c => c.Word.Length > 0).Select(c => c.Word)];
    }

    /// <summary>言葉ごとの、吹く長さの並び [s]（空なら吹かない）。技の名前（面・小手…）は一本と同じ。</summary>
    public static IReadOnlyList<float> Blows(string word)
    {
        ArgumentException.ThrowIfNullOrEmpty(word);
        return word switch
        {
            "SHOBUARI" or "HIKIWAKE" => [Long],
            "HANSOKU" => [Foul, Foul],
            "AIUCHI" => [],
            _ when word.StartsWith("COUNT", StringComparison.Ordinal) => [Tick],
            _ => [Short],
        };
    }

    /// <summary>言葉の笛（16-bit モノラル）。吹かない言葉は null。</summary>
    public static byte[]? Synthesize(string word)
    {
        var blows = Blows(word);
        if (blows.Count == 0)
        {
            return null;
        }

        const int rate = HitSound.SampleRate;
        var samples = new float[(int)((blows.Sum() + (FoulGap * (blows.Count - 1)) + 0.35f) * rate)]; // 後ろは響きの尾
        var start = 0f;
        foreach (var seconds in blows)
        {
            Blow(samples, (int)(start * rate), seconds);
            start += seconds + FoulGap;
        }

        HitSound.AddRoom(samples, 0.3f);
        return HitSound.ToPcm16(samples, Loudness);
    }

    private static void Blow(float[] samples, int from, float seconds)
    {
        const int rate = HitSound.SampleRate;
        var random = new Random(7); // 息の音。いつも同じ音にする
        var breath = Biquad.BandPass(Pipe, 1.5f);
        var phase = 0f;
        for (var i = 0; i < (int)(seconds * rate) && from + i < samples.Length; i++)
        {
            var t = (float)i / rate;
            var pressure = MathF.Min(1f, t / Attack) * MathF.Min(1f, (seconds - t) / Release);
            var pea = 0.5f - (0.5f * MathF.Cos(MathF.Tau * PeaRate * t)); // 0 = 開いている、1 = 玉がふさぐ
            phase += MathF.Tau * Pipe * (0.94f + (0.06f * pressure)) * (1f - (PeaBend * pea)) / rate;
            var tone = MathF.Sin(phase) + (0.16f * MathF.Sin(2f * phase)) + (0.07f * MathF.Sin(3f * phase));
            var hiss = breath.Process(((float)random.NextDouble() * 2f) - 1f);
            samples[from + i] += pressure * (((1f - (PeaDepth * pea)) * tone) + (0.35f * hiss));
        }
    }
}
