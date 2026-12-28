using System.Numerics;
using MiniRing.Bots;
using MiniRing.Replay;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>
/// 段 S4（レストラン、docs/plans/STAGES_PLAN.md §5）の物理を回す部分: NPC の体（選手と同じ体の粗いボクセル）、店の物、記録の再生。
/// 物理の不変量（順序・保存）と同じビルドの中の比べで確かめ、測った値の写しは持たない（CLAUDE.md §4.5）。速い部分は <see cref="CrowdMindTests"/>。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class StageRestaurantTests
{
    private static BoxingCorners Corners(Venue venue) => BotCatalog.Corners("champion") with { RedBotStyle = BotCatalog.Swarmer, Venue = venue };

    /// <summary>レストランの試合: NPC と店の物ごと、記録 → 再生で全チェックサムがビット単位で一致する（NPC の頭は種を使わない決まった式、§1.6）。</summary>
    [TestMethod]
    public void RestaurantMatch_Replays()
    {
        var venue = VenueCatalog.Get("restaurant");
        using var game = new BoxingGame(corners: Corners(venue));
        Assert.HasCount(venue.Crowd!.Count, game.Crowd);
        using var stream = new MemoryStream();
        using (var recorder = new ReplayRecorder(stream, game, "test"))
        {
            for (var i = 0; i < ReplayRecorder.ChecksumInterval * 4; i++)
            {
                recorder.Step(game, default, 1f / 60f);
            }
        }

        var data = ReplayFile.Read(new MemoryStream(stream.ToArray()));
        var old = stream.ToArray();
        BitConverter.GetBytes(29).CopyTo(old, 4); // 記録の形式の版（"MRRP" の次）: 並びは同じで、NPC の体と頭が違った版
        Assert.ThrowsExactly<InvalidDataException>(() => ReplayFile.Read(new MemoryStream(old)), "前の NPC で撮った記録は、黙ってずらさずに断る");
        Assert.AreEqual(venue, data.Header.Corners.Venue);
        var result = ReplayPlayer.Verify(data);
        Assert.IsTrue(result.Reproduced, $"first divergence: {result.FirstDivergence}");
        Assert.IsGreaterThan(2, result.ChecksumsMatched);
    }

    /// <summary>
    /// NPC の体は選手と同じ体の式でボクセルを粗くしただけ: 質量はボクセルの体積から出るので選手とほぼ同じ（見た目の大きさと重さが合う、§1.7）、
    /// セルの数は 1 辺 2 倍で数分の 1。店員は両手でトレイを持ち、助走の後にトレイの物が載る。
    /// </summary>
    /// <summary>
    /// 選手の拳・蹴りが会場の NPC に当たっても試合は落ちない（打たれた NPC の肌は NPC の肌: 2026-12-19 のレビューで、選手の席を探して例外を投げていた）。
    /// 戦いの真ん中に立つ店員（道なし、2 人の間）を置き、20 秒打ち合わせて、NPC が打たれた当たりが出ることを確かめる。
    /// </summary>
    [TestMethod]
    public void FightersHittingAnNpc_DoNotBreakTheMatch()
    {
        // 立っている店員は選手から離れるので、離れられない客を戦いの真ん中に掛けさせる。当たるかは種しだいなので、種 1〜3 を足して見る（見たいのは当たった後も試合が落ちないこと）。
        var restaurant = VenueCatalog.Get("restaurant");
        var venue = restaurant with
        {
            Pieces = [.. restaurant.Pieces!, new VenuePiece("stool", [0f, 0.2f, 0.05f], [0.2f, 0.2f, 0.2f])],
            Crowd = [new VenueExtra(VenueExtra.Diner, [0f, 0f, 0.05f], Seat: 0.4f)],
        };
        var npcHits = 0;
        foreach (var seed in new[] { 1, 2, 3 })
        {
            using var game = new BoxingGame(seed: seed, corners: Corners(venue));
            var npc = game.Crowd[0];
            Assert.AreSame(game.CrowdSkinOf(npc), game.SkinOf(npc), "NPC の肌は NPC の肌");
            for (var i = 0; i < 20 * 60; i++)
            {
                game.Step(default, 1f / 60f);
                npcHits += game.RecentHits.Count(h => h.Victim == npc) + game.WeaponHits.Count(h => h.Victim == npc);
            }
        }

        Assert.IsGreaterThan(0, npcHits, "戦いの真ん中に掛けた客は選手の拳か蹴りを受ける");
    }

    [TestMethod]
    public void CrowdBodies_WeighLikeFighters_WithFewerCells()
    {
        var venue = VenueCatalog.Get("restaurant");
        using var game = new BoxingGame(corners: Corners(venue));
        var cells = static (Fighter f) => f.Voxels!.Parts.Sum(p => p.Body.Grid.FilledCount);
        foreach (var npc in game.Crowd)
        {
            // 体の体積は 身長 × 太さ² ほど（Muscle は横の 2 方向）。同じ体格なら選手と同じ重さ。
            var build = npc.Tuning.Build;
            var expected = game.Player.TotalMass * build.Height * build.Muscle * build.Muscle;
            Assert.AreEqual(expected, npc.TotalMass, 0.25f * expected, $"{npc.Name} の重さは体格の体積から");
            Assert.IsLessThan(cells(game.Player) / 4, cells(npc), $"{npc.Name} のセルは選手の 1/4 より少ない");
        }

        var waiters = venue.Crowd!.Select((c, k) => (c, k)).Where(p => p.c.Role == VenueExtra.Waiter).Select(p => game.Crowd[p.k]).ToList();
        Assert.IsNotEmpty(waiters);
        Assert.IsTrue(waiters.All(w => w.Wields(BoxingGame.WeaponHand)), "店員はトレイを握っている");
        var before = game.Weapons.Count;
        for (var i = 0; i < 120; i++)
        {
            game.Step(default, 1f / 60f);
        }

        var trayItems = venue.Crowd!.Where(c => c.Role == VenueExtra.Waiter).Sum(c => c.Tray?.Count ?? 0);
        Assert.IsGreaterThanOrEqualTo(before + trayItems, game.Weapons.Count, "トレイの物が載った");
        foreach (var npc in game.Crowd)
        {
            Assert.AreEqual(FighterState.Standing, npc.State, $"{npc.Name} は 2 秒立っている（立った姿勢から始まり、歩き出してから転ぶ）");
        }
    }

    /// <summary>
    /// NPC は「歩けるけれど転ぶ」（2026-12-23、ユーザーの指定）: 選手のいない平らな床で、トレイを持って道を往復する店員は 15 秒立って進み続け、足を上げて前へ運ぶ。
    /// 同じ体を体当たりほど（2.2 m/s）横へ押すと、大半が倒れて物理で崩れ、また起き上がる。転んだだけでは骨も関節も切れない。
    /// </summary>
    [TestMethod]
    public void Waiters_WalkCarryingATray_FallWhenKnocked_AndRiseUnbroken()
    {
        VenueExtra Walker(float z) => new(VenueExtra.Waiter, [-2.5f, 0f, z], [[-2.5f, z], [1.5f, z]], Pace: 1.2f, Tray: ["plate", "cup"]);
        var venue = VenueCatalog.Get("restaurant") with { Pieces = [new VenuePiece("floor", [0f, -0.5f, 0f], [30f, 0.5f, 30f])], Props = [], Crowd = [Walker(6f), Walker(8.5f), Walker(11f), Walker(13.5f)] };
        using var game = new BoxingGame(corners: new BoxingCorners("a", _ => new StandGuard(), _ => new StandGuard(), Venue: venue)); // 選手は遠くで構えるだけ（打ち合いが通り道へ流れて来ない）
        var walked = new float[game.Crowd.Count];
        var lifted = new float[game.Crowd.Count];
        var stumbled = new bool[game.Crowd.Count];
        for (var i = 0; i < 15 * 60; i++)
        {
            game.Step(default, 1f / 60f);
            for (var k = 0; k < walked.Length; k++)
            {
                walked[k] += (game.Crowd[k].CenterOfMassVelocity with { Y = 0f }).Length() / 60f;
                lifted[k] = MathF.Max(lifted[k], game.World.GetState(game.Crowd[k].Parts.LeftFoot).Position.Y - game.Ring.SurfaceHeight);
                stumbled[k] |= game.Crowd[k].State != FighterState.Standing;
            }
        }

        // 歩いていて自分でつまずく店員はまれにいる（60 種 × 4 人で、体の版 178 は 0 人、179 は 2 人）。4 人のうち 1 人までは許す。
        Assert.IsLessThanOrEqualTo(1, stumbled.Count(s => s), "誰も押さなければ、ほとんどの人が歩き続ける");
        Assert.IsGreaterThan(6f, walked.Min(), "15 秒で 6 m は進む");
        Assert.IsGreaterThan(0.1f, lifted.Min(), "足は床を滑らず、上げて運ぶ");
        Assert.IsTrue(game.Crowd.Where((_, k) => !stumbled[k]).All(c => c.Wields(BoxingGame.WeaponHand)), "トレイを持ち続ける");

        foreach (var npc in game.Crowd)
        {
            foreach (var part in npc.AllParts)
            {
                game.World.SetLinearVelocity(part, game.World.GetState(part).LinearVelocity + new Vector3(0f, 0f, 2.2f));
            }
        }

        var fell = new bool[walked.Length];
        var broken = 0;
        for (var i = 0; i < 12 * 60; i++)
        {
            game.Step(default, 1f / 60f);
            broken += game.BrokenBones.Count(b => game.Crowd.Contains(b.Victim)) + game.RecentSevers.Count(s => game.Crowd.Contains(s.Victim)); // 肩からちぎれた腕は骨の折れに入らない
            for (var k = 0; k < fell.Length; k++)
            {
                fell[k] |= game.Crowd[k].State != FighterState.Standing;
            }
        }

        Assert.IsGreaterThanOrEqualTo(fell.Length / 2, fell.Count(f => f), "体当たりほどの押しで転ぶ");
        Assert.IsGreaterThan(0, game.Crowd.Where((_, k) => fell[k]).Count(c => c.State == FighterState.Standing), "転んだ人は起き上がる");
        Assert.AreEqual(0, broken, "転んだだけでは骨も関節も切れない");
    }

    /// <summary>
    /// 客は席で食べる: 選手が離れて構えている間、長椅子に腰を下ろしたまま（座面が体重の大半を受ける）で、誰にも手を出さない。座面が無ければ、腰を支える物が無くなって落ちる。
    /// </summary>
    [TestMethod]
    public void Diners_SitWithTheirWeightOnTheSeat_AndDropWithoutIt()
    {
        var venue = VenueCatalog.Get("restaurant");
        using var game = new BoxingGame(corners: new BoxingCorners("a", _ => new StandGuard(), _ => new StandGuard(), Venue: venue with { Crowd = [.. venue.Crowd!.Where(c => c.Role == VenueExtra.Diner)] }));
        var bearing = new float[game.Crowd.Count];
        var start = game.Crowd.Select(c => c.PelvisPosition).ToArray();
        for (var i = 0; i < 10 * 60; i++)
        {
            game.Step(default, 1f / 60f);
            for (var k = 0; k < bearing.Length; k++)
            {
                bearing[k] += game.Crowd[k].SeatBearing / 600f;
                Assert.IsTrue(game.CrowdMinds[k].Seated, $"{i / 60f:0.0} s: {k} は席にいる");
            }
        }

        for (var k = 0; k < bearing.Length; k++)
        {
            Assert.IsGreaterThan(0.5f, bearing[k], $"{k}: 座面が体重の半分より多くを受ける");
            Assert.IsLessThan(0.2f, Vector3.Distance(start[k], game.Crowd[k].PelvisPosition), $"{k}: 席から動かない");
            Assert.AreEqual(0f, game.CrowdMinds[k].Grudge);
        }

        // 同じ人を、座面だけ抜いた店で掛けさせる。
        using var bare = new BoxingGame(corners: new BoxingCorners("a", _ => new StandGuard(), _ => new StandGuard(), Venue: venue with
        {
            Pieces = [.. venue.Pieces.Where(p => !p.Name.EndsWith("-seat", StringComparison.Ordinal))],
            Crowd = [venue.Crowd!.First(c => c.Role == VenueExtra.Diner)],
        }));
        var lowest = float.MaxValue;
        for (var i = 0; i < 2 * 60; i++)
        {
            bare.Step(default, 1f / 60f);
            lowest = MathF.Min(lowest, bare.Crowd[0].PelvisPosition.Y);
        }

        Assert.IsLessThan(start[0].Y - 0.2f, lowest, "座面が無ければ、腰を支える物が無くなって落ちる");
    }

    /// <summary>
    /// 銃を持つ一組は、危害を受けるまで席で食べている（銃は手の中・引き金は引かない）。片方が殴られると 2 人とも席を立ち、殴った選手を撃つ。もう 1 人の選手は狙わない。
    /// </summary>
    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    public void ArmedPair_NeverShootsUnharmed_AndShootsTheOneWhoHitEither(int by)
    {
        // 連れが先に 3 発当てると相手がよろけ、もう片方は撃たずに終わることがある（体格と顔を替えた 32 回で、体の版 171・172 とも 3 回）。体格をわずかに替えた 4 回の半分以上で見る。
        var both = Enumerable.Range(0, 4).AsParallel().WithDegreeOfParallelism(2).Count(i => BothShoot(by, tall: 0.985f + (0.01f * i)));
        Assert.IsGreaterThanOrEqualTo(2, both, "殴られた人も連れも撃った回");
    }

    /// <summary>一組だけの店で片方を殴り、2 人とも立って、殴った選手だけに当てることを確かめる。戻りは 2 人とも撃ったか。</summary>
    private static bool BothShoot(int by, float tall)
    {
        var venue = VenueCatalog.Get("restaurant");
        venue = venue with { Crowd = [.. venue.Crowd!.Where(c => c.Party is not null).Select(c => c with { Look = (c.Look ?? new CrowdLook()) with { Height = (c.Look?.Height ?? 1f) * tall } })] };
        using var game = new BoxingGame(corners: new BoxingCorners("a", _ => new StandGuard(), _ => new StandGuard(), Venue: venue));
        Assert.AreEqual(2, game.Crowd.Count);
        for (var i = 0; i < 6 * 60; i++)
        {
            game.Step(default, 1f / 60f);
            Assert.IsEmpty(game.Shots, $"{i / 60f:0.0} s: 危害を受けていないのに撃った");
        }

        Assert.IsTrue(game.CrowdMinds.All(m => m.Seated), "席で食べている");
        Assert.IsTrue(game.Crowd.All(c => c.Wields(BoxingGame.WeaponHand)), "銃は手の中");
        CrowdFilmProbe.Harm(game, npc: 0, by: by, damage: 6f);
        var hits = new List<Fighter>();
        for (var i = 0; i < 6 * 60; i++)
        {
            game.Step(default, 1f / 60f);
            hits.AddRange(game.BulletHits.Where(h => h.Victim is not null).Select(h => h.Victim!));
        }

        Assert.IsTrue(game.CrowdMinds.All(m => !m.Seated), "殴られた人も連れも立つ");
        Assert.Contains(by == 0 ? game.Player : game.Cpu, hits, "殴った選手に当たる");
        Assert.DoesNotContain(by == 0 ? game.Cpu : game.Player, hits, "殴っていない選手には当てない");
        return game.CrowdMinds.All(m => m.Shots > 0);
    }

    /// <summary>
    /// 体当たりの衝撃は物理の接触から読む: 選手の体が席の客へぶつかれば（4 m/s）、その選手に腹を立てる。同じ所で構えているだけの選手には怒らない。
    /// </summary>
    [TestMethod]
    public void FighterThrownIntoADiner_IsBlamedForTheBump()
    {
        var venue = VenueCatalog.Get("restaurant");
        venue = venue with { Crowd = [.. venue.Crowd!.Where(c => c.Party is not null).Select(c => c with { Weapon = null })], Starts = [[-0.7f, 0f, 0.65f], [1.5f, 0f, -1.5f]] };
        Crowd.CrowdMind Run(float speed)
        {
            using var game = new BoxingGame(corners: new BoxingCorners("a", _ => new StandGuard(), _ => new StandGuard(), Venue: venue));
            for (var i = 0; i < 30; i++)
            {
                game.Step(default, 1f / 60f);
            }

            foreach (var part in game.Player.AllParts)
            {
                game.World.SetLinearVelocity(part, game.World.GetState(part).LinearVelocity + new Vector3(0f, 0f, speed));
            }

            var mind = game.CrowdMinds[0];
            for (var i = 0; i < 60; i++)
            {
                game.Step(default, 1f / 60f);
            }

            return mind;
        }

        Assert.AreEqual(0f, Run(0f).Grudge, 0.05f, "そばで構えているだけなら怒らない");
        var bumped = Run(4f); // 足で踏ん張って止まる分を見込む
        Assert.IsGreaterThan(0.2f, bumped.Grudge, "倒れ込まれて怒る");
        Assert.AreEqual(0, bumped.Offender, "倒れ込んだ選手のせい");
    }

    /// <summary>連れが殺されれば残った 1 人が怒り、その怒りは一度きりで、時間とともに冷める（死んだ人の頭が最後の危害を伝え続けない）。</summary>
    [TestMethod]
    public void KilledPartner_AngersTheOther_Once()
    {
        var venue = VenueCatalog.Get("restaurant");
        venue = venue with { Crowd = [.. venue.Crowd!.Where(c => c.Party is not null).Select(c => c with { Weapon = null })] };
        using var game = new BoxingGame(corners: new BoxingCorners("a", _ => new StandGuard(), _ => new StandGuard(), Venue: venue));
        game.Step(default, 1f / 60f);
        CrowdFilmProbe.Harm(game, npc: 0, by: 0, damage: 6f);
        game.Step(default, 1f / 240f);
        game.Crowd[0].Die("test");
        CrowdFilmProbe.Harm(game, npc: 0, by: 0, damage: 6f); // 致命の一撃そのもの
        for (var i = 0; i < 30; i++)
        {
            game.Step(default, 1f / 60f);
        }

        var angry = game.CrowdMinds[1].Grudge;
        Assert.IsGreaterThan(0.3f, angry, "連れを殺されて怒る");
        for (var i = 0; i < 5 * 60; i++)
        {
            game.Step(default, 1f / 60f);
        }

        Assert.IsLessThan(angry, game.CrowdMinds[1].Grudge, "新しい危害が無ければ冷める");
    }

    /// <summary>会場の人は 1 人ずつ違う体格・顔・服で、体の重さも体格のとおり違う（見た目と体が同じ箱から出る）。</summary>
    [TestMethod]
    public void EveryoneInTheRestaurant_LooksDifferent()
    {
        var crowd = VenueCatalog.Get("restaurant").Crowd!;
        Assert.IsTrue(crowd.All(c => c.Look is { Clothes: not null, Face: not null }));
        Assert.HasCount(crowd.Count, crowd.Select(c => (c.Look!.Height, c.Look.Muscle)).Distinct());
        Assert.HasCount(crowd.Count, crowd.Select(c => c.Look!.Clothes).Distinct());
        Assert.HasCount(crowd.Count, crowd.Select(c => c.Look!.Face!.Value.GetRawText()).Distinct());
    }

    /// <summary>服の色の綴りの誤り・持てない武器・知らない顔の部品は、会場を読むときに誤りにする。</summary>
    [TestMethod]
    [DataRow("\"Look\": {\"Clothes\": {\"Shirt\": \"red\"}}")]
    [DataRow("\"Look\": {\"Clothes\": {\"Shirt\": null}}")]
    [DataRow("\"Look\": {\"Muscle\": 9}")]
    [DataRow("\"Look\": {\"Face\": {\"parts\": {\"hair\": {\"hair.99\": 1}}}}")]
    [DataRow("\"Weapon\": \"shotgun\"")]
    [DataRow("\"Weapon\": \"katana\"")]
    public void BadLooksAndWeapons_AreRejectedWhenTheVenueIsRead(string field)
    {
        string Json(string extra) => $$"""{"Id": "x", "Name": "x", "Ring": false, "Starts": [[-1, 0, 0], [1, 0, 0]], "Pieces": [{"Name": "floor", "Center": [0, -0.5, 0], "Half": [9, 0.5, 9]}], "Crowd": [{"Role": "diner", "Start": [0, 0, 3], "Seat": 0.4{{extra}}}]}""";
        _ = Venue.FromJson(Json(", \"Weapon\": \"revolver\""));
        Assert.ThrowsExactly<ArgumentException>(() => Venue.FromJson(Json(", " + field)));
    }

    /// <summary>
    /// 同じエネルギーの打撃が壊す体積は、体を粗いセルで表しても選手と同じ桁になる（セルの数でなく体積で受け渡す: <c>BoxingGame.CarveCellRatio</c>）。
    /// 直す前は 8 倍の体積が消えた。
    /// </summary>
    [TestMethod]
    public void TheSameBlow_RemovesNoMoreFlesh_FromACoarseBody()
    {
        using var game = new BoxingGame(corners: Corners(VenueCatalog.Get("restaurant")));
        float Lost(Fighter body)
        {
            var part = body.Voxels!.Parts.First(p => p.Body.BodyId == body.Parts.Chest).Body.Grid;
            var at = game.World.GetState(body.Parts.Chest).Position + new Vector3(0f, 0f, 0.3f);
            var before = part.FilledCount;
            game.Strike(body, body.Parts.Chest, at, -Vector3.UnitZ, 20f, carve: 64f);
            return (before - part.FilledCount) * MathF.Pow(body.Tuning.VoxelSize, 3f);
        }

        var fighter = Lost(game.Player);
        var npc = Lost(game.Crowd[0]);
        Assert.IsGreaterThan(0f, fighter, "選手の体は削れる");
        Assert.IsGreaterThan(0f, npc, "NPC の体も削れる");
        Assert.IsLessThan(2f * fighter, npc, "粗いセルの体も同じ打撃で失う体積は同じ桁");
    }

    /// <summary>NPC の手が当たった分は、選手の受けたダメージの合計には入るが、相手の得点にはならない。選手の拳の当たりは今まで通り得点になる。</summary>
    [TestMethod]
    public void HitsFromAnNpc_HurtTheFighter_ButDoNotScore()
    {
        using var game = new BoxingGame(corners: Corners(VenueCatalog.Get("restaurant")));
        var victim = game.Cpu;
        void Hit(Fighter by) => game.ApplyHit(new HitEvent(by, Hand.Right, victim, HitZone.Body, victim.CenterOfMass, 5f, 3f, 0.5f, 4f), victim.Parts.Chest, -victim.Frame.Forward * 5f);
        Hit(game.Crowd[0]);
        Assert.IsGreaterThan(0f, victim.Condition.TotalDamage, "痛みは受ける");
        Assert.AreEqual(0f, game.ScoredAgainst(victim), 1e-4f, "得点には入らない");
        Hit(game.Player);
        Assert.IsGreaterThan(0f, game.ScoredAgainst(victim), "選手の当たりは得点になる");
    }

    /// <summary>
    /// NPC の腕の関節の保持力は、NPC 自身の体を細かいセルで数えた値で、対戦する選手の体格に依らない（強さは自分の体から、CLAUDE.md §1.7）。粗いセルで数えた値より強い（数え落としを戻している）。
    /// </summary>
    [TestMethod]
    public void NpcShoulders_HoldTheSame_WhoeverFights()
    {
        static float Shoulder(BoxingCorners corners)
        {
            using var game = new BoxingGame(corners: corners);
            var npc = game.Crowd[0];
            var arm = npc.UpperArmId(Hand.Left);
            Assert.IsGreaterThan(npc.Voxels!.JointHold(npc.Parts.Chest, arm), npc.Voxels.JointHoldNow(npc.Parts.Chest, arm));
            return npc.Voxels.JointHoldNow(npc.Parts.Chest, arm);
        }

        var corners = Corners(VenueCatalog.Get("restaurant"));
        Assert.AreEqual(Shoulder(corners), Shoulder(corners with { PlayerBody = new BodyBuild(Height: 1.1f, Muscle: 1.2f) }), "赤の選手の体格を変えても同じ");
    }

    /// <summary>
    /// 押された NPC は倒れて障害物になる: 胸を横へ押す（3 m/s、体当たりほど）と 1 秒以内に倒れ、同じ種で押さなければその 1 秒は立っている（自分で転んだのではない）。
    /// 倒れた店員は持っていたトレイを放し、その後、腰を上げる。
    /// </summary>
    [TestMethod]
    public void ShovedNpc_Falls_DropsWhatItCarries_AndTriesToRise()
    {
        var venue = VenueCatalog.Get("restaurant");
        var waiterIndex = venue.Crowd!.ToList().FindIndex(c => c.Role == VenueExtra.Waiter);
        // まわりの空いた所を歩かせる（店の通り道では、押された体を席と壁が受け止める）。
        venue = venue with { Crowd = [.. venue.Crowd!.Select((c, k) => k != waiterIndex ? c : c with { Start = [-2.8f, 0f, 0.5f], Path = [[-2.8f, 0.5f], [-1.2f, 0.4f]] })] };
        (float FellAt, bool Holds, float Lowest, float LaterHighest) Run(float push)
        {
            using var game = new BoxingGame(corners: Corners(venue));
            var waiter = game.Crowd[waiterIndex];
            for (var i = 0; i < 60; i++)
            {
                game.Step(default, 1f / 60f);
            }

            Assert.IsTrue(waiter.Wields(BoxingGame.WeaponHand));
            Assert.AreEqual(FighterState.Standing, waiter.State);
            foreach (var part in waiter.AllParts)
            {
                game.World.SetLinearVelocity(part, game.World.GetState(part).LinearVelocity + new Vector3(0f, 0f, -push));
            }

            var (fellAt, lowest, highest) = (float.PositiveInfinity, float.MaxValue, float.MinValue);
            for (var i = 1; i <= (push > 0f ? 6 : 1) * 60; i++)
            {
                game.Step(default, 1f / 60f);
                var t = i / 60f;
                fellAt = waiter.State != FighterState.Standing ? MathF.Min(fellAt, t) : fellAt;
                var pelvis = waiter.PelvisPosition.Y - game.Ring.SurfaceHeight;
                if (t < fellAt + 1f)
                {
                    lowest = MathF.Min(lowest, pelvis);
                }
                else
                {
                    highest = MathF.Max(highest, pelvis);
                }
            }

            return (fellAt, waiter.Wields(BoxingGame.WeaponHand), lowest, highest);
        }

        Assert.IsTrue(float.IsPositiveInfinity(Run(0f).FellAt), "押さなければ、その 1 秒は立っている");
        var pushed = Run(3f);
        Assert.IsLessThanOrEqualTo(1f, pushed.FellAt, "押されて 1 秒以内に倒れた");
        Assert.IsFalse(pushed.Holds, "倒れてトレイを放した");
        Assert.IsGreaterThan(pushed.Lowest + 0.1f, pushed.LaterHighest, "倒れた後、腰を 10 cm より上げた");
    }
}
