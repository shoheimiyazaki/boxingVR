using MiniRing.Bots;
using MiniRing.Training;

namespace MiniRing.Tests;

/// <summary>
/// サンドバッグ（docs/plans/BOXER_TRAINING_PLAN.md T1）: 袋は練習の場面だけにある（試合の世界は変わらない）・袋打ちは決定的・体のバネを乗せた拳ほど袋へ大きな運動量が入る（物理）。
/// </summary>
[TestClass]
[TestCategory("slow")]
[TestCategory("L6")]
public sealed class HeavyBagTests
{
    /// <summary>試合（練習の場面を指定しない）には袋が無く、相手の見え方にも出ない。練習の場面だけに吊られる。</summary>
    [TestMethod]
    public void TheBag_ExistsOnlyInTheTrainingScene()
    {
        using (var bout = new BoxingGame(seed: 3))
        {
            Assert.IsNull(bout.Bag);
            Assert.IsNull(bout.CpuSense.Bag);
        }

        using var training = new BoxingGame(seed: 3, corners: BagSession.Corners(new CoachControl()));
        Assert.IsNotNull(training.Bag);
        Assert.IsNotNull(training.CpuSense.Bag);
        // 吊られて静止している: 袋の中心は吊りの点の真下。
        var bag = training.Bag!;
        Assert.AreEqual(bag.Pivot.X, bag.State.Position.X, 0.02f);
        Assert.AreEqual(bag.Pivot.Z, bag.State.Position.Z, 0.02f);
        Assert.IsLessThan(bag.Pivot.Y, bag.State.Position.Y);
    }

    /// <summary>同じスタイル・予定・種なら、袋に入った拳の並びはビット単位で同じ（CLAUDE.md §1.6）。</summary>
    [TestMethod]
    public void BagWork_IsDeterministic()
    {
        var style = BotCatalog.Style("champion");
        IReadOnlyList<BagRound> plan = [new("1-2", 6f)];
        var a = BagSession.Run(style, null, plan, seed: 5);
        var b = BagSession.Run(style, null, plan, seed: 5);
        Assert.IsNotEmpty(a.Punches, "6 秒のワンツーで袋に 1 発も入らなかった");
        CollectionAssert.AreEqual(a.Punches.ToList(), b.Punches.ToList());
    }

    /// <summary>
    /// 回帰（2026-12-11）: 1 発の拳の速さは、触れる前の歩の近づく速さ。触れた歩の後の速さは接触がもう拳を止めているので小さく、
    /// それを使うと本当の拳が 1 m/s を割って数えられなかった。測りの速さ = 触れる前の歩の値、そして触れた歩の後の値より平均で大きい。
    /// </summary>
    [TestMethod]
    public void PunchSpeed_IsTakenBeforeContact()
    {
        var approach = new Dictionary<(int Step, Hand Hand), float>();
        var steps = 0;
        var result = BagSession.Run(BotCatalog.Style("champion"), null, [new("2", 8f)], seed: 9, afterStep: (game, _, _, _) =>
        {
            steps++;
            foreach (var hand in new[] { Hand.Left, Hand.Right })
            {
                approach[(steps, hand)] = BagMeter.ApproachSpeed(game.Cpu, hand, game.Bag!.State);
            }
        });
        Assert.IsNotEmpty(result.Punches);
        var after = new List<float>();
        foreach (var punch in result.Punches)
        {
            var step = (int)MathF.Round(punch.Time / BagSession.Dt);
            Assert.AreEqual(approach[(step - 1, punch.Hand)], punch.Speed, 1e-5f, $"t={punch.Time}");
            after.Add(approach[(step, punch.Hand)]);
        }

        Assert.IsGreaterThan(after.Average(), result.Punches.Average(p => p.Speed), "触れた歩の後の方が速い: 接触の前を測れていない");
    }

    /// <summary>
    /// 体のバネを乗せた拳（溜め・後ろ足の蹴り・体を先に動かす・引き手）は、乗せない拳より袋へ大きな運動量を入れる（体から拳へ移るエネルギー: docs/BOXING.md）。
    /// 威力の倍率は無く、違いは入力の経路だけ。同じ種の 3 つで、袋に入った 1 発の平均の力積を比べる。
    /// </summary>
    [TestMethod]
    public void BodyDrive_PutsMoreMomentumIntoTheBag()
    {
        var champion = BotCatalog.Style("champion");
        var driven = champion with { Telegraph = BotStyle.MaxTelegraph, PunchDrive = 1f, Hikite = 1f, BodyLead = BotStyle.MaxBodyLead };
        var armOnly = champion with { Telegraph = 0f, PunchDrive = 0f, Hikite = 0f, BodyLead = 0f };
        IReadOnlyList<BagRound> plan = [new("2", 10f)];
        int[] seeds = [21, 22, 23];
        var withBody = seeds.Select(s => BagSession.Run(driven, null, plan, s)).SelectMany(r => r.Of(Technique.Cross)).ToList();
        var armsOnly = seeds.Select(s => BagSession.Run(armOnly, null, plan, s)).SelectMany(r => r.Of(Technique.Cross)).ToList();
        Assert.IsNotEmpty(withBody);
        Assert.IsNotEmpty(armsOnly);
        var drivenImpulse = withBody.Average(p => p.Impulse);
        var armImpulse = armsOnly.Average(p => p.Impulse);
        Assert.IsGreaterThan(armImpulse, drivenImpulse, $"体を乗せた拳 {drivenImpulse:0.0} N·s、腕だけ {armImpulse:0.0} N·s");
    }
}
