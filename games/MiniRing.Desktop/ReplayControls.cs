using System.Diagnostics;
using System.Numerics;
using Aigis.Platform;
using MiniRing.Presentation;
using MiniRing.Replay;
using Silk.NET.Input;

namespace MiniRing.Desktop;

/// <summary>
/// リプレイの操作: キーとマウスを、再生ヘッド（<see cref="ReplayTransport"/>）・カメラ（<see cref="ReplayCamera"/>）・表示の切り替えへ。
/// 割り当ては <see cref="Rows"/>（画面の [H] の一覧と docs/REPLAY.md の表）と同じ。
/// </summary>
internal sealed class ReplayControls(ReplayViewerGame viewer, ReplayCamera camera, Action? changed = null)
{
    /// <summary>これより短く [s]、小さい [px] 左ドラッグは、選手を選ぶクリックとみなす。選べる範囲は胸からこの距離 [px] まで。</summary>
    private const float ClickSeconds = 0.3f, ClickPixels = 5f, PickPixels = 130f;

    /// <summary>見どころへ飛ぶとき、その少し前から見せる [s]（打ち出しから見えるように）。</summary>
    public const float HighlightLead = 1.5f;

    /// <summary>Shift を押して見どころへ飛ぶときの、大きな見どころの目立ちの下限（ダウン・骨折・切断・KO・一撃）。</summary>
    public const float BigHighlight = ReplayHud.BigHighlight;

    /// <summary>操作の一覧（キー, すること）。</summary>
    public static IReadOnlyList<(string Keys, string Action)> Rows { get; } =
    [
        ("Space / K", "再生 / 一時停止"),
        ("L / J", "前へ再生 / 巻き戻し（もう一度で速く）"),
        ("R", "再生の向きを反転"),
        ("↑ / ↓", "速く / 遅く（スロー）"),
        ("1〜8", "0.05 / 0.1 / 0.25 / 0.5 / 1 / 2 / 4 / 8 倍"),
        ("← / →", "5 秒戻る / 進む（Shift 1 秒・Ctrl 30 秒）"),
        (", / .", "1 コマ戻る / 進む（止まる）"),
        ("Home / End", "最初 / 最後へ"),
        ("PageUp / PageDown", "前 / 次のラウンドへ"),
        ("[ / ]", "前 / 次の見どころへ（Shift で大きな物だけ）"),
        ("I / O / U", "A を置く / B を置いて A-B を繰り返す / 消す"),
        ("バーをクリック・ドラッグ", "その時刻へ（印の上なら見どころへ）"),
        ("M / B", "カメラの一覧 / 表示の一覧（押して選べる）"),
        ("F2 / F3 / F4", "カメラ: 自動 / 後ろにつく / 選手の目"),
        ("Tab", "カメラ: 回す ⇔ 自由に飛ぶ"),
        ("選手をクリック・F", "その選手を追う・追う相手を替える"),
        ("T", "追う点: 胸 → 頭 → 左手 → 右手"),
        ("左ドラッグ（右ドラッグ）", "回す / 向きを変える"),
        ("中ドラッグ", "見る場所をずらす"),
        ("ホイール（Ctrl で画角）", "寄る・離れる / 望遠・広角"),
        ("W A S D・Q / E", "動く・下 / 上（Shift 速く・Ctrl ゆっくり）"),
        ("F5 / F6 / F7 / F8", "定位置: 中継 / 真上 / 赤の後ろ / 青の後ろ"),
        ("F10 / F11 / F12", "覚えたカメラへ（Shift で覚える）"),
        ("Z / Y", "カメラを最初へ / マウスの上下を反転"),
        ("Shift + 1〜9・0・-", "分析の表示を 1 つずつ（B の一覧の順）"),
        ("X", "分析の表示をまとめて消す / 戻す"),
        ("G / C / N / V", "試合の HUD / 顔の窓 / グラフ / 下のバー"),
        ("H / F1", "この一覧"),
        ("Esc", "メニューへ戻る"),
    ];

    private static readonly Key[] SpeedKeys =
        [Key.Number1, Key.Number2, Key.Number3, Key.Number4, Key.Number5, Key.Number6, Key.Number7, Key.Number8];

