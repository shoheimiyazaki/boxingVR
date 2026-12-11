using System.Globalization;
using System.Text.Json.Nodes;
using MiniRing.Replay;

namespace MiniRing.FighterKit;

/// <summary>
/// <c>replay &lt;file.mrrep&gt;</c>: 記録（<c>bout --replay</c>・ゲームの試合の記録）を最後まで再生し、記録の途中のチェックサムと全部一致するか（ビット単位で同じ試合か）を確かめる。
/// 記録は解決済みの値（体・顔・スタイル）を持つので、パッケージが無くても再生できる。版（体・材料・判断）が違う記録は読めない（終わりの番号 1）。
/// </summary>
internal static class ReplayCommand
{
    public static int Run(KitArgs args, KitReport report)
    {
        args.Allow(1);
        var path = args.Need(0, "記録のファイル（.mrrep）", "the replay file (.mrrep)");
        if (!File.Exists(path))
        {
            throw KitException.Usage($"記録 {path} がありません。", $"Replay {path} does not exist.");
        }

        ReplayData data;
        try
        {
            using var stream = File.OpenRead(path);
            data = ReplayFile.Read(stream);
        }
        catch (InvalidDataException e)
        {
            throw new KitException(ExitCodes.CheckFailed, "replay", $"記録が読めません: {e.Message}", $"The replay cannot be read: {e.Message}", Path.GetFullPath(path));
        }

        var result = ReplayPlayer.Verify(data);
        report.Result["file"] = Path.GetFullPath(path);
        report.Result["seed"] = data.Header.Seed;
        report.Result["seconds"] = data.Duration;
        report.Result["steps"] = result.StepsPlayed;
        report.Result["checksums"] = data.Checksums.Count;
        report.Result["checksumsMatched"] = result.ChecksumsMatched;
        report.Result["firstDivergence"] = result.FirstDivergence;
        report.Result["reproduced"] = result.Reproduced;
        report.Result["packages"] = new JsonArray([.. (data.Header.Packages ?? []).Select(p => (JsonNode)new JsonObject
        {
            ["seat"] = p.Seat,
            ["id"] = p.Id,
            ["hash"] = p.Hash,
        })]);
        report.Line(string.Create(CultureInfo.InvariantCulture,
            $"{Path.GetFileName(path)}: {data.Duration:0.#} 秒・{result.StepsPlayed} 歩・チェックサム {result.ChecksumsMatched} / {data.Checksums.Count} 一致"));
        if (!result.Reproduced)
        {
            report.Error("replay", $"{result.FirstDivergence} 歩目で記録とずれました（同じ試合を再現できない）。",
                $"The playback diverged from the recording at step {result.FirstDivergence}.", Path.GetFullPath(path));
            return ExitCodes.CheckFailed;
        }

        report.Line("記録どおりに再現した");
        return ExitCodes.Ok;
    }
}
