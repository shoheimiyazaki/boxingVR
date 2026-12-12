using System.Diagnostics;
using System.Numerics;
using Aigis.Physics;
using Aigis.Player;
using Aigis.Render;
using Aigis.Render.Voxels;
using MiniRing.Characters;
using MiniRing.Presentation;
using MiniRing.Training;

namespace MiniRing.Studio;

/// <summary>
/// スタジオの窓が描く 1 つの「ゲーム」: 今のファイターを台の上に立たせ、パッケージが変わったら世界を作り直して表示を替える。
/// 切り替えはホストの主スレッド（<see cref="Step"/>）で行う（描画と同じスレッドなので途中の絵が混ざらない）。他のスレッド（見張り・つなぎ）は要求を置くだけ。
/// 変わった部位は <see cref="HighlightSeconds"/> だけ枠で光る（描画だけ）。壊れたファイルは前の体のまま、画面に赤で理由を出す。
/// </summary>
internal sealed class StudioGame : IGame<BoxingInput>, IMatchPresentation
{
    public const float HighlightSeconds = 1.5f;
    private const float ErrorSeconds = 12f;

    private sealed record Loaded(FighterCharacter Fighter, BoxingGame Game, SnapshotMatchGame Presentation, StageSource Source, Vector3 RulerBase) : IDisposable
    {
        public void Dispose() { Presentation.Dispose(); Source.Dispose(); }
    }

    private readonly string _root;
    private readonly ActivityLog _log;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly object _gate = new();
    private string? _requestedId;
    private string _scene;
    private bool _reloadRequested;
    private Loaded? _current;
    private ChangedPart _highlight;
    private double _highlightStart = -100;
    private string? _error;
    private double _errorAt = -100;
    private int _conditionIndex;
    private int _massPanel;
    private int _massPage;
    private int _forceVisible;
    private bool _ctVisible;
    private CtAxis _ctAxis;
    private int _ctIndex = CtSection.SliceCount / 2;

    public StudioGame(string root, ActivityLog log, string? initialId, string scene = "stand")
    {
        ValidateScene(scene);
        _scene = scene;
        _root = root;
        _log = log;
        _requestedId = initialId;
        _reloadRequested = initialId is not null;
    }

    public string? FighterId { get { lock (_gate) { return _current?.Fighter.Id ?? _requestedId; } } }
    public string Scene { get { lock (_gate) { return _scene; } } }
    internal BoxingGame? SceneGame => Current?.Game;
    public static void ValidateScene(string scene)
    {
        if (scene is not ("stand" or "bag" or "dummy")) { throw new ArgumentException("scene は stand / bag / dummy です", nameof(scene)); }
    }

    /// <summary>今の体の頭の位置・腰の位置（物理の空間）。まだ無ければ null。</summary>
    public (Vector3 Origin, Vector3 Head)? Pose
    {
        get
        {
            lock (_gate)
            {
                if (_current is null) { return null; }
                var sense = _current.Presentation.Latest.Player;
                return (sense.Self.Origin, sense.SelfHead);
            }
        }
    }

    /// <summary>表示するファイターを替える（<paramref name="id"/> が null なら今のまま読み直す）。どのスレッドからでも。</summary>
    public void Request(string? id, string? scene = null)
    {
        if (scene is not null) { ValidateScene(scene); }
        lock (_gate)
        {
            if (id is not null) { _requestedId = id; }
            if (scene is not null) { _scene = scene; }
            _reloadRequested = true;
        }
    }

    /// <summary>ファイルを変えず、表示する体の体質だけを切り替える。</summary>
    public void NextCondition()
    {
        lock (_gate)
        {
            _conditionIndex = (_conditionIndex + 1) % (BodyConditions.Entries.Count + 1);
            _reloadRequested = true;
        }
    }

    /// <summary>M キー: カード → 酸素の鎖 → 部位の質量 → カード（0 / 1 / 2）。</summary>
    public void ToggleMassPanel() => Interlocked.Exchange(ref _massPanel, (Volatile.Read(ref _massPanel) + 1) % 3);

    public void NextMassPage() => Interlocked.Increment(ref _massPage);
    public void ToggleForce() => Interlocked.Exchange(ref _forceVisible, Volatile.Read(ref _forceVisible) == 0 ? 1 : 0);

