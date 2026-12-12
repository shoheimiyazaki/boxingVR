using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MiniRing.Characters;

namespace MiniRing.FighterKit;

/// <summary>Validated read and transactional edits of user fighter packages.</summary>
internal static class FighterMcpData
{
    internal static readonly object EditLock = new();

    public static JsonObject Read(string root, string id)
    {
        if (!FighterPackage.IsValidId(id))
        {
            throw KitException.Usage("id が不正です。", "Invalid fighter id.");
        }

        var fighter = Resolve(root, id);
        var text = fighter.Source == "builtin"
            ? CharacterRoster.BuiltInManifest(id)
            : FighterPackage.DecodeText(File.ReadAllBytes(FighterPackage.ManifestPath(root, id)));
        return new JsonObject
        {
            ["fighter"] = fighter.Describe(),
            ["manifest"] = JsonNode.Parse(text, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }),
            ["resolvedStyle"] = JsonNode.Parse(fighter.Character.Style.ToJson()),
        };
    }

    public static KitFighter Resolve(string root, string id)
    {
        if (!FighterPackage.IsValidId(id))
        {
            throw KitException.Usage("id が不正です。", "Invalid fighter id.");
        }
        if (Kit.UserIds(root).Contains(id))
        {
            return Kit.Find(root, FighterPackage.DirectoryOf(root, id));
        }
        if (CharacterRoster.Find(id) is { } builtIn)
        {
            return new KitFighter(builtIn, "builtin", null);
        }
        throw KitException.Usage($"ファイター '{id}' が見つかりません。", $"Fighter '{id}' was not found.");
    }
    public static JsonObject Edit(string root, string id, JsonArray edits)
    {
        lock (EditLock)
        {
            FighterMcpGuard.RejectLinkedPath(root);
            if (!FighterPackage.IsValidId(id) || CharacterRoster.Find(id) is not null || !Kit.UserIds(root).Contains(id))
            {
                throw KitException.Usage("編集できるのは自分のファイターの id だけです。", "Only your own fighter ids can be edited.");
            }

            var directory = FighterPackage.DirectoryOf(root, id);
            var manifestPath = FighterPackage.ManifestPath(root, id);
            if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0 || (File.GetAttributes(manifestPath) & FileAttributes.ReparsePoint) != 0)
            {
                throw new KitException(ExitCodes.CheckFailed, "link", "リンクを含むパッケージは編集できません。", "Packages containing links cannot be edited.");
            }

            var original = File.ReadAllBytes(manifestPath);
            var manifest = JsonNode.Parse(FighterPackage.DecodeText(original), documentOptions: new JsonDocumentOptions
            { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject
                ?? throw new KitException(ExitCodes.CheckFailed, "schema", "目録がオブジェクトではありません。", "Manifest must be an object.");

            foreach (var item in edits)
            {
                if (item is not JsonObject edit || edit["path"] is not JsonValue pathValue || !pathValue.TryGetValue<string>(out var path)
                    || !edit.ContainsKey("value"))
                {
                    throw KitException.Usage("各編集には path と value が必要です。", "Each edit requires path and value.");
                }

                var parts = path.Split('.');
                if (parts.Length == 0 || parts.Any(string.IsNullOrWhiteSpace) || parts[0] is "id" or "format" or "order")
                {
                    throw new KitException(ExitCodes.Usage, "edit-path", "編集できない項目です。", "This field cannot be edited.", manifestPath, path);
                }

                JsonNode current = manifest;
                foreach (var part in parts[..^1])
                {
                    if (current is JsonObject obj && obj[part] is JsonNode child)
                    {
                        current = child;
                    }
                    else if (current is JsonArray array && int.TryParse(part, out var i) && i >= 0 && i < array.Count && array[i] is JsonNode element)
                    {
                        current = element;
                    }
                    else
                    {
                        throw new KitException(ExitCodes.Usage, "edit-path", "項目が見つかりません。", "Field not found.", manifestPath, path);
                    }
                }
                var value = edit["value"]?.DeepClone();
                if (current is JsonObject target)
                {
                    target[parts[^1]] = value;
                }
                else if (current is JsonArray array && int.TryParse(parts[^1], out var index) && index >= 0 && index < array.Count)
                {
                    array[index] = value;
                }
                else
                {
                    throw new KitException(ExitCodes.Usage, "edit-path", "項目が見つかりません。", "Field not found.", manifestPath, path);
                }
            }

            // 体格を編集して、紹介の身長・体重を同じ編集で指定していなければ、体から決まる値へ自動で合わせる（docs/FIGHTER_KIT.md の MCP の節）。
            var editedPaths = edits.OfType<JsonObject>().Select(e => e["path"]?.GetValue<string>() ?? "").ToArray();
            if (editedPaths.Any(p => p.StartsWith("body.build", StringComparison.Ordinal))
                && !editedPaths.Any(p => p is "profile.heightCm" or "profile.weightKg"))
            {
                FitProfileCommand.FitInPlace(manifest, manifestPath);
            }

            var text = KitReport.ToJson(manifest) + "\n";
            var errors = SchemaValidator.Fighter.Validate(text);
            if (errors.Count > 0 && errors[0] is { } error)
            {
                throw new KitException(ExitCodes.CheckFailed, "schema", error.Message, error.MessageEn, manifestPath, error.Path);
            }

            var staging = Path.Combine(root, ".mcp-edit-" + Guid.NewGuid().ToString("N"));
            var staged = Path.Combine(staging, id);
            try
            {
                CopyDirectory(directory, staged);
                var stagedManifest = Path.Combine(staged, FighterPackage.ManifestName);
                File.WriteAllText(stagedManifest, text, new UTF8Encoding(false));
                FighterCharacter loaded;
                try { loaded = CharacterRoster.LoadFile(staged, [.. Kit.UserIds(root).Where(u => u != id)]); }
                catch (Exception e) when (e is InvalidDataException or ArgumentException or IOException or UnauthorizedAccessException or InvalidOperationException)
                {
                    throw new KitException(ExitCodes.CheckFailed, "load", e.Message, "Edited fighter does not load: " + e.Message, manifestPath, Kit.LoadErrorField(e.Message));
                }
                if (!File.ReadAllBytes(manifestPath).SequenceEqual(original))
                {
                    throw new KitException(ExitCodes.CheckFailed, "conflict", "編集中に目録が変更されました。", "Manifest changed during editing.", manifestPath);
                }
                // The validated file and destination are on the same volume. Only the manifest is replaced;
                // the rest of the package (including cards and assets) remains intact.
                FighterMcpHistory.Snapshot(root, id, original); // 書き換える前の目録を履歴へ（card/history）
                File.Move(stagedManifest, manifestPath, overwrite: true);
                return new JsonObject { ["fighter"] = new KitFighter(loaded, "user", directory).Describe(), ["manifest"] = manifestPath };
            }
            finally
            {
                if (Directory.Exists(staging))
                {
                    Directory.Delete(staging, recursive: true);
                }
            }
        }
    }

    internal static void ValidateDirectory(string source, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0)
        {
            throw new KitException(ExitCodes.CheckFailed, "link", "リンクを含むパッケージは編集できません。", "Packages containing links cannot be edited.");
        }
        foreach (var entry in Directory.EnumerateFileSystemEntries(source))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var attributes = File.GetAttributes(entry);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                throw new KitException(ExitCodes.CheckFailed, "link", "リンクを含むパッケージは編集できません。", "Packages containing links cannot be edited.");
            }
            if ((attributes & FileAttributes.Directory) != 0)
            {
                ValidateDirectory(entry, cancellationToken);
            }
        }
    }
    internal static void CopyDirectory(string source, string target, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(target);
        foreach (var entry in Directory.EnumerateFileSystemEntries(source))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var attributes = File.GetAttributes(entry);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                throw new KitException(ExitCodes.CheckFailed, "link", "リンクを含むパッケージは編集できません。", "Packages containing links cannot be edited.");
            }

            var destination = Path.Combine(target, Path.GetFileName(entry));
            if ((attributes & FileAttributes.Directory) != 0)
            {
                CopyDirectory(entry, destination, cancellationToken);
            }
            else
            {
                File.Copy(entry, destination);
            }
        }
    }
}
