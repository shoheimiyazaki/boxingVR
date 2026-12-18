using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using MiniRing.Characters;

namespace MiniRing.FighterKit;

/// <summary>Protect MCP writes from existing links and stale staging directories.</summary>
internal static class FighterMcpGuard
{
    public static void Validate(string command, string? positional, (string Key, object? Value)[] options, CancellationToken token)
    {
        string? Option(string key) => options.FirstOrDefault(o => o.Key == key).Value as string;
        if (command is "version" or "list" or "replay")
        {
            return;
        }
        if (command == "schema")
        {
            if (Option("out") is { } schemaOutput) { RejectLinkedPath(schemaOutput); }
            return;
        }
        var root = Kit.Root(KitArgs.Parse(Option("root") is { } chosen ? ["--root", chosen] : []));
        RejectLinkedPath(root);

        void CheckPackage(string id, bool staging)
        {
            var directory = FighterPackage.DirectoryOf(root, id);
            RejectLinkedPath(directory);
            if (Directory.Exists(directory)) { FighterMcpData.ValidateDirectory(directory, token); }
            if (staging)
            {
                foreach (var prefix in new[] { command == "import" ? ".import-" : ".new-", ".old-" })
                {
                    var path = Path.Combine(root, prefix + id);
                    RejectLinkedPath(path);
                    if (Directory.Exists(path) || File.Exists(path))
                    {
                        throw new KitException(ExitCodes.CheckFailed, "staging", "既存の一時領域を消さずに止めました。", "Existing staging or backup was preserved.", path);
                    }
                }
            }
        }

        if (command == "import" && positional is { } zipPath && File.Exists(zipPath))
        {
            using var zip = PackCommand.OpenZip(zipPath);
            var (_, id, _) = PackCommand.ReadInfo(zip, zipPath);
            CheckPackage(id, true);
        }
        else if (command is "new" or "fit-profile" or "check" or "pack")
        {
            if (command == "fit-profile" && positional is { } candidate && !FighterPackage.IsValidId(candidate))
            {
                throw KitException.Usage("id が不正です。", "Invalid fighter id.");
            }
            if (positional is { } id && FighterPackage.IsValidId(id))
            {
                CheckPackage(id, command == "new");
                if (command == "fit-profile") { RejectLinkedPath(FighterPackage.ManifestPath(root, id)); }
            }
        }

        if (Option("out") is { } output)
        {
            if (command == "debug")
            {
                var suffixes = positional == "hitlog" ? new[] { ".hits.csv", ".hits.txt" } : new[] { ".bottrace.jsonl", ".bottrace.txt" };
                foreach (var suffix in suffixes) { RejectLinkedPath(output + suffix); }
            }
            else { RejectLinkedPath(output); }
        }
        if (Option("replay") is { } replay) { RejectLinkedPath(replay); }
        if (command == "check")
        {
            var folder = Option("report");
            if (folder is null && positional is { } id && FighterPackage.IsValidId(id) && Kit.UserIds(root).Contains(id))
            {
                folder = Path.Combine(root, id, FighterPackage.CardFolder);
            }
            if (folder is not null)
            {
                RejectLinkedPath(Path.Combine(folder, "check.json"));
                RejectLinkedPath(Path.Combine(folder, "check.md"));
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileInformation
    {
        public uint Attributes;
        public uint CreationLow, CreationHigh;
        public uint AccessLow, AccessHigh;
        public uint WriteLow, WriteHigh;
        public uint VolumeSerial, SizeHigh, SizeLow, NumberOfLinks, IndexHigh, IndexLow;
    }

#pragma warning disable SYSLIB1054 // SafeFileHandle is supported by the classic Windows API without unsafe code.
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle handle, out FileInformation information);
#pragma warning restore SYSLIB1054
    internal static void RejectLinkedPath(string path)
    {
        string? current = Path.GetFullPath(path);
        while (current is not null)
        {
            try
            {
                var attributes = File.GetAttributes(current);
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                {
                    throw new KitException(ExitCodes.CheckFailed, "link", "リンクを通る書き込みはできません。", "Writing through a link is not allowed.", current);
                }
                if ((attributes & FileAttributes.Directory) == 0 && OperatingSystem.IsWindows())
                {
                    using var handle = File.OpenHandle(current, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    if (!GetFileInformationByHandle(handle, out var info))
                    {
                        throw new IOException("ファイルのリンク数を確認できません。", new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()));
                    }
                    if (info.NumberOfLinks > 1)
                    {
                        throw new KitException(ExitCodes.CheckFailed, "link", "ハードリンクには書き込めません。", "Writing to a hard-linked file is not allowed.", current);
                    }
                }
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            current = Path.GetDirectoryName(current);
        }
    }
}
