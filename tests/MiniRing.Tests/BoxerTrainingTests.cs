using System.Text.Json.Nodes;
using MiniRing.Bots;
using MiniRing.Training;

namespace MiniRing.Tests;

/// <summary>
/// 練習の一歩（<see cref="PunchTrainer"/>、docs/plans/BOXER_TRAINING_PLAN.md）: 変えるのは拳の技の値だけ・範囲の内・個性の重みに従う・決定的・採る門は種のばらつきを越える伸び。
/// 物理を回さない（点は決まった関数で与える）。
/// </summary>
[TestClass]
[TestCategory("L5")]
public sealed class BoxerTrainingTests
{
    /// <summary>決まった点の関数: 値ごとの「良い所」までの近さ（種ごとに少しずらす）。物理の代わり。</summary>
    private static double[] Score(BotStyle style, Technique? technique, int seeds = 6)
    {
        // 技が null（打つ間合い）の一歩は、間合いの「良い所」1.0 腕への近さ。
        var near = technique is { } t
            ? Near(style.Punches.MoveOf(t))
            : -MathF.Abs(style.AttackRange - GoodRange);
        return [.. Enumerable.Range(0, seeds).Select(i => 10d + near + (0.001d * i))];

        static float Near(PunchMove move)
            => -MathF.Abs(move.StepIn - 0.3f) - MathF.Abs(move.Lateral - 0.5f) - MathF.Abs(move.Duration - 0.6f) - MathF.Abs(move.HeadShiftZ - 0.2f);
    }

    private const float GoodRange = 1.0f;

    private static List<TrainingTrial> Train(PunchTrainer trainer, int steps)
    {
        var trials = new List<TrainingTrial>();
        for (var i = 1; i <= steps; i++)
        {
            var proposal = trainer.Propose();
            trials.Add(trainer.Decide(i, proposal, Score(trainer.Current, proposal.Technique), Score(trainer.Candidate(proposal), proposal.Technique)));
        }

        return trials;
    }

    /// <summary>練習で変わるのは拳の技の値（Punches）だけ: それを戻したスタイルは練習の前と同じ（体の強さ・判断の値・個性は変えない）。値は範囲の内、技の正体（前の手か・胴か）は変わらない。</summary>
    [TestMethod]
    public void Training_ChangesOnlyPunchPathValues_WithinTheirRanges()
    {
        var initial = BotCatalog.Style("swarmer");
        var trainer = new PunchTrainer(initial, seed: 7);
        var trials = Train(trainer, 40);
        Assert.IsTrue(trials.Any(t => t.Accepted), "40 回のうち 1 回も採らなかった（決まった点の関数なら良い向きは採るはず）");
        Assert.IsNotEmpty(trainer.Changes());

        var original = initial.Validated();
        var restored = trainer.Current with { Punches = original.Punches, AttackRange = original.AttackRange, NeutralRange = original.NeutralRange };
        Assert.AreEqual(original.ToJson(), restored.ToJson(), "拳の技の値と打つ間合いのほかが変わった");
        var attack = StyleTraining.Range(nameof(BotStyle.AttackRange));
        Assert.IsTrue(trainer.Current.AttackRange >= attack.Min - 1e-6f && trainer.Current.AttackRange <= attack.Max + 1e-6f, $"打つ間合い {trainer.Current.AttackRange}");
        foreach (var technique in Enum.GetValues<Technique>())
        {
            var before = initial.Punches.MoveOf(technique);
            var after = trainer.Current.Punches.MoveOf(technique);
            Assert.AreEqual(before.Lead, after.Lead, technique.ToString());
            Assert.AreEqual(before.ToBody, after.ToBody, technique.ToString());
            foreach (var range in PunchRanges.Tunable)
            {
                var value = PunchMoveValues.Get(after, range.Name);
                Assert.IsTrue(value >= range.Min - 1e-6f && value <= range.Max + 1e-6f, $"{technique}.{range.Name} = {value} が範囲 {range.Min}..{range.Max} の外");
            }
        }
    }

    /// <summary>個性: 鍛えたい技・値の重みが 0 のものは動かさない（人ごとに違う所が育つ）。</summary>
    [TestMethod]
    public void Training_FollowsThePersonality()
    {
        var style = BotCatalog.Style("champion") with
        {
            Training = new TrainingStyle { Focus = new Dictionary<string, float> { ["Cross"] = 1f }, Values = new Dictionary<string, float> { ["StepIn"] = 1f, ["HeadShiftZ"] = 2f } },
        };
        var trainer = new PunchTrainer(style, seed: 3);
        var trials = Train(trainer, 30);
        Assert.IsTrue(trials.All(t => t.Proposal.Technique == Technique.Cross), "鍛えたい技の外を動かした");
        Assert.IsTrue(trials.All(t => t.Proposal.Value is "StepIn" or "HeadShiftZ"), "動かしたい値の外を動かした");

        var champion = new PunchTrainer(BotCatalog.Style("champion"), seed: 3);
        var swarmer = new PunchTrainer(BotCatalog.Style("swarmer"), seed: 3);
        var championPicks = Train(champion, 20).Select(t => t.Proposal.Technique).OfType<Technique>().ToHashSet();
        var swarmerPicks = Train(swarmer, 20).Select(t => t.Proposal.Technique).OfType<Technique>().ToHashSet();
        Assert.IsTrue(championPicks.IsSubsetOf([Technique.Jab, Technique.Cross, Technique.LeadHook]), "チャンピオンの好む技の外");
        Assert.IsTrue(swarmerPicks.IsSubsetOf([Technique.LeadHook, Technique.RearHook, Technique.LeadUppercut, Technique.RearUppercut, Technique.Cross]), "スウォーマーの好む技の外");
    }

