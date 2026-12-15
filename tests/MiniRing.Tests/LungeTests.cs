using System.Numerics;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// 飛び込み（BotStyle.Lunge*、2026-12-08。ラボの lunge-step から。LAB_BOXER_MOVES_PLAN §8）: 拳の届く間合いの少し外から、脚のバネ（<see cref="FighterCommand.Step"/>）を
/// 前へ放って詰めながら打つ。ボットとコントローラの両方が同じ値で使う。値 0 では飛び込まない。
/// 2026-12-11 からボクサーの教科書は飛び込みを持つ（ユーザーの判断）ので、比べの元は champion から飛び込みの 3 つを外した版。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class LungeTests
{
    private const float Dt = 1f / 240f;

    /// <summary>champion の教科書から飛び込みの値だけを 0 にした版（試すときは必要な値だけを入れる）。</summary>
    private static readonly BotStyle NoLunge = BotCatalog.Champion with { LungeRange = 0f, LungeExit = 0f, LungeCounter = 0f };

    public TestContext TestContext { get; set; } = null!;

    /// <summary>
    /// コントローラ（2026-12-12、ユーザーの指定）: 飛び込みはプレイヤーが決める。間合いの少し外で、前＋ステップと一緒に弱攻撃を押すと飛び込みになり、
    /// 弱攻撃だけより前へ詰まる（どれだけ詰まるかは体の脚のバネ）。教科書に飛び込みの値（LungeRange）があっても、弱攻撃だけでは飛び込まない。
    /// </summary>
    [TestMethod]
    public void IntentStepWithAPunch_IsTheLunge_AndAPunchAloneNeverLunges()
    {
        var style = NoLunge with { LungeRange = 0.4f, LungeCounter = 0.5f }; // ボットなら自動で飛び込む教科書
        var with = PressFromOutside(style, step: true, out var lunges);
        var without = PressFromOutside(style, step: false, out var none);
        TestContext.WriteLine($"closed {with:0.000} m with step + punch ({lunges}), {without:0.000} m with the punch alone ({none})");
        Assert.AreEqual(1, lunges, "step + punch, one lunge");
        Assert.AreEqual(0, none, "the punch alone does not lunge, whatever the textbook says");
        // 体の版 130 から、拳だけでも床を押す分（PunchGroundDrive）が同じ脚のバネを捨てずに使い 0.40 m 詰める（前は捨てていた）。ステップと一緒の拳は
        // 前の足が蹴る前から宙にあって早く着き、着いた足が摩擦の上限で受け止めるので 0.47 m（体だけの踏み込み 0.89 m より短い。docs/plans/SWORD_LUNGE_PLAN.md §6）。
        Assert.IsGreaterThan(without + 0.05f, with, "the leg spring carries the body in");
    }

    /// <summary>ボット: 攻めたいときに間合いの外なら飛び込み、打った後に後ろへ出る。値 0 では飛び込まない。</summary>
    [TestMethod]
    public void Bot_LungesIn_AndBacksOut_OnlyWhenTheTextbookSaysSo()
    {
        var (lungeIn, lungeOut) = BotLunges(NoLunge with { LungeRange = 0.8f, LungeExit = 1f });
        var (noneIn, noneOut) = BotLunges(NoLunge);
        TestContext.WriteLine($"lunges in {lungeIn}, out {lungeOut}; default {noneIn}/{noneOut}");
        Assert.IsGreaterThan(0, lungeIn);
        Assert.IsGreaterThan(0, lungeOut);
        // 後ろへ出るのは飛び込みの後だけ: 飛び込まない教科書（LungeRange 0）に出る気（LungeExit）だけ入れても、出ない。
        // （以前は 1 つの種の「出た数 ≤ 飛び込んだ数」で見ていた。複数の種の和では、1 度の飛び込みの後に複数回出ることがあり、大小は決まらない。）
        var (_, exitOnly) = BotLunges(NoLunge with { LungeExit = 1f });
        Assert.AreEqual(0, exitOnly, "backing out only follows a lunge in");
        Assert.AreEqual(0, noneIn + noneOut);
    }

    /// <summary>ボット: 前へ外す守りと一緒の飛び込み（LungeCounter を入れたときだけ）。外から飛び込んでくる相手に、守りの始めで飛び込む。</summary>
    [TestMethod]
    public void Bot_LungesInWithAForwardEvasion()
    {
        var target = NoLunge with { Name = "t", LungeRange = 0.8f }; // 外から飛び込んで打ってくる相手（守りを始める時に、相手はまだ拳の届く外にいる）
        // 2026-12-09（体の版 125 仮: 当たった部位への角力積を外した）: 打たれた相手の下がり方が変わり、種 3 の 20 秒の守りの数が入れ替わる（種ごとに 0 か 2〜3 回）ので、種 3〜6 の和で見る。
        var withEvasion = NoLunge with { LungeRange = 0.8f, LungeCounter = 1f, DefenseRate = 1f }; // 守りの数を増やす（教科書の守りの率では 20 秒に 2 回ほど）
        var withoutCounter = NoLunge with { LungeRange = 0.8f, DefenseRate = 1f };
        var (evading, lunges, out_, evadingWithout) = (0, 0, 0, 0);
        for (var seed = 3; seed <= 6; seed++)
        {
            var with = BotStats(withEvasion, target, seed);
            evading += with.LungesEvading;
            lunges += with.LungesIn;
            out_ += with.LungesOut;
            evadingWithout += BotStats(withoutCounter, target, seed).LungesEvading;
        }

        TestContext.WriteLine($"lunges with an evasion {evading} of {lunges}; without LungeCounter {evadingWithout}");
        Assert.IsGreaterThan(0, evading);
        Assert.AreEqual(0, evadingWithout);
        Assert.AreEqual(0, out_, "no backing out without LungeExit");
    }

    /// <summary>飛び込んだ数の和（種 3〜6。体の版 124 仮の撃力の配り方で、種 3 の 20 秒に飛び込みが 0 になった。打たれた相手がどれだけ下がるかで外から詰める場面が変わるので、複数の種で数える）。</summary>
    private static (int In, int Out) BotLunges(BotStyle style)
    {
        var (lungesIn, lungesOut) = (0, 0);
        for (var seed = 3; seed <= 6; seed++)
        {
            var stats = BotStats(style, seed: seed);
            lungesIn += stats.LungesIn;
            lungesOut += stats.LungesOut;
        }

        return (lungesIn, lungesOut);
    }

    private static BotStats BotStats(BotStyle style, BotStyle? opponent = null, int seed = 3)
    {
        BoxerBot? bot = null;
        var target = opponent ?? BotCatalog.Boxer with { Name = "t", Attacks = false, DefenseRate = 0f, Prediction = 0f, CounterRate = 0f, ClinchRate = 0f };
        using var game = new BoxingGame(seed: seed, corners: new BoxingCorners("lunge", s => bot = new BoxerBot(style.Validated(), s), s => new BoxerBot(target, s)).StartingAtCorners());
        for (var t = 0f; t < 20f; t += Dt)
        {
            game.Step(default, Dt);
        }

        return bot!.Stats;
    }

    /// <summary>前へ歩いて、届く間合いが拳の届く所から腕の長さ × 0.65 外まで来たら止まり（惰性で少し進む）、弱攻撃を押す（<paramref name="step"/> なら前＋ステップと一緒に）。押してから 0.6 秒で詰めた距離 [m]。</summary>
    private static float PressFromOutside(BotStyle style, bool step, out int lunges)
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
        player.Input = step ? new FighterIntent(new Vector2(0f, 1f), Light: true, Step: true) : new FighterIntent(Vector2.Zero, Light: true);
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
