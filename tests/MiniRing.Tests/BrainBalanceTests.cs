using System.Numerics;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>脳の働きの不足が、見えと釣り合いの感じ方を落とす（<c>Fighter.BrainBalance.cs</c>、実験。既定は切）。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class BrainBalanceTests
{
    private const float Dt = 1f / 240f;

    private static readonly FighterTuning Linked = FighterTuning.Default with { BrainSway = 0.6f, BrainBalanceLag = 0.3f, BrainStanceShare = 3f, FaintSag = 0f, BrainSightLoss = 1f };

    private static BoxingGame Still(FighterTuning tuning, int seed = 1)
    {
        var still = BotCatalog.Boxer with { Attacks = false, DefenseRate = 0f, Prediction = 0f, Aggression = 0f };
        return new BoxingGame(tuning, seed, new BoxingCorners("still", s => new BoxerBot(still, s), s => new BoxerBot(still, s)));
    }

    private static void Run(BoxingGame game, float seconds, float? concussion = null)
    {
        for (var t = 0f; t < seconds; t += Dt)
        {
            if (concussion is { } c)
            {
                game.Cpu.Concussion = c;
            }

            game.Step(default, Dt);
        }
    }

    [TestMethod]
    public void WithoutTheLinkAConcussionChangesNeitherSightNorTheSenseOfUpright()
    {
        using var game = Still(FighterTuning.Default);
        Run(game, 1f, 0.5f);
        Assert.AreEqual(game.Cpu.Vision, game.Cpu.Sight);
        Assert.AreEqual(Vector2.Zero, game.Cpu.VerticalError);
        Assert.AreEqual(1f, game.Cpu.SteadyReach);
    }

    [TestMethod]
    public void AClearHeadIsNotAffectedByTheLink()
    {
        using var game = Still(Linked);
        Run(game, 1f);
        Assert.AreEqual(VisionState.Healthy, game.Cpu.Sight);
        Assert.AreEqual(Vector2.Zero, game.Cpu.VerticalError);
        Assert.AreEqual(1f, game.Cpu.SteadyReach);
    }

    [TestMethod]
    public void ADeeperConcussionDimsSightAndLowersTheHeightThatCanBeHeld()
    {
        using var game = Still(Linked);
        Run(game, 1f);
        var sight = 1f;
        var reach = 1f;
        foreach (var concussion in new[] { 0.5f, 0.6f, 0.7f })
        {
            game.Cpu.Concussion = concussion;
            Assert.IsTrue(game.Cpu.Sight.Binocular < sight, $"見え {game.Cpu.Sight.Binocular} < {sight}");
            Assert.IsTrue(game.Cpu.SteadyReach < reach, $"高さ {game.Cpu.SteadyReach} < {reach}");
            Assert.AreEqual(VisionState.Healthy, game.Cpu.Vision, "目そのものは傷んでいない（相手から見える目の傷に混ぜない）");
            sight = game.Cpu.Sight.Binocular;
            reach = game.Cpu.SteadyReach;
        }
    }

    [TestMethod]
    public void ADazedFighterLosesTheReflexThatCatchesAFallAndDriftsMoreOnTheFeet()
    {
        // 同じ脳しんとう・同じ種で、つなぎの有無だけを変える。書いた動きは無いので、差は感じ方と立て直しの鈍りから出る。
        (float Recovery, float Drift) Stand(FighterTuning tuning)
        {
            // 歩き回るとふらつきが歩いた距離に埋もれるので、その場に立つだけの体で見る。
            using var game = new BoxingGame(tuning, 5, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
            Run(game, 2f);
            var drift = 0f;
            var last = game.Cpu.CenterOfMass;
            for (var i = 0; i < 40; i++)
            {
                Run(game, 0.1f, 0.5f);
                var now = game.Cpu.CenterOfMass;
                drift += new Vector2(now.X - last.X, now.Z - last.Z).Length();
                last = now;
            }

            return (game.Cpu.RecoveryShare, drift);
        }

        var apart = Stand(FighterTuning.Default);
        var linked = Stand(Linked with { BrainRecoveryLoss = 1.1f });
        Assert.AreEqual(1f, apart.Recovery);
        Assert.IsTrue(linked.Recovery < 0.8f, $"取り戻せる距離の割合 {linked.Recovery}");
        Assert.IsTrue(linked.Drift > 3f * apart.Drift, $"重心の道のり {linked.Drift} > {apart.Drift} m");
    }

    [TestMethod]
    public void TheSameBoutWandersTheSameWay()
    {
        Vector3 Head()
        {
            using var game = Still(Linked, seed: 3);
            Run(game, 1f);
            Run(game, 2f, 0.5f);
            Assert.AreNotEqual(Vector2.Zero, game.Cpu.VerticalError);
            return game.Cpu.HeadPosition;
        }

        Assert.AreEqual(Head(), Head());
    }
}
