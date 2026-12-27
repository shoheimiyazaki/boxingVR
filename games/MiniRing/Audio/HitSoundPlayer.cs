using System.Globalization;
using Aigis.Audio;
using Aigis.Render.Voxels;
using MiniRing.Voxels;

namespace MiniRing.Audio;

/// <summary>
/// 打撃のたびに <see cref="HitSound"/> を鳴らす。音色は強さ 8 段 × 芯 4 段 × 当たった場所 3 種で、
/// 初めて使うときに合成してキャッシュする。毎回ピッチを少し揺らして、同じ音の繰り返しに聞こえないようにする。
/// 音の揺らぎは試合の決定性（リプレイ）とは無関係。音声デバイスがなければ何もしない。
/// </summary>
public sealed class HitSoundPlayer : IDisposable
{
    private const int IntensityLevels = 8;
    private const int CleanLevels = 4;
    private const int MaxVoices = 24;

    /// <summary>床に落ちる音が使わずに残しておく声の数（打撃・砕ける音・致命傷のため）。</summary>
    private const int ReservedForBreaks = 12;
    private const int FatalVariants = 2;

    private readonly IAudioBackend _backend;
    private readonly Dictionary<(int Intensity, int Clean, HitTarget Target, HitSurface Surface), AudioClip> _clips = [];
    private readonly List<int> _voices = [];
    private readonly Random _variation = new();
    private readonly AudioClip?[] _fatal = new AudioClip?[FatalVariants];

    public HitSoundPlayer(IAudioBackend backend)
    {
        ArgumentNullException.ThrowIfNull(backend);
        _backend = backend;
    }

    /// <summary>既定の音声出力（Windows の既定デバイス。Quest Link 中は Link の音声出力）で鳴らす。</summary>
    public static HitSoundPlayer CreateDefault(BreakStyle breakStyle = VoxelBreakSound.DefaultStyle, bool playHits = true)
    {
        VoxelBreakSound.Prewarm(breakStyle);
        return new(new OpenAlAudioBackend()) { BreakStyle = breakStyle, PlayHits = playHits };
    }

    /// <summary>ボクセルが砕ける音・床に落ちる音の方式。</summary>
    public BreakStyle BreakStyle { get; init; } = VoxelBreakSound.DefaultStyle;

    /// <summary>パンチが当たる音を鳴らすか（既定は鳴らす。接触・破壊と集約する）。</summary>
    public bool PlayHits { get; init; } = true;

    private readonly ImpactAudio _impacts = new();
    private double _impactTime;

    /// <summary>全ホスト共通の衝撃音。重複した接触・破壊を集約してから1声として再生する。</summary>
    public void PlayImpacts(float dt, IReadOnlyList<HitEvent> hits, IReadOnlyList<ContactSoundEvent> contacts, IReadOnlyList<ShatterEvent> shatters,
        IReadOnlyList<WeaponHitEvent>? weaponHits = null)
        => PlayImpactCues(dt, ImpactAudio.Gather(hits, contacts, shatters, PlayHits, weaponHits), shatters);

