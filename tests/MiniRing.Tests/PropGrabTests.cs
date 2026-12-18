using System.Numerics;
using MiniRing.Grab;
using MiniRing.Replay;
using MiniRing.Venues;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 拾える物（掴みの段 G の段 2〜5、docs/GRAB.md）: 形が 1 つの塊で武器と同じ材料のモデルを通ること、近い武器を形の量の連続の距離で選ぶこと、
/// 会場のファイルに置けること、意図の操作の「掴む」で拾えること、記録が再生で一致すること。
/// </summary>
[TestClass]
public sealed class PropGrabTests
{
    private static readonly WeaponKind[] Props = [WeaponKind.IronPipe, WeaponKind.Chair, WeaponKind.Bottle, WeaponKind.Plank];

    [TestMethod]
    public void EveryProp_IsOneConnectedPiece_WithMassFromItsMaterial()
    {
        foreach (var kind in Props)
        {
            var grid = Weapon.Build(kind);
            Assert.AreEqual(1, grid.ConnectedComponents().Count, $"{kind}: 置いた直後に破片へ分かれない（面でつながる）");
            Assert.IsGreaterThan(0.2f, Weapon.MassOf(kind), $"{kind} mass");
            Assert.IsLessThan(8f, Weapon.MassOf(kind), $"{kind} mass");
            Assert.IsTrue(Weapon.IsBlunt(kind) && Weapon.IsProp(kind));
        }
    }

    [TestMethod]
    public void NearestWeapon_OfAWeaponIsItself_AndTheDistanceGrowsWithTheShapeDifference()
    {
        foreach (var weapon in NearestWeapon.Candidates)
        {
            var features = NearestWeapon.FeaturesOf(weapon);
            Assert.AreEqual(0f, features.DistanceTo(features), 1e-6f);
            var (nearest, distance) = NearestWeapon.Of(weapon);
            Assert.AreEqual(0f, distance, 1e-6f, $"{weapon} → {nearest}");
        }

        // 連続: 同じ形を長さだけ 2 倍・4 倍にすると、距離は対数の差どおりに増える（種類で分ける閾値が無い）。
        var club = NearestWeapon.FeaturesOf(WeaponKind.WoodenClub);
        var twice = club with { Length = club.Length * 2f };
        var four = club with { Length = club.Length * 4f };
        Assert.AreEqual(MathF.Log(2f), club.DistanceTo(twice), 1e-5f);
        Assert.AreEqual(2f * club.DistanceTo(twice), club.DistanceTo(four), 1e-5f);
    }

    [TestMethod]
    public void PropTechnique_ScalesTheBorrowedFormBySize_AndKeepsTheClock()
    {
        var handling = new PropHandling(FighterTuning.Default);
        foreach (var kind in Props)
        {
            var heavy = handling.Technique(kind, heavy: true);
            var form = Bots.FormSwordsman.PlayerForms(heavy.Weapon).Heavy;
            Assert.AreEqual(form.Duration, heavy.Motion.Duration, 1e-6f, $"{kind}: 時計は借りた型のまま");
            Assert.AreEqual(NearestWeapon.ScaleOf(kind, heavy.Weapon), heavy.Scale, 1e-6f);
            var spread = MaxHandSpread(form);
            Assert.AreEqual(spread * heavy.Scale, MaxHandSpread(heavy.Motion), 1e-4f, $"{kind}: 両手の通り道は物の大きさの比で伸び縮みする");
        }
    }

    private static float MaxHandSpread(Motion.SwordMotion motion)
    {
        var pivot = 0.5f * (motion.Frames[0].Right + motion.Frames[0].Left);
        return motion.Frames.Max(f => Vector3.Distance(f.Right, pivot));
    }

