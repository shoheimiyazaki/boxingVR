using MiniRing.Audio;

namespace MiniRing.Arena;

/// <summary>
/// 動画の、会場の物の音だけの線: 戦いの音と別に貯め、打撃が鳴る間は下げて（<see cref="BackgroundDuck"/>）から混ぜる。左右の差は <see cref="Side"/> に分けて持つ（戦いの音は真ん中のまま）。
/// 生配信は先の時刻まで音を渡すので、貯めずに、鳴り始めた時の倍率で真ん中へ混ぜる。
/// </summary>
internal sealed class SiteStem(float[] audio, bool live)
{
    private readonly BackgroundDuck _duck = new();
    private float[]? _side;
    private float[]? _middle;
    private float _gain = 1f;
    private int _done;

    /// <summary>（左 − 右）/ 2。会場の物の音が 1 度も鳴らなければ null（動画はモノラルのまま）。</summary>
    public float[]? Side => _side;

    public float[] Middle => _middle ?? [];

    public void Strike(float loudness) => _duck.Strike(loudness);

    /// <summary>左右交互の 16-bit PCM を <paramref name="at"/> 秒から足す。</summary>
    public void Add(byte[] stereo, float at)
    {
        var middle = live ? audio : _middle ??= new float[audio.Length];
        var side = live ? null : _side ??= new float[audio.Length];
        var start = (int)(at * HitSound.SampleRate);
        var gain = live ? _duck.Gain : 1f;
        for (var i = 0; (4 * i) + 3 < stereo.Length && start + i < audio.Length; i++)
        {
            var (l, r) = (BitConverter.ToInt16(stereo, 4 * i) / 32768f, BitConverter.ToInt16(stereo, (4 * i) + 2) / 32768f);
            middle[start + i] += gain * (l + r) / 2f;
            if (side is not null)
            {
                side[start + i] += gain * (l - r) / 2f;
            }
        }
    }

    /// <summary>試合の 1 歩: <paramref name="at"/> 秒までの音に今の倍率を掛け（歩の間は直線でつなぐ）、戦いの音へ足す。</summary>
    public void Advance(float at, float dt)
    {
        Mix(Math.Min(audio.Length, (int)((at + dt) * HitSound.SampleRate)), _duck.Gain);
        _duck.Step(dt);
    }

    public void Finish() => Mix(audio.Length, 1f);

    private void Mix(int until, float gain)
    {
        var (from, before) = (_done, _gain);
        (_done, _gain) = (Math.Max(_done, until), gain);
        if (live || _middle is null || _side is null)
        {
            return;
        }

        for (var i = from; i < until; i++)
        {
            var g = before + ((gain - before) * MathF.Min(1f, (i - from + 1f) / Math.Min(until - from, 220))); // 5 ms より急に変えない
            _middle[i] *= g;
            _side[i] *= g;
            audio[i] += _middle[i];
        }
    }
}
