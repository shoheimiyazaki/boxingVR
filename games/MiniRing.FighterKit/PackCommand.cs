using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using MiniRing.Characters;

namespace MiniRing.FighterKit;

/// <summary>
/// 共有の zip（docs/FIGHTER_KIT.md §5.6）。
/// <list type="bullet">
/// <item><c>pack &lt;id&gt; [--out &lt;zip&gt;]</c>: 自分のパッケージ（読めること・スキーマに合うことを確かめてから）を zip にする。中身は <c>vgv-package.json</c>（id・中身のハッシュ・版）と
/// <c>&lt;id&gt;/…</c>（card/ を除く）。同じ中身なら同じ zip（時刻を固定・名前の順）。</item>
/// <item><c>import &lt;zip&gt; [--force]</c>: 厳しく確かめてから自分のフォルダへ入れる: 決まった名前の項目だけ・大きさの上限・組み込みの id と重ならない・
/// ハッシュが <c>vgv-package.json</c> と同じ・スキーマ・ゲームの読み込み。どれかが駄目なら何も残さない。</item>
/// </list>
/// </summary>
internal static class PackCommand
{
    /// <summary>zip の中の目印のファイル。</summary>
    public const string PackageInfoName = "vgv-package.json";

    /// <summary>目印の形の版。</summary>
    public const string PackageInfoSchema = "vgv-fighter-package/1";

    /// <summary>zip の項目の数・1 つの大きさ・合計の大きさの上限（パッケージは目録だけなら数十 KB。ボクセルの体が入っても数 MB）。</summary>
    public const int MaxEntries = 256;

    public const long MaxEntryBytes = 8L * 1024 * 1024;

    public const long MaxTotalBytes = 32L * 1024 * 1024;

