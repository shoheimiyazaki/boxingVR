using System.Numerics;
using Aigis.Foundation;
using Aigis.Player;
using Aigis.Render;
using MiniRing.Characters;
using MiniRing.Motion;
using MiniRing.Studio;
using MiniRing.Training;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>技づくりの机（<see cref="SwingBench"/>）と置き場（<see cref="SwingStore"/>）。窓も物理も使わない。</summary>
[TestClass]
public sealed class SwingBenchTests
{
    [TestMethod]
    public void EditsCanBeUndone_AndAFormStartsOver()
    {
        var bench = new SwingBench();
        Assert.AreEqual("my-men", bench.Draft.Move.Id);
        var start = bench.Draft;
        bench.Press(new SwingKeys(Time: 1));
        bench.Press(new SwingKeys(Insert: true));
        Assert.AreEqual(start.Keys.Count + 1, bench.Draft.Keys.Count);
        bench.Press(new SwingKeys(Undo: true));
        bench.Press(new SwingKeys(Undo: true));
        Assert.AreSame(start, bench.Draft);
        bench.Press(new SwingKeys(Form: 1));
        Assert.AreNotEqual("flow-men", bench.Base);
        bench.Press(new SwingKeys(Form: -1));
        Assert.AreEqual("flow-men", bench.Base);
    }

    [TestMethod]
    public void AFightersOwnFormsComeFirst_ReplaceTheBuiltIn_AndAreWrittenBackToTheirFile()
    {
        var bench = new SwingBench();
        var men = SwingDraft.From(MoveExport.KatanaFlows().First(m => m.Id == "flow-men")).WithTime(0, 0.1f).Move;
        bench.Use([(men, "own/flow-men.move.json")], name => name == "flow-men" ? 0.3f : null);
        bench.Open(men, "own/flow-men.move.json");
        Assert.AreEqual("flow-men", bench.Draft.Move.Id, "自分の型は同じ名前のまま直す");
        var own = bench.Draft.Keys[0].Time;
        bench.Press(new SwingKeys(Form: 1));
        Assert.IsNull(bench.OwnedPath, "次は組み込みの型");
        Assert.AreNotEqual("flow-men", bench.Base);
        bench.Press(new SwingKeys(Form: -1));
        Assert.AreEqual("own/flow-men.move.json", bench.OwnedPath);
        Assert.AreEqual(own, bench.Draft.Keys[0].Time);
        Assert.AreEqual(new SwingTrial(bench.Weapon, bench.Draft.Move, 0.6f, bench.Opponent, 0.3f).Gap, bench.NewTrial(0.6f).Gap, 1e-5f, "教育の間合いで打つ");
    }

    [TestMethod]
    public void ADragIsOneStepOfHistory()
    {
        var bench = new SwingBench();
        var from = bench.Draft;
        for (var i = 1; i <= 5; i++) { bench.Preview(from.WithTime(bench.Key, from.Keys[bench.Key].Time + (0.004f * i))); }
        bench.Commit(from);
        bench.Press(new SwingKeys(Undo: true));
        Assert.AreSame(from, bench.Draft);
    }

    [TestMethod]
    public void CuttingEndsWhenTheFormChanges_SoTheResultIsAlwaysOfTheShownForm()
    {
        var bench = new SwingBench();
        Assert.IsTrue(bench.Press(new SwingKeys(Cut: true)));
        Assert.IsTrue(bench.Cutting);
        Assert.IsTrue(bench.Press(new SwingKeys(Time: 1)), "編集の世界へ作り直す");
        Assert.IsFalse(bench.Cutting);
        bench.Press(new SwingKeys(Continuous: true));
        Assert.IsTrue(bench.Cutting && bench.Continuous);
        bench.Press(new SwingKeys(Edit: true));
        Assert.IsFalse(bench.Cutting || bench.Continuous);
    }

    [TestMethod]
    public void SlidersCoverEveryBuiltInForm()
    {
        foreach (var move in MoveExport.KatanaFlows())
        {
            var draft = SwingDraft.From(move);
            foreach (var slider in SwingPanel.Sliders)
            {
                for (var key = 0; key < draft.Keys.Count; key++)
                {
                    var value = slider.Get(draft.BodyOf(key));
                    Assert.IsTrue(value >= slider.Min && value <= slider.Max, $"{move.Id} 鍵 {key} {slider.Name} = {value}");
                }
            }
        }
    }

