using System.Numerics;
using MiniRing.Bots;
using MiniRing.Replay;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>
/// 段 S4（レストラン、docs/plans/STAGES_PLAN.md §5）の物理を回す部分: NPC の体（関節で立つ粗いボクセルの体）、店の物、記録の再生。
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
        Assert.AreEqual(venue, data.Header.Corners.Venue);
        var result = ReplayPlayer.Verify(data);
        Assert.IsTrue(result.Reproduced, $"first divergence: {result.FirstDivergence}");
        Assert.IsGreaterThan(2, result.ChecksumsMatched);
    }

    /// <summary>
    /// NPC の体は選手と同じ体の式でボクセルを粗くしただけ: 質量はボクセルの体積から出るので選手とほぼ同じ（見た目の大きさと重さが合う、§1.7）、
    /// セルの数は 1 辺 2 倍で数分の 1。立っている間は脚の関節トルクの層が体を持つ。店員は両手でトレイを持ち、助走の後にトレイの物が載る。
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
            Assert.AreEqual(FighterState.Standing, npc.State, $"{npc.Name} は 2 秒立っている");
            Assert.IsNotNull(npc.LocomotionLayer, $"{npc.Name} は層で立つ");
        }
    }

    /// <summary>
    /// 押された NPC は倒れて障害物になる: 胸を横へ強く押す（3 m/s、体当たりほど）と、関節で立つ体は支えきれずに倒れる。倒れた体は起き上がろうとし続け
    /// （腰が床から上がる向きに動く）、店員なら持っていたトレイを放す。
    /// </summary>
    [TestMethod]
    public void ShovedNpc_Falls_DropsWhatItCarries_AndTriesToRise()
    {
        var venue = VenueCatalog.Get("restaurant");
        using var game = new BoxingGame(corners: Corners(venue));
        var waiterIndex = venue.Crowd!.ToList().FindIndex(c => c.Role == VenueExtra.Waiter);
        var waiter = game.Crowd[waiterIndex];
        for (var i = 0; i < 60; i++)
        {
            game.Step(default, 1f / 60f);
        }

        Assert.IsTrue(waiter.Wields(BoxingGame.WeaponHand));
        foreach (var part in waiter.AllParts)
        {
            game.World.SetLinearVelocity(part, game.World.GetState(part).LinearVelocity + new Vector3(0f, 0f, -3f));
        }

        var fell = false;
        var lowest = float.MaxValue;
        var laterHighest = float.MinValue;
        for (var i = 0; i < 6 * 60; i++)
        {
            game.Step(default, 1f / 60f);
            fell |= waiter.State != FighterState.Standing;
            var pelvis = waiter.PelvisPosition.Y - game.Ring.SurfaceHeight;
            if (i < 90)
            {
                lowest = MathF.Min(lowest, pelvis);
            }
            else
            {
                laterHighest = MathF.Max(laterHighest, pelvis);
            }
        }

        Assert.IsTrue(fell, "押されて倒れた");
        Assert.IsFalse(waiter.Wields(BoxingGame.WeaponHand), "倒れてトレイを放した");
        Assert.IsGreaterThan(lowest, laterHighest, "倒れた後、腰を上げようとした");
    }
}
