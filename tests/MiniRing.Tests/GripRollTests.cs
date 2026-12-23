using System.Numerics;
using MiniRing.Bots;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 両手で握った棒は、手の中で柄の軸まわりに回り続けない（体の版 164、docs/BOJUTSU.md「握りの摩擦」）: 両手とも握ると手首の角度のサーボは外れ、残る 2 つの玉継手は
/// どちらも柄の軸の上にあるので、握りの摩擦が無ければ軸まわりを止める物が無い。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class GripRollTests
{
    private const float Dt = 1f / 240f, Settled = 1.5f, Seconds = 4f, SwingHz = 0.8f, SwingAngle = 0.6f;

    private sealed class Scripted(Func<FighterSense, FighterCommand> read) : IFighterControl
    {
        public FighterCommand Read(in FighterSense sense, float dt) => read(sense);
    }

    /// <summary>構えの棒を、胸の前で左右へ振り続ける（構えの指令の両手と武器の向きを体の縦の軸まわりに回す）。</summary>
    private static BoxingGame Swinging(FighterTuning tuning, bool slideLeft = false)
    {
        var step = 0;
        return new BoxingGame(tuning, seed: 1, corners: new BoxingCorners("grip-roll",
            _ => new Scripted(s =>
            {
                var guard = FormSwordsman.GuardCommand(WeaponKind.Staff, s, Vector3.UnitZ, 1.007f, 0.5f);
                var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, SwingAngle * MathF.Sin(MathF.Tau * SwingHz * Dt * step++));
                HandCommand Turned(HandCommand h) => h with
                {
                    TargetLocal = Vector3.Transform(h.TargetLocal, turn),
                    Orientation = h.Orientation is { } q ? Quaternion.Concatenate(q, turn) : null,
                };
                return guard with { Right = Turned(guard.Right), Left = Turned(guard.Left) with { Slide = slideLeft && step * Dt > Settled } };
            }),
            _ => new StandGuard(), CpuWeapon: WeaponKind.Staff, CpuTwoHanded: true));
    }

    /// <summary>両手で握っている歩の、武器の向きの指令からの軸まわりのずれ [°]（95 %）。</summary>
    private static float RollError(FighterTuning tuning)
    {
        using var game = Swinging(tuning);
        var errors = new List<float>();
        for (var t = 0f; t < Seconds; t += Dt)
        {
            game.Step(default, Dt);
            var me = game.Cpu;
            if (t > Settled && me.GripsWeapon(Hand.Right) && me.GripsWeapon(Hand.Left) && me.LastCommand.Right.Orientation is { } local && game.WeaponOf(me) is { } staff)
            {
                var desired = Quaternion.Concatenate(local, Quaternion.CreateFromAxisAngle(Vector3.UnitY, me.Frame.YawRadians));
                errors.Add(MathF.Abs(Fighter.AxialError(game.World.GetState(staff.Body.BodyId).Orientation, desired)) * 180f / MathF.PI);
            }
        }

        Assert.IsTrue(errors.Count > 100, $"両手で握っている歩が足りない（{errors.Count}）");
        errors.Sort();
        return errors[(int)(0.95f * (errors.Count - 1))];
    }

    [TestMethod]
    public void AStaffHeldInBothHands_DoesNotSpinInTheHands_BecauseTheGripHasFriction()
    {
        var held = RollError(FighterTuning.Default);
        var slippery = RollError(FighterTuning.Default with { GripRollFriction = 0f });
        Console.WriteLine($"軸まわりのずれ 95 %: 摩擦あり {held:0.0}°、摩擦なし {slippery:0.0}°");
        Assert.IsTrue(held < 0.25f * slippery, $"握りの摩擦が棒の回りを止めていない（あり {held:0.0}°、なし {slippery:0.0}°）");
        Assert.IsTrue(held < 15f, $"棒が手の中で回っている（{held:0.0}°）");
    }

    [TestMethod]
    public void ASlidingHand_GivesNoTorqueAboutTheShaft()
    {
        using var game = Swinging(FighterTuning.Default, slideLeft: true);
        var held = false;
        for (var t = 0f; t < Seconds; t += Dt)
        {
            game.Step(default, Dt);
            held |= t < Settled && game.Cpu.HoldsGripRoll(Hand.Left);
            Assert.IsFalse(t > Settled + 0.1f && game.Cpu.HoldsGripRoll(Hand.Left), $"{t:0.00} 秒: 滑らせている手が軸まわりのトルクを持っている");
        }

        Assert.IsTrue(held, "滑らせる前の手が、軸まわりを支えていない");
    }

    [TestMethod]
    public void TheAxialError_ReadsTheTwistAboutTheShaft_AndFadesAsTheShaftPointsElsewhere()
    {
        var twist = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.4f);
        Assert.AreEqual(0.4f, MathF.Abs(Fighter.AxialError(Quaternion.Identity, twist)), 1e-3f);
        Assert.AreEqual(-Fighter.AxialError(Quaternion.Identity, twist), Fighter.AxialError(twist, Quaternion.Identity), 1e-3f);
        Assert.AreEqual(0f, Fighter.AxialError(Quaternion.Identity, Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.7f)), 1e-3f);
        var opposite = Quaternion.Concatenate(twist, Quaternion.CreateFromAxisAngle(Vector3.UnitY, 3.1f));
        Assert.IsTrue(MathF.Abs(Fighter.AxialError(Quaternion.Identity, opposite)) < 0.01f, "軸が反対を向くと、軸まわりのずれは決められないので 0 へ消える");
    }
}
