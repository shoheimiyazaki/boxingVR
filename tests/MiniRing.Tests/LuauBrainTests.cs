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
}
