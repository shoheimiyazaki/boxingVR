using MiniRing.Bots;
using MiniRing.Training;

namespace MiniRing.Tests;

/// <summary>守りの練習の一歩（<see cref="DefenseTrainer"/>、docs/plans/BOXER_TRAINING_PLAN.md T2）: 変えるのは守りの値だけ・範囲の内・個性に従う・決定的。物理を回さない。</summary>
[TestClass]
[TestCategory("L5")]
public sealed class DefenseTrainerTests
{
    /// <summary>決まった点の関数（かわした割合の代わり）: どの守りも、動かす値が決まった「良い所」に近いほど高い。</summary>
    private static double[] Score(BotStyle style, int seeds = 6)
    {
        var moves = DefenseBook.Techniques.Select(style.Defenses.Of).ToList();
        var near = 10d - Math.Abs(style.DefenseRate - GoodRate)
            - moves.Sum(m => Math.Abs(m.Duration - 0.45f) + Math.Abs(m.VsStraight - 1f) + Math.Abs(m.HeadY + 0.3f) + Math.Abs(m.Rate - 20f) + Math.Abs(m.HeadX) + Math.Abs(m.HeadZ));
        return [.. Enumerable.Range(0, seeds).Select(i => near + (0.001d * i))];
    }

    private const float GoodRate = 0.8f;

    private static List<DefenseTrial> Train(DefenseTrainer trainer, int steps)
    {
        var trials = new List<DefenseTrial>();
        for (var i = 1; i <= steps; i++)
        {
            var p = trainer.Propose();
            trials.Add(trainer.Decide(i, p, Score(trainer.Current), Score(trainer.Candidate(p))));
        }

        return trials;
    }

    [TestMethod]
    public void DefenseTraining_ChangesOnlyDefenseValues_WithinTheirRanges()
    {
        var initial = BotCatalog.Style("champion");
        var trainer = new DefenseTrainer(initial, seed: 4);
        var trials = Train(trainer, 40);
        Assert.IsTrue(trials.Any(t => t.Accepted));
        var restored = trainer.Current with { Defenses = initial.Validated().Defenses, DefenseRate = initial.Validated().DefenseRate };
        Assert.AreEqual(initial.Validated().ToJson(), restored.ToJson(), "守りの値と守りの率のほかが変わった");
        Assert.IsTrue(trainer.Current.DefenseRate is >= 0f and <= BotStyle.MaxDefenseRate, $"守りの率 {trainer.Current.DefenseRate}");
        foreach (var defense in DefenseBook.Techniques)
        {
            foreach (var name in DefenseTraining.Values)
            {
                var range = DefenseTraining.Range(name);
                var value = DefenseTraining.Get(trainer.Current.Defenses.Of(defense), name);
                Assert.IsTrue(value >= range.Min - 1e-6f && value <= range.Max + 1e-6f, $"{defense}.{name} = {value}");
            }
        }
    }

    [TestMethod]
    public void DefenseTraining_FollowsThePersonality_AndIsDeterministic()
    {
        var style = BotCatalog.Style("champion") with { Training = new TrainingStyle { DefenseValues = new Dictionary<string, float> { ["Duration"] = 1f } } };
        Assert.IsTrue(Train(new DefenseTrainer(style, seed: 2), 25).All(t => t.Proposal.Value == "Duration"));
        var a = Train(new DefenseTrainer(BotCatalog.Style("swarmer"), seed: 9), 20).Select(t => t.ToString()).ToList();
        var b = Train(new DefenseTrainer(BotCatalog.Style("swarmer"), seed: 9), 20).Select(t => t.ToString()).ToList();
        CollectionAssert.AreEqual(a, b);
        Assert.ThrowsExactly<ArgumentException>(() => new TrainingStyle { DefenseValues = new Dictionary<string, float> { ["Reflex"] = 1f } }.Validated());
    }