    [TestMethod]
    public void VenueProps_RoundTripThroughJson_AndRejectUnknownKinds()
    {
        const string Json = """
            { "Id": "junk", "Name": "Junk", "Pieces": [],
              "Props": [ { "Kind": "pipe", "Center": [0.5, 0.02, 0.3], "YawDegrees": 30 }, { "Kind": "chair", "Center": [-0.8, 0.43, 0], "PitchDegrees": 90 } ] }
            """;
        var venue = Venue.FromJson(Json);
        Assert.HasCount(2, venue.Props!);
        Assert.AreEqual(WeaponKind.IronPipe, venue.Props![0].WeaponKind);
        Assert.AreEqual(WeaponKind.Chair, venue.Props[1].WeaponKind);
        Assert.AreEqual(venue, Venue.FromJson(Json));
        Assert.AreNotEqual(venue, venue with { Props = [] });
        Assert.ThrowsExactly<ArgumentException>(() => Venue.FromJson(Json.Replace("\"pipe\"", "\"sofa\"")));
        Assert.ThrowsExactly<ArgumentException>(() => Venue.FromJson(Json.Replace("\"PitchDegrees\": 90", "\"PitchDegrees\": 120")));
    }

    /// <summary>
    /// 会場の物は試合の始めに床へ置かれ、意図の操作の「掴む」を押し続けると、いちばん近い物へ手を伸ばして拾う（拾う実行部はドリルと同じ）。
    /// 記録（入力だけ）を再生すると全部のチェックサムが一致する。
    /// </summary>
    [TestMethod]
    [TestCategory("slow")]
    public void GrabIntent_PicksUpAVenueProp_AndTheRecordingReplays()
    {
        var venue = new Venue("test-junk", "test", [], Props: [new VenueProp("plank", [0f, 0.02f, 0f])]).Validated();
        var corners = Bots.BotCatalog.Corners("boxer") with
        {
            Referee = false, PlayerWear = HandWear.None, CpuWear = HandWear.None, Venue = venue, Ring = RingLayout.BalanceStage,
        };
        using var game = new BoxingGame(seed: 2, corners: corners);
        var grab = new GrabIntent(FighterTuning.Default);
        var held = false;
        using var stream = new MemoryStream();
        using (var recorder = new ReplayRecorder(stream, game, "test"))
        {
            for (var i = 0; i < ReplayRecorder.ChecksumInterval * 15 && !held; i++)
            {
                var sense = game.PlayerSense;
                held = sense.Prop is { Held: true };
                var toward = sense.Prop is { } p ? Vector3.Normalize((p.Grip - sense.Self.Origin) with { Y = 0f }) : Vector3.Zero;
                var command = grab.Read(new FighterIntent(Vector2.Zero, Grab: true), sense, toward, 1f / 60f) ?? default;
                recorder.Step(game, new BoxingInput(command), 1f / 60f);
            }
        }

        var last = game.PlayerSense;
        Assert.IsTrue(held, $"掴むを押し続けて、会場の板を拾えた（prop {last.Prop}, me {last.Self.Origin}, state {game.Player.State}）");
        var result = ReplayPlayer.Verify(ReplayFile.Read(new MemoryStream(stream.ToArray())));
        Assert.IsTrue(result.Reproduced, $"first divergence: {result.FirstDivergence}");
        Assert.IsGreaterThan(0, result.ChecksumsMatched);
    }

    /// <summary>
    /// 床の物を拾って振り、投げる（<see cref="PropDrill"/>）: 4 つとも拾えて、振ると打つ端が速く動き、投げると握りを開いた後に物が手を離れて飛ぶ。
    /// 投げた物の速さは放した瞬間の物の速さそのもの（飛び方の式は無い）なので、放した直後の物は止まっていない。
    /// </summary>
    [TestMethod]
    [TestCategory("slow")]
    public void PropDrill_PicksUpSwingsAndThrowsEveryProp()
    {
        foreach (var kind in Props)
        {
            var r = PropDrill.Run(kind, seed: 1);
            Assert.IsTrue(r.Held, $"{kind}: 拾えた");
            Assert.IsGreaterThan(4f, r.SwingTipSpeed, $"{kind}: 振った打つ端の速さ");
            Assert.IsTrue(r.Rethrown, $"{kind}: 握ったまま投げに移り、手を離れた");
            Assert.IsGreaterThan(1f, r.ReleaseSpeed, $"{kind}: 放した直後の物の速さ");
            Assert.IsGreaterThan(0.1f, r.ThrowDistance, $"{kind}: 放した所から動いた");
        }
    }
}
