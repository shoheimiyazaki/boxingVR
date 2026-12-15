using System.Text.Json;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Motion;

namespace MiniRing.FighterKit;

/// <summary>窓と MCP が同じ検証を通して拳の技ファイルを書き戻す。</summary>
public static class StudioMoveEditor
{
    public static MoveFile Load(string root, string id, string name)
    {
        if (!FighterPackage.IsValidId(id) || !PunchBook.Names.TryGetValue(name, out var technique))
        {
            throw new InvalidDataException("ファイターまたは拳の技の名前が不正です");
        }
        var directory = FighterPackage.DirectoryOf(root, id);
        if (!Directory.Exists(directory)) { throw new DirectoryNotFoundException("編集できるパッケージがありません: " + id); }
        var path = Path.Combine(directory, "moves", name + ".move.json");
        if (File.Exists(path))
        {
            var file = MoveFile.Load(path);
            if (file.Id != name || file.Kind != "punch") { throw new InvalidDataException("技の id または種類がファイル名と違います"); }
            return file;
        }
        var fighter = CharacterRoster.LoadFile(directory, Kit.UserIds(root));
        return new MoveFile { Id = name, Kind = "punch", Punch = fighter.Style.Punches.MoveOf(technique) };
    }

    public static MoveFile Edit(string root, string id, string name, JsonElement values)
    {
        if (values.ValueKind != JsonValueKind.Object) { throw new InvalidDataException("values はオブジェクトです"); }
        var file = Load(root, id, name);
        var punch = file.Punch!;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var field in values.EnumerateObject())
        {
            if (!seen.Add(field.Name) || field.Value.ValueKind != JsonValueKind.Number || !field.Value.TryGetSingle(out var value) || !float.IsFinite(value))
            {
                throw new InvalidDataException($"{field.Name}: 数値を一度だけ指定してください");
            }
            punch = field.Name.ToLowerInvariant() switch
            {
                "lateral" => punch with { Lateral = value },
                "low" => punch with { Low = value },
                "overshoot" => punch with { Overshoot = value },
                "duration" => punch with { Duration = value },
                _ => throw new InvalidDataException($"{field.Name}: 編集できない値です"),
            };
        }
        return Save(root, id, file with { Punch = punch });
    }

    public static MoveFile Save(string root, string id, MoveFile file, Action<string, byte[]>? beforeReplace = null)
    {
        // 名前と既存パッケージを必ず検証してから書く。
        _ = Load(root, id, file.Id);
        if (file.Kind != "punch") { throw new InvalidDataException("拳の技が必要です"); }
        file.Validate();
        var directory = Path.Combine(FighterPackage.DirectoryOf(root, id), "moves");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, file.Id + ".move.json");
        var temp = Path.Combine(root, "." + Guid.NewGuid().ToString("N") + ".tmp");
        try { file.Save(temp); beforeReplace?.Invoke(path, File.ReadAllBytes(temp)); File.Move(temp, path, overwrite: true); }
        finally { if (File.Exists(temp)) { File.Delete(temp); } }
        return file;
    }
}
