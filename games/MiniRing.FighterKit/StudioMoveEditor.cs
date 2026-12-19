using System.Text.Json;
using MiniRing.Bots;
using MiniRing.Characters;
using MiniRing.Motion;

namespace MiniRing.FighterKit;

/// <summary>窓と MCP が同じ検証を通して拳の技ファイルを書き戻す。</summary>
public static class StudioMoveEditor
{
    /// <summary>元に戻す履歴の長さ（窓とMCPで共有。ファイルには残さない）。</summary>
    public const int HistoryLimit = 20;
    private static readonly Dictionary<string, List<byte[]?>> History = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object HistoryLock = new();

    public static bool CanMeasure(string name) => FighterMcpTools.PlayCombos.ContainsKey(name);

    /// <summary>袋を 8 秒（種 1）打たせた 1 発ごとの J の平均。武器持ち・型の無い技は null。窓と MCP が同じ測りを使う。</summary>
    public static double? MeanImpulse(string root, string id, string name)
    {
        if (!FighterMcpTools.PlayCombos.TryGetValue(name, out var combo)) { return null; }
        var fighter = FighterMcpData.Resolve(root, id).Character;
        if (fighter.Weapon is not null) { return null; }
        var run = MiniRing.Training.BagSession.Run(fighter.Style, fighter.Build, [new MiniRing.Training.BagRound(combo, 8f)], 1);
        return run.Punches.Count == 0 ? 0 : run.Punches.Average(p => p.Impulse);
    }

    private static string PathOf(string root, string id, string name)
        => Path.Combine(FighterPackage.DirectoryOf(root, id), "moves", name + ".move.json");

    /// <summary>直前の保存を取り消す。保存前に無かったファイルは消す。戻す物が無ければ false。</summary>
    public static bool Undo(string root, string id, string name)
    {
        _ = Load(root, id, name);
        var path = PathOf(root, id, name);
        byte[]? previous;
        lock (HistoryLock)
        {
            if (!History.TryGetValue(path, out var stack) || stack.Count == 0) { return false; }
            previous = stack[^1];
            stack.RemoveAt(stack.Count - 1);
        }
        if (previous is null) { File.Delete(path); }
        else { File.WriteAllBytes(path, previous); }
        return true;
    }

    private static void Remember(string path)
    {
        var before = File.Exists(path) ? File.ReadAllBytes(path) : null;
        lock (HistoryLock)
        {
            if (!History.TryGetValue(path, out var stack)) { History[path] = stack = []; }
            stack.Add(before);
            if (stack.Count > HistoryLimit) { stack.RemoveAt(0); }
        }
    }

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
        try
        {
            file.Save(temp);
            beforeReplace?.Invoke(path, File.ReadAllBytes(temp));
            Remember(path);
            File.Move(temp, path, overwrite: true);
        }
        finally { if (File.Exists(temp)) { File.Delete(temp); } }
        return file;
    }
}