    /// <summary>分析の表示（一覧の順、Shift ＋ 数字の順）。</summary>
    public static IReadOnlyList<(ReplayLayers Layer, string Label, Key Key, string KeyLabel)> AnalysisRows { get; } =
    [
        (ReplayLayers.Trails, "拳・武器の軌跡", Key.Number1, "Shift+1"),
        (ReplayLayers.Speeds, "打ちの速さ", Key.Number2, "Shift+2"),
        (ReplayLayers.Hits, "当たった所と強さ", Key.Number3, "Shift+3"),
        (ReplayLayers.Actions, "技の名前", Key.Number4, "Shift+4"),
        (ReplayLayers.Skeleton, "骨組み", Key.Number5, "Shift+5"),
        (ReplayLayers.Targets, "手の狙い", Key.Number6, "Shift+6"),
        (ReplayLayers.Balance, "重心と足", Key.Number7, "Shift+7"),
        (ReplayLayers.Range, "間合いと届く距離", Key.Number8, "Shift+8"),
        (ReplayLayers.Footpath, "歩いた跡", Key.Number9, "Shift+9"),
        (ReplayLayers.Look, "顔の向き", Key.Number0, "Shift+0"),
        (ReplayLayers.Condition, "体の傷み・出血・脈", Key.Minus, "Shift+-"),
    ];

    private static readonly Key[] BookmarkKeys = [Key.F10, Key.F11, Key.F12];

    private readonly ReplayCameraBookmark?[] _bookmarks = new ReplayCameraBookmark?[BookmarkKeys.Length];
    private IReadOnlyList<ReplayMenuItem>? _cameraMenu;
    private IReadOnlyList<ReplayMenuItem>? _layerMenu;
    private OpenMenu _open;
    private ReplayLayers _hidden = ReplayLayers.Trails | ReplayLayers.Speeds | ReplayLayers.Hits | ReplayLayers.Actions;
    private Vector2 _pressedAt;
    private float _pressedFor;
    private long _last = Stopwatch.GetTimestamp();
    private bool _placed;
    private DragKind _drag;
    private bool _wasPlaying;

    private enum DragKind
    {
        None,
        Rotate,
        Pan,
        Scrub,

        /// <summary>ボタン・一覧を押した（離すまでカメラを動かさない）。</summary>
        Ui,
    }

    private enum OpenMenu
    {
        None,
        Camera,
        Layers,
    }

    public BoxingInput Read(InputSnapshot input, Vector2 screen)
    {
        ArgumentNullException.ThrowIfNull(input);
        var now = Stopwatch.GetTimestamp();
        var dt = Math.Clamp((float)Stopwatch.GetElapsedTime(_last, now).TotalSeconds, 0f, 0.1f);
        _last = now;
        if (!_placed)
        {
            camera.Reset(viewer.Focus);
            _placed = true;
        }

        viewer.HelpRows = Rows;
        Keys(input);
        viewer.Buttons = Buttons();
        viewer.Menu = _open switch { OpenMenu.Camera => _cameraMenu ??= CameraMenu(), OpenMenu.Layers => _layerMenu ??= LayerMenu(), _ => [] };
        Mouse(input, screen, dt);
        Fly(input, dt);
        viewer.Update(_drag == DragKind.Scrub ? 0f : dt);
        viewer.Seeking = _drag == DragKind.Scrub;
        camera.Update(viewer.Focus, viewer.Poses, dt);
        viewer.CameraLabel = camera.Label(viewer.Labels);
        return default;
    }

    private void SetLayers(ReplayLayers layers)
    {
        viewer.Layers = layers;
        changed?.Invoke();
    }

    private void Toggle(ReplayLayers layer, string label)
    {
        SetLayers(viewer.Layers ^ layer);
        viewer.Toast($"{label}: {(viewer.Layers.HasFlag(layer) ? "出す" : "消す")}");
    }

    /// <summary>分析の表示をまとめて消す・戻す（何も出したことが無ければ、軌跡・速さ・当たり・技の名前を出す）。</summary>
    private void ToggleAnalysis()
    {
        var shown = viewer.Layers & ReplayLayers.Analysis;
        if (shown != 0) { _hidden = shown; }
        SetLayers(shown != 0 ? viewer.Layers & ~ReplayLayers.Analysis : viewer.Layers | _hidden);
        viewer.Toast(shown != 0 ? "分析の表示を消した" : "分析の表示を出した");
    }

    private void ToggleMenu(OpenMenu menu) => _open = _open == menu ? OpenMenu.None : menu;

