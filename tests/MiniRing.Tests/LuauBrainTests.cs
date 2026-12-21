using MiniRing.Brains;

namespace MiniRing.Tests;

/// <summary>Luau の脳の砂場と契約（docs/plans/LUAU_BRAIN_PLAN.md）。</summary>
[TestClass]
public sealed class LuauBrainTests
{
    private static readonly string[] Fields = ["distance", "stamina"];

    [TestMethod]
    public void ARulesBrain_HandsTheDecisionToTheTextbook()
    {
        using var brain = new LuauBrain("return function(sense) return rules(sense) end", Fields);
        Assert.AreEqual(LuauBrain.Outcome.Rules, brain.Decide([1.2, 0.8]));
    }

    [TestMethod]
    public void TheBrainSeesTheSenseByName_AndCanReturnNumbers()
    {
        using var brain = new LuauBrain("return function(s) return { s.distance * 2, s.stamina } end", Fields);
        Assert.AreEqual(LuauBrain.Outcome.Values, brain.Decide([1.5, 0.25]));
        Assert.AreEqual(2, brain.Output.Length);
        Assert.AreEqual(3.0, brain.Output[0]);
        Assert.AreEqual(0.25, brain.Output[1]);
    }

    [TestMethod]
    public void TheBrainHasNoClockAndNoRandom()
    {
        // 時計・乱数を読むスクリプトは試合を決定的でなくする（§1.6）: 渡していないので、呼べば止まる。
        using var clock = new LuauBrain("return function(s) return { os.clock() } end", Fields);
        Assert.ThrowsExactly<InvalidOperationException>(() => clock.Decide([0, 0]));
        using var random = new LuauBrain("return function(s) return { math.random() } end", Fields);
        Assert.ThrowsExactly<InvalidOperationException>(() => random.Decide([0, 0]));
    }

    [TestMethod]
    public void AnEndlessLoop_StopsAtTheInstructionBudget()
    {
        using var brain = new LuauBrain("return function(s) while true do end end", Fields, budget: 10_000);
        var e = Assert.ThrowsExactly<InvalidOperationException>(() => brain.Decide([0, 0]));
        StringAssert.Contains(e.Message, "budget");
    }

    [TestMethod]
    public void AScriptThatReturnsNoFunction_IsRefusedWithTheReason()
    {
        var e = Assert.ThrowsExactly<InvalidDataException>(() => new LuauBrain("return 1", Fields));
        StringAssert.Contains(e.Message, "function");
    }

    [TestMethod]
    public void TheBrainCannotChangeTheSharedGlobals()
    {
        // sandbox: 全局は読みだけ（スクリプトが標準の関数を書き換えて、次の判断を変えることはできない）。
        using var brain = new LuauBrain("return function(s) math.floor = nil return rules(s) end", Fields);
        Assert.ThrowsExactly<InvalidOperationException>(() => brain.Decide([0, 0]));
    }

    [TestMethod]
    public void ABrainCanSetItsDecisionInterval()
    {
        using var every = new LuauBrain("return function(s) return rules() end", Fields);
        Assert.AreEqual(0.0, every.Interval, "関数だけなら毎フレーム");
        using var paced = new LuauBrain("return { decide = function(s) return rules() end, interval = 0.15 }", Fields);
        Assert.AreEqual(0.15, paced.Interval, 1e-9);
        Assert.ThrowsExactly<InvalidDataException>(() => new LuauBrain("return { decide = function(s) return rules() end, interval = -1 }", Fields));
    }

    [TestMethod]
    public void Guess_AddsTheGuessChoiceToAnAction()
    {
        using var on = new LuauBrain("return function(s) return guess(hold(), s.distance < 2) end", Fields);
        Assert.AreEqual(LuauBrain.Outcome.Hold, on.Decide([1.0, 1.0]));
        Assert.IsTrue(on.Guess);
        Assert.AreEqual(LuauBrain.Outcome.Hold, on.Decide([3.0, 1.0]));
        Assert.IsFalse(on.Guess);
        using var plain = new LuauBrain("return function(s) return guess(rules()) end", Fields);
        Assert.AreEqual(LuauBrain.Outcome.Rules, plain.Decide([1.0, 1.0]));
        Assert.IsTrue(plain.Guess, "on を省けば使う");
        using var none = new LuauBrain("return function(s) return rules() end", Fields);
        _ = none.Decide([1.0, 1.0]);
        Assert.IsNull(none.Guess, "添えなければ教育のまま");
        using var wrong = new LuauBrain("return function(s) return guess(1) end", Fields);
        Assert.ThrowsExactly<InvalidOperationException>(() => wrong.Decide([1.0, 1.0]));
    }

    [TestMethod]
    public void MoveAndItsHelpers_ReturnTheDirection()
    {
        using var brain = new LuauBrain("return function(s) if s.distance > 1 then return approach() end return circle(-1) end", Fields);
        Assert.AreEqual(LuauBrain.Outcome.Move, brain.Decide([2.0, 1.0]));
        Assert.AreEqual(1.0, brain.Output[0]);
        Assert.AreEqual(LuauBrain.Outcome.Move, brain.Decide([0.5, 1.0]));
        Assert.AreEqual(-1.0, brain.Output[1]);
    }

    [TestMethod]
    public void Linear_SumsTheWeightedSense_AndParamsReachTheScript()
    {
        var parameters = new Dictionary<string, double> { ["gain"] = 3.0 };
        using var brain = new LuauBrain("return function(s) return { linear(s, { bias = 1, distance = params.gain, stamina = -2 }) } end", Fields, parameters: parameters);
        brain.Decide([2.0, 0.5]);
        Assert.AreEqual(1 + (3 * 2.0) - (2 * 0.5), brain.Output[0], 1e-12);
    }

    [TestMethod]
    public void Pick_FollowsTheSoftmax_AndColdPicksTheBest()
    {
        // 温度 0 はいちばん高い点だけ。温度 1 で点の差が log 3 なら、引く割合はおよそ 3 : 1（rand は種から: 同じ種で同じ並び）。
        using var cold = new LuauBrain("return function(s) return { if pick({ a = 1, b = 2 }, 0) == \"b\" then 1 else 0 } end", Fields);
        cold.Decide([0, 0]);
        Assert.AreEqual(1.0, cold.Output[0]);
        using var warm = new LuauBrain("""
            return function(s)
              local n = 0
              for i = 1, 4000 do if pick({ a = math.log(3), b = 0 }, 1) == "a" then n += 1 end end
              return { n / 4000 }
            end
            """, Fields, seed: 7);
        warm.Decide([0, 0]);
        Assert.AreEqual(0.75, warm.Output[0], 0.03);
    }
}