    /// <summary>
    /// 打つ間合い（技ごとでない値）も同じ門で育つ: 間合いだけを好む人は間合いだけを動かし（技は null）、範囲の内で点の良い向き（1.0 腕）へ寄る。
    /// 間合いの重みが 0 の人は動かさない（個性）。
    /// </summary>
    [TestMethod]
    public void AttackRange_IsTrainedUnderTheSameGate()
    {
        var swarmer = BotCatalog.Style("swarmer");
        var style = swarmer with { Training = new TrainingStyle { Values = new Dictionary<string, float> { ["AttackRange"] = 1f } } };
        var trainer = new PunchTrainer(style, seed: 5);
        var trials = Train(trainer, 20);
        Assert.IsTrue(trials.All(t => t.Proposal.Technique is null && t.Proposal.Value == "AttackRange"), "間合いの外を動かした");
        var gapBefore = MathF.Abs(style.Validated().AttackRange - GoodRange);
        var gapAfter = MathF.Abs(trainer.Current.AttackRange - GoodRange);
        Assert.IsLessThan(gapBefore, gapAfter, $"間合い {style.Validated().AttackRange} → {trainer.Current.AttackRange} が良い所へ寄らない");
        var original = style.Validated();
        Assert.AreEqual(original.ToJson(), (trainer.Current with { AttackRange = original.AttackRange, NeutralRange = original.NeutralRange }).ToJson(), "間合いの一歩でほかの値が変わった");
        Assert.AreEqual(nameof(BotStyle.AttackRange), trainer.Changes().Single().Value);
        Assert.IsNull(trainer.Changes().Single().Technique);

        var noRange = new PunchTrainer(swarmer with { Training = new TrainingStyle { Values = new Dictionary<string, float> { ["StepIn"] = 1f } } }, seed: 5);
        Assert.IsTrue(Train(noRange, 20).All(t => t.Proposal.Technique is not null), "間合いの重み 0 の人が間合いを動かした");
    }

    /// <summary>同じ種・同じ点なら、同じ一歩の並び（決定的: CLAUDE.md §1.6）。</summary>
    [TestMethod]
    public void Training_IsDeterministic()
    {
        var a = Train(new PunchTrainer(BotCatalog.Style("swarmer"), seed: 11), 25);
        var b = Train(new PunchTrainer(BotCatalog.Style("swarmer"), seed: 11), 25);
        CollectionAssert.AreEqual(a.Select(t => t.ToString()).ToList(), b.Select(t => t.ToString()).ToList());
    }

    /// <summary>採る門: 平均が上がっても、その伸びが種ごとのばらつき（標準誤差の慎重さ倍）より小さければ採らない。慎重さ 0 なら伸びればいつも採る。</summary>
    [TestMethod]
    public void Accepts_OnlyGainsBeyondTheNoise()
    {
        var careful = new PunchTrainer(BotCatalog.Style("champion") with { Training = new TrainingStyle { Caution = 2f } }, seed: 1);
        var bold = new PunchTrainer(BotCatalog.Style("champion") with { Training = new TrainingStyle { Caution = 0f } }, seed: 1);
        double[] before = [10, 10, 10, 10, 10, 10];
        double[] noisy = [12, 8.5, 11.5, 9, 10.8, 9];   // 平均 +0.13、差のばらつきが大きい
        double[] clear = [11, 11.2, 10.9, 11.1, 11, 11.05]; // 平均 +1.04、どの種でも伸びた
        double[] worse = [9.8, 9.9, 9.7, 9.9, 9.8, 9.9];
        Assert.IsFalse(careful.Accepts(before, noisy));
        Assert.IsTrue(careful.Accepts(before, clear));
        Assert.IsTrue(bold.Accepts(before, noisy));
        Assert.IsFalse(bold.Accepts(before, worse));
    }

    /// <summary>教科書の個性の値は読める（JSON の綴りの誤りを黙って無視しない）。</summary>
    [TestMethod]
    public void Personality_IsReadFromTheTextbook_AndBadNamesAreRefused()
    {
        Assert.AreEqual(2, BotCatalog.Style("champion").Training!.Stubbornness);
        Assert.AreEqual(0, BotCatalog.Style("swarmer").Training!.Stubbornness);
        Assert.ThrowsExactly<ArgumentException>(() => new TrainingStyle { Values = new Dictionary<string, float> { ["Strength"] = 1f } }.Validated());
        Assert.ThrowsExactly<ArgumentException>(() => new TrainingStyle { Focus = new Dictionary<string, float> { ["Haymaker"] = 1f } }.Validated());
        var json = JsonNode.Parse(BotCatalog.Style("champion").ToJson())!.AsObject();
        Assert.IsTrue(json.ContainsKey("Training"));
    }
}
