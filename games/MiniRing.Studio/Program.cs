using System.Text.Json;
using System.Text.Json.Nodes;
using System.Numerics;
using Aigis.Player;
using MiniRing;
using MiniRing.Characters;
using MiniRing.FighterKit;
using MiniRing.Studio;
using Silk.NET.Input;

// ファイター・スタジオの窓（vgv-studio）。docs/FIGHTER_KIT.md の「スタジオ」節。
//   vgv-studio [--fighter <id>] [--root <フォルダ>] [--no-link] [--scene pose [--attacker longsword|bat|katana|jo|staff]]
//   vgv-studio --fighter <id> --scene swing [--move <型>]   木刀の技づくりと試し切り
//   マウス左ドラッグで回る・ホイールで寄る・1/2/3 で正面 / 横 / 上・Escape で終了。
// 表示中のパッケージの fighter.json が変わると自動で読み直す。MCP の口（vgv-fighter mcp）からは名前付きパイプでつながる。

string? Option(string name)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

var root = Option("--root") is { } r ? Path.GetFullPath(r) : UserFighters.Root;
if (Option("--root") is not null) { Environment.SetEnvironmentVariable(UserFighters.RootVariable, root); }
var log = new ActivityLog();
var clock = System.Diagnostics.Stopwatch.StartNew();
var initial = Option("--fighter") ?? CharacterRoster.All[0].Id;
var demo = Option("--demo");
if (demo is not null and not "ct") { throw new ArgumentException($"未知のデモ: {demo}"); }
var scene = Option("--scene") ?? "stand";
StudioGame.ValidateScene(scene);
var dummy = StudioGame.ParseDummy(Option("--dummy"));
using var studio = new StudioGame(root, log, initial, scene, dummy);
if (scene == "move") { studio.Request(initial, scene, move: Option("--move") ?? "jab"); }
if (scene == "swing" && Option("--move") is { } swingMove) { studio.OpenSwing(swingMove); }
if (Option("--attacker") is { } attackerName) { studio.SetAttackWeapon(Enum.Parse<MiniRing.Weapons.WeaponKind>(attackerName, ignoreCase: true)); } // pose 場面の打ち込みの武器（既定 Bat）
if (args.Contains("--force")) { studio.ToggleForce(); }
var camera = new OrbitCamera(initialDistance: 3f);
string? pendingCamera = null;
var cameraGate = new object();
string cameraPreset = "front";

using var watcher = new FighterWatcher(() => studio.Request(null));
studio.MoveSaved = watcher.MarkSaved;
var watchedId = "";
void Watch()
{
    var id = studio.FighterId;
    if (id is null || id == watchedId) { return; }
    watchedId = id;
    watcher.Watch(FighterPackage.DirectoryOf(root, id));
}

StudioSession? session = null;
StudioLink? link = null;
if (!args.Contains("--no-link"))
{
    session = StudioSession.Create();
    session.Write();
    link = new StudioLink(session, Handle);
    link.Start();
    log.Add("スタジオを開きました", clock.Elapsed.TotalSeconds);
}

