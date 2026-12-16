using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using MiniRing.Characters;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace MiniRing.FighterKit;

/// <summary>Run training against a private copy, so cancelling the worker cannot interrupt replacement of the real package.</summary>
internal static class FighterMcpTrain
{
    public static async Task<CallToolResult> Run(string id, string drill, string? rootOption, int? steps, int? evals, int? heldout,
        float? seconds, int? seed, bool dryRun, IProgress<ProgressNotificationValue> progress, CancellationToken cancellationToken)
    {
        progress.Report(new ProgressNotificationValue { Progress = 1, Message = "練習の準備 / Preparing training" });
        var root = Kit.Root(KitArgs.Parse(rootOption is null ? [] : ["--root", rootOption]));
        FighterMcpGuard.RejectLinkedPath(root);
        if (!FighterPackage.IsValidId(id) || CharacterRoster.Find(id) is not null || !Kit.UserIds(root).Contains(id)
            || !TrainCommand.Drills.Contains(drill) || steps is < 1 or > 200 || evals is < 2 or > 64 || heldout is < 2 or > 64
            || seconds is < 2f or > 60f || (seconds.HasValue && !float.IsFinite(seconds.Value)) || seed is < 1 or > 20_000)
        {
            using var output = new StringWriter(CultureInfo.InvariantCulture);
            var code = Kit.Run(Arguments(id, drill, root, steps, evals, heldout, seconds, seed, dryRun), output);
            return new CallToolResult { Content = [new TextContentBlock { Text = output.ToString() }], IsError = code != 0 };
        }
        var source = FighterPackage.DirectoryOf(root, id);
        if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0)
        {
            throw new KitException(ExitCodes.CheckFailed, "link", "リンクは使えません。", "A linked package cannot be trained.");
        }
        FighterMcpData.ValidateDirectory(source, cancellationToken);
        var originalHash = FighterPackage.ReadDirectory(source).Hash;
        var originalManifest = File.ReadAllBytes(FighterPackage.ManifestPath(root, id));
        var staging = Path.Combine(root, ".mcp-train-" + Guid.NewGuid().ToString("N"));
        var safeToClean = true;
        try
        {
            Directory.CreateDirectory(staging);
            foreach (var userId in Kit.UserIds(root))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var package = FighterPackage.DirectoryOf(root, userId);
                if (userId == id)
                {
                    FighterMcpData.CopyDirectory(package, Path.Combine(staging, userId), cancellationToken);
                }
                else
                {
                    var other = Path.Combine(staging, userId);
                    Directory.CreateDirectory(other);
                    File.WriteAllText(Path.Combine(other, FighterPackage.ManifestName), "{}");
                }
            }
            var executable = Environment.ProcessPath ?? throw new InvalidOperationException("実行ファイルを特定できません。");
            var start = new ProcessStartInfo(executable)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                CreateNoWindow = true,
            };
            if (Path.GetFileNameWithoutExtension(executable).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            {
                start.ArgumentList.Add(typeof(Kit).Assembly.Location);
            }
            foreach (var arg in Arguments(id, drill, staging, steps, evals, heldout, seconds, seed, dryRun))
            {
                start.ArgumentList.Add(arg);
            }
            using var child = Process.Start(start) ?? throw new IOException("練習プロセスを開始できません。");
            safeToClean = false;
            string text;
            try
            {
                progress.Report(new ProgressNotificationValue { Progress = 2, Message = "練習開始 / Training started" });
                var stdout = child.StandardOutput.ReadToEndAsync(CancellationToken.None);
                var stderr = ForwardProgress(child.StandardError, progress);
                var wait = child.WaitForExitAsync(cancellationToken);
                var pending = new List<Task> { wait, stdout, stderr };
                while (pending.Count > 0)
                {
                    var finished = await Task.WhenAny(pending).ConfigureAwait(false);
                    await finished.ConfigureAwait(false);
                    pending.Remove(finished);
                }
                text = await stdout.ConfigureAwait(false);
            }
            finally
            {
                if (!child.HasExited)
                {
                    try { child.Kill(entireProcessTree: true); }
                    catch (InvalidOperationException) when (child.HasExited) { }
                }
                await child.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
                safeToClean = true;
            }
            var envelope = JsonNode.Parse(text) as JsonObject ?? throw new InvalidDataException("練習の答えが JSON ではありません。");
            cancellationToken.ThrowIfCancellationRequested();
            if (child.ExitCode == 0 && !dryRun)
            {
                FighterMcpData.ValidateDirectory(source, cancellationToken);
                if (FighterPackage.ReadDirectory(source).Hash != originalHash)
                {
                    throw new KitException(ExitCodes.CheckFailed, "conflict", "練習中にファイターが変更されました。", "Fighter changed during training.");
                }
                if (!File.ReadAllBytes(FighterPackage.ManifestPath(root, id)).SequenceEqual(originalManifest))
                {
                    throw new KitException(ExitCodes.CheckFailed, "conflict", "練習中に目録が変更されました。", "Manifest changed during training.");
                }
                cancellationToken.ThrowIfCancellationRequested();
                CommitManifest(root, staging, id);
            }
            ReplacePaths(envelope, staging, root);
            return new CallToolResult { Content = [new TextContentBlock { Text = envelope.ToJsonString() }], IsError = child.ExitCode != 0 };
        }
        finally
        {
            if (safeToClean && Directory.Exists(staging)) { Directory.Delete(staging, recursive: true); }
            else if (!safeToClean) { Console.Error.WriteLine($"練習プロセスを停止できないため一時領域を保持: {staging}"); }
        }
    }

    private static string[] Arguments(string id, string drill, string root, int? steps, int? evals, int? heldout, float? seconds, int? seed, bool dryRun)
    {
        var args = new List<string> { "train", id, "--drill", drill, "--json", "--root", root };
        void Option(string key, object? value)
        {
            if (value is null) { return; }
            args.Add("--" + key);
            args.Add(Convert.ToString(value, CultureInfo.InvariantCulture)!);
        }
        Option("steps", steps); Option("evals", evals); Option("heldout", heldout); Option("seconds", seconds); Option("seed", seed);
        if (dryRun) { args.Add("--dry-run"); }
        return [.. args];
    }
    private static void CommitManifest(string root, string staging, string id)
    {
        var source = FighterPackage.DirectoryOf(root, id);
        var card = Path.Combine(source, "card");
        if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0 ||
            (Directory.Exists(card) && (File.GetAttributes(card) & FileAttributes.ReparsePoint) != 0))
        {
            throw new KitException(ExitCodes.CheckFailed, "link", "リンクを含むパッケージは更新できません。", "A linked package cannot be updated.");
        }
        Directory.CreateDirectory(card);
        var backup = Path.Combine(card, "train-backup.json");
        if (File.Exists(backup) && (File.GetAttributes(backup) & FileAttributes.ReparsePoint) != 0)
        {
            throw new KitException(ExitCodes.CheckFailed, "link", "リンクは更新できません。", "A linked backup cannot be updated.");
        }
        var stagedBackup = Path.Combine(staging, id, "card", "train-backup.json");
        var stagedManifest = Path.Combine(staging, id, FighterPackage.ManifestName);
        var suffix = Guid.NewGuid().ToString("N");
        var tempBackup = Path.Combine(card, ".mcp-backup-" + suffix);
        var previousBackup = Path.Combine(card, ".mcp-previous-" + suffix);
        var hadBackup = File.Exists(backup);
        var committed = false;
        try
        {
            File.Copy(stagedBackup, tempBackup);
            if (hadBackup) { File.Move(backup, previousBackup); }
            try
            {
                File.Move(tempBackup, backup);
                FighterMcpHistory.Snapshot(root, id, File.ReadAllBytes(FighterPackage.ManifestPath(root, id))); // 練習の前の目録を履歴へ
                File.Move(stagedManifest, FighterPackage.ManifestPath(root, id), overwrite: true);
                committed = true;
            }
            catch
            {
                if (File.Exists(backup)) { File.Delete(backup); }
                if (hadBackup) { File.Move(previousBackup, backup); }
                throw;
            }
        }
        finally
        {
            if (File.Exists(tempBackup)) { File.Delete(tempBackup); }
            if (committed && File.Exists(previousBackup)) { File.Delete(previousBackup); }
        }
    }
    private static async Task ForwardProgress(StreamReader reader, IProgress<ProgressNotificationValue> progress)
    {
        var count = 2;
        while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            Console.Error.WriteLine(line);
            progress.Report(new ProgressNotificationValue { Progress = ++count, Message = line });
        }
    }

    private static void ReplacePaths(JsonNode node, string oldRoot, string newRoot)
    {
        if (node is JsonObject obj)
        {
            foreach (var key in obj.Select(pair => pair.Key).ToArray())
            {
                if (obj[key] is JsonValue value && value.TryGetValue<string>(out var text))
                {
                    obj[key] = text.Replace(oldRoot, newRoot, StringComparison.OrdinalIgnoreCase);
                }
                else if (obj[key] is { } child) { ReplacePaths(child, oldRoot, newRoot); }
            }
        }
        else if (node is JsonArray array)
        {
            for (var i = 0; i < array.Count; i++)
            {
                if (array[i] is JsonValue value && value.TryGetValue<string>(out var text))
                {
                    array[i] = text.Replace(oldRoot, newRoot, StringComparison.OrdinalIgnoreCase);
                }
                else if (array[i] is { } child) { ReplacePaths(child, oldRoot, newRoot); }
            }
        }
    }
}
