using System.Numerics;
using Aigis.Foundation;
using Aigis.Render;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Desktop;
using MiniRing.Presentation;
using MiniRing.Replay;

namespace MiniRing.Tests;

/// <summary>
/// リプレイの画面を GPU で描いて PNG にする（目で見る: CLAUDE.md §4.7）。下のバー（ふだんと、シーク中に広がった盛り上がりの山）、操作の一覧、
/// カメラの方式ごと、分析の表示ごと、一覧（カメラ・表示）、場面の間の補間。出力: <c>.visualcheck/replay_*.png</c>。
/// </summary>
[TestClass]
[TestCategory("slow")]
[TestCategory("visual")]
public sealed class ReplayViewerVisualTests
{
    private const int Width = 1280;
    private const int Height = 720;

    [TestMethod]
    public void ReplayViewer_RendersPanelHelpAndCameras()
    {
        var outDir = Path.Combine(FindRepoRoot(), ".visualcheck");
        Directory.CreateDirectory(outDir);
        var corners = BotCatalog.Corners("swarmer") with { RedBotStyle = BotCatalog.Style("champion") };
        ReplayData data;
        using (var game = new BoxingGame(corners: corners.StartingAtCorners(), seed: 3, rules: MatchRules.Tv))
        using (var stream = new MemoryStream())
        {
            using (var recorder = new ReplayRecorder(stream, game, "test"))
            {
                for (var i = 0; i < 240 * 45; i++) { recorder.Step(game, default, 1f / 240f); }
            }

            data = ReplayFile.Read(new MemoryStream(stream.ToArray()));
        }

        using var viewer = new ReplayViewerGame(data, faceCam: null) { HelpRows = ReplayControls.Rows };
        var waited = 0;
        while (!viewer.Scanner.Completed && viewer.Scanner.Fault is null && waited++ < 6000) { Thread.Sleep(20); }
        Assert.IsTrue(viewer.Scanner.Completed, "走査が終わる");
        Assert.IsNull(viewer.Scanner.FirstDivergence);
        using var renderer = new HeadlessRenderer(Width, Height);
        var camera = new ReplayCamera();
        var screen = new Vector2(Width, Height);

        void Shot(string name)
        {
            for (var i = 0; i < 8; i++)
            {
                camera.Update(viewer.Focus, viewer.Poses, 1f); // 追う点へ寄せきる
                viewer.Update(0.1f); // 山の開け閉めを終わらせる（止めているので時刻は進まない）
            }

            viewer.CameraLabel = camera.Label(viewer.Labels);
            var vp = camera.ViewProjection((float)Width / Height);
            var (instances, lines) = viewer.BuildRenderables();
            var text = viewer.BuildOverlayText(vp, screen);
            var shapes = viewer.BuildOverlayShapes(vp, screen);
            var rgba = renderer.RenderPrimitiveScene(ArenaLook.Background, vp, instances, lines, text, particles: viewer.BuildParticles(),
                lighting: viewer.BuildLighting(), shadow: viewer.BuildShadow(), cameraPosition: camera.Eye, shapes: shapes,
                postProcess: viewer.BuildPostProcess(), voxels: viewer.BuildVoxelVolumes());
            PngWriter.WriteRgba(Path.Combine(outDir, $"replay_{name}.png"), Width, Height, rgba);
        }

        var t = viewer.Transport;
        var (_, marks, _) = viewer.Timeline.Snapshot();
        var big = marks.Where(m => m.Kind == ReplayMarkKind.Highlight).OrderByDescending(ReplayTimeline.Weighted).FirstOrDefault();
        t.Seek(big.Kind == ReplayMarkKind.Highlight ? big.Time : 20f, viewer.Scanner.ScannedTime);
        t.Pause();
        viewer.BuildRenderables();
        camera.Reset(viewer.Focus);
        var controls = new ReplayControls(viewer, camera);
        viewer.Buttons = controls.Buttons();
        Shot("panel");

        // シーク中: 山が広がり、いちばん大きな見どころの点の上にマウス。
        var layout = ReplayHud.Measure(screen);
        viewer.Seeking = true;
        viewer.Hover = new Vector2(layout.X(big.Time, t.Duration), layout.TrackY);
        Shot("seek");
        viewer.Hover = null;
        viewer.Seeking = false;
        viewer.Layers |= ReplayLayers.Graphs;
        Shot("graphs");
        viewer.Layers = ReplayLayers.Default;

        // 分析の表示を 1 つずつ（ほかは消して、それだけが見える絵にする）。
        camera.FollowSeat(0);
        foreach (var row in ReplayControls.AnalysisRows)
        {
            viewer.Layers = row.Layer;
            Shot($"layer_{row.Layer}");
        }

        viewer.Layers = ReplayLayers.Default | ReplayLayers.Trails | ReplayLayers.Speeds | ReplayLayers.Hits | ReplayLayers.Actions | ReplayLayers.Condition;
        camera.SetMode(ReplayCameraMode.Auto);
        Shot("analysis");
        foreach (var mode in new[] { ReplayCameraMode.Behind, ReplayCameraMode.FirstPerson })
        {
            viewer.Layers = ReplayLayers.Default;
            camera.SetMode(mode);
            Shot($"camera_{mode}");
        }

        viewer.Menu = controls.CameraMenu();
        camera.SetMode(ReplayCameraMode.Auto);
        Shot("menu_camera");
        viewer.Menu = controls.LayerMenu();
        Shot("menu_layers");
        viewer.Menu = [];

        viewer.ShowHelp = true;
        Shot("help");
        viewer.ShowHelp = false;

        camera.SetMode(ReplayCameraMode.Free);
        camera.Move(new Vector3(0f, 0f, 1f), 0.25f, 1f);
        camera.Rotate(new Vector2(0f, -40f));
        Shot("fps");

        camera.Preset(1, viewer.Focus);
        Shot("top");

        // 2 枚の場面のちょうど間（補間）をスローで。
        camera.Preset(2, viewer.Focus);
        t.SetSpeed(0.25f);
        t.Seek(t.Time + (viewer.Scanner.Frames.Interval * 0.5f), viewer.Scanner.ScannedTime);
        Shot("between_frames");
        Assert.IsTrue(File.Exists(Path.Combine(outDir, "replay_panel.png")));
    }