    public bool CtVisible => _ctVisible;
    public void ToggleCt() => _ctVisible = !_ctVisible;
    internal void ShowCt(CtAxis axis, int index) { _ctVisible = true; _ctAxis = axis; _ctIndex = Math.Clamp(index, 0, CtSection.SliceCount - 1); }
    public void NextCtAxis() => _ctAxis = (CtAxis)(((int)_ctAxis + 1) % 3);
    public void MoveCt(int delta) => _ctIndex = Math.Clamp(_ctIndex + delta, 0, CtSection.SliceCount - 1);
    public void DragCt(Vector2 position, Vector2 screen)
    {
        if (_ctVisible && CtView.Contains(position, screen)) { _ctIndex = CtSection.DragIndex(position.Y, CtView.Top, CtView.Height(screen)); }
    }

    public void ReportError(string message)
    {
        lock (_gate) { (_error, _errorAt) = (message, _clock.Elapsed.TotalSeconds); }
        _log.Add("× " + message, _clock.Elapsed.TotalSeconds);
    }

    public PhysicsWorld World => Current?.Presentation.World ?? _idleWorld;
    private readonly PhysicsWorld _idleWorld = new(Vector3.Zero);

    private Loaded? Current { get { lock (_gate) { return _current; } } }

    public string StatusLine => Current?.Presentation.StatusLine ?? "Studio";

    public bool IsOver => false;

    public void SubmitPresentation(BoxingInput input) => Step(input, 0f);

    public void Step(BoxingInput input, float dt)
    {
        ApplyPending();
        Current?.Presentation.Step(input, dt);
    }

    private void ApplyPending()
    {
        string? id;
        lock (_gate)
        {
            if (!_reloadRequested) { return; }
            _reloadRequested = false;
            id = _requestedId;
        }
        if (id is null) { return; }
        var (fighter, error) = FighterLoader.Load(_root, id);
        if (fighter is null)
        {
            ReportError(error ?? "読み込めません");
            return;
        }
        try
        {
            int conditionIndex;
            lock (_gate) { conditionIndex = _conditionIndex; }
            if (conditionIndex > 0)
            {
                var condition = BodyConditions.Entries[conditionIndex - 1];
                fighter = fighter with { Build = fighter.Build with { Condition = fighter.Build.Condition.Times(condition.Tissues).Validate() } };
            }
            var conditionName = conditionIndex == 0 ? "追加なし" : BodyConditions.Entries[conditionIndex - 1].Name;
            var next = Build(fighter, conditionName);
            Loaded? old;
            lock (_gate)
            {
                old = _current;
                _highlight = old is not null && old.Fighter.Id == fighter.Id ? ChangedParts.Compare(old.Fighter, fighter) : ChangedPart.None;
                _highlightStart = _clock.Elapsed.TotalSeconds;
                _current = next;
                _error = null;
            }
            old?.Dispose();
            _log.Add($"表示: {fighter.Name} ({fighter.Id}) 身長比 {fighter.Build.Height:0.###}", _clock.Elapsed.TotalSeconds);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or InvalidDataException)
        {
            ReportError($"{id}: 世界を作れません: {e.Message}");
        }
    }

    private Loaded Build(FighterCharacter fighter, string conditionName)
    {
        var opponent = CharacterRoster.All.First(c => c.Id != fighter.Id);
        var scene = Scene;
        var corners = CharacterBout.For(fighter, opponent, 1, referee: false) with
        {
            Ring = scene switch { "bag" => BagSession.Ring, "dummy" => RingLayout.DrillBoxing, _ => RingLayout.BalanceStage },
            Training = scene == "bag" ? TrainingScene.HeavyBag : null,
        };
        var game = new BoxingGame(seed: 1, corners: corners);
        try
        {
            var ct = CtSection.Capture(game.Player);
            var source = new StageSource(game, conditionName, () => Volatile.Read(ref _massPanel) == 2, () => Volatile.Read(ref _massPage), fighter.Name, FighterCategories.Of(fighter), () => Volatile.Read(ref _massPanel) != 0, ct, () => (_ctVisible, _ctAxis, _ctIndex), () => Volatile.Read(ref _forceVisible) != 0);
            var presentation = new SnapshotMatchGame(game, source, () => 1f);
            return new Loaded(fighter, game, presentation, source, game.Player.PelvisPosition);
        }
        catch
        {
            game.Dispose();
            throw;
        }
    }