    /// <summary>Plays value-only cues captured by the simulation owner; never reads a live fighter.</summary>
    public void PlayImpactCues(float dt, IReadOnlyList<ImpactCue> cues, IReadOnlyList<ShatterEvent> shatters)
    {
        if (!float.IsFinite(dt) || dt < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(dt));
        }
        _impactTime += dt;
        _duck.Step(dt);
        foreach (var voice in _impacts.Push(_impactTime, cues, BreakStyle))
        {
            if (voice.Cue.IsPrimary)
            {
                _duck.Strike(voice.Cue.Weight);
            }

            if (_backend.IsAvailable)
            {
                OpenAlAudioBackend.MakeCurrentOnThisThread();
                if (Room is { } listener && !voice.Cue.IsPrimary)
                {
                    StartSite(SceneAcoustics.Render(voice.Pcm, listener.Place(voice.Cue.Position), 1f));
                    continue;
                }

                Start(new AudioClip("impact", AudioSampleFormat.Mono16, HitSound.SampleRate, voice.Pcm, IsGenerated: true), 1f);
                if (Room is { } room && _voices.Count < MaxVoices - ReservedForBreaks && SceneAcoustics.Answer(voice.Pcm, room.Place(voice.Cue.Position)) is { } answer)
                {
                    StartSite(answer);
                }
            }
        }
        DuckSite();
        // 致命傷は一打の細かな破壊と別の、死亡を知らせる持続音。
        PlayShatters([.. shatters.Where(s => s.Fatal).Select(s => s with { Grains = [] })]);
    }

    public bool IsAvailable => _backend.IsAvailable;

    public void PlayAll(IReadOnlyList<HitEvent> hits)
    {
        ArgumentNullException.ThrowIfNull(hits);
        foreach (var hit in hits)
        {
            Play(hit);
        }
    }

    public void Play(in HitEvent hit)
    {
        if (!_backend.IsAvailable || !PlayHits)
        {
            return;
        }

        OpenAlAudioBackend.MakeCurrentOnThisThread();
        Reap();
        if (_voices.Count >= MaxVoices)
        {
            _backend.StopVoice(_voices[0]);
            _voices.RemoveAt(0);
        }

        var tone = HitTone.Of(hit);
        var key = ((int)MathF.Round(tone.Intensity * (IntensityLevels - 1)), (int)MathF.Round(tone.Clean * (CleanLevels - 1)), tone.Target, tone.Surface); // 打った面の材質（グローブ・素手・鉄）ごとに別の音
        if (!_clips.TryGetValue(key, out var clip))
        {
            var quantized = new HitTone(key.Item1 / (float)(IntensityLevels - 1), key.Item2 / (float)(CleanLevels - 1), key.Target, key.Surface);
            var name = string.Create(CultureInfo.InvariantCulture, $"hit_{key.Surface}_{key.Target}_{key.Item1}_{key.Item2}");
            clip = new AudioClip(name, AudioSampleFormat.Mono16, HitSound.SampleRate, HitSound.Synthesize(quantized, seed: key.GetHashCode()), IsGenerated: true);
            _clips[key] = clip;
        }

        var pitch = 1f + ((_variation.NextSingle() - 0.5f) * 0.08f);
        _voices.Add(_backend.Play(clip, volume: 1f, shouldLoop: false, pitch));
    }

    /// <summary>
    /// 砕けたボクセルの音（<see cref="VoxelBreakSound"/>）: 1 発ごとに、砕けたボクセルの粒を重ねた音を合成して鳴らす。
    /// 致命傷なら、その上に致命傷の音も鳴らす。
    /// </summary>
    public void PlayShatters(IReadOnlyList<ShatterEvent> shatters)
    {
        ArgumentNullException.ThrowIfNull(shatters);
        if (!_backend.IsAvailable || shatters.Count == 0)
        {
            return;
        }

        OpenAlAudioBackend.MakeCurrentOnThisThread();
        foreach (var shatter in shatters)
        {
            if (shatter.Grains.Count > 0)
            {
                var pcm = VoxelBreakSound.Synthesize(shatter, _variation.Next(), BreakStyle);
                Start(new AudioClip("shatter", AudioSampleFormat.Mono16, VoxelBreakSound.SampleRate, pcm, IsGenerated: true), 1f);
            }

            if (shatter.Fatal)
            {
                var v = _variation.Next(FatalVariants);
                _fatal[v] ??= new AudioClip($"fatal_{v}", AudioSampleFormat.Mono16, VoxelBreakSound.SampleRate, VoxelBreakSound.Fatal(seed: 7 + v, BreakStyle), IsGenerated: true);
                Start(_fatal[v]!, 1f);
            }
        }
    }

    /// <summary>1 ステップぶんの、床に落ちた破片の音（パラパラ）。</summary>
    public void PlayLandings(IReadOnlyList<DebrisLanding> landings)
    {
        ArgumentNullException.ThrowIfNull(landings);
        if (!_backend.IsAvailable || landings.Count == 0)
        {
            return;
        }

        OpenAlAudioBackend.MakeCurrentOnThisThread();
        Reap();
        if (_voices.Count >= MaxVoices - ReservedForBreaks)
        {
            return; // 床の音は譲る: 砕ける音や致命傷の長い音を、古い順に押し出さないように
        }

        if (VoxelBreakSound.Landings(landings, _variation.Next(), BreakStyle) is { } landingPcm && _impacts.LimitBackground(_impactTime, landingPcm) is { } pcm)
        {
            if (Room is { } listener)
            {
                StartSite(SceneAcoustics.Render(pcm, listener.Place(landings[0].Position), 1f));
                return;
            }

            Start(new AudioClip("landing", AudioSampleFormat.Mono16, VoxelBreakSound.SampleRate, pcm, IsGenerated: true), 1f);
        }
    }

    /// <summary>1 ステップぶんの、振り抜いた拳の風切り音（小さく）。</summary>
    public void PlaySwings(IReadOnlyList<SwingEvent> swings)
    {
        ArgumentNullException.ThrowIfNull(swings);
        if (!_backend.IsAvailable || swings.Count == 0)
        {
            return;
        }

        OpenAlAudioBackend.MakeCurrentOnThisThread();
        foreach (var swing in swings)
        {
            Reap();
            if (_voices.Count >= MaxVoices - ReservedForBreaks)
            {
                return;
            }

            if (SwingSound.Synthesize(swing.Speed, _variation.Next()) is { } pcm)
            {
                Start(new AudioClip("swing", AudioSampleFormat.Mono16, SwingSound.SampleRate, pcm, IsGenerated: true), 1f);
            }
        }
    }

    /// <summary>1 ステップぶんの、拳が体をかすめた音（打撃音に隠れるほど小さく）。</summary>
    public void PlayGrazes(IReadOnlyList<GrazeEvent> grazes)
    {
        ArgumentNullException.ThrowIfNull(grazes);
        if (!_backend.IsAvailable || grazes.Count == 0)
        {
            return;
        }

        OpenAlAudioBackend.MakeCurrentOnThisThread();
        foreach (var graze in grazes)
        {
            Reap();
            if (_voices.Count >= MaxVoices - ReservedForBreaks)
            {
                return;
            }

            Start(new AudioClip("graze", AudioSampleFormat.Mono16, GrazeSound.SampleRate, GrazeSound.Synthesize(graze.Speed, _variation.Next()), IsGenerated: true), 1f);
        }
    }

    /// <summary>1 ステップぶんの、物どうしが何も壊さずにぶつかった音（金属どうし・グローブと皮膚など、材質の組ごと）。</summary>
    public void PlayContacts(IReadOnlyList<ContactSoundEvent> contacts)
    {
        ArgumentNullException.ThrowIfNull(contacts);
        if (!_backend.IsAvailable || contacts.Count == 0)
        {
            return;
        }

        OpenAlAudioBackend.MakeCurrentOnThisThread();
        foreach (var contact in contacts)
        {
            Reap();
            if (_voices.Count >= MaxVoices - ReservedForBreaks)
            {
                return;
            }

            // 音量は合成した波形の山にすでに入っている（ContactSound.Loudness）ので 1 で鳴らす。
            Start(new AudioClip("contact", AudioSampleFormat.Mono16, ContactSound.SampleRate, ContactSound.Synthesize(contact.Pair, contact.Strength, _variation.Next()), IsGenerated: true), 1f);
        }
    }

    /// <summary>主審の笛（<see cref="OfficialWhistle"/>）。ゴングと同じく、ほかの音が多くても必ず鳴らす。</summary>
    public void PlayOfficial(IReadOnlyList<string> words)
    {
        ArgumentNullException.ThrowIfNull(words);
        if (!_backend.IsAvailable || words.Count == 0)
        {
            return;
        }

        OpenAlAudioBackend.MakeCurrentOnThisThread();
        foreach (var whistle in words.Select(OfficialWhistle.Synthesize).OfType<byte[]>())
        {
            Reap();
            Start(new AudioClip("official", AudioSampleFormat.Mono16, HitSound.SampleRate, whistle, IsGenerated: true), 1f);
        }
    }

    /// <summary>1 ステップぶんの、部位が切り離された音（骨が折れる音と裂ける音）。</summary>
    public void PlaySevers(IReadOnlyList<SeverEvent> severs)
    {
        ArgumentNullException.ThrowIfNull(severs);
        if (!_backend.IsAvailable || severs.Count == 0)
        {
            return;
        }

        OpenAlAudioBackend.MakeCurrentOnThisThread();
        foreach (var sever in severs)
        {
            Reap();
            if (_voices.Count >= MaxVoices - ReservedForBreaks)
            {
                return;
            }

            Start(new AudioClip("sever", AudioSampleFormat.Mono16, SeverSound.SampleRate, SeverSound.Synthesize(sever.Strength, _variation.Next()), IsGenerated: true), 1f);
        }
    }

    /// <summary>1 ステップぶんのライトセーバーの音（刃どうし・焼き切り・振りの唸り、<see cref="PlasmaAudio"/> が選んだ物）。</summary>
    public void PlayPlasma(IReadOnlyList<PlasmaCue> cues)
    {
        ArgumentNullException.ThrowIfNull(cues);
        if (!_backend.IsAvailable || cues.Count == 0)
        {
            return;
        }

        OpenAlAudioBackend.MakeCurrentOnThisThread();
        foreach (var cue in cues)
        {
            Reap();
            // 唸りは床に落ちる音と同じく、打撃・砕ける音のための声を残す。刃どうし・焼き切りは打撃の側。
            if (_voices.Count >= MaxVoices - (cue.Kind == PlasmaCueKind.Hum ? ReservedForBreaks : 0))
            {
                continue;
            }

            Start(new AudioClip("plasma", AudioSampleFormat.Mono16, PlasmaSound.SampleRate, cue.Synthesize(_variation.Next()), IsGenerated: true), 1f);
        }
    }

    /// <summary>銃の音（発射と仕掛け）。仕掛けは打撃・発射のための声を残す。</summary>
    public void PlayGuns(IReadOnlyList<GunCue> cues)
    {
        ArgumentNullException.ThrowIfNull(cues);
        if (!_backend.IsAvailable || cues.Count == 0)
        {
            return;
        }

        OpenAlAudioBackend.MakeCurrentOnThisThread();
        foreach (var cue in cues)
        {
            Reap();
            if (_voices.Count < MaxVoices - (cue.Kind == GunCueKind.Shot ? 0 : ReservedForBreaks))
            {
                Start(new AudioClip("gun", AudioSampleFormat.Mono16, GunSound.SampleRate, cue.Synthesize(_variation.Next()), IsGenerated: true), 1f);
            }
        }
    }

    /// <summary>1 ステップぶんの会場の物が壊れる・落ちる音（<see cref="SiteAudio"/> が選んだ物）。打撃・砕ける音のための声は残す。</summary>
    public void PlaySite(IReadOnlyList<SiteCue> cues)
    {
        ArgumentNullException.ThrowIfNull(cues);
        if (!_backend.IsAvailable || cues.Count == 0)
        {
            return;
        }

        OpenAlAudioBackend.MakeCurrentOnThisThread();
        foreach (var cue in cues)
        {
            Reap();
            if (_voices.Count >= MaxVoices - ReservedForBreaks)
            {
                return; // 大きい順に並んでいる
            }

            StartSite(cue.Render());
        }
    }

    /// <summary>これから渡す音の歩の、聞く側。会場に響き（<see cref="StageAcoustics"/>）があれば、当たり・破片・打撃の返りを部屋に置く。無ければ今までどおり耳元のモノラル。</summary>
    public SoundListener? Listener { get; set; }

    private SoundListener? Room => Listener is { Room: not null } ? Listener : null;

    /// <summary>背景の線の声を鳴らす（左右交互の PCM。打撃が鳴る間は下がる）。</summary>
    private void StartSite(byte[] stereo)
    {
        var voice = _backend.Play(new AudioClip("site", AudioSampleFormat.Stereo16, HitSound.SampleRate, stereo, IsGenerated: true), volume: _duck.Gain, shouldLoop: false, 1f);
        _voices.Add(voice);
        _site.Add(voice);
    }

    /// <summary>会場の物の音の声（<see cref="_voices"/> のうち）と、打撃が鳴る間それを下げる量。</summary>
    private readonly List<int> _site = [];
    private readonly BackgroundDuck _duck = new();

    private void DuckSite()
    {
        if (_site.Count == 0 || !_backend.IsAvailable)
        {
            return;
        }

        OpenAlAudioBackend.MakeCurrentOnThisThread();
        _site.RemoveAll(voice => !_voices.Contains(voice) || !_backend.IsPlaying(voice));
        foreach (var voice in _site)
        {
            _backend.SetVolume(voice, _duck.Gain);
        }
    }

    /// <summary>
    /// 会場のざわめきと反応の音を、別のスレッドで前もって作り始める（テレビ中継のモード。合成は 1 秒近くかかるので、試合の歩を止めない）。
    /// できたら <see cref="PlayCrowd"/> が鳴らし始める。反応は種類ごとに強さ 3 段 × 揺らぎ 3 通りを作っておく。
    /// </summary>
    public void PrepareCrowd(int seed, float ambienceSeconds = 20f)
    {
        if (!_backend.IsAvailable || _crowd is not null)
        {
            return;
        }

        _crowd = Task.Run(() =>
        {
            var ambience = CrowdSound.ToPcm(CrowdSound.Ambience(ambienceSeconds, seed));
            var reactions = new Dictionary<(CrowdReaction, int, int), byte[]>();
            foreach (var reaction in Enum.GetValues<CrowdReaction>())
            {
                for (var level = 0; level < CrowdLevels; level++)
                {
                    for (var variant = 0; variant < CrowdVariants; variant++)
                    {
                        reactions[(reaction, level, variant)] = CrowdSound.ToPcm(CrowdSound.React(reaction, (level + 0.5f) / CrowdLevels, seed + (31 * variant) + level));
                    }
                }
            }

            return (ambience, (IReadOnlyDictionary<(CrowdReaction, int, int), byte[]>)reactions);
        });
    }

    private const int CrowdLevels = 3;
    private const int CrowdVariants = 3;
    private Task<(byte[] Ambience, IReadOnlyDictionary<(CrowdReaction, int, int), byte[]> Reactions)>? _crowd;
    private int? _ambience;

    /// <summary>会場の反応（歓声・どよめき・カウントの掛け声）を 1 つ鳴らす。音がまだできていなければ鳴らさない（ざわめきも、できたら流し始める）。</summary>
    public void PlayCrowd(CrowdCue cue)
    {
        if (!_backend.IsAvailable || _crowd is not { IsCompletedSuccessfully: true } ready)
        {
            return;
        }

        OpenAlAudioBackend.MakeCurrentOnThisThread();
        var (ambience, reactions) = ready.Result;
        _ambience ??= _backend.Play(new AudioClip("crowd", AudioSampleFormat.Mono16, CrowdSound.SampleRate, ambience, IsGenerated: true), volume: 1f, shouldLoop: true);
        if (cue.Reaction is { } reaction && reactions.TryGetValue((reaction, Math.Clamp((int)(cue.Intensity * CrowdLevels), 0, CrowdLevels - 1), Math.Abs(cue.Seed) % CrowdVariants), out var pcm))
        {
            Reap();
            if (_voices.Count >= MaxVoices - ReservedForBreaks)
            {
                return; // 砕ける音・ゴングの声を奪わない
            }

            Start(new AudioClip("cheer", AudioSampleFormat.Mono16, CrowdSound.SampleRate, pcm, IsGenerated: true), 1f);
        }
    }

    /// <summary>ラウンドのゴング（<see cref="GongSound"/>）。他の音で声が埋まっていても、いちばん古い声を止めて鳴らす。</summary>
    public void PlayBell(RoundBell bell)
    {
        if (!_backend.IsAvailable || GongSound.Synthesize(bell) is not { } pcm)
        {
            return;
        }

        OpenAlAudioBackend.MakeCurrentOnThisThread();
        Start(new AudioClip("gong", AudioSampleFormat.Mono16, GongSound.SampleRate, pcm, IsGenerated: true), 1f);
    }

    private void Start(AudioClip clip, float pitch)
    {
        Reap();
        if (_voices.Count >= MaxVoices)
        {
            _backend.StopVoice(_voices[0]);
            _voices.RemoveAt(0);
        }

        _voices.Add(_backend.Play(clip, volume: 1f, shouldLoop: false, pitch));
    }

    /// <summary>鳴り終わった声を片付ける（OpenAL の音源とバッファを解放する）。</summary>
    private void Reap()
    {
        for (var i = _voices.Count - 1; i >= 0; i--)
        {
            if (!_backend.IsPlaying(_voices[i]))
            {
                _backend.StopVoice(_voices[i]);
                _voices.RemoveAt(i);
            }
        }
    }

    public void Dispose()
    {
        if (_ambience is { } ambience)
        {
            _backend.StopVoice(ambience);
        }

        foreach (var voice in _voices)
        {
            _backend.StopVoice(voice);
        }

        _voices.Clear();
        _backend.Dispose();
    }
}
