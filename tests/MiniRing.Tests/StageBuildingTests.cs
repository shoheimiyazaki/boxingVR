using System.Numerics;
using MiniRing.Bots;
using MiniRing.Replay;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>
/// 段 S1（docs/plans/STAGES_PLAN.md §2）の物理を回す部分: 部屋もリングも無い足場の会場（建設中のビル）の試合と再生、
/// 高い所から落ちた体の壊れ方（落差と床の材質）、場から落ちきったら終わる決まり。速い部分は <see cref="StageTerrainTests"/>。
/// どれも物理の不変量（順序・単調）で確かめ、測った値の写しは持たない（CLAUDE.md §4.5）。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class StageBuildingTests
{
    private const float Dt = 1f / 240f;

    /// <summary>
    /// 足場だけの会場の試合: 部屋とリングを作らず、両者は始めの立ち位置（床の上）に立って向き合い、記録 → 再生で全チェックサムがビット単位で一致する。
    /// </summary>
    [TestMethod]
    public void BuildingMatch_StartsOnTheDeck_AndReplays()
    {
        var venue = VenueCatalog.Get("building");
        var corners = BotCatalog.Corners("boxer") with { RedBotStyle = BotCatalog.Swarmer, Venue = venue };
        using var game = new BoxingGame(corners: corners);
        Assert.IsFalse(game.HasRing);
        Assert.IsEmpty(game.Ring.Visuals, "リングの見た目を作らない");
        var deck = game.Ring.SurfaceHeight;
        using var stream = new MemoryStream();
        using (var recorder = new ReplayRecorder(stream, game, "test"))
        {
            for (var i = 0; i < ReplayRecorder.ChecksumInterval * 4; i++)
            {
                recorder.Step(game, default, 1f / 60f);
            }
        }

        Assert.IsGreaterThan(deck + 0.6f, game.Player.PelvisPosition.Y, "赤は床の上に立っている");
        Assert.IsGreaterThan(deck + 0.6f, game.Cpu.PelvisPosition.Y, "青は床の上に立っている");
        var data = ReplayFile.Read(new MemoryStream(stream.ToArray()));
        Assert.AreEqual(venue, data.Header.Corners.Venue);
        var result = ReplayPlayer.Verify(data);
        Assert.IsTrue(result.Reproduced, $"first divergence: {result.FirstDivergence}");
        Assert.IsGreaterThan(2, result.ChecksumsMatched);
    }

    /// <summary>
    /// 高い所から落ちた体は、落差と床の材質で連続に傷む（同じ式: GRAPPLING.md §9.1 の床の衝撃と、打撲の上限を越えた分の臓器の裂け）:
    /// コンクリートへ 2 m は立てて意識がある・高いほど床の衝撃のエネルギーが大きい・30 m は死ぬ・同じ 30 m でもネットの上なら生きている。
    /// 落ちきって止まったら場の外（<see cref="Venue.OutBelow"/>）でラウンドが終わる。
    /// </summary>
    [TestMethod]
    public void Falls_DamageGrowsWithHeight_AndSofterGroundSaves()
    {
        var low = Drop(2f, SurfaceMaterials.Concrete);
        var mid = Drop(8f, SurfaceMaterials.Concrete);
        var high = Drop(30f, SurfaceMaterials.Concrete);
        var net = Drop(30f, SurfaceMaterials.Net);
        Assert.IsFalse(low.Dead, "2 m は死なない");
        Assert.IsTrue(low.CanStand, "2 m は立てる");
        Assert.IsGreaterThan(0.5f, low.Consciousness, "2 m は意識がある");
        Assert.IsLessThan(mid.Energy, low.Energy, "8 m は 2 m より強く打つ");
        Assert.IsLessThan(high.Energy, mid.Energy, "30 m は 8 m より強く打つ");
        Assert.IsTrue(high.Dead, "コンクリートへ 30 m は死ぬ");
        Assert.IsFalse(net.Dead, "ネットへ 30 m は生きている");
        Assert.IsLessThan(high.Energy, net.Energy, "ネットは体へ返す衝撃が小さい");
    }

    /// <summary>場の外（<see cref="Venue.OutBelow"/>）: 落ちきって止まったら「FELL」でラウンドが終わる。落ちている途中では決めない（死んだかどうかを決める前に終わらない）。</summary>
    [TestMethod]
    public void FallingOffTheStage_EndsTheRoundOnceSettled()
    {
        var fall = Drop(2f, SurfaceMaterials.Concrete, outBelow: 1f);
        StringAssert.Contains(fall.Call, "FELL");
        Assert.IsFalse(fall.Dead);
    }

    private readonly record struct Fall(bool Dead, bool CanStand, float Consciousness, float Energy, string Call);

    /// <summary>高さ <paramref name="height"/> の台の端から歩いて落ち、材質 <paramref name="material"/> の床で止まってから 5 秒（場の外の決まりがあれば、それで終わるまで）。</summary>
    private static Fall Drop(float height, SurfaceMaterial material, float? outBelow = null)
    {
        var venue = new Venue("drop", "Drop",
        [
            new VenuePiece("ledge", [-1.5f, height - 0.15f, 0f], [1.5f, 0.15f, 1f], Material: "steel"),
            new VenuePiece("floor", [5f, -0.25f, 0f], [10f, 0.25f, 6f], Material: material.Name),
        ], Ring: false, Starts: [[-0.4f, height, 0f], [12f, 0f, 0f]], OutBelow: outBelow).Validated();
        var corners = new BoxingCorners("stand", _ => new StandGuard(), _ => new WalkOff()) with { Venue = venue };
        using var game = new BoxingGame(seed: 2, corners: corners);
        var red = game.Player;
        var energy = 0f;
        game.Landed += i => energy += i.Fighter == red ? i.Energy : 0f;
        var call = "";
        var limit = 3f + MathF.Sqrt(2f * height / 9.81f) + 5f;
        for (var t = 0f; t < limit && call.Length == 0; t += Dt)
        {
            game.Step(default, Dt);
            call = game.RoundOver ? game.Message : "";
        }

        return new Fall(red.IsDead, red.CanStand, red.Consciousness, energy, call);
    }

    /// <summary>相手の方へ（前へ）歩き続ける入力元。</summary>
    private sealed class WalkOff : IFighterControl
    {
        private readonly IntentControl _inner = new();

        public FighterCommand Read(in FighterSense sense, float dt)
        {
            _inner.Input = new FighterIntent(new Vector2(0f, 1f));
            return _inner.Read(sense, dt);
        }
    }
}