    [TestMethod]
    public void SavedForms_GoToThePackageOnlyWhenTheFighterCanUseThem_AndComeBack()
    {
        var root = Path.Combine(Path.GetTempPath(), "studio_swing_" + Guid.NewGuid().ToString("N"));
        try
        {
            var bench = new SwingBench("flow-kesa");
            bench.Press(new SwingKeys(Time: 1));
            var fighter = CharacterRoster.Get("jin");
            var path = SwingStore.Save(root, fighter, bench.Draft.Move, null);
            StringAssert.Contains(path, SwingStore.DraftFolder);
            Assert.AreEqual("my-kesa-2", SwingStore.FreeName(root, fighter, "my-kesa"));
            var again = new SwingBench();
            again.Open(SwingStore.Load(root, "jin", "my-kesa"));
            Assert.AreEqual("flow-kesa", again.Base, "基の型の間合いの直しを引き継ぐ");
            Assert.AreEqual(bench.Draft.Keys[bench.Key].Time, again.Draft.Keys[bench.Key].Time, 1e-4f);
            Assert.AreEqual(0, FighterPackage.Ids(root).Count, "下書きの置き場はファイターではない");

            // ユーザーのフォルダの剣士なら、パッケージの moves/ に入り、試合の技として読める。
            var kit = MiniRing.FighterKit.Kit.UserIds(root);
            Assert.AreEqual(0, kit.Count);
            CopyDirectory(Path.Combine(RosterDirectory(), "jin"), Path.Combine(root, "my-jin"));
            var manifest = Path.Combine(root, "my-jin", FighterPackage.ManifestName);
            File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("\"id\": \"jin\"", "\"id\": \"my-jin\"", StringComparison.Ordinal));
            var (own, ownError) = FighterLoader.Load(root, "my-jin");
            Assert.IsNotNull(own, ownError);
            var saved = SwingStore.Save(root, own, bench.Draft.Move, null);
            StringAssert.Contains(saved, Path.Combine("my-jin", "moves"));
            var (loaded, error) = FighterLoader.Load(root, "my-jin");
            Assert.IsNotNull(loaded, error);
            Assert.IsTrue(loaded.Moves.Flows.ContainsKey("my-kesa"));

            // 同じファイルへは書き戻す。別のファイターに替えたら、同じ名前の技があっても上書きしない。
            Assert.AreEqual("my-kesa", SwingStore.NameToSave(root, own, "my-kesa", saved));
            Assert.AreEqual("my-kesa-2", SwingStore.NameToSave(root, own, "my-kesa", path));
            Assert.AreEqual("my-kesa-2", SwingStore.NameToSave(root, own, "my-kesa", null));
        }
        finally { if (Directory.Exists(root)) { Directory.Delete(root, recursive: true); } }
    }

    private static string RosterDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MiniRing.slnx"))) { dir = dir.Parent; }
        return Path.Combine(dir!.FullName, "games", "MiniRing", "Characters", "roster");
    }

    private static void CopyDirectory(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }
}

/// <summary>場面 swing を窓なしで動かす: 鍵を選ぶ・握りを動かす・試し切りをする・編集へ戻る。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class StudioSwingSceneTests
{
    internal static void Until(StudioGame studio, Func<bool> done, int ms = 60000)
    {
        var end = Environment.TickCount64 + ms;
        while (!done() && Environment.TickCount64 < end) { studio.Step(default, 1f / 60f); Thread.Sleep(2); }
        Assert.IsTrue(done(), "時間切れ");
    }

    [TestMethod]
    public void EditThenCut_ShowsTheSameResultAsTheHeadlessTrial()
    {
        var root = Path.Combine(Path.GetTempPath(), "studio_swing_" + Guid.NewGuid().ToString("N"));
        using var studio = new StudioGame(root, new ActivityLog(), "jin", "swing");
        Until(studio, () => studio.PoseSceneNow is not null);
        var screen = new Vector2(960f, 1000f);

        // Escape: 変えていなければ閉じる。手を動かしている間は取り消しだけ。保存していない型があれば 1 度目は止める。
        Assert.IsFalse(studio.HandleSystemMenuKey(true));
        studio.HandleSystemMenuKey(false);
        studio.SwingInput(default, screen, false, false, false, default(PoseKeys) with { Grab = true }, default);
        Assert.IsTrue(studio.HandleSystemMenuKey(true));
        studio.SwingInput(default, screen, false, false, false, default(PoseKeys) with { Cancel = true }, default);
        Assert.IsTrue(studio.HandleSystemMenuKey(true), "押し続けている間も閉じない");
        studio.HandleSystemMenuKey(false);

        studio.SwingInput(default, screen, false, false, false, default, new SwingKeys(Step: 1));
        studio.SwingInput(default, screen, false, false, false, default, new SwingKeys(Time: 1));
        var move = studio.Bench.Draft.Move;
        Assert.IsTrue(studio.HandleSystemMenuKey(true), "保存していない型を、1 度の Escape で捨てない");
        studio.HandleSystemMenuKey(false);
        Assert.IsFalse(studio.HandleSystemMenuKey(true), "同じ型のままもう 1 度押せば閉じる");
        studio.HandleSystemMenuKey(false);
        studio.SwingInput(default, screen, false, false, false, default, new SwingKeys(Cut: true));
        Until(studio, () => studio.Bench.Tally.Swings == 1);

        var body = CharacterBout.For(CharacterRoster.Get("jin"), CharacterRoster.All.First(c => c.Id != "jin"), 1, referee: false);
        var weapon = WeaponLibrary.Get("bokken").Kind;
        var expected = SwingTrial.Run(body, weapon, move, SwingOpponent.Bare, SwingTrial.StandoffOf(weapon, "flow-men")).Result;
        Assert.AreEqual(expected, studio.Bench.Last, "窓の試し切りは、窓なしの試し切りと同じ世界");

        studio.SwingInput(default, screen, false, false, false, default, new SwingKeys(Edit: true));
        Until(studio, () => studio.PoseSceneNow is not null);
        Assert.IsNotNull(studio.Bench.Last, "結果は編集へ戻っても残る");
    }
}