    /// <summary>武器の試合（切っ先の軌跡・型の名前・届く距離）と、3 人の試合（1 人を選んで追う・全員が入る自動のカメラ）。</summary>
    [TestMethod]
    [DataRow("sword", 20)]
    [DataRow("three", 12)]
    public void ReplayViewer_RendersWeaponsAndThreeFighters(string name, int seconds)
    {
        var (jin, konrad, sean) = (CharacterRoster.Get("jin"), CharacterRoster.Get("konrad"), CharacterRoster.Get("sean"));
        var corners = name == "three" ? RoyaleCorners.From(new[] { jin, konrad, sean }) : CharacterBout.For(jin, konrad, 2);
        ReplayData data;
        using (var game = new BoxingGame(corners: corners, seed: 2))
        using (var stream = new MemoryStream())
        {
            using (var recorder = new ReplayRecorder(stream, game, "test"))
            {
                for (var i = 0; i < 240 * seconds; i++) { recorder.Step(game, default, 1f / 240f); }
            }

            data = ReplayFile.Read(new MemoryStream(stream.ToArray()));
            File.WriteAllBytes(Path.Combine(FindRepoRoot(), ".visualcheck", $"replay_{name}.mrrep"), stream.ToArray()); // 窓で開いて試す用
        }

        using var viewer = new ReplayViewerGame(data);
        var waited = 0;
        while (!viewer.Scanner.Completed && viewer.Scanner.Fault is null && waited++ < 6000) { Thread.Sleep(20); }
        Assert.IsTrue(viewer.Scanner.Completed, $"走査が終わる（{viewer.Scanner.Fault}）");
        Assert.AreEqual(name == "three" ? 3 : 2, viewer.Labels.Count);
        using var renderer = new HeadlessRenderer(Width, Height);
        var camera = new ReplayCamera();
        var controls = new ReplayControls(viewer, camera);
        var screen = new Vector2(Width, Height);
        viewer.Buttons = controls.Buttons();
        // いちばん強い当たりの、その少し後。
        var hit = viewer.Scanner.Motion.Hits(0f, viewer.Scanner.Duration).OrderByDescending(h => h.Energy).FirstOrDefault();
        viewer.Transport.Seek(hit.Time + 0.05f, viewer.Scanner.ScannedTime);
        viewer.Transport.Pause();
        viewer.BuildRenderables();
        camera.Reset(viewer.Focus);
        foreach (var (shot, layers, seat) in new (string, ReplayLayers, int?)[]
        {
            ("strikes", ReplayLayers.Default | ReplayLayers.Trails | ReplayLayers.Speeds | ReplayLayers.Hits | ReplayLayers.Actions, null),
            ("body", ReplayLayers.Default | ReplayLayers.Skeleton | ReplayLayers.Range | ReplayLayers.Condition, viewer.Labels.Count - 1),
        })
        {
            viewer.Layers = layers;
            if (seat is { } who) { camera.FollowSeat(who); }
            for (var i = 0; i < 8; i++) { camera.Update(viewer.Focus, viewer.Poses, 1f); }
            viewer.CameraLabel = camera.Label(viewer.Labels);
            var vp = camera.ViewProjection((float)Width / Height);
            var (instances, lines) = viewer.BuildRenderables();
            var rgba = renderer.RenderPrimitiveScene(ArenaLook.Background, vp, instances, lines, viewer.BuildOverlayText(vp, screen), particles: viewer.BuildParticles(),
                lighting: viewer.BuildLighting(), shadow: viewer.BuildShadow(), cameraPosition: camera.Eye, shapes: viewer.BuildOverlayShapes(vp, screen),
                postProcess: viewer.BuildPostProcess(), voxels: viewer.BuildVoxelVolumes());
            PngWriter.WriteRgba(Path.Combine(FindRepoRoot(), ".visualcheck", $"replay_{name}_{shot}.png"), Width, Height, rgba);
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MiniRing.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("MiniRing.slnx が見つからない");
    }
}
