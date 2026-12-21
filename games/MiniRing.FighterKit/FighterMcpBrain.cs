using System.Text;
using System.Text.Json.Nodes;
using MiniRing.Brains;
using MiniRing.Characters;

namespace MiniRing.FighterKit;

/// <summary>脳のスクリプト（mind/brain.luau、docs/plans/LUAU_BRAIN_PLAN.md）の読み書き。書く前に組んで確かめ、読めないときは元のまま。</summary>
internal static class FighterMcpBrain
{
    public const string EntryPath = "mind/brain.luau";
    private const int MaxBytes = 64 * 1024;

    public static JsonObject Read(string root, string id)
    {
        var fighter = FighterMcpData.Resolve(root, id);
        var script = fighter.Character.MindScript;
        return new JsonObject
        {
            ["id"] = fighter.Character.Id,
            ["hasBrain"] = script is not null,
            ["script"] = script,
            ["entry"] = EntryPath,
            ["senseFields"] = new JsonArray(BrainControl.SenseFields.Select(f => (JsonNode?)JsonValue.Create(f)).ToArray()),
            ["rawFields"] = new JsonArray(BrainControl.RawFields.Select(f => (JsonNode?)JsonValue.Create(f)).ToArray()),
            ["guide"] = "docs/FIGHTER_KIT.md §3.1 / docs/plans/LUAU_BRAIN_PLAN.md。返す物: rules() / strike(name) / hold() / move() / 12 個の数。",
        };
    }

    /// <summary><paramref name="script"/> が空なら脳を外す（教科書と教育のボットに戻る）。</summary>
    public static JsonObject Write(string root, string id, string? script)
    {
        lock (FighterMcpData.EditLock)
        {
            FighterMcpGuard.RejectLinkedPath(root);
            if (!FighterPackage.IsValidId(id) || CharacterRoster.Find(id) is not null || !Kit.UserIds(root).Contains(id))
            {
                throw KitException.Usage("編集できるのは自分のファイターの id だけです。", "Only your own fighter ids can be edited.");
            }
            if (script is not null && Encoding.UTF8.GetByteCount(script) > MaxBytes)
            {
                throw KitException.Usage($"スクリプトは {MaxBytes / 1024} KiB までです。", $"Script is limited to {MaxBytes / 1024} KiB.");
            }
            var directory = FighterPackage.DirectoryOf(root, id);
            var manifestPath = FighterPackage.ManifestPath(root, id);
            var original = File.ReadAllBytes(manifestPath);
            var manifest = JsonNode.Parse(FighterPackage.DecodeText(original), documentOptions: new System.Text.Json.JsonDocumentOptions
            { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject
                ?? throw new KitException(ExitCodes.CheckFailed, "schema", "目録がオブジェクトではありません。", "Manifest must be an object.");

            var remove = string.IsNullOrWhiteSpace(script);
            var mind = manifest["mind"] as JsonObject;
            if (remove)
            {
                if (mind is not null) { mind.Remove("scripts"); if (mind.Count == 0) { manifest.Remove("mind"); } }
            }
            else
            {
                if (mind is null) { mind = new JsonObject(); manifest["mind"] = mind; }
                mind["scripts"] = new JsonArray(EntryPath);
            }
            var text = KitReport.ToJson(manifest) + "\n";
            var errors = SchemaValidator.Fighter.Validate(text);
            if (errors.Count > 0 && errors[0] is { } error)
            {
                throw new KitException(ExitCodes.CheckFailed, "schema", error.Message, error.MessageEn, manifestPath, error.Path);
            }

            var staging = Path.Combine(root, ".mcp-brain-" + Guid.NewGuid().ToString("N"));
            var staged = Path.Combine(staging, id);
            try
            {
                FighterMcpData.CopyDirectory(directory, staged);
                var stagedScript = Path.Combine(staged, "mind", "brain.luau");
                if (remove) { if (File.Exists(stagedScript)) { File.Delete(stagedScript); } }
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(stagedScript)!);
                    File.WriteAllText(stagedScript, script!.Replace("\r\n", "\n"), new UTF8Encoding(false));
                }
                File.WriteAllText(Path.Combine(staged, FighterPackage.ManifestName), text, new UTF8Encoding(false));
                FighterCharacter loaded;
                try { loaded = CharacterRoster.LoadFile(staged, [.. Kit.UserIds(root).Where(u => u != id)]); }
                catch (Exception e) when (e is InvalidDataException or ArgumentException or IOException or UnauthorizedAccessException or InvalidOperationException)
                {
                    throw new KitException(ExitCodes.CheckFailed, "load", e.Message, "Brain script does not load: " + e.Message, Path.Combine(directory, "mind", "brain.luau"), "mind.scripts");
                }
                if (!File.ReadAllBytes(manifestPath).SequenceEqual(original))
                {
                    throw new KitException(ExitCodes.CheckFailed, "conflict", "編集中に目録が変更されました。", "Manifest changed during editing.", manifestPath);
                }
                var target = Path.Combine(directory, "mind", "brain.luau");
                if (File.Exists(target))
                {
                    var history = Path.Combine(directory, "card", "history");
                    Directory.CreateDirectory(history);
                    File.Copy(target, Path.Combine(history, "brain-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff", System.Globalization.CultureInfo.InvariantCulture) + ".luau"), overwrite: false);
                }
                FighterMcpHistory.Snapshot(root, id, original);
                if (remove) { if (File.Exists(target)) { File.Delete(target); } }
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Copy(stagedScript, target, overwrite: true);
                }
                File.Move(Path.Combine(staged, FighterPackage.ManifestName), manifestPath, overwrite: true);
                return new JsonObject { ["fighter"] = new KitFighter(loaded, "user", directory).Describe(), ["hasBrain"] = !remove, ["script"] = remove ? null : EntryPath };
            }
            finally { if (Directory.Exists(staging)) { Directory.Delete(staging, recursive: true); } }
        }
    }
}