    private void Camera(Action change)
    {
        change();
        viewer.Toast(camera.Label(viewer.Labels));
    }

    internal IReadOnlyList<ReplayMenuItem> Buttons() =>
    [
        new(viewer.Transport.Playing ? "一時停止" : "再生", "Space", null, viewer.Transport.TogglePlay),
        new("操作", "H", () => viewer.ShowHelp, () => viewer.ShowHelp = !viewer.ShowHelp),
        new("表示", "B", () => _open == OpenMenu.Layers, () => ToggleMenu(OpenMenu.Layers)),
        new("カメラ", "M", () => _open == OpenMenu.Camera, () => ToggleMenu(OpenMenu.Camera)),
    ];

    internal IReadOnlyList<ReplayMenuItem> LayerMenu() =>
    [
        ReplayMenuItem.Title("試合に重ねる分析"),
        .. AnalysisRows.Select(row => new ReplayMenuItem(row.Label, row.KeyLabel, () => viewer.Layers.HasFlag(row.Layer), () => SetLayers(viewer.Layers ^ row.Layer))),
        new("分析をまとめて消す / 戻す", "X", null, ToggleAnalysis),
        ReplayMenuItem.Title("画面"),
        .. ScreenRows.Select(row => new ReplayMenuItem(row.Label, row.Key.ToString(), () => viewer.Layers.HasFlag(row.Layer), () => SetLayers(viewer.Layers ^ row.Layer))),
    ];

    private static readonly (ReplayLayers Layer, string Label, Key Key)[] ScreenRows =
    [
        (ReplayLayers.GameHud, "試合の HUD", Key.G),
        (ReplayLayers.Faces, "顔の窓", Key.C),
        (ReplayLayers.Graphs, "意識・スタミナのグラフ", Key.N),
        (ReplayLayers.Bar, "下のバー", Key.V),
    ];

    internal IReadOnlyList<ReplayMenuItem> CameraMenu()
    {
        ReplayMenuItem Mode(ReplayCameraMode mode, string key) => new(ReplayCamera.ModeLabel(mode), key, () => camera.Mode == mode, () => Camera(() => camera.SetMode(mode)));
        ReplayMenuItem Part(ReplayFollowPart part) => new($"追う点: {ReplayCamera.PartLabel(part)}", "T", () => camera.Seat is not null && camera.Part == part, () => Camera(() => camera.SetPart(part)));
        ReplayMenuItem Place(int index, string label, string key) => new(label, key, null, () => Preset(index, label));
        return
        [
            ReplayMenuItem.Title("動き方"),
            Mode(ReplayCameraMode.Auto, "F2"), Mode(ReplayCameraMode.Orbit, "Tab"), Mode(ReplayCameraMode.Behind, "F3"),
            Mode(ReplayCameraMode.FirstPerson, "F4"), Mode(ReplayCameraMode.Free, "Tab"),
            ReplayMenuItem.Title("追う相手（選手をクリックしても選べる）"),
            new("追わない", "F", () => camera.Seat is null && !camera.Everyone, () => Camera(camera.FollowNobody)),
            new("全員", "F", () => camera.Everyone, () => Camera(camera.FollowEveryone)),
            .. viewer.Labels.Select((name, seat) => new ReplayMenuItem(name, "F", () => camera.Seat == seat, () => Camera(() => camera.FollowSeat(seat)))),
            Part(ReplayFollowPart.Chest), Part(ReplayFollowPart.Head), Part(ReplayFollowPart.LeftHand), Part(ReplayFollowPart.RightHand),
            ReplayMenuItem.Title("定位置"),
            Place(0, "中継の視点", "F5"), Place(1, "真上", "F6"),
            new("最初の視点へ戻す", "Z", null, () => Camera(() => camera.Reset(viewer.Focus))),
        ];
    }

    private void Preset(int index, string label)
    {
        camera.Preset(index, viewer.Focus);
        viewer.Toast(label);
    }

    private float Available => viewer.Scanner.ScannedTime;

