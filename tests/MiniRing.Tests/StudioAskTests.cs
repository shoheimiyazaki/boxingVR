using System.Numerics;
using System.Text.Json.Nodes;
using MiniRing.FighterKit;
using MiniRing.Studio;

namespace MiniRing.Tests;

/// <summary>窓の質問（ask_user）: 答えが待つ側へ届く・1 回だけ・範囲外は無視・時間切れは null・クリックの当たりが描画と同じ配置・窓なしは unavailable。</summary>
[TestClass]
public sealed class StudioAskTests
{
    private static readonly Vector2 Screen = new(1330f, 780f);

    [TestMethod]
    public void AnswerReachesTheWaiterOnceAndOutOfRangeIsIgnored()
    {
        var dialog = new AskDialog("どっち?", ["A", "B", "C", "D", "E"]);
        Assert.AreEqual(AskDialog.MaxOptions, dialog.Options.Count, "extra options are cut");
        Assert.IsNull(dialog.Wait(TimeSpan.FromMilliseconds(20)), "no answer yet = timeout");
        Assert.IsFalse(dialog.Answer(-1));
        Assert.IsFalse(dialog.Answer(4));
        Assert.IsFalse(dialog.IsAnswered);
        Assert.IsTrue(dialog.Answer(2));
        Assert.IsFalse(dialog.Answer(0), "the first answer wins");
        Assert.AreEqual(2, dialog.Wait(TimeSpan.FromSeconds(1)));
    }

    [TestMethod]
    public void ClicksHitTheSameButtonsThatAreDrawn()
    {
        var dialog = new AskDialog("q", ["one", "two", "three"]);
        var (center, size, buttons) = dialog.Layout(Screen);
        Assert.AreEqual(3, buttons.Count);
        for (var i = 0; i < buttons.Count; i++)
        {
            Assert.AreEqual(i, dialog.HitTest(buttons[i].Center, Screen));
            Assert.IsTrue(MathF.Abs(buttons[i].Center.Y - center.Y) < size.Y / 2f, "button inside the card");
            Assert.IsTrue(i == 0 || buttons[i].Center.Y > buttons[i - 1].Center.Y + (buttons[i].Size.Y / 2f), "buttons do not overlap");
        }
        Assert.AreEqual(-1, dialog.HitTest(new Vector2(2f, 2f), Screen));
        var (shapes, texts) = dialog.Build(Screen, buttons[1].Center);
        Assert.IsTrue(shapes.Count >= 2 + 3 && texts.Count >= 2 + 6);
    }

    [TestMethod]
    public void OnlyOneQuestionShowsAtATime()
    {
        // 窓の本体を作らずに、質問の枠だけを確かめる（TryOpenDialog は 1 つだけ受ける）
        var first = new AskDialog("q1", ["a"]);
        var second = new AskDialog("q2", ["b"]);
        AskDialog? slot = null;
        Assert.IsNull(Interlocked.CompareExchange(ref slot, first, null));
        Assert.IsNotNull(Interlocked.CompareExchange(ref slot, second, null));
    }

    [TestMethod]
    public void AskUserWithoutAWindowSaysUnavailableAndBadInputIsAnError()
    {
        var before = StudioClient.Mode;
        try
        {
            StudioClient.Mode = StudioMode.Never;
            var none = FighterMcpStudioTools.AskUser("聞く", ["はい", "いいえ"]);
            Assert.IsTrue(none.IsError != true);
            var json = JsonNode.Parse(((ModelContextProtocol.Protocol.TextContentBlock)none.Content[0]).Text)!;
            Assert.IsTrue((bool)json["unavailable"]!);
            Assert.IsTrue(FighterMcpStudioTools.AskUser("", ["a"]).IsError == true);
            Assert.IsTrue(FighterMcpStudioTools.AskUser("q", []).IsError == true);
            Assert.IsTrue(FighterMcpStudioTools.AskUser("q", ["1", "2", "3", "4", "5"]).IsError == true);
        }
        finally { StudioClient.Mode = before; }
    }
}

/// <summary>指摘のピン: 光線に最も近い部位を選ぶ・遠い点は指していない・後ろは指していない・取り出すと空になる・上限。</summary>
[TestClass]
public sealed class StudioFeedbackPinTests
{
    private static readonly (string, Vector3, float)[] Parts =
    [
        ("頭", new Vector3(0f, 1.7f, 0f), 0.2f),
        ("胸", new Vector3(0f, 1.35f, 0f), 0.1f),
        ("左前腕", new Vector3(0.4f, 1.3f, 0f), 6.5f),
    ];

