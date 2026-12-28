using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Motion;
using MiniRing.Presentation;
using MiniRing.Training;
using MiniRing.Weapons;

namespace MiniRing.Studio;

/// <summary>
/// 場面 <c>swing</c>（技づくりと試し切り、docs/FIGHTER_KIT.md）: 木刀の型の鍵を 1 つずつ体に取らせて直し、B で試合と同じ実行（<see cref="SwingTrial"/>）で相手へ打って、
/// 刃先の速さ・当たった所・有効打突かどうかと理由を見る。編集の世界と試し切りの世界は別に作る（同じ型・同じ相手なら毎回同じ結果）。
/// </summary>
internal sealed partial class StudioGame
{
    /// <summary>試し切りの世界の 1 歩 [s]（<see cref="StageSource"/> の歩と同じ）。</summary>
    private const float SwingStep = 1f / 240f;

    /// <summary>連続のとき、振り終えてから次を始めるまで [s]。</summary>
    private const float ContinuousPause = 1.2f;

    /// <summary>竹が倒れて結果が決まるまで [s]。</summary>
    private const float BambooSettle = 0.75f;

    /// <summary>経路の線をいちばん赤く描く刃先の速さ [m/s]（木刀の面で約 24）。</summary>
    private const float FastTip = 24f;

    private const int PathSamples = 120;

    private readonly SwingBench _bench = new();
    private bool _swingRecorded;
    private SwingDraft? _swingDragFrom;
    private float _swingSpan = 1f;
    private int _swingSlider = -1;
    private bool _swingTimeDrag;
    private (SwingDraft Draft, WeaponKind Weapon, Vector3[] Tips, float[] Speeds, Vector3[] Keys)? _swingPath;

    internal SwingBench Bench => _bench;
    internal SwingTrial? TrialNow => Current?.Trial;

    /// <summary>名前の型を開く（<c>--move</c>・MCP の <c>show(scene: "swing", move: …)</c>）。主スレッドから呼ぶ。</summary>
    internal void OpenSwing(string name)
    {
        if (FighterId is { } id) { OpenNamed(id, name); }
    }

    private string? _pendingSwing;
    private bool _escapeHeld;
    private bool _escapeTaken;
    private SwingDraft? _escapeWarned;

    /// <summary>
    /// Escape: 手を動かしている間は取り消し（窓は閉じない）。技づくりに保存していない型があれば、1 度目は知らせるだけで、同じ型のままもう 1 度押すと閉じる。
    /// 押した瞬間に決め、離すまで同じ扱いにする。
    /// </summary>
    public bool HandleSystemMenuKey(bool systemMenuKeyHeld)
    {
        if (systemMenuKeyHeld && !_escapeHeld)
        {
            var moving = (Current?.PoseScene?.Active ?? StudioPoseScene.Mode.None) != StudioPoseScene.Mode.None;
            var unsaved = Scene == "swing" && _bench.Changed && !ReferenceEquals(_escapeWarned, _bench.Draft);
            _escapeTaken = moving || unsaved;
            if (!moving && unsaved)
            {
                _escapeWarned = _bench.Draft;
                _log.Add("保存していない型があります。S で保存、もう一度 Escape で捨てて終了", _clock.Elapsed.TotalSeconds);
            }
        }

        _escapeHeld = systemMenuKeyHeld;
        return _escapeTaken && systemMenuKeyHeld;
    }

    private void OpenNamed(string fighterId, string name)
    {
        var (move, path) = SwingStore.Find(_root, fighterId, name);
        _bench.Open(move, path);
    }
    private Vector3? _stageShift;

    /// <summary>つなぎ（別のスレッド）から型を開く。名前が無ければここで <see cref="InvalidDataException"/>、開くのは次の <see cref="Step"/>。</summary>
    public void RequestSwing(string fighterId, string name)
    {
        _ = SwingStore.Load(_root, fighterId, name);
        Volatile.Write(ref _pendingSwing, name);
    }

    /// <summary>世界を作り直して体の立つ所が変わった分（表示の座標）。読むと消える。</summary>
    public Vector3? TakeStageShift()
    {
        var shift = _stageShift;
        _stageShift = null;
        return shift;
    }

