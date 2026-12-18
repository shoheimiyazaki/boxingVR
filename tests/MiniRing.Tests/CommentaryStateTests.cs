using System.Text.Json;
using MiniRing.Audio;
using MiniRing.Bots;
using MiniRing.Commentary;

namespace MiniRing.Tests;

/// <summary>
/// 実況の状態（<see cref="CommentaryState"/>、オフラインの実況の入力と学習のデータ）: 席ごとに見える物が分かれ、未来と前に聞いた分を含まず、
/// 書き出した記録（*.telemetry.json）の形を読める。docs/plans/OFFLINE_COMMENTARY_PLAN.md §3.1。
/// </summary>
[TestClass]
public sealed class CommentaryStateTests
{
    private static TelemetryPose Pose(float consciousness) => new([10, 0, 170], [30, 10, 160], [25, -10, 160], 100, 5, 0, 0, 120, 80, consciousness, false, null, null);

    private static CommentarySource Source()
    {
        var events = new List<BroadcastEvent>
        {
            new(0f, Broadcast.Announcer, "round_start", "", "第1ラウンド開始", false),
            new(2f, Broadcast.Announcer, "hit", "赤", "赤の左が、青のあごに入った", false),
            new(2f, Broadcast.Analyst, "tired", "青", "青はスタミナが尽きかけている", false),
            new(3f, Broadcast.Announcer, "knockdown", "青", "青、ダウン", false),
            new(6f, Broadcast.Announcer, "get_up", "青", "青が立ち上がった（カウント 2）", false),
            new(9f, Broadcast.Announcer, "round_end", "", "第1ラウンド終了", false),
        };
        var hit = new TelemetryHit(2f, "赤", "ジャブ", "左拳", "青", "あご", "あご", 7.5f, 3.2f, 40f, 15f,
            new Dictionary<string, int> { ["あごの皮膚"] = 4, ["頭の脳"] = 2 },
            new TelemetryVictim(70f, 35f, new Dictionary<string, int> { ["あごの皮膚"] = 4, ["頭の脳"] = 2 }, new Dictionary<string, float> { ["肝臓"] = 12f }));
        var samples = Enumerable.Range(0, 60).Select(i => new TelemetrySample(i * 0.168f, Pose(90f), Pose(40f))).ToList();
        var telemetry = new TelemetryLog("cm", "赤", "青", samples, [hit], [new TelemetryBreak(2f, "骨折", "青", "左前腕")]);
        return new CommentarySource("赤", "青", events, telemetry);
    }

    [TestMethod]
    public void Announcer_SeesOnlyWhatIsVisibleFromOutside()
    {
        var state = CommentaryState.At(Source(), 4f, -1f, CommentaryState.Announcer);

        Assert.IsFalse(state.Events.Any(e => e.For == Broadcast.Analyst), "解説だけの出来事は実況に届かない");
        var hit = state.Hits.Single();
        Assert.IsNull(hit.Momentum, "運動量は解説だけ");
        Assert.IsNull(hit.Energy, "エネルギーは解説だけ");
        Assert.IsNull(hit.VictimConsciousness, "意識は解説だけ");
        Assert.IsNull(hit.Bruise, "臓器の打撲は解説だけ");
        Assert.IsNull(hit.VictimStamina, "当たりのスタミナは解説だけ（姿勢では両方に見える）");
        Assert.AreEqual("あごの皮膚", hit.Carved.Keys.Single(), "外から見えない脳の削れは実況に届かない");
        Assert.AreEqual("あごの皮膚", state.Blue.Lost.Keys.Single());
        Assert.AreEqual(CommentaryState.HiddenConsciousness, state.Blue.Now!.Consciousness, "姿勢の意識も隠す（0 % と見分けられる値で）");
    }

