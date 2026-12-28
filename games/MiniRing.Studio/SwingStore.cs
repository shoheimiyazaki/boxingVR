using MiniRing.Characters;
using MiniRing.Motion;
using MiniRing.Weapons;

namespace MiniRing.Studio;

/// <summary>
/// 技づくりの型（<c>kind: "flow"</c>）の置き場。型で動く武器を握るユーザーのファイターなら、そのパッケージの <c>moves/</c>（試合で使える）、
/// それ以外（組み込みのファイター・素手のファイター）は下書きの <c>&lt;ユーザーのフォルダ&gt;/_waza/</c>（パッケージではないのでファイターの一覧に出ない）。
/// </summary>
internal static class SwingStore
{
    public const string DraftFolder = "_waza";
    private const string Extension = ".move.json";

    /// <summary>このファイターのパッケージに武器の型を置けるか（素手のパッケージに置くと、厳しい読み込みで落ちる）。</summary>
    public static bool InPackage(string root, FighterCharacter fighter) =>
        fighter.Weapon is { } held && Weapon.HandlingOf(held) == WeaponKind.Katana && File.Exists(FighterPackage.ManifestPath(root, fighter.Id));

    public static string PathOf(string root, FighterCharacter fighter, string name) =>
        Path.Combine(InPackage(root, fighter) ? Path.Combine(FighterPackage.DirectoryOf(root, fighter.Id), "moves") : Path.Combine(root, DraftFolder), name + Extension);

    /// <summary>まだ使っていない名前（<paramref name="name"/>、あれば <c>-2</c>、<c>-3</c>…）。</summary>
    public static string FreeName(string root, FighterCharacter fighter, string name)
    {
        var free = name;
        for (var i = 2; File.Exists(PathOf(root, fighter, free)); i++)
        {
            free = $"{name}-{i}";
        }

        return free;
    }

    /// <summary>このファイターのパッケージの型（<c>moves/</c>、名前の順）と、そのファイル。組み込みのファイターなら空。</summary>
    public static IReadOnlyList<(MoveFile Move, string Path)> Own(string root, FighterCharacter fighter) =>
        InPackage(root, fighter) ? [.. fighter.Moves.Flows.Keys.Order(StringComparer.Ordinal).Select(id => (Id: id, Path: PathOf(root, fighter, id))).Where(f => File.Exists(f.Path)).Select(f => (Find(root, fighter.Id, f.Id).Move, f.Path))] : [];

    /// <summary>型の名前 → 教育が持つ間合いの差分 [m]（<c>education.weaponBot.Forms.&lt;型&gt;.Reach</c>）。書いていなければ null。</summary>
    public static Func<string, float?> StandoffsOf(FighterCharacter fighter)
    {
        var forms = fighter.Education.WeaponBot?["Forms"]?.AsObject();
        return name => (float?)forms?[name]?["Reach"];
    }

    /// <summary>名前で読む: パッケージの技 → 下書き → 組み込みの型（<c>flow-</c> は省ける）。無ければ <see cref="InvalidDataException"/>。</summary>
    public static MoveFile Load(string root, string fighterId, string name) => Find(root, fighterId, name).Move;

    /// <summary><see cref="Load"/> と、読んだファイル（組み込みの型なら null）。</summary>
    public static (MoveFile Move, string? Path) Find(string root, string fighterId, string name)
    {
        if (!FighterPackage.IsValidId(name) || !FighterPackage.IsValidId(fighterId))
        {
            throw new InvalidDataException($"技の名前が不正です: {name}");
        }

        foreach (var folder in new[] { Path.Combine(FighterPackage.DirectoryOf(root, fighterId), "moves"), Path.Combine(root, DraftFolder) })
        {
            var path = Path.Combine(folder, name + Extension);
            if (File.Exists(path))
            {
                return (SwingDraft(MoveFile.Load(path)), path);
            }
        }

        return (MoveExport.KatanaFlows().FirstOrDefault(m => m.Id == name || m.Id == "flow-" + name)
            ?? throw new InvalidDataException($"型 {name} がありません（組み込み: {string.Join(", ", MoveExport.KatanaFlows().Select(m => m.Id))}）"), null);
    }

    /// <summary>保存する名前: 保存先が <paramref name="owned"/>（机が読んだ / 書いたファイル）そのものなら同じ名前、違えば空いている名前。</summary>
    public static string NameToSave(string root, FighterCharacter fighter, string name, string? owned) =>
        owned is not null && string.Equals(Path.GetFullPath(PathOf(root, fighter, name)), Path.GetFullPath(owned), StringComparison.OrdinalIgnoreCase) ? name : FreeName(root, fighter, name);

    private static MoveFile SwingDraft(MoveFile move) => Training.SwingDraft.From(move).Move;

    /// <summary>
    /// 書く。パッケージへ書いたときは、書いた後のパッケージが読めることを確かめ、読めなければ元に戻して <see cref="InvalidDataException"/>。
    /// </summary>
    public static string Save(string root, FighterCharacter fighter, MoveFile move, Action<string, byte[]>? beforeReplace)
    {
        var path = PathOf(root, fighter, move.Id);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var before = File.Exists(path) ? File.ReadAllBytes(path) : null;
        var temp = Path.Combine(root, "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            move.Save(temp);
            beforeReplace?.Invoke(path, File.ReadAllBytes(temp));
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp)) { File.Delete(temp); }
        }

        if (InPackage(root, fighter) && FighterLoader.Load(root, fighter.Id) is { Fighter: null, Error: var error })
        {
            if (before is null) { File.Delete(path); } else { File.WriteAllBytes(path, before); }
            throw new InvalidDataException("保存するとファイターが読めなくなるので、元に戻しました: " + error);
        }

        return path;
    }
}
