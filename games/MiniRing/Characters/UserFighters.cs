namespace MiniRing.Characters;

/// <summary>読めたユーザーのファイター（並びは目録の order → id）と、読めなかったパッケージの理由（フォルダと文）。</summary>
public sealed record UserFighterLoad(IReadOnlyList<FighterCharacter> Fighters, IReadOnlyList<UserFighterError> Errors, string Root)
{
    /// <summary>画面の知らせの 1 行（読めないパッケージがあれば、何人を外したか・どれか・最初の理由と直し方。無ければ null）。</summary>
    public string? Notice => Errors.Count == 0 ? null
        : $"読めないファイター {Errors.Count} 人を外しました（{string.Join("・", Errors.Select(e => Path.GetFileName(e.Directory)))}）: {Errors[0].Message} 直すには vgv-fighter check。";
}

/// <summary>読めなかったユーザーのパッケージ 1 つ: フォルダと理由（読み込みの文そのもの）。</summary>
public sealed record UserFighterError(string Directory, string Message);

/// <summary>
/// ユーザーのフォルダのファイター（ファイターキット <c>vgv-fighter</c> で作った・取り込んだパッケージ。docs/FIGHTER_KIT.md）。
/// ゲーム（デスクトップの選び）とキットが同じ場所・同じ厳しい読み込み（<see cref="CharacterRoster.LoadFile(string, IReadOnlyCollection{string})"/>）を通る。
/// 読めないパッケージは理由を返して外す（ゲームは落とさない）。組み込みと同じ id は読み込みが断る。
/// </summary>
public static class UserFighters
{
    /// <summary>ユーザーのフォルダを変える環境変数。</summary>
    public const string RootVariable = "VGV_FIGHTER_ROOT";

    /// <summary>既定のユーザーのフォルダ: <c>%LOCALAPPDATA%\MiniRing\fighters</c>（キャラメイク・キャンペーンと同じ <c>MiniRing</c> の下）。</summary>
    public static string DefaultRoot =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "MiniRing", "fighters");

    /// <summary>今のユーザーのフォルダ（<see cref="RootVariable"/> があればそれ、無ければ <see cref="DefaultRoot"/>）。</summary>
    public static string Root => Environment.GetEnvironmentVariable(RootVariable) is { Length: > 0 } fromEnv ? Path.GetFullPath(fromEnv) : DefaultRoot;

    /// <summary>
    /// <paramref name="root"/> のパッケージを全部読む。フォルダが無ければ空。1 つが読めなくても他は読む（理由は <see cref="UserFighterLoad.Errors"/>）。
    /// <c>education.vs</c> の相手には、組み込みのほか同じフォルダの id を認める（キットと同じ）。
    /// </summary>
    public static UserFighterLoad Load(string root)
    {
        ArgumentException.ThrowIfNullOrEmpty(root);
        if (!Directory.Exists(root))
        {
            return new UserFighterLoad([], [], root);
        }

        IReadOnlyList<string> ids;
        try
        {
            ids = FighterPackage.Ids(root);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new UserFighterLoad([], [new UserFighterError(root, e.Message)], root);
        }

        var fighters = new List<FighterCharacter>();
        var errors = new List<UserFighterError>();
        foreach (var id in ids)
        {
            var directory = FighterPackage.DirectoryOf(root, id);
            try
            {
                fighters.Add(CharacterRoster.LoadFile(directory, [.. ids.Where(other => other != id)]));
            }
            catch (Exception e) when (e is InvalidDataException or ArgumentException or IOException or UnauthorizedAccessException or InvalidOperationException
                or System.Text.Json.JsonException or FormatException)
            {
                errors.Add(new UserFighterError(directory, e.Message));
            }
        }

        return new UserFighterLoad([.. fighters.OrderBy(f => f.Order).ThenBy(f => f.Id, StringComparer.Ordinal)], errors, root);
    }

    /// <summary>
    /// 作成画面・キャラメイクで作った下書きをユーザーのフォルダへ保存する（<c>&lt;root&gt;/&lt;id&gt;/fighter.json</c>、パッケージの形）。
    /// 名簿の読み込み（<see cref="CharacterMaker.ToFile"/>）を通ってから書き、書いた後にもう一度ゲームと同じ読み込み（<see cref="CharacterRoster.LoadFile(string, IReadOnlyCollection{string})"/>）で読み直す
    /// （壊れたファイルを残さない）。同じ id が既にあれば <paramref name="overwrite"/> が要る。組み込みと同じ id は断る。
    /// </summary>
    /// <returns>読み直したファイターと、書いた目録のパス。</returns>
    public static (FighterCharacter Fighter, string Path) Save(CharacterDraft draft, string root, bool overwrite = false)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentException.ThrowIfNullOrEmpty(root);
        var others = Directory.Exists(root) ? FighterPackage.Ids(root) : [];
        var known = CharacterRoster.All.Select(c => c.Id).Concat(others).Distinct().ToList();
        var (checkedCharacter, json) = CharacterMaker.ToFile(draft, known);
        var id = checkedCharacter.Id;
        if (CharacterRoster.Find(id) is not null)
        {
            throw new InvalidDataException($"id '{id}' は組み込みの名簿にいます。別の名前（id）にしてください。");
        }

        var path = FighterPackage.ManifestPath(root, id);
        if (File.Exists(path) && !overwrite)
        {
            throw new InvalidDataException($"id '{id}' のファイターは既にあります（{path}）。別の名前にするか、上書きしてください。");
        }

        FighterPackage.RefuseLeftoverWeapon(FighterPackage.DirectoryOf(root, id), checkedCharacter);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, json, new System.Text.UTF8Encoding(false));
        try
        {
            if (CharacterFile.CustomWeapon(checkedCharacter) is { } weapon)
            {
                FighterPackage.WriteWeapon(FighterPackage.DirectoryOf(root, id), weapon);
            }

            File.Move(temp, path, overwrite: true);
            var reread = CharacterRoster.LoadFile(FighterPackage.DirectoryOf(root, id), [.. others.Where(other => other != id)]);
            return (reread, path);
        }
        catch
        {
            if (File.Exists(temp)) { File.Delete(temp); }
            throw;
        }
    }

    /// <summary>組み込みの名簿の後ろにユーザーのファイターを並べた名簿（ゲームの選び）。</summary>
    public static IReadOnlyList<FighterCharacter> WithBuiltIns(UserFighterLoad load)
    {
        ArgumentNullException.ThrowIfNull(load);
        return [.. CharacterRoster.All, .. load.Fighters];
    }
}