/// <summary>場面 swing の画面を PNG にする（<c>.visualcheck/swing_*.png</c>）。中身を見て確かめる。</summary>
[TestClass]
[TestCategory("visual")]
public sealed class StudioSwingVisualTests
{
    [TestMethod]
    public void EditAndCut_Render()
    {
        const int width = 1280, height = 1000;
        var screen = new Vector2(width, height);
        var root = Path.Combine(Path.GetTempPath(), "studio_swing_" + Guid.NewGuid().ToString("N"));
        using var studio = new StudioGame(root, new ActivityLog(), "jin", "swing");
        using var renderer = new HeadlessRenderer(width, height);
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MiniRing.slnx"))) { dir = dir.Parent; }
        var output = Path.Combine(dir!.FullName, ".visualcheck");
        Directory.CreateDirectory(output);

        void Shot(string name)
        {
            var (origin, head) = studio.Pose!.Value;
            var display = DisplaySpace.Standard;
            var tall = head.Y - BoxingGame.RingSurfaceHeight;
            var target = display.Point(new Vector3(origin.X, BoxingGame.RingSurfaceHeight + (tall * 0.55f), origin.Z));
            var camera = new OrbitCamera(3f);
            camera.SetView(target + (Vector3.Normalize(new Vector3(1f, 0.2f, 0.45f)) * display.Length((tall * 1.4f) + 1.6f)), target);
            var view = camera.ViewProjection((float)width / height);
            var (instances, lines) = studio.BuildRenderables();
            var pixels = renderer.RenderPrimitiveScene(new Vector4(0.1f, 0.12f, 0.16f, 1f), view, instances, lines, studio.BuildOverlayText(view, screen), shapes: studio.BuildOverlayShapes(view, screen),
                lighting: studio.BuildLighting(), shadow: studio.BuildShadow(), cameraPosition: camera.Eye, voxels: studio.BuildVoxelVolumes());
            PngWriter.WriteRgba(Path.Combine(output, $"swing_{name}.png"), width, height, pixels);
        }

        void Press(SwingKeys keys) => studio.SwingInput(new Vector2(-1f), screen, false, false, false, default, keys);
        void Wait(int ms) { var end = Environment.TickCount64 + ms; while (Environment.TickCount64 < end) { studio.Step(default, 1f / 60f); Thread.Sleep(2); } }

        StudioSwingSceneTests.Until(studio, () => studio.PoseSceneNow is not null);
        Wait(1500);
        Shot("edit");
        Press(new SwingKeys(Step: -2));
        Wait(1500);
        Shot("edit_windup");
        for (var i = 0; i < 5; i++) { Press(new SwingKeys(Turn: 1)); } // 素の面は頭の横を抜ける。0.25 rad 回すと面に入る
        foreach (var opponent in new[] { "bare", "defend", "bamboo", "guard" })
        {
            if (opponent == "bamboo") { Press(new SwingKeys(Weapon: true)); }
            Press(new SwingKeys(Cut: true));
            var before = studio.Bench.Tally.Swings;
            StudioSwingSceneTests.Until(studio, () => studio.TrialNow?.Striking == true);
            StudioSwingSceneTests.Until(studio, () => studio.Bench.Tally.Swings > before);
            Shot("cut_" + opponent);
            Press(new SwingKeys(Opponent: true));
        }
    }
}
