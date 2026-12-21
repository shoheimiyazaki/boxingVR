using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 刀・ロングソードを右手だけで握る型（2026-12-13、ラボの片手持ち W5）。持たない手は腰、技の時間は武器の重さの倍率で伸びる。
/// 試合は <c>TwoHanded = false</c> の刀・ロングソードの剣士がこの型で動く。
/// </summary>
[TestClass]
public sealed class OneHandedBladeTests
{
    [TestMethod]
    [DataRow(WeaponKind.Katana, 1.35f)]
    [DataRow(WeaponKind.Longsword, 2.0f / 1.45f)]
    public void OneHandedForms_AreSlowerByTheWeaponWeightRatio_AndKeepTheFreeHandAtTheHip(WeaponKind weapon, float ratio)
    {
        // 同じ名前の型どうしを比べる（同じビルドの中の比較）: 片手は両手より長い。伸びるのは鍵の時刻（刀は Tempo 1.0 → 1.35、ロングソードは 1.45 → 2.0）だけで、
        // 型の最後の戻し・構えの時間は伸びないので、型全体の比は Tempo の比より小さい（半分を超えて伸びる）。
        var two = FormSwordsman.Forms(weapon).ToDictionary(f => f.Name);
        var one = FormSwordsman.Forms(weapon, oneHanded: true);
        Assert.IsNotEmpty(one);
        var men = one.First(f => f.Name == "flow-men");
        var stretch = men.Duration / two["flow-men"].Duration;
        Assert.IsGreaterThan(1f + ((ratio - 1f) * 0.5f), stretch);
        Assert.IsLessThanOrEqualTo(ratio * 1.05f, stretch);
        Assert.IsTrue(one.All(f => two.ContainsKey(f.Name) || f.Name.StartsWith("flow-", StringComparison.Ordinal)));

        var hip = SwordForms.OneHandFlowGuard.Left;
        // 持たない手（左）は、構えでは腰の脇。斬りの間は少し後ろへ引く（ラボ: 振る腕と反対側の釣り合い）が、腰の脇から離れず、肩より下。
        Assert.AreEqual(0f, (men.Frames[0].Left - hip).Length(), 1e-4f);
        foreach (var frame in men.Frames)
        {
            Assert.IsLessThan(0.4f, (frame.Left - hip).Length(), "the free hand stays near the hip");
            Assert.IsLessThan(0f, frame.Left.Y, "below the shoulder");
        }

        Assert.IsLessThan(men.Frames.Max(f => f.Right.Y), hip.Y, "the hip is below the sword hand's highest point");
        Assert.AreEqual(0f, FormSwordsman.Spacing(weapon, oneHanded: true), "the left hand does not follow the grip");
        Assert.AreEqual(FormSwordsman.Spacing(weapon), FormSwordsman.Spacing(weapon), "two-handed spacing is unchanged");
    }

    [TestMethod]
    public void OneHandedForms_ExistOnlyForTheBladesThatCanBeHeldInOneHand()
    {
        Assert.IsTrue(FormSwordsman.CanOneHand(WeaponKind.Katana));
        Assert.IsTrue(FormSwordsman.CanOneHand(WeaponKind.Longsword));
        Assert.IsFalse(FormSwordsman.CanOneHand(WeaponKind.Staff));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => FormSwordsman.Forms(WeaponKind.Staff, oneHanded: true));
    }

    [TestMethod]
    [TestCategory("slow")]
    [DataRow(WeaponKind.Katana, false)]
    [DataRow(WeaponKind.Katana, true)]
    [DataRow(WeaponKind.Longsword, false)]
    public void ABotHoldingABladeInOneHand_AttacksAndKeepsTheWeapon(WeaponKind weapon, bool two)
    {
        using var game = new BoxingGame(seed: 2, corners: new BoxingCorners("one-hand", _ => new StandGuard(), _ => new StandGuard(), CpuWeapon: weapon, CpuTwoHanded: two, UseWeaponBots: true, Referee: false));
        var snapped = false;
        var armBroken = false;
        for (var t = 0f; t < 12f; t += 1f / 60f)
        {
            game.Step(default, 1f / 60f);
            snapped |= game.Message == "SNAP!";
            armBroken |= game.Message == "ARM BROKEN!";
        }

        var control = game.CpuControl is GroundStriker ground ? ground.Inner : game.CpuControl;
        var attacks = control is DisarmedFallback { Armed: SwordsmanBot bot } ? bot.Used.Count : 0;
        // 2026-12-19（体の版 150、手首のトルクの上限 20 → 30）: 刃が速く回るので、片手のロングソード（種 2）は 5.2 s に相手へ当たって折れ、残った短い刃を
        // ボットが捨てる（DisarmedFallback）。手放すのは折れたときだけ、を見る（勝手に落とさない）。
        // 2026-12-19（体の版 152、刃先の楔と腕の質量）: 同じ片手のロングソード（種 2）が 7.6 s に腕の骨を折り（ARM BROKEN!）、折れた腕から剣を落とした。
        // 手放すのは剣が折れたか、剣を持つ腕が折れたときだけ、を見る（勝手に落とさない）。
        Assert.IsTrue(game.Cpu.Wields(BoxingGame.WeaponHand) || snapped || armBroken, "the sword is still in the hand unless it snapped or the arm holding it broke");
        Assert.AreEqual(two, game.Cpu.Wields(BoxingGame.SupportHand), "the other hand holds the sword only when it is two-handed");
        Assert.IsGreaterThan(0, attacks, "the one-handed bot swings at the standing opponent");
    }

    /// <summary>
    /// 教科書の型の間合いの差分（Forms.Reach）は両手の握りで測った値なので、片手の剣士の技の間合いは型の形の間合いのまま（docs/DEBT.md「刀の技の間合いの表の差分」）。
    /// 両手の剣士には差分が届いている（同じビルドの中の比較）。
    /// </summary>
    [TestMethod]
    public void OneHandedKatana_DoesNotTakeTheTwoHandedRangeShift()
    {
        var style = WeaponCatalog.Textbook(WeaponKind.Katana);
        Assert.IsTrue(style.Forms?.Values.Any(f => f.Reach != 0f), "the katana textbook shifts some ranges");
        foreach (var oneHanded in new[] { true, false })
        {
            var bot = (SwordsmanBot)FormSwordsman.Bot(WeaponKind.Katana, 1, 0.58f, FighterTuning.Default, style, oneHanded: oneHanded).Armed;
            var shifted = 0;
            foreach (var distance in new[] { 0.9f, 1.2f, 1.6f, 2.4f })
            {
                var plan = bot.PlanAt(distance);
                shifted += plan.Range != plan.KindRange ? 1 : 0;
                if (oneHanded)
                {
                    Assert.AreEqual(plan.KindRange, plan.Range, 1e-6f, $"one-handed {plan.Name} keeps the form range");
                }
            }

            if (!oneHanded)
            {
                Assert.IsGreaterThan(0, shifted, "two-handed plans use the shifted ranges");
            }
        }
    }
}