    public (IReadOnlyList<PrimitiveInstance> Instances, IReadOnlyList<DebugLine> Lines) BuildRenderables()
    {
        var current = Current;
        if (current is null) { return ([], []); }
        var (instances, lines) = current.Presentation.BuildRenderables();
        var extra = new List<DebugLine>(lines);
        var display = current.Game.Display;
        extra.AddRange(Ruler(current, display));
        ChangedPart parts;
        double start;
        lock (_gate) { (parts, start) = (_highlight, _highlightStart); }
        var age = (float)(_clock.Elapsed.TotalSeconds - start);
        if (parts != ChangedPart.None && age < HighlightSeconds)
        {
            var sense = current.Presentation.Latest.Player;
            extra.AddRange(ChangedParts.Outline(parts, sense.Self.Origin, sense.SelfHead, BoxingGame.RingSurfaceHeight, 1f - (age / HighlightSeconds), display.Point));
        }
        return (instances, extra);
    }

    /// <summary>人の背丈の物差し（床から 2.2 m まで 10 cm ごと、50 cm ごとに長い目盛り）。体の横に立てる。</summary>
    private static IEnumerable<DebugLine> Ruler(Loaded current, DisplaySpace display)
    {
        var baseX = current.RulerBase.X + 1.0f;
        var z = current.RulerBase.Z;
        var floor = BoxingGame.RingSurfaceHeight;
        var color = new Vector4(0.8f, 0.9f, 1f, 0.8f);
        yield return new DebugLine(display.Point(new Vector3(baseX, floor, z)), display.Point(new Vector3(baseX, floor + 2.2f, z)), color);
        for (var i = 0; i <= 22; i++)
        {
            var y = floor + (i * 0.1f);
            var len = i % 5 == 0 ? 0.12f : 0.05f;
            yield return new DebugLine(display.Point(new Vector3(baseX, y, z)), display.Point(new Vector3(baseX - len, y, z)), color);
        }
    }

    public IReadOnlyList<VoxelVolumeDraw> BuildVoxelVolumes() => Current?.Presentation.BuildVoxelVolumes() ?? [];

    public IReadOnlyList<ParticleInstance> BuildParticles() => Current?.Presentation.BuildParticles() ?? [];

    public SceneLighting BuildLighting() => Current?.Presentation.BuildLighting() ?? SceneLighting.Default;

    public ShadowMapConfig? BuildShadow() => Current?.Presentation.BuildShadow();

    public PostProcessSettings? BuildPostProcess() => Current?.Presentation.BuildPostProcess();

    public IReadOnlyList<ScreenTextDraw> BuildOverlayText(Matrix4x4 viewProjection, Vector2 screenSizePixels)
    {
        var list = new List<ScreenTextDraw>(_log.Text(screenSizePixels));
        var current = Current;
        if (current is not null)
        {
            list.AddRange(current.Presentation.BuildOverlayText(viewProjection, screenSizePixels));
        }
        string? error;
        double at;
        lock (_gate) { (error, at) = (_error, _errorAt); }
        if (error is not null && _clock.Elapsed.TotalSeconds - at < ErrorSeconds)
        {
            list.Add(new ScreenTextDraw("読み込めません（前の体のまま）: " + error, new Vector2(screenSizePixels.X * 0.5f, 24f), 20f, new Vector4(1f, 0.3f, 0.3f, 1f), TextAnchor.Center));
        }
        return list;
    }

    public IReadOnlyList<UiShapeDraw> BuildOverlayShapes(Matrix4x4 viewProjection, Vector2 screenSizePixels)
        => Current?.Presentation.BuildOverlayShapes(viewProjection, screenSizePixels) ?? [];

    public IReadOnlyList<CameraView>? Views(IGameCamera main, Vector2 size) => null;

    public void Dispose()
    {
        Loaded? old;
        lock (_gate) { (old, _current) = (_current, null); }
        old?.Dispose();
        _idleWorld.Dispose();
    }
}
