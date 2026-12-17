using System.Text.Json.Nodes;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>
/// パッケージの脳（mind/*.luau）で試合をする（docs/plans/LUAU_BRAIN_PLAN.md）: rules に任せる脳は脳なしと同じ試合、
/// strike で技を選ぶ脳は違う試合、rand() は種で決まる、知らない技は理由つきで止まる。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class LuauBrainPackageTests
{
    private const float Seconds = 6f;

    private static string _root = "";

    [ClassInitialize]
    public static void Setup(TestContext _) => _root = Directory.CreateTempSubdirectory("vgv_brain_").FullName;

    [ClassCleanup]
    public static void Cleanup() => Directory.Delete(_root, recursive: true);

    /// <summary>jin のパッケージを別の id で写し、脳のスクリプトを足す。</summary>
    private static FighterCharacter Jin(string id, string? script) => Copy("jin", id, script);

    /// <summary>名簿のパッケージを別の id で写し、脳のスクリプトを足す。</summary>
    private static FighterCharacter Copy(string source, string id, string? script)
    {
        var from = Path.Combine(AppContext.BaseDirectory, "Characters", "roster", source);
        if (!Directory.Exists(from))
        {
            from = Path.Combine(RepoRoot(), "games", "MiniRing", "Characters", "roster", source);
        }

        var to = Path.Combine(_root, id);
        foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }

        var manifestPath = Path.Combine(to, FighterPackage.ManifestName);
        var manifest = JsonNode.Parse(File.ReadAllText(manifestPath))!.AsObject();
        manifest["id"] = id;
        if (script is not null)
        {
            Directory.CreateDirectory(Path.Combine(to, "mind"));
            File.WriteAllText(Path.Combine(to, "mind", "brain.luau"), script);
            manifest["mind"] = new JsonObject { ["scripts"] = new JsonArray("mind/brain.luau") };
        }

        File.WriteAllText(manifestPath, manifest.ToJsonString());
        return CharacterRoster.LoadFile(to);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("リポジトリの根が見つからない。");
    }

    private static ulong Bout(FighterCharacter red, FighterCharacter blue, int seed)
    {
        using var game = new BoxingGame(seed: seed, corners: CharacterBout.For(red, blue, seed));
        for (var t = 0f; t < Seconds; t += 1f / 240f)
        {
            game.Step(default, 1f / 240f);
        }

        return game.StateChecksum();
    }

    [TestMethod]
    public void ARulesBrain_PlaysTheSameBoutAsNoBrain()
    {
        var konrad = CharacterRoster.Get("konrad");
        var plain = Bout(Jin("jin-plain", null), konrad, 11);
        var rules = Bout(Jin("jin-rules", "return function(sense) return rules() end"), konrad, 11);
        Assert.AreEqual(plain, rules, "rules() は教科書と教育のボットにそのまま任せる");
    }

    [TestMethod]
    public void ABrainThatPicksItsTechnique_PlaysADifferentBout_AndTheSameOneTwice()
    {
        var konrad = CharacterRoster.Get("konrad");
        // 遠ければ突き、近ければ techniques の中から rand() で選ぶ（種で決まる）。
        const string Script = """
            return function(s)
              if s.distance > 1.6 then return strike("flow-tsuki") end
              return strike(techniques[1 + math.floor(rand() * #techniques)])
            end
            """;
        var brain = Jin("jin-picks", Script);
        var plain = Bout(Jin("jin-plain2", null), konrad, 12);
        var first = Bout(brain, konrad, 12);
        Assert.AreNotEqual(plain, first, "技を選ぶ脳は、教科書の選び方と違う試合になる");
        Assert.AreEqual(first, Bout(brain, konrad, 12), "rand() はボットの種から: 同じ種なら同じ試合（§1.6）");
    }

    [TestMethod]
    public void AnUnknownTechnique_StopsWithTheList()
    {
        var brain = Jin("jin-typo", "return function(s) return strike(\"flow-mne\") end");
        var e = Assert.ThrowsExactly<InvalidOperationException>(() => Bout(brain, CharacterRoster.Get("konrad"), 13));
        StringAssert.Contains(e.Message, "flow-men");
    }

    [TestMethod]
    public void AScriptThatDoesNotCompile_IsRefusedWhenThePackageLoads()
    {
        var e = Assert.ThrowsExactly<InvalidDataException>(() => Jin("jin-broken", "return function(s) return rules( end"));
        StringAssert.Contains(e.Message, "brain");
    }

    [TestMethod]
    public void ABoxerBrain_PicksItsCombos_AtItsOwnPace()
    {
        // 拳のボットの技 = 連打の表の名前。0.25 s ごとに考え、表の最後の連打だけを打つ。
        const string Script = """
            return {
              interval = 0.25,
              decide = function(s) return strike(techniques[#techniques]) end,
            }
            """;
        var opponent = CharacterRoster.Get("marcus");
        var brain = Copy("marcus", "marcus-brain", Script);
        var plain = Bout(Copy("marcus", "marcus-plain", null), opponent, 14);
        var first = Bout(brain, opponent, 14);
        Assert.AreNotEqual(plain, first, "連打を選ぶ脳は、教科書の選び方と違う試合になる");
        Assert.AreEqual(first, Bout(brain, opponent, 14), "拍子は試合の時間で数える: 同じ種なら同じ試合");
    }

    [TestMethod]
    public void ThePolicyBrain_PlaysDifferentBoutsOnDifferentSeeds_AndTheSameOnTheSameSeed()
    {
        // 連続の関数の見本（Brains/examples/policy.luau）: 毎回 rand() で引くので、種が違えば試合が分かれる（殿堂の関門で 40 種が 1 試合になった問題の逆）。
        var script = File.ReadAllText(Path.Combine(RepoRoot(), "games", "MiniRing", "Brains", "examples", "policy.luau"));
        var brain = Jin("jin-policy", script);
        var konrad = CharacterRoster.Get("konrad");
        var a = Bout(brain, konrad, 21);
        Assert.AreEqual(a, Bout(brain, konrad, 21), "同じ種なら同じ試合");
        Assert.AreNotEqual(a, Bout(brain, konrad, 22), "種が違えば違う試合");
    }
}
