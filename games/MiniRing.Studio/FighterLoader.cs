using MiniRing.Characters;

namespace MiniRing.Studio;

/// <summary>表示するファイターを読む（厳しい読み込み: ゲームと同じ <see cref="CharacterRoster.LoadFile(string, IReadOnlyCollection{string})"/>）。読めなければ理由を返す（落とさない）。</summary>
public static class FighterLoader
{
    /// <summary>履歴の版（<c>card/history/&lt;ハッシュ&gt;.json</c>）のファイターを読む。厳しい読み込みは一時の別の所で行い、パッケージは変えない。</summary>
    public static (FighterCharacter? Fighter, string? Error) LoadHistory(string root, string id, string hash)
    {
        if (!FighterPackage.IsValidId(id) || !FighterPackage.IsValidHash(hash)) { return (null, "id かハッシュの形が不正です"); }
        var file = Path.Combine(FighterPackage.DirectoryOf(root, id), FighterPackage.CardFolder, "history", hash[FighterPackage.HashPrefix.Length..] + ".json");
        if (!File.Exists(file)) { return (null, $"履歴に {hash} がありません"); }
        var temp = Path.Combine(Path.GetTempPath(), "vgv_ghost_" + Guid.NewGuid().ToString("N"));
        try
        {
            var directory = Path.Combine(temp, id);
            Directory.CreateDirectory(directory);
            File.Copy(file, Path.Combine(directory, FighterPackage.ManifestName));
            return (CharacterRoster.LoadFile(directory, FighterPackage.Ids(root).Where(o => o != id).ToArray()), null);
        }
        catch (Exception e) when (e is InvalidDataException or ArgumentException or IOException or UnauthorizedAccessException or InvalidOperationException
            or System.Text.Json.JsonException or FormatException)
        {
            return (null, $"{id} の履歴 {hash}: {e.Message}");
        }
        finally
        {
            try { if (Directory.Exists(temp)) { Directory.Delete(temp, recursive: true); } }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.Error.WriteLine("一時フォルダを消せません / cannot remove temp: " + e.Message); }
        }
    }

    public static (FighterCharacter? Fighter, string? Error) Load(string root, string id)
    {
        if (!FighterPackage.IsValidId(id)) { return (null, $"id が不正です: {id}"); }
        var directory = FighterPackage.DirectoryOf(root, id);
        if (Directory.Exists(directory))
        {
            try
            {
                var others = FighterPackage.Ids(root).Where(o => o != id).ToArray();
                return (CharacterRoster.LoadFile(directory, others), null);
            }
            catch (Exception e) when (e is InvalidDataException or ArgumentException or IOException or UnauthorizedAccessException or InvalidOperationException
                or System.Text.Json.JsonException or FormatException)
            {
                return (null, $"{id}: {e.Message}");
            }
        }
        var builtIn = CharacterRoster.All.FirstOrDefault(c => c.Id == id);
        return builtIn is null ? (null, $"ファイター {id} が見つかりません（{root}）") : (builtIn, null);
    }
}
