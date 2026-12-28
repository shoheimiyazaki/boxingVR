using System.Numerics;
using System.Reflection;
using Aigis.Platform;
using Aigis.Render;
using MiniRing.Bots;
using MiniRing.Desktop;
using MiniRing.Presentation;
using MiniRing.Replay;
using Silk.NET.Input;

namespace MiniRing.Tests;

/// <summary>リプレイの操作: 本物の <see cref="ReplayControls"/> を偽のマウスとキーで動かし、押した所のことが起きるかを見る。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class ReplayControlsTests
{
    private static readonly Vector2 Screen = new(1280f, 720f);
    private static ReplayViewerGame _viewer = null!;
    private ReplayCamera _camera = null!;
    private ReplayControls _controls = null!;
    private FakeInput _input = null!;
    private int _changes;

    [ClassInitialize]
    public static void Record(TestContext context)
    {
        using var game = new BoxingGame(corners: BotCatalog.Corners("swarmer") with { RedBotStyle = BotCatalog.Style("champion") }, seed: 5);
        using var stream = new MemoryStream();
        using (var recorder = new ReplayRecorder(stream, game, "test"))
        {
            for (var i = 0; i < 240 * 6; i++) { recorder.Step(game, default, 1f / 240f); }
        }

        _viewer = new ReplayViewerGame(ReplayFile.Read(new MemoryStream(stream.ToArray())));
        for (var waited = 0; !_viewer.Scanner.Completed && waited < 3000; waited++) { Thread.Sleep(20); }
        Assert.IsTrue(_viewer.Scanner.Completed, $"走査が終わる（{_viewer.Scanner.Fault}）");
    }

    [ClassCleanup]
    public static void Close() => _viewer.Dispose();

    [TestInitialize]
    public void Open()
    {
        _viewer.Layers = ReplayLayers.Default;
        _viewer.Transport.Pause();
        _viewer.Transport.Seek(3f, _viewer.Scanner.ScannedTime);
        _viewer.BuildRenderables();
        _camera = new ReplayCamera();
        _camera.Reset(_viewer.Focus);
        _changes = 0;
        _controls = new ReplayControls(_viewer, _camera, () => _changes++);
        _input = new FakeInput();
        Frame(new Vector2(640f, 200f));
    }

    /// <summary>1 コマ: マウスをそこへ置いて読ませる。</summary>
    private void Frame(Vector2 mouse)
    {
        _input.MoveTo(mouse);
        _controls.Read(_input.Snapshot, Screen);
        _input.Snapshot.EndFrame();
    }

    private void Click(Vector2 at)
    {
        Frame(at);
        _input.Press(MouseButton.Left);
        Frame(at);
        _input.Release(MouseButton.Left);
        Frame(at);
    }

    private void Tap(Key key, bool shift = false)
    {
        if (shift) { _input.Press(Key.ShiftLeft); }
        _input.Press(key);
        Frame(new Vector2(640f, 200f));
        _input.Release(key);
        if (shift) { _input.Release(Key.ShiftLeft); }
        Frame(new Vector2(640f, 200f));
    }

    private static Vector2 Button(string label)
    {
        var i = _viewer.Buttons.ToList().FindIndex(b => b.Label == label);
        Assert.IsTrue(i >= 0, $"ボタン {label} がある");
        return ReplayHud.Buttons(Screen, _viewer.Buttons)[i].Center;
    }

    private static Vector2 Row(string label)
    {
        var i = _viewer.Menu.ToList().FindIndex(b => b.Label == label);
        Assert.IsTrue(i >= 0, $"一覧に {label} がある");
        return ReplayHud.MenuRows(Screen, _viewer.ShowGraphs, _viewer.Menu)[i].Center;
    }

    [TestMethod]
    public void LayerMenu_TogglesOneOverlay_ByMouse()
    {
        Click(Button("表示"));
        Click(Row("骨組み"));
        Assert.AreEqual(ReplayLayers.Default | ReplayLayers.Skeleton, _viewer.Layers);
        Click(Row("骨組み"));
        Assert.AreEqual(ReplayLayers.Default, _viewer.Layers);
        Assert.AreEqual(2, _changes, "変えるたびに設定を残す");
        Click(Button("表示"));
        Assert.AreEqual(0, _viewer.Menu.Count, "もう一度押すと閉じる");
    }

    [TestMethod]
    public void ShiftDigits_ToggleOverlays_AndPlainDigitsSetTheSpeed()
    {
        var speed = _viewer.Transport.Speed;
        Tap(Key.Number1, shift: true);
        Assert.IsTrue(_viewer.Layers.HasFlag(ReplayLayers.Trails));
        Assert.AreEqual(speed, _viewer.Transport.Speed, "Shift のときは速さを変えない");
        Tap(Key.Number1);
        Assert.AreEqual(0.05f, _viewer.Transport.Speed, 1e-6f);
        Tap(Key.X);
        Assert.AreEqual(ReplayLayers.None, _viewer.Layers & ReplayLayers.Analysis, "まとめて消す");
        Tap(Key.X);
        Assert.IsTrue(_viewer.Layers.HasFlag(ReplayLayers.Trails), "消す前の表示へ戻す");
    }

    [TestMethod]
    public void ClickingTheSeekBar_Seeks_AndOpensTheHeat()
    {
        var layout = ReplayHud.Measure(Screen);
        var at = new Vector2(layout.X(1.2f, _viewer.Transport.Duration), layout.TrackY + 8f);
        // 1 コマの中で押して離した速いクリックでも飛ぶ。
        _input.Press(MouseButton.Left);
        _input.Release(MouseButton.Left);
        Frame(at);
        Assert.AreEqual(1.2f, _viewer.Transport.Time, 0.02f);
        _input.Press(MouseButton.Left);
        Frame(at);
        var to = new Vector2(layout.X(4f, _viewer.Transport.Duration), 100f);
        Frame(to); // 押したままなら、バーから外れても追う
        Assert.IsTrue(_viewer.Seeking);
        _viewer.Update(0.5f);
        Assert.AreEqual(1f, _viewer.Expand, 1e-3f, "シーク中は山が開く");
        Assert.AreEqual(4f, _viewer.Transport.Time, 0.02f);
        _input.Release(MouseButton.Left);
        Frame(to);
        Frame(to);
        _viewer.Update(0.5f);
        Assert.AreEqual(0f, _viewer.Expand, 1e-3f, "離すと閉じる");
        Assert.IsNull(_camera.Seat, "シークの終わりは選手のクリックではない");
    }

    [TestMethod]
    public void ClickingAFighter_FollowsThem_AndDraggingDoesNot()
    {
        var chest = DisplaySpace.Standard.Point(_viewer.Poses[1][ReplayPoint.Chest]);
        Assert.IsTrue(Camera.TryWorldToScreen(_camera.ViewProjection(Screen.X / Screen.Y), chest, Screen, out var at));
        Frame(at);
        _input.Press(MouseButton.Left);
        Frame(at);
        Frame(at + new Vector2(60f, 0f));
        _input.Release(MouseButton.Left);
        Frame(at + new Vector2(60f, 0f));
        Assert.IsNull(_camera.Seat, "引いたのは回す操作");
        Assert.IsTrue(Camera.TryWorldToScreen(_camera.ViewProjection(Screen.X / Screen.Y), chest, Screen, out at));
        Click(at);
        Assert.AreEqual(1, _camera.Seat);
        Assert.AreEqual(ReplayCameraMode.Orbit, _camera.Mode);
    }

    [TestMethod]
    public void CameraMenuAndKeys_ChangeTheCamera_WithoutTurningIt()
    {
        Click(Button("カメラ"));
        Click(Row("後ろにつく"));
        Assert.AreEqual(ReplayCameraMode.Behind, _camera.Mode);
        Assert.AreEqual(0, _camera.Seat, "一覧を押しても、その下の選手は選ばない");
        Tap(Key.F10, shift: true);
        Tap(Key.F4);
        Assert.AreEqual(ReplayCameraMode.FirstPerson, _camera.Mode);
        Tap(Key.F10);
        Assert.AreEqual(ReplayCameraMode.Behind, _camera.Mode);
        Tap(Key.F2);
        Assert.AreEqual(ReplayCameraMode.Auto, _camera.Mode);
    }

    /// <summary>Silk の入力の偽物（1 つのマウスと 1 つのキーボード。使わない口は既定の値を返す）。</summary>
    private sealed class FakeInput
    {
        private readonly HashSet<Key> _keys = [];
        private readonly HashSet<MouseButton> _buttons = [];
        private readonly IMouse _mouse;
        private readonly IKeyboard _keyboard;
        private Vector2 _position;
        private Action<IMouse, MouseButton>? _mouseDown, _mouseUp;
        private Action<IKeyboard, Key, int>? _keyDown, _keyUp;

        public FakeInput()
        {
            _mouse = Stub.Of<IMouse>((name, args) => name switch
            {
                "get_Position" => _position,
                "IsButtonPressed" => _buttons.Contains((MouseButton)args[0]!),
                "add_MouseDown" => _mouseDown += (Action<IMouse, MouseButton>)args[0]!,
                "add_MouseUp" => _mouseUp += (Action<IMouse, MouseButton>)args[0]!,
                _ => null,
            });
            _keyboard = Stub.Of<IKeyboard>((name, args) => name switch
            {
                "IsKeyPressed" => _keys.Contains((Key)args[0]!),
                "add_KeyDown" => _keyDown += (Action<IKeyboard, Key, int>)args[0]!,
                "add_KeyUp" => _keyUp += (Action<IKeyboard, Key, int>)args[0]!,
                _ => null,
            });
            Snapshot = new InputSnapshot(Stub.Of<IInputContext>((name, _) => name switch
            {
                "get_Mice" => new[] { _mouse },
                "get_Keyboards" => new[] { _keyboard },
                "get_Gamepads" => Array.Empty<IGamepad>(),
                _ => null,
            }));
        }

        public InputSnapshot Snapshot { get; }

        public void MoveTo(Vector2 to) => _position = to;

        public void Press(MouseButton button) { _buttons.Add(button); _mouseDown?.Invoke(_mouse, button); }

        public void Release(MouseButton button) { _buttons.Remove(button); _mouseUp?.Invoke(_mouse, button); }

        public void Press(Key key) { _keys.Add(key); _keyDown?.Invoke(_keyboard, key, 0); }

        public void Release(Key key) { _keys.Remove(key); _keyUp?.Invoke(_keyboard, key, 0); }
    }

    /// <summary>1 つの関数で答えるインターフェースの代役。</summary>
    public class Stub : DispatchProxy
    {
        private Func<string, object?[], object?> _answer = static (_, _) => null;

        public static T Of<T>(Func<string, object?[], object?> answer) where T : class
        {
            var proxy = Create<T, Stub>();
            ((Stub)(object)proxy)._answer = answer;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            var result = _answer(targetMethod!.Name, args ?? []);
            var type = targetMethod.ReturnType;
            return type == typeof(void) ? null : result ?? (type.IsValueType ? Activator.CreateInstance(type) : null);
        }
    }
}
