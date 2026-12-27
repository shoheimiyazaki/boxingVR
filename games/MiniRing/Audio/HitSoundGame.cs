using System.Numerics;
using Aigis.Physics;
using Aigis.Player;
using Aigis.Render;
using Aigis.Render.Voxels;
using MiniRing.Voxels;

namespace MiniRing.Audio;

/// <summary>
/// Aigis の <see cref="GameHost"/> 用: 別の試合（普段の試合・記録中の試合・再生）を包み、
/// 1 ステップごとにその間の打撃音を鳴らす。試合そのもの（物理・記録）には触れない。
/// 包んだ試合は呼び出し側のもの（ここでは破棄しない）。破棄するのは音だけ。
/// </summary>
public sealed class HitSoundGame : IGame<BoxingInput>
{
    private readonly IGame<BoxingInput> _inner;
    private readonly Func<IReadOnlyList<HitEvent>> _hits;
    private readonly HitSoundPlayer _sounds;
    private readonly Func<IReadOnlyList<ShatterEvent>>? _shatters;
    private readonly Func<IReadOnlyList<DebrisLanding>>? _landings;
    private readonly Func<IReadOnlyList<SwingEvent>>? _swings;
    private readonly Func<RoundBell>? _bells;
    private readonly Func<IReadOnlyList<SeverEvent>>? _severs;
    private readonly Func<IReadOnlyList<ContactSoundEvent>>? _contacts;
    private readonly Func<IReadOnlyList<WeaponHitEvent>>? _weaponHits;
    private readonly Action<HitSoundPlayer, float>? _afterStep;
    private readonly ReliableEventWorker<Action> _pendingSounds = new(static play => play());
    public bool DeferredPlayback { get; init; }
    public Func<float, IReadOnlyList<CrowdCue>>? CaptureCrowd { get; init; }

    /// <summary>1 歩の長さ [s] を受けて、その歩のライトセーバーの音の合図を返す（<see cref="PlasmaAudio.Gather"/>）。無ければ鳴らさない。</summary>
    public Func<float, IReadOnlyList<PlasmaCue>>? CapturePlasma { get; init; }

    /// <summary>1 歩の長さ [s] を受けて、その歩の会場の物が壊れる・落ちる音の合図を返す（<see cref="SiteAudio.Gather(BoxingGame, float, Vector3)"/>）。無ければ鳴らさない。</summary>
    public Func<float, IReadOnlyList<SiteCue>>? CaptureSite { get; init; }

    /// <summary>その歩の音を聞く側（<see cref="SoundListener.Of"/>。会場の響き）。無ければ部屋の返りを付けない。</summary>
    public Func<SoundListener>? CaptureListener { get; init; }

    /// <summary>その歩の銃の音の合図（<see cref="GunAudio.Gather"/>）。無ければ鳴らさない。</summary>
    public Func<IReadOnlyList<GunCue>>? CaptureGuns { get; init; }

    /// <summary>その歩の主審の合図の言葉（<see cref="OfficialWhistle.Gather"/>。笛で鳴らす）。無ければ鳴らさない。</summary>
    public Func<IReadOnlyList<string>>? CaptureOfficial { get; init; }

    /// <param name="inner">包む試合。</param>
    /// <param name="hits">直前の <see cref="Step"/> で起きた打撃。</param>
    /// <param name="sounds">鳴らす先。これはこのオブジェクトと一緒に破棄する。</param>
    /// <param name="shatters">直前の <see cref="Step"/> で砕けたボクセル（砕ける音）。</param>
    /// <param name="landings">直前の <see cref="Step"/> で床に落ちた破片（落ちる音）。</param>
    /// <param name="swings">直前の <see cref="Step"/> で振り抜かれた拳（風切り音）。</param>
    /// <param name="bells">直前の <see cref="Step"/> で鳴ったラウンドのゴング。</param>
    /// <param name="grazes">直前の <see cref="Step"/> で拳が体をかすめた瞬間。</param>
    /// <param name="severs">直前の <see cref="Step"/> で部位が切り離された瞬間。</param>
    /// <param name="afterStep">1 ステップごとに、鳴らす先と時間 [s] を渡して呼ぶ（会場の歓声など、包んだ側が足す音）。</param>
    /// <param name="contacts">直前の <see cref="Step"/> で物どうしが何も壊さずにぶつかった瞬間（当たった音）。</param>
    /// <param name="weaponHits">直前の歩で確定した、握った武器による打撃。</param>
    public HitSoundGame(IGame<BoxingInput> inner, Func<IReadOnlyList<HitEvent>> hits, HitSoundPlayer sounds,
        Func<IReadOnlyList<ShatterEvent>>? shatters = null, Func<IReadOnlyList<DebrisLanding>>? landings = null, Func<IReadOnlyList<SwingEvent>>? swings = null,
        Func<RoundBell>? bells = null, Func<IReadOnlyList<GrazeEvent>>? grazes = null, Func<IReadOnlyList<SeverEvent>>? severs = null,
        Action<HitSoundPlayer, float>? afterStep = null, Func<IReadOnlyList<ContactSoundEvent>>? contacts = null,
        Func<IReadOnlyList<WeaponHitEvent>>? weaponHits = null)
    {
        _afterStep = afterStep;
        _contacts = contacts;
        _weaponHits = weaponHits;
        _severs = severs;
        _bells = bells;
        _shatters = shatters;
        _landings = landings;
        _swings = swings;
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(hits);
        ArgumentNullException.ThrowIfNull(sounds);
        _inner = inner;
        _hits = hits;
        _sounds = sounds;
    }

