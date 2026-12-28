using System.Numerics;
using MiniRing.Grab;
using MiniRing.Replay;
using MiniRing.Venues;
using MiniRing.Voxels;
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
    /// 投げの速さは、投げの振りの間の物の速さの山で見る: このドリルは技の届く距離で相手へ投げるので、長い板は放す前に相手に当たって止まることがある
    /// （体の版 179 で相手の構えた拳が固くなり、放した直後は 10 → 2 m/s、山は前後とも約 10 m/s）。離れて投げる当たりは ThrowDrill のテストが見る。
    /// </summary>
    [TestMethod]
    [TestCategory("slow")]
    public void PropDrill_PicksUpSwingsAndThrowsEveryProp()
    {
        foreach (var kind in Props)
        {
            var throwPeak = 0f;
            var r = PropDrill.Run(kind, seed: 1, afterStep: (game, phase, _, _) =>
            {
                if (phase == PropDrill.Phase.Throw && game.WeaponOf(game.Player) is { } held)
                {
                    throwPeak = MathF.Max(throwPeak, game.World.GetState(held.Body.BodyId).LinearVelocity.Length());
                }
            });
            Assert.IsTrue(r.Held, $"{kind}: 拾えた");
            Assert.IsGreaterThan(4f, r.SwingTipSpeed, $"{kind}: 振った打つ端の速さ");
            Assert.IsTrue(r.Rethrown, $"{kind}: 握ったまま投げに移り、手を離れた");
            Assert.IsGreaterThan(4f, throwPeak, $"{kind}: 投げの振りで物が乗った速さ");
            Assert.IsGreaterThan(0.1f, r.ThrowDistance, $"{kind}: 放した所から動いた");
        }
    }

    /// <summary>
    /// 床の物は、拳が握る所の <see cref="FighterTuning.FloorGraspReach"/> まで来れば握れて、握った関節のバネが物を手へ引き寄せる（DEBT「拾える物」(12)）。
    /// 長い物（パイプ・板）も 1 秒かからずに握れる（近道を入れる前は 2.6〜3 秒）。握った歩より後、物の握る所と拳の距離は縮み、
    /// 前の握れる距離（<see cref="FighterTuning.WeaponGraspReach"/>）の内に入る。
    /// </summary>
    [TestMethod]
    [TestCategory("slow")]
    public void LongProps_AreGraspedFromTheFloorWithinASecond_AndPulledIntoTheHand()
    {
        foreach (var kind in new[] { WeaponKind.IronPipe, WeaponKind.Plank })
        {
            var atGrasp = float.NaN;
            var settled = float.NaN;
            var r = PropDrill.Run(kind, seed: 1, afterStep: (game, phase, _, _) =>
            {
                if (phase != PropDrill.Phase.PickUp || game.WeaponOf(game.Player) is not { } held)
                {
                    return;
                }

                var state = game.World.GetState(held.Body.BodyId);
                var grip = state.Position + Vector3.Transform(Weapon.GripOf(held.Kind), state.Orientation);
                var gap = MathF.Min(Vector3.Distance(grip, game.Player.GloveCenter(Hand.Right)), Vector3.Distance(grip, game.Player.GloveCenter(Hand.Left)));
                atGrasp = float.IsNaN(atGrasp) ? gap : atGrasp;
                settled = gap;
            });
            Assert.IsTrue(r.Held, $"{kind}: 拾えた");
            Assert.IsLessThan(1f, r.SecondsToHold, $"{kind}: 拾うまで");
            Assert.IsFalse(float.IsNaN(atGrasp), $"{kind}: 握った歩を見た");
            Assert.IsLessThan(atGrasp, settled, $"{kind}: 握った後、握る所が拳へ寄った（握った歩 {atGrasp:0.000} m → {settled:0.000} m）");
            Assert.IsLessThan(FighterTuning.Default.WeaponGraspReach, settled, $"{kind}: 握る所が前の握れる距離の内へ入った");
        }
    }

    /// <summary>
    /// 離れた所から投げて当てる（<see cref="ThrowDrill"/>）: 片手の瓶は 2〜4 m、両手の板・鉄パイプは 2・3 m で、種ごとに距離・回り込み・構える長さが変わっても、
    /// 投げの 4 割以上が青の体に当たる。種 1 つの当たり外れには頼らず、12 の種の割合の床で見る。
    /// </summary>
    [TestMethod]
    [TestCategory("slow")]
    public void ThrowDrill_LightProps_HitOftenOverManySeeds()
    {
        // 両手で投げる物（板・鉄パイプ）は合わせて数える。体の版 180 で、添える手が柄を握った固い手首になり（前は素手の拳のゆるい手首のまま）、2 m・3 m の 48 投ずつの当たりは
        // 板 40・16 → 14・31、鉄パイプ 6・7 → 33・29、合わせて 192 投中 69 → 107。12 の種（顔も替える: 1 つの顔では足の拍子が揃い、独立な標本にならない）の 4 割以上で見る。
        foreach (var (kinds, distances) in new[] { (new[] { WeaponKind.Bottle }, new[] { 2f, 3f, 4f }), (new[] { WeaponKind.Plank, WeaponKind.IronPipe }, new[] { 2f, 3f }) })
        {
            var hits = 0;
            var count = 0;
            foreach (var (kind, distance) in from k in kinds from d in distances select (k, d))
            {
                var throws = Enumerable.Range(1, 12).AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(seed => ThrowDrill.Run(kind, distance, seed, throwerFace: FaceSpec.For($"red{seed}"), targetFace: FaceSpec.For($"blue{seed}"))).ToList();
                Assert.IsTrue(throws.All(r => r.Held && r.Thrown), $"{kind} {distance} m: 拾って投げた");
                hits += throws.Count(r => r.Hit);
                count += throws.Count;
                Console.WriteLine($"{kind} {distance} m: 当たり {throws.Count(r => r.Hit)}/{throws.Count}");
            }

            Assert.IsGreaterThanOrEqualTo(0.4f * count, (float)hits, $"{string.Join("・", kinds)}: 当たり {hits}/{count}");
        }
    }

    /// <summary>
    /// 投げの経路は物の種類で分けない（両手で握れるかの形の量だけで両手・片手が決まる）: 4 つの物とも 3 m から投げると握りを開いて手を離れ、
    /// 同じ体で投げるので、重い椅子（4.9 kg）はほかのどの物より遅く放れる（種 3 つの平均。重い物が届かないのは重さの結果で、種類での分岐ではない）。
    /// </summary>
    [TestMethod]
    [TestCategory("slow")]
    public void ThrowDrill_EveryPropLeavesTheHand_AndTheHeaviestFliesSlowest()
    {
        var release = new Dictionary<WeaponKind, float>();
        foreach (var kind in Props)
        {
            var sum = 0f;
            foreach (var seed in new[] { 1, 2, 3 })
            {
                var r = ThrowDrill.Run(kind, 3f, seed);
                Assert.IsTrue(r.Held && r.Thrown, $"{kind} seed {seed}: 拾って投げた");
                Assert.IsGreaterThan(1.5f, r.ReleaseSpeed, $"{kind} seed {seed}: 放した直後の速さ");
                sum += r.ReleaseSpeed;
            }

            release[kind] = sum / 3f;
        }

        foreach (var kind in Props.Where(k => k != WeaponKind.Chair))
        {
            Assert.IsGreaterThan(release[WeaponKind.Chair], release[kind], $"重い椅子（{release[WeaponKind.Chair]:0.00} m/s）は {kind}（{release[kind]:0.00} m/s）より遅く放れる");
        }
    }
}
