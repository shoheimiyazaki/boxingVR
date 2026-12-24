using System.Numerics;
using MiniRing.Locomotion;

namespace MiniRing.Tests;

/// <summary>
/// 仮想の足裏の広げ（<see cref="LocomotionTuning.AssistSoleMargin"/>、体の版 118）: 指令の作用点が足裏の外へ出た分に比例する水平の力を、足裏の側へ掛ける。
/// 外から足す近道なので、物理として効くこと（足裏が広ければ耐える押しに耐える）と、大きさが体重の何割かに収まること（自然に見える範囲）を確かめる。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class VirtualSoleAssistTests
{
    private const float Dt = 1f / 240f;

    /// <summary>止まって立つ体（支えの対の試合の体）へ、1 秒のあと全身へ後ろ向き（+Z）の速さ <paramref name="dv"/> を足し、4 秒後も立っているか。後ろへの押しが最も弱い向き。</summary>
    private static (bool Stands, float MaxAssistShare) PushedBack(float margin, float dv)
    {
        var tuning = FighterTuning.SupportPairFight with { Locomotion = FighterTuning.SupportPairFight.Locomotion! with { AssistSoleMargin = margin } };
        var corners = new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard());
        using var game = new BoxingGame(tuning, 1, corners);
        var cpu = game.Cpu;
        var weight = cpu.TotalMass * MathF.Abs(game.World.Gravity.Y);
        var maxShare = 0f;
        var pushStep = (int)MathF.Round(1f / Dt);
        for (var i = 0; i < pushStep + (int)MathF.Round(4f / Dt); i++)
        {
            if (i == pushStep)
            {
                var forward = Vector3.Transform(Vector3.UnitZ, game.World.GetState(cpu.Parts.Pelvis).Orientation);
                forward.Y = 0f;
                var back = -Vector3.Normalize(forward);
                foreach (var id in cpu.AllParts.Where(cpu.Owns))
                {
                    game.World.ApplyLinearImpulse(id, back * dv * game.World.GetMass(id));
                }
            }

            game.Step(default, Dt);
            if (cpu.LocomotionLayer?.Components is { } components)
            {
                maxShare = MathF.Max(maxShare, components.AssistForce.Length() / weight);
            }

            if (cpu.State != FighterState.Standing || cpu.PelvisPosition.Y - BoxingGame.RingSurfaceHeight < 0.5f)
            {
                return (false, maxShare);
            }
        }

        return (true, maxShare);
    }

    [TestMethod]
    public void AWiderVirtualSole_CarriesAPushTheBareSoleFallsFrom()
    {
        // 後ろへの押しの限界は、補助なしで約 0.82 m/s、広げ 0.10 m で約 1.23 m/s（plan §5.15）。その間の 1.15 m/s（2026-12-25: 顔を 12 通りに替えて測ると、体の版 171・172 とも
        // 補助なしの体は 1.0 m/s では 12 回に 2〜3 回立っていて、1.15 m/s では 1 度も立たず、広げた体は 12 回とも立つ）。
        var bare = PushedBack(0f, 1.15f);
        var wide = PushedBack(0.10f, 1.15f);
        Assert.IsFalse(bare.Stands, "without the virtual sole the body falls from this push");
        Assert.IsTrue(wide.Stands, "with the virtual sole it stays up");
        Assert.AreEqual(0f, bare.MaxAssistShare, "no margin, no assist force");
    }

    [TestMethod]
    public void TheAssistForce_StaysWithinWhatTheMarginAllows()
    {
        // 力の上限は、広げ量 × 縦の力 ÷ 重心の高さ。立った体の重心は 0.8 m 前後なので、縦の力が体重の 2 倍までなら体重の 0.10 × 2 / 0.8 = 25 % 未満。
        // 押しの衝撃の瞬間は縦の力が増えるので、余裕を見て 40 %（試合の統計の最大は 39 %）。
        var wide = PushedBack(0.10f, 1.0f);
        Assert.IsGreaterThan(0.01f, wide.MaxAssistShare, "the push does use the assist");
        Assert.IsLessThan(0.4f, wide.MaxAssistShare, "and the extra horizontal force stays a modest share of the body weight");
    }
}
