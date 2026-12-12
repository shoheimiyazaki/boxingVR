using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Aigis.Render;
using MiniRing.Grab;

namespace MiniRing.Arena;

/// <summary>
/// 掴みの段 G（docs/GRAB.md）の測定と動画: 倒れた相手を引きずる・持ち上げる（<c>grablab --scene ground</c>）、
/// 床の物を拾って振る・投げる（<c>grablab --scene props</c>）。場面は本体の <see cref="GroundGrabDrill"/> など（テストと同じ）。
/// </summary>
internal static class GrabLab
{
    internal static int Command(Options o)
    {
        var scene = o.Get("scene") ?? "ground";
        var seed = o.Int("seed", 1);
        var video = o.Get("video");
        var width = o.Int("width", 1280, min: 320);
        var height = o.Int("height", 720, min: 240);
        var fps = o.Int("fps", 30, min: 10);
        using var recorder = video is null ? null : new FrameRecorder(video, width, height, fps);
        switch (scene)
        {
            case "ground":
                foreach (var ratio in (o.Get("ratios") ?? "0.6,1,1.5").Split(',').Select(s => float.Parse(s, CultureInfo.InvariantCulture)))
                {
                    var title = string.Create(CultureInfo.InvariantCulture, $"倒れた相手を掴む  体重の比 {ratio:0.0}");
                    var r = GroundGrabDrill.Run(ratio, seed, afterStep: recorder is null ? null : (game, phase, t) => recorder.Frame(game, t, title, PhaseLabel(phase)),
                        log: Console.WriteLine);
                    Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                        $"ratio {ratio:0.00} seed {seed}: held {r.Held} lift {r.LiftRise:0.000} m drag {r.Dragged:0.000} m stood {r.GrabberStood} reach {r.SecondsToHold:0.00} s"));
                }

                return 0;
            default:
                Console.Error.WriteLine($"--scene は ground です（'{scene}'）。");
                return 2;
        }
    }

    private static string PhaseLabel(GroundGrabDrill.Phase phase) => phase switch
    {
        GroundGrabDrill.Phase.Settle => "構え",
        GroundGrabDrill.Phase.Reach => "近づいて掴む",
        GroundGrabDrill.Phase.Lift => "持ち上げる",
        GroundGrabDrill.Phase.Drag => "引きずる",
        _ => "",
    };
}

/// <summary>試合の世界を横から撮って mp4 にする（描画だけ。試合には響かない）。題と区切りの見出しを左上に出す。</summary>
internal sealed class FrameRecorder : IDisposable
{
    private static readonly Vector4 White = new(1f, 1f, 1f, 1f);
    private static readonly Vector4 Grey = new(0.78f, 0.8f, 0.86f, 1f);
    private static readonly Vector4 Panel = new(0f, 0f, 0f, 0.55f);
    private readonly HeadlessRenderer _renderer;
    private readonly Process _ffmpeg;
    private readonly int _width;
    private readonly int _height;
    private readonly int _fps;
    private readonly List<PrimitiveInstance> _instances = [];
    private readonly List<DebugLine> _lines = [];
    private float _next;
    private float _offset;
    private float _last;

    public FrameRecorder(string outPath, int width, int height, int fps)
    {
        _width = width;
        _height = height;
        _fps = fps;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
        _renderer = new HeadlessRenderer((uint)width, (uint)height);
        _ffmpeg = Process.Start(new ProcessStartInfo("ffmpeg",
            $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {width}x{height} -r {fps} -i - -c:v libx264 -pix_fmt yuv420p -crf 22 -preset medium \"{outPath}\"")
        {
            RedirectStandardInput = true,
            UseShellExecute = false,
        }) ?? throw new IOException("ffmpeg を起動できません（PATH にありますか）。");
    }

    /// <summary>
    /// 時刻 <paramref name="t"/>（その場面の中の秒。場面が変わって戻ったら続きの時刻として数える）のコマを撮る。<paramref name="corner"/> は右下の隅の字（選んだ技の名前など）。
    /// </summary>
    public void Frame(BoxingGame game, float t, string title, string phase, string? corner = null, Vector3? focus = null)
    {
        if (t + _offset < _last - 1e-4f)
        {
            _offset = _last;
            _next = _last;
        }

        var now = t + _offset;
        _last = now;
        if (now < _next)
        {
            return;
        }

        _next = now + (1f / _fps);
        var text = new List<ScreenTextDraw>
        {
            new(title, new Vector2(32f, 40f), 32f, White, TextAnchor.Left),
            new(phase, new Vector2(32f, 80f), 26f, Grey, TextAnchor.Left),
        };
        var shapes = new List<UiShapeDraw> { new(new Vector2(330f, 62f), new Vector2(640f, 100f), Panel, new Vector4(10f)) };
        if (corner is { Length: > 0 })
        {
            shapes.Add(new UiShapeDraw(new Vector2(_width - 260f, _height - 50f), new Vector2(500f, 64f), Panel, new Vector4(10f)));
            text.Add(new(corner, new Vector2(_width - 32f, _height - 40f), 30f, White, TextAnchor.Right));
        }

        BoxingRenderer.Fill(game, showTargetGhosts: false, _instances, _lines);
        var a = game.Cpu.ChestPosition;
        var b = game.Player.ChestPosition;
        var mid = focus ?? Vector3.Lerp(a, b, 0.5f);
        var axis = (b - a) with { Y = 0f };
        var side = axis.LengthSquared() > 1e-6f ? Vector3.Normalize(Vector3.Cross(axis, Vector3.UnitY)) : Vector3.UnitX;
        var eye = mid + (side * 3.4f) + new Vector3(0f, 0.9f, 0f); // 二人を結ぶ線の真横の少し上から
        var (vp, displayEye) = DisplaySpace.Standard.Camera(eye, mid, Vector3.UnitY, 45f * MathF.PI / 180f, (float)_width / _height, 0.02f, 40f);
        var rgba = _renderer.RenderPrimitiveScene(ArenaLook.Background, vp, _instances, _lines, text, particles: game.BuildParticles(), lighting: game.BuildLighting(),
            shadow: game.BuildShadow(), cameraPosition: displayEye, shapes: [.. shapes], postProcess: game.BuildPostProcess(), voxels: game.BuildVoxelVolumes());
        _ffmpeg.StandardInput.BaseStream.Write(rgba);
    }

    public void Dispose()
    {
        _ffmpeg.StandardInput.Close();
        _ffmpeg.WaitForExit();
        _ffmpeg.Dispose();
        _renderer.Dispose();
    }
}
