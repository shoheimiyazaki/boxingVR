using MiniRing.Arena.MotionTools;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// bottrace（<see cref="IBotTraceSink"/>、docs/BOT_TRACE.md）: 記録は読むだけ（付けても試合がビット単位で同じ）で、
/// Read ごとに 1 歩・乱数で選ぶ所ごとに 1 件を受け取り、重みつきの選択の結果は必ず候補の中にある。
/// </summary>
[TestClass]
[TestCategory("L4")]
[TestCategory("slow")]
public sealed class BotTraceTests
{
    private const float Dt = 1f / 240f;

    private sealed class Counter : IBotTraceSink
    {
        public int Steps { get; private set; }

        public List<BotTraceChoice> Choices { get; } = [];

        public void Step(in BotTraceStep step) => Steps++;

        public void Choice(in BotTraceChoice choice) => Choices.Add(choice);
    }

    private static BoxingGame Bout(Counter? sink, out BoxerBot?[] bots)
    {
        var corners = (BotCatalog.Corners("swarmer") with { RedBotStyle = BotCatalog.Style("champion") }).StartingAtCorners();
        var game = new BoxingGame(seed: 1, corners: corners);
        bots = [BotTraceCommand.BotOf(game.PlayerControl), BotTraceCommand.BotOf(game.CpuControl)];
        if (sink is not null)
        {
            foreach (var bot in bots)
            {
                bot!.Trace = sink;
            }
        }

        return game;
    }

    [TestMethod]
    public void AttachingASink_DoesNotChangeTheBout()
    {
        var with = new Counter();
        using var a = Bout(null, out _);
        using var b = Bout(with, out _);
        for (var i = 0; i < 960; i++)
        {
            a.Step(default, Dt);
            b.Step(default, Dt);
            if (i % 40 == 0 || i == 959)
            {
                Assert.AreEqual(a.StateChecksum(), b.StateChecksum(), $"state diverged at step {i}");
                Assert.AreEqual(a.Player.ChestPosition, b.Player.ChestPosition, $"red chest at step {i}");
                Assert.AreEqual(a.Cpu.ChestVelocity, b.Cpu.ChestVelocity, $"blue chest velocity at step {i}");
            }
        }

        Assert.IsGreaterThan(0, with.Steps);
    }

    [TestMethod]
    public void TheSink_GetsAStepPerRead_AndChoicesWhoseResultIsACandidate()
    {
        var sink = new Counter();
        using var game = Bout(sink, out _);
        const int steps = 2400;
        var live = 0;
        for (var i = 0; i < steps; i++)
        {
            // 入力元を読むのは試合が動いている歩だけ（休み・ダウンを数えている間・立ち直った後の一呼吸は、試合が指令を作り、ボットを読まない: BoxingGame.Substep）。
            // 2026-12-20（足の追従の枝）: この 40 秒にダウンが入って、読まない歩が出た。主張は「読んだ歩ごとに 1 つ」で、ダウンが無いことではない。
            if (!game.Resting && !game.Counting && !game.Holding)
            {
                live++;
            }

            game.Step(default, Dt);
        }

        // 2 体のボットが、試合が動いている物理の 1 歩ごとに 1 回ずつ Read する。
        Assert.IsGreaterThan(steps / 2, live, "the bout is live for most of the 40 s");
        Assert.AreEqual(2 * live, sink.Steps);
        Assert.IsNotEmpty(sink.Choices);
        // 引かなかった選択（重みが全部 0 で守りが無い: 乱数は NaN、結果は None）は候補の外でよい。
        var weighted = sink.Choices.Where(c => c.IsWeighted && float.IsFinite(c.Draw)).ToList();
        Assert.IsNotEmpty(weighted, "a 10 s bout should include at least one weighted choice (combo or defense)");
        foreach (var choice in weighted)
        {
            CollectionAssert.Contains(choice.Candidates, choice.Chosen, $"{choice.Kind} at {choice.Time:0.000} s");
            Assert.AreEqual(choice.Candidates.Length, choice.Weights.Length);
        }

        foreach (var gate in sink.Choices.Where(c => !c.IsWeighted))
        {
            Assert.IsTrue(gate.Chosen is "pass" or "fail");
            Assert.AreEqual(gate.Draw < gate.Probability, gate.Chosen == "pass");
        }
    }
}
