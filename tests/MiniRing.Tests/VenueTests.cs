using System.Numerics;
using MiniRing.Replay;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>
/// 会場（<see cref="Venue"/>、docs/plans/STAGES_PLAN.md の S0）: 会場のファイルの読み込みと検査、部品の当たりが体を支えること、
/// 既定の会場（部品なし）が会場を指定しない試合と同じ試合になること、会場が記録 → 再生で往復すること。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class VenueTests
{
    private const float Dt = 1f / 240f;

    [TestMethod]
    public void Catalog_LoadsEveryBuiltInVenue_AndTheDefaultHasNoPieces()
    {
        var ids = VenueCatalog.Ids;
        CollectionAssert.Contains(ids.ToList(), Venue.DefaultId);
        foreach (var id in ids)
        {
            var venue = VenueCatalog.Get(id);
            Assert.AreEqual(id, venue.Id);
        }

        Assert.IsEmpty(VenueCatalog.Get(Venue.DefaultId).Pieces);
    }

    [TestMethod]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[{"Name":"p","Center":[0,0,0],"Half":[0.1,-0.1,0.1]}]}""", DisplayName = "negative half")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[{"Name":"p","Center":[0,0],"Half":[0.1,0.1,0.1]}]}""", DisplayName = "center of two numbers")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[{"Name":"p","Center":[0,1e9,0],"Half":[0.1,0.1,0.1]}]}""", DisplayName = "center too far")]
    [DataRow("""{"Id":"Bad Id","Name":"x","Pieces":[]}""", DisplayName = "id with space")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[],"Unknown":1}""", DisplayName = "unknown field")]
    [DataRow("""{"Id":"bad","Name":"x","Pieces":[{"Name":"p","Center":[0,0,0],"Half":[0.1,0.1,0.1],"Color":[2,0,0]}]}""", DisplayName = "color out of range")]
    public void FromJson_RejectsBrokenFiles(string json)
    {
        Assert.ThrowsExactly<ArgumentException>(() => Venue.FromJson(json));
    }

    /// <summary>
    /// 既定の会場（部品なし）を指定した試合は、会場を指定しない試合と毎歩のチェックサムが同じ（S0 の書き直しは試合を変えない）。
    /// </summary>
    [TestMethod]
    public void DefaultVenue_IsTheSameMatchAsNoVenue()
    {
        var corners = Bots.BotCatalog.Corners("boxer") with { RedBotStyle = Bots.BotCatalog.Swarmer };
        using var plain = new BoxingGame(seed: 3, corners: corners);
        using var withDefault = new BoxingGame(seed: 3, corners: corners with { Venue = VenueCatalog.Get(Venue.DefaultId) });
        for (var i = 0; i < 240 * 4; i++)
        {
            plain.Step(default, Dt);
            withDefault.Step(default, Dt);
            Assert.AreEqual(plain.StateChecksum(), withDefault.StateChecksum(), $"step {i}");
        }
    }

    /// <summary>
    /// 部品は当たりを持つ: 赤の足の下に 25 cm の台を置くと、赤の骨盤は青より台の高さほど高く立つ（部品の位置はリングの面の中心から測る）。
    /// </summary>
    [TestMethod]
    public void Piece_HoldsTheFighterUp()
    {
        var corners = Bots.BotCatalog.Corners("boxer") with { RedBotStyle = Bots.BotCatalog.Swarmer };
        var gap = (corners.Ring ?? RingLayout.DrillBoxing).StartGap;
        const float Height = 0.25f;
        var step = new VenuePiece("step", [0f, Height * 0.5f, -gap * 0.5f], [0.45f, Height * 0.5f, 0.45f]);
        var venue = new Venue("test-step", "test", [step]).Validated();
        using var game = new BoxingGame(seed: 1, corners: corners with { Venue = venue });
        using var plain = new BoxingGame(seed: 1, corners: corners);
        // 赤（Player）は台の上に生まれる。生成の高さは床から測るので、台の中へ埋まらないよう、台の上に立つ所から始まることも同時に確かめる。
        for (var i = 0; i < 240; i++)
        {
            game.Step(default, Dt);
            plain.Step(default, Dt);
        }

        var lift = game.Player.PelvisPosition.Y - plain.Player.PelvisPosition.Y;
        Assert.IsGreaterThan(Height * 0.6f, lift, $"red stands on the step (lift {lift:0.000} m)");
        Assert.IsLessThan(Height * 1.4f, lift, $"red is not thrown up (lift {lift:0.000} m)");
    }

    /// <summary>
    /// 生む高さは足の点のまわりの円（<see cref="VenueBuilder.SpawnFootprintRadius"/>）で部品を見る: 縁から円の半径より内なら部品の上面、外なら床。
    /// 回した部品でも、部品の向きの座標で同じ境目になる。
    /// </summary>
    [TestMethod]
    [DataRow(0f)]
    [DataRow(30f)]
    public void SpawnHeight_SeesPiecesWithinTheFootprint(float yaw)
    {
        var surface = new Vector3(0f, 2f, 3f);
        var piece = new VenuePiece("box", [0f, 0.1f, 0f], [0.5f, 0.1f, 0.5f], yaw);
        var venue = new Venue("test-box", "test", [piece]).Validated();
        var outward = Vector3.Transform(Vector3.UnitX, piece.Orientation);
        Vector3 At(float fromEdge) => surface + (outward * (0.5f + fromEdge));
        const float R = VenueBuilder.SpawnFootprintRadius;
        Assert.AreEqual(2.2f, VenueBuilder.SpawnHeight(venue, surface, At(-0.1f)), 1e-5f, "over the piece");
        Assert.AreEqual(2.2f, VenueBuilder.SpawnHeight(venue, surface, At(R - 0.01f)), 1e-5f, "beside the piece within the footprint");
        Assert.AreEqual(2f, VenueBuilder.SpawnHeight(venue, surface, At(R + 0.01f)), 1e-5f, "clear of the piece");
    }

    /// <summary>部品のある会場の試合も、記録 → 再生で全チェックサムがビット単位で一致し、会場の定義が記録に入る。</summary>
    [TestMethod]
    public void VenueMatch_Replays()
    {
        var venue = VenueCatalog.Get("crates");
        Assert.IsNotEmpty(venue.Pieces);
        var corners = Bots.BotCatalog.Corners("boxer") with { RedBotStyle = Bots.BotCatalog.Swarmer, Venue = venue };
        using var game = new BoxingGame(corners: corners);
        using var stream = new MemoryStream();
        using (var recorder = new ReplayRecorder(stream, game, "test"))
        {
            for (var i = 0; i < ReplayRecorder.ChecksumInterval * 4; i++)
            {
                recorder.Step(game, default, 1f / 60f);
            }
        }

        var data = ReplayFile.Read(new MemoryStream(stream.ToArray()));
        Assert.AreEqual(venue, data.Header.Corners.Venue);
        var result = ReplayPlayer.Verify(data);
        Assert.IsTrue(result.Reproduced, $"first divergence: {result.FirstDivergence}");
        Assert.IsGreaterThan(2, result.ChecksumsMatched);
    }

    /// <summary>部品の見た目は物理の箱と同じ所・同じ大きさ（描画だけ。当たりと見た目がずれない）。</summary>
    [TestMethod]
    public void PieceVisuals_MatchThePieces()
    {
        var venue = VenueCatalog.Get("crates");
        var corners = Bots.BotCatalog.Corners("boxer") with { Venue = venue };
        using var game = new BoxingGame(corners: corners);
        Assert.HasCount(venue.Pieces.Count, game.VenueVisuals);
        var surface = new Vector3(game.Layout.Center.X, BoxingGame.RingSurfaceHeight, game.Layout.Center.Z);
        for (var i = 0; i < venue.Pieces.Count; i++)
        {
            var expected = surface + venue.Pieces[i].CenterVector;
            Assert.IsLessThan(1e-4f, Vector3.Distance(expected, game.VenueVisuals[i].Model.Translation));
        }
    }
}