    private void Keys(InputSnapshot input)
    {
        var t = viewer.Transport;
        var shift = input.IsKeyDown(Key.ShiftLeft) || input.IsKeyDown(Key.ShiftRight);
        var ctrl = input.IsKeyDown(Key.ControlLeft) || input.IsKeyDown(Key.ControlRight);
        bool Pressed(Key key) => input.WasKeyPressed(key);

        if (Pressed(Key.Space)) { t.TogglePlay(); }
        if (Pressed(Key.K)) { t.Pause(); }
        if (Pressed(Key.L)) { t.ShuttleForward(); }
        if (Pressed(Key.J)) { t.ShuttleBackward(); }
        if (Pressed(Key.R)) { t.Reverse(); viewer.Toast(t.Direction > 0 ? "前へ再生" : "巻き戻し"); }
        if (Pressed(Key.Up)) { t.Faster(); viewer.Toast($"{t.Speed:0.##} 倍"); }
        if (Pressed(Key.Down)) { t.Slower(); viewer.Toast($"{t.Speed:0.##} 倍"); }
        for (var i = 0; i < SpeedKeys.Length; i++)
        {
            if (!shift && Pressed(SpeedKeys[i])) { t.SetSpeedIndex(i); viewer.Toast($"{t.Speed:0.##} 倍"); }
        }

        var jump = ctrl ? 30f : shift ? 1f : 5f;
        if (Pressed(Key.Left)) { t.SeekBy(-jump, Available); }
        if (Pressed(Key.Right)) { t.SeekBy(jump, Available); }
        if (Pressed(Key.Comma)) { t.StepFrames(-1, Available); }
        if (Pressed(Key.Period)) { t.StepFrames(1, Available); }
        if (Pressed(Key.Home)) { t.Seek(0f, Available); }
        if (Pressed(Key.End)) { t.Seek(t.Duration, Available); }
        if (Pressed(Key.PageUp)) { Round(-1); }
        if (Pressed(Key.PageDown)) { Round(+1); }
        if (Pressed(Key.LeftBracket)) { Highlight(-1, shift); }
        if (Pressed(Key.RightBracket)) { Highlight(+1, shift); }
        if (Pressed(Key.I)) { t.MarkLoopStart(); viewer.Toast($"A {ReplayHud.Clock(t.Time)}"); }
        if (Pressed(Key.O)) { t.MarkLoopEnd(); viewer.Toast(t.Looping ? "A-B を繰り返す" : $"B {ReplayHud.Clock(t.Time)}"); }
        if (Pressed(Key.U)) { t.ClearLoop(); viewer.Toast("区間を消した"); }

        foreach (var key in SeekKeys)
        {
            if (Pressed(key)) { viewer.ShowHeat(); break; }
        }

        if (Pressed(Key.Tab)) { Camera(camera.ToggleMode); }
        if (Pressed(Key.F2)) { Camera(() => camera.SetMode(ReplayCameraMode.Auto)); }
        if (Pressed(Key.F3)) { Camera(() => camera.SetMode(ReplayCameraMode.Behind)); }
        if (Pressed(Key.F4)) { Camera(() => camera.SetMode(ReplayCameraMode.FirstPerson)); }
        if (Pressed(Key.F)) { Camera(() => camera.CycleFollow(viewer.Labels.Count)); }
        if (Pressed(Key.T)) { Camera(camera.CyclePart); }
        if (Pressed(Key.F5)) { Preset(0, "中継の視点"); }
        if (Pressed(Key.F6)) { Preset(1, "真上"); }
        if (Pressed(Key.F7)) { Preset(2, "赤の後ろ"); }
        if (Pressed(Key.F8)) { Preset(3, "青の後ろ"); }
        if (Pressed(Key.Z)) { Camera(() => camera.Reset(viewer.Focus)); }
        if (Pressed(Key.Y))
        {
            camera.InvertY = !camera.InvertY;
            changed?.Invoke();
            viewer.Toast(camera.InvertY ? "マウスの上下を反転" : "マウスの上下を戻した");
        }

        for (var i = 0; i < BookmarkKeys.Length; i++)
        {
            if (!Pressed(BookmarkKeys[i])) { continue; }
            if (shift) { _bookmarks[i] = camera.Save(); viewer.Toast($"カメラを {BookmarkKeys[i]} に覚えた"); }
            else if (_bookmarks[i] is { } saved) { camera.Restore(saved); viewer.Toast($"{BookmarkKeys[i]} のカメラ"); }
            else { viewer.Toast($"{BookmarkKeys[i]} はまだ空（Shift+{BookmarkKeys[i]} で覚える）"); }
        }

        if (Pressed(Key.M)) { ToggleMenu(OpenMenu.Camera); }
        if (Pressed(Key.B)) { ToggleMenu(OpenMenu.Layers); }
        if (Pressed(Key.X)) { ToggleAnalysis(); }
        foreach (var row in AnalysisRows)
        {
            if (shift && Pressed(row.Key)) { Toggle(row.Layer, row.Label); }
        }

        foreach (var row in ScreenRows)
        {
            if (Pressed(row.Key)) { Toggle(row.Layer, row.Label); }
        }

        if (Pressed(Key.H) || Pressed(Key.F1)) { viewer.ShowHelp = !viewer.ShowHelp; }
    }

