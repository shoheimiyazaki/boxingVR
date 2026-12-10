using MiniRing.Bots;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 2026-12-10: 刀の既定の型はラボの流れる型（<see cref="FormSwordsman.Forms"/>）になった。材料・受けを確かめるテスト（トンファー・盾）は、
/// 刃の当たり方を固定した旧型（<see cref="FormSwordsman.LegacyKatanaForms"/>）と旧型の構えで刀を振らせる（型の選び方でなく、受ける側の材料を見るため）。
/// </summary>
internal static class LegacyKatana
{
    /// <summary>旧型の構え（旧型の最初のフレーム）。</summary>
    public static MotionFrame Guard => FormSwordsman.LegacyKatanaForms[0].Frames[0];

    /// <summary>旧型 <paramref name="name"/> の技（<see cref="FormSwordsman.Techniques(WeaponKind, float)"/> と同じ組み立て、間合いの下限なし）。</summary>
    public static MotionTechnique Technique(string name, float armReach)
    {
        var form = FormSwordsman.LegacyKatanaForms.First(f => f.Name == name);
        var tech = new MotionTechnique(form.Name, WeaponKind.Katana, form, 1.408f, Skill: SwordFormSkills.For(WeaponKind.Katana, form.Name));
        return tech with { Range = StrikeDrill.ReachOf(tech, armReach) };
    }
}
