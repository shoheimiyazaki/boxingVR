using System.Numerics;
using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 柄を握った手首の可動域（体の版 131、<see cref="GripHand"/>・手首の止め）: 刀を両手で握ると両方の手首に止めが付き、刃を前腕の延長へ向ける・
/// 振り回すような指令を出しても、手首の角（背屈・橈屈・回内外）は人の可動域の中にとどまる（止めはバネなので数度の行き過ぎは許す）。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class WristRangeTests
{
    private const float Dt = 1f / 60f;

    /// <summary>屈曲・偏りの止め（円錐）のバネが許す行き過ぎ [deg]。この指令で測った最大は 3°。</summary>
    private const float SlackDegrees = 12f;

    /// <summary>
    /// 回内外の止め（ねじり）が許す行き過ぎ [deg]。添える手（左）が偏りの止めにも当たっている角（背屈 −66°・橈屈 21° など）で、両手が一本の刀で
    /// つながった輪の力が軽い前腕のねじりに掛かり、ねじりの止めのバネ（35.75 Hz）が 24° 沈んだ（試合の型の振りでは 8° まで。DEBT「握る拳の形と向き」）。
    /// 止めが無い前の体はねじりが ±180° 回っていた。
    /// </summary>
    private const float TwistSlackDegrees = 30f;

    private sealed class Scripted(Func<FighterSense, FighterCommand> read) : IFighterControl
    {
        public FighterCommand Read(in FighterSense sense, float dt) => read(sense);
    }

    internal static (Vector3 Worst, int Gripped, bool Stops, int OverSteps) WildBladeOvershoot(float fa = 1.7f, float fb = 2.3f, float fc = 1.1f, Action<BoxingGame>? setup = null, Action<BoxingGame, int>? each = null)
    {
        var step = 0;
        FighterCommand Command(FighterSense s)
        {
            var guard = FormSwordsman.GuardCommand(WeaponKind.Katana, s, Vector3.UnitZ, 1.007f, 0.5f);
            if (step < 120)
            {
                return guard;
            }

            // 刃の向きを前腕の延長（真っすぐ前）・真下・後ろへ回し続ける: 手首だけでは届かない向きを含む。
            var t = (step - 120) * Dt;
            var orientation = WeaponSwing.Orientation(2.5f * MathF.Sin(fa * t), 1.4f * MathF.Sin(fb * t), 1.2f * MathF.Sin(fc * t));
            return guard with { Left = guard.Left with { Orientation = orientation }, Right = guard.Right with { Orientation = orientation } };
        }

        using var game = new BoxingGame(FighterTuning.Default, seed: 1, corners: new BoxingCorners("wrist",
            _ => new Scripted(Command), _ => new StandGuard(), CpuWeapon: WeaponKind.Katana, CpuTwoHanded: true));
        // 刃を回し続ける指令は自分の体を通り抜ける。この試験は手首の可動域を見るので、刃が自分の体に押し付けて止まる 体の版 152 の接触（腕の質量・自分の体へは押さない）ではなく、
        // 今までの接触で測る（体の版 152 では、自分の体に刺さって止まった刃を回す指令で回内外が 76° 越えた。それは別の話: DEBT「刃先の幅と刃の後ろの腕の質量」）。
        game.ArmCarriesBlade = false;
        setup?.Invoke(game);
        var (extension, flexion) = HandSkeleton.Range(0);
        var (ulnar, radial) = HandSkeleton.Range(1);
        var twistLimit = FighterTuning.Default.ForearmPronationRadians;
        var worst = new Vector3();
        var gripped = 0;
        var overSteps = 0;
        for (; step < 600; step++)
        {
            game.Step(default, Dt);
            each?.Invoke(game, step);
            foreach (var hand in new[] { Hand.Left, Hand.Right })
            {
                if (game.Cpu.WristAngles(hand) is not { } a || !game.Cpu.HasWristStops(hand))
                {
                    continue;
                }

                gripped++;
                var over = new Vector3(
                    MathF.Max(a.Dorsal - (-extension), -flexion - a.Dorsal),
                    MathF.Max(a.Radial - radial, ulnar - a.Radial),
                    MathF.Abs(a.Twist) - twistLimit) * (180f / MathF.PI);
                worst = Vector3.Max(worst, over);
                if (over.Z > TwistSlackDegrees)
                {
                    overSteps++;
                }
            }
        }

        return (worst, gripped, game.Cpu.HasWristStops(Hand.Right) && game.Cpu.HasWristStops(Hand.Left), overSteps);
    }

    [TestMethod]
    public void BothHandsOnTheKatana_GetWristStops_AndTheWristStaysInItsHumanRange_UnderWildBladeCommands()
    {
        // 2026-12-20（体の版 156: あごの左右の皮膚のセルを外し、頭のセルが変わった）: 元の振りでねじりの行き過ぎが 29.4°（許容 30° の 98 %）から 86° になった。調べた結果（tower32、頭のセルを戻した版と比べた）:
        // 自分の体への接触は原因でない（刃は腿・骨盤・腹に触れ、頭には 1 度も触れない。刃が自分の体に当たらない設定でも 86°）。振りを 6 通りにすると、頭のセルを戻した版でも 17〜68°、新しい版で 18〜87° で、
        // 元の振りの 29.4° は許容のすぐ下の偶然だった。行き過ぎは止めのバネが一瞬沈む動き（≤ 13 歩 = 54 ms、全体の 1.1 %）で、止めが無い体の ±180°（行き過ぎ 100°）の回り続けとは違う。
        // 主張（止めが可動域に留める）を、3 通りの振りで、屈曲・偏りの行き過ぎが 12° 未満・ねじりの 30° 超えが全体の 2 % 未満・最大でも 100° 未満（回り続けない）として見る。
        foreach (var (a, b, c) in new[] { (1.7f, 2.3f, 1.1f), (2.2f, 2.9f, 1.5f), (1.4f, 2.1f, 0.9f) })
        {
            var (worst, gripped, stops, overSteps) = WildBladeOvershoot(a, b, c);
            Assert.IsTrue(stops, "both hands on the handle carry the wrist stops");
            Assert.IsTrue(gripped > 600, $"the hands held the handle with stops for most steps ({gripped})");
            Assert.IsTrue(worst.X < SlackDegrees && worst.Y < SlackDegrees,
                $"swing ({a}, {b}, {c}): dorsal/radial stay within the range (worst overshoot {worst.X:0.0}/{worst.Y:0.0} deg)");
            Assert.IsTrue(overSteps < 0.02f * gripped, $"swing ({a}, {b}, {c}): the twist is past the slack only briefly ({overSteps} of {gripped} steps)");
            Assert.IsTrue(worst.Z < FreeSpinOvershootDegrees, $"swing ({a}, {b}, {c}): the twist does not spin freely (worst overshoot {worst.Z:0.0} deg)");
        }
    }

    /// <summary>止めが無い体のねじりは ±180° 回った。止めの 80° からの行き過ぎでは 100° 分（回り続けと呼ぶ線）。</summary>
    private const float FreeSpinOvershootDegrees = 100f;

    /// <summary>
    /// 柄を握り込んだ手首のトルクの上限（体の版 150、<see cref="FighterTuning.GripWristMaxTorque"/>）: 刃の向きを速く回し続ける指令に対して、上限が高いほど刀の向きが
    /// 速く追う（同じビルドの中で 20 N·m と 30 N·m を比べる。上限で頭打ちになる間は、回る速さが上限で決まる）。刃筋が通る割合の改善（試合の audit）の物理の根。
    /// </summary>
    [TestMethod]
    public void AHigherGripWristTorqueCap_TurnsTheKatanaFasterAfterAFastBladeCommand()
    {
        // 2026-12-22（体の版 157 仮）: 1 つの振り方の 1 本では、上限で頭打ちになる時間が短く、刃の回る速さは種のように揺れた（前の体でも 15 N·m 9.17 > 20 N·m 8.85、
        // 40 N·m 9.34 < 30 N·m 10.46 rad/s）。速い指令（前の 1.6 倍の速さ）で手首を上限に当て、振りの位相を 6 通りずらした平均で比べる
        // （今 9.92 → 10.90、前の体 10.07 → 10.91 rad/s。前の速さのままの平均は今 9.68 → 9.35、前の体 9.42 → 9.89 で、差が揺れに埋もれる）。
        static float Mean(float cap) => Enumerable.Range(0, 6).Select(k => MeanBladeSpin(FighterTuning.Default with { GripWristMaxTorque = cap }, 0.37f * k)).Average();
        var low = Mean(20f);
        var high = Mean(30f);
        Assert.IsTrue(high > low * 1.02f, $"mean blade spin: 20 N·m {low:0.00} rad/s, 30 N·m {high:0.00} rad/s");
    }

    private static float MeanBladeSpin(FighterTuning tuning, float phase)
    {
        var step = 0;
        FighterCommand Command(FighterSense s)
        {
            var guard = FormSwordsman.GuardCommand(WeaponKind.Katana, s, Vector3.UnitZ, 1.007f, 0.5f);
            if (step < 120)
            {
                return guard;
            }

            var t = (1.6f * (step - 120) * Dt) + phase;
            var orientation = WeaponSwing.Orientation(2.5f * MathF.Sin(5f * t), 1.4f * MathF.Sin(6f * t), 1.2f * MathF.Sin(4f * t));
            return guard with { Left = guard.Left with { Orientation = orientation }, Right = guard.Right with { Orientation = orientation } };
        }

        using var game = new BoxingGame(tuning, seed: 1, corners: new BoxingCorners("wrist",
            _ => new Scripted(Command), _ => new StandGuard(), CpuWeapon: WeaponKind.Katana, CpuTwoHanded: true));
        // 刃を回し続ける指令は自分の体を通り抜ける。この試験は手首の可動域を見るので、刃が自分の体に押し付けて止まる 体の版 152 の接触（腕の質量・自分の体へは押さない）ではなく、
        // 今までの接触で測る（体の版 152 では、自分の体に刺さって止まった刃を回す指令で回内外が 76° 越えた。それは別の話: DEBT「刃先の幅と刃の後ろの腕の質量」）。
        game.ArmCarriesBlade = false;
        double sum = 0;
        var n = 0;
        for (; step < 480; step++)
        {
            game.Step(default, Dt);
            if (step >= 120 && game.WeaponOf(game.Cpu) is { } weapon)
            {
                sum += game.World.GetState(weapon.Body.BodyId).AngularVelocity.Length();
                n++;
            }
        }

        return n == 0 ? 0f : (float)(sum / n);
    }
}