StudioReply Handle(StudioRequest request)
{
    switch (request.Cmd)
    {
        case "ping":
        case "status":
            return Status("ok");
        case "narrate":
            log.Add(request.Text ?? "", clock.Elapsed.TotalSeconds);
            return Status("ok");
        case "ghost":
            if (string.IsNullOrWhiteSpace(request.Text) || request.Text == "off") { studio.SetGhost(null); return Status("ゴーストを消しました"); }
            if (!FighterPackage.IsValidHash(request.Text)) { return new StudioReply(false, Error: "hash は sha256:… の形です / invalid hash"); }
            if (studio.FighterId is not { } ghostId || FighterLoader.LoadHistory(root, ghostId, request.Text).Fighter is null)
            {
                return new StudioReply(false, Error: "表示中のファイターの履歴に、読める版がありません / no loadable history version for the shown fighter");
            }
            studio.SetGhost(request.Text);
            return Status("ゴースト: " + request.Text);
        case "ct":
        {
            // text: off | axial | coronal | sagittal、camera に断面の番号（0〜119）を文字で
            var text = request.Text ?? "";
            if (text is "" or "off") { studio.SetCt(false, null, null); return Status("CT を消しました"); }
            CtAxis? axisPick = text switch { "axial" => CtAxis.Axial, "coronal" => CtAxis.Coronal, "sagittal" => CtAxis.Sagittal, _ => null };
            if (axisPick is null) { return new StudioReply(false, Error: "ct は off / axial / coronal / sagittal です"); }
            int? slice = int.TryParse(request.Camera, out var parsed) ? parsed : null;
            studio.SetCt(true, axisPick, slice);
            return Status($"CT {text} {slice?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "-"}");
        }
        case "feedback":
            return new StudioReply(true, "feedback", Pins: JsonSerializer.Serialize(studio.Pins.Drain()));
        case "move_drag":
            if (request.Handle is null || request.To is null) { return new StudioReply(false, Error: "handle と to が必要です"); }
            return Status(studio.RequestMoveDrag(request.Handle, request.To));
        case "ask":
            if (string.IsNullOrWhiteSpace(request.Text) || request.Text.Length > 300 || request.Options is not { Length: > 0 and <= AskDialog.MaxOptions }
                || request.Options.Any(o => string.IsNullOrWhiteSpace(o) || o.Length > 80))
            {
                return new StudioReply(false, Error: "質問（300 字まで）と、1〜4 個の選択肢（各 80 字まで）が要ります / question and 1-4 options required");
            }
            var dialog = new AskDialog(request.Text, request.Options);
            if (!studio.TryOpenDialog(dialog)) { return new StudioReply(false, Error: "別の質問が表示中です / another question is showing"); }
            log.Add("質問: " + request.Text, clock.Elapsed.TotalSeconds);
            try
            {
                var index = dialog.Wait(TimeSpan.FromSeconds(Math.Clamp(request.TimeoutSeconds ?? 120, 5, 600)));
                if (index is not { } picked) { return new StudioReply(true, "timeout", TimedOut: true); }
                log.Add($"答え: {dialog.Options[picked]}", clock.Elapsed.TotalSeconds);
                return new StudioReply(true, "answered", Choice: dialog.Options[picked], ChoiceIndex: picked);
            }
            finally { studio.CloseDialog(dialog); }
        case "show":
            if (request.Id is null) { return new StudioReply(false, Error: "id が要ります / id required"); }
            if (request.Scene is not (null or "stand" or "bag" or "dummy" or "checks" or "move" or "pose" or "swing")) { return new StudioReply(false, Error: "scene は stand / bag / dummy / checks / move / pose / swing です"); }
            if (request.Camera is not (null or "front" or "side" or "top")) { return new StudioReply(false, Error: "camera は front / side / top / 省略 です"); }
            var (fighter, error) = FighterLoader.Load(root, request.Id);
            if (fighter is null) { return new StudioReply(false, Error: error); }
            var dummyMode = StudioGame.ParseDummy(request.Dummy);
            if (request.Scene == "move") { _ = StudioMoveEditor.Load(root, request.Id, request.Move ?? "jab"); }
            if (request is { Scene: "swing", Move: { } swing }) { studio.RequestSwing(request.Id, swing); }
            studio.Request(request.Id, request.Scene ?? "stand", dummyMode, request.Scene == "swing" ? null : request.Move ?? (request.Scene == "move" ? "jab" : null));
            if (request.Camera is not null) { lock (cameraGate) { pendingCamera = request.Camera; } }
            return Status("表示を要求しました / show requested");
        case "play_scene":
            if (request.Text is null) { return new StudioReply(false, Error: "scene が必要です"); }
            try
            {
                var requestedScene = JsonNode.Parse(request.Text)?.AsObject() ?? throw new ArgumentException("scene が不正です");
                if ((string?)requestedScene["type"] == "move")
                {
                    var id = (string?)requestedScene["fighter"] ?? throw new ArgumentException("fighter が必要です");
                    var move = (string?)requestedScene["move"] ?? "jab";
                    _ = StudioMoveEditor.Load(root, id, move);
                    studio.Request(id, "move", move: move);
                }
                else { studio.PlayCheckScene(requestedScene); }
            }
            catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException or FormatException) { return new StudioReply(false, Error: e.Message); }
            return Status("場面の再生を要求しました");
        case "play":
            if (request.Id is null || request.Text is null || request.Seconds is not { } seconds || request.Seed is not { } seed)
                { return new StudioReply(false, Error: "再生の引数が足りません / missing playback arguments"); }
            if (request.Root is null || !string.Equals(Path.GetFullPath(request.Root).TrimEnd(Path.DirectorySeparatorChar), Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                { return new StudioReply(false, Error: "ファイターのフォルダが窓と違います / fighter root differs from studio"); }
            var (trainee, loadError) = FighterLoader.Load(root, request.Id);
            if (trainee is null) { return new StudioReply(false, Error: loadError); }
            if (trainee.Weapon is not null) { return new StudioReply(false, Error: "武器を持つファイターは袋を打てません / weapon-equipped fighter"); }
            studio.Play(request.Id, request.Text, (float)seconds, seed);
            return Status("袋打ちの再生を要求しました / bag playback requested");
        default:
            return new StudioReply(false, Error: $"未知の要求: {request.Cmd} / unknown command");
    }
}

StudioReply Status(string message) => new(true, message, studio.FighterId, studio.Scene, cameraPreset);

void ApplyCamera(string preset)
{
    if (studio.Pose is not { } pose) { return; }
    var display = DisplaySpace.Standard;
    var height = MathF.Max(1f, pose.Head.Y - BoxingGame.RingSurfaceHeight);
    var target = display.Point(new Vector3(pose.Origin.X, BoxingGame.RingSurfaceHeight + (height * 0.5f), pose.Origin.Z));
    var distance = display.Length((height * 1.4f) + 1.2f);
    var offset = preset switch
    {
        "side" => new Vector3(distance, 0.05f * distance, 0f),
        "top" => new Vector3(0f, distance, 0.001f * distance),
        _ => Vector3.Normalize(new Vector3(0.9f, 0.12f, 1f)) * distance, // 正面に近い斜め（正面の真ん中には相手が立つ）
    };
    camera.SetView(target + offset, target);
    cameraPreset = preset;
}

var keys = new (Key Key, string Preset)[] { (Key.Number1, "front"), (Key.Number2, "side"), (Key.Number3, "top") };
var cameraPlaced = false;
var demoWindowPlaced = false;
var leftHalfPlaced = false;
var profiler = new StartupProfiler();
profiler.Mark("process start");
var options = new GameHost.Options("ファイター・スタジオ",
    "中ドラッグ: 回る・Shift+中: 平行移動・左ドラッグ: ハンドル / 1-3: カメラ / C: 体質 / M: 詳細 / T: CT / Tab: 方向 / [ ]・右ドラッグ: 断面 / Escape: 終了。",
    camera, "vgv-studio", OrbitButton: MouseButton.Middle, PanWithShift: true, InvertOrbitY: true);
try
{
    GameHost.Run(profiler, options, studio, (input, _, size) =>
    {
        if (demo is not null && !demoWindowPlaced) { demoWindowPlaced = DemoWindow.Place(); }
        if (demo is null && !args.Contains("--free-window") && !leftHalfPlaced) { leftHalfPlaced = DemoWindow.PlaceLeftHalf(); }
        Watch();
        if (demo == "ct") { var (axis, index) = StudioDemo.CtAt(clock.Elapsed.TotalSeconds); studio.ShowCt(axis, index); }
        studio.SetMouse(input.MousePosition);
        if (studio.Dialog is null) { studio.MoveHandle(input.MousePosition, size, input.WasMouseButtonPressed(MouseButton.Left), input.IsMouseButtonDown(MouseButton.Left)); }
        if (studio.Dialog is null)
        {
            var ctrl = input.IsKeyDown(Key.ControlLeft) || input.IsKeyDown(Key.ControlRight);
            studio.PoseInput(input.MousePosition, size, input.WasMouseButtonPressed(MouseButton.Left), input.WasMouseButtonPressed(MouseButton.Right),
                new PoseKeys(input.WasKeyPressed(Key.G), input.WasKeyPressed(Key.R), input.WasKeyPressed(Key.X), input.WasKeyPressed(Key.Y), input.WasKeyPressed(Key.Z) && !ctrl,
                    input.WasKeyPressed(Key.Enter), input.WasKeyPressed(Key.Escape)));
        }
        if (studio.Dialog is null)
        {
            var held = input.IsKeyDown(Key.ControlLeft) || input.IsKeyDown(Key.ControlRight);
            var shiftHeld = input.IsKeyDown(Key.ShiftLeft) || input.IsKeyDown(Key.ShiftRight);
            int Pair(Key less, Key more) => (input.WasKeyPressed(more) ? 1 : 0) - (input.WasKeyPressed(less) ? 1 : 0);
            studio.SwingInput(input.MousePosition, size, input.WasMouseButtonPressed(MouseButton.Left), input.IsMouseButtonDown(MouseButton.Left), input.WasMouseButtonPressed(MouseButton.Right),
                new PoseKeys(input.WasKeyPressed(Key.G), input.WasKeyPressed(Key.R), input.WasKeyPressed(Key.X), input.WasKeyPressed(Key.Y), input.WasKeyPressed(Key.Z) && !held,
                    input.WasKeyPressed(Key.Enter), input.WasKeyPressed(Key.Escape)),
                new SwingKeys(shiftHeld ? 0 : Pair(Key.Left, Key.Right), studio.CtVisible ? 0 : Pair(Key.LeftBracket, Key.RightBracket), Pair(Key.Q, Key.E), Pair(Key.Minus, Key.Equal), shiftHeld ? Pair(Key.Right, Key.Left) : 0,
                    input.WasKeyPressed(Key.I), input.WasKeyPressed(Key.Delete), input.WasKeyPressed(Key.H), input.WasKeyPressed(Key.B), input.WasKeyPressed(Key.V), input.WasKeyPressed(Key.O),
                    input.WasKeyPressed(Key.W), input.WasKeyPressed(Key.D), input.WasKeyPressed(Key.Backspace), held && input.WasKeyPressed(Key.Z), input.WasKeyPressed(Key.S), input.WasKeyPressed(Key.Enter)));
        }
        if (input.WasKeyPressed(Key.A)) { studio.ToggleEditTarget(); }
        if (input.WasKeyPressed(Key.O)) { studio.ToggleOpponent(); }
        for (var slot = 0; slot < 3; slot++) { if (input.WasKeyPressed(new[] { Key.Q, Key.W, Key.E }[slot])) { studio.SelectSlot(slot); } }
        studio.AttackInput(input.WasKeyPressed(Key.B), input.WasKeyPressed(Key.V),
            (input.WasKeyPressed(Key.RightBracket) ? 1 : 0) - (input.WasKeyPressed(Key.LeftBracket) ? 1 : 0), input.WasKeyPressed(Key.Backspace),
            (input.WasKeyPressed(Key.Right) ? 1 : 0) - (input.WasKeyPressed(Key.Left) ? 1 : 0));
        if (studio.Dialog is null && input.WasMouseButtonPressed(MouseButton.Left)) { studio.ClickCheck(input.MousePosition, size); }
        if (input.WasKeyPressed(Key.P) && studio.Dialog is null) { studio.PinAt(input.MousePosition, size); }
        if (studio.Dialog is { IsAnswered: false } open)
        {
            var keys = new[] { Key.Number1, Key.Number2, Key.Number3, Key.Number4 };
            for (var i = 0; i < keys.Length; i++) { if (input.WasKeyPressed(keys[i])) { open.Answer(i); } }
            if (input.WasMouseButtonPressed(MouseButton.Left) && open.HitTest(input.MousePosition, size) is >= 0 and var hit) { open.Answer(hit); }
        }
        if (input.WasKeyPressed(Key.C)) { studio.NextCondition(); }
        if (input.WasKeyPressed(Key.M)) { studio.ToggleMassPanel(); }
        if (input.WasKeyPressed(Key.N)) { studio.NextMassPage(); }
        if (input.WasKeyPressed(Key.F)) { studio.ToggleForce(); }
        if (studio.Dialog is null)
        {
            if (input.WasKeyPressed(Key.Space)) { studio.TogglePause(); }
            if (input.WasKeyPressed(Key.Z) && (input.IsKeyDown(Key.ControlLeft) || input.IsKeyDown(Key.ControlRight))) { studio.UndoMove(); }
            if (input.WasKeyPressed(Key.Period)) { studio.StepFrames(1); }
            if (input.WasKeyPressed(Key.Comma)) { studio.StepFrames(8); }
            if (input.WasKeyPressed(Key.Down)) { studio.ChangeSpeed(false); }
            if (input.WasKeyPressed(Key.Up)) { studio.ChangeSpeed(true); }
        }
        if (input.WasKeyPressed(Key.T)) { studio.ToggleCt(); }
        if (studio.CtVisible)
        {
            if (input.WasKeyPressed(Key.Tab)) { studio.NextCtAxis(); }
            if (input.WasKeyPressed(Key.LeftBracket)) { studio.MoveCt(-1); }
            if (input.WasKeyPressed(Key.RightBracket)) { studio.MoveCt(1); }
            if (input.IsMouseButtonDown(MouseButton.Right)) { studio.DragCt(input.MousePosition, size); }
        }
        string? requested = null;
        lock (cameraGate) { (requested, pendingCamera) = (pendingCamera, null); }
        foreach (var (key, preset) in keys)
        {
            if (input.WasKeyPressed(key) && studio.Dialog is not { IsAnswered: false }) { requested = preset; } // 質問カードの番号キーで、カメラまで替えない
        }
        if (requested is null && !cameraPlaced && studio.Pose is not null) { requested = "front"; }
        if (requested is not null) { ApplyCamera(requested); cameraPlaced = true; }
        if (studio.TakeStageShift() is { } shift) { camera.Target += shift; } // 編集の世界と試し切りの世界で立つ所が違うので、見ている所を体に付ける
        return new BoxingInput(default);
    });
}
finally
{
    link?.Dispose();
    session?.Delete();
}
return 0;