    /// <summary>zip の項目の時刻（同じ中身なら同じ zip にするため固定）。</summary>
    private static readonly DateTimeOffset FixedTime = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static int Pack(KitArgs args, KitReport report)
    {
        args.Allow(1, "out");
        var id = args.Need(0, "zip にする自分のパッケージの id", "the id of your package to pack");
        var root = Kit.Root(args);
        if (CharacterRoster.Find(id) is not null && !Kit.UserIds(root).Contains(id))
        {
            throw KitException.Usage($"'{id}' は組み込みのファイターです（共有するのは自分のパッケージだけ）。", $"'{id}' is built in; only your own packages can be packed.");
        }

        var fighter = Kit.Find(root, id);
        var directory = fighter.Directory ?? throw KitException.Usage($"'{id}' はフォルダのパッケージではありません。", $"'{id}' is not a package folder.");
        var schemaErrors = SchemaValidator.Fighter.Validate(File.ReadAllText(Path.Combine(directory, FighterPackage.ManifestName)));
        if (schemaErrors.Count > 0)
        {
            foreach (var e in schemaErrors)
            {
                report.Error("schema", e.Message, e.MessageEn, Path.Combine(directory, FighterPackage.ManifestName), e.Path);
            }

            return ExitCodes.CheckFailed;
        }

        var output = Path.GetFullPath(args.Get("out") ?? Path.Combine(Directory.GetCurrentDirectory(), $"{id}.zip"));
        if (Kit.IsInside(output, AppContext.BaseDirectory))
        {
            throw KitException.Usage($"--out {output} はインストールのフォルダの中です。", $"--out {output} is inside the install folder.");
        }

        var files = Directory.GetFiles(directory, "*", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(directory, p).Replace('\\', '/'))
            .Where(p => !p.StartsWith(FighterPackage.CardFolder + "/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .ToList();
        var info = new JsonObject
        {
            ["schema"] = PackageInfoSchema,
            ["id"] = id,
            ["hash"] = fighter.Character.PackageHash,
            ["format"] = FighterPackage.Format,
            ["body"] = Fighter.BodyVersion,
            ["logic"] = Bots.BoxerBot.LogicVersion,
        };
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        using (var stream = File.Create(output))
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
        {
            Write(zip, PackageInfoName, Encoding.UTF8.GetBytes(KitReport.ToJson(info) + "\n"));
            foreach (var file in files)
            {
                Write(zip, $"{id}/{file}", File.ReadAllBytes(Path.Combine(directory, file)));
            }
        }

        report.Result["zip"] = output;
        report.Result["package"] = info;
        report.Result["files"] = new JsonArray([.. files.Select(f => (JsonNode)f)]);
        report.Line($"書いた: {output}（{id}、{fighter.Character.PackageHash}、ファイル {files.Count}）");
        return ExitCodes.Ok;
    }

    public static int Import(KitArgs args, KitReport report)
    {
        args.Allow(1, "force");
        var zipPath = args.Need(0, "取り込む zip", "the zip to import");
        if (!File.Exists(zipPath))
        {
            throw KitException.Usage($"zip {zipPath} がありません。", $"Zip {zipPath} does not exist.");
        }

        var root = Kit.Root(args);
        Directory.CreateDirectory(root);
        using var zip = OpenZip(zipPath);
        var (info, id, hash) = ReadInfo(zip, zipPath);
        if (CharacterRoster.Find(id) is not null)
        {
            throw KitException.Usage($"zip の id '{id}' は組み込みの名簿にいます（組み込みのファイターは上書きできません）。", $"The zip's id '{id}' is a built-in fighter and cannot be replaced.");
        }

        var target = FighterPackage.DirectoryOf(root, id);
        if (Directory.Exists(target) && !args.Has("force"))
        {
            throw KitException.Usage($"{target} は既にあります（上書きは --force）。", $"{target} already exists (use --force to overwrite).");
        }

        var staging = Path.Combine(root, $".import-{id}");
        if (Directory.Exists(staging))
        {
            Directory.Delete(staging, recursive: true);
        }

        var stagedPackage = Path.Combine(staging, id);
        try
        {
            Extract(zip, id, stagedPackage, zipPath);
            var manifest = Path.Combine(stagedPackage, FighterPackage.ManifestName);
            if (!File.Exists(manifest))
            {
                throw Bad(zipPath, $"zip に {id}/{FighterPackage.ManifestName} がありません。", $"The zip has no {id}/{FighterPackage.ManifestName}.");
            }

            var schemaErrors = SchemaValidator.Fighter.Validate(File.ReadAllText(manifest));
            if (schemaErrors.Count > 0)
            {
                foreach (var e in schemaErrors)
                {
                    report.Error("schema", e.Message, e.MessageEn, $"{zipPath}!{id}/{FighterPackage.ManifestName}", e.Path);
                }

                return ExitCodes.CheckFailed;
            }

            FighterCharacter loaded;
            try
            {
                loaded = CharacterRoster.LoadFile(stagedPackage, [.. Kit.UserIds(root).Where(u => u != id)]);
            }
            catch (Exception e) when (e is InvalidDataException or ArgumentException or IOException)
            {
                throw new KitException(ExitCodes.CheckFailed, "load", e.Message, "The package in the zip does not load (see message).", zipPath);
            }

            if (loaded.PackageHash != hash)
            {
                throw new KitException(ExitCodes.CheckFailed, "hash",
                    $"中身のハッシュ {loaded.PackageHash} が {PackageInfoName} の {hash} と違います（壊れたか、書き換えられた zip）。",
                    $"Content hash {loaded.PackageHash} differs from {hash} in {PackageInfoName} (corrupted or modified zip).", zipPath);
            }

            if (Directory.Exists(target))
            {
                Directory.Delete(target, recursive: true);
            }

            Directory.Move(stagedPackage, target);
            report.Result["fighter"] = new KitFighter(loaded, "user", target).Describe();
            report.Result["package"] = info;
            report.Line($"取り込んだ: {target}（{id}、{hash}）。次: vgv-fighter check {id}");
            return ExitCodes.Ok;
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }
        }
    }

    private static ZipArchive OpenZip(string path)
    {
        try
        {
            return ZipFile.OpenRead(path);
        }
        catch (InvalidDataException e)
        {
            throw Bad(path, $"zip が読めません: {e.Message}", $"Not a readable zip: {e.Message}");
        }
    }

    private static (JsonObject Info, string Id, string Hash) ReadInfo(ZipArchive zip, string zipPath)
    {
        var entry = zip.GetEntry(PackageInfoName) ?? throw Bad(zipPath, $"zip に {PackageInfoName} がありません（vgv-fighter pack で作った zip ではない）。", $"The zip has no {PackageInfoName} (not made by vgv-fighter pack).");
        var bytes = ReadLimited(entry, zipPath);
        JsonObject info;
        try
        {
            info = JsonNode.Parse(FighterPackage.DecodeText(bytes)) as JsonObject ?? throw new System.Text.Json.JsonException("not an object");
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or DecoderFallbackException)
        {
            throw Bad(zipPath, $"{PackageInfoName} が読めません: {e.Message}", $"{PackageInfoName} is not valid JSON: {e.Message}");
        }

        if ((string?)info["schema"] != PackageInfoSchema)
        {
            throw Bad(zipPath, $"{PackageInfoName} の schema は {PackageInfoSchema} にしてください（{info["schema"]}）。", $"{PackageInfoName} schema must be {PackageInfoSchema}.");
        }

        var id = (string?)info["id"];
        if (!FighterPackage.IsValidId(id))
        {
            throw Bad(zipPath, $"{PackageInfoName} の id '{id}' が正しくありません。", $"{PackageInfoName} has an invalid id '{id}'.");
        }

        var hash = (string?)info["hash"];
        if (!FighterPackage.IsValidHash(hash))
        {
            throw Bad(zipPath, $"{PackageInfoName} の hash '{hash}' が正しくありません。", $"{PackageInfoName} has an invalid hash.");
        }

        return (info, id!, hash!);
    }

    /// <summary>項目を確かめて取り出す: 目印か <c>&lt;id&gt;/</c> の下だけ、親へ出るパス・絶対パスは断る、数と大きさの上限。</summary>
    private static void Extract(ZipArchive zip, string id, string destination, string zipPath)
    {
        if (zip.Entries.Count > MaxEntries)
        {
            throw Bad(zipPath, $"zip の項目が多すぎます（{zip.Entries.Count} > {MaxEntries}）。", $"Too many entries ({zip.Entries.Count} > {MaxEntries}).");
        }

        long total = 0;
        Directory.CreateDirectory(destination);
        var full = Path.GetFullPath(destination);
        foreach (var entry in zip.Entries)
        {
            var name = entry.FullName.Replace('\\', '/');
            if (name == PackageInfoName || name.EndsWith('/'))
            {
                continue;
            }

            if (!name.StartsWith(id + "/", StringComparison.Ordinal) || name.Split('/').Any(part => part is "" or "." or ".." || part.Contains(':', StringComparison.Ordinal)))
            {
                throw Bad(zipPath, $"zip の項目 '{entry.FullName}' は {id}/ の下にありません（または親へ出るパス）。", $"Zip entry '{entry.FullName}' is outside {id}/ or escapes it.");
            }

            var relative = name[(id.Length + 1)..];
            if (relative.StartsWith(FighterPackage.CardFolder + "/", StringComparison.Ordinal))
            {
                continue; // 自動の絵は取り込まない（受け取った側で作り直す）
            }

            var path = Path.GetFullPath(Path.Combine(full, relative));
            if (!Kit.IsInside(path, full))
            {
                throw Bad(zipPath, $"zip の項目 '{entry.FullName}' がフォルダの外を指します。", $"Zip entry '{entry.FullName}' points outside the package.");
            }

            var bytes = ReadLimited(entry, zipPath);
            total += bytes.Length;
            if (total > MaxTotalBytes)
            {
                throw Bad(zipPath, $"zip の中身が大きすぎます（{MaxTotalBytes} バイトまで）。", $"Zip content exceeds {MaxTotalBytes} bytes.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes);
        }
    }

    /// <summary>項目を上限つきで読む（書かれた大きさを信じない）。</summary>
    private static byte[] ReadLimited(ZipArchiveEntry entry, string zipPath)
    {
        if (entry.Length > MaxEntryBytes)
        {
            throw Bad(zipPath, $"zip の項目 '{entry.FullName}' が大きすぎます（{MaxEntryBytes} バイトまで）。", $"Zip entry '{entry.FullName}' is too large.");
        }

        using var stream = entry.Open();
        using var copy = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            copy.Write(buffer, 0, read);
            if (copy.Length > MaxEntryBytes)
            {
                throw Bad(zipPath, $"zip の項目 '{entry.FullName}' が大きすぎます（{MaxEntryBytes} バイトまで）。", $"Zip entry '{entry.FullName}' is too large.");
            }
        }

        return copy.ToArray();
    }

    private static void Write(ZipArchive zip, string name, byte[] bytes)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        entry.LastWriteTime = FixedTime;
        using var stream = entry.Open();
        stream.Write(bytes);
    }

    private static KitException Bad(string zipPath, string message, string messageEn) => new(ExitCodes.CheckFailed, "zip", message, messageEn, zipPath);
}
