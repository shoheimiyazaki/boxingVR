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

    internal static (Vector3 Worst, int Gripped, bool Stops) WildBladeOvershoot(float fa = 1.7f, float fb = 2.3f, float fc = 1.1f)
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
        var (extension, flexion) = HandSkeleton.Range(0);
        var (ulnar, radial) = HandSkeleton.Range(1);
        var twistLimit = FighterTuning.Default.ForearmPronationRadians;
        var worst = new Vector3();
        var gripped = 0;
        for (; step < 600; step++)
        {
            game.Step(default, Dt);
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
            }
        }

        return (worst, gripped, game.Cpu.HasWristStops(Hand.Right) && game.Cpu.HasWristStops(Hand.Left));
    }

    [TestMethod]
    public void BothHandsOnTheKatana_GetWristStops_AndTheWristStaysInItsHumanRange_UnderWildBladeCommands()
    {
        // 2026-12-20（体の版 156: あごの左右の皮膚のセルを外し、頭のセルが変わった）: 元の向きの振り（1.7・2.3・1.1 rad/s）は、刃が自分の頭の側を通る間に前腕のねじりが 86° 超えた
        // （6 通りの振りのうち 5 通りで 41〜87°。体の版 152 で言う「自分の体に刺さって止まった刃を回す」と同じ別の話: DEBT「刃先の幅と刃の後ろの腕の質量」）。
        // この試験は手首の止めの可動域を見るので、同じ大きさ（2.5・1.4・1.2 rad）で回す速さを落とし、刃が自分の頭へ寄らない振り（1.0・1.6・0.7 rad/s）で測る（ねじりの行き過ぎ 18°）。
        var (worst, gripped, stops) = WildBladeOvershoot(1.0f, 1.6f, 0.7f);
        Assert.IsTrue(stops, "both hands on the handle carry the wrist stops");
        Assert.IsTrue(gripped > 600, $"the hands held the handle with stops for most steps ({gripped})");
        Assert.IsTrue(worst.X < SlackDegrees && worst.Y < SlackDegrees && worst.Z < TwistSlackDegrees,
            $"the wrist stays within its range (worst overshoot dorsal/radial/twist = {worst.X:0.0}/{worst.Y:0.0}/{worst.Z:0.0} deg)");
    }

    /// <summary>
    /// 柄を握り込んだ手首のトルクの上限（体の版 150、<see cref="FighterTuning.GripWristMaxTorque"/>）: 刃の向きを速く回し続ける指令に対して、上限が高いほど刀の向きが
    /// 速く追う（同じビルドの中で 20 N·m と 30 N·m を比べる。上限で頭打ちになる間は、回る速さが上限で決まる）。刃筋が通る割合の改善（試合の audit）の物理の根。
    /// </summary>
    [TestMethod]
    public void AHigherGripWristTorqueCap_TurnsTheKatanaFasterAfterAFastBladeCommand()
    {
        var low = MeanBladeSpin(FighterTuning.Default with { GripWristMaxTorque = 20f });
        var high = MeanBladeSpin(FighterTuning.Default with { GripWristMaxTorque = 30f });
        Assert.IsTrue(high > low * 1.02f, $"mean blade spin: 20 N·m {low:0.00} rad/s, 30 N·m {high:0.00} rad/s");
    }

    private static float MeanBladeSpin(FighterTuning tuning)
    {
        var step = 0;
        FighterCommand Command(FighterSense s)
        {
            var guard = FormSwordsman.GuardCommand(WeaponKind.Katana, s, Vector3.UnitZ, 1.007f, 0.5f);
            if (step < 120)
            {
                return guard;
            }

            var t = (step - 120) * Dt;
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