    private Loaded BuildSwing(FighterCharacter fighter, string conditionName)
    {
        _swingRecorded = false;
        _swingPath = null;
        _bench.Use(SwingStore.Own(_root, fighter), SwingStore.StandoffsOf(fighter));
        if (Interlocked.Exchange(ref _pendingSwing, null) is { } name) { OpenNamed(fighter.Id, name); }
        var body = CharacterBout.For(fighter, CharacterRoster.All.First(c => c.Id != fighter.Id), 1, referee: false);
        var weapon = _bench.Weapon;
        SwingTrial? trial = null;
        StudioPoseScene? edit = null;
        BoxingCorners corners;
        if (_bench.Cutting)
        {
            trial = _bench.NewTrial(SwingTrial.ArmReachOf(body.PlayerBody));
            corners = SwingTrial.Corners(body, weapon, trial.Gap, _bench.Opponent, trial);
        }
        else
        {
            var frame = SwingFrame();
            edit = new StudioPoseScene(SwordPose.From(frame), attackWeapon: weapon, grip: new PoseGrip(FormSwordsman.Spacing(weapon), WeaponCatalog.Textbook(weapon).Feet)) { Carrier = frame };
            corners = SwingTrial.Corners(body, weapon, AloneStage.StartGap, SwingOpponent.Bare, edit) with { Ring = AloneStage };
        }

        var game = new BoxingGame(tuning: edit is null ? null : PoseTuning, seed: 1, corners: corners);
        try
        {
            var source = NewSource(game, fighter, conditionName, live: true);
            source.LightScale = PoseLightScale;
            edit?.Bind(game);
            if (trial is not null)
            {
                trial.Bind(game);
                source.AfterStep = _ => trial.Observe(SwingStep);
            }

            if (Current is { } before)
            {
                _stageShift = (_stageShift ?? Vector3.Zero) + DisplaySpace.Standard.Point(game.Player.PelvisPosition) - DisplaySpace.Standard.Point(before.RulerBase);
            }

            return new Loaded(fighter, game, new SnapshotMatchGame(game, source, () => Volatile.Read(ref _speedScale)), source, game.Player.PelvisPosition, false, null, edit) { Trial = trial };
        }
        catch
        {
            game.Dispose();
            throw;
        }
    }

    private StageSource NewSource(BoxingGame game, FighterCharacter fighter, string conditionName, bool live) =>
        new(game, conditionName, () => Volatile.Read(ref _massPanel) == 2, () => Volatile.Read(ref _massPage), fighter.Name, FighterCategories.Of(fighter), () => Volatile.Read(ref _massPanel) != 0,
            CtSection.Capture(game.Player), () => (_ctVisible, _ctAxis, _ctIndex), () => Volatile.Read(ref _forceVisible) != 0, live: live, advance: AdvanceAllowed);

    private MotionFrame SwingFrame() => _bench.Draft.FrameOf(_bench.Key, FormSwordsman.Spacing(_bench.Weapon));

    /// <summary>毎フレーム: 振り終えた試し切りの結果を机に写し、連続なら次を始める。</summary>
    private void StepSwing()
    {
        if (Scene != "swing" || Current?.Trial is not { Done: true } trial) { return; }
        if (!_swingRecorded && (trial.Bamboo is null || trial.SinceDone >= BambooSettle))
        {
            _swingRecorded = true;
            _bench.Record(trial.Meter?.Last, trial.Stalk);
        }

        if (_swingRecorded && _bench.Continuous && trial.SinceDone >= ContinuousPause) { Request(null); }
    }

    /// <summary>
    /// 場面 <c>swing</c> の入力。毎フレーム呼ぶ。鍵は時間の帯か経路の上の点で選び、選んだ鍵の握りを G / R（Blender と同じ、<see cref="PoseInput"/> と同じ部品）で動かす。
    /// </summary>
    public void SwingInput(Vector2 pixel, Vector2 screen, bool leftPressed, bool leftDown, bool rightPressed, PoseKeys pose, SwingKeys keys)
    {
        if (Scene != "swing" || Current is not { } now) { return; }
        var cutting = _bench.Cutting;
        if (now.PoseScene is { Active: not StudioPoseScene.Mode.None } moving)
        {
            MoveSwingHand(now, moving, pixel, screen, leftPressed, rightPressed, pose);
            return;
        }

        if (DragSwingPanel(pixel, screen, leftPressed, leftDown)) { SyncSwing(cutting); return; }
        if (_bench.Press(keys)) { Request(null); return; }
        if (keys.Save) { SaveSwing(now.Fighter); }
        if (now.PoseScene is { } edit)
        {
            if (keys != default) { edit.Show(SwingFrame()); }
            var (origin, direction) = SwingRay(pixel, screen);
            if (pose.Grab || pose.Rotate)
            {
                _swingDragFrom = _bench.Draft;
                edit.SelectGrip();
                edit.Begin(pose.Grab ? StudioPoseScene.Mode.Grab : StudioPoseScene.Mode.Rotate, now.Game, pixel, direction);
            }
            else if (leftPressed && SwingPath(now) is { } path
                && FeedbackPins.Pick(origin, direction, path.Keys.Select((p, i) => (i.ToString(CultureInfo.InvariantCulture), now.Game.Player.Frame.LocalToWorld(p), 0f))) is { } hit)
            {
                _bench.Select(int.Parse(hit.Part, CultureInfo.InvariantCulture));
                edit.Show(SwingFrame());
            }
        }
    }