    private static readonly Key[] SeekKeys = [Key.Left, Key.Right, Key.Home, Key.End, Key.PageUp, Key.PageDown, Key.LeftBracket, Key.RightBracket];

    private void Round(int direction)
    {
        var t = viewer.Transport;
        var starts = viewer.Timeline.RoundStarts();
        // 「前のラウンド」は今のラウンドの頭から 1 秒以上進んでいれば今のラウンドの頭（動画の前の章と同じ）。
        float? target = direction > 0
            ? starts.Where(s => s > t.Time + 0.05f).Select(s => (float?)s).FirstOrDefault()
            : starts.Where(s => s < t.Time - 1f).Select(s => (float?)s).LastOrDefault() ?? 0f;
        if (target is { } time)
        {
            t.Seek(time, Available);
            viewer.Toast($"R{starts.Count(s => s <= time + 1e-3f)}");
        }
    }

    private void Highlight(int direction, bool bigOnly)
    {
        var t = viewer.Transport;
        var minimum = bigOnly ? BigHighlight : 0f;
        // 見どころの少し前に飛ぶので、今の時刻はその分ずらして探す（続けて押すと次へ進む）。
        var mark = direction > 0
            ? viewer.Timeline.NextHighlight(t.Time + HighlightLead, minimum)
            : viewer.Timeline.PreviousHighlight(t.Time + HighlightLead - 0.05f, minimum);
        if (mark is not { } m)
        {
            viewer.Toast(direction > 0 ? "この先に見どころは無い（読み込み中なら待つ）" : "この前に見どころは無い");
            return;
        }

        JumpTo(m);
    }

    private void JumpTo(ReplayMark mark)
    {
        viewer.Transport.Seek(mark.Time - HighlightLead, Available);
        viewer.Toast($"{ReplayHud.KindLabel(mark.Highlight)}（{(mark.Red ? viewer.RedLabel : viewer.BlueLabel)}） {ReplayHud.Clock(mark.Time)}");
    }

    /// <summary>マウスの下のボタン・一覧の行（無ければ null）。見出しや行の間の上でも、下の試合には触らせない。</summary>
    private (ReplayMenuItem? Item, bool Over) UiAt(Vector2 mouse, Vector2 screen)
    {
        var rows = ReplayHud.MenuRows(screen, viewer.ShowGraphs, viewer.Menu);
        for (var i = 0; i < rows.Count; i++)
        {
            if (rows[i].Contains(mouse)) { return (viewer.Menu[i].Heading ? null : viewer.Menu[i], true); }
        }

        if (!viewer.ShowPanel) { return (null, false); }
        var buttons = ReplayHud.Buttons(screen, viewer.Buttons);
        for (var i = 0; i < buttons.Count; i++)
        {
            if (buttons[i].Contains(mouse)) { return (viewer.Buttons[i], true); }
        }

        return (null, mouse.Y >= screen.Y - ReplayHud.Height(viewer.ShowGraphs));
    }

    /// <summary>クリックした所にいる選手を追う。</summary>
    private void PickFighter(Vector2 mouse, Vector2 screen)
    {
        var viewProjection = camera.ViewProjection(screen.X / MathF.Max(1f, screen.Y));
        var (best, nearest) = (-1, PickPixels);
        var poses = viewer.Poses;
        for (var i = 0; i < poses.Count; i++)
        {
            if (Aigis.Render.Camera.TryWorldToScreen(viewProjection, DisplaySpace.Standard.Point(poses[i][ReplayPoint.Chest]), screen, out var at)
                && Vector2.Distance(at, mouse) is var distance && distance < nearest)
            {
                (best, nearest) = (i, distance);
            }
        }

        if (best >= 0) { Camera(() => camera.FollowSeat(best)); }
    }

