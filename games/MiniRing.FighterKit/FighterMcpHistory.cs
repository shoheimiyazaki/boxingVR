using System.Globalization;
using System.Text.Json.Nodes;
using MiniRing.Characters;

namespace MiniRing.FighterKit;

/// <summary>
/// パッケージの版の履歴（docs/plans/FIGHTER_STUDIO_PLAN.md S6）: <c>fighter_edit</c>・<c>fighter_train</c>・戻すたびに、書き換える前の目録を
/// <c>card/history/&lt;中身のハッシュ&gt;.json</c> に残す（card はハッシュと読み込みの外なので、履歴でパッケージの中身は変わらない）。上限は <see cref="MaxVersions"/> 版で、古い物から消す。
/// 戻す（<see cref="Restore"/>）のも 1 つの版として残る（戻す前の今の目録を履歴へ置く）。同じ中身は 1 つにまとまる。
/// </summary>
internal static class FighterMcpHistory
{
    public const int MaxVersions = 50;
    public const string FolderName = "history";

    private static string Folder(string root, string id) => Path.Combine(FighterPackage.DirectoryOf(root, id), FighterPackage.CardFolder, FolderName);

    /// <summary>目録のバイト列の中身のハッシュ（<see cref="FighterPackage.ReadDirectory"/> のハッシュと同じ値）。</summary>
    public static string HashOf(byte[] manifestBytes) => FighterPackage.HashOfManifest(FighterPackage.DecodeText(manifestBytes));

    private static string FileOf(string root, string id, string hash) => Path.Combine(Folder(root, id), hash[FighterPackage.HashPrefix.Length..] + ".json");

    /// <summary>
    /// 書き換える前の目録 <paramref name="manifestBytes"/> を履歴へ残す（同じ中身が既にあれば新しさだけ更新）。上限を超えた古い版を消す。残した版のハッシュを返す。
    /// </summary>
    public static string Snapshot(string root, string id, byte[] manifestBytes)
    {
        var hash = HashOf(manifestBytes);
        var folder = Folder(root, id);
        Directory.CreateDirectory(folder);
        var path = FileOf(root, id, hash);
        if (File.Exists(path)) { File.SetLastWriteTimeUtc(path, DateTime.UtcNow); }
        else { File.WriteAllBytes(path, manifestBytes); }
        var files = new DirectoryInfo(folder).GetFiles("*.json").OrderBy(f => f.LastWriteTimeUtc).ThenBy(f => f.Name, StringComparer.Ordinal).ToList();
        foreach (var old in files.Take(Math.Max(0, files.Count - MaxVersions)))
        {
            if (old.FullName != path) { old.Delete(); }
        }
        return hash;
    }

    private static void RequireOwn(string root, string id)
    {
        if (!FighterPackage.IsValidId(id) || CharacterRoster.Find(id) is not null || !Kit.UserIds(root).Contains(id))
        {
            throw KitException.Usage("履歴があるのは自分のファイターだけです。", "Only your own fighters have a history.");
        }
    }

    /// <summary>履歴の一覧（新しい順）と今の中身のハッシュ。</summary>
    public static JsonObject List(string root, string id)
    {
        RequireOwn(root, id);
        var current = HashOf(File.ReadAllBytes(FighterPackage.ManifestPath(root, id)));
        var folder = Folder(root, id);
        var versions = new JsonArray();
        if (Directory.Exists(folder))
        {
            foreach (var file in new DirectoryInfo(folder).GetFiles("*.json").OrderByDescending(f => f.LastWriteTimeUtc).ThenByDescending(f => f.Name, StringComparer.Ordinal))
            {
                var hash = FighterPackage.HashPrefix + Path.GetFileNameWithoutExtension(file.Name);
                versions.Add(new JsonObject
                {
                    ["hash"] = hash,
                    ["savedUtc"] = file.LastWriteTimeUtc.ToString("o", CultureInfo.InvariantCulture),
                    ["bytes"] = file.Length,
                    ["isCurrent"] = hash == current,
                });
            }
        }
        return new JsonObject { ["id"] = id, ["current"] = current, ["max"] = MaxVersions, ["versions"] = versions };
    }

    /// <summary>
    /// 履歴の版 <paramref name="hash"/> へ戻す。別の所に作って厳しい読み込みを通ってから置き換え、置き換える前の今の目録を履歴へ残す
    /// （戻すのも 1 つの版）。今と同じ中身なら何もしない。
    /// </summary>
    public static JsonObject Restore(string root, string id, string hash)
    {
        RequireOwn(root, id);
        if (!FighterPackage.IsValidHash(hash)) { throw KitException.Usage("ハッシュの形が不正です（sha256: + 64 桁）。", "Invalid hash (sha256: + 64 hex digits)."); }
        var source = FileOf(root, id, hash);
        if (!File.Exists(source)) { throw KitException.Usage($"履歴に {hash} がありません。", $"No such version in the history: {hash}"); }
        lock (FighterMcpData.EditLock)
        {
            FighterMcpGuard.RejectLinkedPath(root);
            var manifestPath = FighterPackage.ManifestPath(root, id);
            var original = File.ReadAllBytes(manifestPath);
            var target = File.ReadAllBytes(source);
            if (HashOf(target) != hash) { throw new KitException(ExitCodes.CheckFailed, "history", "履歴のファイルの中身がハッシュと合いません。", "The history file does not match its hash.", source); }
            var previous = HashOf(original);
            if (previous == hash) { return new JsonObject { ["restored"] = hash, ["previous"] = previous, ["changed"] = false }; }
            var staging = Path.Combine(root, ".mcp-restore-" + Guid.NewGuid().ToString("N"));
            try
            {
                var staged = Path.Combine(staging, id);
                FighterMcpData.CopyDirectory(FighterPackage.DirectoryOf(root, id), staged);
                var stagedManifest = Path.Combine(staged, FighterPackage.ManifestName);
                File.WriteAllBytes(stagedManifest, target);
                try { CharacterRoster.LoadFile(staged, [.. Kit.UserIds(root).Where(u => u != id)]); }
                catch (Exception e) when (e is InvalidDataException or ArgumentException or IOException or UnauthorizedAccessException or InvalidOperationException)
                {
                    throw new KitException(ExitCodes.CheckFailed, "load", e.Message, "The history version does not load: " + e.Message, source, Kit.LoadErrorField(e.Message));
                }
                if (!File.ReadAllBytes(manifestPath).SequenceEqual(original)) { throw new KitException(ExitCodes.CheckFailed, "conflict", "戻している間に目録が変更されました。", "Manifest changed while restoring.", manifestPath); }
                Snapshot(root, id, original);
                File.Move(stagedManifest, manifestPath, overwrite: true);
            }
            finally
            {
                if (Directory.Exists(staging)) { Directory.Delete(staging, recursive: true); }
            }
            return new JsonObject { ["restored"] = hash, ["previous"] = previous, ["changed"] = true };
        }
    }
}
