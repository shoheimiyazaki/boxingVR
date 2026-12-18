using System.Numerics;
using MiniRing.Bots;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>
/// 段 S1（docs/plans/STAGES_PLAN.md §2）の、物理を回さない速い部分: 床の材質（直列のばねの体の受け持ち）・会場のファイルの検査・足の下の面の危なさ（<see cref="Terrain"/>）・
/// ボットの地形の読み（<see cref="TerrainRead"/>）。物理の不変量（順序・単調）で確かめる。試合と落下は <see cref="StageBuildingTests"/>。
/// </summary>
[TestClass]
public sealed class StageTerrainTests
{
    [TestMethod]
    public void SurfaceMaterials_CanvasIsTheReference_AndSofterFloorsTakeMore()
    {
        Assert.AreEqual(1f, SurfaceMaterials.RelativeToCanvas(SurfaceMaterials.Canvas), "キャンバスがちょうど基準（既定の試合の床の衝撃を変えない）");
        Assert.AreEqual(0.3f, SurfaceMaterials.BodyShare(SurfaceMaterials.Canvas), 1e-5f, "体の受け持ちはキャンバスで今までの手の値 0.3");
        var byGive = new[] { SurfaceMaterials.Steel, SurfaceMaterials.Concrete, SurfaceMaterials.Wood, SurfaceMaterials.Canvas, SurfaceMaterials.Sand, SurfaceMaterials.Net };
        for (var i = 1; i < byGive.Length; i++)
        {
            Assert.IsLessThan(SurfaceMaterials.BodyShare(byGive[i - 1]), SurfaceMaterials.BodyShare(byGive[i]), $"{byGive[i].Name} は {byGive[i - 1].Name} より体へ返す割合が小さい");
        }
    }

