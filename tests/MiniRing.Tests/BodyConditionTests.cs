using System.Numerics;
using System.Text.Json.Nodes;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels;
using MiniRing.Body;
using MiniRing.Characters;
using MiniRing.Materials;
using MiniRing.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// 体の組織の状態（docs/plans/BODY_CONDITION_PLAN.md、2026-12-09）: 係数は組織の材料と働きの値で、読み込みの境界で検証し、材質の表と働きの倍率へ 1 か所で入る。
/// 状態が無い体は今の体と同じ（同じビルドの中の比較。金型は持たない）。
/// </summary>
[TestClass]
[TestCategory("L1")]
public sealed class BodyConditionTests
{
    private static readonly string[] Shipped = ["osteoporosis", "heart-failure", "trained-heart"];

    private static BodyBuild With(params string[] ids) => BodyBuild.Standard with { Condition = BodyConditions.Combine(ids, TissueCondition.None) };

    [TestMethod]
    public void TheBundles_LoadAsData_WithTheirSources()
    {
        var ids = BodyConditions.Entries.Select(e => e.Id).ToList();
        CollectionAssert.IsSubsetOf(Shipped, ids);
        foreach (var entry in BodyConditions.Entries)
        {
            Assert.IsNotEmpty(entry.Sources, $"{entry.Id}: 係数の出典");
            Assert.IsFalse(entry.Tissues.IsNone, $"{entry.Id}: 係数がある");
        }
    }

    [TestMethod]
    public void NoCondition_IsTheCurrentBody()
    {
        Assert.AreSame(BoxerAnatomy.Palette, BoxerBody.PaletteFor(BodyBuild.Standard), "状態が無ければ材質の表は今のまま");
        Assert.AreEqual(TissuePhysiology.Human, TissuePhysiology.Of(BodyBuild.Standard));
        var alien = BodyBuild.ForPlan(BodyPlan.Quadruped);
        Assert.AreEqual(TissuePhysiology.Alien, TissuePhysiology.Of(alien), "エイリアンの働きの値は体の作りのデータから（名前の表から引いていた値と同じ）");
        Assert.AreEqual(new TissuePhysiology(4f, 1000f, 1000f, 1000f, 1000f, 3f), TissuePhysiology.Alien, "2026-12-09 まで名前の表にあった値");

        // 係数 1 の道（人の値 × 1 × 相似の倍率）は、今の材質の値とビット単位で同じ: 係数を掛けても掛けなくても体は変わらない。
        Assert.AreEqual(MaterialTable.Bone, MaterialTable.Conditioned(MaterialTable.HumanBone, MaterialFactors.Identity));
        Assert.AreEqual(MaterialTable.Muscle, MaterialTable.Conditioned(MaterialTable.HumanMuscle, MaterialFactors.Identity));
        Assert.AreEqual(MaterialTable.Skin, MaterialTable.Conditioned(MaterialTable.HumanSkin, MaterialFactors.Identity));
        Assert.AreEqual(MaterialTable.Organ, MaterialTable.Conditioned(MaterialTable.HumanOrgan, MaterialFactors.Identity));
        Assert.AreEqual(MaterialTable.Brain, MaterialTable.Conditioned(MaterialTable.HumanBrain, MaterialFactors.Identity));
        Assert.AreEqual(MaterialTable.Cord, MaterialTable.Conditioned(MaterialTable.HumanCord, MaterialFactors.Identity));
        Assert.AreEqual(MaterialTable.HandBone, MaterialTable.Conditioned(MaterialTable.HumanHand with { Density = MaterialTable.HumanBone.Density }, MaterialFactors.Identity));
    }

    [TestMethod]
    public void Osteoporosis_LightensAndWeakensOnlyTheBone()
    {
        var before = BoxerAnatomy.Palette;
        var after = BoxerBody.PaletteFor(With("osteoporosis"));
        foreach (var bone in new[] { BoxerAnatomy.Bone })
        {
            var b = before[bone].MechanicsOrDefault;
            var a = after[bone].MechanicsOrDefault;
            Assert.IsLessThan(b.Density, a.Density, "骨が軽い");
            Assert.IsLessThan(b.Strength, a.Strength, "骨が潰れやすい");
            Assert.IsLessThan(b.Tensile!.Value, a.Tensile!.Value, "骨が曲げで折れやすい");
            Assert.AreEqual(before[bone].Name, after[bone].Name);
            Assert.AreEqual(before[bone].Color, after[bone].Color, "見た目は同じ");
        }

        foreach (var other in new[] { BoxerAnatomy.Skin, BoxerAnatomy.Muscle, BoxerAnatomy.Heart, BoxerAnatomy.Brain, BoxerAnatomy.RedGlove, BoxerAnatomy.Iron })
        {
            Assert.AreEqual(before[other], after[other], $"骨でない材質 {before[other].Name} は同じ");
        }

        Assert.AreEqual(TissuePhysiology.Human, TissuePhysiology.Of(With("osteoporosis")), "骨の状態は心肺・筋の働きを変えない");
    }

