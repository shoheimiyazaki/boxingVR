using System.Numerics;
using System.Text.Json.Nodes;
using MiniRing.Studio;
using MiniRing.Characters;
using MiniRing.FighterKit;

namespace MiniRing.Tests;

[TestClass]
public sealed class StudioChecksTests
{
    private static readonly string[] Expected = ["bout", "techniques", "self-weapon", "determinism", "drill-attack", "drill-guard"];

    [TestMethod]
    public void RowsKeepOrderColorsAndHitAreas()
    {
        var steps = JsonNode.Parse("""[{"name":"bout","status":"ok","scene":{"type":"spar","red":"akira","blue":"jin","seed":1,"seconds":4}},{"name":"techniques","status":"warn","scene":{"type":"spar","red":"akira","blue":"jin","seed":1,"seconds":4}},{"name":"self-weapon","status":"fail","scene":{"type":"spar","red":"akira","blue":"jin","seed":1,"seconds":4}},{"name":"determinism","status":"skip"}]""")!.AsArray();
        var rows = CheckList.Rows(steps);
        CollectionAssert.AreEqual(Expected, rows.Select(r => r.Name).ToArray());
        Assert.AreEqual(CheckColor.Green, rows[0].Color);
        Assert.AreEqual(CheckColor.Yellow, rows[1].Color);
        Assert.AreEqual(CheckColor.Red, rows[2].Color);
        Assert.AreEqual(CheckColor.Gray, rows[3].Color);
        var screen = new Vector2(1200, 800);
        for (int i = 0; i < rows.Count; i++) { Assert.AreEqual(i, CheckList.HitTest(CheckList.Layout(screen, i).Center, screen)); }
        Assert.AreEqual(-1, CheckList.HitTest(Vector2.Zero, screen));
    }
    [TestMethod]
    public void CheckScenesRoundTripThroughWindowRequests()
    {
        string[] scenes = [
            """{"type":"spar","red":"akira","blue":"jin","seed":3,"seconds":1}""",
            """{"type":"spar","red":"akira","blue":"dummy","dummy":"guard","seed":3,"seconds":1}""",
            """{"type":"drill-attack","fighter":"akira","seed":3,"seconds":4}""",
            """{"type":"drill-guard","fighter":"akira","seed":3,"seconds":4}"""
        ];
        using var studio = new StudioGame(Path.GetTempPath(), new ActivityLog(), "akira");
        foreach (var json in scenes)
        {
            var scene = JsonNode.Parse(json)!.AsObject();
            var request = new StudioRequest("secret", "play_scene", Text: scene.ToJsonString());
            var encoded = System.Text.Json.JsonSerializer.Serialize(request);
            var reply = StudioLink.Dispatch(encoded, "secret", r =>
            {
                studio.PlayCheckScene(JsonNode.Parse(r.Text!)!.AsObject());
                return new StudioReply(true);
            });
            Assert.IsTrue(reply.Ok, reply.Error);
            Assert.AreEqual((string?)scene["type"], studio.Scene);
            studio.Step(default, 0);
            Assert.IsNotNull(studio.SceneGame, json);
        }
        studio.Play("akira", "1", 2, 1);
        studio.Step(default, 0);
        Assert.IsNotNull(studio.SceneGame?.Bag);
    }
    [TestMethod]
    public void SparPlaybackUsesTheCheckStepCountAndSeed()
    {
        var red = CharacterRoster.Get("akira");
        var blue = CharacterRoster.Get("jin");
        var expected = KitBout.Spar(red, blue, 3, 1f, null).Checksum;
        var game = new BoxingGame(seed: 3, corners: CharacterBout.For(red, blue, 3));
        using var source = new StageSource(game, sceneSeconds: 1f, sceneDt: 1f / 60f);
        for (var i = 0; i < 248; i++) { source.Step(default, 1f / 240f); }
        Assert.IsTrue(source.SceneFinished);
        Assert.AreEqual(expected, game.StateChecksum());
    }

    [TestMethod]
    public void PlaySceneReportsDisabledWindow()
    {
        var before = StudioClient.Mode;
        try
        {
            StudioClient.Mode = StudioMode.Never;
            using var json = System.Text.Json.JsonDocument.Parse("""{"type":"spar"}""");
            var result = FighterMcpStudioTools.PlayScene(json.RootElement);
            Assert.IsTrue(result.IsError == true);
        }
        finally { StudioClient.Mode = before; }
    }
}