    public PhysicsWorld World => _inner.World;
    public string StatusLine => _inner.StatusLine;
    public bool IsOver => _inner.IsOver;

    public void Step(BoxingInput input, float dt)
    {
        _inner.Step(input, dt);
        if (DeferredPlayback)
        {
            var shatters = (_shatters?.Invoke() ?? []).Select(s => s with { Grains = s.Grains.ToArray() }).ToArray();
            var cues = ImpactAudio.Gather(_hits(), _contacts?.Invoke() ?? [], shatters, _sounds.PlayHits, _weaponHits?.Invoke()).ToArray();
            var landings = (_landings?.Invoke() ?? []).ToArray();
            var swings = (_swings?.Invoke() ?? []).ToArray();
            var bell = _bells?.Invoke() ?? RoundBell.None;
            var severs = (_severs?.Invoke() ?? []).ToArray();
            var crowd = CaptureCrowd?.Invoke(dt).ToArray() ?? [];
            var plasma = CapturePlasma?.Invoke(dt).ToArray() ?? [];
            var site = CaptureSite?.Invoke(dt) ?? [];
            var listener = CaptureListener?.Invoke();
            var guns = CaptureGuns?.Invoke() ?? [];
            var official = CaptureOfficial?.Invoke() ?? [];
            _pendingSounds.Enqueue(() =>
            {
                _sounds.Listener = listener;
                _sounds.PlayImpactCues(dt, cues, shatters);
                _sounds.PlayLandings(landings);
                _sounds.PlaySwings(swings);
                _sounds.PlayBell(bell);
                _sounds.PlaySevers(severs);
                _sounds.PlayPlasma(plasma);
                _sounds.PlaySite(site);
                _sounds.PlayGuns(guns);
                _sounds.PlayOfficial(official);
                foreach (var cue in crowd) { _sounds.PlayCrowd(cue); }
            });
            return;
        }
        _sounds.Listener = CaptureListener?.Invoke();
        _sounds.PlayImpacts(dt, _hits(), _contacts?.Invoke() ?? [], _shatters?.Invoke() ?? [], _weaponHits?.Invoke());

        if (_landings is not null)
        {
            _sounds.PlayLandings(_landings());
        }

        if (_swings is not null)
        {
            _sounds.PlaySwings(_swings());
        }

        if (_bells is not null)
        {
            _sounds.PlayBell(_bells());
        }

        // かすりの速度だけのクリックは衝撃の重さと無関係なので、風切り音へ任せる。

        if (_severs is not null)
        {
            _sounds.PlaySevers(_severs());
        }

        if (CapturePlasma is not null)
        {
            _sounds.PlayPlasma(CapturePlasma(dt));
        }

        if (CaptureSite is not null)
        {
            _sounds.PlaySite(CaptureSite(dt));
        }

        if (CaptureGuns is not null)
        {
            _sounds.PlayGuns(CaptureGuns());
        }

        if (CaptureOfficial is not null)
        {
            _sounds.PlayOfficial(CaptureOfficial());
        }

        _afterStep?.Invoke(_sounds, dt); // 会場の歓声など、包んだ側が足す音
    }

    /// <summary>ボクセルの体（包んだ試合のもの）。これを中継しないとホストは体を描かない。</summary>
    public IReadOnlyList<VoxelVolumeDraw> BuildVoxelVolumes() => _inner.BuildVoxelVolumes();

    public IReadOnlyList<ParticleInstance> BuildParticles() => _inner.BuildParticles();

    public SceneLighting BuildLighting() => _inner.BuildLighting();

    public ShadowMapConfig? BuildShadow() => _inner.BuildShadow();

    public PostProcessSettings? BuildPostProcess() => _inner.BuildPostProcess();

    public (IReadOnlyList<PrimitiveInstance> Instances, IReadOnlyList<DebugLine> Lines) BuildRenderables() => _inner.BuildRenderables();

    public IReadOnlyList<ScreenTextDraw> BuildOverlayText(Matrix4x4 viewProjection, Vector2 screenSizePixels)
        => _inner.BuildOverlayText(viewProjection, screenSizePixels);

    public IReadOnlyList<UiShapeDraw> BuildOverlayShapes(Matrix4x4 viewProjection, Vector2 screenSizePixels)
        => _inner.BuildOverlayShapes(viewProjection, screenSizePixels);

    public void Dispose()
    {
        try { _pendingSounds.Dispose(); }
        finally { _sounds.Dispose(); }
    }

    /// <summary>Reports audio-worker failure to presentation without waiting for playback.</summary>
    public void PresentSounds()
    {
        _pendingSounds.ThrowIfFaulted();
    }
}