    [TestMethod]
    public void Bundles_Multiply_AndReachTheWork()
    {
        var both = TissuePhysiology.Of(With("heart-failure", "trained-heart"));
        Assert.AreEqual(0.45f * 1.25f, both.HeartPower, 1e-6f, "状態の束は掛け合わさる");
        Assert.AreEqual(0.45f, TissuePhysiology.Of(With("heart-failure")).HeartPower);
        var alien = BodyBuild.ForPlan(BodyPlan.Quadruped) with { Condition = BodyConditions.Get("heart-failure").Tissues };
        Assert.AreEqual(1000f * 0.45f, TissuePhysiology.Of(alien).HeartPower, 1e-3f, "体の作りの値 × 状態の係数（種族で分けない）");
    }

    /// <summary>同じ押しで、骨粗鬆症の前腕の骨が先に折れる（曲げの破断は骨の引張の強さに比例して下がる: 単調）。</summary>
    [TestMethod]
    public void TheSamePush_BreaksTheOsteoporoticForearmFirst()
    {
        var tuning = FighterTuning.Default;
        var half = tuning.HalfExtents.Forearm;
        VoxelGrid Forearm(TissueCondition c) => BoxerAnatomy.Conditioned(BoxerAnatomy.Build(BodyPartKind.Forearm, half, tuning.VoxelSize, overrides: BoxerVoxelOverrides.Shipped), c);
        float Threshold(VoxelGrid grid)
        {
            var (lo, hi) = (0f, 1e6f);
            for (var i = 0; i < 40; i++)
            {
                var mid = 0.5f * (lo + hi);
                if (VoxelBending.FindBreak(grid, Vector3.Zero, new Vector3(0f, 0f, -mid), beamAxis: 0, loadBearingOnly: true) is null)
                {
                    lo = mid;
                }
                else
                {
                    hi = mid;
                }
            }

            return hi;
        }

        var healthy = Threshold(Forearm(TissueCondition.None));
        var weak = Threshold(Forearm(BodyConditions.Get("osteoporosis").Tissues));
        Assert.IsLessThan(healthy, weak, $"骨粗鬆症の骨の方が小さい押しで折れる（{weak:F0} N < {healthy:F0} N）");
        var between = new Vector3(0f, 0f, -0.5f * (healthy + weak));
        Assert.IsNotNull(VoxelBending.FindBreak(Forearm(BodyConditions.Get("osteoporosis").Tissues), Vector3.Zero, between, beamAxis: 0, loadBearingOnly: true), "同じ押しで、弱い骨は折れ");
        Assert.IsNull(VoxelBending.FindBreak(Forearm(TissueCondition.None), Vector3.Zero, between, beamAxis: 0, loadBearingOnly: true), "健康な骨は持つ");
    }

    /// <summary>記録（<c>ReplayMatchSettings</c> の体格、System.Text.Json）は組織の状態を持ち、状態の無い古い記録は状態なしで読める（形式の版は変えない）。</summary>
    [TestMethod]
    public void TheReplayBody_CarriesTheCondition_AndOldRecordsReadAsNone()
    {
        var options = new System.Text.Json.JsonSerializerOptions { IncludeFields = true };
        var body = With("osteoporosis", "heart-failure") with { Muscle = 1.1f };
        var json = System.Text.Json.JsonSerializer.Serialize(body, options);
        var back = System.Text.Json.JsonSerializer.Deserialize<BodyBuild>(json, options)!;
        Assert.AreEqual(body, back, json);
        var old = System.Text.Json.JsonSerializer.Deserialize<BodyBuild>("{\"Height\":1,\"Arms\":1,\"Legs\":1,\"Muscle\":1.1,\"FourLegged\":false,\"ExtraLegPairs\":0}", options)!;
        Assert.IsTrue(old.Condition.IsNone);
        Assert.AreEqual(BodyBuild.Standard with { Muscle = 1.1f }, old);
    }

