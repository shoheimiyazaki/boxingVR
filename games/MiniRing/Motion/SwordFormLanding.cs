using System.Text.Json;
using MiniRing.Weapons;

namespace MiniRing.Motion;

/// <summary>
/// 型が試合の中で当たった割合（その武器の全部の型の平均 = 1。10 本ぶんの平均を足してならした値）。キーボードの操作の測定（docs/INTENT_CONTROL.md「技の種類の測定」、
/// KeyboardVarietyProbe の種 1〜24）で数えた。体や刃の強さではなく、入力の側が技を選ぶときの表。止まった的で測る <see cref="SwordFormSkills"/> は、動く相手に当たる割合とほとんど対応しなかった。
/// </summary>
internal static class SwordFormLanding
{
    private static readonly Lazy<Dictionary<string, Dictionary<string, float>>> Measured = new(() =>
    {
        using var stream = typeof(SwordFormLanding).Assembly.GetManifestResourceStream("MiniRing.Motion.SwordFormLanding.json")
            ?? throw new InvalidOperationException("型の当たりやすさの表がありません。");
        return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, float>>>(stream)
            ?? throw new InvalidDataException("型の当たりやすさの表が空です。");
    });

    /// <summary>測っていない武器・型は 1（平均）。</summary>
    public static float Of(WeaponKind weapon, string name)
        => Measured.Value.GetValueOrDefault(Weapon.HandlingOf(weapon).ToString())?.GetValueOrDefault(name, 1f) ?? 1f;
}
