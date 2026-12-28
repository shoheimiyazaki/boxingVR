using MiniRing.Characters;

namespace MiniRing.Arena;

/// <summary>コマンドの引数で渡すキャラクター: 名簿かランキングの選手の id か、キャラクターのファイル（.json）か、パッケージのフォルダ（<c>&lt;id&gt;/fighter.json</c> を持つ）。</summary>
internal static class CharacterArg
{
    /// <summary>ファイルとフォルダは名簿と同じ検証を通す（<c>CharacterRoster.LoadFile</c>）。</summary>
    public static FighterCharacter Resolve(string value)
        => value.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || Directory.Exists(value) ? CharacterRoster.LoadFile(value) : Ranking.RankedPool.Find(value) ?? CharacterRoster.Get(value);
}