    [TestMethod]
    [DataRow("{\"bone\": {\"density\": 0}}", DisplayName = "zero")]
    [DataRow("{\"bone\": {\"density\": -0.5}}", DisplayName = "negative")]
    [DataRow("{\"heart\": {\"power\": 20}}", DisplayName = "extreme")]
    [DataRow("{\"heart\": {\"power\": \"weak\"}}", DisplayName = "not a number")]
    [DataRow("{\"spleen\": {\"density\": 0.9}}", DisplayName = "unknown tissue")]
    [DataRow("{\"heart\": {\"density\": 0.9}}", DisplayName = "unknown factor")]
    public void OutOfRangeTissues_AreRejectedAtLoad(string json)
    {
        var ex = Assert.ThrowsExactly<InvalidDataException>(() => BodyConditions.ParseTissues(JsonNode.Parse(json), "body.tissues"));
        StringAssert.Contains(ex.Message, "body.tissues", "どの値かを書く");
    }

    [TestMethod]
    public void ACharacterFile_WithConditions_LoadsAndWritesBack_AndRejectsBadOnes()
    {
        var known = CharacterRoster.All.Select(c => c.Id).ToList();
        var source = CharacterRoster.All[0];
        var node = CharacterFile.ToNode(source);
        var body = (JsonObject)node["body"]!;
        body["conditions"] = new JsonArray("heart-failure");
        body["tissues"] = JsonNode.Parse("{\"lung\": {\"store\": 0.8}}");
        var loaded = CharacterRoster.FromFiles([(source.Id, node.ToJsonString())], known).Single();
        Assert.AreEqual(0.45f, loaded.Build.Condition.HeartPower);
        Assert.AreEqual(0.8f, loaded.Build.Condition.LungStore);
        Assert.IsTrue(loaded.Build.SameShape(source.Build), "寸法は同じ");
        Assert.IsTrue(source.Build.Condition.IsNone, "組み込みのキャラは状態なし");

        var again = CharacterRoster.FromFiles([(source.Id, CharacterFile.Write(loaded))], known).Single();
        Assert.AreEqual(loaded.Build, again.Build, "書いて読み直しても同じ体");
        Assert.IsNull(CharacterFile.ToNode(source)["body"]!["conditions"], "状態の無いキャラのファイルは今のまま");

        body["conditions"] = new JsonArray("no-such-condition");
        Assert.ThrowsExactly<InvalidDataException>(() => CharacterRoster.FromFiles([(source.Id, node.ToJsonString())], known));
        body["conditions"] = new JsonArray("osteoporosis");
        body["tissues"] = JsonNode.Parse("{\"bone\": {\"density\": 0.12}}"); // 0.12 × 0.75 = 0.09: 掛け合わせて範囲の外
        Assert.ThrowsExactly<InvalidDataException>(() => CharacterRoster.FromFiles([(source.Id, node.ToJsonString())], known));
    }
}