    private (Vector3 Origin, Vector3 Direction) SwingRay(Vector2 pixel, Vector2 screen)
    {
        var (origin, direction) = Camera.ScreenPointToRay(_lastViewProjection, pixel, screen);
        return (DisplaySpace.Standard.ToPhysics(origin), direction);
    }

    private void MoveSwingHand(Loaded now, StudioPoseScene scene, Vector2 pixel, Vector2 screen, bool confirm, bool cancel, PoseKeys keys)
    {
        var from = _swingDragFrom ?? _bench.Draft;
        if (keys.X) { scene.SetAxis(0); }
        if (keys.Y) { scene.SetAxis(1); }
        if (keys.Z) { scene.SetAxis(2); }
        if (cancel || keys.Cancel)
        {
            scene.Cancel();
            _bench.Preview(from);
            _swingDragFrom = null;
            scene.Show(SwingFrame());
            return;
        }

        var (origin, direction) = SwingRay(pixel, screen);
        var grip = Camera.TryWorldToScreen(_lastViewProjection, DisplaySpace.Standard.Point(scene.PivotWorld(now.Game)), screen, out var p) ? p : screen / 2f;
        scene.Update(now.Game, origin, direction, pixel, grip);
        var held = scene.Current;
        _bench.Preview(from.WithHand(_bench.Key, held.Hand, held.Blade, held.Edge, _bench.AlignEdge));
        if (!confirm && !keys.Confirm) { return; }
        scene.Click(now.Game, origin, direction); // 決定
        _bench.Commit(from);
        _swingDragFrom = null;
        scene.Show(SwingFrame());
    }

    /// <summary>下の帯（時間・つまみ）の引きずり。帯を触っていれば true。</summary>
    private bool DragSwingPanel(Vector2 pixel, Vector2 screen, bool pressed, bool down)
    {
        if (pressed)
        {
            _swingSpan = SwingPanel.Span(_bench.Draft);
            _swingSlider = SwingPanel.SliderAt(pixel, screen);
            var key = SwingPanel.KeyAt(pixel, screen, _bench.Draft, _swingSpan);
            if (key >= 0) { _bench.Select(key); }
            _swingTimeDrag = key >= 0;
            _swingDragFrom = _swingTimeDrag || _swingSlider >= 0 ? _bench.Draft : null;
            if (_swingTimeDrag) { return true; } // 押しただけでは時刻を動かさない
        }

        if (_swingDragFrom is not { } from) { return false; }
        if (!down)
        {
            _bench.Commit(from);
            (_swingDragFrom, _swingSlider, _swingTimeDrag) = (null, -1, false);
            return true;
        }

        if (_swingSlider >= 0)
        {
            var slider = SwingPanel.Sliders[_swingSlider];
            _bench.Preview(from.WithBody(_bench.Key, slider.Set(from.BodyOf(_bench.Key), SwingPanel.SliderValue(_swingSlider, pixel.X, screen))));
        }
        else if (_swingTimeDrag)
        {
            var time = SwingPanel.TimeAt(screen, pixel.X, _swingSpan);
            if (MathF.Abs(time - _bench.Draft.Keys[_bench.Key].Time) >= 0.005f) { _bench.Preview(from.WithTime(_bench.Key, time)); }
        }

        return true;
    }

    /// <summary>型を変えた後: 試し切りの世界を見ていたら編集の世界へ戻し、編集の世界なら体に取らせる鍵を替える。</summary>
    private void SyncSwing(bool wasCutting)
    {
        if (wasCutting != _bench.Cutting) { Request(null); }
        else { Current?.PoseScene?.Show(SwingFrame()); }
    }

