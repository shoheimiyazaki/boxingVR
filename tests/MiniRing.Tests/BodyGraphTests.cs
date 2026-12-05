using MiniRing.Bots;
using MiniRing.Body;
using MiniRing.Characters;

namespace MiniRing.Tests;

/// <summary>
/// 体のグラフ（L2、PHYSICS_FOUNDATION_PLAN §3.1・段 2 の S2-1）の確かめ。名簿の全員（人型・四足・多肢・欠損のある体）を同じ検査で通す（M6: テストの中に体の種類の if が無い）。
/// 検査は物理の不変量だけで、測った値の写しは持たない。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class BodyGraphTests
{
    private static BoxingGame Create(string id)
    {
        var c = CharacterRoster.Get(id);
        return new BoxingGame(null, seed: 1, corners: BotCatalog.Corners("boxer") with
        {
            PlayerBody = c.Build, PlayerWear = c.Wear, PlayerLook = c.Look, PlayerFaceSpec = c.Face, ExternalBlue = true, Referee = false,
        });
    }

    public static IEnumerable<object[]> Everyone() => CharacterRoster.All.Select(c => new object[] { c.Id });

    /// <summary>グラフは 1 つの木で、質量の合計は体の質量と同じ、根は質量が最も大きい部位、末端がある。</summary>
    [TestMethod]
    [DynamicData(nameof(Everyone))]
    public void EveryBodyIsOneTreeWhoseMassIsTheBodysMass(string id)
    {
        using var game = Create(id);
        var graph = BodyGraph.From(game.Player);

        Assert.AreEqual(game.Player.AllParts.Count, graph.Parts.Count, "全部位がグラフに入る");
        Assert.AreEqual(0, graph.UnreachedParts, "どの部位も根からたどり着ける");
        Assert.IsTrue(graph.IsTree, $"{id}: 接続が木（輪が無い）");
        Assert.AreEqual(game.Player.TotalMass, graph.TotalMass, 1e-3f * game.Player.TotalMass, "部位の質量の合計 = 体の質量");
        Assert.AreEqual(graph.Parts.Max(p => p.Mass), graph.Part(graph.Root).Mass, "根 = 質量最大の部位");
        Assert.IsGreaterThanOrEqualTo(1, graph.Leaves.Count, "末端がある");
        Assert.IsTrue(graph.Parts.All(p => p.Mass > 0f && p.InertiaDiagonal.X > 0f && p.InertiaDiagonal.Y > 0f && p.InertiaDiagonal.Z > 0f), "質量・慣性が正");
    }

    /// <summary>同じ体を 2 回作ると指紋が同じ（決定的）。違う体（人型と四足）は指紋が違う（指紋が体の差を見ている）。</summary>
    [TestMethod]
    public void TheSignatureIsDeterministicAndSeesTheBody()
    {
        string Sign(string id)
        {
            using var game = Create(id);
            return BodyGraph.From(game.Player).Signature();
        }

        var ids = CharacterRoster.All.Select(c => c.Id).ToArray();
        Assert.IsGreaterThanOrEqualTo(2, ids.Length);
        Assert.AreEqual(Sign(ids[0]), Sign(ids[0]));
        var distinctPartCounts = ids.Select(id => { using var g = Create(id); return BodyGraph.From(g.Player).Parts.Count; }).Distinct().Count();
        var distinctSigns = ids.Select(Sign).Distinct().Count();
        Assert.IsGreaterThanOrEqualTo(distinctPartCounts, distinctSigns, "部位の数が違う体どうしは指紋も違う");
    }
}