/// <summary>心臓の状態は、同じ連打のあとのスタミナの戻りに出る（心不全は遅く、鍛えた心臓は速い）。状態は感覚には出ない。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class BodyConditionStaminaTests
{
    private const float Dt = 1f / 240f;

    /// <summary>
    /// 同じだけ疲れた体（スタミナ 0.3: 激しい打ち合いのあと。片手の連打だけでは基準の体はほとんど減らない）から、連打 3 秒（右の拳を構え ⇄ 前へ）のあと 5 秒休んで、
    /// (連打の終わり, 休みの終わり) のスタミナ。疲れた体は部位の蓄えが同時に欲しがるので、戻る速さは心臓が送れる速さで決まる。
    /// </summary>
    private static (float AfterFlurry, float AfterRest, BoxingGame Game) Run(BodyBuild? body)
    {
        var still = Bots.BotCatalog.Boxer with { Attacks = false, DefenseRate = 0f, Prediction = 0f, Aggression = 0f, Name = "still" };
        var game = new BoxingGame(seed: 1, corners: new BoxingCorners("still", s => new Bots.BoxerBot(still, s), PlayerBody: body));
        var reach = game.Player.ArmReach;
        var guard = new Vector3(-0.13f, 0.25f, 0.36f) * reach;
        var lead = new Vector3(0.17f, 0.25f, 0.5f) * reach;
        var afterFlurry = 0f;
        game.Player.Stamina = 0.3f;
        for (var t = 0f; t < 8f; t += Dt)
        {
            var punching = t < 3f;
            var right = punching && (int)(t / 0.25f) % 2 == 1 ? new Vector3(0.05f, 0.25f, 0.95f) * reach : guard;
            game.Step(new BoxingInput(new FighterCommand(Vector3.Zero, Vector3.UnitZ, new HandCommand(lead, false), new HandCommand(right, false))), Dt);
            if (punching)
            {
                afterFlurry = game.Player.Stamina;
            }
        }

        return (afterFlurry, game.Player.Stamina, game);
    }

    [TestMethod]
    public void TheHeart_SetsHowFastStaminaComesBack()
    {
        BodyBuild With(string id) => BodyBuild.Standard with { Condition = BodyConditions.Get(id).Tissues };
        var (normalFlurry, normalRest, g1) = Run(null);
        var (failingFlurry, failingRest, g2) = Run(With("heart-failure"));
        var (trainedFlurry, trainedRest, g3) = Run(With("trained-heart"));
        using (g1)
        using (g2)
        using (g3)
        {
            Console.WriteLine($"stamina after flurry / after rest: none {normalFlurry:F3}/{normalRest:F3}  heart-failure {failingFlurry:F3}/{failingRest:F3}  trained {trainedFlurry:F3}/{trainedRest:F3}");
            Assert.IsLessThan(normalRest, failingRest, "心不全の体は、同じ連打のあと戻りが遅い");
            Assert.IsLessThan(normalRest - normalFlurry, failingRest - failingFlurry, "休みの間に戻る量も小さい");

            Assert.IsFalse(g2.Player.Build.Condition.IsNone);
            Assert.IsTrue(g2.Player.SeenBuild.Condition.IsNone, "感覚へ渡す体格に組織の状態は無い");
            Assert.IsTrue(g2.Player.SeenBuild.SameShape(g2.Player.Build));
        }
    }

    /// <summary>
    /// 鍛えた心臓は、連打をはさまず休むだけの 4 秒で比べる: 8 種とも 0.352 対 0.344（体の版 178・179）。連打をはさむと、拳の当たり方の違いで減る量が ±0.01 揺れ、
    /// 戻りの差が隠れる（12 種の平均は版 178 で 0.287 対 0.289 と逆で、種 1 だけがたまたま通っていた）。
    /// </summary>
    [TestMethod]
    public void ATrainedHeart_RestoresStaminaFasterAtRest()
    {
        static float Rest(BodyBuild? body, int seed)
        {
            var still = Bots.BotCatalog.Boxer with { Attacks = false, DefenseRate = 0f, Prediction = 0f, Aggression = 0f, Name = "still" };
            using var game = new BoxingGame(seed: seed, corners: new BoxingCorners("still", s => new Bots.BoxerBot(still, s), PlayerBody: body));
            var reach = game.Player.ArmReach;
            var command = new FighterCommand(Vector3.Zero, Vector3.UnitZ, new HandCommand(new Vector3(0.17f, 0.25f, 0.5f) * reach, false), new HandCommand(new Vector3(-0.13f, 0.25f, 0.36f) * reach, false));
            game.Player.Stamina = 0.3f;
            for (var t = 0f; t < 4f; t += Dt)
            {
                game.Step(new BoxingInput(command), Dt);
            }

            return game.Player.Stamina;
        }

        foreach (var seed in new[] { 1, 2, 3 })
        {
            Assert.IsGreaterThan(Rest(null, seed), Rest(BodyBuild.Standard with { Condition = BodyConditions.Get("trained-heart").Tissues }, seed), $"種 {seed}: 鍛えた心臓は戻りが速い");
        }
    }

    /// <summary>状態が無い体（明示した <see cref="TissueCondition.None"/>）と、体を渡さない試合は、ビット単位で同じ。</summary>
    [TestMethod]
    public void AnExplicitNoCondition_IsBitIdenticalToTheDefaultBody()
    {
        using var a = new BoxingGame(seed: 3);
        using var b = new BoxingGame(seed: 3, corners: BoxingCorners.Default with { PlayerBody = BodyBuild.Standard with { Condition = new TissueCondition() }, CpuBody = BodyBuild.Standard });
        for (var i = 0; i < 480; i++)
        {
            a.Step(new BoxingInput(default), Dt);
            b.Step(new BoxingInput(default), Dt);
        }

        Assert.AreEqual(a.StateChecksum(), b.StateChecksum());
    }
}