    private void SaveSwing(FighterCharacter fighter)
    {
        try
        {
            var name = SwingStore.NameToSave(_root, fighter, _bench.Draft.Move.Id, _bench.OwnedPath);
            var path = SwingStore.Save(_root, fighter, _bench.Draft.Named(name).Move, MoveSaved);
            _bench.Saved(name, path);
            _log.Add($"{name} を保存しました: {path}", _clock.Elapsed.TotalSeconds);
            _log.Add(SwingStore.InPackage(_root, fighter)
                ? $"試合で使うには fighter.json の education.weaponBot.TechniqueWeights に \"{name}\": 2 のように重みを書く"
                : "このファイターのパッケージには置けないので、下書きに保存しました", _clock.Elapsed.TotalSeconds);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException) { ReportError("技を保存できません: " + e.Message); }
    }

    /// <summary>刃先の目標の経路（体フレームの点 [m]）・その速さ・鍵の点。型か武器が変わったときだけ計算し直す。</summary>
    private (SwingDraft Draft, WeaponKind Weapon, Vector3[] Tips, float[] Speeds, Vector3[] Keys)? SwingPath(Loaded now)
    {
        if (_swingPath is { } cached && ReferenceEquals(cached.Draft, _bench.Draft) && cached.Weapon == _bench.Weapon) { return cached; }
        var (draft, weapon) = (_bench.Draft, _bench.Weapon);
        var motion = _bench.Motion();
        var sense = now.Presentation.Latest.Player;
        var length = Weapon.TipOf(weapon).X - Weapon.GripOf(weapon).X;
        Vector3 Tip(MotionFrame frame) => MotionImitation.ToCommand(frame, sense, sense.Self.Forward, 0f, 1f, 0.5f).Right.TargetLocal + (frame.Blade * length);
        var step = draft.End / PathSamples;
        Vector3[] tips = [.. Enumerable.Range(0, PathSamples + 1).Select(i => Tip(motion.Sample(i * step)))];
        float[] speeds = [.. Enumerable.Range(0, PathSamples).Select(i => Vector3.Distance(tips[i], tips[i + 1]) / step)];
        Vector3[] keys = [.. draft.Keys.Select(k => Tip(motion.Sample(k.Time)))];
        _swingPath = (draft, weapon, tips, speeds, keys);
        return _swingPath;
    }

    private static Vector4 SpeedColor(float speed)
    {
        var t = Math.Clamp(speed / FastTip, 0f, 1f);
        return t < 0.5f ? Vector4.Lerp(new(0.25f, 0.55f, 1f, 1f), new(1f, 0.9f, 0.25f, 1f), t * 2f) : Vector4.Lerp(new(1f, 0.9f, 0.25f, 1f), new(1f, 0.2f, 0.12f, 1f), (t * 2f) - 1f);
    }

    private static IEnumerable<DebugLine> Cross(Vector3 at, float size, Vector4 color)
    {
        var p = DisplaySpace.Standard.Point(at);
        var s = DisplaySpace.Standard.Length(size);
        yield return new DebugLine(p - (Vector3.UnitX * s), p + (Vector3.UnitX * s), color);
        yield return new DebugLine(p - (Vector3.UnitY * s), p + (Vector3.UnitY * s), color);
        yield return new DebugLine(p - (Vector3.UnitZ * s), p + (Vector3.UnitZ * s), color);
    }

    private IEnumerable<DebugLine> SwingLines(Loaded now)
    {
        var display = DisplaySpace.Standard;
        if (now.Trial is { } trial)
        {
            var trail = trial.Trail;
            for (var i = 1; i < trail.Count; i++)
            {
                yield return new DebugLine(display.Point(trail[i - 1].Tip), display.Point(trail[i].Tip), SpeedColor(trail[i].Speed));
            }

            if (trial.Meter?.Last?.HitPoint is { } at)
            {
                foreach (var line in Cross(at, 0.12f, trial.Meter.Last.Point is null ? new(1f, 0.6f, 0.2f, 1f) : new(0.3f, 1f, 0.45f, 1f))) { yield return line; }
            }

            yield break;
        }

        if (now.PoseScene is not { } edit || SwingPath(now) is not { } path) { yield break; }
        var frame = now.Game.Player.Frame;
        for (var i = 0; i < path.Speeds.Length; i++)
        {
            yield return new DebugLine(display.Point(frame.LocalToWorld(path.Tips[i])), display.Point(frame.LocalToWorld(path.Tips[i + 1])), SpeedColor(path.Speeds[i]));
        }

        for (var i = 0; i < path.Keys.Length; i++)
        {
            foreach (var line in Cross(frame.LocalToWorld(path.Keys[i]), i == _bench.Key ? 0.07f : 0.035f, i == _bench.Key ? new(1f, 0.78f, 0.2f, 1f) : new(1f, 1f, 1f, 1f))) { yield return line; }
        }

        foreach (var line in edit.Lines(now.Game)) { yield return line; }
    }

