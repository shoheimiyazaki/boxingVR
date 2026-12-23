using System.Numerics;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>脳の働きの不足が、見えと釣り合いの感じ方を落とす（<c>Fighter.BrainBalance.cs</c>、既定は入り（2026-12-23））。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class BrainBalanceTests
{
    private const float Dt = 1f / 240f;

    private static readonly FighterTuning Linked = FighterTuning.Default;

    private static readonly FighterTuning Apart = FighterTuning.Default with { BrainSway = 0f, BrainBalanceLag = 0f, BrainStanceShare = 1f, BrainRecoveryLoss = 0f, BrainSightLoss = 0f, BrainRighting = 0f, BrainBrace = 0f, BrainSteadySag = 1f, FaintSag = 0.25f };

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
        using var game = Still(Apart);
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

        var apart = Stand(Apart);
        var linked = Stand(Linked);
        Assert.AreEqual(1f, apart.Recovery);
        Assert.IsTrue(linked.Recovery < 0.8f, $"取り戻せる距離の割合 {linked.Recovery}");
        Assert.IsTrue(linked.Drift > 3f * apart.Drift, $"重心の道のり {linked.Drift} > {apart.Drift} m");
    }

    [TestMethod]
    public void NoticingTheFall_ThrowsTheBodyBackFasterThanItDrifted_AndTheEffortRaisesTheTone()
    {
        // 流れるだけの体（気づかない）と、崩れかけに気づいて踏ん張る体。同じ揺れの種で、上体の傾きが戻る最大の速さと、張りの最大を比べる。
        (float Back, float Tone) Stand(FighterTuning tuning)
        {
            using var game = new BoxingGame(tuning, 5, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
            Run(game, 2f);
            var (back, tone) = (0f, 0f);
            float Tilt() => MathF.Acos(Math.Clamp(Vector3.Transform(Vector3.UnitY, game.Cpu.TorsoOrientation).Y, -1f, 1f));
            Run(game, 0.5f, 0.5f); // 与えた直後の沈みは数えない
            var last = Tilt();
            for (var i = 0; i < 50; i++)
            {
                Run(game, 0.1f, 0.5f);
                var now = Tilt();
                back = MathF.Max(back, last - now);
                tone = MathF.Max(tone, game.Cpu.Tone);
                last = now;
            }

            return (back, tone);
        }

        var drifting = Stand(Linked with { BrainRighting = 0f, BrainBrace = 0f, BrainSteadySag = 1f });
        var striving = Stand(Linked);
        Assert.IsTrue(striving.Back > 1.5f * drifting.Back, $"0.1 秒に戻した傾き {striving.Back} > 1.5 × {drifting.Back} rad");
        Assert.IsTrue(striving.Tone > drifting.Tone + 0.1f, $"張り {striving.Tone} > {drifting.Tone}");
    }

    [TestMethod]
    public void AnUnconsciousBodyCannotBraceItself()
    {
        using var game = new BoxingGame(Linked, 5, new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        Run(game, 2f);
        Run(game, 1f, 0.5f);
        var awake = game.Cpu.Tone;
        game.Cpu.Concussion = 1f;
        Assert.AreEqual(0f, game.Cpu.Tone, $"意識があるときの張り {awake}");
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

    /// <summary>再発防止: 意識の腰落ちを <c>SteadyReach</c> へ移したとき、腹の臓器の傷みで腰が落ちる分まで、立っている体から消えていた。</summary>
    [TestMethod]
    public void AHurtLiverStillLowersTheHips_WhenTheHeadIsClear()
    {
        using var game = Still(Linked);
        Run(game, 1f);
        var f = game.Cpu;
        Assert.AreEqual(1f, f.StandReach, 1e-3f);
        // 肋骨の下（肝臓のあたり）の打撲だけを与える。押さないので、姿勢は立ったまま。
        var liver = f.ChestPosition + (f.Frame.Forward * f.HalfExtents.Chest.Z) + (f.Frame.Right * (0.6f * f.HalfExtents.Chest.X)) - (Vector3.UnitY * (0.9f * f.HalfExtents.Chest.Y));
        f.Voxels!.Bruise(liver, 400f, FighterTuning.Default.BruisePerJoule, FighterTuning.Default.BruiseFalloff);
        Run(game, 0.05f);
        Assert.IsLessThan(0.9f, f.CoreTone, "肝臓が効いている");
        Assert.AreEqual(1f, f.SteadyReach, "頭ははっきりしている");
        Assert.IsLessThan(0.99f, f.StandReach, "腹の分だけ腰が落ちる");
    }

    /// <summary>床に手と膝を着いた体は感じ方が狂わず、立ち上がってから戻ってくる（起き上がりが、立つ体の腰落ちで止まらない）。</summary>
    [TestMethod]
    public void OnTheFloorTheSenseOfUprightIsTrue_AndTheSwayComesBackOnTheFeet()
    {
        using var game = Still(Linked);
        Run(game, 1f, 0.55f);
        var f = game.Cpu;
        Assert.IsGreaterThan(0.7f, f.OnFeet);
        Assert.AreNotEqual(Vector2.Zero, f.VerticalError);
        Run(game, 3f, 0.97f);
        Assert.AreNotEqual(FighterState.Standing, f.State);
        Assert.AreEqual(0f, f.OnFeet);
        Assert.AreEqual(Vector2.Zero, f.VerticalError);
        Assert.AreEqual(1f, f.SteadyReach);
        Assert.AreEqual(1f, f.RecoveryShare);
    }
}
