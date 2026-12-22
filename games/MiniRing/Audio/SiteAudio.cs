namespace MiniRing.Audio;

/// <summary>会場の壊れる・落ちる音 1 つぶんの合図。合成は <see cref="Synthesize"/>（試合の歩の外でもよい）。</summary>
public readonly record struct SiteCue(StructureSound Sound, int Seed)
{
    /// <summary>並べる順と間引きに使う大きさ 0〜1（<see cref="SiteSound"/> の音量と同じ式）。</summary>
    public float Loudness => SiteSound.LoudnessOf(Sound);

    public byte[] Synthesize() => SiteSound.Synthesize(Sound, Seed);
}

/// <summary>
/// 会場の備え付けの出来事（<see cref="BoxingGame.StructureSounds"/>）から、鳴らす音を選ぶ（動画・ゲーム・VR・再生で同じ選び方）。1 回の衝突は何歩にも分かれて届くので
/// <see cref="Window"/> 秒ぶんを 1 つにまとめ、きしみは仕事が貯まるたびに 1 回鳴らす。瓦礫がいちどに落ちても、鳴らすのは大きい順に <see cref="MaxStarts"/> 個まで。
/// 音だけの状態で、試合の計算には響かない（§1.6）。
/// </summary>
public sealed class SiteAudio
{
    /// <summary>1 回の衝突・砕けをまとめる長さ [s]（映像の 1 コマほど。遅れは耳に付かない）。</summary>
    public const float Window = 0.03f;

    /// <summary>同じ物の衝突を鳴らし直すまでの間 [s]（続けて触れ直す刻みより長く、遅れが耳に付かない長さ。跳ね返りはその後で別の音になる）。</summary>
    private const float Rest = 0.05f;

    /// <summary><see cref="Crowd"/> 秒の間に鳴らし始める数の上限（それより大きい音は、上限を越えても鳴らす）。</summary>
    public const int MaxStarts = 4;

    private const float Crowd = 0.15f;

    /// <summary>1 回のきしみで滑る長さ [m]（引っかかりが外れるまで。1 回ごとに 0.6〜1.4 倍にばらつく）。</summary>
    private const float SlipLength = 0.03f;

    /// <summary>これより小さい音は鳴らさない（ほかの音に隠れる。声の数を食うだけ）。</summary>
    private const float Audible = 0.1f;

    private sealed class Pending
    {
        public StructureSound Sound;
        public float Energy;
        public float Mass;
        public float Opened = float.NegativeInfinity;
        public bool Open;
    }

    private readonly Dictionary<int, Pending> _impacts = [];
    private readonly Dictionary<byte, Pending> _crumbles = [];
    private readonly Dictionary<int, (float Work, float Next)> _creaks = [];
    private readonly List<(float At, float Loudness)> _started = [];
    private readonly List<SiteCue> _ready = [];
    private readonly Random _variation = new(11);
    private float _time;

    /// <summary>この歩で鳴らす音の合図。<paramref name="dt"/> は今の歩の長さ [s]。</summary>
    public IReadOnlyList<SiteCue> Gather(BoxingGame game, float dt)
    {
        ArgumentNullException.ThrowIfNull(game);
        return Gather(game.StructureSounds, dt);
    }

    public IReadOnlyList<SiteCue> Gather(IReadOnlyList<StructureSound> sounds, float dt)
    {
        ArgumentNullException.ThrowIfNull(sounds);
        _time += dt;
        if (sounds.Count == 0 && _impacts.Count == 0 && _crumbles.Count == 0)
        {
            return [];
        }

        _ready.Clear();
        foreach (var sound in sounds)
        {
            switch (sound.Kind)
            {
                case StructureSoundKind.Impact:
                    Collect(_impacts, sound.Body, sound);
                    break;
                case StructureSoundKind.Crumble:
                    Collect(_crumbles, sound.Material, sound);
                    break;
                case StructureSoundKind.Strain:
                    Creak(sound);
                    break;
                default:
                    _creaks.Remove(sound.Body);
                    _ready.Add(new SiteCue(sound, _variation.Next()));
                    break;
            }
        }

        Close(_impacts);
        Close(_crumbles);
        _started.RemoveAll(s => _time - s.At > Crowd);
        var chosen = new List<SiteCue>();
        foreach (var cue in _ready.OrderByDescending(c => c.Loudness))
        {
            var loudness = cue.Loudness;
            if (loudness < Audible || (_started.Count >= MaxStarts && loudness <= _started.Max(s => s.Loudness)))
            {
                continue;
            }

            _started.Add((_time, loudness));
            chosen.Add(cue);
        }

        return chosen;
    }

    /// <summary>この歩の音を合成して返す（動画の混ぜ用）。</summary>
    public IEnumerable<byte[]> Step(BoxingGame game, float dt) => Gather(game, dt).Select(c => c.Synthesize());

    private void Collect<TKey>(Dictionary<TKey, Pending> into, TKey key, StructureSound sound) where TKey : notnull
    {
        if (!into.TryGetValue(key, out var pending))
        {
            into[key] = pending = new Pending();
        }

        if (!pending.Open)
        {
            (pending.Open, pending.Energy, pending.Mass) = (true, 0f, 0f);
            pending.Opened = MathF.Max(_time, pending.Opened + Window + Rest); // 鳴ったばかりなら、休みの後にまとめて
        }

        pending.Sound = sound;
        pending.Energy += sound.Energy;
        pending.Mass += sound.Mass;
    }

    private void Close<TKey>(Dictionary<TKey, Pending> from) where TKey : notnull
    {
        foreach (var (key, pending) in from.ToArray())
        {
            if (pending.Open && _time - pending.Opened >= Window)
            {
                pending.Open = false;
                var sound = pending.Sound with { Energy = pending.Energy };
                _ready.Add(new SiteCue(sound.Kind == StructureSoundKind.Crumble ? sound with { Mass = pending.Mass } : sound, _variation.Next()));
            }
            else if (!pending.Open && _time - pending.Opened > Window + Rest)
            {
                from.Remove(key); // もう同じ物の続きではない
            }
        }
    }

    private void Creak(StructureSound sound)
    {
        var slip = sound.Mass * 9.81f * SlipLength;
        if (!_creaks.TryGetValue(sound.Body, out var c))
        {
            c = (0f, 0.4f * slip); // 前触れの初めにすぐ 1 回鳴る（読むための手がかり）
        }

        c.Work += sound.Energy;
        if (c.Work >= c.Next)
        {
            _ready.Add(new SiteCue(sound with { Energy = c.Work }, _variation.Next()));
            c = (0f, slip * (0.6f + (0.8f * _variation.NextSingle())));
        }

        _creaks[sound.Body] = c;
    }
}