    private static string OpponentName(SwingOpponent opponent) => opponent switch
    {
        SwingOpponent.Guard => "中段に構えて動かない",
        SwingOpponent.Bare => "素手で立つ",
        SwingOpponent.Defend => "受ける・かわす",
        SwingOpponent.Raise => "振り上げて面を打ってくる",
        _ => "竹 1 本",
    };

    /// <summary>試し切りの結果の 1 行。</summary>
    internal static string Describe(SwingOutcome? r, StalkState? bamboo)
    {
        static string F(float v, string f = "0.0") => v.ToString(f, CultureInfo.InvariantCulture);
        if (r is null) { return "振れなかった（間合いに立てない）"; }
        var tip = $"刃先の最大 {F(r.PeakTip)} m/s";
        if (bamboo is { } stalk) { return $"{tip}  竹 {(stalk.Cut ? "断てた" : stalk.CellsLost > 0 ? "傷だけ" : "当たっていない")}（削れ {stalk.CellsLost}）"; }
        var clash = r.Clash ? "  相手の刀に触れた" : "";
        return r.Hit is not { } hit
            ? $"{tip}  体に当たっていない{clash}"
            : $"{tip}  {(r.Point is { } point ? $"一本（{point.Name}）" : "一本にならない: " + r.Why)}  {MiniRing.Audio.Broadcast.ZoneName(hit.Zone)}に {F(hit.Speed)} m/s・切っ先から {F(hit.FromTip * 100f, "0")} cm・刃筋 {F(hit.EdgeDegrees, "0")}°・削れ {r.Cells}{clash}";
    }

    private (List<ScreenTextDraw> Texts, List<UiShapeDraw> Shapes) SwingOverlay(Vector2 screen)
    {
        var b = _bench;
        var (shapes, texts) = SwingPanel.Build(b.Draft, b.Key, _swingDragFrom is null ? SwingPanel.Span(b.Draft) : _swingSpan, screen);
        var from = texts.Count;
        var gold = new Vector4(1f, .8f, .3f, 1f);
        var pale = new Vector4(.75f, .85f, .95f, 1f);
        void Line(string text, Vector4 color) => texts.Add(new ScreenTextDraw(text, new Vector2(20f, 0f), 16f, color));
        if (b.Last is not null || b.Tally.Swings > 0)
        {
            Line($"{Describe(b.Last, b.Bamboo)}   {b.Tally.Points}/{b.Tally.Swings} 本", b.Last?.Point is null && b.Bamboo?.Cut != true ? new Vector4(1f, .65f, .45f, 1f) : new Vector4(.45f, 1f, .55f, 1f));
        }

        var active = Current?.PoseScene?.Active ?? StudioPoseScene.Mode.None;
        Line(active != StudioPoseScene.Mode.None
            ? $"{(active == StudioPoseScene.Mode.Grab ? "移動" : "回転")} {Current!.PoseScene!.AxisName}  X/Y/Z: 軸  左クリック/Enter: 決定  右クリック/Esc: 取消"
            : $"{b.Draft.Move.Id}{(b.Changed ? " *" : "")}  鍵 {b.Key + 1}/{b.Draft.Keys.Count}   ←→: 鍵  G/R: 握りを動かす/刀を回す  [ ]: 時刻  I/Del: 足す/消す  H: ここで打つ", gold);
        Line($"Shift+←→: 通り道ごと回す  D: 刃筋を合わせる {(b.AlignEdge ? "入" : "切")}  Q/E: 基の型 {b.Base}  Ctrl+Z: 戻す  Backspace: 作り直し  S: 保存", gold);
        Line($"B: 試し切り  V: 連続 {(b.Continuous ? "入" : "切")}  Enter: 編集へ  O: 相手 {OpponentName(b.Opponent)}  W: {(b.Weapon == WeaponKind.Katana ? "真剣" : "木刀")}  -/=: 間合い {b.Standoff.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture)} m", pale);
        LayoutBottomText(texts, from, screen);
        return (texts, shapes);
    }
}
