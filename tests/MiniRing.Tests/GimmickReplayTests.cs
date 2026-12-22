using System.Text.Json;
using System.Text.Json.Nodes;
using MiniRing.Bots;
using MiniRing.Gimmicks;
using MiniRing.Replay;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>会場の仕掛けの記録（docs/plans/STAGE_GIMMICK_DESIGN.md §5）: 解決済みの値が往復する・版 26 までの形を読み替える・知らない物は断る。</summary>
[TestClass]
public sealed class GimmickReplayTests
{
    private static readonly JsonSerializerOptions Options = new() { IncludeFields = true };

    private static readonly string[] WithGimmicks = ["demolition", "press-factory", "station"];

    [TestMethod]
    public void ResolvedVenues_RoundTrip_WithThePackageMark()
    {
        foreach (var id in WithGimmicks)
        {
            var venue = VenueCatalog.Get(id);
            var json = JsonSerializer.Serialize(venue, Options);
            var back = JsonSerializer.Deserialize<Venue>(json, Options)!.Validated();
            Assert.AreEqual(venue, back, id);
            Assert.IsTrue(back.Gimmicks!.All(g => g.Use is not null && g.Hash == GimmickCatalog.Get(g.Use).Hash), "どのパッケージのどの版で撮ったかの印");
            Assert.IsFalse(json.Contains("\"With\"", StringComparison.Ordinal), "記録は差し替えでなく解決済みの値を持つ");
        }
    }

    /// <summary>版 26 の記録（種類ごとの欄を持つ会場）を今の版で読むと、同じ順・同じ値の並びになる。</summary>
    [TestMethod]
    public void OldRecordings_AreUpgraded_OnRead()
    {
        foreach (var id in WithGimmicks)
        {
            var venue = VenueCatalog.Get(id);
            var settings = JsonSerializer.Serialize(ReplayMatchSettings.From(BoxingCorners.Default with { Venue = venue }, null), Options);
            var old = JsonNode.Parse(settings)!.AsObject();
            old["Venue"] = OldShape(venue);
            var upgraded = ReplayFile.ReadSettings(old.ToJsonString(), 26)!.Venue!;
            Assert.IsTrue(venue.Gimmicks!.Select(g => (g.Kind, g.Spec)).SequenceEqual(upgraded.Gimmicks!.Select(g => (g.Kind, g.Spec))), $"{id}: 並びと値が同じ（剛体を足す順が変わらない）");
            Assert.AreEqual(venue.Collapse, upgraded.Collapse, id);
            _ = upgraded.Validated();
            Assert.AreEqual(venue, ReplayFile.ReadSettings(settings, ReplayFile.Version)!.Venue, "今の版の記録はそのまま");
        }
    }

    [TestMethod]
    public void UnknownKindsAndFields_AreRefused()
    {
        var json = JsonSerializer.Serialize(VenueCatalog.Get("press-factory"), Options);
        foreach (var (from, to) in new[] { ("\"Kind\":\"press\"", "\"Kind\":\"catapult\""), ("\"Stroke\":", "\"Strok\":") })
        {
            Assert.IsTrue(json.Contains(from, StringComparison.Ordinal));
            Assert.ThrowsExactly<ArgumentException>(() => JsonSerializer.Deserialize<Venue>(json.Replace(from, to, StringComparison.Ordinal), Options));
        }
    }

    /// <summary>前触れは種類に依らず同じ口へ出る: 置いた物の名前・部品の名前・長さ。</summary>
    [TestMethod]
    [TestCategory("slow")]
    public void EveryKindWarns_ThroughTheSameEvent()
    {
        foreach (var (id, seconds) in new[] { ("demolition", 14f), ("press-factory", 12f), ("station", 40f) })
        {
            var venue = VenueCatalog.Get(id);
            using var game = new BoxingGame(null, 1, BotCatalog.Corners("swarmer") with { Venue = venue });
            var cues = new List<GimmickCue>();
            game.GimmickWarned += cues.Add;
            for (var t = 0f; t < seconds; t += 1f / 60f)
            {
                game.Step(default, 1f / 60f);
            }

            Assert.IsNotEmpty(cues, id);
            Assert.IsTrue(cues.All(c => venue.Gimmicks!.Any(g => g.Name == c.Name && g.Kind == c.Kind) && c.Seconds > 0f), id);
        }
    }

    /// <summary>見た目（look.json）が名前で使う部品は、その種類の様子に出る（書き間違いは黙って描かれないので、ここで見つける）。</summary>
    [TestMethod]
    [TestCategory("slow")]
    public void Looks_NameOnlyPartsTheirKindShows()
    {
        foreach (var (id, seconds) in new[] { ("demolition", 1f), ("press-factory", 1f), ("station", 20f) })
        {
            using var game = new BoxingGame(null, 1, BotCatalog.Corners("swarmer") with { Venue = VenueCatalog.Get(id) });
            var shown = new Dictionary<string, HashSet<string>>();
            for (var t = 0f; t < seconds; t += 1f / 60f)
            {
                game.Step(default, 1f / 60f);
                foreach (var (view, _) in game.GimmickViews)
                {
                    (shown.TryGetValue(view.Name, out var parts) ? parts : shown[view.Name] = []).UnionWith(view.Parts.Select(p => p.Name));
                }
            }

            foreach (var (view, look) in game.GimmickViews)
            {
                // 旋回しない鉄球は旋回の軸を持たない（クレーンの腕を描かない）。
                CollectionAssert.IsSubsetOf(look.PartNames.Where(p => p != "axis").Distinct().ToArray(), shown[view.Name].ToArray(), $"{id} {view.Name}");
            }
        }
    }

    /// <summary>版 26 の形: 種類ごとの欄と、描画の値。</summary>
    private static JsonObject OldShape(Venue venue)
    {
        var node = JsonSerializer.SerializeToNode(venue, Options)!.AsObject();
        node.Remove("Gimmicks");
        node.Remove("Cues");
        node["Presses"] = Node(venue.Presses);
        node["Trains"] = Node(venue.Trains);
        node["Walls"] = Node(venue.Walls);
        node["Swings"] = Node(venue.Swings);
        node["Collapse"] = venue.Collapse is { } c
            ? new JsonObject { ["Loads"] = Node(c.Loads), ["FirstAt"] = c.FirstAt, ["Interval"] = c.Interval, ["Jitter"] = c.Jitter, ["Warn"] = Node(c.Warn) }
            : null;
        foreach (var item in new[] { node["Presses"], node["Trains"] }.OfType<JsonArray>().SelectMany(a => a))
        {
            item!["Color"] = new JsonArray(0.5f, 0.5f, 0.5f);
        }

        return node;
    }

    private static JsonNode? Node<T>(T? value) => value is null ? null : JsonSerializer.SerializeToNode(value, Options);
}