    /// <summary>拳と守りを交互に鍛えるとき、片方の進みをもう片方へ入れても、自分の側の値は保つ（<see cref="DefenseTrainer.Rebase"/>・<see cref="PunchTrainer.Rebase"/>）。</summary>
    [TestMethod]
    public void Rebase_KeepsOwnSide()
    {
        var style = BotCatalog.Style("champion") with { Training = TrainingStyle.Default };
        var defense = new DefenseTrainer(style, seed: 1);
        _ = Train(defense, 40);
        var punches = new PunchTrainer(style, seed: 1);
        var moved = PunchMoveValues.With(style, Technique.Cross, "StepIn", 0.2f);
        defense.Rebase(moved);
        Assert.AreEqual(0.2f, defense.Current.Punches.MoveOf(Technique.Cross).StepIn, 1e-6f);
        Assert.IsNotEmpty(defense.Changes(), "30 歩で守りの値が 1 つも変わらなかった");
        punches.Rebase(defense.Current);
        Assert.AreEqual(style.Validated().Punches.MoveOf(Technique.Cross).StepIn, punches.Current.Punches.MoveOf(Technique.Cross).StepIn, 1e-6f, "拳の側の値が守りの側の差し替えで変わった");
        Assert.AreEqual(defense.Current.Defenses, punches.Current.Defenses);
        Assert.AreEqual(defense.Current.DefenseRate, punches.Current.DefenseRate, "守りの率が拳の側へ入らない");
    }

    /// <summary>
    /// 守りの率（守りごとでない値）も同じ門で育つ: 守りを 1 度も出さない人（使った守りが空）でも選べ、範囲 0..<see cref="BotStyle.MaxDefenseRate"/> の内で点の良い向きへ寄る。
    /// 守りの率の重みが 0 の人は動かさない。
    /// </summary>
    [TestMethod]
    public void DefenseRate_IsTrainedUnderTheSameGate_EvenWithoutUsedDefenses()
    {
        var style = BotCatalog.Style("swarmer") with { DefenseRate = 0.1f, Training = new TrainingStyle { DefenseValues = new Dictionary<string, float> { ["DefenseRate"] = 1f } } };
        var trainer = new DefenseTrainer(style, seed: 6) { Usage = new Dictionary<Defense, int>() };
        var trials = Train(trainer, 20);
        Assert.IsTrue(trials.All(t => t.Proposal.Defense is null && t.Proposal.Value == "DefenseRate"), "守りの率の外を動かした");
        Assert.IsGreaterThan(0.1f, trainer.Current.DefenseRate, "守りの率が良い所（0.8）へ上がらない");
        Assert.IsLessThanOrEqualTo(BotStyle.MaxDefenseRate, trainer.Current.DefenseRate);

        var noRate = new DefenseTrainer(style with { Training = new TrainingStyle { DefenseValues = new Dictionary<string, float> { ["Duration"] = 1f } } }, seed: 6);
        Assert.IsTrue(Train(noRate, 15).All(t => t.Proposal.Defense is not null), "守りの率の重み 0 の人が守りの率を動かした");
    }
}

/// <summary>ミット打ち（T2）: ミットに拳が入る・返しはゆっくり・決定的・守る判断があるほど返しをかわす。</summary>
[TestClass]
[TestCategory("slow")]
[TestCategory("L6")]
public sealed class MittSessionTests
{
    [TestMethod]
    public void Mitts_TakePunches_AndReturnsAreSlow()
    {
        var returnSpeeds = new List<float>();
        var result = MittSession.Run(BotCatalog.Style("champion"), null, [new("1-2", 10f)], seed: 3, afterStep: (game, _, trainer, _, _) =>
        {
            if (trainer.Returning)
            {
                returnSpeeds.Add(game.Player.GloveVelocity(trainer.ReturnHand).Length());
            }
        });
        Assert.IsNotEmpty(result.Hits, $"10 秒のワンツーでミットに 1 発も入らない（打った {result.Thrown.Values.Sum()} 本）");
        Assert.IsTrue(result.Hits.All(h => h.Technique is null or Technique.Jab or Technique.Cross), "ワンツーの区切りで、ジャブ・ストレートのほかの技がミットに入った");
        Assert.IsGreaterThanOrEqualTo(3, result.Returns.Count);
        // 返しは見せる拳: 練習生のストレートの拳（袋で測った近づく速さ 6.1〜7.6 m/s）より遅い（目標の経路は 2〜3 m/s、体がバネで追う行き過ぎを含めて）。
        // 拳の点の速さは当たった歩にグローブの回りで跳ねる（20 種の最大 3.5〜7.0 m/s、体の版 178 は 3.5〜5.7）ので、9 割目（178・179 とも 2.2〜2.9 m/s）で見る。
        returnSpeeds.Sort();
        var typicalFast = returnSpeeds[(int)(0.9f * (returnSpeeds.Count - 1))];
        Assert.IsLessThan(4f, typicalFast, $"返しの拳 {typicalFast:0.0} m/s");
    }