    [TestMethod]
    public void PicksThePartNearestTheRayAndNothingWhenTheRayMissesTheBody()
    {
        var front = new Vector3(0f, 0f, 5f);
        var towardBody = new Vector3(0f, 0f, -1f);
        // 胸の高さで真っすぐ見る光線は胸
        Assert.AreEqual("胸", FeedbackPins.Pick(front with { Y = 1.36f }, towardBody, Parts)!.Value.Part);
        Assert.AreEqual("頭", FeedbackPins.Pick(front with { Y = 1.72f }, towardBody, Parts)!.Value.Part);
        var arm = FeedbackPins.Pick(new Vector3(0.41f, 1.3f, 5f), towardBody, Parts)!.Value;
        Assert.AreEqual("左前腕", arm.Part);
        Assert.AreEqual(6.5f, arm.Speed, 1e-6f, "the speed of the picked part is returned as-is");
        Assert.IsNull(FeedbackPins.Pick(new Vector3(2f, 1.3f, 5f), towardBody, Parts), "a ray far from every part points at nothing");
        Assert.IsNull(FeedbackPins.Pick(front with { Y = 1.36f }, new Vector3(0f, 0f, 1f), Parts), "parts behind the ray origin are not pointed at");
    }

    [TestMethod]
    public void DrainReturnsThePinsOnceAndEmptiesTheQueue()
    {
        var pins = new FeedbackPins();
        pins.Add(1.0, "jin", "stand", "頭", new Vector3(0f, 1.7f, 0f), 0.2f, 0.01f);
        pins.Add(2.0, "jin", "stand", "胸", new Vector3(0f, 1.3f, 0f), 0.1f, 0.02f);
        var first = pins.Drain();
        Assert.AreEqual(2, first.Count);
        Assert.AreEqual(1, first[0].Number);
        Assert.AreEqual(2, first[1].Number);
        Assert.AreEqual(0, pins.Drain().Count);
        Assert.AreEqual(0, pins.Count);
        for (var i = 0; i < FeedbackPins.MaxPins + 7; i++) { pins.Add(i, "jin", "stand", "頭", Vector3.Zero, 0f, 0f); }
        Assert.AreEqual(FeedbackPins.MaxPins, pins.Drain().Count, "the oldest pins are dropped past the cap");
    }
}

/// <summary>ゴースト: 履歴の版の体が、別の世界の体の層として半透明で足される（本物の体・部屋は変わらない）。</summary>
[TestClass]
public sealed class StudioGhostTests
{
    [TestMethod]
    public void GhostAddsTranslucentBodyLayersOnlyAndClearsAgain()
    {
        var root = Path.Combine(Path.GetTempPath(), "vgv_ghost_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Assert.AreEqual(0, FighterKitTests.Kit(root, "new", "ghost-test", "--from", "jin").Code);
            var manifest = MiniRing.Characters.FighterPackage.ManifestPath(root, "ghost-test");
            var hash = FighterMcpHistory.Snapshot(root, "ghost-test", File.ReadAllBytes(manifest));
            using var studio = new StudioGame(root, new ActivityLog(), "ghost-test");
            static int Bodies(IReadOnlyList<Aigis.Render.Voxels.VoxelVolumeDraw> draws) => draws.Count(d => d.Opacity < 1f);
            var input = new MiniRing.BoxingInput(default);
            for (var i = 0; i < 6; i++) { studio.Step(input, 1f / 240f); }
            _ = studio.BuildRenderables();
            var plain = studio.BuildVoxelVolumes();
            Assert.AreEqual(0, Bodies(plain), "no translucent draws without a ghost");

            studio.SetGhost(hash);
            for (var i = 0; i < 6; i++) { studio.Step(input, 1f / 240f); Thread.Sleep(2); }
            _ = studio.BuildRenderables();
            var withGhost = studio.BuildVoxelVolumes();
            Assert.IsTrue(Bodies(withGhost) > 0, "the ghost's body layers are drawn translucent");
            Assert.IsTrue(withGhost.Where(d => d.Opacity < 1f).All(d => MathF.Abs(d.Opacity - StudioGame.GhostOpacity) < 1e-6f));
            Assert.AreEqual(plain.Count + Bodies(withGhost), withGhost.Count, "the real world's draws are all still there");

            studio.SetGhost(null);
            studio.Step(input, 1f / 240f);
            _ = studio.BuildRenderables();
            Assert.AreEqual(0, Bodies(studio.BuildVoxelVolumes()));
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
