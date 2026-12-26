using System.Text.Json;
using MiniRing.Characters;
using MiniRing.Studio;

namespace MiniRing.Tests;

/// <summary>スタジオの窓（vgv-studio）の窓を出さない部分: つなぎの合言葉・変わった部位の比べ・見張り・読み込み・活動の流れ。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class StudioWindowTests
{
    [TestMethod]
    public void LinkReturnsTimeoutAsAnError()
    {
        var request = JsonSerializer.Serialize(new StudioRequest("secret", "move_drag"));
        var reply = StudioLink.Dispatch(request, "secret", _ => throw new TimeoutException("????????"));
        Assert.IsFalse(reply.Ok);
        StringAssert.Contains(reply.Error!, "????????");
    }

    [TestMethod]
    public void PauseHoldsTheWorldAndStepFramesAdvancesExactly()
    {
        using var studio = new StudioGame(Path.GetTempPath(), new ActivityLog(), CharacterRoster.All[0].Id);
        void Pump(int ms) { var end = Environment.TickCount64 + ms; while (Environment.TickCount64 < end) { studio.Step(default, 1f / 60f); Thread.Sleep(5); } }
        var deadline = Environment.TickCount64 + 20000;
        while (studio.AdvancedSteps < 30 && Environment.TickCount64 < deadline) { Pump(50); }
        Assert.IsGreaterThanOrEqualTo(30, studio.AdvancedSteps, "running world advances");
        studio.TogglePause();
        Pump(150);
        var held = studio.AdvancedSteps;
        Pump(400);
        Assert.AreEqual(held, studio.AdvancedSteps, "paused world does not advance");
        studio.StepFrames(5);
        Pump(400);
        Assert.AreEqual(held + 5, studio.AdvancedSteps, "StepFrames advances exactly the requested fixed steps");
        studio.TogglePause();
        Pump(300);
        Assert.IsGreaterThan(held + 20, studio.AdvancedSteps, "resume advances again");
    }

    [TestMethod]
    public void SpeedStaysWithinSlowMotionRange()
    {
        using var studio = new StudioGame(Path.GetTempPath(), new ActivityLog(), CharacterRoster.All[0].Id);
        for (var i = 0; i < 10; i++) { studio.ChangeSpeed(false); }
        Assert.AreEqual(StudioGame.MinimumSpeed, studio.Speed);
        for (var i = 0; i < 10; i++) { studio.ChangeSpeed(true); }
        Assert.AreEqual(1f, studio.Speed);
    }

    [TestMethod]
    public void ClosingStudioCompletesPendingDrag()
    {
        var studio = new StudioGame(Path.GetTempPath(), new ActivityLog(), CharacterRoster.All[0].Id);
        var request = Task.Run(() => studio.RequestMoveDrag("duration", [0.5f]));
        Thread.Sleep(100);
        studio.Dispose();
        Assert.IsTrue(SpinWait.SpinUntil(() => request.IsCompleted, 2000));
        Assert.ThrowsExactly<InvalidOperationException>(() => request.GetAwaiter().GetResult());
    }

    [TestMethod]
    public void MoveSceneLoadsPackageAndDrawsTargetPath()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var package = Path.Combine(root, "rookie");
        Directory.CreateDirectory(package);
        try
        {
            var manifest = System.Text.Json.Nodes.JsonNode.Parse(CharacterRosterTests.RawRosterFileJson("marcus"))!.AsObject();
            manifest["id"] = "rookie";
            File.WriteAllText(Path.Combine(package, "fighter.json"), manifest.ToJsonString());
            using var studio = new StudioGame(root, new ActivityLog(), "rookie", "move");
            studio.Step(default, 1f / 240f);
            Assert.IsNotNull(studio.SceneGame);
            Assert.IsInstanceOfType<StudioPunchScene>(studio.SceneGame.PlayerControl);
            Assert.IsGreaterThan(100, studio.BuildRenderables().Lines.Count);
        }
        finally { Directory.Delete(root, true); }
    }

    [TestMethod]
    public void MovePreviewUsesStandingControlForBothFighters()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var package = Path.Combine(root, "rookie");
        Directory.CreateDirectory(package);
        try
        {
            var manifest = System.Text.Json.Nodes.JsonNode.Parse(CharacterRosterTests.RawRosterFileJson("marcus"))!.AsObject();
            manifest["id"] = "rookie";
            File.WriteAllText(Path.Combine(package, "fighter.json"), manifest.ToJsonString());
            using var studio = new StudioGame(root, new ActivityLog(), "rookie", "move");
            studio.Step(default, 1f / 240f);
            Assert.IsInstanceOfType<StudioPunchScene>(studio.SceneGame!.PlayerControl);
            Assert.IsInstanceOfType<StandGuard>(studio.SceneGame.CpuControl);
            var control = new StudioPunchScene(MiniRing.FighterKit.StudioMoveEditor.Load(root, "rookie", "jab"), MiniRing.Hand.Left);
            using var game = new BoxingGame(corners: CharacterBout.For(CharacterRoster.All[0], CharacterRoster.All[1], 1) with
            {
                Player = _ => control, Cpu = _ => new StandGuard(), CpuWeapon = null, RedBotStyle = null, Referee = true,
            });
            var start = game.Player.PelvisPosition;
            var maxDistance = 0f;
            for (var i = 0; i < 960; i++)
            {
                game.Step(default, 1f / 240f);
                var delta = game.Player.PelvisPosition - start;
                delta.Y = 0;
                maxDistance = MathF.Max(maxDistance, delta.Length());
            }
            Assert.IsLessThan(.5f, maxDistance, $"preview drift: {maxDistance} m");
        }
        finally { Directory.Delete(root, true); }
    }

    [TestMethod]
    public void MoveDragSavesOnceAndWatcherReloadDoesNotLoop()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var package = Path.Combine(root, "rookie");
        Directory.CreateDirectory(package);
        try
        {
            var manifest = System.Text.Json.Nodes.JsonNode.Parse(CharacterRosterTests.RawRosterFileJson("marcus"))!.AsObject();
            manifest["id"] = "rookie";
            File.WriteAllText(Path.Combine(package, "fighter.json"), manifest.ToJsonString());
            using var studio = new StudioGame(root, new ActivityLog(), "rookie", "move");
            studio.Step(default, 1f / 240f);
            var calls = 0;
            using var watcher = new FighterWatcher(() => { Interlocked.Increment(ref calls); studio.Request(null); });
            watcher.Watch(package);
            studio.MoveSaved = watcher.MarkSaved;
            var originalGame = studio.SceneGame;
            studio.DragMove("duration", [2f]);
            var path = Path.Combine(package, "moves", "jab.move.json");
            Assert.IsTrue(File.Exists(path));
            var move = MiniRing.Motion.MoveFile.Load(path);
            Assert.AreEqual(MiniRing.Bots.PunchRanges.Duration.Max, move.Punch!.Duration, 1e-5f);
            Thread.Sleep(FighterWatcher.Debounce * 4);
            studio.Step(default, 1f / 240f);
            Assert.AreEqual(0, Volatile.Read(ref calls));
            Assert.AreSame(originalGame, studio.SceneGame);
            File.AppendAllText(Path.Combine(package, "fighter.json"), " ");
            Assert.IsTrue(SpinWait.SpinUntil(() => Volatile.Read(ref calls) > 0, 5000));
            studio.Step(default, 1f / 240f);
            Assert.AreNotSame(originalGame, studio.SceneGame);
            var queued = Task.Run(() => studio.RequestMoveDrag("through", [0f, .1f, 5f]));
            Assert.IsTrue(SpinWait.SpinUntil(() => { studio.Step(default, 0f); return queued.IsCompleted; }, 5000));
            queued.GetAwaiter().GetResult();
            move = MiniRing.Motion.MoveFile.Load(path);
            Assert.AreEqual(MiniRing.Bots.PunchRanges.Overshoot.Max, move.Punch!.Overshoot, 1e-5f);
        }
        finally { Directory.Delete(root, true); }
    }
    [TestMethod]
    public void DummyModesAreValidatedAndInstalledInEveryScene()
    {
        foreach (var scene in new[] { "stand", "bag", "dummy" })
        {
            foreach (var name in new[] { "still", "guard", "evade" })
            {
                using var studio = new StudioGame(Path.GetTempPath(), new ActivityLog(), CharacterRoster.All[0].Id, scene, StudioGame.ParseDummy(name));
                studio.Step(default, 1f / 240f);
                Assert.IsInstanceOfType<DummyControl>(studio.SceneGame!.CpuControl);
            }
        }
        Assert.ThrowsExactly<ArgumentException>(() => StudioGame.ParseDummy("bad"));
    }

    [TestMethod]
    [TestCategory("slow")]
    public void BagPlaybackMatchesHeadlessSession()
    {
        var fighter = CharacterRoster.All.First(c => c.Weapon is null);
        const float seconds = 6f;
        const int seed = 1;
        var expected = MiniRing.Training.BagSession.Run(fighter.Style, fighter.Build, [new MiniRing.Training.BagRound("1", seconds)], seed);
        Assert.IsTrue(expected.Punches.Count > 0, "the set must land a punch");
        Assert.IsTrue(expected.Punches.All(p => p.ImpactMass > 0f && float.IsFinite(p.ImpactMass)));
        var playback = new StudioBagPlayback(fighter, "1", seconds, seed);
        using var game = playback.Game;
        while (!playback.Finished) { playback.Step(); }
        CollectionAssert.AreEqual(expected.Punches.ToArray(), playback.Punches.ToArray());
        CollectionAssert.AreEquivalent(expected.Thrown.ToArray(), playback.Thrown.ToArray());
    }

    [TestMethod]
    public void FistTrailKeepsOnlyHalfASecond()
    {
        using var game = new BoxingGame();
        using var source = new StageSource(game, live: true);
        for (var i = 0; i < 150; i++) { source.Step(default, 1f / 240f); }
        Assert.AreEqual(240, source.TrailLines().Count);
    }

    [TestMethod]
    [TestCategory("slow")]
    public void BagImpactPopupUsesThePlaybackMeasurement()
    {
        var fighter = CharacterRoster.All.First(c => c.Weapon is null);
        var playback = new StudioBagPlayback(fighter, "1", 6f, 1);
        using var source = new StageSource(playback.Game, playback: playback);
        while (playback.Punches.Count == 0 && !playback.Finished) { source.Step(default, 1f / 240f); }
        var punch = playback.Punches[0];
        var popup = source.Impacts.Single();
        Assert.AreEqual(punch.Point, popup.Point);
        StringAssert.Contains(popup.Text, $"{punch.Impulse:0.0}");
        StringAssert.Contains(popup.Text, $"{punch.ImpactMass:0.0} kg");
    }

    [TestMethod]
    public void ForceToggleChangesTheVisibleSnapshot()
    {
        using var studio = new StudioGame(Path.GetTempPath(), new ActivityLog(), CharacterRoster.All[0].Id);
        studio.Step(default, 1f / 240f);
        studio.ToggleForce();
        Assert.IsTrue(SpinWait.SpinUntil(() => { studio.BuildRenderables(); return studio.BuildOverlayText(System.Numerics.Matrix4x4.Identity, new(1280, 720)).Any(x => x.Text.StartsWith("直接支持", StringComparison.Ordinal)); }, 5000));
        studio.ToggleForce();
        Assert.IsTrue(SpinWait.SpinUntil(() => { studio.BuildRenderables(); return !studio.BuildOverlayText(System.Numerics.Matrix4x4.Identity, new(1280, 720)).Any(x => x.Text.StartsWith("直接支持", StringComparison.Ordinal)); }, 5000));
    }
    [TestMethod]
    public void ScenesBuildAndSwitchWithoutChangingTheFighter()
    {
        var id = CharacterRoster.All[0].Id;
        using var studio = new StudioGame(Path.GetTempPath(), new ActivityLog(), id);
        studio.Step(default, 1f / 240f);
        Assert.IsNull(studio.SceneGame!.Bag);
        studio.Request(id, "bag");
        studio.Step(default, 1f / 240f);
        Assert.IsNotNull(studio.SceneGame!.Bag);
        Assert.AreEqual(MiniRing.Training.BagSession.Ring, studio.SceneGame.Layout);
        studio.Request(id, "dummy");
        studio.Step(default, 1f / 240f);
        Assert.IsNull(studio.SceneGame!.Bag);
        Assert.AreEqual(RingLayout.DrillBoxing, studio.SceneGame.Layout);
        Assert.AreEqual(id, studio.FighterId);
        Assert.ThrowsExactly<ArgumentException>(() => studio.Request(id, "unknown"));
    }

    [TestMethod]
    public void ForcePanelSeparatesJointAndGhostAndCanBeDisabled()
    {
        var red = CharacterRoster.All[0];
        var game = new BoxingGame(seed: 1, corners: CharacterBout.For(red, CharacterRoster.All[1], 1));
        var visible = true;
        using var source = new StageSource(game, forceVisible: () => visible);
        for (var i = 0; i < 3; i++) { source.Step(default, 1f / 240f); }
        var lines = source.BuildOverlayText(System.Numerics.Matrix4x4.Identity, new System.Numerics.Vector2(1280, 720));
        var joint = lines.Single(line => line.Text.StartsWith("脚の関節", StringComparison.Ordinal));
        var ghost = lines.Single(line => line.Text.StartsWith("直接支持", StringComparison.Ordinal));
        Assert.AreNotEqual(joint.Color, ghost.Color);
        StringAssert.Contains(joint.Text, " N");
        StringAssert.Contains(ghost.Text, " N");
        visible = false;
        source.Step(default, 1f / 240f);
        Assert.IsFalse(source.BuildOverlayText(System.Numerics.Matrix4x4.Identity, new System.Numerics.Vector2(1280, 720))
            .Any(line => line.Text.StartsWith("直接支持", StringComparison.Ordinal)));
    }
    [TestMethod]
    public void StagePanelUsesTheLiveBodyValues()
    {
        var red = CharacterRoster.All[0];
        using var game = new BoxingGame(seed: 1, corners: CharacterBout.For(red, CharacterRoster.All[1], 1));
        var card = new StageSource(game, "試験", fighterName: "試験");
        Assert.IsTrue(card.BuildOverlayText(System.Numerics.Matrix4x4.Identity, new System.Numerics.Vector2(1280, 720)).Any(line => line.Text == "基礎性能"), "default view is the card");
        var source = new StageSource(game, "試験", detail: () => true);
        var text = source.BuildOverlayText(System.Numerics.Matrix4x4.Identity, new System.Numerics.Vector2(1280, 720));
        Assert.IsTrue(text.Any(line => line.Text.Contains("体質: 試験", StringComparison.Ordinal)));
        Assert.IsTrue(text.Any(line => line.Text.Contains($"{game.Player.HeartCapacity:0.0} W", StringComparison.Ordinal)));
        Assert.AreEqual(10, source.BuildOverlayShapes(System.Numerics.Matrix4x4.Identity, new System.Numerics.Vector2(1280, 720)).Count);
    }

    [TestMethod]
    public void MassPanelShowsEveryPhysicalPart()
    {
        var red = CharacterRoster.All[0];
        using var game = new BoxingGame(seed: 1, corners: CharacterBout.For(red, CharacterRoster.All[1], 1));
        var source = new StageSource(game, "試験", () => true);
        var text = source.BuildOverlayText(System.Numerics.Matrix4x4.Identity, new System.Numerics.Vector2(1280, 720));
        foreach (var part in MiniRing.Diagnostics.BodySheet.Read(game.Player).Body.Parts)
        {
            Assert.IsTrue(text.Any(line => line.Text.Contains($"#{part.BodyId}", StringComparison.Ordinal)
                && line.Text.Contains($"{part.MassKg:0.00} kg", StringComparison.Ordinal)));
        }
    }

    [TestMethod]
    public void MassPanelNamesIdentifySidesAndEveryLegPair()
    {
        var red = CharacterRoster.All[0];
        var build = BodyBuild.ForPlan(MiniRing.Body.BodyPlan.Quadruped) with { ExtraLegPairs = 2 };
        using var game = new BoxingGame(seed: 1, corners: CharacterBout.For(red with { Build = build }, CharacterRoster.All[1], 1));
        var source = new StageSource(game, "試験", () => true);
        var text = source.BuildOverlayText(System.Numerics.Matrix4x4.Identity, new System.Numerics.Vector2(1280, 1500));
        var labels = game.Player.PartLabels();
        Assert.AreEqual("左上腕", labels[game.Player.Parts.RightUpperArm]);
        Assert.AreEqual("右上腕", labels[game.Player.Parts.LeftUpperArm]);
        Assert.AreEqual("前左腿", labels[game.Player.Parts.RightThigh]);
        Assert.AreEqual("前右腿", labels[game.Player.Parts.LeftThigh]);
        Assert.AreEqual("後左腿", labels[game.Player.RearLegBodies(0).Thigh]);
        if (game.Player.Parts.Abdomen is int abdomen) { Assert.AreEqual("腹", labels[abdomen]); }
        Assert.AreEqual(game.Player.AllParts.Count, labels.Count);
        Assert.AreEqual(labels.Count, labels.Values.Distinct().Count());
        foreach (var label in new[] { "左上腕", "右上腕", "前左腿", "前右腿", "後左腿", "後右腿", "中1左腿", "中1右腿", "中2左腿", "中2右腿" })
        {
            Assert.IsTrue(text.Any(line => line.Text.Contains(label, StringComparison.Ordinal)), label);
        }
    }
    [TestMethod]
    public void MassPanelPagesKeepPartsWithinTheWindow()
    {
        var red = CharacterRoster.All[0];
        using var game = new BoxingGame(seed: 1, corners: CharacterBout.For(red, CharacterRoster.All[1], 1));
        var page = 0;
        var source = new StageSource(game, "試験", () => true, () => page);
        var shown = new List<string>();
        var rows = (int)((165f - 95f) / 23f);
        var pages = (game.Player.AllParts.Count + rows * 2 - 1) / (rows * 2);
        for (page = 0; page < pages; page++)
        {
            var lines = source.BuildOverlayText(System.Numerics.Matrix4x4.Identity, new System.Numerics.Vector2(1280, 165)).Skip(1).ToArray();
            Assert.IsTrue(lines.All(line => line.ScreenPosPixels.X >= 935 && line.ScreenPosPixels.X < 1280 && line.ScreenPosPixels.Y + line.PixelHeight <= 165));
            shown.AddRange(lines.Select(line => line.Text));
        }
        foreach (var id in game.Player.AllParts)
        {
            Assert.AreEqual(1, shown.Count(line => line.Contains($"#{id} ", StringComparison.Ordinal)));
        }
    }

    private static StudioReply Ok(StudioRequest r) => new(true, r.Cmd);

    [TestMethod]
    public void LinkRejectsWrongTokenAndMalformedRequests()
    {
        var good = JsonSerializer.Serialize(new StudioRequest("secret", "ping"));
        Assert.IsTrue(StudioLink.Dispatch(good, "secret", Ok).Ok);
        var bad = JsonSerializer.Serialize(new StudioRequest("other", "ping"));
        Assert.IsFalse(StudioLink.Dispatch(bad, "secret", Ok).Ok);
        Assert.IsFalse(StudioLink.Dispatch("{not json", "secret", Ok).Ok);
        Assert.IsFalse(StudioLink.Dispatch(null, "secret", Ok).Ok);
        Assert.IsFalse(StudioLink.Dispatch(JsonSerializer.Serialize(new StudioRequest("", "ping")), "secret", Ok).Ok);
    }

    [TestMethod]
    public async Task PipeServesOnlyTheRightTokenOverARealPipe()
    {
        var session = StudioSession.Create();
        using var link = new StudioLink(session, Ok);
        link.Start();
        static async Task<StudioReply?> Call(StudioSession s, string token)
        {
            await using var pipe = new System.IO.Pipes.NamedPipeClientStream(".", s.Pipe, System.IO.Pipes.PipeDirection.InOut, System.IO.Pipes.PipeOptions.CurrentUserOnly);
            await pipe.ConnectAsync(5000);
            var bytes = System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new StudioRequest(token, "status")) + "\n");
            await pipe.WriteAsync(bytes);
            await pipe.FlushAsync();
            using var reader = new StreamReader(pipe);
            return JsonSerializer.Deserialize<StudioReply>((await reader.ReadLineAsync())!);
        }
        Assert.IsFalse((await Call(session, "wrong"))!.Ok);
        Assert.IsTrue((await Call(session, session.Token))!.Ok);
    }

    [TestMethod]
    public void OnlyTheChangedPartsAreSelected()
    {
        var f = CharacterRoster.All[0];
        Assert.AreEqual(ChangedPart.None, ChangedParts.Compare(f, f));
        Assert.AreEqual(ChangedPart.Whole, ChangedParts.Compare(f, f with { Build = f.Build with { Height = f.Build.Height * 1.1f } }));
        Assert.AreEqual(ChangedPart.Arms, ChangedParts.Compare(f, f with { Build = f.Build with { Arms = f.Build.Arms * 1.1f } }));
        Assert.AreEqual(ChangedPart.Legs, ChangedParts.Compare(f, f with { Build = f.Build with { Legs = f.Build.Legs * 1.1f } }));
        var otherPlan = BodyBuild.ForPlan(f.Build.Plan == MiniRing.Body.BodyPlan.Humanoid ? MiniRing.Body.BodyPlan.Quadruped : MiniRing.Body.BodyPlan.Humanoid);
        Assert.IsTrue(ChangedParts.Compare(f, f with { Build = otherPlan }).HasFlag(ChangedPart.Legs));
        var four = BodyBuild.ForPlan(MiniRing.Body.BodyPlan.Quadruped);
        Assert.AreEqual(ChangedPart.Legs, ChangedParts.Compare(f with { Build = four }, f with { Build = four with { ExtraLegPairs = 1 } }));
        Assert.AreEqual(ChangedPart.Arms | ChangedPart.Legs, ChangedParts.Compare(f, f with { Build = f.Build with { Arms = f.Build.Arms * 1.1f, Legs = f.Build.Legs * 1.1f } }));
        Assert.AreEqual(ChangedPart.None, ChangedParts.Compare(null, f));
        // 教育だけの違いは光らせない（体の寸法ではない）
        Assert.AreEqual(ChangedPart.None, ChangedParts.Compare(f, f with { Tagline = "x" }));
    }

    [TestMethod]
    public void OutlineIsEmptyWithoutChangeOrAfterFade()
    {
        static System.Numerics.Vector3 Same(System.Numerics.Vector3 v) => v;
        var o = new System.Numerics.Vector3(0, 1, 0);
        var h = new System.Numerics.Vector3(0, 1.7f, 0);
        Assert.AreEqual(0, ChangedParts.Outline(ChangedPart.None, o, h, 0f, 1f, Same).Count);
        Assert.AreEqual(0, ChangedParts.Outline(ChangedPart.Whole, o, h, 0f, 0f, Same).Count);
        Assert.AreEqual(12, ChangedParts.Outline(ChangedPart.Whole, o, h, 0f, 1f, Same).Count);
        Assert.AreEqual(24, ChangedParts.Outline(ChangedPart.Whole | ChangedPart.Arms, o, h, 0f, 1f, Same).Count);
    }

    [TestMethod]
    public void LoaderReportsBrokenPackagesWithoutThrowing()
    {
        var root = Path.Combine(Path.GetTempPath(), "vgv-studio-load-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "broken"));
        try
        {
            File.WriteAllText(Path.Combine(root, "broken", FighterPackage.ManifestName), "{ this is not json");
            var (fighter, error) = FighterLoader.Load(root, "broken");
            Assert.IsNull(fighter);
            Assert.IsFalse(string.IsNullOrEmpty(error));
            Assert.IsNull(FighterLoader.Load(root, "../x").Fighter);
            Assert.IsNull(FighterLoader.Load(root, "nobody").Fighter);
            Assert.IsNotNull(FighterLoader.Load(root, CharacterRoster.All[0].Id).Fighter); // 組み込みは名前で引ける
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [TestMethod]
    public async Task WatcherDebouncesBurstsAndSurvivesCallbackFailure()
    {
        var dir = Path.Combine(Path.GetTempPath(), "vgv-studio-watch-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var calls = 0;
        try
        {
            using var watcher = new FighterWatcher(() => { Interlocked.Increment(ref calls); throw new InvalidOperationException("boom"); });
            watcher.Watch(dir);
            for (var i = 0; i < 5; i++) { File.WriteAllText(Path.Combine(dir, "fighter.json"), "{" + i + "}"); await Task.Delay(20); }
            await Task.Delay(1000);
            Assert.IsTrue(calls is >= 1 and <= 2, $"debounced calls: {calls}");
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [TestMethod]
    public void ActivityLogKeepsEightNewestFirst()
    {
        var log = new ActivityLog();
        for (var i = 0; i < 12; i++) { log.Add("line " + i, i); }
        Assert.AreEqual(ActivityLog.MaxLines, log.Lines.Count);
        Assert.AreEqual("line 11", log.Lines[0]);
        Assert.AreEqual("line 4", log.Lines[^1]);
    }
}