    [TestMethod]
    public void Commentator_SeesTheInsideOfTheBody()
    {
        var state = CommentaryState.At(Source(), 4f, -1f, CommentaryState.Commentator);

        Assert.IsTrue(state.Events.Any(e => e.Type == "tired"), "解説だけの出来事が届く");
        var hit = state.Hits.Single();
        Assert.AreEqual(3.2f, hit.Momentum);
        Assert.AreEqual(35f, hit.VictimConsciousness);
        Assert.IsTrue(hit.Carved.ContainsKey("頭の脳"));
        Assert.AreEqual(40f, state.Blue.Now!.Consciousness);
    }

    [TestMethod]
    public void Events_LeaveOutInterpretationsAndStrengthWordsLikeTheLlmBroadcast()
    {
        var source = Source() with
        {
            Events = [.. Source().Events,
                new(4f, Broadcast.Announcer, "fracture", "青", "赤の強烈な右で、青の左前腕が折れた", false),
                new(4f, Broadcast.Analyst, "knockdown", "青", "あごへの一撃で意識が飛んだ", false),
                new(4f, Broadcast.Analyst, "tired", "青", "青はスタミナが尽きかけている", false)],
        };

        var state = CommentaryState.At(source, 5f, 3.5f, CommentaryState.Commentator);

        Assert.IsFalse(state.Events.Any(e => e.For == Broadcast.Analyst && e.Type is "knockdown" or "effect"), "体の中を言い切った解釈の文は渡さない（生の記録がある）");
        Assert.AreEqual("赤の右で、青の左前腕が折れた", state.Events.Single(e => e.Type == "fracture").Text, "強さの形容は外す");
        Assert.IsTrue(state.Events.Any(e => e.Type == "tired"), "解釈でない解説の出来事は残る");
    }

    [TestMethod]
    public void NewThings_AreOnlyThoseAfterTheLastQuestionAndNotInTheFuture()
    {
        var state = CommentaryState.At(Source(), 3.5f, 2f, CommentaryState.Commentator);

        Assert.IsTrue(state.Events.All(e => e.T > 2f && e.T <= 3.5f), "前に聞いた時刻（2 秒）まで・この先（3.5 秒より後）の出来事は入らない");
        Assert.AreEqual("knockdown", state.Events.Single().Type);
        Assert.IsEmpty(state.Hits, "2 秒の当たりは前に聞いたときに届いている");
        Assert.IsEmpty(state.Breaks);
        Assert.IsTrue(state.Red.Now!.Head.Length == 3 && state.Red.SecondAgo is not null, "今と 1 秒前の姿勢");
    }

    [TestMethod]
    public void PhaseAndDown_FollowTheRoundAndTheFall()
    {
        var source = Source();
        Assert.AreEqual("prefight", CommentaryState.At(source, -0.5f, -1f, CommentaryState.Announcer).Phase);

        var down = CommentaryState.At(source, 4f, -1f, CommentaryState.Announcer);
        Assert.AreEqual("round", down.Phase);
        Assert.AreEqual(1, down.Round);
        Assert.AreEqual("blue", down.Down.Single());
        Assert.AreEqual(1, down.HitsLast3s);

        var up = CommentaryState.At(source, 7f, -1f, CommentaryState.Announcer);
        Assert.IsEmpty(up.Down, "立ったら倒れている選手はいない");
        Assert.AreEqual(0, up.HitsLast3s, "3 秒より前の打撃は数えない");
        Assert.AreEqual("break", CommentaryState.At(source, 9.5f, -1f, CommentaryState.Announcer).Phase);
    }

    [TestMethod]
    public void Seat_MustBeAnnouncerOrCommentator()
        => Assert.ThrowsExactly<ArgumentException>(() => CommentaryState.At(Source(), 1f, -1f, "referee"));

