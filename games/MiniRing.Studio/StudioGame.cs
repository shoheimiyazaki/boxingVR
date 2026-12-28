using System.Diagnostics;
using System.Numerics;
using System.Text.Json.Nodes;
using MiniRing.FighterKit;
using Aigis.Physics;
using Aigis.Player;
using Aigis.Render;
using Aigis.Render.Voxels;
using MiniRing.Characters;
using MiniRing.Presentation;
using MiniRing.Training;
using MiniRing.Motion;

namespace MiniRing.Studio;

/// <summary>
/// スタジオの窓が描く 1 つの「ゲーム」: 今のファイターを台の上に立たせ、パッケージが変わったら世界を作り直して表示を替える。
/// 切り替えはホストの主スレッド（<see cref="Step"/>）で行う（描画と同じスレッドなので途中の絵が混ざらない）。他のスレッド（見張り・つなぎ）は要求を置くだけ。
/// 変わった部位は <see cref="HighlightSeconds"/> だけ枠で光る（描画だけ）。壊れたファイルは前の体のまま、画面に赤で理由を出す。
/// </summary>
internal sealed partial class StudioGame : IGame<BoxingInput>, IMatchPresentation
{
    public const float HighlightSeconds = 1.5f;
    private const float ErrorSeconds = 12f;

    private sealed record Loaded(FighterCharacter Fighter, BoxingGame Game, SnapshotMatchGame Presentation, StageSource Source, Vector3 RulerBase, bool Trainee, StudioPunchScene? PunchScene, StudioPoseScene? PoseScene = null, IStrikeAttacker? Attacker = null) : IDisposable
    {
        /// <summary>試し切り 1 回（場面 swing で打っている世界）。</summary>
        public SwingTrial? Trial { get; init; }

        public void Dispose() { Presentation.Dispose(); Source.Dispose(); }
    }

    private readonly string _root;
    private readonly ActivityLog _log;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly object _gate = new();
    private string? _requestedId;
    private string _scene;
    private string _moveName = "jab";
    internal Action<string, byte[]>? MoveSaved { get; set; }
    private readonly System.Collections.Concurrent.ConcurrentQueue<(string Handle, float[] To, TaskCompletionSource<string> Completion)> _moveDrags = new();
    private bool _disposed;
    private DummyMode? _dummy;
    private (string Combo, float Seconds, int Seed)? _play;
    private bool _reloadRequested;
    private CheckPlayback? _checkPlayback;
    private int _guardTrial;
    private IReadOnlyList<CheckRow> _checkRows = [];
    private string _checkProgress = "準備中";
    private int _checkGeneration;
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

    public StudioGame(string root, ActivityLog log, string? initialId, string scene = "stand", DummyMode? dummy = null)
    {
        ValidateScene(scene);
        _scene = scene;
        _dummy = dummy ?? (scene == "dummy" ? DummyMode.Still : null);
        _root = root;
        _log = log;
        _requestedId = initialId;
        _reloadRequested = initialId is not null;
        if (scene == "checks") { StartChecks(initialId); }
    }

    public string? FighterId { get { lock (_gate) { return _current?.Fighter.Id ?? _requestedId; } } }
    public string Scene { get { lock (_gate) { return _scene; } } }
    internal BoxingGame? SceneGame => Current?.Game;
    public static void ValidateScene(string scene)
    {
        if (scene is not ("stand" or "bag" or "dummy" or "checks" or "move" or "pose" or "swing")) { throw new ArgumentException("scene は stand / bag / dummy / checks / move / pose / swing です", nameof(scene)); }
    }

    /// <summary>今の体の頭の位置・腰の位置（物理の空間）。まだ無ければ null。</summary>
    public (Vector3 Origin, Vector3 Head)? Pose
    {
        get
        {
            lock (_gate)
            {
                if (_current is null) { return null; }
                var sense = _current.Trainee ? _current.Presentation.Latest.Cpu : _current.Presentation.Latest.Player;
                return (sense.Self.Origin, sense.SelfHead);
            }
        }
    }

    /// <summary>表示するファイターを替える（<paramref name="id"/> が null なら今のまま読み直す）。どのスレッドからでも。</summary>
    public void Request(string? id, string? scene = null, DummyMode? dummy = null, string? move = null)
    {
        if (scene is not null) { ValidateScene(scene); }
        lock (_gate)
        {
            if (id is not null) { _requestedId = id; }
            if (scene is not null) { _scene = scene; }
            if (move is not null) { _moveName = move; }
            if (scene is not null) { _dummy = dummy ?? (scene == "dummy" ? DummyMode.Still : null); _play = null; _checkPlayback = null; }
            _reloadRequested = true;
        }
        if (scene == "checks") { StartChecks(id ?? FighterId); }
    }

    public static DummyMode? ParseDummy(string? value) => value switch
    {
        null => null, "still" => DummyMode.Still, "guard" => DummyMode.Guard, "evade" => DummyMode.Evade,
        _ => throw new ArgumentException("dummy は still / guard / evade です / invalid dummy mode"),
    };