    [TestMethod]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Ring":false}""", DisplayName = "no ring without starts")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[{"Name":"p","Center":[0,0,0],"Half":[0.1,0.1,0.1],"Material":"jelly"}]}""", DisplayName = "unknown material")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Starts":[[0,0,0]]}""", DisplayName = "one start")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"View":[0,0]}""", DisplayName = "zero view")]
    public void FromJson_RejectsBrokenStageFields(string json)
    {
        Assert.ThrowsExactly<ArgumentException>(() => Venue.FromJson(json));
    }

    /// <summary>
    /// 建設中のビルの地形: 床の上は危なくなく、端に寄るほど危なさが増え、落ちた先が地上（24 m・コンクリート）の所は、足場の板（3 m・木）やネット（4 m）の上より体が傷む。
    /// 場の外の決まり（床の 1 m 下）があるので、どの縁も落ちれば負ける危なさは 1 に近い。
    /// </summary>
    [TestMethod]
    public void BuildingTerrain_DangerGrowsTowardEdges_AndWithWhatLiesBelow()
    {
        var venue = VenueCatalog.Get("building");
        var origin = new Vector3(0f, 2f, 0f);
        var terrain = Terrain.For(venue, RingLayout.DrillBoxing, origin);
        Assert.IsFalse(terrain.HasRing);
        Vector3 At(float x, float z) => origin + new Vector3(x, 0f, z);
        var (deckY, deck) = terrain.Below(At(-3.5f, 0f) + new Vector3(0f, 1f, 0f));
        Assert.AreEqual(origin.Y, deckY, 1e-4f, "西の床の上面");
        Assert.AreEqual(SurfaceMaterials.Concrete, deck);
        Assert.AreEqual(0f, terrain.Danger(At(-3.5f, 0f), origin.Y), "床の真ん中に危なさは無い");
        var middle = terrain.Cost(At(-3.5f, 0f), origin.Y);
        var nearFront = terrain.Cost(At(-3.5f, -1.2f), origin.Y);
        Assert.IsLessThan(nearFront, middle, "手前の縁に寄ると危なさが増える");
        var scaffold = terrain.Harm(At(-3.5f, -2.1f), origin.Y);
        var net = terrain.Harm(At(-3.5f, 2.5f), origin.Y);
        var ground = terrain.Harm(At(0.75f, 1.2f), origin.Y); // 橋の横（下は地上まで）
        Assert.IsLessThan(ground, scaffold, "足場の板の上へ落ちるのは、地上へ落ちるより傷まない");
        Assert.IsLessThan(scaffold, net, "4 m 下のネットは 3 m 下の木の板より傷まない（材質）");
        Assert.IsGreaterThan(0.9f, ground, "地上まで落ちる所はほぼ 1");
        Assert.IsGreaterThan(0.99f, terrain.Danger(At(-3.5f, 2.5f), origin.Y), "ネットは傷まないが、場の外（床の 1 m 下より下）なので落ちれば負ける");
    }

    /// <summary>地形の読み: 端へ向かう歩く指令は、先が危ないほど打ち消され、床の真ん中へ向かう指令は変わらない。ステップも同じに端の外へ跳ばない。</summary>
    [TestMethod]
    public void TerrainRead_HoldsMovesTowardTheEdge_AndLeavesInwardMovesAlone()
    {
        var origin = new Vector3(0f, 2f, 0f);
        var terrain = Terrain.For(VenueCatalog.Get("building"), RingLayout.DrillBoxing, origin);
        var nearEdge = origin + new Vector3(-3.5f, 1f, -1.1f); // 手前の縁から 0.4 m
        var step = new Vector3(0f, 0f, -1f);
        var outward = TerrainRead.Steer(terrain, nearEdge, Vector3.Zero, new Vector3(0f, 0f, -1f), ref step);
        Assert.IsGreaterThan(-0.5f, outward.Z, "縁へ向かう指令は大きく打ち消される");
        Assert.IsGreaterThan(-0.5f, step.Z, "縁の外へのステップも縮む");
        var inwardStep = new Vector3(0f, 0f, 1f);
        var inward = TerrainRead.Steer(terrain, nearEdge, Vector3.Zero, new Vector3(0f, 0f, 1f), ref inwardStep);
        Assert.IsGreaterThanOrEqualTo(1f, inward.Z, "真ん中へ向かう指令は弱めない（危なさの低い方へ足すだけ）");
        Assert.AreEqual(1f, inwardStep.Z, 1e-6f, "真ん中へのステップは変えない");
        var center = origin + new Vector3(-3.5f, 1f, 0f);
        var free = new Vector3(1f, 0f, 0f);
        Assert.AreEqual(free, TerrainRead.Steer(terrain, center, Vector3.Zero, free, ref free), "床の真ん中では足運びを変えない");
    }

    /// <summary>会場の無い試合（部屋とリング）の足の下の面は、今までの床（<see cref="LivingRoom.GroundAt"/>: キャンバス・台座・天板・床）とどこでも同じ（リングの試合を変えない）。</summary>
    [TestMethod]
    public void NoVenue_GroundIsTheRoomFloorEverywhere()
    {
        var layout = RingLayout.DrillBoxing;
        var origin = layout.Center with { Y = BoxingGame.RingSurfaceHeight };
        var terrain = Terrain.For(null, layout, origin);
        for (var x = -6f; x <= 6f; x += 0.137f)
        {
            for (var z = -6f; z <= 6f; z += 0.411f)
            {
                var p = layout.Center + new Vector3(x, 0f, z);
                Assert.AreEqual(LivingRoom.GroundAt(p, layout, BoxingGame.RingSurfaceHeight), terrain.GroundAt(p), $"({x:0.00},{z:0.00})");
            }
        }
    }

    /// <summary>縁から遠い（危なさの勾配が 0 の）所でも、縁の外まで運ぶ長いステップは縮める（先の危なさで見る。レビューの指摘）。</summary>
    [TestMethod]
    public void TerrainRead_ShortensALongStepTowardAFarEdge()
    {
        var origin = new Vector3(0f, 2f, 0f);
        var terrain = Terrain.For(VenueCatalog.Get("building"), RingLayout.DrillBoxing, origin);
        var position = origin + new Vector3(-3.5f, 1f, -0.7f); // 手前の縁から 0.8 m
        var step = new Vector3(0f, 0f, -1f);
        var move = TerrainRead.Steer(terrain, position, Vector3.Zero, Vector3.Zero, ref step);
        Assert.AreEqual(Vector3.Zero, move);
        Assert.IsGreaterThan(-0.5f, step.Z, "縁の外まで運ぶステップは縮む");
    }
}
