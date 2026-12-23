namespace MiniRing.Weapons;

/// <summary>銃 1 種の呼び名（docs/FIREARMS.md §1）。ゲームの中では、実在の製品名でなく種類の名で呼ぶ。</summary>
/// <param name="Kind">種類。</param>
/// <param name="Id">コマンド・ファイル・教科書（Bots/weapons/&lt;Id&gt;.json）で使う短い名。</param>
/// <param name="Name">表示の名。</param>
/// <param name="EnglishName">英語の表示の名。</param>
/// <param name="Note">中継の札の一言。</param>
/// <param name="EnglishNote">中継の札の一言（英語）。</param>
public sealed record FirearmEntry(WeaponKind Kind, string Id, string Name, string EnglishName, string Note, string EnglishNote);

/// <summary>銃の一覧。種類を足すときは、ここと <see cref="FirearmSpec"/>・<see cref="FirearmShapes"/>・教科書の JSON を足す。</summary>
public static class FirearmCatalog
{
    public static IReadOnlyList<FirearmEntry> All { get; } =
    [
        new(WeaponKind.Pistol, "pistol", "拳銃", "Pistol", "両手で構える・弾倉 15 発", "Two-handed hold · 15-round magazine"),
        new(WeaponKind.Pistol45, "pistol45", ".45 口径自動拳銃", ".45 Pistol", "重く遅い弾・弾倉 7 発", "Heavy, slow bullet · 7-round magazine"),
        new(WeaponKind.Pistol9, "pistol9", "9 mm 軍用拳銃", "9 mm Service Pistol", "鋼の枠・弾倉 15 発", "Metal frame · 15-round magazine"),
        new(WeaponKind.Revolver, "revolver", "リボルバー", "Revolver", ".357 マグナム・回転弾倉 6 発", ".357 Magnum · 6-shot cylinder"),
        new(WeaponKind.Shotgun, "shotgun", "ショットガン", "Shotgun", "肩当て・先台を引いて撃つ", "Shouldered · pump action"),
        new(WeaponKind.OverUnder, "overunder", "上下二連ショットガン", "Over-Under Shotgun", "肩当て・銃身を折って 2 発を込める", "Shouldered · two barrels, break action"),
        new(WeaponKind.SubmachineGun, "smg", "サブマシンガン", "Submachine Gun", "肩当て・連射", "Shouldered · automatic fire"),
        new(WeaponKind.AssaultRifle, "rifle", "アサルトライフル", "Assault Rifle", "7.62 mm・連射・弾倉 30 発", "7.62 mm · automatic · 30-round magazine"),
        new(WeaponKind.AntiMaterielRifle, "antimateriel", "対物ライフル", "Anti-Materiel Rifle", "12.7 mm・弾倉 10 発", "12.7 mm · 10-round magazine"),
    ];

    /// <summary>コマンドの引数に書く名の一覧（a|b|c）。</summary>
    public static string Ids { get; } = string.Join('|', All.Select(e => e.Id));

    /// <summary>種類 <paramref name="kind"/> の呼び名。銃でなければ null。</summary>
    public static FirearmEntry? Find(WeaponKind kind) => All.FirstOrDefault(e => e.Kind == kind);

    /// <summary>短い名 <paramref name="id"/> の銃。無ければ null。</summary>
    public static FirearmEntry? Find(string id) => All.FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));
}