    public void Play(string id, string combo, float seconds, int seed)
    {
        if (!float.IsFinite(seconds) || seconds is < 2 or > 60) { throw new ArgumentException("seconds は 2〜60 です"); }
        _ = MiniRing.Bots.Combo.Named(combo);
        lock (_gate) { _requestedId = id; _scene = "bag"; _dummy = null; _checkPlayback = null; _conditionIndex = 0; _play = (combo, seconds, seed); _reloadRequested = true; }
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
    private int _paused;
    private int _stepBudget;
    private float _speedScale = 1f;

    /// <summary>描画の時間の進め方だけ（物理の入力・式は変えない）: 一時停止・コマ送り・スロー。</summary>
    public const float MinimumSpeed = 1f / 16f;

    internal long AdvancedSteps => Current?.Source.AdvancedSteps ?? 0;

    public bool Paused => Volatile.Read(ref _paused) != 0;

    public float Speed => Volatile.Read(ref _speedScale);

    public void TogglePause() => Interlocked.Exchange(ref _paused, Paused ? 0 : 1);

    /// <summary>止まっているとき、固定ステップ（1/240 s）を <paramref name="steps"/> 回だけ進める。</summary>
    public void StepFrames(int steps)
    {
        if (steps <= 0) { return; }
        Interlocked.Exchange(ref _paused, 1);
        Interlocked.Add(ref _stepBudget, steps);
    }

    public void ChangeSpeed(bool faster)
        => Volatile.Write(ref _speedScale, Math.Clamp(Speed * (faster ? 2f : 0.5f), MinimumSpeed, 1f));

    private bool AdvanceAllowed()
    {
        if (!Paused) { return true; }
        while (true)
        {
            var budget = Volatile.Read(ref _stepBudget);
            if (budget <= 0) { return false; }
            if (Interlocked.CompareExchange(ref _stepBudget, budget - 1, budget) == budget) { return true; }
        }
    }

    public void ToggleForce() => Interlocked.Exchange(ref _forceVisible, Volatile.Read(ref _forceVisible) == 0 ? 1 : 0);

    public bool CtVisible => _ctVisible;
    public void ToggleCt() => _ctVisible = !_ctVisible;
    internal void ShowCt(CtAxis axis, int index) { _ctVisible = true; _ctAxis = axis; _ctIndex = Math.Clamp(index, 0, CtSection.SliceCount - 1); }

    /// <summary>CT の断面を指定して出す・消す（MCP の <c>ct</c>）。<paramref name="index"/> は 0〜<see cref="CtSection.SliceCount"/>-1（null なら今のまま）。</summary>
    public void SetCt(bool visible, CtAxis? axis, int? index)
    {
        _ctVisible = visible;
        if (axis is { } a) { _ctAxis = a; }
        if (index is { } i) { _ctIndex = Math.Clamp(i, 0, CtSection.SliceCount - 1); }
    }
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
    internal StudioPoseScene? PoseSceneNow => Current?.PoseScene;
    /// <summary>直近の出来事（武器が折れた・握りを失った・腕が断たれた・刃どうしが触れた…）の画面の行。台帳の最新の 3 行。</summary>
    private static string EventsText(StrikeMeter meter)
    {
        var lines = meter.RecentEvents(3);
        return lines.Count == 0 ? "出来事: -" : "出来事: " + string.Join("  /  ", lines.Select(l => l.Trim()));
    }

    internal int AttackShots => Current?.Attacker?.Meter.Tally.Shots ?? 0;

    public string StatusLine => Current?.Presentation.StatusLine ?? "Studio";

    public bool IsOver => false;

    public void SubmitPresentation(BoxingInput input) => Step(input, 0f);

    public void Step(BoxingInput input, float dt)
    {
        ApplyPending();
        while (_moveDrags.TryDequeue(out var drag))
        {
            if (drag.Completion.Task.IsCompleted) { continue; }
            try { DragMove(drag.Handle, drag.To); drag.Completion.TrySetResult("ドラッグを完了しました"); }
            catch (Exception e) { drag.Completion.TrySetException(e); }
        }
        if (_checkPlayback?.Type == "drill-guard" && _guardTrial == 0 && Current?.Source.SceneFinished == true)
        {
            lock (_gate) { _guardTrial = 1; _reloadRequested = true; }
            ApplyPending();
        }
        ApplyGhost();
        StepSwing();
        Current?.Presentation.Step(input, dt);
        Ghost?.Presentation.Step(input, dt); // ゴーストは別の世界で同じ入力を受ける（互いに当たらない）
    }

    /// <summary>ゴースト（半透明で重ねる前の版）の不透明度。</summary>
    public const float GhostOpacity = 0.35f;

    private Loaded? _ghost;
    private string? _ghostHash;
    private bool _ghostChanged;

    private Loaded? Ghost { get { lock (_gate) { return _ghost; } } }

    /// <summary>表示中のファイターの前の版（<paramref name="hash"/>、履歴の中身のハッシュ）を、同じ場所に半透明で重ねる。null で消す。どのスレッドからでも。</summary>
    public void SetGhost(string? hash)
    {
        lock (_gate) { (_ghostHash, _ghostChanged) = (hash, true); }
    }

    /// <summary>今のゴーストの版のハッシュ（無ければ null）。</summary>
    public string? GhostHash { get { lock (_gate) { return _ghostHash; } } }

    private void ApplyGhost()
    {
        string? hash;
        lock (_gate)
        {
            if (!_ghostChanged) { return; }
            (hash, _ghostChanged) = (_ghostHash, false);
        }
        var id = FighterId;
        Loaded? next = null;
        if (hash is not null && id is not null)
        {
            var (fighter, error) = FighterLoader.LoadHistory(_root, id, hash);
            if (fighter is null) { ReportError(error ?? "ゴーストを作れません"); lock (_gate) { if (_ghostHash == hash) { _ghostHash = null; } } }
            else
            {
                try { next = Build(fighter, "追加なし", ghost: true); _log.Add($"ゴースト: 前の版 {hash[7..15]}…を半透明で重ねる", _clock.Elapsed.TotalSeconds); }
                catch (Exception e) when (e is ArgumentException or InvalidOperationException or InvalidDataException)
                {
                    ReportError($"{id}: ゴーストの世界を作れません: {e.Message}");
                    lock (_gate) { if (_ghostHash == hash) { _ghostHash = null; } }
                }
            }
        }
        Loaded? old;
        lock (_gate) { (old, _ghost) = (_ghost, next); }
        old?.Dispose();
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
                if (old is not null && old.Fighter.Id != fighter.Id && _ghostHash is not null) { (_ghostHash, _ghostChanged) = (null, true); } // 別のファイターに替わったら、前のファイターのゴーストは消す
            }
            old?.Dispose();
            _log.Add($"表示: {fighter.Name} ({fighter.Id}) 身長比 {fighter.Build.Height:0.###}", _clock.Elapsed.TotalSeconds);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            ReportError($"{id}: 世界を作れません: {e.Message}");
        }
    }

    private Loaded Build(FighterCharacter fighter, string conditionName, bool ghost = false)
    {
        string scene;
        DummyMode? dummyMode;
        (string Combo, float Seconds, int Seed)? play;
        CheckPlayback? checkScene;
        int guardTrial;
        lock (_gate) { (scene, dummyMode, play, checkScene, guardTrial) = (_scene, _dummy, _play, _checkPlayback, _guardTrial); }
        if (scene == "swing" && !ghost) { return BuildSwing(fighter, conditionName); }
        var opponent = checkScene is { Type: "spar", Blue: { } blue }
            ? blue == "dummy" && checkScene.Dummy is not null
                ? CharacterRoster.All.First(c => c.Weapon is null)
                : FighterLoader.Load(_root, blue).Fighter ?? throw new ArgumentException("相手を読み込めません")
            : CharacterRoster.All.First(c => c.Id != fighter.Id);
        var playback = play is { } p ? new StudioBagPlayback(fighter, p.Combo, p.Seconds, p.Seed) : null;
        var punchScene = scene == "move" && !ghost ? new StudioPunchScene(StudioMoveEditor.Load(_root, fighter.Id, _moveName), fighter.Style.Lead) : null;
        if (scene == "pose" && !ghost && _poseFighter != fighter.Id) { _poseFighter = fighter.Id; _lastPose = SwordPose.LoadLast(Path.Combine(_root, $"pose_{fighter.Id}.txt")) ?? PoseGrip.GuardOf(fighter); } // 前に保存した構え、無ければ試合の今の構えから始める
        if (scene == "pose" && !_attackPosesLoaded) { _attackPosesLoaded = true; LoadAttackPoses(); }
        var editAttacker = scene == "pose" && _editAttacker;
        var poseScene = scene == "pose" && !ghost && fighter.Weapon is not null ? new StudioPoseScene(editAttacker ? _attackPoses[_slot] : _lastPose, editAttacker, _attackWeapon, editAttacker ? null : PoseGrip.Of(fighter)) { StandDistance = _standDistance } : null;
        var defender = editAttacker ? new StudioPoseScene(_lastPose, grip: PoseGrip.Of(fighter)) : null; // 打ち手の姿勢を作る間、受け手は決めた構えで止まる
        // 打ち込み: 構えを取る側（Player）の頭へ、打ち手（Cpu。決まった経路で頭の上から振り下ろす）が打つ。B で 1 回、V で連続。
        var attacker = poseScene is not null && !editAttacker && _opponentCalled ? NewAttacker() : null;
        var alone = poseScene is not null && !editAttacker && attacker is null; // 構えを作る間は、相手は呼ばれるまで場の端で素手で立つ
        var corners = CharacterBout.For(fighter, opponent, 1, referee: false) with
        {
            Ring = scene switch { "bag" => BagSession.Ring, "dummy" => RingLayout.DrillBoxing, _ => alone ? AloneStage : RingLayout.BalanceStage },
            Training = scene == "bag" ? TrainingScene.HeavyBag : null,
        };
        if (dummyMode is { } dummy) { corners = corners with { Cpu = _ => new DummyControl(dummy), CpuWeapon = null, Player = _ => new StandGuard(), RedBotStyle = null, UseWeaponBots = false, Referee = true }; }
        if (punchScene is not null) { corners = corners with { Cpu = _ => new StandGuard(), CpuWeapon = null, Player = _ => punchScene, RedBotStyle = null, UseWeaponBots = false, Referee = true }; }
        if (poseScene is not null && editAttacker) { corners = corners with { Cpu = _ => poseScene, CpuWeapon = _attackWeapon, CpuTwoHanded = Bots.FormSwordsman.Spacing(_attackWeapon) != 0f, CpuWear = Weapons.HandWear.Glove, Player = _ => defender!, RedBotStyle = null, UseWeaponBots = false, Referee = true }; }
        else if (alone) { corners = corners with { Cpu = _ => new StandGuard(), CpuWeapon = null, Player = _ => poseScene!, RedBotStyle = null, UseWeaponBots = false, Referee = true }; }
        else if (poseScene is not null) { corners = corners with { Cpu = _ => attacker!, CpuWeapon = _attackWeapon, CpuTwoHanded = Bots.FormSwordsman.Spacing(_attackWeapon) != 0f, CpuWear = Weapons.HandWear.Glove, Player = _ => poseScene, RedBotStyle = null, UseWeaponBots = false, Referee = true }; }
        if (checkScene is { Type: "spar" } check) { corners = CharacterBout.For(fighter, opponent, check.Seed); }
        if (checkScene?.Dummy is { } sparDummy) { corners = corners with { Cpu = _ => new DummyControl(sparDummy), CpuWeapon = null, CpuControlStyle = null }; }
        var game = checkScene?.Type switch
        {
            "drill-attack" => new AttackLab(1, checkScene.Seconds, checkScene.Seed, _ => { }, fighter: fighter).CreateScene("1", .08f, 1.05f, checkScene.Seed),
            "drill-guard" => GuardTrial.CreateScene(GuardTrial.KatanaAttack("kesa", guardTrial == 0 ? BodyPartKind.Head : BodyPartKind.Chest, new AimTuning(Lead: .4f, MaxShift: 1.4f, ForwardGain: .5f)), fighter, FighterTuning.Default with { WristServoHz = SwordStance.Tuning.WristServoHz }, checkScene.Seed).Game,
            _ => playback?.Game ?? new BoxingGame(tuning: scene == "pose" ? PoseTuning : null, seed: checkScene?.Seed ?? 1, corners: corners),
        };
        var trainee = playback is not null || checkScene?.Type is "drill-attack" or "drill-guard";
        try
        {
            var subject = trainee ? game.Cpu : game.Player;
            var ct = CtSection.Capture(subject);
            var source = new StageSource(game, conditionName, () => Volatile.Read(ref _massPanel) == 2, () => Volatile.Read(ref _massPage), fighter.Name, FighterCategories.Of(fighter), () => Volatile.Read(ref _massPanel) != 0, ct, () => (_ctVisible, _ctAxis, _ctIndex), () => Volatile.Read(ref _forceVisible) != 0, ghost ? GhostOpacity : null, dummyMode is not null || punchScene is not null || poseScene is not null, playback, checkScene?.Seconds, trainee, checkScene?.Type == "spar" ? 1f / 60f : 1f / 240f, AdvanceAllowed);
            var presentation = new SnapshotMatchGame(game, source, () => Volatile.Read(ref _speedScale));
            poseScene?.Bind(game);
            if (scene == "pose") { source.LightScale = PoseLightScale; }
            defender?.Bind(game);
            if (poseScene is not null && editAttacker) { source.AfterStep = _ => poseScene.Observe(); }
            if (attacker is not null)
            {
                attacker.Bind(game, game.Cpu, game.Player);
                source.AfterStep = _ => attacker.Observe();
            }

            return new Loaded(fighter, game, presentation, source, subject.PelvisPosition, trainee, punchScene, poseScene, attacker);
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
        _ = Ghost?.Presentation.BuildRenderables(); // ゴーストの最新のフレームを 1 枚に固定する（体のボクセルはそのフレームから取る）
        var extra = new List<DebugLine>(lines);
        var display = current.Game.Display;
        extra.AddRange(Ruler(current, display));
        if (Scene == "move" && current.PunchScene is { } punch) { extra.AddRange(punch.Lines(current.Game.Player)); }
        if (Scene == "pose" && current.PoseScene is not null) { extra.AddRange(current.PoseScene!.Lines(current.Game)); }
        if (Scene == "swing") { extra.AddRange(SwingLines(current)); }
        ChangedPart parts;
        double start;
        lock (_gate) { (parts, start) = (_highlight, _highlightStart); }
        var age = (float)(_clock.Elapsed.TotalSeconds - start);
        if (parts != ChangedPart.None && age < HighlightSeconds)
        {
            var sense = current.Trainee ? current.Presentation.Latest.Cpu : current.Presentation.Latest.Player;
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

    public IReadOnlyList<VoxelVolumeDraw> BuildVoxelVolumes()
    {
        var main = Current?.Presentation.BuildVoxelVolumes() ?? [];
        // ゴーストの世界は体の層だけを半透明で返す（StageSource の ghostOpacity）。部屋・床・相手は本物の世界が描く
        return Ghost is { } ghost ? [.. main, .. ghost.Presentation.BuildVoxelVolumes()] : main;
    }

    public IReadOnlyList<ParticleInstance> BuildParticles() => Current?.Presentation.BuildParticles() ?? [];

    public SceneLighting BuildLighting() => Current?.Presentation.BuildLighting() ?? SceneLighting.Default;

    public ShadowMapConfig? BuildShadow() => Current?.Presentation.BuildShadow();

    public PostProcessSettings? BuildPostProcess() => Current?.Presentation.BuildPostProcess();

    public IReadOnlyList<ScreenTextDraw> BuildOverlayText(Matrix4x4 viewProjection, Vector2 screenSizePixels)
    {
        var list = new List<ScreenTextDraw>(_log.Text(screenSizePixels));
        if (Volatile.Read(ref _dialog) is { IsAnswered: false } dialog) { list.AddRange(dialog.Build(screenSizePixels, _mouse).Texts); }
        if (Scene == "checks") { list.AddRange(CheckTexts(screenSizePixels)); }
        if (Scene == "move" && Current?.PunchScene is { } punch)
        {
            list.Add(new ScreenTextDraw($"{_moveName}  右ドラッグ: ハンドル  L {punch.Preview.Punch!.Lateral:0.00}  Low {punch.Preview.Punch.Low:0.00}  奥 {punch.Preview.Punch.Overshoot:0.00}", new Vector2(20, screenSizePixels.Y - 32), 16, new Vector4(1, .8f, .3f, 1)));
            list.Add(new ScreenTextDraw($"時間 {punch.Preview.Punch.Duration:0.00} 秒", new Vector2(235, screenSizePixels.Y - 72), 16, new Vector4(1, .8f, .3f, 1)));
            if (_moveMeasure.Length > 0) { list.Add(new ScreenTextDraw(_moveMeasure, new Vector2(20, screenSizePixels.Y - 52), 16, new Vector4(.6f, 1, .6f, 1))); }
            if (punch.Clamped) { list.Add(new ScreenTextDraw("範囲の端に収めています", new Vector2(400, screenSizePixels.Y - 72), 16, new Vector4(1, .5f, .3f, 1))); }
        }
        var poseFrom = list.Count;
        if (Scene == "pose")
        {
            var text = Current?.PoseScene is { } pose
                ? (pose.Active == StudioPoseScene.Mode.None
                    ? $"構え {pose.Current}（x,y,z,方位角,仰角,回り）  {(pose.Selected ? $"選択中（{(pose.Selection == StudioPoseScene.Target.Left ? "左手" : "右手")}）: G 手の目標を移動・R 刀の向きを回す" : "橙の十字 = 右手・水色の十字 = 左手 をクリックで選択")}  実際の回り {(pose.ActualRoll(Current!.Game) is { } r ? r.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : "-")}"
                    : $"{(pose.Active == StudioPoseScene.Mode.Grab ? "移動" : "回転")} {pose.AxisName}  X/Y/Z: 軸（体）  左クリック/Enter: 決定  右クリック/Esc: 取消    {pose.Current}")
                : "この体は武器を持っていません（pose は武器のファイターで使います）";
            list.Add(new ScreenTextDraw(text, new Vector2(20, screenSizePixels.Y - 32), 16, new Vector4(1, .8f, .3f, 1)));
            if (_editAttacker && Current?.PoseScene is { } edit)
            {
                var m = edit.Meter;
                var f1 = (float v) => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
                var last = m.Last switch
                {
                    StrikeOutcome.HeadHit => $"頭に当たった（{m.LastHeadSpeed.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} m/s）",
                    StrikeOutcome.BodyHit => $"頭以外に当たった（{m.LastBodyPart}）",
                    StrikeOutcome.Blocked => "刀で受けた",
                    StrikeOutcome.Miss => "外れ",
                    _ => "-",
                };
                var slots = string.Join("  ", SlotNames.Select((n, i) => $"{(i == _slot ? "▶" : " ")}{"QWE"[i]} {n}"));
                list.Add(new ScreenTextDraw(EventsText(m), new Vector2(20, screenSizePixels.Y - 80), 16, new Vector4(1, .85f, .5f, 1)));
                list.Add(new ScreenTextDraw($"打ち手の姿勢を編集中（{_attackWeapon}）  A: 受け手に戻す  {slots}  B: 再生{(edit.Playing ? "中" : "")}  [ ]: 切りつけ {f1(_strikeSeconds)} s  ←→: 間合い {f1(_standDistance)} m  直近 刃先の最大 {m.LastPeakTip.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} m/s → {last}",
                    new Vector2(20, screenSizePixels.Y - 56), 16, new Vector4(1, .55f, .45f, 1)));
            }
            else if (Current is { Attacker: null })
            {
                list.Add(new ScreenTextDraw("O: 相手を呼ぶ / どかす（B で打たせるときも呼ぶ）", new Vector2(20, screenSizePixels.Y - 56), 16, new Vector4(.7f, .8f, .9f, 1)));
            }
            else if (Current?.Attacker is { } a)
            {
                var (shots, heads, blocks, misses, bodies) = a.Meter.Tally;
                var last = a.Meter.Last switch
                {
                    StrikeOutcome.HeadHit => $"頭に当たった（{a.Meter.LastHeadSpeed.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} m/s）",
                    StrikeOutcome.BodyHit => $"頭以外に当たった（{a.Meter.LastBodyPart}）",
                    StrikeOutcome.Blocked => "刀で受けた",
                    StrikeOutcome.Miss => "外れ",
                    _ => "-",
                };
                var f = (float v) => v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
                list.Add(new ScreenTextDraw(EventsText(a.Meter), new Vector2(20, screenSizePixels.Y - 80), 16, new Vector4(1, .85f, .5f, 1)));
                list.Add(new ScreenTextDraw($"打ち込み {_attackWeapon}  B: 打つ  Backspace: リセット  V: 連続 {(_attackAuto ? "入" : "切")}{(a.SupportsStandoff ? $"  {(a is PoseStrikeControl ? $"  [ ]: 切りつけ {_strikeSeconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)} s" : $"  [ ]: 目標 {f(_attackSpeed)} m/s")}  ←→: 間合い {f(_attackStandoff * 100f)} cm" : $"  型 {(a as FormAttacker)?.Form}（技の間合いで止まる）")}  直近 刃先の最大 {f(a.Meter.LastPeakTip)} m/s → {last}   合計 {shots} 回: 頭 {heads} / 頭以外 {bodies} / 受け {blocks} / 外れ {misses}",
                    new Vector2(20, screenSizePixels.Y - 56), 16, new Vector4(1, .55f, .45f, 1)));
            }
        }
        if (Scene == "pose") { LayoutBottomText(list, poseFrom, screenSizePixels); }
        if (Scene == "swing") { list.AddRange(SwingOverlay(screenSizePixels).Texts); }
        if (Paused || Speed < 1f)
        {
            list.Add(new ScreenTextDraw((Paused ? "停止中（. で 1 ステップ・, で 8 ステップ・Space で再開）" : "") + (Speed < 1f ? $"  速さ 1/{(int)MathF.Round(1f / Speed)}（↑↓）" : ""), new Vector2(20, screenSizePixels.Y - 100), 16, new Vector4(.6f, .9f, 1f, 1)));
        }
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
    {
        _lastViewProjection = viewProjection;
        var shapes = new List<UiShapeDraw>(Current?.Presentation.BuildOverlayShapes(viewProjection, screenSizePixels) ?? []);
        if (Scene == "checks") { shapes.AddRange(CheckShapes(screenSizePixels)); }
        if (Scene == "swing") { shapes.AddRange(SwingOverlay(screenSizePixels).Shapes); }
        if (Scene == "move" && Current?.PunchScene is { } punch)
        {
            var range = MiniRing.Bots.PunchRanges.Duration;
            var fraction = (punch.Preview.Punch!.Duration - range.Min) / (range.Max - range.Min);
            shapes.Add(new UiShapeDraw(new Vector2(120, screenSizePixels.Y - 60), new Vector2(200, 4), new Vector4(.3f, .6f, .8f, 1)));
            shapes.Add(new UiShapeDraw(new Vector2(20 + (200 * fraction), screenSizePixels.Y - 60), new Vector2(12, 20), new Vector4(1, .7f, .2f, 1)));
        }
        if (Volatile.Read(ref _dialog) is { IsAnswered: false } dialog) { shapes.AddRange(dialog.Build(screenSizePixels, _mouse).Shapes); }
        return shapes;
    }

    private Matrix4x4 _lastViewProjection = Matrix4x4.Identity;

    private SwordPose _lastPose = SwordPose.Default;
    private Weapons.WeaponKind _attackWeapon = Weapons.WeaponKind.Longsword;
    private float _attackSpeed = 12f; // 打ち込みの刃先の速さの目標 [m/s]
    private bool _attackAuto;
    private float _attackStandoff; // 打ち手の間合いの取り方 [m]（正で遠く）

    /// <summary>打ち込みの武器（次に読み込むときから。既定はロングソード）。</summary>
    public void SetAttackWeapon(Weapons.WeaponKind weapon) => _attackWeapon = weapon;

    /// <summary>打ち手を作る: 型で振る武器（刀・ロングソードなど）は型の経路の <see cref="FormAttacker"/>（技の間合いで止まって合図で打つ）、それ以外（バット・棒）は決まった経路の <see cref="ChopAttacker"/>。</summary>
    private IStrikeAttacker NewAttacker()
    {
        if (Bots.FormSwordsman.HasForms(_attackWeapon))
        {
            // 取り込んだ 3 つの姿勢（既定はユーザーが作った値。Studio で作り直した値があればそれ）で切りつける。
            return new PoseStrikeControl(_attackWeapon, new StrikePoseSet(_attackPoses[0].ToStrike(), _attackPoses[1].ToStrike(), _attackPoses[2].ToStrike())) { StrikeSeconds = _strikeSeconds, Standoff = _attackStandoff };
        }

        return new ChopAttacker(_attackWeapon, 0.15f) { TargetTipSpeed = _attackSpeed, Standoff = _attackStandoff };
    }

    /// <summary>
    /// 構えを作る場面（pose）の体の調整: 足を踏み直す閾値を上げて、手や刀の目標を動かして重心がずれても足踏みしない（構えを見やすくする）。
    /// 歩く・退くなど意図した移動の足運びは変えない（閾値は、置き場所から外れた足の踏み直しだけに効く）。
    /// </summary>
    internal static readonly FighterTuning PoseTuning = FighterTuning.Default with { Footwork = new FootworkTuning { StepThreshold = 0.6f, YawThresholdDegrees = 120f } };

    /// <summary>pose 場面の照明の倍率（白い床の白飛びを抑える）。</summary>
    private const float PoseLightScale = 0.4f;

    /// <summary>
    /// 画面下の説明の文字（<paramref name="list"/> の <paramref name="from"/> 以降）を、背景に溶けないよう黒の縁を付け、長い行は窓の幅で折り返して下から積み直す
    /// （半角 = 1・全角 = 2 の幅で数える）。
    /// </summary>
    private static void LayoutBottomText(List<ScreenTextDraw> list, int from, Vector2 screen)
    {
        const float lineHeight = 22f;
        var texts = list.Skip(from).Reverse().ToList(); // 下の行から
        list.RemoveRange(from, list.Count - from);
        var budget = Math.Max(20, (int)((screen.X - 40f) / 8.5f));
        var y = screen.Y - 32f;
        foreach (var t in texts)
        {
            var rows = new List<string>();
            var row = new System.Text.StringBuilder();
            var width = 0;
            foreach (var ch in t.Text)
            {
                var w = ch > 0xFF ? 2 : 1;
                if (width + w > budget) { rows.Add(row.ToString()); row.Clear(); width = 0; }
                row.Append(ch);
                width += w;
            }

            rows.Add(row.ToString());
            for (var i = rows.Count - 1; i >= 0; i--)
            {
                var at = new Vector2(20f, y);
                foreach (var (dx, dy) in new[] { (-1f, 0f), (1f, 0f), (0f, -1f), (0f, 1f), (-1f, -1f), (1f, 1f) })
                {
                    list.Add(t with { Text = rows[i], ScreenPosPixels = at + new Vector2(dx, dy), Color = new Vector4(0f, 0f, 0f, .95f) });
                }

                list.Add(t with { Text = rows[i], ScreenPosPixels = at });
                y -= lineHeight;
            }
        }
    }

    /// <summary>構えを作る間、相手が離れて立つ場（面は <see cref="RingLayout.BalanceStage"/> と同じ、始めの間が 7 m）。</summary>
    internal static readonly RingLayout AloneStage = new(8f, 7f, ArenaShape.OpenFloor);

    private bool _opponentCalled; // 打ち込みの相手を呼んだか（既定は呼ばない: 構えの編集の邪魔になる）

    /// <summary>打ち込みの相手を呼ぶ / どかす。世界を作り直し、構えは今のまま引き継ぐ。</summary>
    public void ToggleOpponent()
    {
        if (Scene != "pose" || _editAttacker) { return; }
        _opponentCalled = !_opponentCalled;
        ResetAttack();
    }

    private bool _editAttacker;
    private int _slot;
    private bool _attackPosesLoaded;
    private float _standDistance = 1.2f;
    private float _strikeSeconds = 0.15f;
    private static readonly string[] SlotNames = ["構え", "振りかぶり", "切りつけ"];

    /// <summary>打ち手の 3 つの姿勢（構え・振りかぶり・切りつけ。体フレーム、腕の長さ = 1）。既定は前の打ち手の経路の値。</summary>
    private readonly SwordPose[] _attackPoses =
    [
        SwordPose.From(StrikePoseSet.Default.Guard),
        SwordPose.From(StrikePoseSet.Default.Windup),
        SwordPose.From(StrikePoseSet.Default.Strike),
    ];

    private string AttackPosePath => Path.Combine(_root, "attack_poses.txt");

    private void LoadAttackPoses()
    {
        try
        {
            if (!File.Exists(AttackPosePath)) { return; }
            var lines = File.ReadAllLines(AttackPosePath).Where(l => l.Trim().Length > 0).ToArray();
            for (var i = 0; i < Math.Min(3, lines.Length); i++) { _attackPoses[i] = SwordPose.Parse(lines[i]) ?? _attackPoses[i]; }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ReportError("打ち手の姿勢を読めません: " + e.Message); }
    }

    private void SaveAttackPoses()
    {
        try
        {
            Directory.CreateDirectory(_root);
            File.WriteAllLines(AttackPosePath, _attackPoses.Select(p => p.ToString()));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ReportError("打ち手の姿勢を保存できません: " + e.Message); }
    }

    /// <summary>編集する体を替える: 受け手の構え ↔ 打ち手の姿勢（構え・振りかぶり・切りつけ）。世界を作り直す。</summary>
    public void ToggleEditTarget()
    {
        if (Scene != "pose") { return; }
        if (Current?.PoseScene is { } pose)
        {
            if (_editAttacker) { _attackPoses[_slot] = pose.Current; SaveAttackPoses(); }
            else { _lastPose = pose.Current; }
        }

        _editAttacker = !_editAttacker;
        Request(null);
    }

    /// <summary>打ち手の姿勢を編集する間、編集する姿勢（0 構え・1 振りかぶり・2 切りつけ）を替える。いまの姿勢は保存して替える。</summary>
    public void SelectSlot(int slot)
    {
        if (Scene != "pose" || !_editAttacker || Current?.PoseScene is not { } pose || slot == _slot) { return; }
        _attackPoses[_slot] = pose.Current;
        _slot = slot;
        SaveAttackPoses();
        pose.SetPose(_attackPoses[_slot]);
    }

    /// <summary>打ち手の姿勢を編集する間の操作: B = 3 つの姿勢を順に再生して切りつける、[ ] = 切りつけの時間、← → = 立つ間合い。</summary>
    private void EditAttackInput(StudioPoseScene pose, bool fire, int timeStep, int standoffStep)
    {
        if (timeStep != 0) { _strikeSeconds = Math.Clamp(_strikeSeconds - (0.01f * timeStep), 0.03f, 0.8f); }
        if (standoffStep != 0) { _standDistance = Math.Clamp(_standDistance + (0.05f * standoffStep), 0.6f, 2.5f); pose.StandDistance = _standDistance; }
        if (!fire) { return; }
        var poses = (SwordPose[])_attackPoses.Clone();
        poses[_slot] = pose.Current; // 編集中の姿勢も今のものを使う
        pose.Play(poses[0], poses[1], poses[2], _strikeSeconds);
    }

    /// <summary>打ち込みを最初からやり直す: 世界を作り直し（打ち手は間合いを取り直して止まる・回数は 0）、構えは今の（決定前の）まま引き継ぐ。</summary>
    public void ResetAttack()
    {
        if (Scene != "pose") { return; }
        if (Current?.PoseScene is { } pose) { if (_editAttacker) { _attackPoses[_slot] = pose.Current; SaveAttackPoses(); } else { _lastPose = pose.Current; } }
        Request(null);
    }

    /// <summary>打ち込みの操作（pose 場面）。毎フレーム呼ぶ。fire = 1 回打つ、toggleAuto = 連続の切り替え、speedStep = 目標の速さを 1 m/s ずつ上げ下げ。</summary>
    public void AttackInput(bool fire, bool toggleAuto, int speedStep, bool reset = false, int standoffStep = 0)
    {
        if (reset) { ResetAttack(); return; }
        if (Scene == "pose" && _editAttacker && Current?.PoseScene is { } editing) { EditAttackInput(editing, fire, speedStep, standoffStep); return; }
        if (Scene == "pose" && Current is { PoseScene: not null, Attacker: null } && !_opponentCalled && (fire || toggleAuto)) { ToggleOpponent(); return; } // 相手がいなければ、まず呼ぶ
        if (Scene != "pose" || Current is not { Attacker: { } attacker }) { return; }
        if (toggleAuto) { _attackAuto = !_attackAuto; }
        if (speedStep != 0 && attacker is PoseStrikeControl pose)
        {
            _strikeSeconds = Math.Clamp(_strikeSeconds - (0.01f * speedStep), 0.03f, 0.8f);
            pose.StrikeSeconds = _strikeSeconds;
        }
        else if (speedStep != 0)
        {
            _attackSpeed = Math.Clamp(_attackSpeed + speedStep, 4f, 30f);
            attacker.TargetTipSpeed = _attackSpeed;
        }

        if (standoffStep != 0 && attacker.SupportsStandoff)
        {
            _attackStandoff = Math.Clamp(_attackStandoff + (0.05f * standoffStep), -0.6f, 0.6f);
            attacker.Standoff = _attackStandoff;
        }

        if (fire || (_attackAuto && attacker.Idle)) { attacker.Fire(); }
    }

    private string? _poseFighter; // _lastPose を読み込んだファイター

    /// <summary>pose 場面の操作（Blender と同じ）。毎フレーム呼ぶ。左クリックは選択か決定、G / R で動かし始め、X / Y / Z で軸、右クリック・Esc で取消。</summary>
    public void PoseInput(Vector2 pixel, Vector2 screen, bool leftPressed, bool rightPressed, PoseKeys keys)
    {
        if (Scene != "pose" || Current is not { PoseScene: { } pose } now) { return; }
        var (o, d) = Camera.ScreenPointToRay(_lastViewProjection, pixel, screen);
        o = DisplaySpace.Standard.ToPhysics(o);
        if (pose.Active == StudioPoseScene.Mode.None)
        {
            if (keys.Grab) { pose.Begin(StudioPoseScene.Mode.Grab, now.Game, pixel, d); }
            else if (keys.Rotate) { pose.Begin(StudioPoseScene.Mode.Rotate, now.Game, pixel, d); }
            else if (leftPressed) { pose.Click(now.Game, o, d); }
            return;
        }
        if (keys.X) { pose.SetAxis(0); }
        if (keys.Y) { pose.SetAxis(1); }
        if (keys.Z) { pose.SetAxis(2); }
        if (rightPressed || keys.Cancel) { pose.Cancel(); return; }
        var grip = pose.PivotWorld(now.Game);
        var gripPixel = Camera.TryWorldToScreen(_lastViewProjection, DisplaySpace.Standard.Point(grip), screen, out var p) ? p : screen / 2f;
        pose.Update(now.Game, o, d, pixel, gripPixel);
        if (leftPressed || keys.Confirm)
        {
            pose.Click(now.Game, o, d); // 決定
            if (_editAttacker) { _attackPoses[_slot] = pose.Current; SaveAttackPoses(); return; }
            _lastPose = pose.Current;
            try
            {
                Directory.CreateDirectory(_root);
                File.AppendAllText(Path.Combine(_root, $"pose_{FighterId}.txt"), pose.Current + Environment.NewLine);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ReportError("構えを保存できません: " + e.Message); }
        }
    }

    public void MoveHandle(Vector2 pixel, Vector2 screen, bool pressed, bool down)
    {
        if (Scene != "move" || Current is not { } current || current.PunchScene is not { } punch) { return; }
        var (origin, direction) = Camera.ScreenPointToRay(_lastViewProjection, pixel, screen);
        origin = DisplaySpace.Standard.ToPhysics(origin);
        if (pressed && pixel.X is >= 20 and <= 220 && MathF.Abs(pixel.Y - (screen.Y - 60)) <= 16) { punch.BeginDuration(); }
        else if (pressed) { punch.Begin(current.Game.Player, origin, direction); }
        if (down && punch.DurationDragging) { punch.DragDuration((pixel.X - 20) / 200); }
        else if (down) { punch.Drag(current.Game.Player, origin, direction); }
        else
        {
            try { SaveMove(current, punch); }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException) { ReportError("技を保存できません: " + e.Message); }
        }
    }

    private string _moveMeasure = "";
    private int _measureGeneration;

    /// <summary>直近の保存の前後の袋の測定を裏で出す（play と同じ BagSession、種 1・8 秒）。結果は HUD の 1 行。</summary>
    private void MeasureMove(string id, string name, MoveFile? before)
    {
        if (!StudioMoveEditor.CanMeasure(name)) { return; }
        var generation = Interlocked.Increment(ref _measureGeneration);
        _moveMeasure = "J を測定中…";
        _ = Task.Run(() =>
        {
            try
            {
                var after = StudioMoveEditor.MeanImpulse(_root, id, name);
                var text = after is not { } v ? "" : double.IsNaN(_moveBaseline) ? $"J {v:0.0}" : $"J {_moveBaseline:0.0} → {v:0.0} ({v - _moveBaseline:+0.0;-0.0;0.0})";
                if (generation == Volatile.Read(ref _measureGeneration)) { _moveMeasure = text; }
                if (after is { } kept) { _moveBaseline = kept; }
            }
            catch (Exception e) when (e is IOException or InvalidDataException or InvalidOperationException or ArgumentException)
            {
                if (generation == Volatile.Read(ref _measureGeneration)) { _moveMeasure = ""; }
            }
        });
    }

    private double _moveBaseline = double.NaN;

    /// <summary>Ctrl+Z: 直前の経路の保存を取り消す（履歴は MCP と共有）。ファイルの見張りが体を読み直す。</summary>
    public void UndoMove()
    {
        if (Scene != "move" || Current is not { } current) { return; }
        try
        {
            if (!StudioMoveEditor.Undo(_root, current.Fighter.Id, _moveName)) { _log.Add("元に戻す履歴がありません", _clock.Elapsed.TotalSeconds); return; }
            _log.Add($"{_moveName} の経路を元に戻しました", _clock.Elapsed.TotalSeconds);
            Request(null);
            MeasureMove(current.Fighter.Id, _moveName, null);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException) { ReportError("元に戻せません: " + e.Message); }
    }

    private void SaveMove(Loaded current, StudioPunchScene punch)
    {
        if (punch.End() is { } edited)
        {
            try { punch.MarkSaved(StudioMoveEditor.Save(_root, current.Fighter.Id, edited, MoveSaved)); _log.Add($"{_moveName} の経路を保存しました", _clock.Elapsed.TotalSeconds); MeasureMove(current.Fighter.Id, _moveName, null); }
            catch { punch.MarkSaved(punch.Saved); throw; }
        }
    }

    internal void DragMove(string handle, float[] to)
    {
        if (Scene != "move" || Current is not { } current || current.PunchScene is not { } punch) { throw new InvalidOperationException("move 場面が必要です"); }
        if (handle is not ("windup" or "through" or "duration") || to is null || to.Length != (handle == "duration" ? 1 : 3) || to.Any(v => !float.IsFinite(v) || MathF.Abs(v) > 100f))
            { throw new ArgumentException("handle と to が不正です"); }
        if (handle == "duration")
        {
            var range = MiniRing.Bots.PunchRanges.Duration;
            var start = (punch.Preview.Punch!.Duration - range.Min) / (range.Max - range.Min);
            punch.BeginDuration();
            for (var i = 1; i <= 10; i++) { punch.DragDuration(start + ((to[0] - start) * i / 10f)); }
        }
        else
        {
            var target = new Vector3(to[0], to[1], to[2]);
            var index = handle == "windup" ? 0 : 1;
            var start = punch.HandleLocal(current.Game.Player, index);
            punch.BeginAt(current.Game.Player, index, target);
            for (var i = 1; i <= 10; i++) { punch.DragTo(current.Game.Player, Vector3.Lerp(start, target, i / 10f)); }
        }
        SaveMove(current, punch);
    }

    public string RequestMoveDrag(string handle, float[] to)
    {
        var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            if (_disposed) { throw new InvalidOperationException("スタジオは終了しました"); }
            _moveDrags.Enqueue((handle, (float[])to.Clone(), completion));
        }
        try { return completion.Task.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult(); }
        catch (TimeoutException) { completion.TrySetException(new TimeoutException("????????")); throw new TimeoutException("????????"); }
    }

    /// <summary>ユーザーが指した点のピン（言葉はチャットで受ける）。</summary>
    public FeedbackPins Pins { get; } = new();

    /// <summary>画面の点で体の部位を指してピンを打つ。部位に当たらなければ null。主スレッドから呼ぶ。</summary>
    public FeedbackPin? PinAt(Vector2 pixel, Vector2 screen)
    {
        var current = Current;
        if (current is null) { return null; }
        var display = current.Game.Display;
        var (origin, direction) = Camera.ScreenPointToRay(_lastViewProjection, pixel, screen);
        var fighter = current.Trainee ? current.Game.Cpu : current.Game.Player;
        var world = current.Game.World;
        var parts = fighter.PartLabels().Select(kv =>
        {
            var state = world.GetState(kv.Key);
            return (kv.Value, state.Position, state.LinearVelocity.Length());
        });
        // 光線は表示の座標（人形の大きさ）、部位は物理の座標なので、光線を物理の座標へ戻して比べる
        var picked = FeedbackPins.Pick(display.ToPhysics(origin), direction, parts);
        if (picked is not { } hit) { return null; }
        var pin = Pins.Add(_clock.Elapsed.TotalSeconds, current.Fighter.Id, Scene, hit.Part, hit.Center, hit.Speed, hit.Distance);
        _log.Add($"指摘のピン {pin.Number}: {pin.Part}", _clock.Elapsed.TotalSeconds);
        return pin;
    }

    private AskDialog? _dialog;
    private Vector2 _mouse;

    /// <summary>今出している質問（無ければ null）。</summary>
    public AskDialog? Dialog => Volatile.Read(ref _dialog);

    /// <summary>質問を窓に出す。別の質問が出ている間は false。答えが出るか時間切れまで、呼んだ側が <see cref="AskDialog.Wait"/> で待ち、後で <see cref="CloseDialog"/> を呼ぶ。</summary>
    public bool TryOpenDialog(AskDialog dialog) => Interlocked.CompareExchange(ref _dialog, dialog, null) is null;

    public void CloseDialog(AskDialog dialog) => Interlocked.CompareExchange(ref _dialog, null, dialog);

    /// <summary>主スレッドの入力: マウスの位置を覚える（ボタンの強調）。</summary>
    public void SetMouse(Vector2 position) => _mouse = position;

    private void StartChecks(string? id)
    {
        if (id is null) { return; }
        int generation;
        lock (_gate) { generation = ++_checkGeneration; _checkRows = []; _checkProgress = "check を実行中…"; }
        _ = Task.Run(() =>
        {
            try
            {
                var result = StudioCheckRunner.Run(_root, id, message => { lock (_gate) { if (generation == _checkGeneration) { _checkProgress = message; } } });
                var steps = result["result"]?["steps"] as JsonArray ?? throw new InvalidOperationException("check の結果がありません: " + result.ToJsonString());
                lock (_gate) { if (generation == _checkGeneration) { _checkRows = CheckList.Rows(steps); _checkProgress = "完了 — 項目をクリックして再生"; } }
            }
            catch (Exception e)
            {
                lock (_gate) { if (generation == _checkGeneration) { _checkProgress = "check に失敗: " + e.Message; } }
            }
        });
    }

    public void PlayCheckScene(JsonObject scene)
    {
        var playback = CheckPlayback.Parse(scene);
        var id = playback.Red;
        if (!FighterPackage.IsValidId(id))
        {
            var path = Path.GetFullPath(id).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            id = Path.GetFileName(path);
            var expected = Path.GetFullPath(FighterPackage.DirectoryOf(_root, id)).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!string.Equals(path, expected, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) { throw new ArgumentException("場面のファイターフォルダが窓と違います"); }
        }
        var (red, redError) = FighterLoader.Load(_root, id);
        if (red is null) { throw new ArgumentException(redError ?? "ファイターを読み込めません"); }
        if (playback.Blue is { } blue && !(blue == "dummy" && playback.Dummy is not null) && FighterLoader.Load(_root, blue).Fighter is null) { throw new ArgumentException("相手を読み込めません"); }
        lock (_gate) { _guardTrial = 0; _checkPlayback = playback with { Red = id }; _requestedId = id; _scene = playback.Type; _dummy = null; _play = null; _conditionIndex = 0; _reloadRequested = true; }
    }

    public void ClickCheck(Vector2 point, Vector2 screen)
    {
        if (Scene != "checks") { return; }
        var index = CheckList.HitTest(point, screen);
        JsonObject? scene;
        lock (_gate) { scene = index >= 0 && index < _checkRows.Count ? _checkRows[index].Scene : null; }
        if (scene is not null) { try { PlayCheckScene(scene); } catch (ArgumentException e) { ReportError(e.Message); } }
    }

    private List<ScreenTextDraw> CheckTexts(Vector2 screen)
    {
        IReadOnlyList<CheckRow> rows; string progress;
        lock (_gate) { rows = _checkRows; progress = _checkProgress; }
        var text = new List<ScreenTextDraw> { new("CHECKS  " + progress, new Vector2(300, screen.Y / 2 - 75), 18, new Vector4(1, .8f, .3f, 1), TextAnchor.Center) };
        for (var i = 0; i < rows.Count; i++)
        {
            var (c, size) = CheckList.Layout(screen, i);
            var row = rows[i];
            var color = row.Color switch { CheckColor.Green => new Vector4(.3f, 1, .45f, 1), CheckColor.Yellow => new Vector4(1, .85f, .2f, 1), CheckColor.Red => new Vector4(1, .3f, .3f, 1), _ => new Vector4(.6f, .6f, .6f, 1) };
            text.Add(new ScreenTextDraw(row.Name + "  " + (row.Scene is null ? row.Detail : "▶"), new Vector2(c.X - size.X / 2 + 12, c.Y - 10), 16, color));
        }
        return text;
    }

    private List<UiShapeDraw> CheckShapes(Vector2 screen)
    {
        IReadOnlyList<CheckRow> rows; lock (_gate) { rows = _checkRows; }
        var shapes = new List<UiShapeDraw>();
        for (var i = 0; i < rows.Count; i++) { var (c, size) = CheckList.Layout(screen, i); shapes.Add(UiShapeDraw.Rounded(c, size, 8, new Vector4(.045f, .055f, .09f, .96f))); }
        return shapes;
    }
    public IReadOnlyList<CameraView>? Views(IGameCamera main, Vector2 size) => null;

    public void Dispose()
    {
        Loaded? old;
        lock (_gate)
        {
            _disposed = true;
            (old, _current) = (_current, null);
            while (_moveDrags.TryDequeue(out var drag)) { drag.Completion.TrySetException(new InvalidOperationException("スタジオは終了しました")); }
        }
        old?.Dispose();
        Loaded? ghost;
        lock (_gate) { (ghost, _ghost) = (_ghost, null); }
        ghost?.Dispose();
        _idleWorld.Dispose();
    }
}