    [TestMethod]
    public void TelemetryFile_IsReadBackInTheFormatTheLlmBroadcastReads()
    {
        // run.js が読む形（小文字始まりの名前）。
        const string json = """
            {"units":"cm","red":"赤","blue":"青",
             "samples":[{"t":0.17,"red":{"head":[1,2,3],"leftFist":[4,5,6],"rightFist":[7,8,9],"pelvisHeight":100,"leanForward":5,"leanLeft":0,"facing":-2,"distance":120,"stamina":90,"consciousness":100,"down":false,"technique":"ジャブ","defense":null},
                         "blue":{"head":[1,2,3],"leftFist":[4,5,6],"rightFist":[7,8,9],"pelvisHeight":98,"leanForward":0,"leanLeft":0,"facing":0,"distance":120,"stamina":80,"consciousness":60,"down":true,"technique":null,"defense":"ガード"}}],
             "hits":[{"t":0.2,"attacker":"赤","technique":null,"limb":"左拳","victim":"青","region":"あご","zone":"あご","speed":7.5,"momentum":3.2,"energy":null,"damage":12,"carved":null,
                      "victimAfter":{"stamina":80,"consciousness":60,"lostTotal":{"あごの皮膚":3},"bruise":null}}],
             "breaks":[{"t":0.3,"kind":"切断","who":"青","part":"左前腕"}]}
            """;
        var path = Path.Combine(Path.GetTempPath(), $"commentary-{Guid.NewGuid():N}.telemetry.json");
        try
        {
            File.WriteAllText(path, json);
            var log = CommentaryTelemetry.Read(path);

            Assert.AreEqual("ジャブ", log.Samples.Single().Red.Technique);
            Assert.IsTrue(log.Samples.Single().Blue.Down);
            Assert.IsNull(log.Hits.Single().Energy);
            Assert.AreEqual(3, log.Hits.Single().VictimAfter.LostTotal!["あごの皮膚"]);
            Assert.AreEqual("切断", log.Breaks.Single().Kind);
        }
        finally
        {
            File.Delete(path);
        }
    }
}

/// <summary>
/// 実行時（試合の中の <see cref="Broadcast"/> と <see cref="CommentaryTelemetry"/>）から作った状態と、書き出したファイルから作った状態（学習のデータ）が同じ。
/// 同じでなければ、学習した実況が実行時に違う入力を受ける。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class CommentaryStateLiveTests
{
    [TestMethod]
    public void StateFromTheLiveMatch_EqualsStateFromTheWrittenFiles()
    {
        var broadcast = new Broadcast("赤", "青", "slugger", "jabber");
        var telemetry = new CommentaryTelemetry("赤", "青", 175, 180);
        using var game = new BoxingGame(seed: 3, corners: new BoxingCorners("slugger", s => BotCatalog.Create("slugger", s), s => BotCatalog.Create("jabber", s)), rules: MatchRules.Tv);
        const float dt = 1f / 60f;
        var step = 0;
        for (var t = 0f; t < 20f; t += dt, step++)
        {
            game.Step(default, dt);
            broadcast.Observe(game, t, step);
            telemetry.Observe(game, t, t, (null, null), (null, null));
        }

        var directory = Path.Combine(Path.GetTempPath(), $"commentary-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var events = Path.Combine(directory, "b1.events.json");
            var tele = Path.Combine(directory, "b1.telemetry.json");
            broadcast.WriteEvents(events);
            telemetry.Write(tele);
            var live = new CommentarySource(broadcast.RedName, broadcast.BlueName, broadcast.Events, telemetry.Log);
            var file = CommentarySource.Read(events, tele);

            var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
            var anyHits = false;
            foreach (var seat in new[] { CommentaryState.Announcer, CommentaryState.Commentator })
            {
                foreach (var at in new[] { 5f, 10f, 15f, 19.9f })
                {
                    var fromLive = CommentaryState.At(live, at, at - 5f, seat);
                    anyHits |= fromLive.Hits.Count > 0;
                    Assert.AreEqual(JsonSerializer.Serialize(fromLive, options), JsonSerializer.Serialize(CommentaryState.At(file, at, at - 5f, seat), options), $"{seat} の {at} 秒");
                }
            }

            Assert.IsTrue(anyHits, "当たりのある状態で比べている");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
