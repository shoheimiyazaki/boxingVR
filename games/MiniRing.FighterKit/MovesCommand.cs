using MiniRing.Motion;

namespace MiniRing.FighterKit;

/// <summary>
/// <c>moves &lt;フォルダ&gt;</c>: 組み込みの技を技のファイル（*.move.json）に書き出す。新しい技の雛形: 1 つ写して id とファイル名を変え、値を直して、パッケージの moves/ に置く。
/// 拳は既定の技の本、武器の型は刀の流れる型の鍵（刀・ロングソード・片手剣・こん棒・バットの組み込みの型は、どれもこの鍵から作っている）。
/// </summary>
internal static class MovesCommand
{
    public static int Run(KitArgs args, KitReport report)
    {
        args.Allow(1);
        var directory = Kit.OutputPath(args.Need(0, "書き出すフォルダ", "the folder to write to"), "<フォルダ>");
        if (File.Exists(directory) || (Directory.Exists(directory) && Directory.EnumerateFileSystemEntries(directory).Any()))
        {
            throw KitException.Usage($"{directory} は空ではありません。新しいフォルダにしてください。", $"{directory} is not empty; choose a new folder.");
        }

        MoveExport.Write(directory);
        var count = Directory.GetFiles(directory, "*.move.json").Length;
        report.Result["directory"] = directory;
        report.Result["count"] = count;
        report.Line($"書いた: {directory}（技の雛形 {count}）");
        return ExitCodes.Ok;
    }
}