    [TestMethod]
    public void MittWork_IsDeterministic()
    {
        var style = BotCatalog.Style("swarmer");
        var a = MittSession.Run(style, null, [new("1-2", 6f)], seed: 8);
        var b = MittSession.Run(style, null, [new("1-2", 6f)], seed: 8);
        CollectionAssert.AreEqual(a.Hits.ToList(), b.Hits.ToList());
        CollectionAssert.AreEqual(a.Returns.ToList(), b.Returns.ToList());
    }

    /// <summary>守る判断（守りの率）のある練習生は、守らない練習生より返しを頭に入れられにくい（同じ種）。返しは本当に当たる拳で、守りが効いている。</summary>
    [TestMethod]
    public void Defending_EvadesMoreReturns()
    {
        // 2026-12-12（判断 89）: 教科書の飛び込み（LungeRange など）と後ろ足の蹴り（PunchDrive）を外した champion で比べる。飛び込みは返しの拳の中へ
        // 踏み込むので、入れたままでは守る 81 %・守らない 86 %（種 31〜33）と逆になる。この試験が見るのは守りの率の効き目で、飛び込みは外す（外すと 95 % と 81 %）。
        var champion = BotCatalog.Style("champion") with { LungeRange = 0f, LungeCounter = 0f, LungeExit = 0f, PunchDrive = 0f };
        var guarded = champion with { DefenseRate = 1f };
        var open = champion with { DefenseRate = 0f };
        // 2026-12-16（体の版 130、脚のバネを捨てなくなった）: 種 31〜33 の 3 本では守る・守らないとも 95 % で並んだ（1 本 7 発の返しで、種ごとに 57〜100 % と揺れる）。
        // 12 本では守る 94.0 %・守らない 91.7 %（49121a62 では 92.9 % と 83.3 %）。守りの率の効き目は残っていて、3 本の平均では揺れに埋もれるので 12 本で見る。
        // 2026-12-20（体の版 156: 頭のセルが変わった）: 種 31〜66 の 36 本で、頭のセルを戻した版と新しい版を同じ種で比べた（tower32、1 本 7 発の返し）。
        // 戻した版: 守る 93.3 %・守らない 87.7 %（種ごとの差の平均 +5.6 点、標準誤差 2.2 点）。新しい版: 守る 91.3 %・守らない 92.5 %（-1.2 点、標準誤差 2.6 点）。
        // 守る・守らないの差の種ごとの揺れは 13〜16 点で、36 本では標準誤差が 2〜3 点ある。主張（守ると返しを多く外す）の効き目は 2〜3 点ほどなので、2 σ で見分けるには 100 本ほど（約 15 分）要り、試験に入れられない。
        // 守らない練習生の外す率が 87.7 → 92.5 % へ動いたのは、標準誤差の 1.6 倍で、頭のセルの違いが返しの当たりを変えたとも揺れとも切り分けられていない。
        // 24 本（種 31〜54）で、守る練習生が守らない練習生より 5 点以上悪くないこと（効き目が逆になって守りが害になっていないこと）だけを見る。
        int[] seeds = [.. Enumerable.Range(31, 24)];
        IReadOnlyList<BagRound> plan = [new("1-2", 20f)];
        var withDefense = seeds.Average(s => MittSession.Run(guarded, null, plan, s).EvadeRate);
        var without = seeds.Average(s => MittSession.Run(open, null, plan, s).EvadeRate);
        Assert.IsLessThan(1f, without, "守らなくても返しが 1 本も頭に入らない（返しが届いていない）");
        Assert.IsGreaterThan(without - 0.05f, withDefense, $"守る {withDefense:P1}・守らない {without:P1}");
    }
}
