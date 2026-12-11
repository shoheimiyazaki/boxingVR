using MiniRing.Characters;

namespace MiniRing.Studio;

/// <summary>表示するファイターを読む（厳しい読み込み: ゲームと同じ <see cref="CharacterRoster.LoadFile(string, IReadOnlyCollection{string})"/>）。読めなければ理由を返す（落とさない）。</summary>
public static class FighterLoader
{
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