    private void Mouse(InputSnapshot input, Vector2 screen, float dt)
    {
        var mouse = input.MousePosition;
        viewer.Hover = mouse;
        var t = viewer.Transport;
        var overBar = viewer.ShowPanel && ReplayHud.TimeAt(mouse, screen, t.Duration, viewer.ShowGraphs, viewer.Expand) is not null;
        var (item, overUi) = UiAt(mouse, screen);
        overBar &= item is null && !(overUi && mouse.Y < screen.Y - ReplayHud.Height(viewer.ShowGraphs)); // 開いた一覧が山に重なっていれば、一覧が先
        var ctrl = input.IsKeyDown(Key.ControlLeft) || input.IsKeyDown(Key.ControlRight);
        var leftDown = input.IsMouseButtonDown(MouseButton.Left);
        var rightDown = input.IsMouseButtonDown(MouseButton.Right);
        var middleDown = input.IsMouseButtonDown(MouseButton.Middle);

        if (input.WasMouseButtonPressed(MouseButton.Left) && overBar)
        {
            var (_, marks, _) = viewer.Timeline.Snapshot();
            if (ReplayHud.MarkAt(mouse, screen, t.Duration, marks, viewer.ShowGraphs) is { } mark)
            {
                JumpTo(mark);
                _drag = DragKind.Ui;
                return;
            }

            _drag = DragKind.Scrub;
            _wasPlaying = t.Playing;
            t.Pause();
            t.Seek(ReplayHud.Measure(screen, viewer.ShowGraphs).Time(mouse.X, t.Duration), Available); // 1 コマの中で離した速いクリックでも飛ぶ
        }
        else if (input.WasMouseButtonPressed(MouseButton.Left) && overUi)
        {
            item?.Invoke();
            _drag = DragKind.Ui;
        }
        else if (input.WasMouseButtonPressed(MouseButton.Left) || input.WasMouseButtonPressed(MouseButton.Right))
        {
            _drag = DragKind.Rotate;
            (_pressedAt, _pressedFor) = (mouse, input.WasMouseButtonPressed(MouseButton.Left) ? 0f : ClickSeconds);
        }
        else if (input.WasMouseButtonPressed(MouseButton.Middle))
        {
            _drag = DragKind.Pan;
        }

        switch (_drag)
        {
            case DragKind.Scrub when leftDown:
                if (ReplayHud.Measure(screen, viewer.ShowGraphs) is var layout)
                {
                    t.Seek(layout.Time(mouse.X, t.Duration), Available);
                }

                break;
            case DragKind.Scrub:
                if (_wasPlaying) { t.Resume(); }
                _drag = DragKind.None;
                break;
            case DragKind.Rotate when leftDown || rightDown:
                _pressedFor += dt;
                camera.Rotate(input.MouseDelta);
                break;
            case DragKind.Pan when middleDown:
                camera.Pan(input.MouseDelta);
                break;
            case DragKind.Rotate:
                if (_pressedFor < ClickSeconds && Vector2.Distance(mouse, _pressedAt) < ClickPixels) { PickFighter(mouse, screen); }
                _drag = DragKind.None;
                break;
            case DragKind.Pan:
            case DragKind.Ui when !leftDown:
                _drag = DragKind.None;
                break;
        }

        if (!overBar && !overUi)
        {
            if (ctrl) { camera.ZoomLens(input.ScrollDelta); }
            else { camera.Scroll(input.ScrollDelta); }
        }
        else if (overBar && input.ScrollDelta != 0f)
        {
            // バーの上のホイールはシーク（1 目盛り 1 秒）。
            t.SeekBy(-input.ScrollDelta, Available);
        }
    }

    private void Fly(InputSnapshot input, float dt)
    {
        var local = Vector3.Zero;
        if (input.IsKeyDown(Key.W)) { local.Z += 1f; }
        if (input.IsKeyDown(Key.S)) { local.Z -= 1f; }
        if (input.IsKeyDown(Key.D)) { local.X += 1f; }
        if (input.IsKeyDown(Key.A)) { local.X -= 1f; }
        if (input.IsKeyDown(Key.E)) { local.Y += 1f; }
        if (input.IsKeyDown(Key.Q)) { local.Y -= 1f; }
        var shift = input.IsKeyDown(Key.ShiftLeft) || input.IsKeyDown(Key.ShiftRight);
        var ctrl = input.IsKeyDown(Key.ControlLeft) || input.IsKeyDown(Key.ControlRight);
        camera.Move(local, dt, shift ? 3f : ctrl ? 0.3f : 1f);
    }
}
