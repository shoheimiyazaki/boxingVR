using System.Numerics;
using MiniRing.Venues;

namespace MiniRing.Audio;

/// <summary>会場の壊れる・落ちる音 1 つぶんの合図。合成は <see cref="Synthesize"/>（試合の歩の外でもよい）。</summary>
public readonly record struct SiteCue(StructureSound Sound, int Seed, SoundPlace? Place = null)
{
    /// <summary>並べる順と間引きに使う大きさ 0〜1（<see cref="SiteSound"/> の音量と同じ式）。</summary>
    public float Loudness => SiteSound.LoudnessOf(Sound);

    /// <summary>聞こえる大きさ 0〜1: 音の大きさ × 距離の弱まり。</summary>
    public float Heard => Loudness * (Place?.Gain ?? 1f);

    /// <summary>音源そのものの音（モノラル）。</summary>
    public byte[] Synthesize() => SiteSound.Synthesize(Sound, Seed);

    /// <summary>場所に置いた音（左右交互。<see cref="SceneAcoustics"/>）。</summary>
    public byte[] Render() => SceneAcoustics.Render(Synthesize(), Place ?? new SoundPlace(Vector3.Zero, Vector3.Zero, 0f, null));
}

/// <summary>
/// 会場の備え付けの出来事（<see cref="BoxingGame.StructureSounds"/>）から、鳴らす音を選ぶ（動画・ゲーム・VR・再生で同じ選び方）。1 回の衝突は何歩にも分かれて届くので
/// <see cref="Window"/> 秒ぶんを 1 つにまとめる。崩れかけの音は、前触れの始まりに 1 本。瓦礫がいちどに落ちても、鳴らすのは大きい順に <see cref="MaxStarts"/> 個まで。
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

    private const float Crowd = 0.3f;

    /// <summary><see cref="Crowd"/> 秒の内に鳴り始めた音のこの割合に届かない音は鳴らさない（大きい音の響きに隠れる。転がる梁の細かい当たりの連なりを、大きい当たりだけにする）。</summary>
    private const float Masked = 0.4f;

    /// <summary>これより小さい音は鳴らさない（ほかの音に隠れる。声の数を食うだけ）。</summary>
    private const float Audible = 0.15f;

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
    private readonly List<(float At, float Loudness)> _started = [];
    private readonly List<SiteCue> _ready = [];
    private readonly Random _variation = new(11);
    private float _time;

    /// <summary>この歩で鳴らす音の合図。<paramref name="dt"/> は今の歩の長さ [s]、<paramref name="right"/> は見ているカメラ（VR は頭）の右の向き（ゼロなら左右に振らない）。</summary>
    public IReadOnlyList<SiteCue> Gather(BoxingGame game, float dt, Vector3 right = default)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (game.StructureSounds.Count == 0 && _impacts.Count == 0 && _crumbles.Count == 0)
        {
            return Gather([], dt);
        }

        var origin = game.Ring.SurfaceCenter;
        var (red, blue) = (game.Player.ChestPosition - origin, game.Cpu.ChestPosition - origin);
        var middle = (red + blue) / 2f;
        var room = game.Venue is { } venue ? StagingCatalog.For(venue.Id)?.Acoustics : null;
        return Gather(game.StructureSounds, dt, point =>
        {
            var source = point - origin;
            var ear = Vector3.DistanceSquared(source, red) <= Vector3.DistanceSquared(source, blue) ? red : blue; // 危ない目にあう側の耳で聞く
            return new SoundPlace(source, ear, 0f, room, middle).Seen(right);
        });
    }

    public IReadOnlyList<SiteCue> Gather(IReadOnlyList<StructureSound> sounds, float dt, Func<Vector3, SoundPlace>? place = null)
    {
        ArgumentNullException.ThrowIfNull(sounds);
        _time += dt;
        if (sounds.Count == 0 && _impacts.Count == 0 && _crumbles.Count == 0)
        {
            return [];
        }

        _ready.Clear();
        var warnings = new List<SiteCue>(); // 前触れは避けるための手がかり: 間引かない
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
                    warnings.Add(new SiteCue(sound, _variation.Next()));
                    break;
                default:
                    _ready.Add(new SiteCue(sound, _variation.Next()));
                    break;
            }
        }

        Close(_impacts);
        Close(_crumbles);
        if (place is not null)
        {
            warnings = [.. warnings.Select(c => c with { Place = place(c.Sound.Point) })];
            var placed = _ready.Select(c => c with { Place = place(c.Sound.Point) }).ToArray();
            _ready.Clear();
            _ready.AddRange(placed);
        }

        _started.RemoveAll(s => _time - s.At > Crowd);
        var chosen = warnings;
        foreach (var cue in _ready.OrderByDescending(c => c.Heard))
        {
            var loudness = cue.Heard;
            if (loudness < Audible || _started.Any(s => loudness < Masked * s.Loudness) || (_started.Count >= MaxStarts && loudness <= _started.Max(s => s.Loudness)))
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
}
