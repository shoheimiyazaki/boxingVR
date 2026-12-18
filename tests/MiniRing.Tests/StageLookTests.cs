using System.Numerics;
using System.Text.Json;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>
/// 会場の見た目（描画だけ。docs/plans/STAGES_PLAN.md §11 の「リッチなステージ」）: 部品の面は材質から（§1.7 見た目が材質を伝える）、
/// 景色のモデルは当たりを持たず、埋め込んだ素材（Assets/Stage・Assets/Textures）がそろっている。GPU は使わない。
/// </summary>
[TestClass]
public sealed class StageLookTests
{
    [TestMethod]
    public void SurfaceLook_FollowsTheMaterial_UnlessTheFileSaysOtherwise()
    {
        static VenuePiece Piece(string? material, string? look = null) => new("p", [0f, 0f, 0f], [0.5f, 0.5f, 0.5f], Material: material, Look: look);
        Assert.AreEqual("concrete", Piece("concrete").SurfaceLook);
        Assert.AreEqual("steel", Piece("steel").SurfaceLook);
        Assert.AreEqual("planks", Piece("wood").SurfaceLook);
        Assert.IsNull(Piece("net").SurfaceLook, "ネットは色だけ（布の面を持たない）");
        Assert.IsNull(Piece("concrete", VenuePiece.NoLook).SurfaceLook, "none で貼らない");
        Assert.AreEqual("facade-a", Piece(null, "facade-a").SurfaceLook);
    }

    [TestMethod]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[{"Name":"p","Center":[0,0,0],"Half":[0.1,0.1,0.1],"Look":"marble"}]}""", DisplayName = "unknown look")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[{"Name":"p","Center":[0,0,0],"Half":[0.1,0.1,0.1],"Tile":0}]}""", DisplayName = "zero tile")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Scenery":[{"Model":"castle","Position":[0,0,0],"Height":5}]}""", DisplayName = "unknown model")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Scenery":[{"Model":"cone","Position":[0,0,0],"Height":0}]}""", DisplayName = "zero height")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Scenery":[{"Model":"cone","Position":[900,0,0],"Height":1}]}""", DisplayName = "too far")]
    public void FromJson_RejectsBrokenLookFields(string json)
    {
        Assert.ThrowsExactly<ArgumentException>(() => Venue.FromJson(json));
    }

    /// <summary>記録は会場を丸ごと持つ（ReplayMatchSettings）: 景色と面の欄も往復して同じ会場になる。</summary>
    [TestMethod]
    public void BuildingVenue_RoundTripsWithItsLook()
    {
        var building = VenueCatalog.Get("building");
        Assert.IsNotNull(building.Scenery);
        Assert.IsNotEmpty(building.Scenery);
        var again = Venue.FromJson(JsonSerializer.Serialize(building));
        Assert.AreEqual(building, again);
        var fewer = building with { Scenery = [.. building.Scenery.Skip(1)] };
        Assert.AreNotEqual(building, fewer, "景色が違えば違う会場");
    }

    /// <summary>
    /// 見た目の飾り（当たりの無い部品・景色）は、足の下の面（地形・落ちる先）を変えない: 飾りを全部外した会場と、どの点でも同じ地面。
    /// </summary>
    [TestMethod]
    public void Decoration_DoesNotChangeTheGround()
    {
        var building = VenueCatalog.Get("building");
        var bare = building with { Pieces = [.. building.Pieces.Where(p => p.Solid)], Scenery = null };
        var surface = new Vector3(0f, 1f, 0f);
        var a = Terrain.For(building, RingLayout.DrillBoxing, surface);
        var b = Terrain.For(bare, RingLayout.DrillBoxing, surface);
        for (var x = -12f; x <= 12f; x += 0.75f)
        {
            for (var z = -6f; z <= 6f; z += 0.75f)
            {
                var p = surface + new Vector3(x, 0.5f, z);
                Assert.AreEqual(b.GroundAt(p), a.GroundAt(p), $"({x}, {z}) の地面");
            }
        }
    }

    /// <summary>埋め込んだ面と景色が全部読め（素材の抜け・綴りの誤りで描画が落ちない）、景色は高さと色の部品を持つ。</summary>
    [TestMethod]
    public void EveryEmbeddedSurfaceAndScenery_Loads()
    {
        var assets = RoomAssets.Instance;
        foreach (var name in RoomAssets.SurfaceNames)
        {
            Assert.IsGreaterThanOrEqualTo(0, assets.Surface(name).FirstLayer, name);
        }

        foreach (var name in RoomAssets.SceneryNames)
        {
            var model = assets.Scenery(name);
            Assert.IsNotEmpty(model.Parts, name);
            var (min, max) = model.Bounds;
            Assert.IsGreaterThan(0f, max.Y - min.Y, $"{name} の高さ");
        }
    }

    /// <summary>着せた会場は部品と同じ数の箱に景色を足した並びで、景色は指定の高さに収まる（モデルの元の単位に依らない）。</summary>
    [TestMethod]
    public void Dress_PlacesSceneryAtItsHeight()
    {
        var venue = new Venue("look-test", "Look test", [new VenuePiece("deck", [0f, -0.1f, 0f], [1f, 0.1f, 1f], Material: "concrete")],
            Scenery: [new VenueScenery("cone", [3f, 0f, 0f], 0.7f)]);
        var pieces = new[] { new Aigis.Render.PrimitiveInstance(Aigis.Render.PrimitiveKind.Cube, Matrix4x4.Identity, Vector3.Zero, Vector4.One) };
        var dressed = VenueLook.Dress(venue, pieces, Vector3.Zero, new Vector4(0.6f, 0.7f, 0.8f, 1f));
        Assert.IsGreaterThan(1, dressed.Count);
        Assert.IsTrue(dressed[0].TextureInColour, "コンクリートの部品に面を貼った");
        var top = float.MinValue;
        var bottom = float.MaxValue;
        foreach (var instance in dressed.Skip(1))
        {
            var (min, max) = instance.WorldBounds();
            top = MathF.Max(top, max.Y);
            bottom = MathF.Min(bottom, min.Y);
        }

        Assert.AreEqual(0f, bottom, 1e-3f, "底が置いた高さ");
        Assert.AreEqual(0.7f, top, 1e-3f, "高さが指定どおり");
    }
}
