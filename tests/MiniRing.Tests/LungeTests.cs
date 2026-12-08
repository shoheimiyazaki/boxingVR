using System.Numerics;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// 飛び込み（BotStyle.Lunge*、2026-12-08。ラボの lunge-step から。LAB_BOXER_MOVES_PLAN §8）: 拳の届く間合いの少し外から、脚のバネ（<see cref="FighterCommand.Step"/>）を
/// 前へ放って詰めながら打つ。ボットとコントローラの両方が同じ値で使う。既定 0 では飛び込まない。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class LungeTests
{
    private const float Dt = 1f / 240f;

    public TestContext TestContext { get; set; } = null!;

    /// <summary>コントローラ: 間合いの少し外で弱攻撃を押すと、相手へ向けてステップが出て、押さないときより前へ詰まる（どれだけ詰まるかは体の脚のバネ）。</summary>
    [TestMethod]
    public void IntentAttackFromJustOutsideRange_LungesIn_AndClosesMoreGround()
    {
        var with = PressFromOutside(BotCatalog.Champion with { LungeRange = 0.8f }, out var lunges);
        var without = PressFromOutside(BotCatalog.Champion, out var none);
        TestContext.WriteLine($"closed {with:0.000} m with the lunge ({lunges}), {without:0.000} m without ({none})");
        Assert.AreEqual(1, lunges, "one press, one lunge");
        Assert.AreEqual(0, none, "the default textbook does not lunge");
        Assert.IsGreaterThan(without + 0.2f, with, "the leg spring carries the body in");
    }

    /// <summary>ボット: 攻めたいときに間合いの外なら飛び込み、打った後に後ろへ出る。既定では飛び込まない。</summary>
    [TestMethod]
    public void Bot_LungesIn_AndBacksOut_OnlyWhenTheTextbookSaysSo()
    {
        var (lungeIn, lungeOut) = BotLunges(BotCatalog.Champion with { LungeRange = 0.8f, LungeExit = 1f });
        var (noneIn, noneOut) = BotLunges(BotCatalog.Champion);
        TestContext.WriteLine($"lunges in {lungeIn}, out {lungeOut}; default {noneIn}/{noneOut}");
        Assert.IsGreaterThan(0, lungeIn);
        Assert.IsGreaterThan(0, lungeOut);
        Assert.AreEqual(0, noneIn + noneOut);
    }

    private static (int In, int Out) BotLunges(BotStyle style)
    {
        BoxerBot? bot = null;
        var target = BotCatalog.Boxer with { Name = "t", Attacks = false, DefenseRate = 0f, Prediction = 0f, CounterRate = 0f, ClinchRate = 0f };
        using var game = new BoxingGame(seed: 3, corners: new BoxingCorners("lunge", s => bot = new BoxerBot(style.Validated(), s), s => new BoxerBot(target, s)).StartingAtCorners());
        for (var t = 0f; t < 20f; t += Dt)
        {
            game.Step(default, Dt);
        }

        return (bot!.Stats.LungesIn, bot.Stats.LungesOut);
    }

    /// <summary>前へ歩いて、届く間合いが拳の届く所から腕の長さ × 0.65 外まで来たら止まり（惰性で少し進む）、弱攻撃を押す。押してから 0.6 秒で詰めた距離 [m]。</summary>
    private static float PressFromOutside(BotStyle style, out int lunges)
    {
        var corners = BoxingCorners.Default with { Player = _ => new IntentControl(style: style.Validated()), Cpu = _ => new IntentControl() };
        using var game = new BoxingGame(seed: 5, corners: corners);
        var player = (IntentControl)game.PlayerControl!;
        var cpu = (IntentControl)game.CpuControl;
        cpu.Input = new FighterIntent(Vector2.Zero);
        var target = (style.AttackRange * 1.15f) + 0.65f; // 止まってから惰性で 0.2〜0.3 腕ほど進む
        var walking = true;
        for (var i = 0; i < 240 * 10 && walking; i++)
        {
            var sense = game.PlayerSense;
            walking = ReachGap.ToOpponent(sense) > target * sense.ArmReach;
            player.Input = new FighterIntent(new Vector2(0f, walking ? 1f : 0f));
            game.Step(new BoxingInput(default), Dt);
        }

        Assert.IsFalse(walking, "reached the spot just outside the range");
        for (var i = 0; i < 240; i++)
        {
            player.Input = new FighterIntent(Vector2.Zero);
            game.Step(new BoxingInput(default), Dt);
        }

        var atPress = game.PlayerSense;
        var pressAt = ReachGap.ToOpponent(atPress) / atPress.ArmReach;
        Console.WriteLine($"press at {pressAt:0.000} arm (inside {style.AttackRange * 1.15f:0.000})");
        Assert.IsGreaterThan(style.AttackRange * 1.15f, pressAt, "pressed outside the punching range");
        Assert.IsLessThan((style.AttackRange * 1.15f) + 0.8f, pressAt, "but within the lunge range of the test");
        var start = game.Player.CenterOfMass;
        var toward = Vector3.Normalize((game.Cpu.CenterOfMass - start) with { Y = 0f });
        player.Input = new FighterIntent(Vector2.Zero, Light: true);
        game.Step(new BoxingInput(default), Dt);
        for (var i = 0; i < (int)(0.6f / Dt); i++)
        {
            player.Input = new FighterIntent(Vector2.Zero);
            game.Step(new BoxingInput(default), Dt);
        }

        lunges = player.Lunges;
        return Vector3.Dot(game.Player.CenterOfMass - start, toward);
    }
}
