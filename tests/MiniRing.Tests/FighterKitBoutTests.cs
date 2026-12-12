using System.Text.Json.Nodes;
using MiniRing.FighterKit;

namespace MiniRing.Tests;

/// <summary>
/// ファイターキットの試合を回すコマンド（check・bout・debug）: 作ったばかりのパッケージが合格する・同じ種の試合は同じ答え・名簿のリーグと同じ組み立て・
/// 調べ道具がファイルを書く。どれも物理の試合を回すので slow。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class FighterKitBoutTests
{
    private string _root = "";

    [TestInitialize]
    public void Setup()
    {
        _root = Path.Combine(Path.GetTempPath(), "vgv_kitbout_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [TestMethod]
    public void Check_FreshPackage_Passes_AndWritesReportIntoCard()
    {
        Assert.AreEqual(ExitCodes.Ok, FighterKitTests.Kit(_root, "new", "kit-check", "--from", "akira").Code);

        var (code, json) = FighterKitTests.Kit(_root, "check", "kit-check", "--quick");

        Assert.AreEqual(ExitCodes.Ok, code, json.ToJsonString());
        var steps = json["result"]!["steps"]!.AsArray().ToDictionary(s => (string)s!["name"]!, s => (string)s!["status"]!);
        Assert.AreEqual("ok", steps["schema"]);
        Assert.AreEqual("ok", steps["load"]);
        Assert.AreEqual("ok", steps["stand"]);
        Assert.AreEqual("ok", steps["bout"]);
        Assert.AreEqual("ok", steps["determinism"]);
        Assert.AreEqual("skip", steps["cards"]);
        Assert.IsTrue(File.Exists(Path.Combine(_root, "kit-check", "card", "check.json")));
        Assert.IsTrue(File.Exists(Path.Combine(_root, "kit-check", "card", "check.md")));
        // 報告は card/（ハッシュの外）なので、確かめてもパッケージの中身のハッシュは変わらない
        Assert.AreEqual((string?)json["result"]!["fighter"]!["hash"], MiniRing.Characters.FighterPackage.ReadDirectory(Path.Combine(_root, "kit-check")).Hash);
    }

    [TestMethod]
    public void Bout_SameSeed_SameAnswer_AndSameAsTheRosterLeague()
    {
        Assert.AreEqual(ExitCodes.Ok, FighterKitTests.Kit(_root, "new", "kit-bout", "--from", "akira").Code);

        var first = FighterKitTests.Kit(_root, "bout", "--red", "kit-bout", "--blue", "jin", "--seconds", "4", "--seed", "3");
        var second = FighterKitTests.Kit(_root, "bout", "--red", "kit-bout", "--blue", "jin", "--seconds", "4", "--seed", "3");

        Assert.AreEqual(ExitCodes.Ok, first.Code);
        Assert.IsTrue(JsonNode.DeepEquals(first.Json["result"], second.Json["result"]), "同じ種・同じパッケージなら同じ答え（時計の値を入れない）");

        // 組み立ては名簿のリーグ（Arena の rosterleague）と同じ 1 か所: 組み込み同士なら同じ試合
        var kit = KitBout.Run(MiniRing.Characters.CharacterRoster.Get("akira"), MiniRing.Characters.CharacterRoster.Get("jin"), 3, 4f);
        var league = Arena.RosterLeague.RunBout(MiniRing.Characters.CharacterRoster.Get("akira"), MiniRing.Characters.CharacterRoster.Get("jin"), 3, 4f, referee: true);
        Assert.AreEqual(league.RedTally.HitsDealt, kit.Red.Hits);
        Assert.AreEqual(league.BlueTally.HitsDealt, kit.Blue.Hits);
        Assert.AreEqual(league.RedTally.DamageDealt, kit.Red.Damage, 1e-4f);
        Assert.AreEqual(league.Winner, kit.Winner);
    }

    [TestMethod]
    public void BoutReplay_PlaysBackBitIdentically_WithoutTheUserPackage()
    {
        // 教科書を替え、相手ごとの教育も持つ自分のパッケージ（記録は解決済みの値を持つので、消してから再生できる）
        Assert.AreEqual(ExitCodes.Ok, FighterKitTests.Kit(_root, "new", "kit-rec", "--from", "akira", "--textbook", "jujutsu").Code);
        var replay = Path.Combine(_root, "out", "kit-rec.mrrep");
        var (code, json) = FighterKitTests.Kit(_root, "bout", "--red", "kit-rec", "--blue", "jin", "--seconds", "4", "--seed", "2", "--replay", replay);
        Assert.AreEqual(ExitCodes.Ok, code, json.ToJsonString());
        var plain = FighterKitTests.Kit(_root, "bout", "--red", "kit-rec", "--blue", "jin", "--seconds", "4", "--seed", "2");
        Assert.AreEqual((string?)plain.Json["result"]!["bout"]!["checksum"], (string?)json["result"]!["bout"]!["checksum"], "記録しても試合は変わらない");

        Directory.Delete(Path.Combine(_root, "kit-rec"), recursive: true);
        var (verifyCode, verify) = FighterKitTests.Kit(_root, "replay", replay);

        Assert.AreEqual(ExitCodes.Ok, verifyCode, verify.ToJsonString());
        Assert.IsTrue((bool)verify["result"]!["reproduced"]!);
        Assert.AreEqual(4, (int)verify["result"]!["checksumsMatched"]!);
        Assert.AreEqual("kit-rec", (string?)verify["result"]!["packages"]![0]!["id"]);
    }

    [TestMethod]
    public void Debug_BotTraceAndHitLog_WriteFiles()
    {
        var prefix = Path.Combine(_root, "dbg", "x");

        var (traceCode, trace) = FighterKitTests.Kit(_root, "debug", "bottrace", "--red", "akira", "--blue", "andre-bishop", "--seconds", "3", "--out", prefix);
        var (hitCode, hits) = FighterKitTests.Kit(_root, "debug", "hitlog", "--red", "akira", "--blue", "andre-bishop", "--seconds", "3", "--out", prefix);

        Assert.AreEqual(ExitCodes.Ok, traceCode, trace.ToJsonString());
        Assert.IsTrue((int)trace["result"]!["steps"]! > 0, "拳のボットの判断が毎歩記録される");
        Assert.IsTrue(File.Exists(prefix + ".bottrace.jsonl"));
        Assert.AreEqual(ExitCodes.Ok, hitCode, hits.ToJsonString());
        Assert.IsTrue(File.Exists(prefix + ".hits.csv"));
        Assert.IsTrue(File.Exists(prefix + ".hits.txt"));
    }
}
