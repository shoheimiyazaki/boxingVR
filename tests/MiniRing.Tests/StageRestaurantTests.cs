using System.Numerics;
using MiniRing.Bots;
using MiniRing.Diagnostics;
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
        BitConverter.GetBytes(25).CopyTo(old, 4); // 記録の形式の版（"MRRP" の次）: 並びは同じで、NPC の体と頭が違った版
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
    /// 戦いの真ん中に立つ野次馬（輪 0.5 m、2 人の間）を置き、20 秒打ち合わせて、NPC が打たれた当たりが出ることを確かめる。
    /// </summary>
    [TestMethod]
    public void FightersHittingAnNpc_DoNotBreakTheMatch()
    {
        // NPC に当たるかは種しだい（2026-12-22、体の版 157 仮: 種 1〜8 の当たりは 7・0・1・1・3・0・0・1、前の体 34bd4443 でも 1・1・1・1・1・0・1・0）。
        // 1 つの種では当たらない回があるので、種 1〜3 を足して見る（見たいのは当たった後も試合が落ちないこと）。
        var venue = VenueCatalog.Get("restaurant") with { Crowd = [new VenueExtra(VenueExtra.Onlooker, [0f, 0f, 0.05f], Ring: 0.5f)] };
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

        Assert.IsGreaterThan(0, npcHits, "戦いの真ん中に立つ NPC は選手の拳か蹴りを受ける");
    }

    [TestMethod]
    public void CrowdBodies_WeighLikeFighters_WithFewerCells()
    {
        var venue = VenueCatalog.Get("restaurant");
        using var game = new BoxingGame(corners: Corners(venue));
        var cells = static (Fighter f) => f.Voxels!.Parts.Sum(p => p.Body.Grid.FilledCount);
        foreach (var npc in game.Crowd)
        {
            Assert.AreEqual(game.Player.TotalMass, npc.TotalMass, 0.15f * game.Player.TotalMass, $"{npc.Name} の重さは選手と同じ体の体積から");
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
    /// NPC は立つときの近道を使わない（2026-12-23、ユーザーの指定）: 立っている間、体を立たせる・運ぶ・回すために外から足した力とモーメントは 0（釣り合いの帳簿
    /// <see cref="BalanceLedger"/> の近道の合計）で、床の力だけが体を支える。同じ帳簿で、選手（ホバーの体）には近道の力が出ている（帳簿が見落としていないことの対照）。
    /// </summary>
    [TestMethod]
    public void StandingNpcs_AreHeldUpOnlyByTheFloor()
    {
        using var game = new BoxingGame(corners: Corners(VenueCatalog.Get("restaurant")));
        var npcs = game.Crowd.Select((npc, k) => (Npc: npc, Ledger: new BalanceLedger(game, g => g.Crowd[k]))).ToList();
        using var control = new BalanceLedger(game, g => g.Player);
        var ghost = 0f;
        var fighterGhost = 0f;
        var standing = 0;
        try
        {
            for (var i = 1; i <= 8 * 240; i++)
            {
                var before = npcs.Select(n => n.Npc.State == FighterState.Standing).ToArray();
                game.Step(default, 1f / 240f);
                for (var k = 0; k < npcs.Count; k++)
                {
                    if (npcs[k].Ledger.Record(i / 240f, 1f / 240f) is { } frame && before[k] && npcs[k].Npc.State == FighterState.Standing)
                    {
                        standing++;
                        ghost = MathF.Max(ghost, (frame.GhostForce.Length() + frame.GhostMoment.Length()) / frame.Weight);
                    }
                }

                fighterGhost = MathF.Max(fighterGhost, control.Record(i / 240f, 1f / 240f) is { } own ? own.GhostForce.Length() / own.Weight : 0f);
            }
        }
        finally
        {
            npcs.ForEach(n => n.Ledger.Dispose());
        }

        Assert.IsGreaterThan(240, standing, "立っている歩を見ている");
        Assert.IsGreaterThan(0.05f, fighterGhost, "選手の体には近道の力が出ている（帳簿の対照）");
        Assert.IsLessThan(0.01f, ghost, "立っている NPC に外から足した力・モーメントは無い");
    }

    /// <summary>
    /// NPC は歩き出すとすぐ転び、また起きてくる（2026-12-23、ユーザーの指定）: 選手のいない所で道を歩くだけの店員 3 人が、20 秒の間に全員 1 度は倒れ、少なくとも 1 人は立ち上がる。
    /// 転んだだけでは体は壊れない（骨・関節が切れない。粗いセルの体が同じ衝撃で 8 倍の体積を失い、1 度転んだだけで両腕が落ちていた不具合の再発防止）。
    /// </summary>
    [TestMethod]
    public void Npcs_FallOnTheirOwn_RiseAgain_AndDoNotFallApart()
    {
        VenueExtra Walker(float z) => new(VenueExtra.Waiter, [-3f, 0f, z], [[-3f, z], [3f, z]], Pace: 1.5f);
        var venue = VenueCatalog.Get("restaurant") with { Pieces = [new VenuePiece("floor", [0f, -0.5f, 0f], [30f, 0.5f, 30f])], Props = [], Crowd = [Walker(5f), Walker(7f), Walker(9f)] };
        using var game = new BoxingGame(corners: Corners(venue));
        var fell = new bool[game.Crowd.Count];
        var rises = 0;
        var up = Enumerable.Repeat(true, fell.Length).ToArray();
        var broken = 0;
        for (var i = 0; i < 20 * 60; i++)
        {
            game.Step(default, 1f / 60f);
            broken += game.BrokenBones.Count(b => game.Crowd.Contains(b.Victim)) + game.RecentSevers.Count(s => game.Crowd.Contains(s.Victim)); // 肩からちぎれた腕は骨の折れに入らない
            for (var k = 0; k < fell.Length; k++)
            {
                var stands = game.Crowd[k].State == FighterState.Standing;
                fell[k] |= !stands;
                rises += !up[k] && stands ? 1 : 0;
                up[k] = stands;
            }
        }

        Assert.IsTrue(fell.All(f => f), "誰も押さなくても、歩けば転ぶ");
        Assert.IsGreaterThan(0, rises, "転んだ人は起き上がる");
        Assert.AreEqual(0, broken, "転んだだけでは骨も関節も切れない");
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

    /// <summary>
    /// 客は手の届く所へ来た選手を両手で突き飛ばし、手は選手の胴か頭に触れる所まで届く（ダメージの出る当たりにはなっていない: docs/DEBT.md。踏み込めない体なので、その場から届く距離でだけ手を出す。踏み込む体の距離のままでは 0.3 m 手前で空を切った）。
    /// </summary>
    [TestMethod]
    public void Onlookers_ShoveTheFighters_WithinArmsReach()
    {
        var venue = VenueCatalog.Get("restaurant") with { Crowd = [new VenueExtra(VenueExtra.Onlooker, [-1f, 0f, 0.7f], Ring: 0.6f, Temper: 1f), new VenueExtra(VenueExtra.Onlooker, [1f, 0f, 0.7f], Ring: 0.6f, Temper: 1f)] };
        var shoves = 0;
        var nearest = float.MaxValue;
        foreach (var seed in new[] { 1, 2, 3 })
        {
            using var game = new BoxingGame(seed: seed, corners: Corners(venue));
            for (var i = 0; i < 10 * 60; i++)
            {
                game.Step(default, 1f / 60f);
                for (var k = 0; k < game.Crowd.Count; k++)
                {
                    if (game.CrowdMinds[k].Act != MiniRing.Crowd.CrowdAct.Shove)
                    {
                        continue;
                    }

                    var hands = new[] { game.Crowd[k].GloveCenter(Hand.Left), game.Crowd[k].GloveCenter(Hand.Right) };
                    nearest = MathF.Min(nearest, game.AllFighters.SelectMany(f => new[] { f.Parts.Chest, f.Parts.Pelvis, f.Parts.Head }).Min(p => hands.Min(h => Vector3.Distance(h, game.World.GetState(p).Position))));
                }
            }

            shoves += game.CrowdMinds.Sum(m => m.Shoves);
        }

        Assert.IsGreaterThan(0, shoves, "手の届く所へ来た選手を突き飛ばす");
        Assert.IsLessThan(0.3f, nearest, "突き出した手は選手の胴か頭に触れる所まで届く（部位の中心まで、部位の半分の厚み ＋ 拳）");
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
