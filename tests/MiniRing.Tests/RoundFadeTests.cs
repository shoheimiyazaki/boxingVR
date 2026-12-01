using System.Numerics;

namespace MiniRing.Tests;

/// <summary>
/// ラウンドの作り直しを隠す暗転（<see cref="BoxingGame.RoundFade"/>・<see cref="FadeHud"/>。docs/PERFORMANCE.md §12.6）: 描画だけの値で、試合の計算には響かない。
/// </summary>
[TestClass]
public sealed class RoundFadeTests
{
    private const float Dt = 1f / 60f;

    [TestMethod]
    public void TheFirstRound_IsNotDark_AndARebuiltRoundFadesInFromBlack()
    {
        using var game = new BoxingGame(seed: 1);
        game.Step(default, Dt);
        Assert.AreEqual(0f, game.RoundFade, "the first round starts clear");
        Assert.IsEmpty(FadeHud.Shapes(game, new Vector2(1280f, 720f)), "and draws nothing over the screen");

        game.Step(new BoxingInput(default, ResetRequested: true), Dt); // 作り直し
        Assert.AreEqual(1f, game.RoundFade, 1e-4f, "a rebuilt round starts from black (the frozen frame during the rebuild is hidden)");
        var shapes = FadeHud.Shapes(game, new Vector2(1280f, 720f));
        Assert.HasCount(1, shapes);
        Assert.AreEqual(1280f, shapes[0].SizePixels.X, "the black covers the whole screen");

        var seconds = 0f;
        var last = game.RoundFade;
        while (seconds < BoxingGame.RoundFadeSeconds + Dt)
        {
            game.Step(default, Dt);
            seconds += Dt;
            Assert.IsLessThanOrEqualTo(last + 1e-4f, game.RoundFade, "the screen only clears, never darkens again");
            last = game.RoundFade;
        }

        Assert.AreEqual(0f, game.RoundFade, 1e-4f, "and it is clear again after the fade time");
    }

    [TestMethod]
    public void TheFade_DoesNotChangeTheMatch()
    {
        // 暗転は描画だけの値: 同じ種・同じ入力の 2 試合は、暗転の値を読んでも読まなくても同じ状態になる。
        ulong Run(bool readFade)
        {
            using var game = new BoxingGame(seed: 2);
            for (var i = 0; i < 90; i++)
            {
                game.Step(i == 30 ? new BoxingInput(default, ResetRequested: true) : default, Dt);
                if (readFade)
                {
                    _ = game.RoundFade;
                    _ = FadeHud.Shapes(game, new Vector2(1280f, 720f));
                }
            }

            return game.StateChecksum();
        }

        Assert.AreEqual(Run(readFade: false), Run(readFade: true));
    }
}
